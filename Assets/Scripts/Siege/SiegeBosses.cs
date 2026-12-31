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
                case SiegeEnemyKind.BossHerald: return "The Herald calls swarmers to its side";
                case SiegeEnemyKind.GateWarden:
                case SiegeEnemyKind.BossGatemaster: return SiegeGateBosses.Title(kind);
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
                default: return "The Tyrant";
            }
        }

        // Builds the body under `root` and returns its height.
        public static float Build(SiegeEnemyKind kind, Transform root, out float radius, out string displayName)
        {
            switch (kind)
            {
                case SiegeEnemyKind.BossBreaker: return BuildBreaker(root, out radius, out displayName);
                case SiegeEnemyKind.BossHerald: return BuildHerald(root, out radius, out displayName);
                case SiegeEnemyKind.GateWarden:
                case SiegeEnemyKind.BossGatemaster: return SiegeGateBosses.Build(kind, root, out radius, out displayName);
                default: return BuildTyrant(root, out radius, out displayName);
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
                default: return new TyrantBrain();
            }
        }

        // Wider than it is tall: a rust-coloured hunchback with its head low between the horns and two great stone fists.
        static float BuildBreaker(Transform root, out float radius, out string displayName)
        {
            var hide = new Color(0.58f, 0.3f, 0.14f);
            var stone = new Color(0.36f, 0.35f, 0.34f);
            var bone = new Color(0.82f, 0.76f, 0.62f);
            foreach (float side in new[] { -1f, 1f })
            {
                SiegeBody.Part(root, PrimitiveType.Cube, hide * 0.6f, new Vector3(0.55f * side, 0.5f, 0f), new Vector3(0.65f, 1f, 0.8f));
                SiegeBody.Part(root, PrimitiveType.Sphere, hide * 1.15f, new Vector3(1.15f * side, 2.5f, 0.1f), Vector3.one * 1.15f);
                SiegeBody.Part(root, PrimitiveType.Capsule, hide * 0.8f, new Vector3(1.4f * side, 1.65f, 0.35f), new Vector3(0.5f, 0.75f, 0.5f), new Vector3(-20f, 0f, 0f));
                SiegeBody.Part(root, PrimitiveType.Cube, stone, new Vector3(1.4f * side, 0.85f, 0.75f), new Vector3(0.85f, 0.8f, 0.95f));
                SiegeBody.Part(root, PrimitiveType.Cylinder, bone, new Vector3(0.5f * side, 2.6f, 1f), new Vector3(0.16f, 0.4f, 0.16f), new Vector3(50f, 0f, -35f * side));
            }
            SiegeBody.Part(root, PrimitiveType.Cube, hide, new Vector3(0f, 1.65f, 0f), new Vector3(1.7f, 1.5f, 1.2f), new Vector3(15f, 0f, 0f));
            SiegeBody.Part(root, PrimitiveType.Sphere, hide * 0.85f, new Vector3(0f, 2.6f, -0.25f), new Vector3(1.8f, 1.2f, 1.4f));
            SiegeBody.Part(root, PrimitiveType.Sphere, hide * 1.3f, new Vector3(0f, 2.25f, 0.85f), Vector3.one * 0.7f);
            radius = 1.1f;
            displayName = Name(SiegeEnemyKind.BossBreaker);
            return 3.2f;
        }

        // Tall and thin: pale robes that never touch the ground, a violet halo and a staff.
        static float BuildHerald(Transform root, out float radius, out string displayName)
        {
            var robe = new Color(0.72f, 0.68f, 0.8f);
            var trim = new Color(0.3f, 0.2f, 0.42f);
            var glow = new Color(0.65f, 0.35f, 1f);
            SiegeBody.Part(root, PrimitiveType.Cylinder, robe * 0.7f, new Vector3(0f, 0.65f, 0f), new Vector3(1.4f, 0.4f, 1.4f));
            SiegeBody.Part(root, PrimitiveType.Cylinder, robe * 0.85f, new Vector3(0f, 1.35f, 0f), new Vector3(1.05f, 0.45f, 1.05f));
            SiegeBody.Part(root, PrimitiveType.Capsule, robe, new Vector3(0f, 2.2f, 0f), new Vector3(0.75f, 0.75f, 0.6f));
            SiegeBody.Part(root, PrimitiveType.Cube, trim, new Vector3(0f, 1.7f, 0.42f), new Vector3(0.3f, 2f, 0.12f));
            SiegeBody.Part(root, PrimitiveType.Sphere, trim, new Vector3(0f, 3.05f, 0.05f), new Vector3(0.5f, 0.65f, 0.5f));
            for (int i = 0; i < 9; i++)
            {
                float a = i * 40f;
                Vector3 spoke = Quaternion.Euler(0f, 0f, a) * Vector3.up;
                SiegeBody.Part(root, PrimitiveType.Cube, glow, new Vector3(0f, 3.05f, -0.3f) + spoke * 0.62f, new Vector3(0.1f, 0.3f, 0.08f), new Vector3(0f, 0f, a));
            }
            foreach (float side in new[] { -1f, 1f })
                SiegeBody.Part(root, PrimitiveType.Capsule, robe * 0.8f, new Vector3(0.6f * side, 2.15f, 0.3f), new Vector3(0.26f, 0.55f, 0.26f), new Vector3(-50f, 0f, 12f * side));
            SiegeBody.Part(root, PrimitiveType.Cylinder, trim * 1.4f, new Vector3(0.85f, 1.9f, 0.65f), new Vector3(0.1f, 1.5f, 0.1f));
            SiegeBody.Part(root, PrimitiveType.Sphere, glow, new Vector3(0.85f, 3.45f, 0.65f), Vector3.one * 0.42f);
            radius = 0.8f;
            displayName = Name(SiegeEnemyKind.BossHerald);
            return 3.7f;
        }

        // The tallest: black plate over a burning core, a crown of blades, a red cloak and a sword as long as a champion.
        static float BuildTyrant(Transform root, out float radius, out string displayName)
        {
            var plate = new Color(0.13f, 0.13f, 0.16f);
            var gold = new Color(0.8f, 0.6f, 0.22f);
            var cloak = new Color(0.5f, 0.06f, 0.08f);
            var core = new Color(1f, 0.45f, 0.12f);
            foreach (float side in new[] { -1f, 1f })
            {
                SiegeBody.Part(root, PrimitiveType.Cube, plate, new Vector3(0.42f * side, 0.75f, 0f), new Vector3(0.55f, 1.5f, 0.65f));
                SiegeBody.Part(root, PrimitiveType.Cube, plate * 1.6f, new Vector3(1.05f * side, 2.85f, 0f), new Vector3(0.9f, 0.55f, 1f), new Vector3(0f, 0f, -14f * side));
                SiegeBody.Part(root, PrimitiveType.Cube, gold, new Vector3(1.05f * side, 3.12f, 0f), new Vector3(0.95f, 0.1f, 1.05f), new Vector3(0f, 0f, -14f * side));
                SiegeBody.Part(root, PrimitiveType.Capsule, plate, new Vector3(1.2f * side, 2.05f, 0.2f), new Vector3(0.45f, 0.65f, 0.45f), new Vector3(-15f, 0f, 0f));
            }
            SiegeBody.Part(root, PrimitiveType.Cube, plate * 1.3f, new Vector3(0f, 2.2f, 0f), new Vector3(1.4f, 1.5f, 0.9f));
            SiegeBody.Part(root, PrimitiveType.Sphere, core, new Vector3(0f, 2.35f, 0.4f), Vector3.one * 0.5f);
            SiegeBody.Part(root, PrimitiveType.Cube, cloak, new Vector3(0f, 1.7f, -0.65f), new Vector3(1.7f, 2.6f, 0.12f), new Vector3(10f, 0f, 0f));
            SiegeBody.Part(root, PrimitiveType.Cube, plate * 1.8f, new Vector3(0f, 3.3f, 0.05f), new Vector3(0.55f, 0.6f, 0.55f));
            for (int i = -2; i <= 2; i++)
                SiegeBody.Part(root, PrimitiveType.Cube, gold, new Vector3(0.14f * i, 3.75f - 0.05f * Mathf.Abs(i), 0.05f), new Vector3(0.08f, 0.45f, 0.08f), new Vector3(0f, 0f, -9f * i));
            SiegeBody.Part(root, PrimitiveType.Cube, plate * 2.4f, new Vector3(1.25f, 1.6f, 1.5f), new Vector3(0.12f, 0.36f, 2.2f));
            SiegeBody.Part(root, PrimitiveType.Cube, gold, new Vector3(1.25f, 1.6f, 0.45f), new Vector3(0.7f, 0.14f, 0.14f));
            radius = 1.2f;
            displayName = Name(SiegeEnemyKind.BossTyrant);
            return 4f;
        }
    }
}
