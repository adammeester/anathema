using System.Collections.Generic;
using UnityEngine;

namespace Anathema.Siege
{
    // Breakable gates: the numbers and the plain rules. How a run carries them out is in SiegeGame.Gates.
    //
    // Players can go up a lane and destroy its gate while a wave comes through it. That lane then stays shut and the rest of the
    // attack uses the others, but a gate warden comes out of it and heads for the shrine. Once all three gates are down the final
    // bosses follow, one after the other, and beating the last of them wins the run. They are as strong on wave 4 as on wave 14, so
    // when to break the gates is for the team to judge: too early is possible, and loses the run. Players who leave a gate standing
    // play to the last wave instead, as if there were no gates to break.
    public static class SiegeGateTuning
    {
        // --- When a gate can be damaged -----------------------------------------------------------------------------------

        // Sealed on the last wave: its boss decides a run whose gates still stand, and a finale opened there could only take a
        // victory away.
        public const int LastWave = SiegeTuning.WaveCount - 1;
        public static bool Breakable(int wave) => wave <= LastWave;

        // --- The gate -------------------------------------------------------------------------------------------------------

        // The same on every wave, while heroes get stronger: about 40 seconds of a lone hero's attacks on wave 6, a third of
        // that by wave 14. Damage stays from one wave to the next, so a gate can be broken in several goes.
        const float GateHealth = 2000f;
        public static float HealthFor(int players) => GateHealth * SiegeTuning.BossHealthScale(players);

        // --- The gate warden -----------------------------------------------------------------------------------------------

        const float WardenHealth = 900f;             // for one player on wave 1; grows as ordinary enemies' does: half to two thirds of a boss
        public const float WardenSpeed = 2.6f;       // slower than anything else, so whoever broke the gate can be back at the shrine first
        public const float WardenReward = 0.5f;      // share of a boss's gold and experience
        public const int WardenPicks = 1;            // upgrades each player chooses for it once the wave is over

        // --- The final bosses ---------------------------------------------------------------------------------------------

        // Their health, their damage and what they do to the shrine are always those of this wave, however early they come. A
        // hero of the first waves dies to two of their blows.
        public const int FinaleStrength = SiegeTuning.WaveCount;

        // Every boss the run hasn't met yet, in the usual order, and then the one that is only seen here. So none is skipped by
        // breaking the gates early: the finale is just that much longer.
        public const float FinalePause = 10f;        // between two of them, after the upgrades for the first have been chosen
        public const float FinaleGap = 3f;           // seconds between a boss and the one that returns beside it
        // Times what the last wave's boss has: they come without other enemies.
        const float FinaleHealth = 1.25f, LastBossHealth = 1.5f;

        // `from`: the finale's first wave. Each of its bosses counts as a wave.
        public static int FinaleLength(int from) => SiegeTuning.BossKinds - SiegeTuning.BossesBy(from - 1) + 1;

        public static SiegeEnemyKind FinaleBoss(int from, int wave) => InOrder(SiegeTuning.BossesBy(from - 1) + wave - from);

        static SiegeEnemyKind InOrder(int index) =>
            index < SiegeTuning.BossKinds ? (SiegeEnemyKind)((int)SiegeEnemyKind.BossBreaker + index) : SiegeEnemyKind.BossGatemaster;

        // The boss that comes back beside it on the tier that has them do so (SiegeDifficulty.BossesReturn). As in an ordinary run,
        // the first of all has none before it.
        public static bool HasSecond(int from, int wave, int tier) => SiegeDifficulty.BossesReturn(tier) && FinaleBoss(from, wave) != SiegeEnemyKind.BossBreaker;
        public static SiegeEnemyKind FinaleSecond(int from, int wave) => InOrder(SiegeTuning.BossesBy(from - 1) + wave - from - 1);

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
