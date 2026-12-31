using System.Collections.Generic;
using UnityEngine;

namespace Anathema.Siege
{
    // The bosses a run can end with. Each is a fight of its own: the Tyrant is a duel, the Colossus brings down rocks, the Weaver
    // crosses the arena with beams, the Tempest covers it in a storm, and the Matriarch takes the floor away bit by bit. The run
    // picks one at random (SiegeGame.FinalBoss). Names, bodies and brains of all but the Tyrant are here; what they do is in
    // SiegeFinalBossBrains.
    public static class SiegeFinalBosses
    {
        public static readonly SiegeEnemyKind[] All =
        {
            SiegeEnemyKind.BossTyrant, SiegeEnemyKind.BossColossus, SiegeEnemyKind.BossWeaver, SiegeEnemyKind.BossTempest, SiegeEnemyKind.BossMatriarch,
        };

        public static bool Adds(SiegeEnemyKind kind) => kind >= SiegeEnemyKind.BossColossus && kind <= SiegeEnemyKind.BossMatriarch;

        // All of them in the order this run will meet them: one on the last wave, and the others in turn for players who go on past
        // it. The one met last time doesn't come first, so two runs in a row never end with the same fight.
        public static List<SiegeEnemyKind> Order(SiegeEnemyKind? lastTime, System.Random random)
        {
            var order = new List<SiegeEnemyKind>(All);
            for (int i = order.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (order[i], order[j]) = (order[j], order[i]);
            }
            if (order[0] == lastTime)
            {
                int swap = 1 + random.Next(order.Count - 1);
                (order[0], order[swap]) = (order[swap], order[0]);
            }
            return order;
        }

        public static string Title(SiegeEnemyKind kind)
        {
            switch (kind)
            {
                case SiegeEnemyKind.BossColossus: return "The Colossus brings the mountain down with it";
                case SiegeEnemyKind.BossWeaver: return "The Weaver spins its web of light";
                case SiegeEnemyKind.BossTempest: return "The Tempest gathers over the shrine";
                default: return "The Matriarch comes to nest";
            }
        }

        public static string Name(SiegeEnemyKind kind)
        {
            switch (kind)
            {
                case SiegeEnemyKind.BossColossus: return "The Colossus";
                case SiegeEnemyKind.BossWeaver: return "The Weaver";
                case SiegeEnemyKind.BossTempest: return "The Tempest";
                default: return "The Matriarch";
            }
        }

        public static SiegeBrain Brain(SiegeEnemyKind kind)
        {
            switch (kind)
            {
                case SiegeEnemyKind.BossColossus: return new ColossusBrain();
                case SiegeEnemyKind.BossWeaver: return new WeaverBrain();
                case SiegeEnemyKind.BossTempest: return new TempestBrain();
                default: return new MatriarchBrain();
            }
        }

        // Builds the body under `root` and returns its height.
        public static float Build(SiegeEnemyKind kind, Transform root, out float radius, out string displayName)
        {
            displayName = Name(kind);
            switch (kind)
            {
                case SiegeEnemyKind.BossColossus: return BuildColossus(root, out radius);
                case SiegeEnemyKind.BossWeaver: return BuildWeaver(root, out radius);
                case SiegeEnemyKind.BossTempest: return BuildTempest(root, out radius);
                default: return BuildMatriarch(root, out radius);
            }
        }

        // A walking cliff: slabs of grey rock with moss on the shoulders and light in the cracks. Arms down to the ground.
        static float BuildColossus(Transform root, out float radius)
        {
            var rock = new Color(0.42f, 0.4f, 0.38f);
            var moss = new Color(0.3f, 0.4f, 0.2f);
            var glow = new Color(1f, 0.72f, 0.25f);
            foreach (float side in new[] { -1f, 1f })
            {
                SiegeBody.Part(root, PrimitiveType.Cube, rock * 0.6f, new Vector3(0.55f * side, 0.55f, 0f), new Vector3(0.8f, 1.1f, 0.9f), new Vector3(0f, 8f * side, 0f));
                SiegeBody.Part(root, PrimitiveType.Cube, rock * 1.1f, new Vector3(1.3f * side, 2.85f, 0f), new Vector3(1.2f, 0.9f, 1.2f), new Vector3(8f, 12f * side, -18f * side));
                SiegeBody.Part(root, PrimitiveType.Cube, moss, new Vector3(1.3f * side, 3.3f, -0.05f), new Vector3(1f, 0.16f, 1f), new Vector3(8f, 12f * side, -18f * side));
                SiegeBody.Part(root, PrimitiveType.Cube, rock * 0.85f, new Vector3(1.65f * side, 1.95f, 0.2f), new Vector3(0.6f, 1.1f, 0.65f), new Vector3(-12f, 0f, 8f * side));
                SiegeBody.Part(root, PrimitiveType.Cube, rock * 0.7f, new Vector3(1.75f * side, 0.85f, 0.5f), new Vector3(0.95f, 1.2f, 1f), new Vector3(-10f, 15f * side, 0f));
                SiegeBody.Part(root, PrimitiveType.Cube, glow, new Vector3(0.17f * side, 3.35f, 0.62f), new Vector3(0.14f, 0.1f, 0.1f));
            }
            SiegeBody.Part(root, PrimitiveType.Cube, rock, new Vector3(0f, 2.1f, 0f), new Vector3(1.9f, 1.8f, 1.3f), new Vector3(8f, 0f, 3f));
            SiegeBody.Part(root, PrimitiveType.Cube, glow, new Vector3(0.1f, 2.2f, 0.68f), new Vector3(0.12f, 0.95f, 0.12f), new Vector3(8f, 0f, 24f));
            SiegeBody.Part(root, PrimitiveType.Cube, glow, new Vector3(-0.35f, 1.75f, 0.64f), new Vector3(0.1f, 0.5f, 0.12f), new Vector3(8f, 0f, -38f));
            SiegeBody.Part(root, PrimitiveType.Cube, rock * 1.25f, new Vector3(0f, 3.3f, 0.25f), new Vector3(0.75f, 0.6f, 0.7f), new Vector3(5f, 0f, -4f));
            radius = 1.35f;
            return 3.7f;
        }

        // A thin body hung between eight glass limbs, over a spindle of light that never touches the floor.
        static float BuildWeaver(Transform root, out float radius)
        {
            var glass = new Color(0.25f, 0.5f, 0.6f);
            var dark = new Color(0.1f, 0.14f, 0.2f);
            var light = new Color(0.55f, 1f, 0.95f);
            SiegeBody.Part(root, PrimitiveType.Capsule, dark, new Vector3(0f, 2.3f, 0f), new Vector3(0.6f, 0.8f, 0.55f));
            SiegeBody.Part(root, PrimitiveType.Sphere, light, new Vector3(0f, 2.2f, 0.25f), Vector3.one * 0.36f);
            SiegeBody.Part(root, PrimitiveType.Cylinder, light, new Vector3(0f, 0.95f, 0f), new Vector3(0.12f, 0.6f, 0.12f));
            SiegeBody.Part(root, PrimitiveType.Cube, glass, new Vector3(0f, 1.45f, 0f), new Vector3(0.7f, 0.12f, 0.7f), new Vector3(0f, 45f, 0f));
            SiegeBody.Part(root, PrimitiveType.Cube, glass * 1.4f, new Vector3(0f, 3.25f, 0.05f), new Vector3(0.36f, 0.6f, 0.36f), new Vector3(0f, 45f, 0f));
            for (int i = 0; i < 8; i++)
            {
                float turn = 22.5f + i * 45f;
                Quaternion round = Quaternion.Euler(0f, turn, 0f);
                SiegeBody.Part(root, PrimitiveType.Cube, glass * (0.8f + 0.1f * (i % 3)), round * new Vector3(0f, 2.75f, 0.75f), new Vector3(0.1f, 0.1f, 1.1f), new Vector3(-32f, turn, 0f));
                SiegeBody.Part(root, PrimitiveType.Cube, glass * 1.2f, round * new Vector3(0f, 2.1f, 1.35f), new Vector3(0.08f, 1.9f, 0.08f), new Vector3(-14f, turn, 0f));
                SiegeBody.Part(root, PrimitiveType.Sphere, light, round * new Vector3(0f, 1.15f, 1.58f), Vector3.one * 0.16f);
            }
            radius = 0.9f;
            return 3.6f;
        }

        // A knot of storm cloud with a pale mask, bolts for arms and rings of wind instead of legs.
        static float BuildTempest(Transform root, out float radius)
        {
            var cloud = new Color(0.28f, 0.31f, 0.42f);
            var bolt = new Color(1f, 0.95f, 0.55f);
            var mask = new Color(0.86f, 0.88f, 0.95f);
            for (int i = 0; i < 4; i++)
                SiegeBody.Part(root, PrimitiveType.Cylinder, cloud * (0.7f + 0.15f * i), new Vector3(0.08f * (i % 2 * 2 - 1), 0.25f + 0.38f * i, 0f), new Vector3(0.5f + 0.32f * i, 0.09f, 0.5f + 0.32f * i), new Vector3(6f * (i % 2 * 2 - 1), 0f, 5f));
            SiegeBody.Part(root, PrimitiveType.Sphere, cloud, new Vector3(0f, 2.2f, 0f), new Vector3(1.7f, 1.3f, 1.4f));
            foreach (float side in new[] { -1f, 1f })
            {
                SiegeBody.Part(root, PrimitiveType.Sphere, cloud * 1.25f, new Vector3(0.75f * side, 2.65f, -0.1f), Vector3.one * 1.05f);
                // Two strokes of a zigzag.
                SiegeBody.Part(root, PrimitiveType.Cube, bolt, new Vector3(1.35f * side, 2.15f, 0.35f), new Vector3(0.14f, 0.9f, 0.14f), new Vector3(-20f, 0f, 38f * side));
                SiegeBody.Part(root, PrimitiveType.Cube, bolt, new Vector3(1.4f * side, 1.5f, 0.7f), new Vector3(0.11f, 0.95f, 0.11f), new Vector3(-30f, 0f, -34f * side));
                SiegeBody.Part(root, PrimitiveType.Cube, bolt, new Vector3(0.14f * side, 3.02f, 0.62f), new Vector3(0.14f, 0.07f, 0.06f), new Vector3(0f, 0f, 18f * side));
            }
            SiegeBody.Part(root, PrimitiveType.Sphere, cloud * 0.85f, new Vector3(0f, 3.05f, 0f), new Vector3(1f, 0.9f, 0.9f));
            SiegeBody.Part(root, PrimitiveType.Cube, mask, new Vector3(0f, 2.95f, 0.52f), new Vector3(0.52f, 0.62f, 0.12f));
            radius = 1f;
            return 3.5f;
        }

        // Low in front and huge behind: a pale belly full of eggs dragged along by six legs, with a crest and two mandibles.
        static float BuildMatriarch(Transform root, out float radius)
        {
            var shell = new Color(0.3f, 0.12f, 0.24f);
            var flesh = new Color(0.72f, 0.55f, 0.52f);
            var egg = new Color(0.55f, 0.95f, 0.5f);
            SiegeBody.Part(root, PrimitiveType.Sphere, flesh, new Vector3(0f, 1.75f, -0.85f), new Vector3(2.1f, 2f, 2.3f));
            for (int i = 0; i < 7; i++)
            {
                Vector3 off = Quaternion.Euler(-35f + 24f * (i % 3), -75f + 25f * i, 0f) * Vector3.back;
                SiegeBody.Part(root, PrimitiveType.Sphere, egg, new Vector3(0f, 1.85f, -0.85f) + Vector3.Scale(off, new Vector3(0.95f, 0.9f, 1.02f)), Vector3.one * 0.38f);
            }
            SiegeBody.Part(root, PrimitiveType.Cube, shell, new Vector3(0f, 1.85f, 0.35f), new Vector3(1.15f, 1.1f, 1f), new Vector3(-20f, 0f, 0f));
            SiegeBody.Part(root, PrimitiveType.Sphere, shell * 1.4f, new Vector3(0f, 2.45f, 0.95f), new Vector3(0.75f, 0.65f, 0.85f));
            for (int i = -1; i <= 1; i++)
                SiegeBody.Part(root, PrimitiveType.Cube, shell * 1.8f, new Vector3(0.25f * i, 2.95f, 0.65f), new Vector3(0.1f, 0.75f, 0.2f), new Vector3(-30f, 0f, -20f * i));
            foreach (float side in new[] { -1f, 1f })
            {
                SiegeBody.Part(root, PrimitiveType.Cube, flesh * 1.25f, new Vector3(0.22f * side, 2.15f, 1.4f), new Vector3(0.12f, 0.14f, 0.6f), new Vector3(15f, -14f * side, 0f));
                for (int leg = 0; leg < 3; leg++)
                {
                    float z = 0.75f - 0.65f * leg;
                    SiegeBody.Part(root, PrimitiveType.Cube, shell * 1.2f, new Vector3(1f * side, 1.75f, z), new Vector3(0.95f, 0.16f, 0.16f), new Vector3(0f, 0f, 28f * side));
                    SiegeBody.Part(root, PrimitiveType.Cube, shell * 0.9f, new Vector3(1.5f * side, 0.98f, z), new Vector3(0.13f, 2f, 0.13f), new Vector3(0f, 0f, 9f * side));
                }
            }
            radius = 1.25f;
            return 3.2f;
        }
    }
}
