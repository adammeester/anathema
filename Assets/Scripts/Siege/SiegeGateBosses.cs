using UnityEngine;

namespace Anathema.Siege
{
    // The two enemies that come with breakable gates: the warden a gate lets out as it falls, and the last of the final bosses.
    // Their names, bodies and brains, as SiegeBosses has them for the others.
    public static class SiegeGateBosses
    {
        public static string Title(SiegeEnemyKind kind) =>
            kind == SiegeEnemyKind.GateWarden ? "A gate warden heads for the shrine" : "The Gatemaster comes for the shrine";

        public static string Name(SiegeEnemyKind kind) => kind == SiegeEnemyKind.GateWarden ? "Gate Warden" : "The Gatemaster";

        public static float Build(SiegeEnemyKind kind, Transform root, out float radius, out string displayName)
        {
            float height = SiegeBosses.Build(kind == SiegeEnemyKind.GateWarden ? SiegeEnemyKind.BossBreaker : SiegeEnemyKind.BossTyrant, root, out radius, out _);
            displayName = Name(kind);
            return height;
        }

        public static SiegeBrain Brain(SiegeEnemyKind kind) => kind == SiegeEnemyKind.GateWarden ? new BreakerBrain() : new TyrantBrain();
    }
}
