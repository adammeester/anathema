using UnityEngine;

namespace Anathema.Siege
{
    // The three bosses: their names, bodies and brains. What each one does is in SiegeBossBrains.
    public static class SiegeBosses
    {
        // The line under the wave number as the wave starts.
        public static string Title(SiegeEnemyKind kind)
        {
            switch (kind)
            {
                case SiegeEnemyKind.BossBreaker: return "The Breaker leads the attack";
                case SiegeEnemyKind.BossHerald: return "The Herald calls the gates open";
                default: return "The Tyrant comes for the shrine";
            }
        }

        public static string Name(SiegeEnemyKind kind)
        {
            switch (kind)
            {
                case SiegeEnemyKind.BossBreaker: return "The Breaker";
                case SiegeEnemyKind.BossHerald: return "The Herald";
                default: return "The Tyrant";
            }
        }

        // Builds the body under `root` and returns its height.
        public static float Build(SiegeEnemyKind kind, Transform root, out float radius, out string displayName)
        {
            displayName = Name(kind);
            SiegeMonsterVisuals.Build(root, kind, 0, false);
            switch (kind)
            {
                case SiegeEnemyKind.BossBreaker: radius = 1.1f; return 3.2f;
                case SiegeEnemyKind.BossHerald: radius = 0.8f; return 3.7f;
                default: radius = 1.2f; return 4f;
            }
        }

        public static SiegeBrain Brain(SiegeEnemyKind kind)
        {
            switch (kind)
            {
                case SiegeEnemyKind.BossBreaker: return new BreakerBrain();
                case SiegeEnemyKind.BossHerald: return new HeraldBrain();
                default: return new TyrantBrain();
            }
        }
    }
}
