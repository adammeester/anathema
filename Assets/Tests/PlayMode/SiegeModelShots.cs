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
            Directory.CreateDirectory(Folder);
            Camera camera = Camera.main;
            RenderTexture target = RenderTexture.GetTemporary(Wide, High, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default, 4);
            RenderTexture before = camera.targetTexture, active = RenderTexture.active;
            float view = camera.fieldOfView;
            camera.targetTexture = target;
            camera.fieldOfView = view / zoom;
            camera.Render();
            camera.fieldOfView = view;
            camera.targetTexture = before;
            RenderTexture.active = target;
            var picture = new Texture2D(Wide, High, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0f, 0f, Wide, High), 0, 0);
            RenderTexture.active = active;
            RenderTexture.ReleaseTemporary(target);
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
                Shoot(theme + "-cast");
                Shoot(theme + "-cast-close", 1.5f);
                foreach (GameObject line in lines) UnityEngine.Object.Destroy(line);
                Clear();

                for (int i = 0; i < 18; i++)
                {
                    SiegeEnemyKind kind = i % 6 == 0 ? SiegeEnemyKind.Brute : i % 6 == 3 ? SiegeEnemyKind.Marksman : SiegeEnemyKind.Swarmer;
                    Run.SpawnEnemy(kind, i == 0, Me.transform.position + Quaternion.Euler(0f, i * 137.5f, 0f) * Vector3.forward * (6f + i * 0.2f), 100f);
                }
                yield return new WaitForSeconds(0.5f);
                Shoot(theme + "-attack");
                yield return new WaitForSeconds(1.2f);
                Shoot(theme + "-fight");
                yield return new WaitForSeconds(1f);
                Shoot(theme + "-fight-close", 1.8f);
            }
        }

        // Every model of a theme (-siegeThemes) falling as the players see it, burst and all, after 25, 60 and 90% of its fall.
        [UnityTest, Timeout(300000)]
        public IEnumerator Deaths()
        {
            yield return Ready();
            Time.captureDeltaTime = 1f / 60f;
            try
            {
                foreach (string name in Setting("-siegeThemes", "SIEGE_THEMES", string.Join(",", SiegeThemes.All)).Split(','))
                {
                    var theme = (SiegeTheme)Enum.Parse(typeof(SiegeTheme), name.Trim());
                    SetSiege("GatesDown", (int)theme);
                    var looks = new List<(SiegeEnemyKind kind, bool elite, string model)>();
                    foreach ((SiegeEnemyKind kind, bool elite) in new[] { (SiegeEnemyKind.Swarmer, false), (SiegeEnemyKind.Marksman, false), (SiegeEnemyKind.Brute, false), (SiegeEnemyKind.Brute, true) })
                        foreach (string model in SiegeThemes.ModelsOf(theme, kind, elite)) looks.Add((kind, elite, model));
                    for (int i = 0; i < looks.Count; i++)
                    {
                        int inRow = Mathf.Min(6, looks.Count - i / 6 * 6);
                        Vector3 at = Me.transform.position + new Vector3((i % 6 - (inRow - 1) * 0.5f) * 3f, 0f, -3f + i / 6 * 6f);
                        SiegeEnemy enemy;
                        do
                        {
                            enemy = Run.SpawnEnemy(looks[i].kind, looks[i].elite, at, 1f);
                            if (enemy.Model != looks[i].model) UnityEngine.Object.DestroyImmediate(enemy.gameObject);
                        }
                        while (enemy == null);
                        enemy.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, 150f, 0f));
                        enemy.enabled = false;
                        Debug.Log($"[shot] {theme}, row {i / 6 + 1} place {i % 6 + 1}: {enemy.DisplayName}, a {looks[i].kind}");
                    }
                    yield return FallAndShoot(theme + "-death", 1.5f);
                }
            }
            finally { Time.captureDeltaTime = 0f; }
        }

        // A crowd round the hero that dies in one blast.
        [UnityTest, Timeout(300000)]
        public IEnumerator CrowdDeath()
        {
            yield return Ready();
            Time.captureDeltaTime = 1f / 60f;
            try
            {
                for (int i = 0; i < 40; i++)
                    Run.SpawnEnemy(i % 10 == 0 ? SiegeEnemyKind.Brute : i % 10 == 1 ? SiegeEnemyKind.Marksman : SiegeEnemyKind.Swarmer, false,
                        Me.transform.position + Quaternion.Euler(0f, i * 137.5f, 0f) * Vector3.forward * (2.5f + Mathf.Sqrt(i) * 0.75f), 100f);
                yield return new WaitForSeconds(0.6f);
                yield return FallAndShoot("crowd-death", 1f);
            }
            finally { Time.captureDeltaTime = 0f; }
        }

        // Each boss with a few of the crowd about it: its weapon up in a long wind-up, its blow landing, then open after a stagger.
        [UnityTest, Timeout(300000)]
        public IEnumerator Bosses()
        {
            yield return Ready();
            foreach (SiegeEnemyKind kind in new[] { SiegeEnemyKind.BossBreaker, SiegeEnemyKind.BossHerald, SiegeEnemyKind.BossTyrant })
            {
                Clear();
                for (int i = 0; i < 10; i++)
                    Run.SpawnEnemy(i == 0 ? SiegeEnemyKind.Brute : SiegeEnemyKind.Swarmer, false, Me.transform.position + Quaternion.Euler(0f, i * 36f, 0f) * Vector3.forward * 5f, 1000f).enabled = false;
                Vector3 at = Me.transform.position + new Vector3(2.6f, 0f, 1.2f);
                SiegeEnemy boss = SiegeEnemy.Create(940000 + (int)kind, kind, false, at, 1000f, false);
                boss.transform.rotation = Quaternion.Euler(0f, 225f, 0f);
                boss.ReceiveSnapshot(at, 225f, 1000f, 0);
                Run.ReceiveHazard(950000 + (int)kind, boss.Id, HazardSpec.Circle(Me.transform.position, 2.5f, 1.6f));
                yield return new WaitForSeconds(1f);
                Shoot(kind + "-raised", 1.4f);
                while (boss.Figure.WindingUp) yield return null;
                Shoot(kind + "-strike", 1.4f);
                boss.ReceiveSnapshot(at, 225f, 1000f, 512); // FlagStagger
                yield return new WaitForSeconds(0.5f);
                Shoot(kind + "-staggered", 1.4f);
            }
        }

        static IEnumerator FallAndShoot(string name, float zoom)
        {
            yield return null;
            Shoot(name + "-0", zoom);
            KillEverything();
            foreach (int share in new[] { 25, 60, 90 })
            {
                while (Run.Fallen.Count > 0 && Run.Fallen[0].ClipTime < share * 0.0075f) yield return null;
                Shoot(name + "-" + share, zoom);
            }
            while (Run.Fallen.Count > 0) yield return null;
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

        // Frame time with the largest wave in view, and with as many bodies falling besides as there can be.
        [UnityTest, Timeout(300000)]
        public IEnumerator Cost()
        {
            yield return Ready();
            var target = new RenderTexture(Wide, High, 24) { antiAliasing = 4 };
            Camera seen = Camera.main;
            seen.targetTexture = target;
            int drawn = 0;
            void Count(Camera camera) { if (camera == seen) drawn++; }
            Camera.onPostRender += Count;
            var results = new Dictionary<string, List<float>>();
            string[] mixed = Models;
            for (int round = 0; round < 3; round++)
                foreach (string dress in new[] { "nobody", "alive", "alive and falling" })
                {
                    Clear();
                    for (int i = 0; dress != "nobody" && i < 108; i++)
                    {
                        Vector3 at = Me.transform.position + Quaternion.Euler(0f, i * 137.5f, 0f) * Vector3.forward * (2.5f + Mathf.Sqrt(i) * 0.75f);
                        SiegeEnemyKind kind = i % 10 == 0 ? SiegeEnemyKind.Brute : i % 10 == 1 ? SiegeEnemyKind.Marksman : SiegeEnemyKind.Swarmer;
                        SiegeEnemy enemy = Run.SpawnEnemy(kind, false, at, 100000f);
                        // Four models at a time, as in a wave: a theme's crowd, shooter and brute.
                        SiegeModelTests.Dress(enemy, mixed[(round * 4 + (i % 10 < 2 ? i % 10 : 2 + i % 2)) % mixed.Length]);
                    }
                    float settled = Time.realtimeSinceStartup + 1.5f;
                    while (Time.realtimeSinceStartup < settled) yield return null;
                    if (!results.TryGetValue(dress, out List<float> times)) results[dress] = times = new List<float>();
                    var pixel = new Texture2D(1, 1, TextureFormat.RGB24, false);
                    var watch = Stopwatch.StartNew();
                    for (int frame = 0; frame < 400; frame++)
                    {
                        // Before the clock starts, so that what the kills themselves cost stays out of it.
                        while (dress == "alive and falling" && Run.Fallen.Count < SiegeFallen.MostAtOnce)
                        {
                            Vector3 at = Me.transform.position + Quaternion.Euler(0f, UnityEngine.Random.value * 360f, 0f) * Vector3.forward * UnityEngine.Random.Range(3f, 9f);
                            SiegeEnemy dying = Run.SpawnEnemy(SiegeEnemyKind.Swarmer, false, at, 1f);
                            Run.ReceiveDeath(dying.Id, ulong.MaxValue);
                        }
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
                }
            Camera.onPostRender -= Count;
            Camera.main.targetTexture = null;
            foreach (KeyValuePair<string, List<float>> r in results)
            {
                List<float> sorted = r.Value.OrderBy(t => t).ToList();
                Debug.Log($"[report] {r.Key}: median {sorted[sorted.Count / 2]:0.00} ms, 90% under {sorted[sorted.Count * 9 / 10]:0.00} ms");
            }
        }
    }
}
