using System;
using System.Collections.Generic;
using Anathema.Abilities;
using Anathema.Combat;
using Anathema.Net;
using Anathema.Player;
using UnityEngine;
using C = Anathema.Siege.SiegeItemCatalog;
using M = Anathema.Siege.SiegeEffectTuning;
using T = Anathema.Siege.SiegeTrinketTuning;

namespace Anathema.Siege
{
    // The numbers behind every trinket; the shop's texts are written from them. Their damage counts as ability damage.
    public static class SiegeTrinketTuning
    {
        public const int ChimeEvery = 6, ChimeTargets = 5;
        public const float ChimeDamage = 24f, ChimeRadius = 7f;

        public const float TokenDamage = 35f, TokenSeconds = 5f, TokenGap = 2f;

        // A recast, or an ability that fires in quick succession, counts as one use.
        public const int GlassEvery = 5;
        public const float GlassSeconds = 1.5f, GlassUseGap = 0.5f;

        // The cap is the upgrades' own: barriers share one pool, and a grant with a lower cap would cut down a bigger one.
        public const float CharmBarrier = 1.2f, CharmSeconds = 6f, CharmCap = SiegeBoonTuning.BarrierCap;

        public const float FeatherBelow = 0.3f, FeatherHeal = 0.35f, FeatherGap = 60f;

        public const float CandleGap = 2f, CandleRadius = 6f, CandleHeal = 5f, CandleMend = 2f;

        public const float CoinShare = 0.12f;

        public const float AnkletBonus = 0.25f, AnkletSeconds = 3f;

        public const float VialDamage = 18f;

        public const float WhetstoneDamage = 24f;

        public const float DrumShare = 0.1f, DrumGap = 5f, DrumRadius = 3f;

        public const float IdolShare = 0.08f, IdolRadius = 3f, IdolGap = 1.5f;

        public const float WardBarrier = 6f, WardSeconds = 5f, WardGap = 4f;

        public const int SparkstoneEvery = 5;
        public const float SparkstoneEnergy = 6f;

        public static string Describe(int item)
        {
            switch (item)
            {
                case SiegeItemCatalog.CinderVial: return M.BurnText(VialDamage);
                case SiegeItemCatalog.Whetstone: return M.BleedText(WhetstoneDamage, 0);
                case SiegeItemCatalog.WarDrum: return M.SlamText(DrumShare, DrumGap, DrumRadius);
                case SiegeItemCatalog.ThornIdol: return M.ThornText(IdolShare, IdolRadius);
                case SiegeItemCatalog.WardStone: return M.WardText(WardBarrier, 0f);
                case SiegeItemCatalog.Sparkstone: return M.ChargeText(SparkstoneEvery, SparkstoneEnergy);
                case SiegeItemCatalog.StormChime:
                    return $"Every {ChimeEvery} LMB uses, lightning strikes the {ChimeTargets} enemies nearest your aim point (within {N(ChimeRadius)} m of it and {SiegeReach.Words}): {N(ChimeDamage)} damage.";
                case SiegeItemCatalog.FencersToken:
                    return $"After Q, E or R, your next LMB hit within {N(TokenSeconds)} s deals {N(TokenDamage)} additional damage. Once every {N(TokenGap)} s.";
                case SiegeItemCatalog.SandGlass:
                    return $"Every {GlassEvery} uses of RMB, Q, E, R or Space, the remaining cooldowns of all of them are reduced by {N(GlassSeconds)} s.";
                case SiegeItemCatalog.BoneCharm:
                    return $"Each kill grants you a barrier of {N(CharmBarrier)} health for {N(CharmSeconds)} s, up to {N(CharmCap)} in total.";
                case SiegeItemCatalog.EmberFeather:
                    return $"A hit that leaves you below {P(FeatherBelow)} health restores {P(FeatherHeal)} of your maximum health. Once every {N(FeatherGap)} s.";
                case SiegeItemCatalog.KeepersCandle:
                    return $"Every {N(CandleGap)} s within {N(CandleRadius)} m of the shrine restores {N(CandleHeal)} healable health to you and mends the shrine by {N(CandleMend)}.";
                case SiegeItemCatalog.LuckyCoin:
                    return $"Enemies award you {P(CoinShare)} more gold.";
                case SiegeItemCatalog.SwiftAnklet:
                    return $"Space increases your movement speed by {P(AnkletBonus)} for {N(AnkletSeconds)} s.";
                default: return "";
            }

            static string N(float value) => SiegeBoonCatalog.N(value);
            static string P(float share) => SiegeBoonCatalog.P(share);
        }
    }

    // The special effects of worn items, trinkets and finished ones alike, beside SiegeHero on every machine. Plain bonuses are
    // SiegeStats and need nothing here. What artefacts do is in SiegeTrinkets.Artefacts.cs.
    // The work is split as in SiegeBoons: the server's copy deals damage and heals; the owner's copy shortens
    // cooldowns; every copy counts uses and moves faster, which the owner's prediction and the server must agree on.
    //
    // Two worn items can have the same effect (a finished item keeps its trinket's). They never add up: the strongest is the one that
    // counts, which is the first one worn on that effect's ladder (SiegeEffectTuning).
    //
    // More gold is paid out where the gold is (SiegeHero.Award).
    //
    // Nothing here can run away. Trinkets answer uses, kills and basic hits, their own damage is never a basic hit, and
    // an enemy dies once. An upgrade that waits for any hit (Arc Lightning) may answer a trinket's, at most once per cooldown.
    public partial class SiegeTrinkets : MonoBehaviour, IMoveSpeedModifier
    {
        static readonly Color Storm = new Color(0.65f, 0.7f, 1f), Fire = new Color(1f, 0.55f, 0.2f), Gold = new Color(1f, 0.85f, 0.4f),
                              Bone = new Color(0.9f, 0.86f, 0.7f), Wind = new Color(0.7f, 1f, 0.8f), Star = new Color(0.55f, 0.85f, 1f),
                              Vigil = new Color(1f, 0.9f, 0.6f);

        Health health;
        MouseAim aim;
        SiegeHero hero;
        SiegeBoons boons;
        readonly List<Action> pending = new List<Action>(); // for the next Update: see OnDamageResolved

        int attacks, uses, kills, reaped;
        float lastUse = -999f, primedUntil, tokenReadyAt, featherReadyAt, candleAt, quickUntil, guardUntil, pathsUntil, graceReadyAt, starReadyAt, wardReadyAt, slamReadyAt, thornReadyAt, reapFrom, boneFrom;
        float quickBonus, guard;

        static bool Authority => !NetGame.Online || NetGame.IsHost;

        bool Wears(int item) => hero != null && hero.Items.Wears(item);

        // --- Which of the worn items an effect comes from -------------------------------------------------------------------

        bool Best<E>(E[] ladder, out E effect) where E : struct, ISiegeEffect => M.Find(ladder, Wears, out effect);

        // Space calls the lightning as well.
        bool Leaping(out StormEffect storm)
        {
            foreach (StormEffect row in M.Storms)
                if ((row.Item == C.Worldsplitter || row.Item == C.ThunderstepAnklet) && Wears(row.Item))
                {
                    storm = row;
                    return true;
                }
            storm = default;
            return false;
        }

        // Share of gold from enemies on top of what they pay.
        public float GoldShare => Best(M.Coins, out CoinEffect coin) ? coin.Share : 0f;

        // Server: what the effects add to the hero's numbers right now, under the same caps (SiegeHero).
        public float DamageReduction => (Time.time < guardUntil ? guard : 0f) + SignetGuard + (Commanded ? SiegeArtefactTuning.CommandGuard : 0f);
        public float AttackDamage => Time.time < pathsUntil ? M.PathsBonus : 0f;
        float SignetGuard => Wears(C.MisersSignet) ? Mathf.Min(M.SignetMost, hero.Gold / M.SignetGold * M.SignetStep) : 0f;

        // Server: share of a blow kept off the shrine by whoever guards it. Two of them don't add up either.
        public static float ShrineGuard(Vector3 shrine)
        {
            foreach (NetPlayer player in NetPlayer.All)
                if (player != null && !player.Health.IsDead && player.TryGetComponent(out SiegeTrinkets worn) && worn.Wears(C.SanctuaryPlate)
                    && Flat(player.transform.position, shrine) <= M.Of(M.Vigils, C.SanctuaryPlate).Radius) return M.SanctuaryGuard;
            return 0f;
        }

        void Awake()
        {
            health = GetComponent<Health>();
            aim = GetComponent<MouseAim>();
            hero = GetComponent<SiegeHero>();
            if (TryGetComponent(out boons)) boons.Kill += OnKill;
            Ability.Used += OnUsed;
            Health.DamageResolved += OnDamageResolved;
            ListenForArtefacts();
        }

        void OnDestroy()
        {
            if (boons != null) boons.Kill -= OnKill;
            Ability.Used -= OnUsed;
            Health.DamageResolved -= OnDamageResolved;
            ForgetArtefacts();
        }

        public float MoveSpeedMultiplier => (Time.time < quickUntil ? 1f + quickBonus : 1f) * (Commanded ? 1f + SiegeArtefactTuning.CommandSpeed : 1f);

        // What the HUD writes on a worn item: how far it has counted, how long until it is ready again, or what it gives at the
        // moment. Nothing on one whose effect a stronger item has taken over. The rest of an Ember Feather is known to the
        // server's copy alone, so another machine shows nothing for it.
        public string Readout(int item)
        {
            if (Best(M.Storms, out StormEffect storm) && storm.Item == item) return $"{Mathf.Min(attacks, storm.Every)}/{storm.Every}";
            if (Best(M.Hastes, out HasteEffect haste) && haste.Item == item) return $"{uses % haste.Every}/{haste.Every}";
            if (Best(M.Rebirths, out RebirthEffect rebirth) && rebirth.Item == item) return Time.time < featherReadyAt ? Mathf.CeilToInt(featherReadyAt - Time.time) + " s" : "";
            if (Best(M.Charges, out ChargeEffect charge) && charge.Item == item) return $"{uses % charge.Every}/{charge.Every}";
            if (item == C.BoneKingsCrown) return $"{kills % M.BoneKills}/{M.BoneKills}";
            if (Best(M.Reaps, out ReapEffect reap) && reap.Item == item) return $"{reaped % reap.Every}/{reap.Every}";
            if (item == C.RingOfTwoPaths) return Time.time < pathsUntil ? "+" + SiegeBoonCatalog.P(M.PathsBonus) : "";
            if (item == C.MisersSignet) return SiegeBoonCatalog.P(SignetGuard);
            return ArtefactReadout(item);
        }

        // --- Abilities ----------------------------------------------------------------------------------------------------

        void OnUsed(Ability ability, bool ex)
        {
            if (ability == null || ability.gameObject != gameObject || health.IsDead) return;
            string slot = SiegeBoons.SlotOf(ability);
            if (slot == "LMB")
            {
                // Counted per attack rather than per hit, so a swing through a crowd is one.
                // With nobody in range the lightning stays ready for the next attack.
                if (Best(M.Storms, out StormEffect storm) && ++attacks >= storm.Every && Authority && Chime(storm)) StormSpent();
                return;
            }
            // The Bullgryn's ultimate is on R, and pressing R again only shoves the wall it raised.
            bool shove = ability is Anathema.Abilities.Bullgryn.LivingWall wall && wall.WallShoved;
            if (IsUltimate(slot) && !shove && Wears(C.EndlessHour) && !health.IsReplica) pending.Add(() => Hasten(Forever));
            if (slot == "F") return;

            if (Wears(C.RingOfTwoPaths) && slot != "SPACE") pathsUntil = Time.time + M.PathsSeconds;
            if (slot == "SPACE") Leapt();
            else if (slot != "RMB")
            {
                if (Time.time >= tokenReadyAt && Best(M.Ripostes, out _)) primedUntil = Time.time + T.TokenSeconds;
                if (Authority && Time.time >= graceReadyAt && Best(M.Graces, out GraceEffect grace)) Bless(grace);
                if (Authority && Time.time >= wardReadyAt && Best(M.Wards, out WardEffect ward)) RaiseWard(ward);
                if (Authority && Time.time >= starReadyAt && Best(M.Stars, out StarEffect star)) CallStars(star);
            }
            bool hastens = Best(M.Hastes, out HasteEffect haste), charges = Best(M.Charges, out ChargeEffect charge);
            if (Time.time - lastUse < T.GlassUseGap || !(hastens || charges)) return;
            lastUse = Time.time;
            uses++;
            if (health.IsReplica) return; // cooldowns and energy are the owner's
            // Next frame: an ability may start its own cooldown, or be paid for, only after it has been reported used.
            if (hastens && uses % haste.Every == 0) pending.Add(() => Hasten(haste.Seconds));
            if (charges && uses % charge.Every == 0 && TryGetComponent(out Energy energy)) pending.Add(() => energy.Gain(charge.Energy));
        }

        const float Forever = 1000f; // longer than anything waits

        bool IsUltimate(string slot) => slot == "F" || (hero != null && hero.IsUltimate(SiegeRanks.IndexOf(slot)));

        void Hasten(float seconds)
        {
            foreach (Ability a in GetComponents<Ability>())
                if (!IsUltimate(SiegeBoons.SlotOf(a)) && SiegeBoons.SlotOf(a) != "LMB") a.HastenRecharge(seconds);
        }

        // Space was used.
        void Leapt()
        {
            if (Best(M.Swifts, out SwiftEffect swift))
            {
                quickBonus = swift.Bonus;
                quickUntil = Time.time + swift.Seconds;
                guard = swift.Guard;
                guardUntil = quickUntil;
            }
            if (Authority && Leaping(out StormEffect storm)) Chime(storm);
            if (Authority && Best(M.Frosts, out FrostEffect frost)) Freeze(frost);
        }

        void Freeze(FrostEffect frost)
        {
            Fx(SiegeFxKind.Ring, Star, transform.position, frost.Radius, 0.35f);
            foreach (SiegeEnemy e in Near(transform.position, frost.Radius))
                e.ApplyStatus(NetPlayer.StatusKind.Slow, frost.Seconds, frost.Slow, Vector3.zero, gameObject);
        }

        // Only the server knows whether there was somebody to strike, so it tells the owner, whose HUD counts along.
        void StormSpent()
        {
            attacks = 0;
            if (!health.IsMine && health.Net != null) NetGame.Instance.SiegeSendStorm(health.Net.OwnerClientId);
        }

        // The owner's machine: the lightning has fallen.
        public static void ReceiveStorm()
        {
            if (NetPlayer.Local != null && NetPlayer.Local.TryGetComponent(out SiegeTrinkets worn)) worn.attacks = 0;
        }

        // Was there anybody in range?
        bool Chime(StormEffect storm)
        {
            List<SiegeEnemy> near = SiegeReach.NearAim(gameObject, AimPoint, T.ChimeRadius);
            for (int i = 0; i < near.Count && i < storm.Targets; i++)
            {
                Vector3 at = near[i].transform.position;
                Fx(SiegeFxKind.Beam, Storm, at + Vector3.up * 8f, 0.4f, 0.25f, at);
                Strike(near[i], storm.Damage);
            }
            return near.Count > 0;
        }

        void Bless(GraceEffect grace)
        {
            graceReadyAt = Time.time + M.GraceGap;
            Fx(SiegeFxKind.Ring, Vigil, transform.position, M.GraceRadius, 0.35f);
            HealAround(transform.position, M.GraceRadius, grace.Heal);
        }

        void RaiseWard(WardEffect ward)
        {
            wardReadyAt = Time.time + T.WardGap;
            Fx(SiegeFxKind.Ring, Star, transform.position, ward.Radius > 0f ? ward.Radius : 1.4f, 0.3f);
            Barrier.Grant(gameObject, ward.Barrier, T.WardSeconds, T.CharmCap, gameObject);
            if (ward.Radius <= 0f) return;
            foreach (NetPlayer ally in Allies(transform.position, ward.Radius))
                Barrier.Grant(ally.gameObject, ward.Barrier, T.WardSeconds, T.CharmCap, gameObject);
        }

        // Waits for somebody to fall on, so an ability used far from any enemy doesn't waste it.
        void CallStars(StarEffect star)
        {
            List<SiegeEnemy> near = SiegeReach.NearAim(gameObject, AimPoint, M.StarReach);
            if (near.Count == 0) return;
            starReadyAt = Time.time + M.StarGap;
            // Gathered first: where two stars fall close together, whoever is in between is struck once.
            var struck = new HashSet<SiegeEnemy>();
            for (int i = 0; i < near.Count && i < star.Stars; i++)
            {
                Vector3 at = near[i].transform.position;
                Fx(SiegeFxKind.Beam, Star, at + Vector3.up * 10f, 0.7f, 0.3f, at);
                Fx(SiegeFxKind.Burst, Star, at, M.StarRadius, 0.35f);
                struck.UnionWith(Near(at, M.StarRadius));
            }
            foreach (SiegeEnemy e in struck) Strike(e, star.Damage);
        }

        // --- Hits and kills -----------------------------------------------------------------------------------------------

        // Server, in the middle of a hit being resolved. Whatever answers it waits for the next Update: a second hit on the
        // same victim here could kill it twice.
        void OnDamageResolved(Health victim, float dealt, GameObject source)
        {
            if (!Authority || health.IsDead) return;
            if (victim == health)
            {
                // A hit the mask has answered needs no other rescue.
                if (Undied()) return;
                Prick(dealt, source);
                if (health.Normalized >= T.FeatherBelow || Time.time < featherReadyAt || !Best(M.Rebirths, out RebirthEffect rebirth)) return;
                featherReadyAt = Time.time + rebirth.Gap;
                pending.Add(() => Rekindle(rebirth));
                return;
            }
            if (source != gameObject) return;
            ArtefactsOnDealt(victim, dealt);
            WoundsOnDealt(victim, dealt);
            Slam(victim);
            if (!victim.ResolvingBasic || Time.time >= primedUntil || !Best(M.Ripostes, out RiposteEffect riposte)) return;
            if (!victim.TryGetComponent(out SiegeEnemy struck)) return;
            primedUntil = 0f;
            tokenReadyAt = Time.time + T.TokenGap;
            pending.Add(() =>
            {
                if (struck == null) return;
                Vector3 at = struck.transform.position;
                Fx(SiegeFxKind.Ring, Gold, at, riposte.Splash > 0f ? M.RiposteRadius : struck.Radius + 0.8f, 0.25f);
                Strike(struck, riposte.Damage);
                if (riposte.Splash <= 0f) return;
                foreach (SiegeEnemy e in Near(at, M.RiposteRadius))
                    if (e != struck) Strike(e, riposte.Splash);
            });
        }

        void Rekindle(RebirthEffect rebirth)
        {
            if (health.IsDead) return;
            Fx(SiegeFxKind.Burst, Fire, transform.position, rebirth.Radius, 0.5f);
            health.HealPermanent(health.Max * rebirth.Heal, gameObject);
            if (rebirth.Item == C.Sunheart)
                foreach (NetPlayer ally in Allies(transform.position, rebirth.Radius)) ally.Health.HealPermanent(ally.Health.Max * M.SunAllies, gameObject);
            if (rebirth.Damage <= 0f) return;
            foreach (SiegeEnemy e in Near(transform.position, rebirth.Radius)) Strike(e, rebirth.Damage);
        }

        // Every machine, so the HUD can count along. The server gets here in the middle of a hit being resolved: what touches
        // other enemies waits.
        void OnKill(Vector3 at)
        {
            if (health.IsDead) return;
            if (Best(M.Reaps, out ReapEffect reap) && Time.time >= reapFrom && ++reaped % reap.Every == 0)
            {
                reapFrom = Time.time + M.ReapRest;
                if (!health.IsReplica) pending.Add(() => Hasten(reap.Seconds));
            }
            if (!Best(M.Bones, out BonesEffect bones)) return;
            bool wave = Wears(C.BoneKingsCrown) && Time.time >= boneFrom && ++kills % M.BoneKills == 0;
            if (wave) boneFrom = Time.time + M.BoneRest;
            if (!Authority) return;
            Fx(SiegeFxKind.Beam, Bone, at + Vector3.up, 0.15f, 0.25f, transform.position + Vector3.up);
            Barrier.Grant(gameObject, bones.Barrier, bones.Seconds, T.CharmCap, gameObject);
            if (bones.Heal > 0f) Mend(health, bones.Heal);
            if (wave) pending.Add(BoneWave);
        }

        void BoneWave()
        {
            if (health.IsDead) return;
            Fx(SiegeFxKind.Burst, Bone, transform.position, M.BoneRadius, 0.45f);
            foreach (SiegeEnemy e in Near(transform.position, M.BoneRadius)) Strike(e, M.BoneDamage);
        }

        // --- Over time ----------------------------------------------------------------------------------------------------

        void Update()
        {
            if (NetGame.Frozen) return;
            // An answer may line up another one, so this takes them one by one.
            while (pending.Count > 0)
            {
                Action run = pending[0];
                pending.RemoveAt(0);
                run();
            }
            if (Authority) TendCandle();
            UpdateArtefacts();
        }

        void TendCandle()
        {
            if (Time.time < candleAt || health.IsDead || !Best(M.Vigils, out VigilEffect vigil)) return;
            SiegeGame game = SiegeGame.Current;
            if (game == null || game.Shrine == null || Flat(transform.position, game.Shrine.transform.position) > vigil.Radius) return;
            candleAt = Time.time + T.CandleGap;
            if (vigil.Allies) HealAround(game.Shrine.transform.position, vigil.Radius, vigil.Heal);
            else if (health.Recoverable > 0f) Mend(health, vigil.Heal);
            // Only while it is being fought for: a fallen shrine stays fallen.
            if (game.Stage == SiegeStage.Wave && game.Shrine.Current > 0f) game.Shrine.Set(game.Shrine.Current + vigil.Mend);
        }

        // --- Shared -------------------------------------------------------------------------------------------------------

        // The wearer and their allies within the circle. Whoever has nothing to get back is left alone, or a heal that restores
        // nothing would still set off whatever answers healing.
        void HealAround(Vector3 centre, float radius, float amount, bool share = false)
        {
            if (health.Recoverable > 0f && Flat(transform.position, centre) <= radius) Mend(health, amount, share);
            foreach (NetPlayer ally in Allies(centre, radius))
                if (ally.Health.Recoverable > 0f) Mend(ally.Health, amount, share);
        }

        // `share` as in Health.Heal.
        void Mend(Health target, float amount, bool share = false)
        {
            bool before = ownDoing;
            ownDoing = true;
            try { Healing.Apply(target, amount, gameObject, share); }
            finally { ownDoing = before; }
        }

        // The wearer's standing teammates within the circle, the wearer left out.
        IEnumerable<NetPlayer> Allies(Vector3 centre, float radius)
        {
            foreach (NetPlayer ally in NetPlayer.All)
                if (ally != null && ally.gameObject != gameObject && !ally.Health.IsDead && ally.Health.Team == health.Team
                    && Flat(ally.transform.position, centre) <= radius) yield return ally;
        }

        // Area damage that isn't an attack, as the upgrades deal it: it doesn't set off champion effects that wait for a hit.
        void Strike(SiegeEnemy enemy, float damage) => Strike(enemy, Hit.Direct(damage));

        void Strike(SiegeEnemy enemy, Hit hit)
        {
            if (enemy == null || enemy.Health.IsDead) return;
            bool before = ownDoing;
            ownDoing = true;
            try { enemy.Health.Strike(hit.AsAoe().AsDot(), gameObject, null, trusted: true); }
            finally { ownDoing = before; }
        }

        static List<SiegeEnemy> Near(Vector3 centre, float radius)
        {
            var found = new List<SiegeEnemy>();
            foreach (SiegeEnemy e in SiegeEnemy.All)
                if (e != null && !e.Health.IsDead && Flat(e.transform.position, centre) <= radius + e.Radius) found.Add(e);
            found.Sort((a, b) => Flat(a.transform.position, centre).CompareTo(Flat(b.transform.position, centre)));
            return found;
        }

        static float Flat(Vector3 a, Vector3 b)
        {
            a.y = b.y = 0f;
            return Vector3.Distance(a, b);
        }

        // Another player's comes with their input, not from this machine's mouse.
        Vector3 AimPoint => health.IsReplica && health.Net != null ? health.Net.ReplicaAimPoint : aim != null ? aim.AimPoint : transform.position;

        static void Fx(SiegeFxKind kind, Color color, Vector3 at, float size, float seconds, Vector3 to = default)
        {
            if (SiegeGame.Current != null) SiegeGame.Current.Fx(kind, color, at, size, seconds, to);
        }
    }
}
