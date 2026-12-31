using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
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
    // The screens that list a Siege party, drawn with as many players as a run takes. With ANATHEMA_SHOTS set to a folder, each is
    // also saved there as a picture: whether it reads well is for somebody to look at.
    public class SiegePartyUiTests
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
        const string LongName = "Maximilian Worth"; // as long as a name may be

        NetGame game;
        NetworkManager manager;
        int frameRate, vSync;

        object Field(string name) => typeof(NetGame).GetField(name, Any).GetValue(game);
        void SetField(string name, object value) => typeof(NetGame).GetField(name, Any).SetValue(game, value);
        object Call(string name, params object[] args) => typeof(NetGame).GetMethod(name, Any).Invoke(game, args);
        string Phase => Field("phase").ToString();

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            SiegeProfile.Prefix = SiegeDifficultyRuleTests.TestPrefix; // the player's own progress is never touched
            SiegeProfile.Clear();
            frameRate = Application.targetFrameRate;
            vSync = QualitySettings.vSyncCount;
            SceneManager.LoadScene(NetGame.MenuScene);
            yield return null;
            yield return null;
            game = NetGame.Instance;
            manager = game.GetComponent<NetworkManager>();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            GoTo("Home");
            SiegeProfile.Clear();
            SiegeProfile.Prefix = SiegeProfile.RealPrefix;
            Application.targetFrameRate = frameRate;
            QualitySettings.vSyncCount = vSync;
            if (manager != null) manager.Shutdown();
            yield return null;
            yield return null;
            if (game != null) Object.Destroy(game.gameObject);
            Scene last = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("After the party " + Time.frameCount));
            yield return SceneManager.UnloadSceneAsync(last);
        }

        static void GoTo(string page)
        {
            FieldInfo f = typeof(NetGame).GetField("menuPage", Any);
            f.SetValue(null, Enum.Parse(f.FieldType, page));
        }

        // --- Drawing ----------------------------------------------------------------------------------------------------------

        // Runs `draw` as OnGUI would, on a screen `wide` by `high`, into a picture `sharp` times as large.
        void Look(string name, int wide, int high, int sharp, Action draw)
        {
            var picture = new RenderTexture(wide * sharp, high * sharp, 24);
            if (Camera.main != null)
            {
                RenderTexture was = Camera.main.targetTexture;
                Camera.main.targetTexture = picture;
                Camera.main.Render();
                Camera.main.targetTexture = was;
            }
            RenderTexture before = RenderTexture.active;
            RenderTexture.active = picture;
            GL.PushMatrix();
            GL.LoadPixelMatrix(0, wide, high, 0);
            Type utility = typeof(GUIUtility);
            object controls = Activator.CreateInstance(utility.Assembly.GetType("UnityEngine.ObjectGUIState"), true);
            Event current = Event.current;
            try
            {
                foreach (EventType type in new[] { EventType.Layout, EventType.Repaint })
                {
                    Event.current = new Event { type = type };
                    utility.GetMethod("BeginContainer", Any).Invoke(null, new[] { controls });
                    utility.GetMethod("BeginGUI", Any).Invoke(null, new object[] { 0, typeof(Object).GetMethod("GetEntityId").Invoke(game, null), 1 });
                    try
                    {
                        Call("BuildStyles");
                        Event.current.mousePosition = new Vector2(-100f, -100f);
                        draw();
                    }
                    finally
                    {
                        GUI.matrix = Matrix4x4.identity;
                        utility.GetMethod("EndGUI", Any).Invoke(null, new object[] { 0 });
                        utility.GetMethod("EndContainer", Any).Invoke(null, null);
                    }
                }
            }
            finally
            {
                Event.current = current;
                GL.PopMatrix();
            }
            string folder = Environment.GetEnvironmentVariable("ANATHEMA_SHOTS");
            if (!string.IsNullOrEmpty(folder))
            {
                RenderTexture.active = picture;
                var pixels = new Texture2D(picture.width, picture.height, TextureFormat.RGB24, false);
                pixels.ReadPixels(new Rect(0, 0, picture.width, picture.height), 0, 0);
                pixels.Apply();
                Directory.CreateDirectory(folder);
                File.WriteAllBytes(Path.Combine(folder, $"{name}_{wide}x{high}.png"), pixels.EncodeToPNG());
                Object.Destroy(pixels);
            }
            RenderTexture.active = before;
            Object.Destroy(picture);
        }

        void Screens(string name, string method)
        {
            foreach (Vector2Int s in new[] { new Vector2Int(1920, 1080), new Vector2Int(1440, 1080) })
                Look(name, s.x, s.y, 1, () => Call(method, (float)s.x, 1080f));
        }

        // --- Before a run -----------------------------------------------------------------------------------------------------

        [Test]
        public void TheAllies_EndAboveTheHeroPanel_HoweverManyThereAre()
        {
            for (int allies = 1; allies < SiegeTuning.MaxPlayers; allies++)
            {
                Assert.LessOrEqual(PlayerHud.AlliesEnd(allies, true), NetGame.SiegeHeroTop - 4f, allies + " allies");
                Assert.GreaterOrEqual(PlayerHud.AllyLayout(allies, true).portrait, 48f, "too small to tell who it is");
                Assert.AreEqual(PlayerHud.AllyLayout(1, false), PlayerHud.AllyLayout(allies, false), "the arena has no panel there");
            }
        }

        [UnityTest]
        public IEnumerator TheMenuPage_OffersEverySize()
        {
            SiegeProfile.PartySize = SiegeTuning.MaxPlayers;
            Assert.AreEqual(SiegeTuning.MaxPlayers, SiegeProfile.PartySize);
            GoTo("Siege");
            Screens("menu", "DrawMainMenu");
            yield return null;
        }

        [UnityTest]
        public IEnumerator TheLobby_ListsAFullParty()
        {
            LogAssert.ignoreFailingMessages = true; // Netcode complains that nobody is really connected
            Call("StartDedicated", (ushort)0);
            for (int i = 0; i < SiegeTuning.MaxPlayers; i++)
            {
                var response = new NetworkManager.ConnectionApprovalResponse();
                string who = i % 2 == 0 ? LongName : "Bram";
                var payload = (byte[])Call("ConnectionPayload", i == 0, who, NetGame.GameMode.Siege, SiegeTuning.MaxPlayers);
                Call("Approve", new NetworkManager.ConnectionApprovalRequest { Payload = payload, ClientNetworkId = 101ul + (ulong)i }, response);
                Assert.IsTrue(response.Approved, response.Reason);
                Call("OnClientConnected", 101ul + (ulong)i);
                if (i != 2) continue;
                SetField("dedicated", false); // as the leader sees it, with the sizes to choose from
                Screens("lobby3of5", "DrawLobby");
                SetField("dedicated", true);
            }
            Assert.AreEqual(SiegeTuning.MaxPlayers, Call("UsedSeats"));
            var seats = (Array)Field("seats");
            for (int i = 0; i < SiegeTuning.MaxPlayers; i++)
            {
                object seat = seats.GetValue(i);
                seat.GetType().GetField("character").SetValue(seat, i * 2);
                seat.GetType().GetField("ready").SetValue(seat, i % 2 == 1);
                seats.SetValue(seat, i);
            }
            Screens("lobby5", "DrawLobby");
            yield return null;
        }

        // --- In a run -----------------------------------------------------------------------------------------------------------

        [UnityTest, Timeout(120000)]
        public IEnumerator ARun_ShowsAFullParty()
        {
            Call("StartSolo");
            yield return null;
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
            Assert.AreEqual("Playing", Phase);
            SiegeGame run = SiegeGame.Current;
            typeof(SiegeGame).GetProperty("StageEnds", Any).SetValue(run, float.MaxValue);
            var seats = (Array)Field("seats");
            object mine = seats.GetValue(0);
            mine.GetType().GetField("name").SetValue(mine, LongName);
            seats.SetValue(mine, 0);
            yield return null;

            // Copies of the one player stand in for the others: they are only there to be drawn.
            NetPlayer me = NetPlayer.Local;
            var others = new List<GameObject>();
            SetField("solo", false);
            try
            {
                for (int i = 1; i < SiegeTuning.MaxPlayers; i++)
                {
                    GameObject other = Object.Instantiate(me.gameObject, me.transform.position + Vector3.right * i, Quaternion.identity);
                    others.Add(other);
                    var player = other.GetComponent<NetPlayer>();
                    player.Health.SetTeam(me.Health.Team);
                    if (!NetPlayer.All.Contains(player)) NetPlayer.All.Add(player);
                }
                Assert.AreEqual(SiegeTuning.MaxPlayers, NetPlayer.All.Count);

                // The HUD measures the real screen, so this one is drawn at its size.
                float scale = Screen.height / 1080f;
                var hud = me.GetComponent<PlayerHud>();
                Look("run5", Screen.width, Screen.height, 3, () =>
                {
                    GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
                    Call("DrawSiege", Screen.width / scale, 1080f);
                    GUI.matrix = Matrix4x4.identity;
                    typeof(PlayerHud).GetMethod("OnGUI", Any).Invoke(hud, null);
                });
                foreach (Vector2Int s in new[] { new Vector2Int(1920, 1080), new Vector2Int(1440, 1080) })
                {
                    Look("break5", s.x, s.y, 1, () => Call("DrawSiege", (float)s.x, 1080f));
                    Look("over5", s.x, s.y, 1, () => Call("DrawSiegeOver", (float)s.x, 1080f, run));
                }
            }
            finally
            {
                SetField("solo", true);
                foreach (GameObject other in others)
                {
                    NetPlayer.All.Remove(other.GetComponent<NetPlayer>());
                    Object.DestroyImmediate(other);
                }
            }
            Assert.IsTrue(NetPlayer.All.SequenceEqual(new[] { me }));
        }
    }
}
