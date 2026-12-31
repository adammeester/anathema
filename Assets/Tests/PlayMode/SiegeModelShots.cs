using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Anathema.Combat;
using Anathema.Siege;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Debug = UnityEngine.Debug;

namespace Anathema.Tests
{
    // Pictures of enemy models in a real run, seen through the game's camera, and what a crowd of them costs. Not part of a test run:
    // ask for it by name (-testFilter Anathema.Tests.SiegeModelShots), without -nographics.
    //   -siegeShots <folder>       where the pictures go (or SIEGE_SHOTS in the environment, which a built player sees too)
    //   -siegeModels A,B,C         which models, by default all (SIEGE_MODELS)
    //   -siegeDrawing skeletal     the other way of drawing them (SIEGE_DRAWING); Cost and Deaths show both by themselves
    [Explicit]
    public class SiegeModelShots : SiegeEventRun
    {
        const int Wide = 1920, High = 1080;

        static string Setting(string argument, string variable, string otherwise)
        {
            string[] args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, argument);
            return at >= 0 && at + 1 < args.Length ? args[at + 1] : Environment.GetEnvironmentVariable(variable) ?? otherwise;
        }

        static string Folder => Setting("-siegeShots", "SIEGE_SHOTS", Path.Combine(Application.persistentDataPath, "SiegeShots"));
        static string[] Models => Setting("-siegeModels", "SIEGE_MODELS", string.Join(",", SiegeModelTests.All)).Split(',').Select(m => m.Trim()).ToArray();

        static void Shoot(string name, float zoom = 1f)
        {
            Camera camera = Camera.main;
            RenderTexture target = RenderTexture.GetTemporary(Wide, High, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default, 4);
            RenderTexture before = camera.targetTexture;
            float view = camera.fieldOfView;
            camera.targetTexture = target;
            camera.fieldOfView = view / zoom;
            camera.Render();
            camera.fieldOfView = view;
            camera.targetTexture = before;
            Save(target, name);
            RenderTexture.ReleaseTemporary(target);
        }

        static void Save(RenderTexture target, string name)
        {
            Directory.CreateDirectory(Folder);
            RenderTexture active = RenderTexture.active;
            RenderTexture.active = target;
            var picture = new Texture2D(Wide, High, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0f, 0f, Wide, High), 0, 0);
            RenderTexture.active = active;
            string path = Path.Combine(Folder, name + ".png");
            File.WriteAllBytes(path, picture.EncodeToPNG());
            UnityEngine.Object.Destroy(picture);
            Debug.Log("[shot] " + path);
        }

        static void Clear()
        {
            SiegeHazard.ClearAll(); // or the marks of those who are gone would still strike
            foreach (SiegeEnemy e in SiegeEnemy.All.ToArray()) UnityEngine.Object.DestroyImmediate(e.gameObject);
        }

        IEnumerator Ready()
        {
            yield return StartRun();
            SetSiege("StageEnds", Time.time + 10000f); // no wave of its own
            Me.Health.Invulnerable = true;
        }

        // Rows of nine, nearest first, standing still; the first of them is on the left. Then the same in mid-attack.
        [UnityTest, Timeout(300000)]
        public IEnumerator LineUp()
        {
            yield return Ready();
            string[] models = Models;
            Vector3 middle = Me.transform.position;
            const int row = 9;
            int rows = (models.Length + row - 1) / row;
            var figures = new List<SiegeModelHandle>();
            for (int i = 0; i < models.Length; i++)
            {
                int inRow = Mathf.Min(row, models.Length - i / row * row);
                Vector3 at = middle + new Vector3((i % row - (inRow - 1) * 0.5f) * 2.8f, 0f, 1.5f - (rows - 1) * 2.2f + i / row * 4.4f);
                SiegeEnemy enemy = Run.SpawnEnemy(SiegeEnemyKind.Swarmer, false, at, 100f);
                enemy.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, 180f, 0f)); // toward the camera
                enemy.enabled = false;
                figures.Add(SiegeModelTests.Dress(enemy, models[i]));
                Debug.Log($"[shot] row {i / row + 1} place {i % row + 1}: {models[i]}");
            }
            foreach (Renderer r in Me.GetComponentsInChildren<Renderer>()) r.enabled = false; // stands in the middle of them
            yield return null;
            Shoot("lineup");
            Shoot("lineup-close", 1.6f);
            foreach (SiegeEnemy e in SiegeEnemy.All) e.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            foreach (SiegeModelHandle f in figures)
            {
                f.Move(3f);
                f.Advance(0.3f);
            }
            yield return null;
            Shoot("lineup-walking-right");
            foreach (SiegeEnemy e in SiegeEnemy.All) e.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            foreach (SiegeModelHandle f in figures)
            {
                f.Attack(1f);
                f.Advance(1f);
            }
            yield return null;
            Shoot("lineup-striking");
        }

        // A mixed pack of them comes at the player and fights.
        [UnityTest, Timeout(300000)]
        public IEnumerator Fight()
        {
            yield return Ready();
            string[] models = Models;
            for (int i = 0; i < 24; i++)
            {
                Vector3 at = Me.transform.position + Quaternion.Euler(0f, i * 137.5f, 0f) * Vector3.forward * (6f + i * 0.2f);
                SiegeModelTests.Dress(Run.SpawnEnemy(SiegeEnemyKind.Swarmer, false, at, 1000f), models[i % models.Length]);
            }
            for (int shot = 1; shot <= 4; shot++)
            {
                yield return new WaitForSeconds(0.8f);
                Shoot("fight-" + shot, shot % 2 == 0 ? 2f : 1f);
            }
        }

        [UnityTearDown]
        public IEnumerator DrawAsBefore()
        {
            SiegeFigure.Drawing = asked;
            yield break;
        }

        readonly SiegeDrawing asked = SiegeFigure.Drawing;

        // The same pack falling, in both drawings: just before, and 0.2 and 0.5 seconds after.
        [UnityTest, Timeout(300000)]
        public IEnumerator Deaths()
        {
            yield return Ready();
            foreach (SiegeDrawing drawing in new[] { SiegeDrawing.Baked, SiegeDrawing.Skeletal })
            {
                SiegeFigure.Drawing = drawing;
                Clear();
                for (int i = 0; i < 12; i++)
                {
                    SiegeEnemyKind kind = i % 6 == 0 ? SiegeEnemyKind.Brute : i % 6 == 3 ? SiegeEnemyKind.Marksman : SiegeEnemyKind.Swarmer;
                    Run.SpawnEnemy(kind, false, Me.transform.position + Quaternion.Euler(0f, i * 30f, 0f) * Vector3.forward * 4f);
                }
                yield return new WaitForSeconds(0.4f);
                Shoot(drawing + "-death-0", 1.5f);
                foreach (SiegeEnemy e in SiegeEnemy.All.ToArray()) Kill(e);
                yield return new WaitForSeconds(0.2f);
                Shoot(drawing + "-death-1", 1.5f);
                yield return new WaitForSeconds(0.3f);
                Shoot(drawing + "-death-2", 1.5f);
                yield return new WaitForSeconds(1f);
            }
        }

        // A theme as a run shows it (-siegeThemes Choir,Brood or SIEGE_THEMES, by default all): everyone in it once, beside the hero
        // for size, with what an attack takes them for drawn as lines; then a pack coming in, and the fight.
        [UnityTest, Timeout(300000)]
        public IEnumerator Themes()
        {
            yield return Ready();
            foreach (string name in Setting("-siegeThemes", "SIEGE_THEMES", string.Join(",", SiegeThemes.All)).Split(','))
            {
                var theme = (SiegeTheme)Enum.Parse(typeof(SiegeTheme), name.Trim());
                SetSiege("GatesDown", (int)theme);
                Clear();
                var cast = new List<(SiegeEnemyKind kind, bool elite, string model)>();
                foreach ((SiegeEnemyKind kind, bool elite) in new[] { (SiegeEnemyKind.Swarmer, false), (SiegeEnemyKind.Marksman, false), (SiegeEnemyKind.Brute, false), (SiegeEnemyKind.Brute, true) })
                    foreach (string model in SiegeThemes.ModelsOf(theme, kind, elite)) cast.Add((kind, elite, model));
                const float gap = 3f;
                const int row = 6;
                var lines = new List<GameObject>();
                for (int i = 0; i < cast.Count; i++)
                {
                    int inRow = Mathf.Min(row, cast.Count - i / row * row);
                    Vector3 at = Me.transform.position + new Vector3((i % row - (inRow - 1) * 0.5f) * gap, 0f, -3f + i / row * 6f);
                    SiegeEnemy enemy;
                    do // the next number whose turn it is
                    {
                        enemy = Run.SpawnEnemy(cast[i].kind, cast[i].elite, at, 1f);
                        if (enemy.Model != cast[i].model) UnityEngine.Object.DestroyImmediate(enemy.gameObject);
                    }
                    while (enemy == null);
                    enemy.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, 180f, 0f)); // toward the camera
                    enemy.enabled = false;
                    lines.Add(Outline(enemy));
                    Debug.Log($"[shot] {theme}, row {i / row + 1} place {i % row + 1}: {enemy.DisplayName}, a {cast[i].kind}");
                }
                yield return null;
                Shoot(SiegeFigure.Drawing + "-" + theme + "-cast");
                Shoot(SiegeFigure.Drawing + "-" + theme + "-cast-close", 1.5f);
                foreach (GameObject line in lines) UnityEngine.Object.Destroy(line);
                Clear();

                for (int i = 0; i < 18; i++)
                {
                    SiegeEnemyKind kind = i % 6 == 0 ? SiegeEnemyKind.Brute : i % 6 == 3 ? SiegeEnemyKind.Marksman : SiegeEnemyKind.Swarmer;
                    Run.SpawnEnemy(kind, i == 0, Me.transform.position + Quaternion.Euler(0f, i * 137.5f, 0f) * Vector3.forward * (6f + i * 0.2f), 100f);
                }
                yield return new WaitForSeconds(0.5f);
                Shoot(SiegeFigure.Drawing + "-" + theme + "-attack");
                yield return new WaitForSeconds(1.2f);
                Shoot(SiegeFigure.Drawing + "-" + theme + "-fight");
                yield return new WaitForSeconds(1f);
                Shoot(SiegeFigure.Drawing + "-" + theme + "-fight-close", 1.8f);
            }
        }

        // Its collider, as a ring on the floor and one at its top.
        static GameObject Outline(SiegeEnemy enemy)
        {
            var body = enemy.GetComponent<CapsuleCollider>();
            var go = new GameObject("Outline");
            foreach (float height in new[] { 0.05f, body.height })
            {
                var ring = new GameObject("Ring").AddComponent<LineRenderer>();
                ring.transform.SetParent(go.transform, false);
                ring.sharedMaterial = new Material(Shader.Find("Sprites/Default"));
                ring.widthMultiplier = 0.04f;
                ring.loop = true;
                ring.positionCount = 32;
                for (int i = 0; i < 32; i++) ring.SetPosition(i, enemy.transform.position + Quaternion.Euler(0f, i * 11.25f, 0f) * Vector3.forward * body.radius + Vector3.up * height);
            }
            return go;
        }

        // Frame time with 60 and 108 enemies of each theme round the hero, in both drawings. They come as a run brings them, and
        // fight. Each round takes the drawings in another order, so what else the machine does doesn't count against one of them.
        [UnityTest, Timeout(1200000)]
        public IEnumerator Cost()
        {
            yield return Ready();
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            var target = new RenderTexture(Wide, High, 24) { antiAliasing = 4 };
            Camera.main.targetTexture = target;
            int drawn = 0;
            Camera seen = Camera.main;
            void Count(Camera camera) { if (camera == seen) drawn++; }
            Camera.onPostRender += Count;
            var results = new Dictionary<string, List<float>>();
            var cases = new List<(int count, SiegeDrawing drawing)> { (0, SiegeDrawing.Baked), (60, SiegeDrawing.Baked), (60, SiegeDrawing.Skeletal), (108, SiegeDrawing.Baked), (108, SiegeDrawing.Skeletal) };
            for (int round = 0; round < 2; round++)
            {
                foreach (SiegeTheme theme in SiegeThemes.All)
                    foreach ((int count, SiegeDrawing drawing) in cases)
                    {
                        SetSiege("GatesDown", (int)theme);
                        SiegeFigure.Drawing = drawing;
                        Clear();
                        for (int i = 0; i < count; i++)
                        {
                            Vector3 at = Me.transform.position + Quaternion.Euler(0f, i * 137.5f, 0f) * Vector3.forward * (2.5f + Mathf.Sqrt(i) * 0.75f);
                            SiegeEnemyKind kind = i % 10 == 0 ? SiegeEnemyKind.Brute : i % 10 == 1 ? SiegeEnemyKind.Marksman : SiegeEnemyKind.Swarmer;
                            Run.SpawnEnemy(kind, false, at, 100000f);
                        }
                        float settled = Time.realtimeSinceStartup + 1.5f;
                        while (Time.realtimeSinceStartup < settled) yield return null;
                        Assert.AreEqual(count, SiegeEnemy.All.Count);
                        var pixel = new Texture2D(1, 1, TextureFormat.RGB24, false);
                        var watch = Stopwatch.StartNew();
                        var times = new List<float>();
                        drawn = 0;
                        for (int frame = 0; frame < 300; frame++)
                        {
                            watch.Restart();
                            int before = drawn;
                            yield return null;
                            // Without a window nothing is drawn by itself, and a frame that isn't drawn costs next to nothing.
                            if (drawn == before) seen.Render();
                            // Waits for the graphics card, or only the work of handing it the frame would be counted.
                            RenderTexture.active = target;
                            pixel.ReadPixels(new Rect(0f, 0f, 1f, 1f), 0, 0);
                            RenderTexture.active = null;
                            times.Add((float)watch.Elapsed.TotalMilliseconds);
                        }
                        UnityEngine.Object.Destroy(pixel);
                        Assert.AreEqual(300, drawn, "once a frame");
                        if (round == 0) Save(target, $"measured-{count}-{drawing}-{theme}");
                        foreach (string name in new[] { $"{count} {(count == 0 ? "" : drawing.ToString())}", $"{count} {(count == 0 ? "" : drawing.ToString())} {theme}" })
                        {
                            if (!results.TryGetValue(name, out List<float> list)) results[name] = list = new List<float>();
                            list.AddRange(times);
                        }
                    }
                cases.Reverse();
            }
            Camera.onPostRender -= Count;
            Camera.main.targetTexture = null;
            Debug.Log($"[report] {SystemInfo.graphicsDeviceName}, {SystemInfo.processorType}, editor {Application.isEditor}, {Wide} x {High}, 4x anti-aliasing");
            foreach (var r in results.OrderBy(r => r.Key.Length).ThenBy(r => r.Key))
            {
                List<float> sorted = r.Value.OrderBy(x => x).ToList();
                Debug.Log($"[report] {r.Key}: median {sorted[sorted.Count / 2]:0.00} ms, 90% under {sorted[sorted.Count * 9 / 10]:0.00} ms");
            }
        }
    }
}
