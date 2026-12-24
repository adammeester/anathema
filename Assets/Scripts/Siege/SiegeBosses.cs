using UnityEngine;

namespace Anathema.Siege
{
    // The three bosses: their bodies and brains.
    public static class SiegeBosses
    {
        public static string Title(SiegeEnemyKind kind) => kind.ToString();

        // Builds the body under `root` and returns its height.
        public static float Build(SiegeEnemyKind kind, Transform root, out float radius, out string displayName)
        {
            SiegeBody.Part(root, PrimitiveType.Capsule, Color.red, Vector3.up * 1.6f, new Vector3(2f, 1.6f, 2f));
            radius = 1f;
            displayName = Title(kind);
            return 3.2f;
        }

        public static SiegeBrain Brain(SiegeEnemyKind kind) => new BruteBrain();
    }
}
