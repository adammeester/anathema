using System.IO;
using Anathema.Siege;
using UnityEditor;
using UnityEngine;

namespace Anathema.EditorTools
{
    // The stonework of the floors Siege's special events are held on: two prefabs in Resources, which a run puts in place itself
    // (SiegeArenas.Build), so Siege.unity knows nothing of them. Cut from the same stone as the map, with its own marks:
    //
    // - The common arena is a broken temple floor with a ring of braziers. Pale rings every few metres let players judge how far
    //   the giant's blows reach.
    // - The duel arena is smaller and richer: a star of gold in the middle and red cloth round it.
    //
    // What stands on the camera's side of the floor stays low, as on the map (see Headroom), and nothing on the floor itself
    // is in anybody's way: an arena has no cover.
    public static partial class SiegeSceneBuilder
    {
        const string CommonArena = "Assets/Resources/" + SiegeArenas.CommonPrefab + ".prefab", DuelArena = "Assets/Resources/" + SiegeArenas.DuelPrefab + ".prefab";

        [MenuItem("Anathema/Rebuild Siege Arenas")]
        public static void BuildArenas()
        {
            MakeMaterials();
            Directory.CreateDirectory(Path.GetDirectoryName(CommonArena));
            BuildArena(CommonArena, SiegeArenas.Common, 11);
            BuildArena(DuelArena, SiegeArenas.FirstDuel, 23);
            AssetDatabase.SaveAssets();
        }

        // Built round the origin, as the prefab will stand round the middle of its arena.
        static void BuildArena(string path, int arena, int seed)
        {
            random = new System.Random(seed); // the same ruin every time
            var made = new GameObject(Path.GetFileNameWithoutExtension(path));
            root = made.transform;
            float radius = SiegeArenas.Radius(arena);
            bool duel = arena != SiegeArenas.Common;

            // Thirds, so that no part is lit by more lights than the camera draws properly, and each is culled by itself.
            const int Thirds = 3;
            var parts = new Masonry[Thirds];
            for (int i = 0; i < Thirds; i++) parts[i] = new Masonry("Stone " + (i + 1));
            Masonry At(float angle) => parts[Mathf.FloorToInt(Mathf.Repeat(angle, 360f) / (360f / Thirds)) % Thirds];
            // How high something may stand here without hiding the floor from the camera.
            float Room(Vector3 at, float halfWidth, float wanted) => Headroom(at + SiegeArenas.Centre(arena), halfWidth, wanted);

            void Ring(Material often, Material sometimes, float inner, float outer, float slab)
            {
                int count = Mathf.RoundToInt(Mathf.PI * (inner + outer) / slab);
                float step = 360f / count, angle = Between(0f, step), gap = 0.03f / Mathf.Max(inner, 0.5f) * Mathf.Rad2Deg;
                for (int i = 0; i < count; i++, angle += step)
                    Arc(At(angle + step * 0.5f), Pick(often, often, sometimes), Vector3.zero, angle + gap, angle + step - gap, inner + 0.03f, outer - 0.03f, 0f, Between(0f, 0.03f), 0.05f, 4);
            }

            for (int i = 0; i < Thirds; i++)
            {
                float from = i * 360f / Thirds, to = from + 360f / Thirds;
                Arc(parts[i], mortar, Vector3.zero, from, to, 0f, radius + 0.1f, -0.04f, -0.04f, 0f, 24);
                // The rock the floor stands on, going down into the dark.
                Arc(parts[i], wallDark, Vector3.zero, from, to, radius, radius + 0.85f, Depth, -0.1f, 0f, 24);
            }

            Material floorA = duel ? pavingB : pavingA, floorB = duel ? padB : pavingB;
            Ring(wallDark, pavingB, 1.2f, duel ? 3.4f : 4.4f, 2.2f);
            if (duel)
            {
                Ring(trim, trim, 3.4f, 3.75f, 1.8f);
                Ring(floorA, floorB, 3.75f, 6f, 2.4f);
                Ring(floorB, floorA, 6f, 8.4f, 2.7f);
                Ring(trim, trim, 8.4f, 8.75f, 2f);
                Ring(floorA, floorB, 8.75f, 11f, 2.6f);
                Ring(wallDark, floorA, 11f, radius, 2.3f);
            }
            else
            {
                Ring(pavingC, pavingC, 4.4f, 4.8f, 1.9f);
                Ring(floorA, floorB, 4.8f, 7f, 2.5f);
                Ring(floorB, floorA, 7f, 9.2f, 2.7f);
                Ring(pavingC, pavingC, 9.2f, 9.6f, 2.1f);
                Ring(floorA, floorB, 9.6f, 11.8f, 2.7f);
                Ring(floorB, floorA, 11.8f, 14f, 2.8f);
                Ring(pavingC, pavingC, 14f, 14.4f, 2.3f);
                Ring(wallDark, floorB, 14.4f, radius, 2.6f);
            }

            // The mark in the middle: a round stone with a star running out from it.
            parts[0].Drum(trim, Vector3.zero, 1.2f, 1.2f, -0.03f, 0.03f, 20, 0.03f, 0f);
            parts[0].Drum(wallDark, Vector3.zero, 0.8f, 0.8f, 0f, 0.045f, 16, 0.015f, 0f);
            int rays = duel ? 8 : 6;
            for (int i = 0; i < rays; i++)
            {
                float a = 90f + i * 360f / rays, reach = duel ? i % 2 == 0 ? 3.3f : 2.4f : 4.2f;
                Vector3 across = Polar(Vector3.zero, a + 90f, duel ? 0.3f : 0.22f), foot = Polar(Vector3.zero, a, 1.3f), tip = Polar(Vector3.zero, a, reach);
                At(a).Slab(trim, new[] { foot - across, tip - across * 0.08f }, new[] { foot + across, tip + across * 0.08f }, 0f, 0.05f, 0.015f);
            }

            // The edge: low broken walls, columns behind them, fire between.
            for (float a = 0f; a < 356f;)
            {
                float next = Mathf.Min(a + Between(6f, 11f), 360f);
                Vector3 at = Polar(Vector3.zero, (a + next) * 0.5f, radius + 0.35f);
                Arc(At(a), wall, Vector3.zero, a + 0.15f, next - 0.15f, radius, radius + 0.7f, -0.2f, Room(at, 0.35f, Between(0.75f, 1.3f)), 0.08f, 3);
                Rubble(At(a), Polar(Vector3.zero, a + Between(0f, 4f), radius - 0.35f), 2);
                a = next;
            }
            for (int i = 0; i < Thirds; i++)
            {
                const int Steps = 24;
                float from = i * 360f / Thirds, step = 360f / Thirds / Steps;
                var dark = new Color(0f, 0f, 0f, 0.45f);
                Vector3 Shade(int k, float r) => Polar(Vector3.up * 0.05f, from + k * step, r);
                for (int k = 0; k < Steps; k++) parts[i].Fade(pool, Shade(k, radius - 2.2f), Shade(k + 1, radius - 2.2f), Shade(k, radius), Shade(k + 1, radius), dark, dark);
            }

            Material burning = duel ? flame[0] : fire;
            const int Columns = 12;
            for (int i = 0; i < Columns; i++)
            {
                float a = 15f + i * 360f / Columns;
                Masonry stone = At(a);
                Vector3 at = Polar(Vector3.zero, a, radius + 1.55f);
                stone.Block(wallDark, Polar(Vector3.zero, a, radius + 1.3f) + Vector3.up * (Depth * 0.5f - 0.6f), Facing(a), new Vector3(2.1f, -Depth - 1.2f, 1.7f), 0.15f);
                if (i % 2 == 0)
                {
                    float high = Room(at, 0.7f, duel ? 5.4f : Between(2.4f, 5.6f));
                    BrokenColumn(stone, at, 0.6f, -1f, high, wall);
                    if (duel && high > 3f) Cloth(stone, at, high);
                    continue;
                }
                stone.Block(wall, at + Vector3.down * 0.4f, Facing(a), new Vector3(1.1f, 1.1f, 1.1f), 0.08f);
                float size = Room(at, 0.5f, 1.4f) > 1.2f ? 1f : 0.55f; // a small one where it would stand before the floor
                Brazier(stone, at + Vector3.up * 0.15f, burning, size);
                Pool(stone, Polar(Vector3.zero, a, radius - 1.2f), 3.4f, burning.color, 0.13f);
            }

            // Years of weather: stains and cracks.
            for (int i = 0; i < (duel ? 12 : 22); i++)
            {
                float a = Between(0f, 360f), r = Mathf.Sqrt(Between(0.1f, 1f)) * (radius - 2f);
                At(a).Glow(pool, Polar(Vector3.up * 0.045f, a, r), Between(1.4f, 3.4f), Color.black, Between(0.12f, 0.28f));
            }
            for (int i = 0; i < (duel ? 9 : 18); i++)
            {
                float a = Between(0f, 360f);
                Crack(At(a), Polar(Vector3.zero, a, Between(4f, radius - 1f)), Between(1.2f, 2.6f));
            }

            // Other ruins standing in the dark round it, and the bottom of the chasm far below.
            parts[0].Block(chasm, Vector3.up * (Depth - 0.5f), Quaternion.identity, new Vector3(110f, 1f, 110f), 0f);
            for (int i = 0; i < 26; i++)
            {
                float a = Between(0f, 360f), size = Between(1.2f, 3.4f);
                Vector3 at = Polar(Vector3.zero, a, radius + size + Between(3f, 14f));
                if (random.NextDouble() < 0.3) BrokenColumn(At(a), at, Between(0.5f, 0.9f), Depth, Between(-6f, -2f), wallDark);
                else At(a).Crag(rock, at, size, Depth, Between(-8f, -2.5f), random);
            }

            foreach (Masonry part in parts) part.Emit(root);
            Shine("Center Glow", new Vector3(0f, 5f, 0f), duel ? new Color(1f, 0.72f, 0.45f) : new Color(0.9f, 0.88f, 1f), radius * 1.3f, 1.5f);
            SaveWithMeshes(made, path);
        }

        // Red cloth hanging from a column, on the side that faces the camera.
        static void Cloth(Masonry stone, Vector3 column, float high)
        {
            Vector3 top = column + new Vector3(0f, high - 0.7f, -0.72f);
            stone.Block(iron, top, Quaternion.identity, new Vector3(1.35f, 0.1f, 0.1f), 0f);
            stone.Block(rug, top + Vector3.down * 1.15f, Quaternion.Euler(5f, 0f, 0f), new Vector3(1.1f, 2.3f, 0.05f), 0f);
            stone.Block(trim, top + new Vector3(0f, -1.9f, -0.12f), Quaternion.Euler(5f, 0f, 0f), new Vector3(1.1f, 0.14f, 0.04f), 0f);
        }

        // A mesh made here belongs to no file, and a prefab can only point at what is in one: so they go into the prefab's own.
        static void SaveWithMeshes(GameObject made, string path)
        {
            foreach (Object old in File.Exists(path) ? AssetDatabase.LoadAllAssetsAtPath(path) : new Object[0])
                if (old is Mesh) Object.DestroyImmediate(old, true);
            PrefabUtility.SaveAsPrefabAsset(made, path);
            foreach (MeshFilter shown in made.GetComponentsInChildren<MeshFilter>()) AssetDatabase.AddObjectToAsset(shown.sharedMesh, path);
            PrefabUtility.SaveAsPrefabAsset(made, path);
            Object.DestroyImmediate(made);
        }
    }
}
