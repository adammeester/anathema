using System;
using System.Collections.Generic;
using Anathema.Abilities;
using Anathema.Combat;
using Anathema.Net;
using Anathema.Player;
using UnityEngine;
using T = Anathema.Siege.SiegeBoonTuning;

namespace Anathema.Siege
{
    // The upgrades one player has taken this run, and what they do. On that player's object on every machine: the same
    // abilities are seen being used everywhere (Ability.Used), every copy is told of its player's kills (Killed), and each
    // acts only on what it decides.
    //   - The server's copy: damage, healing, barriers, status effects and the damage scales.
    //   - The owner's copy: cooldown reductions and resets.
    //   - Every copy: movement speed and the cooldown scale, which must agree between the two, and the counts of kills.
    // The cards that change an ability's own numbers are applied by SiegeHero, on every copy, together with the ranks.
    public class SiegeBoons : MonoBehaviour, IMoveSpeedModifier
    {
        readonly List<int> taken = new List<int>();
        readonly float[] readyAt = new float[SiegeBoonCatalog.All.Count]; // per upgrade: when it may trigger again
        readonly List<(float at, Action run)> pending = new List<(float, Action)>();

        Health health;
        MouseAim aim;
        int basicAttacks;
        float tranceUntil, quickUntil, bastionUntil;
        int spree;
        float spreeUntil;
        bool exploding; // Volatile Remains is dealing its damage: what it kills goes off too, but only near the hero (SiegeReach)

        public IReadOnlyList<int> Taken => taken; // in the order taken, repeats for stacks

        public int Count(int id)
        {
            int n = 0;
            foreach (int t in taken) if (t == id) n++;
            return n;
        }

        bool Has(int id) => taken.Contains(id);

        // What each further stack adds.
        float Stacked(int id, float first, float further) => first + further * (Count(id) - 1);

        static bool Authority => !NetGame.Online || NetGame.IsHost;

        void Awake()
        {
            health = GetComponent<Health>();
            aim = GetComponent<MouseAim>();
            Ability.Used += OnUsed;
            Health.DamageResolved += OnDamageResolved;
        }

        void OnDestroy()
        {
            Ability.Used -= OnUsed;
            Health.DamageResolved -= OnDamageResolved;
        }

        public void Take(int boon)
        {
            SiegeBoon known = SiegeBoonCatalog.Get(boon);
            if (known == null || Count(boon) >= known.MaxStacks) return;
            taken.Add(boon);
            if (TryGetComponent(out SiegeHero hero)) hero.Refresh();
        }

        // What these upgrades leave of an ability's cooldown. SiegeHero applies it together with levels and equipment.
        public float CooldownScale(Ability ability)
        {
            float scale = Has(SiegeBoonCatalog.PractisedHands) && (SlotOf(ability) == "Q" || SlotOf(ability) == "E")
                ? 1f - Stacked(SiegeBoonCatalog.PractisedHands, T.HandsCut, T.HandsStack) : 1f;
            string name = ability.GetType().Name;
            foreach (int id in taken)
                foreach (SiegeChange change in SiegeBoonCatalog.Get(id).Changes)
                    if (change.IsCooldown && change.Ability == name) scale *= 1f + change.Amount;
            return scale;
        }

        // What the cards taken make of one number of an ability: its own value times `scale`, plus `add`. Shares compound,
        // so no number of stacks takes one down to nothing.
        public void ChangeTo(string ability, string field, out float scale, out float add)
        {
            scale = 1f;
            add = 0f;
            foreach (int id in taken)
                foreach (SiegeChange change in SiegeBoonCatalog.Get(id).Changes)
                {
                    if (change.Field != field || change.Ability != ability) continue;
                    if (change.Share) scale *= 1f + change.Amount;
                    else add += change.Amount;
                }
        }

        // Server: everything on a timer starts the wave ready.
        public void WaveStarted() => Array.Clear(readyAt, 0, readyAt.Length);

        // --- Standing effects -------------------------------------------------------------------------------------------

        // Server: how much of a hit on this player goes through.
        public float TakenScale(GameObject source)
        {
            float scale = 1f;
            if (Time.time < bastionUntil) scale *= 1f - T.BastionTaken;
            if (Time.time < tranceUntil) scale *= 1f - T.TranceTaken;
            if (Has(SiegeBoonCatalog.GlassOath)) scale *= 1f + T.OathTaken;
            return scale;
        }

        // Server: how much harder `source` hits this enemy, which is being hit right now.
        public static float DealtScale(GameObject source, SiegeEnemy victim) => victim != null ? DealtScale(source, victim.Health, victim) : 1f;

        // The same for any victim. `enemy` is null for a player, whom two of them can make each other's in a duel, and
        // for a gate: nothing slows, staggers or makes an elite of it, but what counts against anything counts against it.
        public static float DealtScale(GameObject source, Health victim, SiegeEnemy enemy)
        {
            return source != null && victim != null && source.TryGetComponent(out SiegeBoons boons) ? boons.DealtTo(victim, enemy) : 1f;
        }

        // Some of these are for the basic attack and some for abilities, which here means everything else: damage over time
        // and what the upgrades deal themselves as well.
        float DealtTo(Health victim, SiegeEnemy enemy)
        {
            float scale = Time.time < tranceUntil ? 1f + T.TranceDealt : 1f;
            if (victim.ResolvingBasic)
            {
                if (victim != null && Has(SiegeBoonCatalog.Opportunist) && Hindered(victim.gameObject)) scale *= 1f + Stacked(SiegeBoonCatalog.Opportunist, T.OpportunistBonus, T.OpportunistStack);
                return scale * (1f + Spree * T.SpreeBonus);
            }
            if (enemy != null && Has(SiegeBoonCatalog.BreakersEye))
            {
                if (enemy.IsBoss && enemy.Staggered) scale *= 1f + T.BreakerStaggered;
                if (enemy.Elite) scale *= 1f + T.BreakerElite;
            }
            return scale * StandingDealtScale(false);
        }

        // The part of it that holds against anything, at any time (SiegeHero.StandingDealtScale).
        public float StandingDealtScale(bool basic) => !basic && Has(SiegeBoonCatalog.GlassOath) ? 1f + T.OathDealt : 1f;

        static bool Hindered(GameObject enemy) =>
            Stunned.HasStun(enemy) || Rooted.IsRooted(enemy) || Slowed.Multiplier(enemy) < 0.999f;

        // Read by the owner's prediction and by the server's movement: both started the timer at the same use. A kill can't
        // do this: the owner hears of it later than the server, and would be pulled back for the difference.
        public float MoveSpeedMultiplier => Time.time < quickUntil ? 1f + T.StepBonus : 1f;

        // --- Abilities ----------------------------------------------------------------------------------------------------

        // The key an ability sits on, as SiegeBoon.Slot names it.
        public static string SlotOf(Ability ability) => ability.KeyLabel.ToUpperInvariant();

        void OnUsed(Ability ability, bool ex)
        {
            if (taken.Count == 0 || ability == null || ability.gameObject != gameObject || health.IsDead) return;
            switch (SlotOf(ability))
            {
                case "LMB": BasicAttackUsed(); break;
                case "RMB":
                    if (Triggers(SiegeBoonCatalog.ShardRing)) Shards();
                    if (Triggers(SiegeBoonCatalog.EchoingBlast)) Echo();
                    break;
                case "Q":
                    if (Triggers(SiegeBoonCatalog.BurningGround)) Burn();
                    Quicken();
                    break;
                case "E":
                    if (Triggers(SiegeBoonCatalog.WintersGrasp, T.GraspGap)) Grasp();
                    if (Triggers(SiegeBoonCatalog.FrostWave)) Chill();
                    Quicken();
                    break;
                case "R":
                    if (Triggers(SiegeBoonCatalog.Aftershock)) Quake();
                    if (Triggers(SiegeBoonCatalog.Skyfall)) Strikes();
                    Quicken();
                    break;
                case "SPACE":
                    if (Has(SiegeBoonCatalog.LastBastion)) bastionUntil = Time.time + T.BastionSeconds;
                    if (Triggers(SiegeBoonCatalog.ThornBurst)) Thorns();
                    if (Triggers(SiegeBoonCatalog.Repulse)) Shove();
                    break;
                case "F": UltimateUsed(); break;
            }
            if (IsEx(ability, ex)) ExUsed();
        }

        // Some basic attacks borrow the EX flag to show an empowered swing; those have no EX to pay for. One EX lives in a
        // component of its own, named by the ability it belongs to.
        bool IsEx(Ability ability, bool ex)
        {
            if (ex && (SlotOf(ability) != "LMB" || ability.ExCost > 0f)) return true;
            foreach (Ability other in GetComponents<Ability>())
                if (other.ExSibling == ability) return true;
            return false;
        }

        // Server: is this upgrade owned and off its own cooldown? Starts that cooldown if so.
        bool Triggers(int id, float gap = T.TriggerGap)
        {
            if (!Authority || !Has(id) || Time.time < readyAt[id]) return false;
            readyAt[id] = Time.time + gap;
            return true;
        }

        void Quicken()
        {
            if (Has(SiegeBoonCatalog.Quickstep)) quickUntil = Time.time + T.StepSeconds;
        }

        // Counted per attack rather than per hit, so a swing through a crowd doesn't reach the next step on its own.
        void BasicAttackUsed()
        {
            basicAttacks++;
            if (Authority && Has(SiegeBoonCatalog.RendingWave) && basicAttacks % T.WaveEvery == 0)
                Sweep(SiegeBoonCatalog.RendingWave, T.WaveLength, T.WaveWidth, Stacked(SiegeBoonCatalog.RendingWave, T.WaveDamage, T.WaveStack));
            if (Authority && Has(SiegeBoonCatalog.ReapersCircle) && basicAttacks % T.ReapEvery == 0) Reap();
            if (Has(SiegeBoonCatalog.KineticFlow) && basicAttacks % T.FlowEvery == 0) Hasten(T.FlowSeconds);
        }

        // Cooldowns run on the owner's machine.
        void Hasten(float seconds)
        {
            if (health.IsReplica) return;
            foreach (Ability a in GetComponents<Ability>())
                if (SlotOf(a) == "Q" || SlotOf(a) == "E" || SlotOf(a) == "R") a.HastenRecharge(seconds);
        }

        void UltimateUsed()
        {
            if (Has(SiegeBoonCatalog.BattleTrance))
            {
                tranceUntil = Time.time + T.TranceSeconds;
                if (Authority) Fx(SiegeBoonCatalog.BattleTrance, SiegeFxKind.Ring, transform.position, 3f, 0.5f);
            }
            // Once the ultimate's own blow is over, or it would snap its victims out of their panic.
            if (Triggers(SiegeBoonCatalog.Dread)) After(0f, Terrify);
            if (!Has(SiegeBoonCatalog.Overflow)) return;
            if (Authority) Fx(SiegeBoonCatalog.Overflow, SiegeFxKind.Burst, transform.position, 2f, 0.5f);
            if (health.IsReplica) return; // cooldowns run on the owner's machine
            foreach (Ability a in GetComponents<Ability>())
                if (SlotOf(a) != "F" && SlotOf(a) != "LMB") a.HastenRecharge(1000f); // spent charges too
        }

        void ExUsed()
        {
            if (Triggers(SiegeBoonCatalog.SpellWard, T.WardGap))
            {
                float amount = Stacked(SiegeBoonCatalog.SpellWard, T.WardAmount, T.WardStack);
                Barrier.Grant(gameObject, amount, T.WardSeconds, T.BarrierCap, gameObject);
            }
            if (Triggers(SiegeBoonCatalog.KeepersCovenant, T.CovenantGap)) Covenant();
        }

        // --- Kills --------------------------------------------------------------------------------------------------------

        // For the effects of worn items (SiegeTrinkets), under the same rules as Killed.
        public event Action<Vector3> Kill;

        // Kills in a row that Killing Spree counts, 0 once it has lapsed.
        public int Spree => Time.time < spreeUntil ? spree : 0;

        // Every machine: this player dealt the killing blow to an enemy at `at`. Whatever dealt it counts, the upgrades' own
        // damage included, which is how one explosion sets off the next. That can't run away: an enemy dies once.
        // The server gets here in the middle of a hit being resolved, so anything that touches other enemies waits. Only it
        // knows whether that hit was a `basic` attack, so only what it decides may ask.
        public void Killed(Vector3 at, bool basic = false)
        {
            Kill?.Invoke(at);
            if (Has(SiegeBoonCatalog.KillingSpree))
            {
                int before = Spree;
                spree = Mathf.Min(before + 1, T.SpreeMost);
                spreeUntil = Time.time + T.SpreeSeconds;
                if (Authority && before < T.SpreeMost && spree == T.SpreeMost) Fx(SiegeBoonCatalog.KillingSpree, SiegeFxKind.Ring, transform.position, 2.5f, 0.4f);
            }
            if (Has(SiegeBoonCatalog.Momentum)) Hasten(T.MomentumSeconds);
            if (!Authority) return;

            if (basic && Has(SiegeBoonCatalog.GrimHarvest)) Healing.Apply(health, Stacked(SiegeBoonCatalog.GrimHarvest, T.HarvestHeal, T.HarvestStack), gameObject);
            if (!basic && Has(SiegeBoonCatalog.VolatileRemains) && (!exploding || SiegeReach.Within(gameObject, at))) After(T.RemainsDelay, () => Explode(at));
        }

        // --- What they do (server) ------------------------------------------------------------------------------------------

        void Shards()
        {
            Fx(SiegeBoonCatalog.ShardRing, SiegeFxKind.Burst, transform.position, T.ShardRadius, 0.35f);
            Hit hit = Hit.Direct(Stacked(SiegeBoonCatalog.ShardRing, T.ShardDamage, T.ShardStack));
            foreach (SiegeEnemy e in Within(transform.position, T.ShardRadius)) Strike(e, hit);
        }

        // The aim point is taken now, so the blast punishes whoever was there rather than following the cursor.
        void Echo()
        {
            Vector3 at = transform.position + Vector3.ClampMagnitude(ToAim(), T.EchoReach);
            Fx(SiegeBoonCatalog.EchoingBlast, SiegeFxKind.Ground, at, T.EchoRadius, T.EchoDelay);
            After(T.EchoDelay, () =>
            {
                Fx(SiegeBoonCatalog.EchoingBlast, SiegeFxKind.Burst, at, T.EchoRadius, 0.4f);
                foreach (SiegeEnemy e in Within(at, T.EchoRadius)) Strike(e, Hit.Direct(T.EchoDamage));
            });
        }

        void Burn()
        {
            Vector3 at = transform.position;
            Hit hit = Hit.Direct(Stacked(SiegeBoonCatalog.BurningGround, T.BurnDamage, T.BurnStack));
            Fx(SiegeBoonCatalog.BurningGround, SiegeFxKind.Ground, at, T.BurnRadius, T.BurnSeconds);
            int ticks = Mathf.RoundToInt(T.BurnSeconds / T.BurnTick);
            for (int i = 1; i <= ticks; i++)
                After(i * T.BurnTick, () =>
                {
                    foreach (SiegeEnemy e in Within(at, T.BurnRadius)) Strike(e, hit);
                });
        }

        void Chill()
        {
            Fx(SiegeBoonCatalog.FrostWave, SiegeFxKind.Ring, transform.position, T.FrostRadius, 0.4f);
            Hit hit = Hit.Direct(T.FrostDamage).WithSlow(Stacked(SiegeBoonCatalog.FrostWave, T.FrostSeconds, T.FrostStack), T.FrostSlow);
            foreach (SiegeEnemy e in Within(transform.position, T.FrostRadius)) Strike(e, hit);
        }

        void Grasp()
        {
            Fx(SiegeBoonCatalog.WintersGrasp, SiegeFxKind.Burst, transform.position, T.GraspRadius, 0.5f);
            foreach (SiegeEnemy e in Within(transform.position, T.GraspRadius)) Strike(e, Hit.Direct(T.GraspDamage).WithRoot(T.GraspSeconds));
        }

        void Quake() => Sweep(SiegeBoonCatalog.Aftershock, T.QuakeLength, T.QuakeWidth, Stacked(SiegeBoonCatalog.Aftershock, T.QuakeDamage, T.QuakeStack));

        // Everything along a line from the player toward their aim.
        void Sweep(int boon, float length, float width, float damage)
        {
            Vector3 from = transform.position;
            Vector3 direction = ToAim().normalized;
            HazardSpec line = HazardSpec.Line(from, direction, length, width, 0f);
            Fx(boon, SiegeFxKind.Beam, from + Vector3.up * 0.4f, width, 0.3f, from + direction * length + Vector3.up * 0.4f);
            foreach (SiegeEnemy e in SiegeEnemy.All.ToArray())
                if (Alive(e) && line.Contains(e.transform.position, e.Radius)) Strike(e, Hit.Direct(damage));
        }

        void Strikes()
        {
            List<SiegeEnemy> near = SiegeReach.NearAim(gameObject, transform.position + ToAim(), T.SkyRadius);
            for (int i = 0; i < near.Count && i < T.SkyTargets; i++)
            {
                Vector3 at = near[i].transform.position;
                Fx(SiegeBoonCatalog.Skyfall, SiegeFxKind.Beam, at + Vector3.up * 9f, 0.5f, 0.3f, at);
                Strike(near[i], Hit.Direct(T.SkyDamage).WithStun(T.SkyStun));
            }
        }

        void Shove()
        {
            Vector3 from = transform.position;
            Fx(SiegeBoonCatalog.Repulse, SiegeFxKind.Ring, from, T.RepulseRadius, 0.3f);
            foreach (SiegeEnemy e in Within(from, T.RepulseRadius))
            {
                Vector3 away = e.transform.position - from;
                away.y = 0f;
                if (away.sqrMagnitude < 0.01f) away = transform.forward;
                Strike(e, Hit.Direct(T.RepulseDamage).WithKnockback(away.normalized, T.RepulseDistance, 0.25f));
            }
        }

        void Reap()
        {
            Fx(SiegeBoonCatalog.ReapersCircle, SiegeFxKind.Ring, transform.position, T.ReapRadius, 0.3f);
            int struck = 0;
            foreach (SiegeEnemy e in Within(transform.position, T.ReapRadius))
                if (Strike(e, Hit.Direct(T.ReapDamage))) struck++;
            Healing.Apply(health, Mathf.Min(struck * T.ReapHeal, T.ReapHealMax), gameObject);
        }

        void Covenant()
        {
            Fx(SiegeBoonCatalog.KeepersCovenant, SiegeFxKind.Ring, transform.position, T.CovenantRadius, 0.6f);
            Bless(gameObject);
            foreach (NetPlayer ally in NetPlayer.All)
                if (ally != null && ally.gameObject != gameObject && ally.Health.Team == health.Team && Flat(ally.transform.position, transform.position) <= T.CovenantRadius)
                    Bless(ally.gameObject);
            // The same for every champion, whatever their healing: nobody should need a healer to keep the shrine standing.
            MendShrine(T.CovenantMend);

            void Bless(GameObject target) => Barrier.Grant(target, T.CovenantBarrier, T.CovenantSeconds, T.BarrierCap, gameObject);
        }

        // Only while it is being fought for: a fallen shrine stays fallen.
        static void MendShrine(float amount)
        {
            SiegeGame game = SiegeGame.Current;
            if (game == null || game.Shrine == null || game.Stage != SiegeStage.Wave || game.Shrine.Current <= 0f) return;
            game.Shrine.Set(game.Shrine.Current + amount);
        }

        // A boss is left out: fleeing would break its channel and stagger it.
        void Terrify()
        {
            Fx(SiegeBoonCatalog.Dread, SiegeFxKind.Ring, transform.position, T.DreadRadius, 0.4f);
            foreach (SiegeEnemy e in Within(transform.position, T.DreadRadius))
                if (!e.IsBoss) Panicked.Apply(e.gameObject, gameObject, T.DreadSeconds);
        }

        void Explode(Vector3 at)
        {
            Fx(SiegeBoonCatalog.VolatileRemains, SiegeFxKind.Burst, at, T.RemainsRadius, 0.35f);
            exploding = true;
            try { foreach (SiegeEnemy e in Within(at, T.RemainsRadius)) Strike(e, Hit.Direct(T.RemainsDamage)); }
            finally { exploding = false; }
        }

        // Runs in the middle of a hit being resolved, so damage in answer to it waits for the next Update: a second hit on
        // the same victim here could kill it twice.
        void OnDamageResolved(Health victim, float dealt, GameObject source)
        {
            if (taken.Count == 0 || !Authority || dealt <= 0f || source != gameObject || !victim.ResolvingBasic || !victim.TryGetComponent(out SiegeEnemy struck)) return;

            if (Has(SiegeBoonCatalog.BloodRite) && health.Normalized < T.RiteBelow)
                Healing.Apply(health, dealt * Stacked(SiegeBoonCatalog.BloodRite, T.RiteShare, T.RiteStack), gameObject, share: true);

            // Holds its charge until there is somebody to jump to.
            if (!Has(SiegeBoonCatalog.ArcLightning) || Time.time < readyAt[SiegeBoonCatalog.ArcLightning]) return;
            Vector3 from = struck.transform.position;
            List<SiegeEnemy> near = Within(from, T.ArcRadius, struck);
            if (near.Count == 0 || !Triggers(SiegeBoonCatalog.ArcLightning, T.ArcGap)) return;
            After(0f, () => Arc(from, near));
        }

        void Arc(Vector3 from, List<SiegeEnemy> near)
        {
            int most = T.ArcTargets + T.ArcStack * (Count(SiegeBoonCatalog.ArcLightning) - 1);
            foreach (SiegeEnemy e in near)
            {
                if (!Alive(e)) continue;
                Fx(SiegeBoonCatalog.ArcLightning, SiegeFxKind.Beam, from + Vector3.up, 0.25f, 0.25f, e.transform.position + Vector3.up);
                Strike(e, Hit.Direct(T.ArcDamage));
                if (--most == 0) break;
            }
        }

        void Thorns()
        {
            Fx(SiegeBoonCatalog.ThornBurst, SiegeFxKind.Burst, transform.position, T.ThornRadius, 0.35f);
            Hit hit = Hit.Direct(T.ThornDamage).WithSlow(T.ThornSeconds, T.ThornSlow);
            foreach (SiegeEnemy e in Within(transform.position, T.ThornRadius)) Strike(e, hit);
        }

        void Update()
        {
            if (!Authority || NetGame.Frozen) return;

            // An effect may line up another one, so this doesn't enumerate the list.
            for (int i = 0; i < pending.Count;)
            {
                if (Time.time < pending[i].at)
                {
                    i++;
                    continue;
                }
                Action run = pending[i].run;
                pending.RemoveAt(i);
                run();
            }
        }

        // --- Shared -----------------------------------------------------------------------------------------------------------

        void After(float seconds, Action run) => pending.Add((Time.time + seconds, run));

        // Counts as area damage that isn't an attack: it sets off neither champion effects that wait for the next hit nor the
        // upgrades that answer a hit of the basic attack.
        bool Strike(SiegeEnemy enemy, Hit hit)
        {
            if (!Alive(enemy)) return false;
            bool landed = false;
            enemy.Health.Strike(hit.AsAoe().AsDot(), gameObject, result => landed = result, trusted: true);
            return landed;
        }

        static bool Alive(SiegeEnemy enemy) => enemy != null && !enemy.Health.IsDead;

        // Living enemies whose body reaches into the circle, nearest first. A list of its own: enemies leave SiegeEnemy.All
        // as they die.
        static List<SiegeEnemy> Within(Vector3 centre, float radius, SiegeEnemy except = null)
        {
            var found = new List<SiegeEnemy>();
            foreach (SiegeEnemy e in SiegeEnemy.All)
                if (Alive(e) && e != except && Flat(e.transform.position, centre) <= radius + e.Radius) found.Add(e);
            found.Sort((a, b) => Flat(a.transform.position, centre).CompareTo(Flat(b.transform.position, centre)));
            return found;
        }

        static float Flat(Vector3 a, Vector3 b)
        {
            a.y = b.y = 0f;
            return Vector3.Distance(a, b);
        }

        // From the player to their aim point, never zero. Another player's comes with their input, not from this mouse.
        Vector3 ToAim()
        {
            Vector3 to = Vector3.zero;
            if (health.IsReplica && health.Net != null) to = health.Net.ReplicaAimPoint - transform.position;
            else if (aim != null) to = aim.AimPoint - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude > 0.01f) return to;
            to = aim != null ? aim.AimDirection : transform.forward;
            to.y = 0f;
            return to.sqrMagnitude > 0.0001f ? to.normalized : Vector3.forward;
        }

        void Fx(int boon, SiegeFxKind kind, Vector3 at, float size, float seconds, Vector3 to = default)
        {
            if (SiegeGame.Current != null) SiegeGame.Current.Fx(kind, SiegeBoonCatalog.Get(boon).Tint, at, size, seconds, to);
        }
    }
}
