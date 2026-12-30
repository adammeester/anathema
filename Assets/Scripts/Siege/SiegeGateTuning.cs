using System.Collections.Generic;
using UnityEngine;

namespace Anathema.Siege
{
    // Breakable gates: the numbers and the plain rules. How a run carries them out is in SiegeGame.Gates.
    //
    // Players can go up a lane and destroy its gate while a wave comes through it. That lane then stays shut and the rest of the
    // attack uses the others, but a gate warden comes out of it and heads for the shrine, and enemies are stronger for the rest of
    // the run. Once all three gates are down the final bosses follow, one after the other, and beating the last of them is the only
    // way to win. They are as strong on wave 4 as on wave 14, so when to break the gates is for the team to judge: too early is
    // possible, and loses the run. Waiting is no way out either: waves go on, and grow, for as long as a gate stands.
    public static class SiegeGateTuning
    {
        // --- The gate -------------------------------------------------------------------------------------------------------

        // The same on every wave, while heroes get stronger: about 40 seconds of a lone hero's attacks on wave 6, a third of
        // that by wave 14. Damage stays from one wave to the next, so a gate can be broken in several goes.
        const float GateHealth = 2000f;
        public static float HealthFor(int players) => GateHealth * SiegeTuning.BossHealthScale(players);

        // What each destroyed gate adds to enemies' health and damage for the rest of the run: about as much as the next one or
        // two waves would. Not to what they do to the shrine, which has to outlast a lone player's respawn however many are
        // down, and not to the final bosses, whose strength is fixed.
        public const float EnemyGrowth = 0.15f;
        public static float EnemyScale(int gatesDown) => 1f + EnemyGrowth * gatesDown;

        // --- The gate warden -----------------------------------------------------------------------------------------------

        // As strong as on these waves for the first, second and third gate, or as on the wave it comes out on if that is later. So
        // the first waves don't have the easiest ones, and breaking a gate there takes far more than walking up to it.
        const int WardenFirst = 8, WardenStep = 3;
        public static int WardenStrength(int gatesDown, int wave) => Mathf.Max(wave, WardenFirst + WardenStep * (Mathf.Clamp(gatesDown, 1, SiegeMap.Lanes) - 1));

        const float WardenHealth = 1200f;            // for one player, before that growth: with it, about the health of a boss
        public const float WardenSpeed = 2.6f;       // slower than anything else, so whoever broke the gate can be back at the shrine first
        public const float WardenReward = 0.75f;     // share of a boss's gold and experience
        public const int WardenPicks = 1;            // upgrades each player chooses for it once the wave is over

        // --- The final bosses ---------------------------------------------------------------------------------------------

        // Their health and their damage are always those of this wave, however early they come. An early win is meant to be
        // possible, for players who hardly make a mistake: so the fight is long and two blows kill a hero of the first waves, but
        // no single one takes anybody from full health, there is always a way out of the marked ground, and the shrine only
        // suffers for blows that have landed (SiegeBossBrain.ShrineDue).
        public const int FinaleStrength = SiegeTuning.WaveCount;
        public const int FinaleLevel = 19;           // about what a hero has reached by then; only said to players, never asked for
        public const float FinaleShrine = 2f;        // times what the same blow of a boss does to the shrine in other waves
        public const float LastBossDamage = 1.25f;   // times what the others do to heroes
        // What curses add to that ends where a single blow would kill the frailest champion (175 health) at once.
        public const float HeaviestBlow = 34f; // of any of them, before the wave's growth
        const float MostDamage = 165f;
        public const float FinaleMostScale = MostDamage / HeaviestBlow;

        // Every boss the run hasn't met yet, in the usual order, and then the one that is only seen here. So none is skipped by
        // breaking the gates early: the finale is just that much longer.
        public const float FinalePause = 10f;        // between two of them, after the upgrades for the first have been chosen
        public const float FinaleGap = 3f;           // seconds between a boss and the one that returns beside it
        // Times what the boss of that wave has: they come without other enemies.
        const float FinaleHealth = 1.5f, LastBossHealth = 2.5f;

        // `from`: the finale's first wave. Each of its bosses counts as a wave.
        public static int FinaleLength(int from) => SiegeTuning.BossKinds - Met(from) + 1;

        public static SiegeEnemyKind FinaleBoss(int from, int wave) => InOrder(Met(from) + wave - from);

        // How many of the ordinary bosses came before the finale. Past the third they only come round again.
        static int Met(int from) => Mathf.Min(SiegeTuning.BossesBy(from - 1), SiegeTuning.BossKinds);

        static SiegeEnemyKind InOrder(int index) =>
            index < SiegeTuning.BossKinds ? (SiegeEnemyKind)((int)SiegeEnemyKind.BossBreaker + index) : SiegeEnemyKind.BossGatemaster;

        // The boss that comes back beside it on the tier that has them do so (SiegeDifficulty.BossesReturn). As in an ordinary run,
        // the first of all has none before it.
        public static bool HasSecond(int from, int wave, int tier) => SiegeDifficulty.BossesReturn(tier) && FinaleBoss(from, wave) != SiegeEnemyKind.BossBreaker;
        public static SiegeEnemyKind FinaleSecond(int from, int wave) => InOrder(Met(from) + wave - from - 1);

        public static List<SiegeSpawn> FinalePlan(int from, int wave, int tier)
        {
            var plan = new List<SiegeSpawn> { new SiegeSpawn { Kind = FinaleBoss(from, wave) } };
            if (HasSecond(from, wave, tier)) plan.Add(new SiegeSpawn { Kind = FinaleSecond(from, wave), Returning = true });
            return plan;
        }

        public static float FinaleHealthOf(SiegeEnemyKind kind, int players) =>
            SiegeTuning.HealthOf(SiegeTuning.BossOf(FinaleStrength), FinaleStrength, players) * (kind == SiegeEnemyKind.BossGatemaster ? LastBossHealth : FinaleHealth);

        // --- For SiegeTuning ----------------------------------------------------------------------------------------------

        // The two enemies this adds. Both have what sets bosses apart (a bar at the top, no shoving, staggering).
        public static bool Adds(SiegeEnemyKind kind) => kind == SiegeEnemyKind.GateWarden || kind == SiegeEnemyKind.BossGatemaster;

        public static float HealthOf(SiegeEnemyKind kind, int wave, int players) =>
            kind == SiegeEnemyKind.BossGatemaster ? FinaleHealthOf(kind, players)
                : WardenHealth * (1f + SiegeTuning.HealthPerWave * (Mathf.Min(wave, SiegeTuning.WaveCount) - 1)) * SiegeTuning.EndlessGrowth(wave) * SiegeTuning.BossHealthScale(players);
    }
}
