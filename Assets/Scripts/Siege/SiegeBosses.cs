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

        // What it wears, and at which size; false for the gate warden and the Gatemaster, which are still built from primitives. No
        // common enemy wears one of these (SiegeThemes), so nobody takes a boss for one of the crowd. `raised`: seconds into the
        // attack at which the weapon is up, where a long wind-up waits (SiegeModelHandle.Attack).
        public static bool TryLook(SiegeEnemyKind kind, out SiegeThemes.Look look, out float raised)
        {
            switch (kind)
            {
                case SiegeEnemyKind.BossBreaker: look = ("IronAbbot", 1.3f); raised = 10f / SiegeModel.Fps; return true;
                case SiegeEnemyKind.BossHerald: look = ("VeilMother", 1.4f); raised = 10f / SiegeModel.Fps; return true;
                case SiegeEnemyKind.BossTyrant: look = ("FurnaceKing", 1.5f); raised = 7f / SiegeModel.Fps; return true;
                default: look = default; raised = 0f; return false;
            }
        }

        public static float Build(SiegeEnemyKind kind, Transform root, out float radius, out string displayName) => Build(kind, root, out radius, out displayName, out _);

        // Builds the body under `root` and returns its height. That and the radius are what attacks hit, whatever it wears.
        public static float Build(SiegeEnemyKind kind, Transform root, out float radius, out string displayName, out SiegeModelHandle figure)
        {
            displayName = Name(kind);
            figure = TryLook(kind, out SiegeThemes.Look look, out _) ? SiegeModels.Show(look.Model, root, look.Size) : null;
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
