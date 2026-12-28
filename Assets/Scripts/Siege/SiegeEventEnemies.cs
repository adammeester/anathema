using UnityEngine;

namespace Anathema.Siege
{
    // The enemies that only special events bring: their health, speed, bodies and brains. They are ordinary SiegeEnemy
    // objects otherwise, so abilities, status effects and the network treat them like any other. None of them is a boss:
    // killing one earns no upgrades and pays only what the event says (SiegeGame.Events).
    public static class SiegeEventEnemies
    {
        public static bool Is(SiegeEnemyKind kind) => kind >= SiegeEnemyKind.Giant;
        public static bool IsDuelist(SiegeEnemyKind kind) => kind == SiegeEnemyKind.Duelist || kind == SiegeEnemyKind.Mirror;

        public static float HealthOf(SiegeEnemyKind kind, int wave)
        {
            switch (kind)
            {
                case SiegeEnemyKind.Straggler: return SiegeStraggler.HealthOn(wave);
                case SiegeEnemyKind.Duelist: return SiegeDuelist.HealthOn(wave);
                case SiegeEnemyKind.Mirror: return SiegeMirror.HealthOn(wave);
                default: return 1000f; // the giant's never changes
            }
        }

        public static float SpeedOf(SiegeEnemyKind kind)
        {
            switch (kind)
            {
                case SiegeEnemyKind.Straggler: return SiegeStraggler.Speed;
                case SiegeEnemyKind.Duelist: return SiegeDuelist.Speed;
                case SiegeEnemyKind.Mirror: return SiegeMirror.Speed;
                default: return SiegeGiant.Speed;
            }
        }

        // Builds the body under `root` and returns its height. `arena` tells whose image a mirror is (SiegeGame.DuellistIn).
        public static float Build(SiegeEnemyKind kind, Transform root, int arena, out float radius, out string displayName)
        {
            switch (kind)
            {
                case SiegeEnemyKind.Straggler: return SiegeStraggler.Build(root, out radius, out displayName);
                case SiegeEnemyKind.Duelist: return SiegeDuelist.Build(root, out radius, out displayName);
                case SiegeEnemyKind.Mirror: return SiegeMirror.Build(root, arena, out radius, out displayName);
                default: return SiegeGiant.Build(root, out radius, out displayName);
            }
        }

        public static SiegeBrain Brain(SiegeEnemyKind kind)
        {
            switch (kind)
            {
                case SiegeEnemyKind.Straggler: return new StragglerBrain();
                case SiegeEnemyKind.Duelist: return new DuelistBrain();
                case SiegeEnemyKind.Mirror: return new MirrorBrain();
                default: return new GiantBrain();
            }
        }

        // How long stuns and the like last on it. The giant shrugs all of them off (SiegeEnemy.ApplyStatus as well).
        public static float ControlScale(SiegeEnemyKind kind) =>
            kind == SiegeEnemyKind.Giant ? 0f : IsDuelist(kind) ? 0.5f : 1f;

        // Nothing can be hurt before an event's fight begins or after it, and the giant never.
        public static bool Untouchable(SiegeEnemyKind kind) =>
            Is(kind) && (kind == SiegeEnemyKind.Giant || SiegeGame.Current == null || !SiegeGame.Current.EventFighting);
    }
}
