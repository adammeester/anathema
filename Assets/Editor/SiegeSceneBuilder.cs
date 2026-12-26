using System;
using System.Collections.Generic;
using System.IO;
using Anathema.Siege;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Anathema.EditorTools
{
    // Builds Siege's own map: a ruined causeway city over a chasm. A round plaza for the shrine and the merchant, and three
    // lanes to the gates, each in its own colour. Every measure that matters in play comes from SiegeMap.
    //
    // - The chasm is what tells players where they can't go, so the walls stay low: the camera looks down at 55 degrees from
    //   the bottom of the screen, and a wall there would hide whoever stands behind it (see Headroom). What really holds
    //   characters in is invisible and solid all the way out, so a leap can't find a landing spot beyond the edge either.
    // - All stonework is collected by Masonry into one mesh per material and part of the map, saved inside the scene: over a
    //   thousand stones in a few dozen objects.
    public static class SiegeSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/" + SiegeMap.Scene + ".unity";
        const string MaterialDir = "Assets/Materials";

        const float Half = SiegeMap.LaneWidth * 0.5f, Plaza = SiegeMap.PlazaRadius;
        const float Depth = -11f; // the floor of the chasm

        static System.Random random;
        static Transform root;
        static Material pavingA, pavingB, pavingC, padA, padB, mortar, wall, wallDark, trim, rock, chasm, iron, fire, pool;
        static Material[] inlay, cloth, flame;

        [MenuItem("Anathema/Rebuild Siege Map")]
        public static void Build()
        {
            // Run from the command line, Unity starts in an untitled scene, and none can be made beside that.
            if (Application.isBatchMode) EditorSceneManager.OpenScene($"Assets/Scenes/{Net.NetGame.MenuScene}.unity");
            Scene previous = SceneManager.GetActiveScene();
            BuildScene();
            if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
            NetSceneBuilder.RegisterScenes();
            AssetDatabase.SaveAssets();
        }

        // Built beside whatever is open, which is left untouched.
        internal static void BuildScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            random = new System.Random(7); // the same ruins every time
            root = new GameObject("Map").transform;
            MakeMaterials();

            var sun = new GameObject("Directional Light").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            sun.intensity = 0.85f;
            sun.color = new Color(0.84f, 0.9f, 1f);
            sun.transform.rotation = Quaternion.Euler(52f, -38f, 0f);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.26f, 0.28f, 0.33f);
            ArenaSceneBuilder.CreateCamera(null);
            foreach (GameObject go in scene.GetRootGameObjects())
                if (go.TryGetComponent(out Camera camera)) camera.backgroundColor = new Color(0.03f, 0.04f, 0.07f);

            BuildPlaza();
            BuildShopPad();
            for (int lane = 0; lane < SiegeMap.Lanes; lane++) BuildLane(lane);
            BuildChasm();
            BuildEdges();

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorSceneManager.CloseScene(scene, true);
        }

        // --- The plaza --------------------------------------------------------------------------------------------------------

        static void BuildPlaza()
        {
            // One part per lane, so that no part is lit by more lights than the camera draws properly.
            var parts = new Masonry[SiegeMap.Lanes];
            for (int lane = 0; lane < parts.Length; lane++) parts[lane] = new Masonry("Plaza " + SiegeMap.LaneName(lane));
            const float Third = 360f / SiegeMap.Lanes;
            float first = AngleOf(LanePoint(0, 16f, 0f)) - Third * 0.5f;
            Masonry At(float angle) => parts[Mathf.FloorToInt(Mathf.Repeat(angle - first, 360f) / Third) % parts.Length];

            // Rings of paving round the shrine, parted by bands of paler stone.
            void Ring(Material often, Material sometimes, Material seldom, float inner, float outer, float slab)
            {
                int count = Mathf.RoundToInt(Mathf.PI * (inner + outer) / slab);
                float step = 360f / count, angle = Between(0f, step), gap = 0.03f / inner * Mathf.Rad2Deg;
                for (int i = 0; i < count; i++, angle += step)
                    Arc(At(angle + step * 0.5f), Pick(often, often, often, sometimes, sometimes, seldom), Vector3.zero, angle + gap, angle + step - gap, inner + 0.03f, outer - 0.03f, 0f, Between(0f, 0.03f), 0.05f, 4);
            }
            Ring(trim, trim, trim, 3.05f, 3.5f, 1.8f);
            Ring(pavingB, pavingA, pavingB, 3.5f, 5.6f, 2.3f);
            Ring(pavingA, pavingB, pavingC, 5.6f, 7.8f, 2.6f);
            Ring(trim, trim, trim, 7.8f, 8.2f, 2.2f);
            Ring(pavingB, pavingA, pavingB, 8.2f, 10.6f, 2.7f);
            Ring(pavingA, pavingC, pavingB, 10.6f, 13f, 2.8f);
            Ring(trim, trim, trim, 13f, 13.4f, 2.4f);
            Ring(pavingB, pavingA, pavingB, 13.4f, 15.6f, 2.7f);
            Ring(wallDark, pavingB, wallDark, 15.6f, Plaza, 2.4f);

            for (int lane = 0; lane < SiegeMap.Lanes; lane++)
            {
                Masonry stone = parts[lane];
                Arc(stone, mortar, Vector3.zero, first + lane * Third, first + (lane + 1) * Third, 0f, Plaza + 0.1f, -0.04f, -0.04f, 0f, 24);
                Arc(stone, wallDark, Vector3.zero, first + lane * Third, first + (lane + 1) * Third, 0f, 3f, 0f, 0.02f, 0f, 16);
                // The lane's marks run on to the shrine: where its enemies come from can be read from the middle.
                foreach (float at in new[] { 6.6f, 9.4f, 11.8f, 14.5f }) Chevron(stone, lane, at, 0.8f);

                float from = AngleOf(LanePoint(lane, 16f, 0f)) + MouthAngle, to = from + 360f / SiegeMap.Lanes - 2f * MouthAngle;
                for (float a = from + 3f; a < to - 3f;)
                {
                    float next = Mathf.Min(a + Between(5f, 9f), to - 3f);
                    Vector3 at = Polar(Vector3.zero, (a + next) * 0.5f, Plaza + 0.35f);
                    Arc(At(a), wall, Vector3.zero, a + 0.1f, next - 0.1f, Plaza, Plaza + 0.7f, -0.2f, Headroom(at, 0.35f, Between(0.75f, 1.25f)), 0.08f, 3);
                    Rubble(At(a), Polar(Vector3.zero, a + Between(0f, 4f), Plaza - 0.4f), 2);
                    a = next;
                }
                Arc(stone, wallDark, Vector3.zero, from - 2f, to + 2f, Plaza, Plaza + 0.85f, Depth, -0.1f, 0f, 24);
                // The floor is darker along the wall, but not across the lanes' mouths.
                Vector3 Shade(int i, float radius) => Polar(Vector3.up * 0.05f, Mathf.Lerp(from, to, i / 18f), radius);
                Color Dark(int i) => new Color(0f, 0f, 0f, 0.45f * Mathf.Clamp01(Mathf.Min(i, 18 - i) / 3f));
                for (int i = 0; i < 18; i++) stone.Fade(pool, Shade(i, 14.8f), Shade(i + 1, 14.8f), Shade(i, Plaza), Shade(i + 1, Plaza), Dark(i), Dark(i + 1));
                for (float a = from + 6f; a < to; a += 12.5f)
                {
                    stone = At(a);
                    Vector3 at = Polar(Vector3.zero, a, Plaza + 1.35f);
                    stone.Block(wallDark, Polar(Vector3.zero, a, Plaza + 1.2f) + Vector3.up * (Depth * 0.5f - 0.6f), Facing(a), new Vector3(1.7f, -Depth - 1.2f, 1.4f), 0.15f);
                    BrokenColumn(stone, at, 0.55f, -1f, Headroom(at, 0.6f, Between(1.4f, 5.2f)), wall);
                }

                // Two fallen drums near the edge: something to stand behind when bolts fly.
                foreach (float off in new[] { -24f, 24f })
                {
                    float a = (from + to) * 0.5f + off;
                    Vector3 at = Polar(Vector3.zero, a, 14.6f);
                    stone = At(a);
                    stone.Drum(wall, at, 1f, 0.95f, 0f, 0.6f, 12, 0.08f, Between(0f, 30f));
                    stone.Drum(wall, at + new Vector3(0.05f, 0f, 0.04f), 0.93f, 0.9f, 0.58f, 1.2f, 12, 0.14f, Between(0f, 30f));
                    stone.Glow(pool, at + Vector3.up * 0.045f, 1.9f, Color.black, 0.7f);
                    Rubble(stone, at + Polar(Vector3.zero, Between(0f, 360f), 1.3f), 3);
                    var cover = Solid("Cover").AddComponent<CapsuleCollider>();
                    cover.transform.position = at;
                    cover.radius = 1f;
                    cover.height = 3f;
                    cover.center = Vector3.up * 0.6f;
                }
            }

            // Years of weather: stains and cracks.
            for (int i = 0; i < 26; i++)
            {
                float a = Between(0f, 360f), r = Mathf.Sqrt(Between(0.1f, 1f)) * 15f;
                At(a).Glow(pool, Polar(Vector3.up * 0.045f, a, r), Between(1.5f, 3.8f), Color.black, Between(0.12f, 0.3f));
            }
            for (int i = 0; i < 22; i++)
            {
                float a = Between(0f, 360f);
                Crack(At(a), Polar(Vector3.zero, a, Between(4.5f, 16f)), Between(1.2f, 2.8f));
            }
            foreach (Masonry part in parts) part.Emit(root);
            Shine("Center Glow", new Vector3(0f, 4.5f, 0f), new Color(1f, 0.8f, 0.5f), 16f, 1.4f);
        }

        // Half the angle a lane's mouth takes out of the plaza's edge.
        static readonly float MouthAngle = Mathf.Asin(Half / Plaza) * Mathf.Rad2Deg;

        // The merchant's stall is put here by the game itself (SiegeShop.Build), facing the shrine.
        static void BuildShopPad()
        {
            var stone = new Masonry("Shop Pad");
            Vector3 at = SiegeMap.Shop;
            float around = AngleOf(at);
            Arc(stone, wallDark, at, 0f, 360f, 0f, SiegeMap.ShopPad, 0f, 0.06f, 0f, 48);
            Arc(stone, trim, at, 0f, 360f, SiegeMap.ShopPad - 0.35f, SiegeMap.ShopPad - 0.05f, 0f, 0.08f, 0.02f, 48);
            for (int i = 0; i < 16; i++)
                Arc(stone, i % 2 == 0 ? padA : padB, at, around + i * 22.5f + 0.4f, around + i * 22.5f + 22.1f, 2.45f, SiegeMap.ShopPad - 0.4f, 0f, 0.07f, 0.03f, 4);
            Arc(stone, trim, at, 0f, 360f, 2.15f, 2.4f, 0f, 0.08f, 0.02f, 40);
            for (int i = 0; i < 8; i++)
                Arc(stone, i % 2 == 0 ? padB : padA, at, around + i * 45f + 0.8f, around + i * 45f + 44.2f, 0.1f, 2.1f, 0f, 0.07f, 0.03f, 6);
            // Lanterns on the edge of the plaza behind it, the only warm light away from the shrine.
            foreach (float off in new[] { -17f, 17f })
            {
                Vector3 post = Polar(Vector3.zero, around + off, Plaza + 0.9f);
                stone.Block(wall, post + Vector3.up * 0.9f, Facing(around + off), new Vector3(1.1f, 2.2f, 1.1f), 0.12f);
                Brazier(stone, post + Vector3.up * 2f, fire);
                Shine("Torch Light", post + Vector3.up * 3f - post.normalized * 3.5f, new Color(1f, 0.7f, 0.36f), 12f, 1.7f);
            }
            stone.Glow(pool, at + Vector3.up * 0.09f, SiegeMap.ShopPad + 1f, new Color(1f, 0.66f, 0.3f), 0.16f);
            stone.Emit(root);
        }

        // --- The lanes --------------------------------------------------------------------------------------------------------

        static void BuildLane(int lane)
        {
            Color color = SiegeMap.LaneColor(lane);
            float end = LaneLength(lane), middle = (Plaza + end) * 0.5f;
            string laneName = SiegeMap.LaneName(lane);
            var near = new Masonry(laneName + " Near");
            var far = new Masonry(laneName + " Far");
            Masonry At(float s) => s < middle ? near : far;

            // Rows of worn slabs between two inlaid lines of the lane's colour. The first row follows the plaza's edge.
            var rows = new List<float> { Plaza - 1.5f };
            while (rows[rows.Count - 1] < end - 3.6f) rows.Add(rows[rows.Count - 1] + Between(1.9f, 2.9f));
            rows.Add(end);
            const float Paved = Half - 0.6f;
            for (int r = 0; r + 1 < rows.Count; r++)
            {
                Masonry stone = At(rows[r]);
                float cut = -Paved;
                while (cut < Paved - 0.01f)
                {
                    float next = cut + Between(1.7f, 3.1f);
                    if (next > Paved - 1.2f) next = Paved;
                    float middling = cut < 0f && next > 0f ? 0f : Mathf.Min(Mathf.Abs(cut), Mathf.Abs(next)); // where the plaza reaches furthest
                    Strip(stone, Pick(pavingA, pavingB, pavingA, pavingC, pavingB), lane, AfterPlaza(rows[r], middling) + 0.03f, rows[r + 1] - 0.03f, cut + 0.03f, next - 0.03f, 0f, Between(0f, 0.03f), 0.05f, 2);
                    cut = next;
                }
            }
            for (float s = Plaza - 1.5f; s < end; s += 3.2f)
            {
                float to = Mathf.Min(s + 3.2f, end);
                Strip(At(s), mortar, lane, s, to, -Half - 0.1f, Half + 0.1f, -0.04f, -0.04f, 0f, 2);
                At(s).Glow(pool, LanePoint(lane, Between(s, to), Between(-3f, 3f)) + Vector3.up * 0.045f, Between(1.4f, 3f), Color.black, Between(0.15f, 0.35f));
                if (random.NextDouble() < 0.6) Crack(At(s), LanePoint(lane, Between(Plaza + 1f, end), Between(-3f, 3f)), Between(1.2f, 2.6f));
                foreach (float side in new[] { -1f, 1f })
                {
                    float from = AfterPlaza(s, Half);
                    if (from >= to - 0.2f) continue;
                    Strip(At(s), inlay[lane], lane, from + 0.03f, to - 0.03f, side * (Half - 0.55f), side * (Half - 0.28f), -0.04f, 0.035f, 0.02f, 2);
                    Strip(At(s), wallDark, lane, from, to, side * (Half - 0.24f), side * Half, -0.04f, 0.04f, 0f, 2);
                    Vector3 Shade(float along, float d) => LanePoint(lane, along, side * d) + Vector3.up * 0.05f;
                    var dark = new Color(0f, 0f, 0f, 0.4f);
                    At(s).Fade(pool, Shade(from, Half - 2f), Shade(to, Half - 2f), Shade(from, Half - 0.6f), Shade(to, Half - 0.6f), dark, dark);
                    Rubble(At(s), Shade(Between(from, to), Half - 0.35f), 2);
                }
            }

            // One, two or three bars across the mouth and before the gate: the lanes can be told apart without their colours.
            for (int bar = 0; bar <= lane; bar++)
                foreach (float s in new[] { Plaza + 1.1f + bar * 0.75f, end - 4.6f - bar * 0.75f })
                    Strip(At(s), inlay[lane], lane, s, s + 0.3f, -2.4f, 2.4f, 0f, 0.05f, 0.02f, 1);
            for (float s = Plaza + 8f; s < end - 7f; s += 3.6f) Chevron(At(s), lane, s, 1f);

            foreach (float side in new[] { -1f, 1f })
            {
                // Parapets, broken down here and there.
                for (float s = Plaza + 0.9f; s < end - 0.3f;)
                {
                    float to = Mathf.Min(s + Between(1.5f, 3f), end);
                    float height = Headroom(LanePoint(lane, (s + to) * 0.5f, side * (Half + 0.35f)), 0.3f, Between(0.8f, 1.35f));
                    if (random.NextDouble() < 0.18) height *= 0.55f;
                    Strip(At(s), wall, lane, s + 0.04f, to - 0.04f, side * Half, side * (Half + 0.7f), -0.2f, height, 0.08f, 2);
                    s = to;
                }
                // The causeway's flank, with buttresses going down into the dark.
                for (float s = Plaza - 1f; s < end; s += 4.25f)
                {
                    Strip(At(s), wallDark, lane, s, Mathf.Min(s + 4.25f, end), side * (Half - 0.1f), side * (Half + 0.85f), Depth, -0.1f, 0f, 2);
                    Strip(At(s), wallDark, lane, s + 1.6f, s + 2.9f, side * (Half + 0.85f), side * (Half + 1.7f), Depth, -1.1f, 0.3f, 1);
                }

                // Pillars, with a fire and, where there is room for one, a banner in the lane's colour.
                for (int i = 0; i < 4; i++)
                {
                    float s = Plaza + 1.2f + i * 9.6f;
                    Vector3 at = LanePoint(lane, s, side * (Half + (i == 0 ? 1f : 0.75f)));
                    Quaternion turn = LaneFacing(lane, s);
                    float width = i == 0 ? 1.8f : 1.25f;
                    float top = Headroom(at, width * 0.5f, i == 0 ? 3.6f : Between(2.4f, 3.4f));
                    At(s).Block(wall, at + Vector3.up * (top * 0.5f - 0.5f), turn, new Vector3(width, top + 1f, width), 0.12f);
                    At(s).Block(wallDark, at + Vector3.up * (top + 0.08f), turn, new Vector3(width + 0.25f, 0.22f, width + 0.25f), 0.06f);
                    At(s).Block(trim, at + Vector3.up * (top + 0.22f), turn, new Vector3(width * 0.7f, 0.14f, width * 0.7f), 0.04f);
                    Brazier(At(s), at + Vector3.up * (top + 0.28f), flame[lane], i == 0 ? 1.3f : 1f);
                    if (top >= 2f) Banner(At(s), lane, at + Vector3.up * (top - 0.1f), turn, width, 0.95f, top * 0.75f);
                    Pool(At(s), LanePoint(lane, s, side * (Half - 1.2f)), 3.6f, color, 0.3f);
                }
            }
            foreach (float s in new[] { Plaza + 3f, Plaza + 16f, end - 4f })
                Shine("Brazier Light", LanePoint(lane, s, 0f) + Vector3.up * 3.4f, color, 13f, 1.2f);

            BuildGate(far, lane, end);
            near.Emit(root);
            far.Emit(root);
        }

        // A dark doorway in a stump of city wall. The game lights it up while a wave uses it (SiegeGame.BuildGate).
        static void BuildGate(Masonry stone, int lane, float end)
        {
            Quaternion turn = LaneFacing(lane, end);
            Vector3 P(float s, float d, float y) => LanePoint(lane, end, d) + turn * Vector3.forward * s + Vector3.up * y;
            void Tower(float s, float d, float height, Vector3 size)
            {
                Vector3 at = P(s, d, 0f);
                height = Headroom(at, Mathf.Max(size.x, size.z) * 0.6f, height);
                stone.Block(wall, at + Vector3.up * ((height + Depth) * 0.5f), turn, new Vector3(size.x, height - Depth, size.z), 0.2f);
                if (height < 4.5f)
                {
                    // In front of the gate, as the camera sees it: only a stump is left, and what fell off it.
                    for (int i = 0; i < 5; i++)
                        stone.Block(Pick(wall, wallDark), at + turn * new Vector3(Between(-1f, 1f), 0f, Between(-1.4f, -0.4f)) + Vector3.up * height, Tumbled(), new Vector3(Between(0.5f, 1.1f), Between(0.3f, 0.6f), Between(0.5f, 1.1f)), 0.1f);
                    return;
                }
                stone.Block(wallDark, at + Vector3.up * (height + 0.12f), turn, new Vector3(size.x + 0.35f, 0.3f, size.z + 0.35f), 0.08f);
                foreach (float x in new[] { -1f, 1f })
                    foreach (float z in new[] { -1f, 1f })
                        stone.Block(wall, at + turn * new Vector3(x * size.x * 0.4f, 0f, z * size.z * 0.4f) + Vector3.up * (height + 0.5f), turn, new Vector3(0.75f, Between(0.5f, 0.9f), 0.75f), 0.1f);
                stone.Block(trim, at + Vector3.up * (height + 0.35f), turn, new Vector3(1.3f, 0.3f, 1.3f), 0.08f);
                Brazier(stone, at + Vector3.up * (height + 0.5f), flame[lane], 1.5f);
                Banner(stone, lane, at + Vector3.up * (height - 0.2f), turn, 3.4f, 1.5f, height * 0.7f);
            }

            stone.Block(chasm, P(0.3f, 0f, 1.9f), turn, new Vector3(SiegeMap.LaneWidth, 3.8f, 0.5f), 0f);
            stone.Block(wallDark, P(2.4f, 0f, (3.8f + Depth) * 0.5f), turn, new Vector3(SiegeMap.LaneWidth + 9f, 3.8f - Depth, 3.6f), 0.2f);
            for (int i = -3; i <= 3; i++)
                if (i != 1) stone.Block(wall, P(2.2f + Between(-0.2f, 0.2f), i * 2.6f, 4.1f), turn, new Vector3(1.5f, Between(0.5f, 1.3f), 3f), 0.12f);
            Tower(1.2f, Half + 1.5f, 5f, new Vector3(2.8f, 0f, 3.4f));
            Tower(1.2f, -Half - 1.5f, 5f, new Vector3(2.8f, 0f, 3.4f));
            // What is left of the arch.
            foreach (float side in new[] { -1f, 1f })
                stone.Block(wall, P(0.4f, side * (Half - (side < 0f ? 1.1f : 0.6f)), 4.1f), turn, new Vector3(side < 0f ? 2.6f : 1.6f, 0.9f, 1.3f), 0.15f);
        }

        // --- The chasm --------------------------------------------------------------------------------------------------------

        static void BuildChasm()
        {
            var stone = new Masonry("Chasm");
            stone.Block(chasm, Vector3.up * (Depth - 0.5f), Quaternion.identity, new Vector3(260f, 1f, 260f), 0f);
            for (int placed = 0, tries = 0; placed < 130 && tries < 4000; tries++)
            {
                Vector3 at = Polar(Vector3.zero, Between(0f, 360f), Between(18f, 72f));
                float away = Vector3.Distance(at, SiegeMap.Keep(at, 0f));
                float size = Between(1.2f, 4f);
                if (away < size + 1.6f || away > 17f) continue;
                placed++;
                if (random.NextDouble() < 0.18) BrokenColumn(stone, at, Between(0.5f, 0.9f), Depth, Between(-7f, -2.5f), wallDark);
                else stone.Crag(rock, at, size, Depth, Between(-9f, -3.5f), random);
            }
            stone.Emit(root);
        }

        // --- What holds characters in -------------------------------------------------------------------------------------------

        // The floor, and solid ground everywhere round it: far thicker than any leap is long, so every landing check fails out
        // there and backs off to where it came from. All of it lies outside SiegeMap's floor, whatever the angle.
        static void BuildEdges()
        {
            const float Thick = 30f, Low = -1f, High = 8f;
            void Wall(Vector3 inner, Vector3 outward, float from, float to)
            {
                var box = Solid("Edge").AddComponent<BoxCollider>();
                box.transform.SetPositionAndRotation(inner, Quaternion.LookRotation(outward));
                box.center = new Vector3((from + to) * 0.5f, (Low + High) * 0.5f, Thick * 0.5f);
                box.size = new Vector3(to - from, High - Low, Thick);
            }

            var ground = Solid("Ground").AddComponent<BoxCollider>();
            ground.center = Vector3.down * 0.5f;
            ground.size = new Vector3(180f, 1f, 180f);

            for (int lane = 0; lane < SiegeMap.Lanes; lane++)
            {
                IReadOnlyList<Vector3> path = SiegeMap.Path(lane);
                for (int leg = 0; leg + 1 < path.Count; leg++)
                {
                    Vector3 along = (path[leg + 1] - path[leg]).normalized, right = Vector3.Cross(Vector3.up, along);
                    float length = Vector3.Distance(path[leg], path[leg + 1]);
                    foreach (float side in new[] { -1f, 1f })
                    {
                        // Two parts of a lane meet at an angle: the walls on the outside of the bend are longer, those inside shorter.
                        float start = leg == 0 ? Mathf.Sqrt(Plaza * Plaza - Half * Half) : -Miter(path, leg, side);
                        float stop = leg + 2 == path.Count ? length : length + Miter(path, leg + 1, side);
                        float a = side > 0f ? -stop : start, b = side > 0f ? -start : stop;
                        Wall(path[leg] + right * (side * Half), right * side, a, b);
                    }
                    if (leg + 2 < path.Count)
                    {
                        // ...and leave a wedge open between them.
                        Vector3 next = (path[leg + 2] - path[leg + 1]).normalized;
                        float side = Mathf.Sign(-Vector3.Dot(right, next));
                        Vector3 corner = Vector3.Cross(Vector3.up, (along + next).normalized) * side;
                        Wall(path[leg + 1] + corner * (Half / Mathf.Cos(Vector3.Angle(along, next) * 0.5f * Mathf.Deg2Rad)), corner, -Thick * 0.2f, Thick * 0.2f);
                    }
                    else Wall(path[leg + 1], along, -Half - Thick, Half + Thick);
                }

                // The plaza's edge as far as the next lane. Next to a mouth the walls are only as wide as the edge itself.
                const int Pieces = 12;
                float from = AngleOf(path[1]) + MouthAngle, step = (360f / SiegeMap.Lanes - 2f * MouthAngle) / Pieces;
                for (int i = 0; i < Pieces; i++)
                {
                    float half = (i == 0 || i == Pieces - 1 ? Plaza : Plaza + Thick) * Mathf.Tan(step * 0.5f * Mathf.Deg2Rad);
                    Vector3 outward = Polar(Vector3.zero, from + (i + 0.5f) * step, 1f);
                    Wall(outward * Plaza, outward, -half, half);
                }
            }
        }

        // How much longer the wall on this side of a lane is than its middle line, where the lane bends.
        static float Miter(IReadOnlyList<Vector3> path, int joint, float side)
        {
            Vector3 before = (path[joint] - path[joint - 1]).normalized, after = (path[joint + 1] - path[joint]).normalized;
            float turn = Vector3.SignedAngle(before, after, Vector3.up); // to the right
            return Half * Mathf.Tan(turn * 0.5f * Mathf.Deg2Rad) * -side;
        }

        static GameObject Solid(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            return go;
        }

        // --- Measures ---------------------------------------------------------------------------------------------------------

        static float Between(float low, float high) => low + (float)random.NextDouble() * (high - low);
        static Material Pick(params Material[] from) => from[random.Next(from.Length)];
        static Quaternion Tumbled() => Quaternion.Euler(Between(-20f, 20f), Between(0f, 360f), Between(-20f, 20f));
        static float AngleOf(Vector3 p) => Mathf.Atan2(p.z, p.x) * Mathf.Rad2Deg;
        static Quaternion Facing(float angle) => Quaternion.Euler(0f, 90f - angle, 0f);
        static Vector3 Polar(Vector3 centre, float angle, float radius) =>
            centre + new Vector3(Mathf.Cos(angle * Mathf.Deg2Rad), 0f, Mathf.Sin(angle * Mathf.Deg2Rad)) * radius;

        // The most a thing standing here may measure (up to `wanted`) without hiding any floor, and whoever is on it, from the
        // camera at the bottom of the screen. Half a metre is always allowed: it only covers feet.
        static float Headroom(Vector3 at, float halfWidth, float wanted)
        {
            for (float back = 0.2f; back < wanted; back += 0.2f)
                foreach (float side in new[] { -halfWidth, 0f, halfWidth })
                    if (SiegeMap.Inside(at + new Vector3(side, 0f, back))) return Mathf.Max(0.5f, back);
            return wanted;
        }

        static float LaneLength(int lane)
        {
            IReadOnlyList<Vector3> path = SiegeMap.Path(lane);
            float length = 0f;
            for (int i = 0; i + 1 < path.Count; i++) length += Vector3.Distance(path[i], path[i + 1]);
            return length;
        }

        // The middle line of a lane at `s` metres from the shrine, and the way it runs there. Turns gradually at a bend, so the
        // rows of stone fan out round it.
        static Vector3 LaneMiddle(int lane, float s, out Vector3 along)
        {
            const float Turn = 2.5f;
            IReadOnlyList<Vector3> path = SiegeMap.Path(lane);
            int leg = 0;
            float start = 0f, length = Vector3.Distance(path[0], path[1]);
            while (leg + 2 < path.Count && s > start + length)
            {
                start += length;
                leg++;
                length = Vector3.Distance(path[leg], path[leg + 1]);
            }
            along = (path[leg + 1] - path[leg]).normalized;
            Vector3 at = path[leg] + along * (s - start);
            float before = s - start, after = start + length - s;
            if (leg > 0 && before < Turn) along = Vector3.Slerp((path[leg] - path[leg - 1]).normalized, along, 0.5f + before / Turn * 0.5f);
            else if (leg + 2 < path.Count && after < Turn) along = Vector3.Slerp((path[leg + 2] - path[leg + 1]).normalized, along, 0.5f + after / Turn * 0.5f);
            return at;
        }

        static Vector3 LanePoint(int lane, float s, float d)
        {
            Vector3 at = LaneMiddle(lane, s, out Vector3 along);
            return at + Vector3.Cross(Vector3.up, along) * d;
        }

        static Quaternion LaneFacing(int lane, float s)
        {
            LaneMiddle(lane, s, out Vector3 along);
            return Quaternion.LookRotation(along);
        }

        // `s`, or where the plaza's edge crosses this part of the lane if that is further out.
        static float AfterPlaza(float s, float d) => Mathf.Max(s, Mathf.Sqrt(Plaza * Plaza - d * d));

        // --- Pieces -----------------------------------------------------------------------------------------------------------

        // A stone following a lane between two distances from the shrine and two offsets from its middle line.
        static void Strip(Masonry stone, Material material, int lane, float from, float to, float left, float right, float bottom, float top, float bevel, int steps)
        {
            var a = new Vector3[steps + 1];
            var b = new Vector3[steps + 1];
            for (int i = 0; i <= steps; i++)
            {
                float s = Mathf.Lerp(from, to, i / (float)steps);
                a[i] = LanePoint(lane, s, left);
                b[i] = LanePoint(lane, s, right);
            }
            stone.Slab(material, a, b, bottom, top, bevel);
        }

        // A stone following a circle.
        static void Arc(Masonry stone, Material material, Vector3 centre, float fromAngle, float toAngle, float inner, float outer, float bottom, float top, float bevel, int steps)
        {
            var a = new Vector3[steps + 1];
            var b = new Vector3[steps + 1];
            for (int i = 0; i <= steps; i++)
            {
                float angle = Mathf.Lerp(fromAngle, toAngle, i / (float)steps);
                a[i] = Polar(centre, angle, inner);
                b[i] = Polar(centre, angle, outer);
            }
            stone.Slab(material, a, b, bottom, top, bevel);
        }

        static void Crack(Masonry stone, Vector3 at, float length)
        {
            const int Turns = 5;
            float angle = Between(0f, 360f);
            var a = new Vector3[Turns];
            var b = new Vector3[Turns];
            for (int i = 0; i < Turns; i++)
            {
                Vector3 across = Polar(Vector3.zero, angle + 90f, Mathf.Sin((i + 0.3f) / Turns * Mathf.PI) * 0.045f);
                a[i] = at - across;
                b[i] = at + across;
                angle += Between(-45f, 45f);
                at = Polar(at, angle, length / Turns);
            }
            stone.Slab(mortar, a, b, 0.034f, 0.034f, 0f);
        }

        // Small enough to walk through: it has no collider.
        static void Rubble(Masonry stone, Vector3 at, int count)
        {
            for (int i = 0; i < count; i++)
            {
                float size = Between(0.1f, 0.26f);
                stone.Block(Pick(wall, wallDark), Polar(new Vector3(at.x, size * 0.3f, at.z), Between(0f, 360f), Between(0f, 0.35f)), Tumbled(), new Vector3(size, size * 0.7f, size * Between(0.7f, 1.2f)), 0f);
            }
        }

        // An arrowhead in the floor, pointing at the shrine.
        static void Chevron(Masonry stone, int lane, float s, float size)
        {
            foreach (float side in new[] { -1f, 1f })
                stone.Slab(inlay[lane],
                    new[] { LanePoint(lane, s - 0.5f * size, 0f), LanePoint(lane, s + 0.25f * size, side * 0.95f * size) },
                    new[] { LanePoint(lane, s - 0.05f * size, 0f), LanePoint(lane, s + 0.7f * size, side * 0.95f * size) }, 0f, 0.05f, 0.02f);
        }

        static void BrokenColumn(Masonry stone, Vector3 at, float radius, float bottom, float top, Material material)
        {
            stone.Drum(material, at, radius, radius * 0.88f, bottom, top - 0.25f, 10, 0.05f, Between(0f, 36f));
            stone.Crag(material, at, radius * 0.8f, top - 0.3f, top, random);
        }

        static void Brazier(Masonry stone, Vector3 at, Material burning, float size = 1f)
        {
            stone.Drum(iron, at, 0.25f * size, 0.52f * size, 0f, 0.35f * size, 8, 0.04f, 0f);
            stone.Drum(burning, at, 0.4f * size, 0.02f, 0.3f * size, 1.35f * size, 6, 0f, 15f);
            stone.Drum(burning, at + new Vector3(0.16f, 0f, 0.08f) * size, 0.22f * size, 0.02f, 0.3f * size, 0.95f * size, 5, 0f, 50f);
            stone.Glow(pool, at + Vector3.up * (0.45f * size), 1.7f * size, burning.color, 0.4f); // the air round it
        }

        // Cloth on the side of a pillar that faces the camera, with as many stripes as the lane's number.
        static void Banner(Masonry stone, int lane, Vector3 pillar, Quaternion turn, float pillarWidth, float width, float drop)
        {
            while (Vector3.Dot(turn * Vector3.forward, Vector3.forward) < 0.7f) turn *= Quaternion.Euler(0f, 90f, 0f);
            Vector3 top = pillar + turn * Vector3.back * (pillarWidth * 0.5f + 0.1f);
            Quaternion lean = turn * Quaternion.Euler(6f, 0f, 0f);
            stone.Block(iron, top, turn, new Vector3(width + 0.25f, 0.1f, 0.1f), 0f);
            stone.Block(cloth[lane], top + lean * Vector3.down * (drop * 0.5f), lean, new Vector3(width, drop, 0.05f), 0f);
            for (int i = 0; i <= lane; i++)
                stone.Block(pavingC, top + lean * new Vector3(0f, -drop * 0.3f - i * 0.32f, -0.04f), lean, new Vector3(width * 0.62f, 0.14f, 0.04f), 0f);
        }

        // Light lying on the floor. Cheaper than a real light, and there however few of those the quality setting allows.
        static void Pool(Masonry stone, Vector3 at, float radius, Color color, float strength) => stone.Glow(pool, at + Vector3.up * 0.06f, radius, color, strength);

        static void Shine(string name, Vector3 at, Color color, float range, float intensity)
        {
            var light = new GameObject(name).AddComponent<Light>();
            light.transform.SetParent(root, false);
            light.transform.position = at;
            light.type = LightType.Point;
            light.color = color;
            light.range = range;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
        }

        // --- Materials --------------------------------------------------------------------------------------------------------

        static void MakeMaterials()
        {
            pavingA = Stone("SiegePavingA", new Color(0.35f, 0.35f, 0.36f));
            pavingB = Stone("SiegePavingB", new Color(0.29f, 0.295f, 0.31f));
            pavingC = Stone("SiegePavingC", new Color(0.4f, 0.395f, 0.385f));
            padA = Stone("SiegePadA", new Color(0.47f, 0.4f, 0.31f));
            padB = Stone("SiegePadB", new Color(0.4f, 0.34f, 0.27f));
            mortar = Stone("SiegeMortar", new Color(0.12f, 0.12f, 0.14f));
            wall = Stone("SiegeWall", new Color(0.42f, 0.42f, 0.43f));
            wallDark = Stone("SiegeWallDark", new Color(0.2f, 0.205f, 0.225f));
            trim = Stone("SiegeTrim", new Color(0.52f, 0.43f, 0.28f));
            rock = Stone("SiegeRock", new Color(0.13f, 0.135f, 0.16f));
            chasm = Stone("SiegeChasm", new Color(0.03f, 0.035f, 0.055f));
            iron = Stone("SiegeIron", new Color(0.12f, 0.12f, 0.14f));
            fire = Unlit("SiegeFire", new Color(1f, 0.78f, 0.4f), -1);
            pool = Unlit("SiegePool", Color.white, 2960); // under every marked attack and the drifting mist

            inlay = new Material[SiegeMap.Lanes];
            cloth = new Material[SiegeMap.Lanes];
            flame = new Material[SiegeMap.Lanes];
            for (int i = 0; i < SiegeMap.Lanes; i++)
            {
                Color c = SiegeMap.LaneColor(i);
                inlay[i] = Stone("SiegeInlay" + (i + 1), c * 0.5f, c * 0.24f);
                cloth[i] = Stone("SiegeCloth" + (i + 1), c * 0.62f, c * 0.08f);
                flame[i] = Unlit("SiegeFlame" + (i + 1), Color.Lerp(c, Color.white, 0.35f), -1);
            }
        }

        static Material Stone(string name, Color color, Color glow = default)
        {
            Material material = Saved(name, "Standard", color);
            material.SetFloat("_Glossiness", 0.12f);
            if (glow.maxColorComponent <= 0f) return material;
            glow.a = 1f;
            material.EnableKeyword("_EMISSION");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            material.SetColor("_EmissionColor", glow);
            return material;
        }

        static Material Unlit(string name, Color color, int queue)
        {
            Material material = Saved(name, "Sprites/Default", color);
            material.renderQueue = queue;
            return material;
        }

        // The colours above are written into the asset on every build, so this file is the place to change them.
        static Material Saved(string name, string shader, Color color)
        {
            string path = $"{MaterialDir}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                Directory.CreateDirectory(MaterialDir);
                AssetDatabase.CreateAsset(material = new Material(Shader.Find(shader)), path);
            }
            color.a = 1f;
            material.color = color;
            EditorUtility.SetDirty(material);
            return material;
        }

        // --- Stonework ----------------------------------------------------------------------------------------------------------

        // Collects flat-shaded stones and turns them into one mesh per material.
        sealed class Masonry
        {
            sealed class Heap
            {
                public readonly List<Vector3> Corners = new List<Vector3>(), Normals = new List<Vector3>();
                public readonly List<Color> Colors = new List<Color>();
                public readonly List<int> Triangles = new List<int>();
            }

            readonly string name;
            readonly Dictionary<Material, Heap> heaps = new Dictionary<Material, Heap>();

            public Masonry(string name) => this.name = name;

            public void Emit(Transform parent)
            {
                Transform part = new GameObject(name).transform;
                part.SetParent(parent, false);
                foreach (KeyValuePair<Material, Heap> h in heaps)
                {
                    var mesh = new Mesh { name = name + " " + h.Key.name, indexFormat = h.Value.Corners.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                    mesh.SetVertices(h.Value.Corners);
                    if (h.Value.Colors.Count > 0) mesh.SetColors(h.Value.Colors);
                    else mesh.SetNormals(h.Value.Normals);
                    mesh.SetTriangles(h.Value.Triangles, 0);
                    mesh.RecalculateBounds();
                    var go = new GameObject(h.Key.name);
                    go.transform.SetParent(part, false);
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var shown = go.AddComponent<MeshRenderer>();
                    shown.sharedMaterial = h.Key;
                    if (h.Key.shader.name == "Standard") continue;
                    shown.shadowCastingMode = ShadowCastingMode.Off;
                    shown.receiveShadows = false;
                }
            }

            Heap HeapOf(Material material)
            {
                if (!heaps.TryGetValue(material, out Heap heap)) heaps[material] = heap = new Heap();
                return heap;
            }

            // A flat face, turned to the side `outward` points to. `d` may equal `c` for a triangle.
            void Face(Material material, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward)
            {
                Vector3 normal = Vector3.Cross(b - a, c - a) + Vector3.Cross(c - a, d - a);
                if (normal.sqrMagnitude < 1e-10f) return;
                normal.Normalize();
                if (Vector3.Dot(normal, outward) < 0f)
                {
                    (b, d) = (d, b);
                    normal = -normal;
                }
                Heap heap = HeapOf(material);
                int first = heap.Corners.Count;
                heap.Corners.AddRange(new[] { a, b, c, d });
                heap.Normals.AddRange(new[] { normal, normal, normal, normal });
                heap.Triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
            }

            static Vector3 Up(Vector3 p, float y) => new Vector3(p.x, y, p.z);

            // A stone between two rows of points, seen from above, with its upper edges worn off by `bevel`.
            public void Slab(Material material, Vector3[] near, Vector3[] far, float bottom, float top, float bevel)
            {
                int last = near.Length - 1;
                var a = (Vector3[])near.Clone();
                var b = (Vector3[])far.Clone();
                Vector3 start = (near[1] + far[1] - near[0] - far[0]).normalized * bevel, stop = (near[last] + far[last] - near[last - 1] - far[last - 1]).normalized * bevel;
                for (int i = 0; i <= last; i++)
                {
                    Vector3 over = (far[i] - near[i]).normalized * bevel;
                    a[i] += over;
                    b[i] -= over;
                }
                a[0] += start;
                b[0] += start;
                a[last] -= stop;
                b[last] -= stop;

                float edge = top - bevel;
                for (int i = 0; i < last; i++)
                {
                    Vector3 across = far[i] - near[i];
                    Face(material, Up(a[i], top), Up(a[i + 1], top), Up(b[i + 1], top), Up(b[i], top), Vector3.up);
                    if (bevel > 0f)
                    {
                        Face(material, Up(near[i], edge), Up(near[i + 1], edge), Up(a[i + 1], top), Up(a[i], top), Vector3.up);
                        Face(material, Up(far[i], edge), Up(far[i + 1], edge), Up(b[i + 1], top), Up(b[i], top), Vector3.up);
                    }
                    if (bottom >= edge - 0.001f) continue;
                    Face(material, Up(near[i], bottom), Up(near[i + 1], bottom), Up(near[i + 1], edge), Up(near[i], edge), -across);
                    Face(material, Up(far[i], bottom), Up(far[i + 1], bottom), Up(far[i + 1], edge), Up(far[i], edge), across);
                }
                foreach (int i in new[] { 0, last })
                {
                    Vector3 outward = i == 0 ? -start : stop;
                    if (bevel > 0f) Face(material, Up(near[i], edge), Up(far[i], edge), Up(b[i], top), Up(a[i], top), Vector3.up);
                    else outward = i == 0 ? near[0] - near[1] : near[last] - near[last - 1];
                    if (bottom < edge - 0.001f) Face(material, Up(near[i], bottom), Up(far[i], bottom), Up(far[i], edge), Up(near[i], edge), outward);
                }
            }

            // A box with worn edges all round.
            public void Block(Material material, Vector3 at, Quaternion turn, Vector3 size, float bevel)
            {
                Vector3 half = size * 0.5f;
                bevel = Mathf.Min(bevel, Mathf.Min(half.x, Mathf.Min(half.y, half.z)) * 0.8f);
                for (int axis = 0; axis < 3; axis++)
                {
                    int u = (axis + 1) % 3, v = (axis + 2) % 3;
                    foreach (float side in new[] { -1f, 1f })
                    {
                        Vector3 Corner(int normalAxis, float s, float su, float sv, int ua, int va)
                        {
                            Vector3 p = Vector3.zero;
                            p[normalAxis] = s * half[normalAxis];
                            p[ua] = su * (half[ua] - bevel);
                            p[va] = sv * (half[va] - bevel);
                            return at + turn * p;
                        }
                        Vector3 outward = Vector3.zero;
                        outward[axis] = side;
                        Face(material, Corner(axis, side, -1f, -1f, u, v), Corner(axis, side, 1f, -1f, u, v), Corner(axis, side, 1f, 1f, u, v), Corner(axis, side, -1f, 1f, u, v), turn * outward);
                        if (bevel <= 0f) continue;
                        foreach (float other in new[] { -1f, 1f }) // the worn edge to the neighbouring face on the next axis
                        {
                            Vector3 slant = outward;
                            slant[u] = other;
                            Face(material, Corner(axis, side, other, -1f, u, v), Corner(axis, side, other, 1f, u, v),
                                Corner(u, other, 1f, side, v, axis), Corner(u, other, -1f, side, v, axis), turn * slant);
                        }
                    }
                }
                if (bevel <= 0f) return;
                for (int i = 0; i < 8; i++) // and the eight corners
                {
                    var way = new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1);
                    Vector3 inner = Vector3.Scale(way, half - Vector3.one * bevel);
                    Vector3 Tip(Vector3 axis) => at + turn * (inner + Vector3.Scale(way, axis) * bevel);
                    Face(material, Tip(Vector3.right), Tip(Vector3.up), Tip(Vector3.forward), Tip(Vector3.forward), turn * way);
                }
            }

            // A round stone standing upright: a drum of a column, a bowl, or a flame when it runs to a point.
            public void Drum(Material material, Vector3 at, float bottomRadius, float topRadius, float bottom, float top, int sides, float bevel, float turn)
            {
                Vector3 Rim(int i, float radius, float y)
                {
                    float a = (turn + i * 360f / sides) * Mathf.Deg2Rad;
                    return new Vector3(at.x + Mathf.Cos(a) * radius, at.y + y, at.z + Mathf.Sin(a) * radius);
                }
                for (int i = 0; i < sides; i++)
                {
                    Vector3 outward = Rim(i, 1f, 0f) + Rim(i + 1, 1f, 0f) - 2f * at;
                    Face(material, Rim(i, bottomRadius, bottom), Rim(i + 1, bottomRadius, bottom), Rim(i + 1, topRadius, top - bevel), Rim(i, topRadius, top - bevel), outward);
                    if (bevel > 0f) Face(material, Rim(i, topRadius, top - bevel), Rim(i + 1, topRadius, top - bevel), Rim(i + 1, topRadius - bevel, top), Rim(i, topRadius - bevel, top), outward + Vector3.up);
                    Vector3 middle = new Vector3(at.x, at.y + top, at.z);
                    Face(material, middle, Rim(i, topRadius - bevel, top), Rim(i + 1, topRadius - bevel, top), Rim(i + 1, topRadius - bevel, top), Vector3.up);
                }
            }

            // A lump of rock: wide at the bottom, uneven at the top.
            public void Crag(Material material, Vector3 at, float radius, float bottom, float top, System.Random random)
            {
                const int Sides = 7;
                float R(float low, float high) => low + (float)random.NextDouble() * (high - low);
                var low = new Vector3[Sides];
                var high = new Vector3[Sides];
                float turn = R(0f, 50f), rise = (top - bottom) * 0.25f;
                for (int i = 0; i < Sides; i++)
                {
                    float a = (turn + (i + R(-0.25f, 0.25f)) * 360f / Sides) * Mathf.Deg2Rad;
                    var way = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    low[i] = Up(at + way * (radius * R(1f, 1.25f)), at.y + bottom);
                    high[i] = Up(at + way * (radius * R(0.45f, 0.85f)), at.y + top - R(0f, rise));
                }
                Vector3 peak = Up(at + new Vector3(R(-0.2f, 0.2f), 0f, R(-0.2f, 0.2f)) * radius, at.y + top);
                for (int i = 0; i < Sides; i++)
                {
                    int j = (i + 1) % Sides;
                    Vector3 outward = low[i] + low[j] - 2f * Up(at, at.y + bottom);
                    Face(material, low[i], low[j], high[j], high[j], outward);
                    Face(material, low[i], high[j], high[i], high[i], outward);
                    Face(material, peak, high[i], high[j], high[j], Vector3.up);
                }
            }

            // A shadow growing from nothing on one side to `colorA` and `colorB` at the corners of the other.
            public void Fade(Material material, Vector3 clearA, Vector3 clearB, Vector3 fullA, Vector3 fullB, Color colorA, Color colorB)
            {
                Heap heap = HeapOf(material);
                int first = heap.Corners.Count;
                heap.Corners.AddRange(new[] { clearA, clearB, fullB, fullA });
                heap.Colors.AddRange(new[] { Color.clear, Color.clear, colorB, colorA });
                heap.Triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
            }

            // A pool of light, or a stain: full in the middle, nothing at the rim.
            public void Glow(Material material, Vector3 at, float radius, Color color, float strength)
            {
                const int Sides = 24;
                Heap heap = HeapOf(material);
                int first = heap.Corners.Count;
                heap.Corners.Add(at);
                heap.Colors.Add(new Color(color.r, color.g, color.b, strength));
                for (int i = 0; i <= Sides; i++)
                {
                    float a = i * Mathf.PI * 2f / Sides;
                    heap.Corners.Add(at + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius);
                    heap.Colors.Add(new Color(color.r, color.g, color.b, 0f));
                    if (i > 0) heap.Triangles.AddRange(new[] { first, first + i + 1, first + i });
                }
            }
        }
    }
}
