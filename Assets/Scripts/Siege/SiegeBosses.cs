using UnityEngine;

namespace Anathema.Siege
{
    // The bosses: their names, bodies and brains. What each one does is in SiegeBossBrains. The final bosses other than the Tyrant
    // are in SiegeFinalBosses.
    public static class SiegeBosses
    {
        // The line under the wave number as the wave starts.
        public static string Title(SiegeEnemyKind kind)
        {
            switch (kind)
            {
                case SiegeEnemyKind.BossBreaker: return "The Breaker leads the attack";
                case SiegeEnemyKind.BossHerald: return "The Herald calls swarmers to its side";
                case SiegeEnemyKind.GateWarden:
                case SiegeEnemyKind.BossGatemaster: return SiegeGateBosses.Title(kind);
                case SiegeEnemyKind k when SiegeFinalBosses.Adds(k): return SiegeFinalBosses.Title(k);
                default: return "The Tyrant comes for the shrine";
            }
        }

        public static string Name(SiegeEnemyKind kind)
        {
            switch (kind)
            {
                case SiegeEnemyKind.BossBreaker: return "The Breaker";
                case SiegeEnemyKind.BossHerald: return "The Herald";
                case SiegeEnemyKind.GateWarden:
                case SiegeEnemyKind.BossGatemaster: return SiegeGateBosses.Name(kind);
                case SiegeEnemyKind k when SiegeFinalBosses.Adds(k): return SiegeFinalBosses.Name(k);
                default: return "The Tyrant";
            }
        }

        // Builds the body under `root` and returns its height.
        public static float Build(SiegeEnemyKind kind, Transform root, out float radius, out string displayName)
        {
            displayName = Name(kind);
            if (!SiegeFinalBosses.Adds(kind) && !SiegeGateTuning.Adds(kind)) SiegeMonsterVisuals.Build(root, kind, 0, false); // those have no animated model yet
            switch (kind)
            {
                case SiegeEnemyKind.BossBreaker: radius = 1.1f; return 3.2f;
                case SiegeEnemyKind.BossHerald: radius = 0.8f; return 3.7f;
                case SiegeEnemyKind.GateWarden:
                case SiegeEnemyKind.BossGatemaster: return SiegeGateBosses.Build(kind, root, out radius, out displayName);
                case SiegeEnemyKind k when SiegeFinalBosses.Adds(k): return SiegeFinalBosses.Build(k, root, out radius, out displayName);
                default: radius = 1.2f; return 4f;
            }
        }

        public static SiegeBrain Brain(SiegeEnemyKind kind)
        {
            switch (kind)
            {
                case SiegeEnemyKind.BossBreaker: return new BreakerBrain();
                case SiegeEnemyKind.BossHerald: return new HeraldBrain();
                case SiegeEnemyKind.GateWarden:
                case SiegeEnemyKind.BossGatemaster: return SiegeGateBosses.Brain(kind);
                case SiegeEnemyKind k when SiegeFinalBosses.Adds(k): return SiegeFinalBosses.Brain(k);
                default: return new TyrantBrain();
            }
        }
    }
}
