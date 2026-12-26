using System;
using System.Collections.Generic;
using Anathema.Abilities;
using Anathema.Combat;
using Anathema.Net;
using Anathema.Player;
using UnityEngine;
using T = Anathema.Siege.SiegeTrinketTuning;

namespace Anathema.Siege
{
    // The numbers behind every trinket; the shop's texts are written from them. Their damage counts as ability damage.
    public static class SiegeTrinketTuning
    {
        public const int ChimeEvery = 6, ChimeTargets = 3;
        public const float ChimeDamage = 24f, ChimeRadius = 7f;

        public const float TokenDamage = 35f, TokenSeconds = 5f, TokenGap = 2f;

        // A recast, or an ability that fires in quick succession, counts as one use.
        public const int GlassEvery = 5;
        public const float GlassSeconds = 1.5f, GlassUseGap = 0.5f;

        // The cap is the upgrades' own: barriers share one pool, and a grant with a lower cap would cut down a bigger one.
        public const float CharmBarrier = 6f, CharmSeconds = 6f, CharmCap = SiegeBoonTuning.BarrierCap;

        public const float FeatherBelow = 0.3f, FeatherHeal = 0.35f, FeatherGap = 60f;

        public const float CandleGap = 2f, CandleRadius = 6f, CandleHeal = 5f, CandleMend = 2f;

        public const float CoinShare = 0.12f;

        public const float AnkletBonus = 0.25f, AnkletSeconds = 3f;

        public static string Describe(int item)
        {
            switch (item)
            {
                case SiegeItemCatalog.StormChime:
                    return $"Every {ChimeEvery} LMB uses, lightning strikes the {ChimeTargets} enemies nearest your aim point (within {N(ChimeRadius)} m): {N(ChimeDamage)} damage.";
                case SiegeItemCatalog.FencersToken:
                    return $"After Q, E or R, your next LMB hit within {N(TokenSeconds)} s deals {N(TokenDamage)} additional damage. Once every {N(TokenGap)} s.";
                case SiegeItemCatalog.SandGlass:
                    return $"Every {GlassEvery} uses of RMB, Q, E, R or Space, the remaining cooldowns of all of them are reduced by {N(GlassSeconds)} s.";
                case SiegeItemCatalog.BoneCharm:
                    return $"Each kill grants you a {N(CharmBarrier)} health barrier for {N(CharmSeconds)} s, up to {N(CharmCap)} in total.";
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

    // The special effects of worn items, beside SiegeHero on every machine. Plain bonuses are SiegeStats and need nothing here.
    // The work is split as in SiegeBoons: the server's copy deals damage, heals and pays gold; the owner's copy shortens
    // cooldowns; every copy counts uses and moves faster, which the owner's prediction and the server must agree on.
    //
    // Nothing here can run away. Trinkets answer uses, kills, gold and basic hits, their own damage is never a basic hit, and
    // an enemy dies once. An upgrade that waits for any hit (Arc Lightning) may answer a trinket's, at most once per cooldown.
    public class SiegeTrinkets : MonoBehaviour, IMoveSpeedModifier
    {
        static readonly Color Storm = new Color(0.65f, 0.7f, 1f), Fire = new Color(1f, 0.55f, 0.2f), Gold = new Color(1f, 0.85f, 0.4f),
                              Bone = new Color(0.9f, 0.86f, 0.7f), Wind = new Color(0.7f, 1f, 0.8f);

        Health health;
        MouseAim aim;
        SiegeHero hero;
        SiegeBoons boons;
        readonly List<Action> pending = new List<Action>(); // for the next Update: see OnDamageResolved

        int attacks, uses;
        float lastUse = -999f, primedUntil, tokenReadyAt, featherReadyAt, candleAt, quickUntil, coinOwed;

        static bool Authority => !NetGame.Online || NetGame.IsHost;

        bool Wears(int item) => hero != null && hero.Items.Wears(item);

        void Awake()
        {
            health = GetComponent<Health>();
            aim = GetComponent<MouseAim>();
            hero = GetComponent<SiegeHero>();
            if (TryGetComponent(out boons)) boons.Kill += OnKill;
            Ability.Used += OnUsed;
            Health.DamageResolved += OnDamageResolved;
            SiegeHero.Gained += OnGained;
        }

        void OnDestroy()
        {
            if (boons != null) boons.Kill -= OnKill;
            Ability.Used -= OnUsed;
            Health.DamageResolved -= OnDamageResolved;
            SiegeHero.Gained -= OnGained;
        }

        public float MoveSpeedMultiplier => Time.time < quickUntil ? 1f + T.AnkletBonus : 1f;

        // What the HUD writes on a worn trinket: how far it has counted, or how long until it is ready again. The feather's
        // rest is known to the server's copy alone, so another machine shows nothing for it.
        public string Readout(int item)
        {
            switch (item)
            {
                case SiegeItemCatalog.StormChime: return $"{attacks % T.ChimeEvery}/{T.ChimeEvery}";
                case SiegeItemCatalog.SandGlass: return $"{uses % T.GlassEvery}/{T.GlassEvery}";
                case SiegeItemCatalog.EmberFeather: return Time.time < featherReadyAt ? Mathf.CeilToInt(featherReadyAt - Time.time) + " s" : "";
                default: return "";
            }
        }

        // --- Abilities ----------------------------------------------------------------------------------------------------

        void OnUsed(Ability ability, bool ex)
        {
            if (ability == null || ability.gameObject != gameObject || health.IsDead) return;
            string slot = SiegeBoons.SlotOf(ability);
            if (slot == "LMB")
            {
                // Counted per attack rather than per hit, so a swing through a crowd is one.
                if (Wears(SiegeItemCatalog.StormChime) && ++attacks % T.ChimeEvery == 0 && Authority) Chime();
                return;
            }
            if (slot == "F") return;

            if (slot == "SPACE" && Wears(SiegeItemCatalog.SwiftAnklet)) quickUntil = Time.time + T.AnkletSeconds;
            if (slot != "SPACE" && slot != "RMB" && Time.time >= tokenReadyAt && Wears(SiegeItemCatalog.FencersToken)) primedUntil = Time.time + T.TokenSeconds;
            if (Time.time - lastUse < T.GlassUseGap || !Wears(SiegeItemCatalog.SandGlass)) return;
            lastUse = Time.time;
            // Next frame: an ability may start its own cooldown only after it has been reported used.
            if (++uses % T.GlassEvery == 0 && !health.IsReplica) pending.Add(Hasten);
        }

        void Hasten()
        {
            foreach (Ability a in GetComponents<Ability>())
                if (SiegeBoons.SlotOf(a) != "F" && SiegeBoons.SlotOf(a) != "LMB") a.HastenRecharge(T.GlassSeconds);
        }

        void Chime()
        {
            List<SiegeEnemy> near = Near(AimPoint, T.ChimeRadius);
            for (int i = 0; i < near.Count && i < T.ChimeTargets; i++)
            {
                Vector3 at = near[i].transform.position;
                Fx(SiegeFxKind.Beam, Storm, at + Vector3.up * 8f, 0.4f, 0.25f, at);
                Strike(near[i], T.ChimeDamage);
            }
        }

        // --- Hits and kills -----------------------------------------------------------------------------------------------

        // Server, in the middle of a hit being resolved. Whatever answers it waits for the next Update: a second hit on the
        // same victim here could kill it twice.
        void OnDamageResolved(Health victim, float dealt, GameObject source)
        {
            if (!Authority || health.IsDead) return;
            if (victim == health)
            {
                if (health.Normalized >= T.FeatherBelow || Time.time < featherReadyAt || !Wears(SiegeItemCatalog.EmberFeather)) return;
                featherReadyAt = Time.time + T.FeatherGap;
                pending.Add(Rekindle);
                return;
            }
            if (source != gameObject || !victim.ResolvingBasic || Time.time >= primedUntil || !Wears(SiegeItemCatalog.FencersToken)) return;
            if (!victim.TryGetComponent(out SiegeEnemy struck)) return;
            primedUntil = 0f;
            tokenReadyAt = Time.time + T.TokenGap;
            pending.Add(() =>
            {
                if (struck == null) return;
                Fx(SiegeFxKind.Ring, Gold, struck.transform.position, struck.Radius + 0.8f, 0.25f);
                Strike(struck, T.TokenDamage);
            });
        }

        void Rekindle()
        {
            if (health.IsDead) return;
            Fx(SiegeFxKind.Burst, Fire, transform.position, 2.5f, 0.5f);
            health.HealPermanent(health.Max * T.FeatherHeal, gameObject);
        }

        void OnKill(Vector3 at)
        {
            if (!Authority || health.IsDead || !Wears(SiegeItemCatalog.BoneCharm)) return;
            Fx(SiegeFxKind.Beam, Bone, at + Vector3.up, 0.15f, 0.25f, transform.position + Vector3.up);
            Barrier.Grant(gameObject, T.CharmBarrier, T.CharmSeconds, T.CharmCap, gameObject);
        }

        // Only what an enemy pays (which always comes with experience) counts, never the shop's refunds or this bonus itself.
        // Fractions are kept: a swarmer's share is less than a coin.
        void OnGained(SiegeHero who, int gold, int xp)
        {
            if (who != hero || !Authority || gold <= 0 || xp <= 0 || !Wears(SiegeItemCatalog.LuckyCoin)) return;
            coinOwed += gold * T.CoinShare;
            int whole = Mathf.FloorToInt(coinOwed + 0.001f);
            if (whole <= 0) return;
            coinOwed -= whole;
            hero.Award(whole, 0);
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
        }

        void TendCandle()
        {
            if (Time.time < candleAt || health.IsDead || !Wears(SiegeItemCatalog.KeepersCandle)) return;
            SiegeGame game = SiegeGame.Current;
            if (game == null || game.Shrine == null || Flat(transform.position, game.Shrine.transform.position) > T.CandleRadius) return;
            candleAt = Time.time + T.CandleGap;
            if (health.Recoverable > 0f) Healing.Apply(health, T.CandleHeal, gameObject);
            // Only while it is being fought for: a fallen shrine stays fallen.
            if (game.Stage == SiegeStage.Wave && game.Shrine.Current > 0f) game.Shrine.Set(game.Shrine.Current + T.CandleMend);
        }

        // --- Shared -------------------------------------------------------------------------------------------------------

        // Area damage that isn't an attack, as the upgrades deal it: it doesn't set off champion effects that wait for a hit.
        void Strike(SiegeEnemy enemy, float damage)
        {
            if (enemy != null && !enemy.Health.IsDead) enemy.Health.Strike(Hit.Direct(damage).AsAoe().AsDot(), gameObject, null, trusted: true);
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
