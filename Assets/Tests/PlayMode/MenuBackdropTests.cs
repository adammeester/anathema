using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Anathema.Arena;
using Anathema.CameraRig;
using Anathema.Net;
using Anathema.Player;
using Anathema.Siege;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Anathema.Tests
{
    // The way the camera goes behind the menus. No scene needed.
    public class MenuBackdropPanTests
    {
        const float Step = 1f / 60f;

        [Test]
        public void Pan_IsSlowAndSmooth_AcrossTheEndOfALapToo()
        {
            Pose before = MenuBackdrop.PoseAt(-Step), pose = MenuBackdrop.PoseAt(0f);
            for (float t = Step; t < MenuBackdrop.Lap + 1f; t += Step)
            {
                Pose next = MenuBackdrop.PoseAt(t);
                Vector3 velocity = (pose.position - before.position) / Step, after = (next.position - pose.position) / Step;
                float turn = Quaternion.Angle(pose.rotation, next.rotation) / Step;
                Assert.Less(after.magnitude, 1.5f, $"metres per second at {t:0.0}s");
                Assert.Less(turn, 5f, $"degrees per second at {t:0.0}s");
                Assert.Greater(after.magnitude, 0.2f, $"it never stands still, {t:0.0}s");
                Assert.Less((after - velocity).magnitude, 0.05f, $"a jerk at {t:0.0}s");
                before = pose;
                pose = next;
            }
        }

        [Test]
        public void Pan_StaysInsideTheWall_AndLooksDownIntoTheArena()
        {
            Assert.GreaterOrEqual(MenuBackdrop.Lap, 60f);
            for (float t = 0f; t < MenuBackdrop.Lap; t += 0.25f)
            {
                Pose pose = MenuBackdrop.PoseAt(t);
                Vector3 at = pose.position, forward = pose.rotation * Vector3.forward;
                Assert.Less(new Vector2(at.x, at.z).magnitude, 24f, $"at {t}s");
                Assert.That(at.y, Is.InRange(3f, 8f), $"at {t}s");
                Assert.That(forward.y, Is.InRange(-0.35f, -0.02f), $"at {t}s");
                Assert.AreEqual(0f, (pose.rotation * Vector3.right).y, 0.001f, "the horizon is level");
            }
        }
    }

    // The arena in the Menu scene: seen, and nothing more.
    public class MenuBackdropTests
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;

        NetGame game;
        string server;

        object Field(string name) => typeof(NetGame).GetField(name, Any).GetValue(game);
        void SetField(string name, object value) => typeof(NetGame).GetField(name, Any).SetValue(game, value);
        void Call(string name, params object[] args) => typeof(NetGame).GetMethod(name, Any).Invoke(game, args);
        string Phase => Field("phase").ToString();

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            server = Environment.GetEnvironmentVariable(ServerLaunch.EnvironmentFlag);
            SiegeProfile.Prefix = "Anathema.Test.Backdrop."; // the player's own progress is never touched
            SiegeProfile.Clear();
            yield return OpenMenu();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Environment.SetEnvironmentVariable(ServerLaunch.EnvironmentFlag, server);
            Time.timeScale = 1f;
            SiegeProfile.Clear();
            SiegeProfile.Prefix = SiegeProfile.RealPrefix;
            game = NetGame.Instance;
            if (game != null) game.GetComponent<NetworkManager>().Shutdown();
            yield return null;
            yield return null;
            if (game != null) Object.Destroy(game.gameObject);
            Scene last = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("After backdrop " + Time.frameCount));
            yield return SceneManager.UnloadSceneAsync(last);
        }

        IEnumerator OpenMenu()
        {
            SceneManager.LoadScene(NetGame.MenuScene);
            yield return null;
            yield return null;
            game = NetGame.Instance;
        }

        static List<T> InMenu<T>() where T : Component
        {
            var found = new List<T>();
            foreach (GameObject root in SceneManager.GetSceneByName(NetGame.MenuScene).GetRootGameObjects())
                found.AddRange(root.GetComponentsInChildren<T>(true));
            return found;
        }

        [UnityTest]
        public IEnumerator Menu_HasAnArena_AndNothingInItCanAct()
        {
            Assert.IsTrue(MenuBackdrop.Showing);
            Assert.Greater(InMenu<MeshRenderer>().FindAll(r => r.isVisible || r.gameObject.activeInHierarchy).Count, 50);

            Assert.IsEmpty(InMenu<Collider>());
            var scenery = new HashSet<Type> { typeof(MenuBootstrap), typeof(MenuBackdrop), typeof(ServoSkull), typeof(ArenaAtmosphere) };
            foreach (MonoBehaviour script in InMenu<MonoBehaviour>())
                Assert.IsTrue(script != null && scenery.Contains(script.GetType()), script == null ? "a missing script" : script.GetType().Name);

            // What the match scenes leave for the abilities to find.
            Assert.IsNull(DestructibleFloor.Instance);
            Assert.IsNull(CasketField.Instance);
            Assert.IsEmpty(ReadyRoom.All);
            Assert.IsEmpty(Object.FindObjectsByType<GasZone>());
            yield break;
        }

        // The near plane is 0.3 m away, and what is closer than about a metre is a blur of one colour across the screen.
        [UnityTest]
        public IEnumerator Pan_KeepsClearOfEverythingInTheArena()
        {
            var boxes = new List<Bounds>();
            foreach (MeshFilter filter in InMenu<MeshFilter>())
            {
                Mesh mesh = filter.sharedMesh;
                Vector3[] corners = mesh.vertices;
                int[] triangles = mesh.triangles;
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    var box = new Bounds(filter.transform.TransformPoint(corners[triangles[i]]), Vector3.zero);
                    box.Encapsulate(filter.transform.TransformPoint(corners[triangles[i + 1]]));
                    box.Encapsulate(filter.transform.TransformPoint(corners[triangles[i + 2]]));
                    if (box.max.y > 1f) boxes.Add(box); // not the floor
                }
            }
            Assert.Greater(boxes.Count, 1000);
            for (float t = 0f; t < MenuBackdrop.Lap; t += 1f)
            {
                Vector3 at = MenuBackdrop.PoseAt(t).position;
                foreach (Bounds box in boxes) Assert.Greater(box.SqrDistance(at), 1f, $"{box} at {t}s");
            }
            yield break;
        }

        // Wherever the ground ends, the haze has long swallowed it, and the haze has the colour of the sky behind it.
        [UnityTest]
        public IEnumerator Pan_NeverShowsTheEdgeOfTheGround([Values(4f / 3f, 16f / 9f, 21f / 9f, 32f / 9f)] float aspect)
        {
            Camera camera = Camera.main;
            Assert.IsTrue(RenderSettings.fog);
            Assert.AreEqual(FogMode.Linear, RenderSettings.fogMode);
            Assert.AreEqual(RenderSettings.fogColor, camera.backgroundColor);
            Assert.Greater(camera.farClipPlane, RenderSettings.fogEndDistance);

            MeshRenderer ground = null;
            foreach (MeshRenderer r in InMenu<MeshRenderer>())
                if (ground == null || r.bounds.size.x > ground.bounds.size.x) ground = r;
            Assert.IsTrue(ground.sharedMaterial.shader.name == "Standard" || ground.sharedMaterial.shader.name == "Unlit/Color", "a shader that knows the haze");
            float radius = ground.bounds.extents.x;

            float up = Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
            for (float t = 0f; t < MenuBackdrop.Lap; t += 2f)
            {
                Pose pose = MenuBackdrop.PoseAt(t);
                for (int angle = 0; angle < 360; angle++)
                {
                    Vector3 edge = Quaternion.Inverse(pose.rotation) * (Quaternion.Euler(0f, angle, 0f) * Vector3.forward * radius - pose.position);
                    if (edge.z <= 0f || Mathf.Abs(edge.y) > up * edge.z || Mathf.Abs(edge.x) > up * aspect * edge.z) continue;
                    Assert.Greater(edge.z, RenderSettings.fogEndDistance, $"at {t}s, {angle} degrees");
                }
            }
            yield break;
        }

        [UnityTest]
        public IEnumerator Pan_GoesOnWhenTimeStandsStill_AndWhereItWasAfterAMatch()
        {
            Transform view = Camera.main.transform;
            Vector3 before = view.position;
            Time.timeScale = 0f;
            for (float end = Time.realtimeSinceStartup + 1f; Time.realtimeSinceStartup < end;) yield return null;
            float moved = Vector3.Distance(before, view.position);
            Assert.That(moved, Is.InRange(0.05f, 2f));
            Time.timeScale = 1f;

            typeof(MenuBackdrop).GetField("clock", Any).SetValue(null, 100f);
            yield return null;
            yield return OpenMenu();
            Assert.Less(Vector3.Distance(MenuBackdrop.PoseAt(100f).position, Camera.main.transform.position), 0.5f);
        }

        // Both shine on everything in the scene, so they take turns.
        [UnityTest]
        public IEnumerator ChampionSelect_AndTheArena_KeepTheirOwnLight()
        {
            Color ambient = RenderSettings.ambientLight;
            Call("StartSolo");
            yield return null;
            var select = (CharacterSelectView)Field("select");
            Assert.IsTrue(select.Alive);

            Light sun = MenuBackdrop.Sun;
            Assert.AreEqual(LightType.Directional, sun.type);
            var stage = new List<Light>();
            foreach (Light light in Object.FindObjectsByType<Light>(FindObjectsInactive.Include))
                if (light.type == LightType.Directional && light != sun) stage.Add(light);
            Assert.AreEqual(2, stage.Count);

            string seen = null;
            Camera.CameraCallback look = camera =>
            {
                if (camera.name != "StageCamera") return;
                seen = $"{sun.enabled} {stage.TrueForAll(l => l.enabled)} {RenderSettings.fog} {RenderSettings.ambientLight == new Color(0.45f, 0.45f, 0.5f)}";
            };
            Camera.onPreCull += look;
            try { select.Render(0, 0f); }
            finally { Camera.onPreCull -= look; }
            Assert.AreEqual("False True False True", seen, "sun, stage lights, fog, the stage's ambient light while the stage is drawn");

            Assert.IsTrue(sun.enabled && RenderSettings.fog);
            Assert.AreEqual(ambient, RenderSettings.ambientLight);
            Assert.IsTrue(stage.TrueForAll(l => !l.enabled));
            Assert.IsTrue(MenuBackdrop.Showing, "the arena stays behind champion select");
        }

        // A build has the haze only if a scene is saved with it, and nothing in the editor would show that it had gone.
        [Test]
        public void MenuScene_IsSavedWithHaze_SoThatABuildKeepsIt()
        {
            string scene = System.IO.File.ReadAllText(System.IO.Path.Combine(Application.dataPath, "Scenes/Menu.unity"));
            StringAssert.Contains("m_Fog: 1", scene);
            StringAssert.Contains($"m_FogMode: {(int)FogMode.Linear}", scene);
        }

        [UnityTest]
        public IEnumerator DedicatedServer_KeepsNoneOfIt()
        {
            // The session object is already there, so opening the menu again doesn't start a server in the test.
            Environment.SetEnvironmentVariable(ServerLaunch.EnvironmentFlag, "1");
            yield return OpenMenu();
            Assert.IsFalse(MenuBackdrop.Showing);
            Assert.IsEmpty(InMenu<Renderer>());
            Assert.IsEmpty(InMenu<Light>());
            Assert.IsEmpty(InMenu<ParticleSystem>());
            Assert.IsEmpty(InMenu<ArenaAtmosphere>());
            Vector3 before = Camera.main.transform.position;
            yield return null;
            Assert.AreEqual(before, Camera.main.transform.position);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator SoloSiege_ReachesTheRun_WithTheMatchCamera_AndTheArenaIsBackAfterwards()
        {
            Call("StartSolo");
            Assert.AreEqual("Lobby", Phase, (string)Field("notice"));
            yield return null;

            // The match scene's own haze and smoke are only put up if none are there when it has loaded.
            bool left = true;
            void Loaded(Scene scene, LoadSceneMode mode) => left = MenuBackdrop.Showing || Object.FindAnyObjectByType<ArenaAtmosphere>() != null;
            SceneManager.sceneLoaded += Loaded;
            Call("SetMyReady", true);
            for (float end = Time.realtimeSinceStartup + 20f; Phase != "Playing" && Time.realtimeSinceStartup < end;)
            {
                if (Phase == "Prep")
                {
                    SetField("countdownEnd", 0f);
                    if ((bool)Field("prepLocked")) SetField("prepGoTime", 0f);
                }
                yield return null;
            }
            SceneManager.sceneLoaded -= Loaded;
            Assert.AreEqual("Playing", Phase);
            Assert.AreEqual(SiegeMap.Scene, SceneManager.GetActiveScene().name);
            Assert.IsFalse(left, "part of the menu's arena was still there when the run's scene had loaded");
            Assert.IsFalse(MenuBackdrop.Showing);
            Assert.IsNull(MenuBackdrop.Sun);

            Camera camera = Camera.main;
            Assert.IsTrue(camera != null && camera.isActiveAndEnabled);
            Assert.AreEqual(1, Camera.allCamerasCount);
            Assert.AreEqual(NetPlayer.Local.transform, camera.GetComponent<TopDownCamera>().Target);

            game.LeaveToMenu("");
            for (float end = Time.realtimeSinceStartup + 10f; !MenuBackdrop.Showing && Time.realtimeSinceStartup < end;) yield return null;
            Assert.IsTrue(MenuBackdrop.Showing);
            Assert.AreEqual(NetGame.MenuScene, SceneManager.GetActiveScene().name);
        }
    }
}
