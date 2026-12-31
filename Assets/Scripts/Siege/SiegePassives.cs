using System;
using System.Collections.Generic;
using Anathema.Abilities;
using Anathema.Abilities.Torvald;
using Anathema.Abilities.Ilyra;
using Anathema.Abilities.Varkesh;
using Anathema.Abilities.Morcant;
using Anathema.Abilities.Caelith;
using Anathema.Combat;
using Anathema.Net;
using Anathema.Player;
using UnityEngine;
using T = Anathema.Siege.SiegePassiveTuning;

namespace Anathema.Siege
{
    // The passives a champion started this run with, beside SiegeHero on every machine and for as long: they outlast a fall,
    // and a retry starts afresh.
    //
    // Which ones they are is in the account on the owner's machine. The owner tells the server, which checks them, settles
    // them once for the whole run and tells everyone; both sides repeat themselves, for a message can arrive before this
    // component exists on the other machine.
    //
    // The work is split as in SiegeBoons: the server's copy deals damage, heals, shields and shortens hits taken; the
    // owner's copy pays energy and lays what is kept on the owner's machine (Festering, Faith, the chalice). What the
    // server alone can see but the owner has to pay goes over as a cue (Cue).
    public class SiegePassives : MonoBehaviour
    {
        const float AskEvery = 1.5f, RepeatEvery = 4f;
        const float ArrivalLag = 0.2f; // another player's position follows the cue of their ability by about this
        const float ArcSettles = 0.15f, ArcWindow = 0.4f; // the hits of one swing can reach the server over a few frames

        static readonly Color Guard = new Color(0.65f, 0.85f, 1f), Venom = new Color(0.45f, 1f, 0.25f), Rot = new Color(0.65f, 0.9f, 0.3f),
                              Warp = new Color(0.75f, 0.6f, 1f), Sand = new Color(0.95f, 0.78f, 0.38f), Blood = new Color(1f, 0.35f, 0.3f), Iron = new Color(1f, 0.75f, 0.3f),
                              Dare = new Color(0.6f, 0.9f, 0.35f);

        Health health;
        NetPlayer player;
        SiegeHero hero;
        string champion;

        int[] equipped = Array.Empty<int>();
        bool settled;                   // the server has decided
        float askAt, repeatAt;
        bool waveOwed;                  // owner: a wave began and what it brings hasn't been paid (it waits while fallen)

        struct Later { public float At; public Action Run; }
        readonly List<Later> later = new List<Later>();

        readonly Dictionary<int, float> readyAt = new Dictionary<int, float>(); // by passive, for those with a gap
        readonly Dictionary<Health, float> struck = new Dictionary<Health, float>(); // when this player's basic attack last hit whom
        readonly List<Health> forgotten = new List<Health>();
        float hurtAt, restedUntil, recoverAt, stored;
        Health pinned;
        int pinnedHits;

        static bool Authority => !NetGame.Online || NetGame.IsHost;

        public IReadOnlyList<int> Equipped => equipped;
        public bool Has(int passive) => Array.IndexOf(equipped, passive) >= 0;

        // By way of the hero: for a frame after a retry the last run's component is still there as well.
        public static SiegePassives Of(GameObject go) => SiegeHero.Of(go) is SiegeHero owner ? owner.Passives : null;

        void Awake()
        {
            health = GetComponent<Health>();
            player = GetComponent<NetPlayer>();
            hero = GetComponent<SiegeHero>();
            champion = CharacterStats.Identify(gameObject);
            hurtAt = Time.time;
            Ability.Used += OnUsed;
            Counter.Caught += OnCaught;
            OxGuard.HitBlocked += OnBlocked;
            Health.DamageResolved += OnDamageResolved;
            HourglassMark.Burst += OnCurseBurst;
            SiegeGame.StageChanged += OnStage;
        }

        void OnDestroy()
        {
            Ability.Used -= OnUsed;
            Counter.Caught -= OnCaught;
            OxGuard.HitBlocked -= OnBlocked;
            Health.DamageResolved -= OnDamageResolved;
            HourglassMark.Burst -= OnCurseBurst;
            SiegeGame.StageChanged -= OnStage;
        }

        // --- Which ones ---------------------------------------------------------------------------------------------------

        static SiegePassives Of(ulong client)
        {
            foreach (NetPlayer p in NetPlayer.All)
                if (p != null && p.OwnerClientId == client) return Of(p.gameObject);
            return null;
        }

        // Server: a player says what they have equipped. The first answer that holds up counts for the whole run, so
        // nothing can be swapped, or its gold paid out again, halfway through.
        public static void ServerReceive(ulong client, int packed)
        {
            SiegePassives passives = Of(client);
            if (passives == null || passives.settled) return;
            int[] ids = SiegePassiveCatalog.Unpack(packed);
            if (!SiegePassiveCatalog.Accepts(passives.champion, ids)) return;
            passives.equipped = ids;
            passives.settled = true;
            passives.Tell();
            if (!passives.Has(SiegePassiveCatalog.Purse)) return;
            passives.hero.Refund(T.StartGold); // not an award: it isn't gold earned, and the coin adds nothing to it
            passives.hero.Changed();
        }

        // Other machines: what the server settled on, or (to the owner alone) something to be paid.
        public static void Receive(ulong client, int passive, int value)
        {
            SiegePassives passives = Of(client);
            if (passives == null) return;
            if (passive >= 0)
            {
                passives.Pay(passive, value);
                return;
            }
            passives.equipped = SiegePassiveCatalog.Unpack(value);
            passives.settled = true;
        }

        void Tell()
        {
            repeatAt = Time.time + RepeatEvery;
            if (player != null) NetGame.Instance.SiegeSendPassives(player.OwnerClientId, SiegePassiveCatalog.Pack(equipped));
        }

        void Settle()
        {
            if (!NetGame.Online || NetGame.Instance == null || player == null) return;
            if (health.IsAuthority && settled && Time.time >= repeatAt) Tell();
            if (settled || !health.IsMine || Time.time < askAt) return;
            askAt = Time.time + AskEvery;
            NetGame.Instance.SiegeAskPassives(SiegePassiveCatalog.Pack(SiegePassiveCatalog.Loadout(champion)));
        }

        // --- Standing effects ---------------------------------------------------------------------------------------------

        // Owner and server: ability points on top of the level's.
        public int ExtraPoints => Has(SiegePassiveCatalog.HeadStart) ? T.ExtraPoints : 0;

        // Server: how much of a hit on this player goes through.
        public float TakenScale()
        {
            if (equipped.Length == 0) return 1f;
            float scale = 1f;
            if (Has(SiegePassiveCatalog.LivingCurrent))
            {
                int near = 0;
                foreach (SiegeEnemy e in Near(transform.position, T.CurrentRadius)) if (Charged.IsCharged(e.gameObject)) near++;
                scale *= 1f - T.CurrentEach * Mathf.Min(T.CurrentMost, near);
            }
            if (Has(SiegePassiveCatalog.BindingLight)) scale *= 1f - T.HeldEach * Mathf.Min(T.HeldMost, StruckWithin(T.HeldFor));
            if (Has(SiegePassiveCatalog.LoadedGuard) && TryGetComponent(out FangRake claw) && claw.Charged) scale *= 1f - T.LoadedCut;
            return scale;
        }

        // Server: how much harder this player hits `victim`, which is being hit right now.
        public float DealtScale(Health victim) =>
            Has(SiegePassiveCatalog.PointBlank) && victim.ResolvingBasic && victim.TryGetComponent(out SiegeEnemy e)
                && Flat(transform.position, e.transform.position) <= T.CloseRange + e.Radius ? 1f + T.CloseBonus : 1f;

        // Server: how much of a hit on the shrine goes through. Two shields in front of it cover it no better than one.
        public static float ShrineScale(Vector3 shrine)
        {
            foreach (NetPlayer p in NetPlayer.All)
                if (p != null && !p.Health.IsDead && Of(p.gameObject) is SiegePassives passives && passives.Has(SiegePassiveCatalog.ShrineCover)
                    && p.TryGetComponent(out OxGuard brace) && brace.IsBracing && Flat(p.transform.position, shrine) <= T.CoverRadius) return 1f - T.CoverShare;
            return 1f;
        }

        // What the HUD writes beside a passive that is filling up. Only the server's copy knows it, so a joined player's
        // machine shows nothing.
        public string Readout(int passive) =>
            passive == SiegePassiveCatalog.StoredImpact && Authority && stored >= 1f ? $"{Mathf.FloorToInt(stored)} / {SiegeBoonCatalog.N(T.StoredMost)}" : "";

        // --- Waves ----------------------------------------------------------------------------------------------------------

        void OnStage(SiegeStage stage)
        {
            if (stage == SiegeStage.Wave) waveOwed = true;
        }

        void StartWave()
        {
            waveOwed = false;
            if (Has(SiegePassiveCatalog.Reserve) && TryGetComponent(out Energy energy)) energy.Restore(T.WaveEnergy);
            if (Has(SiegePassiveCatalog.FullChalice) && TryGetComponent(out Heartstone chalice)) chalice.Add(chalice.Max);
        }

        // --- Abilities ------------------------------------------------------------------------------------------------------

        // On every machine, as the ability takes effect.
        void OnUsed(Ability ability, bool ex)
        {
            if (equipped.Length == 0 || ability == null || ability.gameObject != gameObject || health.IsDead) return;
            string slot = SiegeBoons.SlotOf(ability);
            if (slot == "SPACE") Escaped();
            // `ex` on a basic attack is its empowered swing: the Arc of a full chalice, the slam of a charged claw.
            else if (slot == "LMB" && ex && Authority)
            {
                if (Has(SiegePassiveCatalog.CrowdedArc)) After(ArcSettles, ShieldByCrowd);
                if (Has(SiegePassiveCatalog.ComeCloser)) After(0f, DareThem);
            }
        }

        void Escaped()
        {
            Vector3 from = transform.position;
            // Festering is laid and ticked on the surgeon's own machine.
            if (Has(SiegePassiveCatalog.PartingGift) && health.IsMine)
            {
                Fx(SiegeFxKind.Ring, Rot, from, T.PartingRadius, 0.35f);
                foreach (SiegeEnemy e in Near(from, T.PartingRadius)) Infect(e, T.PartingStacks);
            }
            if (Has(SiegePassiveCatalog.CursedWake) && Authority)
            {
                Fx(SiegeFxKind.Ring, Sand, from, T.WakeRadius, 0.35f);
                foreach (SiegeEnemy e in Near(from, T.WakeRadius)) HourglassMark.Apply(e.gameObject, gameObject, T.WakeDamage, T.WakeSeconds);
            }
            // Every machine keeps its own note of who is Charged.
            if (Has(SiegePassiveCatalog.ChargedArrival)) After(health.IsReplica ? ArrivalLag : 0f, () =>
            {
                SiegeFx.Play(SiegeFxKind.Ring, Warp, transform.position, T.ArrivalRadius, 0.35f, default);
                foreach (SiegeEnemy e in Near(transform.position, T.ArrivalRadius)) Charged.Apply(e.gameObject, T.ArrivalSeconds);
            });
        }

        void ShieldByCrowd()
        {
            if (StruckWithin(ArcWindow, true) >= T.CrowdSize) Barrier.Grant(gameObject, T.CrowdBarrier, T.CrowdSeconds, T.BarrierCap, gameObject);
        }

        void DareThem()
        {
            Fx(SiegeFxKind.Ring, Dare, transform.position, T.DareRadius, 0.35f);
            foreach (SiegeEnemy e in Near(transform.position, T.DareRadius)) Panicked.Apply(e.gameObject, gameObject, T.DareSeconds, taunt: true);
        }

        // Server, in the middle of the hit that was caught.
        void OnCaught(Counter counter, GameObject attacker)
        {
            if (equipped.Length == 0 || counter.gameObject != gameObject) return;
            if (Has(SiegePassiveCatalog.FaithRewarded)) After(0f, () => Cue(SiegePassiveCatalog.FaithRewarded, T.GraceStacks));
            if (Has(SiegePassiveCatalog.StunningReply) && Ready(SiegePassiveCatalog.StunningReply, T.AnswerGap)) After(0f, () =>
            {
                Fx(SiegeFxKind.Ring, Guard, transform.position, T.AnswerRadius, 0.35f);
                foreach (SiegeEnemy e in Near(transform.position, T.AnswerRadius)) Stunned.Apply(e.gameObject, T.AnswerStun);
            });
            if (!Has(SiegePassiveCatalog.VenomousReply)) return;
            Vector3 at = transform.position; // the counter carries him behind his attacker
            After(0f, () =>
            {
                Fx(SiegeFxKind.Ring, Venom, at, T.VenomRadius, 0.35f);
                foreach (SiegeEnemy e in Near(at, T.VenomRadius)) Poisoned.Apply(e.gameObject, gameObject, T.VenomStacks, T.VenomDamage, T.VenomSeconds);
            });
        }

        void OnBlocked(OxGuard brace, float amount)
        {
            if (Authority && brace.gameObject == gameObject && Has(SiegePassiveCatalog.StoredImpact)) stored = Mathf.Min(T.StoredMost, stored + amount * T.StoredShare);
        }

        // --- Hits -----------------------------------------------------------------------------------------------------------

        // Server, in the middle of a hit being resolved. Whatever answers it waits for the next Update: a second hit on the
        // same victim here could kill it twice.
        void OnDamageResolved(Health victim, float dealt, GameObject source)
        {
            if (!Authority || equipped.Length == 0) return;
            if (victim == health)
            {
                hurtAt = Time.time;
                return;
            }
            if (source != gameObject || !victim.ResolvingBasic || health.IsDead || !victim.TryGetComponent(out SiegeEnemy enemy)) return;
            if (Has(SiegePassiveCatalog.BindingLight) || Has(SiegePassiveCatalog.CrowdedArc)) struck[victim] = Time.time;

            if (Has(SiegePassiveCatalog.BloodTrail) && health.Recoverable > 0f && Bleeding.IsBleedingForReal(victim.gameObject) && Ready(SiegePassiveCatalog.BloodTrail, T.TrailGap))
                After(0f, () => Healing.Apply(health, T.TrailHeal, gameObject));
            if (Has(SiegePassiveCatalog.OpenWounds) && TryGetComponent(out HuntingFury rage) && rage.DisplayMax > 0 && rage.DisplayStacks >= rage.DisplayMax)
                After(0f, () => { if (Stands(enemy)) Bleeding.Apply(enemy.gameObject, gameObject, T.WoundDamage, T.WoundSeconds); });
            // The rot is counted on the surgeon's own machine, so that is where it is looked at.
            if (Has(SiegePassiveCatalog.SharedRot)) After(0f, () => Cue(SiegePassiveCatalog.SharedRot, enemy != null ? enemy.Id : -1));
            if (Has(SiegePassiveCatalog.PinningFire)) Pin(victim, enemy);
            if (Has(SiegePassiveCatalog.ThroughShot)) CarryOn(enemy, dealt);
            if (stored > 0f) Release(enemy);
        }

        // The owner's machine: his basic attack has hit `from`.
        void ShareRot(SiegeEnemy from)
        {
            if (from == null || !from.TryGetComponent(out Festering rot) || rot.Stacks < Festering.MaxStacks) return;
            SiegeEnemy next = Nearest(from.transform.position, T.SharedRotRadius, e => e != from);
            if (next != null && Ready(SiegePassiveCatalog.SharedRot, T.SharedRotGap)) Infect(next, 1);
        }

        void Pin(Health victim, SiegeEnemy enemy)
        {
            pinnedHits = pinned == victim ? pinnedHits + 1 : 1;
            pinned = victim;
            if (pinnedHits % T.PinningHits == 0) After(0f, () => { if (Stands(enemy)) Slowed.Apply(enemy.gameObject, T.PinningSeconds, T.PinningSlow); });
        }

        void CarryOn(SiegeEnemy hit, float dealt)
        {
            Vector3 way = hit.transform.position - transform.position;
            way.y = 0f;
            if (dealt <= 0f || way.magnitude < T.ThroughFrom) return;
            way.Normalize();
            Vector3 at = hit.transform.position;
            // Behind: in the half beyond the target, seen from the shooter.
            SiegeEnemy next = Nearest(at, T.ThroughReach, e => e != hit && Vector3.Dot(e.transform.position - at, way) > 0f);
            if (next == null) return;
            // What the shot dealt has the hero's bonuses in it already, and Strike would add the abilities' once more.
            float share = dealt * T.ThroughShare / SiegeHero.HealingScale(gameObject);
            After(0f, () =>
            {
                if (!Stands(next)) return;
                Fx(SiegeFxKind.Beam, Iron, at + Vector3.up, 0.12f, 0.15f, next.transform.position + Vector3.up);
                Strike(next, share);
            });
        }

        void Release(SiegeEnemy target)
        {
            float amount = stored;
            stored = 0f;
            After(0f, () =>
            {
                if (target == null) return;
                Fx(SiegeFxKind.Burst, Iron, target.transform.position, T.StoredRadius, 0.4f);
                foreach (SiegeEnemy e in Near(target.transform.position, T.StoredRadius)) Strike(e, amount);
            });
        }

        // Server: one of this player's curses burst. A curse passed on may burst and move on again; the gap is what keeps
        // it to one at a time.
        void OnCurseBurst(Health victim, GameObject by)
        {
            if (by != gameObject || !Authority || !Has(SiegePassiveCatalog.WanderingCurse)) return;
            Vector3 at = victim.transform.position;
            After(0f, () =>
            {
                SiegeEnemy next = Nearest(at, T.PassOnRadius, e => e.Health != victim && !HourglassMark.IsMarked(e.gameObject) && SiegeReach.Within(gameObject, e));
                if (next == null || !Ready(SiegePassiveCatalog.WanderingCurse, T.PassOnGap)) return;
                Fx(SiegeFxKind.Beam, Sand, at + Vector3.up, 0.15f, 0.25f, next.transform.position + Vector3.up);
                HourglassMark.Apply(next.gameObject, gameObject, T.WakeDamage, T.WakeSeconds);
            });
        }

        // --- Over time --------------------------------------------------------------------------------------------------------

        void Update()
        {
            Settle();
            if (NetGame.Frozen) return;
            RunLater();
            if (equipped.Length == 0) return;
            if (health.IsDead)
            {
                stored = 0f;
                hurtAt = Time.time;
                return;
            }
            if (waveOwed && health.IsMine) StartWave();
            if (!Authority) return;
            if (Has(SiegePassiveCatalog.SecondSkin)) Rest();
            if (Has(SiegePassiveCatalog.UnseenRecovery) && Time.time >= recoverAt && health.Recoverable > 0f && Stealthed.IsStealthed(gameObject))
            {
                recoverAt = Time.time + T.UnseenTick;
                Healing.Apply(health, T.UnseenHeal * T.UnseenTick, gameObject);
            }
        }

        void Rest()
        {
            bool up = Barrier.IsForReal(gameObject);
            // A hit the barrier took whole never reached his health, but breaking it is damage taken all the same.
            if (!up && Time.time < restedUntil)
            {
                hurtAt = Time.time;
                restedUntil = 0f;
            }
            if (up || Time.time < hurtAt + T.RestSeconds) return;
            restedUntil = Time.time + T.RestBarrierSeconds - 0.1f;
            Barrier.Grant(gameObject, T.RestBarrier, T.RestBarrierSeconds, T.BarrierCap, gameObject);
        }

        // In Update rather than where they were asked for: see OnDamageResolved. One may line up another.
        void RunLater()
        {
            for (int i = 0; i < later.Count;)
            {
                if (Time.time < later[i].At)
                {
                    i++;
                    continue;
                }
                Action run = later[i].Run;
                later.RemoveAt(i);
                if (!health.IsDead) run();
            }
        }

        void After(float seconds, Action run) => later.Add(new Later { At = Time.time + seconds, Run = run });

        bool Ready(int passive, float gap)
        {
            if (readyAt.TryGetValue(passive, out float at) && Time.time < at) return false;
            readyAt[passive] = Time.time + gap;
            return true;
        }

        // --- Paid by the owner ------------------------------------------------------------------------------------------------

        void Cue(int passive, int value)
        {
            if (health.IsMine) Pay(passive, value);
            else if (player != null) NetGame.Instance.SiegeSendPassiveCue(player.OwnerClientId, passive, value);
        }

        void Pay(int passive, int value)
        {
            if (!Has(passive) || health.IsDead) return;
            if (passive == SiegePassiveCatalog.FaithRewarded) Faith.For(gameObject).AddStacks(value);
            else if (passive == SiegePassiveCatalog.SharedRot) ShareRot(SiegeEnemy.Find(value));
        }

        // As a hit of Venom Psalm would.
        void Infect(SiegeEnemy enemy, int stacks)
        {
            if (Stands(enemy) && TryGetComponent(out VenomPsalm spit))
                Festering.Apply(enemy.gameObject, gameObject, GetComponent<Energy>(), spit.RotDuration, spit.RotDamagePerSecond, stacks);
        }

        // --- Shared -------------------------------------------------------------------------------------------------------------

        static bool Stands(SiegeEnemy enemy) => enemy != null && !enemy.Health.IsDead;

        // How many enemies this player's basic attack has hit in the last `seconds`. With the `fallen`, those it killed count
        // too: a swing through a crowd leaves few of them standing.
        int StruckWithin(float seconds, bool fallen = false)
        {
            int count = 0;
            forgotten.Clear();
            foreach (KeyValuePair<Health, float> hit in struck)
            {
                if (Time.time - hit.Value > seconds) forgotten.Add(hit.Key);
                else if (fallen || hit.Key != null && !hit.Key.IsDead) count++;
            }
            foreach (Health gone in forgotten) struck.Remove(gone);
            return count;
        }

        // Area damage that isn't an attack, as the upgrades deal it: it doesn't set off champion effects that wait for a hit.
        void Strike(SiegeEnemy enemy, float damage)
        {
            if (Stands(enemy)) enemy.Health.Strike(Hit.Direct(damage).AsAoe().AsDot(), gameObject, null, trusted: true);
        }

        static List<SiegeEnemy> Near(Vector3 centre, float radius)
        {
            var found = new List<SiegeEnemy>();
            foreach (SiegeEnemy e in SiegeEnemy.All)
                if (Stands(e) && Flat(e.transform.position, centre) <= radius + e.Radius) found.Add(e);
            return found;
        }

        static SiegeEnemy Nearest(Vector3 centre, float radius, Predicate<SiegeEnemy> fits)
        {
            SiegeEnemy nearest = null;
            foreach (SiegeEnemy e in Near(centre, radius))
                if (fits(e) && (nearest == null || Flat(e.transform.position, centre) < Flat(nearest.transform.position, centre))) nearest = e;
            return nearest;
        }

        static float Flat(Vector3 a, Vector3 b)
        {
            a.y = b.y = 0f;
            return Vector3.Distance(a, b);
        }

        // Asked for by the server's copy, it is drawn on every machine; by any other, on that machine alone.
        static void Fx(SiegeFxKind kind, Color color, Vector3 at, float size, float seconds, Vector3 to = default)
        {
            if (SiegeGame.Current != null) SiegeGame.Current.Fx(kind, color, at, size, seconds, to);
        }
    }
}
