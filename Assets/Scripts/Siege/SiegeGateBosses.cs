using UnityEngine;

namespace Anathema.Siege
{
    // The two enemies that come with breakable gates: the warden a gate lets out as it falls, and the last of the final bosses.
    // Their names and bodies, as SiegeBosses has them for the others. What they do is in SiegeGateBossBrains.
    public static class SiegeGateBosses
    {
        public static string Title(SiegeEnemyKind kind) =>
            kind == SiegeEnemyKind.GateWarden ? "A gate warden heads for the shrine" : "The Gatemaster comes for the shrine";

        public static string Name(SiegeEnemyKind kind) => kind == SiegeEnemyKind.GateWarden ? "Gate Warden" : "The Gatemaster";

        public static float Build(SiegeEnemyKind kind, Transform root, out float radius, out string displayName)
        {
            displayName = Name(kind);
            return kind == SiegeEnemyKind.GateWarden ? BuildWarden(root, SiegeMap.LaneColor(LaneOf(root.position)), out radius) : BuildGatemaster(root, out radius);
        }

        public static SiegeBrain Brain(SiegeEnemyKind kind) => kind == SiegeEnemyKind.GateWarden ? new GateWardenBrain() : (SiegeBrain)new GatemasterBrain();

        // The lane whose gate something was created at. Every machine creates it in the same place, so nothing has to be sent.
        public static int LaneOf(Vector3 at)
        {
            int best = 0;
            for (int lane = 1; lane < SiegeMap.Lanes; lane++)
                if ((SiegeMap.Gate(lane) - at).sqrMagnitude < (SiegeMap.Gate(best) - at).sqrMagnitude) best = lane;
            return best;
        }

        // One leaf of the gate, up and walking: planks under iron bands with the arch still at the top, a piece of the portcullis
        // for a shield and the bar that held it shut for a weapon. What glows on it has its lane's colour.
        static float BuildWarden(Transform root, Color accent, out float radius)
        {
            var plank = new Color(0.46f, 0.29f, 0.16f);
            var iron = new Color(0.24f, 0.25f, 0.29f);
            var stone = new Color(0.4f, 0.4f, 0.42f);
            for (int i = -2; i <= 2; i++)
            {
                float height = 2.2f - 0.12f * i * i;
                SiegeBody.Part(root, PrimitiveType.Cube, plank * (i % 2 == 0 ? 1f : 0.78f), new Vector3(0.38f * i, 0.75f + height * 0.5f, 0f), new Vector3(0.36f, height, 0.5f));
            }
            foreach (float y in new[] { 1.15f, 1.75f, 2.35f })
            {
                SiegeBody.Part(root, PrimitiveType.Cube, iron, new Vector3(0f, y, 0f), new Vector3(1.98f, 0.2f, 0.62f));
                foreach (float x in new[] { -0.76f, 0f, 0.76f })
                    SiegeBody.Part(root, PrimitiveType.Sphere, accent, new Vector3(x, y, 0.31f), Vector3.one * 0.16f);
            }
            foreach (float side in new[] { -1f, 1f })
            {
                SiegeBody.Part(root, PrimitiveType.Cube, stone * 0.8f, new Vector3(0.5f * side, 0.4f, 0.05f), new Vector3(0.6f, 0.8f, 0.75f));
                SiegeBody.Part(root, PrimitiveType.Cube, iron * 1.2f, new Vector3(1.2f * side, 2.55f, 0f), new Vector3(0.75f, 0.5f, 0.85f), new Vector3(0f, 0f, -12f * side));
                SiegeBody.Part(root, PrimitiveType.Cube, accent, new Vector3(1.23f * side, 2.83f, 0f), new Vector3(0.6f, 0.08f, 0.62f), new Vector3(0f, 0f, -12f * side));
                SiegeBody.Part(root, PrimitiveType.Capsule, iron * 0.8f, new Vector3(1.25f * side, 1.9f, 0.35f), new Vector3(0.36f, 0.6f, 0.36f), new Vector3(-45f, 0f, 0f));
                SiegeBody.Part(root, PrimitiveType.Sphere, accent, new Vector3(0.24f * side, 2.72f, 0.3f), Vector3.one * 0.2f); // eyes
            }
            SiegeBody.Part(root, PrimitiveType.Cube, iron, new Vector3(0f, 2.98f, 0f), new Vector3(1.05f, 0.22f, 0.66f));

            // The shield, held out in front of its left side. The points of the bars show below the last crosspiece.
            for (int i = 0; i < 4; i++)
                SiegeBody.Part(root, PrimitiveType.Cube, iron * 1.5f, new Vector3(-1.75f + 0.36f * i, 1.45f, 1f), new Vector3(0.12f, 2f, 0.12f), new Vector3(-14f, 0f, 0f));
            foreach (float y in new[] { 0.95f, 1.55f, 2.15f })
                SiegeBody.Part(root, PrimitiveType.Cube, iron * 1.5f, new Vector3(-1.21f, y, 1f + (1.45f - y) * 0.25f), new Vector3(1.3f, 0.12f, 0.14f), new Vector3(-14f, 0f, 0f));

            // The bar, carried like a ram.
            SiegeBody.Part(root, PrimitiveType.Cube, plank * 1.25f, new Vector3(1.3f, 1.5f, 1f), new Vector3(0.34f, 0.34f, 2.8f), new Vector3(-8f, 0f, 0f));
            foreach (float z in new[] { -0.2f, 2.25f })
                SiegeBody.Part(root, PrimitiveType.Cube, z > 0f ? accent : iron, new Vector3(1.3f, 1.5f + (z - 1f) * 0.14f, z), new Vector3(0.46f, 0.46f, 0.36f), new Vector3(-8f, 0f, 0f));
            radius = 1.05f;
            return 3.1f;
        }

        // The widest of them all: it carries a whole gateway on its back, with a lamp for every lane on top and chains from the
        // arch to its wrists, and swings the key to it.
        static float BuildGatemaster(Transform root, out float radius)
        {
            var bronze = new Color(0.2f, 0.42f, 0.38f);
            var stone = new Color(0.66f, 0.63f, 0.56f);
            var iron = new Color(0.3f, 0.31f, 0.35f);
            var gold = new Color(0.9f, 0.68f, 0.22f);
            foreach (float side in new[] { -1f, 1f })
            {
                SiegeBody.Part(root, PrimitiveType.Cube, bronze * 0.7f, new Vector3(0.5f * side, 0.65f, 0.1f), new Vector3(0.7f, 1.3f, 0.85f));
                SiegeBody.Part(root, PrimitiveType.Sphere, bronze * 1.25f, new Vector3(1.1f * side, 2.65f, 0.15f), new Vector3(1f, 0.85f, 1f));
                SiegeBody.Part(root, PrimitiveType.Capsule, bronze * 0.85f, new Vector3(1.3f * side, 1.95f, 0.5f), new Vector3(0.5f, 0.7f, 0.5f), new Vector3(-35f, 0f, 0f));
                // The gateway: a pillar on each side, with its foot and its head.
                SiegeBody.Part(root, PrimitiveType.Cube, stone, new Vector3(1.6f * side, 2.1f, -0.75f), new Vector3(0.6f, 3f, 0.7f));
                SiegeBody.Part(root, PrimitiveType.Cube, stone * 0.8f, new Vector3(1.6f * side, 0.55f, -0.75f), new Vector3(0.8f, 0.35f, 0.9f));
                SiegeBody.Part(root, PrimitiveType.Cube, stone * 0.8f, new Vector3(1.6f * side, 3.35f, -0.75f), new Vector3(0.8f, 0.25f, 0.9f));
                for (int i = 0; i < 6; i++)
                    SiegeBody.Part(root, PrimitiveType.Cube, iron * (i % 2 == 0 ? 1.7f : 1.1f), Vector3.Lerp(new Vector3(1.75f * side, 3.2f, -0.3f), new Vector3(1.45f * side, 1.55f, 0.95f), i / 5f),
                        i % 2 == 0 ? new Vector3(0.22f, 0.34f, 0.1f) : new Vector3(0.1f, 0.34f, 0.22f), new Vector3(-35f, 0f, 0f));
            }
            SiegeBody.Part(root, PrimitiveType.Cube, stone, new Vector3(0f, 3.65f, -0.75f), new Vector3(4f, 0.45f, 0.8f));
            for (int i = -2; i <= 2; i++)
                SiegeBody.Part(root, PrimitiveType.Cube, iron, new Vector3(0.48f * i, 2.75f, -0.8f), new Vector3(0.12f, 1.4f, 0.12f));
            for (int lane = 0; lane < SiegeMap.Lanes; lane++)
                SiegeBody.Part(root, PrimitiveType.Sphere, SiegeMap.LaneColor(lane), new Vector3(1.35f * (lane - (SiegeMap.Lanes - 1) * 0.5f), 3.98f, -0.75f), Vector3.one * 0.5f);

            SiegeBody.Part(root, PrimitiveType.Cube, bronze, new Vector3(0f, 2f, 0.05f), new Vector3(1.7f, 1.6f, 1.1f));
            SiegeBody.Part(root, PrimitiveType.Cube, gold * 0.8f, new Vector3(0f, 1.3f, 0.08f), new Vector3(1.8f, 0.25f, 1.2f));
            SiegeBody.Part(root, PrimitiveType.Cube, iron * 0.7f, new Vector3(0f, 2.05f, 0.61f), new Vector3(0.24f, 0.6f, 0.08f)); // a keyhole
            SiegeBody.Part(root, PrimitiveType.Sphere, iron * 0.7f, new Vector3(0f, 2.35f, 0.58f), new Vector3(0.44f, 0.44f, 0.16f));
            SiegeBody.Part(root, PrimitiveType.Cube, bronze * 0.6f, new Vector3(0f, 3.05f, 0.25f), new Vector3(0.72f, 0.7f, 0.7f));
            SiegeBody.Part(root, PrimitiveType.Cube, stone * 1.3f, new Vector3(0f, 3f, 0.6f), new Vector3(0.5f, 0.55f, 0.08f));

            // The key, held slanting forward so that all of it shows from above.
            Transform key = new GameObject("Key").transform;
            key.SetParent(root, false);
            key.localPosition = new Vector3(1.45f, 1.45f, 1.15f);
            key.localRotation = Quaternion.Euler(62f, 0f, 0f);
            SiegeBody.Part(key, PrimitiveType.Cylinder, gold, new Vector3(0f, 0.35f, 0f), new Vector3(0.2f, 1.35f, 0.2f));
            for (int i = 0; i < 8; i++)
            {
                Vector3 spoke = Quaternion.Euler(0f, 0f, i * 45f) * Vector3.up;
                SiegeBody.Part(key, PrimitiveType.Cube, gold, new Vector3(0f, -1.4f, 0f) + spoke * 0.42f, new Vector3(0.36f, 0.16f, 0.16f), new Vector3(0f, 0f, i * 45f));
            }
            SiegeBody.Part(key, PrimitiveType.Cube, gold, new Vector3(0.38f, 1.55f, 0f), new Vector3(0.62f, 0.22f, 0.16f));
            SiegeBody.Part(key, PrimitiveType.Cube, gold, new Vector3(0.3f, 1.1f, 0f), new Vector3(0.46f, 0.22f, 0.16f));
            radius = 1.35f;
            return 4f;
        }
    }
}
