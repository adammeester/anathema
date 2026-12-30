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

        // Frame time with sixty enemies in view, in the bodies they had before and in these models.
        [UnityTest, Timeout(300000)]
        public IEnumerator Cost()
        {
            yield return Ready();
            var target = new RenderTexture(Wide, High, 24) { antiAliasing = 4 };
            Camera.main.targetTexture = target;
            var results = new Dictionary<string, List<float>>();
            string[] mixed = Models;
            for (int round = 0; round < 3; round++)
                foreach (string dress in new[] { "nobody", "placeholders", "models" })
                {
                    Clear();
                    for (int i = 0; dress != "nobody" && i < 60; i++)
                    {
                        Vector3 at = Me.transform.position + Quaternion.Euler(0f, i * 137.5f, 0f) * Vector3.forward * (2.5f + Mathf.Sqrt(i) * 0.75f);
                        SiegeEnemyKind kind = i % 10 == 0 ? SiegeEnemyKind.Brute : i % 10 == 1 ? SiegeEnemyKind.Marksman : SiegeEnemyKind.Swarmer;
                        SiegeEnemy enemy = Run.SpawnEnemy(kind, false, at, 100000f);
                        // Four models at a time, as in a wave: a theme's crowd, shooter and brute.
                        if (dress == "models") SiegeModelTests.Dress(enemy, mixed[(round * 4 + (i % 10 < 2 ? i % 10 : 2 + i % 2)) % mixed.Length]);
                    }
                    float settled = Time.realtimeSinceStartup + 1.5f;
                    while (Time.realtimeSinceStartup < settled) yield return null;
                    if (!results.TryGetValue(dress, out List<float> times)) results[dress] = times = new List<float>();
                    var pixel = new Texture2D(1, 1, TextureFormat.RGB24, false);
                    var watch = Stopwatch.StartNew();
                    for (int frame = 0; frame < 400; frame++)
                    {
                        watch.Restart();
                        yield return null;
                        // Waits for the graphics card, or only the work of handing it the frame would be counted.
                        RenderTexture.active = target;
                        pixel.ReadPixels(new Rect(0f, 0f, 1f, 1f), 0, 0);
                        RenderTexture.active = null;
                        times.Add((float)watch.Elapsed.TotalMilliseconds);
                    }
                    UnityEngine.Object.Destroy(pixel);
                }
            Camera.main.targetTexture = null;
            foreach (KeyValuePair<string, List<float>> r in results)
            {
                List<float> sorted = r.Value.OrderBy(t => t).ToList();
                Debug.Log($"[report] {r.Key}: median {sorted[sorted.Count / 2]:0.00} ms, 90% under {sorted[sorted.Count * 9 / 10]:0.00} ms");
            }
        }
    }
}
