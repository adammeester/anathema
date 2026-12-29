using System.Collections.Generic;
using UnityEngine;

namespace Anathema.Siege
{
    // Breakable gates: the numbers and the plain rules. How a run carries them out is in SiegeGame.Gates.
    //
    // From the first boss wave on, players can go up a lane and destroy its gate while the wave is still coming in. That lane then
    // stays shut and the rest of the attack uses the others, but a gate warden comes out of it and heads for the shrine. Once all
    // three gates are down the final bosses follow, one after the other, and beating the last of them wins the run. Players who
    // leave a gate standing play the run to its last wave instead, as if there were no gates to break.
    public static class SiegeGateTuning
    {
        // --- When a gate can be damaged -----------------------------------------------------------------------------------

        // Sealed until every lane is open, and again on the last wave: its boss decides a run whose gates still stand, and a
        // finale opened there could only take a victory away.
        public const int FirstWave = SiegeTuning.BossEvery, LastWave = SiegeTuning.WaveCount - 1;
        public static bool Breakable(int wave) => wave >= FirstWave && wave <= LastWave;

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

        // Every boss the run hasn't met yet, in the usual order, and then the one that is only seen here. So none is skipped by
        // breaking the gates early: the finale is just that much longer.
        public const float FinalePause = 10f;        // between two of them, after the upgrades for the first have been chosen
        public const float FinaleGap = 3f;           // seconds between a boss and the one that returns beside it
        // Times what a boss of the same wave has: they come without other enemies.
        const float FinaleHealth = 1.25f, LastBossHealth = 1.5f;

        // `from`: the finale's first wave. Each of its bosses counts as a wave.
        public static int FinaleLength(int from) => SiegeTuning.BossKinds - SiegeTuning.BossesBy(from - 1) + 1;

        public static SiegeEnemyKind FinaleBoss(int from, int wave) => InOrder(SiegeTuning.BossesBy(from - 1) + wave - from);

        static SiegeEnemyKind InOrder(int index) =>
            index < SiegeTuning.BossKinds ? (SiegeEnemyKind)((int)SiegeEnemyKind.BossBreaker + index) : SiegeEnemyKind.BossGatemaster;

        // The boss that comes back beside it on the tier that has them do so (SiegeDifficulty.BossesReturn).
        public static SiegeEnemyKind FinaleSecond(int from, int wave) => InOrder(SiegeTuning.BossesBy(from - 1) + wave - from - 1);

        public static List<SiegeSpawn> FinalePlan(int from, int wave, int tier)
        {
            var plan = new List<SiegeSpawn> { new SiegeSpawn { Kind = FinaleBoss(from, wave) } };
            if (SiegeDifficulty.BossesReturn(tier)) plan.Add(new SiegeSpawn { Kind = FinaleSecond(from, wave), Returning = true });
            return plan;
        }

        // What a boss has on this wave, going evenly from one boss wave's to the next. A finale that comes early then meets
        // bosses fit for that part of the run rather than the ones of its end.
        static float BossHealth(int wave, int players)
        {
            wave = Mathf.Clamp(wave, SiegeTuning.BossEvery, SiegeTuning.WaveCount);
            int before = wave / SiegeTuning.BossEvery * SiegeTuning.BossEvery, after = Mathf.Min(before + SiegeTuning.BossEvery, SiegeTuning.WaveCount);
            float Of(int w) => SiegeTuning.HealthOf(SiegeTuning.BossOf(w), w, players);
            return after == before ? Of(before) : Mathf.Lerp(Of(before), Of(after), (wave - before) / (float)(after - before));
        }

        public static float FinaleHealthOf(SiegeEnemyKind kind, int wave, int players) =>
            BossHealth(wave, players) * (kind == SiegeEnemyKind.BossGatemaster ? LastBossHealth : FinaleHealth);

        // --- For SiegeTuning ----------------------------------------------------------------------------------------------

        // The two enemies this adds. Both have what sets bosses apart (a bar at the top, no shoving, staggering).
        public static bool Adds(SiegeEnemyKind kind) => kind == SiegeEnemyKind.GateWarden || kind == SiegeEnemyKind.BossGatemaster;

        public static float HealthOf(SiegeEnemyKind kind, int wave, int players) =>
            kind == SiegeEnemyKind.BossGatemaster ? FinaleHealthOf(kind, wave, players)
                : WardenHealth * (1f + SiegeTuning.HealthPerWave * (Mathf.Min(wave, SiegeTuning.WaveCount) - 1)) * SiegeTuning.EndlessGrowth(wave) * SiegeTuning.BossHealthScale(players);
    }
}
