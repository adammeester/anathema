using System.Collections.Generic;

namespace Anathema.Siege
{
    // Which of the final bosses this run has. Only the server knows until it comes: it says so in its announcements, and everyone
    // sees which enemy walks in.
    public partial class SiegeGame
    {
        List<SiegeEnemyKind> finalBosses; // server: in the order this run meets them

        // The boss of the last wave; past it the others follow, one every third boss wave.
        public SiegeEnemyKind FinalBoss(int wave)
        {
            finalBosses ??= SiegeFinalBosses.Order(SiegeProfile.LastFinalBoss, random);
            const int Every = SiegeTuning.BossEvery * SiegeTuning.BossKinds;
            return finalBosses[System.Math.Max(0, (wave - 1) / Every) % finalBosses.Count];
        }

        // Server: who leads this wave of this run.
        public SiegeEnemyKind BossOf(int wave)
        {
            SiegeEnemyKind kind = SiegeTuning.BossOf(wave);
            return kind == SiegeEnemyKind.BossTyrant ? FinalBoss(wave) : kind;
        }

        // Plans only know that a final boss comes. Here it becomes the one this run has: the wave's own, or the one of five waves
        // ago when it returns beside another.
        void CastFinalBoss(List<SiegeSpawn> plan)
        {
            for (int i = 0; i < plan.Count; i++)
            {
                SiegeSpawn spawn = plan[i];
                if (spawn.Kind != SiegeEnemyKind.BossTyrant) continue;
                spawn.Kind = FinalBoss(spawn.Returning ? Wave - SiegeTuning.BossEvery : Wave);
                plan[i] = spawn;
                // Only one that was met counts: a run lost before that uses none up.
                if (!spawn.Returning) SiegeProfile.LastFinalBoss = spawn.Kind;
            }
        }
    }
}
