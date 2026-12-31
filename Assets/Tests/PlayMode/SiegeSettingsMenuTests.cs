using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Anathema.Net;
using Anathema.Siege;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Anathema.Tests
{
    // The game settings, from the main menu to a run that is played by them, with a player's clicks on several sizes of screen.
    // With ANATHEMA_SHOTS set to a folder, every page passed on the way is also saved there as a picture.
    public class SiegeSettingsMenuTests : SiegeEventRun
    {
        const BindingFlags Everything = Any | BindingFlags.Static;

        static readonly Vector2Int[] Screens = { new Vector2Int(1920, 1080), new Vector2Int(1280, 720), new Vector2Int(1024, 768) };

        Vector2Int screen = Screens[0];
        object controls; // as in MenuPageTests
        NetGame drawn;

        float Scale => screen.y / 1080f;
        float Wide => screen.x / Scale;

        object Ask(string name, params object[] args) => typeof(NetGame).GetMethod(name, Everything).Invoke(game, args);
        Rect Place(string name, params object[] args) => (Rect)Ask(name, args);
        static object Shared(string name) => typeof(NetGame).GetField(name, Everything).GetValue(null);
        static void SetShared(string name, object value) => typeof(NetGame).GetField(name, Everything).SetValue(null, value);
        static void GoTo(string page) => SetShared("menuPage", Enum.Parse(Shared("menuPage").GetType(), page));
        string Page => Shared("menuPage").ToString();
        string Open => Field("siegeScreen").ToString();

        Rect OnPage(int row, int option) => Place("SiegePageSetting", Wide, row, option);
        Rect OnPanel(int row, int option) => Place("SiegeSettingOption", Wide, row, option, row == 0 ? 3 : 2);
        Rect Party(int size) => Place("SiegePartyOption", Wide, size);
        Rect Start => Place("SiegeStartButton", Wide);
        Rect SettingsButton => Place("SiegeSettingsButton", Wide);
        Rect Ready => new Rect(Wide * 0.5f - 220f, 954f, 440f, 80f);
        static readonly Rect PageBack = new Rect(30f, 1010f, 180f, 50f), LobbyBack = new Rect(30f, 970f, 200f, 60f);

        [TearDown]
        public void LeaveThePages()
        {
            GoTo("Home");
            SetShared("siegeJoining", false);
            GUIUtility.hotControl = 0;
            GUIUtility.keyboardControl = 0;
        }

        // --- Hands and eyes ---------------------------------------------------------------------------------------------------

        // What OnGUI would do with this event on a screen of this size; see MenuPageTests.Pass for why it isn't simply called.
        void Pass(Event e, Vector2 at)
        {
            Type utility = typeof(GUIUtility);
            if (drawn != game)
            {
                drawn = game;
                controls = Activator.CreateInstance(utility.Assembly.GetType("UnityEngine.ObjectGUIState"), true);
            }
            Event before = Event.current;
            Event.current = e;
            utility.GetMethod("BeginContainer", Everything).Invoke(null, new[] { controls });
            utility.GetMethod("BeginGUI", Everything).Invoke(null, new object[] { 0, typeof(Object).GetMethod("GetEntityId").Invoke(game, null), 1 });
            try
            {
                Ask("BuildStyles");
                GUI.matrix = Matrix4x4.Scale(new Vector3(Scale, Scale, 1f));
                Event.current.mousePosition = at;
                if ((bool)Field("menuOpen")) Ask("DrawGameMenu", Wide, 1080f);
                else Ask(Phase == "Menu" ? "DrawMainMenu" : Phase == "Lobby" ? "DrawLobby" : "DrawSiege", Wide, 1080f);
            }
            finally
            {
                GUI.matrix = Matrix4x4.identity;
                utility.GetMethod("EndGUI", Everything).Invoke(null, new object[] { 0 });
                utility.GetMethod("EndContainer", Everything).Invoke(null, null);
                Event.current = before;
            }
        }

        void Send(Event e, Vector2 at = default)
        {
            Pass(new Event { type = EventType.Layout }, at);
            Pass(e, at);
        }

        void Click(Vector2 at)
        {
            Send(new Event { type = EventType.MouseDown, clickCount = 1 }, at);
            Send(new Event { type = EventType.MouseUp, clickCount = 1 }, at);
        }

        void Click(Rect r) => Click(r.center);

        // It is wholly on the screen, and a click does what it should in the middle and in every corner: whatever lay over part of
        // it would take one of them. `reset` puts back what the click changed.
        void AssertClickable(string what, Rect r, Action reset, Func<bool> done)
        {
            Assert.IsTrue(r.xMin >= 0f && r.yMin >= 0f && r.xMax * Scale <= screen.x && r.yMax * Scale <= screen.y, $"{what} is off the screen: {r}");
            Assert.GreaterOrEqual(Mathf.Min(r.width, r.height) * Scale, 24f, $"{what} is too small to hit");
            const float inset = 4f;
            foreach (Vector2 at in new[] { r.center, r.min + Vector2.one * inset, r.max - Vector2.one * inset, new Vector2(r.xMin + inset, r.yMax - inset), new Vector2(r.xMax - inset, r.yMin + inset) })
            {
                reset();
                Assert.IsFalse(done(), what + " before the click");
                Click(at);
                Assert.IsTrue(done(), $"{what} does nothing at {at} on {screen}");
            }
        }

        static void AssertApart(Dictionary<string, Rect> pieces)
        {
            foreach (KeyValuePair<string, Rect> a in pieces)
                foreach (KeyValuePair<string, Rect> b in pieces)
                    if (a.Key != b.Key) Assert.IsFalse(a.Value.Overlaps(b.Value), $"{a.Key} {a.Value} and {b.Key} {b.Value}");
        }

        // Draws the screen as it is, at its size.
        void Look(string name)
        {
            var picture = new RenderTexture(screen.x, screen.y, 24);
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
            GL.LoadPixelMatrix(0, screen.x, screen.y, 0);
            Send(new Event { type = EventType.Repaint }, new Vector2(-100f, -100f));
            GL.PopMatrix();
            string folder = Environment.GetEnvironmentVariable("ANATHEMA_SHOTS");
            if (!string.IsNullOrEmpty(folder))
            {
                RenderTexture.active = picture;
                var pixels = new Texture2D(screen.x, screen.y, TextureFormat.RGB24, false);
                pixels.ReadPixels(new Rect(0, 0, screen.x, screen.y), 0, 0);
                pixels.Apply();
                Directory.CreateDirectory(folder);
                File.WriteAllBytes(Path.Combine(folder, $"{name}_{screen.x}x{screen.y}.png"), pixels.EncodeToPNG());
                Object.Destroy(pixels);
            }
            RenderTexture.active = before;
            Object.Destroy(picture);
        }

        void ToTheSiegePage()
        {
            GoTo("Home");
            Click(Place("ModeCard", Wide, 1));
            Assert.AreEqual("Siege", Page);
        }

        IEnumerator BackToTheMenu()
        {
            NetGame old = game;
            Click(LobbyBack);
            for (float end = Time.realtimeSinceStartup + 10f; (NetGame.Instance == null || NetGame.Instance == old) && Time.realtimeSinceStartup < end;) yield return null;
            yield return null;
            Assert.IsTrue(NetGame.Instance != null && NetGame.Instance != old, "no new menu");
            game = NetGame.Instance;
            manager = game.GetComponent<Unity.Netcode.NetworkManager>();
        }

        static void AssertChosen(int lanes, bool duels, string where)
        {
            Assert.AreEqual(lanes, SiegeProfile.Lanes, "lanes " + where);
            Assert.AreEqual(duels, SiegeProfile.Duels, "duels " + where);
        }

        static void AssertRules(int lanes, bool duels, string where)
        {
            Assert.AreEqual(lanes, SiegeRules.Lanes, "lanes " + where);
            Assert.AreEqual(duels, SiegeRules.Duels, "duels " + where);
        }

        // --- The way through the pages ----------------------------------------------------------------------------------------

        [UnityTest, Timeout(120000)]
        public IEnumerator FromTheMainMenuToTheRun_TheSettingsAreInSight([ValueSource(nameof(Screens))] Vector2Int size)
        {
            screen = size;
            ToTheSiegePage();
            foreach (int players in new[] { 1, 2, 3 })
            {
                Click(Party(players));
                Assert.AreEqual(players, SiegeProfile.PartySize);
                for (int n = 1; n <= 3; n++)
                {
                    int lanes = n;
                    AssertClickable($"{n} on the page", OnPage(0, n - 1), () => SiegeProfile.Lanes = lanes % 3 + 1, () => SiegeProfile.Lanes == lanes);
                }
                AssertClickable("OFF on the page", OnPage(1, 1), () => SiegeProfile.Duels = true, () => !SiegeProfile.Duels);
                AssertClickable("ON on the page", OnPage(1, 0), () => SiegeProfile.Duels = false, () => SiegeProfile.Duels);
                Look($"page_{players}_default");
            }

            float corner = Mathf.Min(400f, Wide * 0.5f - 405f);
            var pieces = new Dictionary<string, Rect>
            {
                ["account"] = new Rect(Wide - 30f - corner, 24f, corner, 96f), ["passives"] = new Rect(Wide - 30f - corner, 132f, corner, 52f),
                ["back"] = PageBack, ["start"] = Start, ["online fields"] = new Rect(Wide * 0.5f - 240f, 488f, 480f, 176f),
                ["record and unlocks"] = new Rect(Wide * 0.5f - 430f, 798f, 860f, 56f), ["join"] = Party(0),
                ["one"] = Party(1), ["two"] = Party(2), ["three"] = Party(3)
            };
            for (int n = 0; n < 3; n++) pieces["lanes " + (n + 1)] = OnPage(0, n);
            for (int n = 0; n < 2; n++) pieces["duels " + n] = OnPage(1, n);
            AssertApart(pieces);

            // Joining, there is nothing of one's own to set.
            Click(Party(0));
            Click(OnPage(0, 0));
            Click(OnPage(1, 1));
            AssertChosen(3, true, "clicked where they are not shown");
            Look("page_join");

            Click(Party(1));
            Click(OnPage(0, 0));
            Click(OnPage(1, 1));
            Look("page_1_changed");
            Click(Start);
            Assert.AreEqual("Lobby", Phase, (string)Field("notice"));
            AssertRules(1, false, "chosen on the page");
            yield return null;
            yield return null;

            // Champion select: beside the button that starts, and what is chosen here is chosen there.
            Rect button = SettingsButton;
            Assert.LessOrEqual(Ready.xMin - button.xMax, 20f, "not next to START RUN");
            Assert.AreEqual(Ready.yMin, button.yMin);
            AssertClickable("GAME SETTINGS", button, CloseScreen, () => Open == "Settings");
            for (int n = 1; n <= 3; n++)
            {
                int lanes = n;
                AssertClickable($"{n} on the panel", OnPanel(0, n - 1), () => Call("SetSiegeLanes", lanes % 3 + 1), () => SiegeRules.Lanes == lanes);
            }
            AssertClickable("ON on the panel", OnPanel(1, 0), () => Call("SetSiegeDuels", false), () => SiegeRules.Duels);
            AssertClickable("OFF on the panel", OnPanel(1, 1), () => Call("SetSiegeDuels", true), () => !SiegeRules.Duels);
            Click(OnPanel(0, 1));
            Look("panel_leader");
            Click(Place("SiegeSettingsClose", Wide));
            Assert.AreEqual("None", Open);
            AssertApart(new Dictionary<string, Rect>
            {
                ["settings"] = button, ["start"] = Ready, ["back"] = LobbyBack, ["champion"] = new Rect(30f, 120f, 570f, 790f),
                ["difficulty"] = new Rect(Mathf.Max(Wide - 700f, Wide * 0.5f + 230f), 914f, 440f, 110f), ["status"] = new Rect(0f, 1040f, Wide, 36f)
            });
            Look("lobby_solo_changed");
            AssertRules(2, false, "chosen in champion select");
            AssertChosen(2, false, "for the next run");

            Click(Ready);
            Assert.IsTrue((bool)Field("myReady"));
            for (float end = Time.realtimeSinceStartup + 20f; Phase != "Prep" && Time.realtimeSinceStartup < end;) yield return null;
            Assert.AreEqual("Prep", Phase);
            object goes = Field("prepGoTime");
            SetField("prepGoTime", Time.time + 3f); // the title has faded in by then
            Look("title");
            SetField("prepGoTime", goes);
            yield return UntilPlaying();
            Assert.AreEqual(2, SiegeMap.Lanes);
            Assert.AreEqual(2, Siege<List<Renderer>>("gates").Count);
            AssertRules(2, false, "in the run");
            SetField("menuOpen", true);
            Look("menu_in_the_run");
            SetField("menuOpen", false);
        }

        void CloseScreen()
        {
            FieldInfo open = typeof(NetGame).GetField("siegeScreen", Any);
            open.SetValue(game, Enum.Parse(open.FieldType, "None"));
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator TheSettings_AreTheSameInBothPlaces_AndStay()
        {
            ToTheSiegePage();
            Click(OnPage(0, 1));
            Click(OnPage(1, 1));
            Click(PageBack);
            Assert.AreEqual("Home", Page);
            ToTheSiegePage();
            AssertChosen(2, false, "after leaving the page");

            Click(Start);
            yield return null;
            AssertRules(2, false, "in champion select");
            Click(SettingsButton);
            Click(OnPanel(0, 0));
            Click(OnPanel(1, 0));
            Click(Place("SiegeSettingsClose", Wide));
            yield return BackToTheMenu();
            Assert.AreEqual("Siege", Page);
            AssertChosen(1, true, "back on the page");

            // Someone else's lobby, left again, changes nothing of it.
            SiegeRules.Set(3, false);
            Click(OnPage(1, 1));
            AssertChosen(1, false, "one setting changed, the other kept");
            Click(Start);
            yield return null;
            AssertRules(1, false, "the next run");
        }

        // What the page is set to goes with the connection when a lobby is hosted.
        [Test]
        public void Hosting_AsksForWhatThePageShows([Values(1, 2, 3)] int lanes, [Values(false, true)] bool duels)
        {
            ToTheSiegePage();
            Click(Party(3));
            Click(OnPage(0, lanes - 1));
            Click(OnPage(1, duels ? 0 : 1));
            SetField("playerName", "Ada");
            SetField("joinAddress", "127.0.0.1:1"); // nobody listens there
            string[] prefs = { "Anathema.ServerAddress", "Anathema.PlayerName" }; // saved also when nobody answers
            string[] own = Array.ConvertAll(prefs, p => PlayerPrefs.HasKey(p) ? PlayerPrefs.GetString(p) : null);
            try
            {
                Click(Start);
                Assert.AreEqual("Connecting", Phase, (string)Field("notice"));
                byte[] sent = manager.NetworkConfig.ConnectionData;
                CollectionAssert.AreEqual(new[] { 3, lanes, duels ? 1 : 0 }, new[] { (int)sent[sent.Length - 3], sent[sent.Length - 2], sent[sent.Length - 1] });
                AssertRules(lanes, duels, "shown until the server's word arrives");
            }
            finally
            {
                for (int i = 0; i < prefs.Length; i++)
                    if (own[i] != null) PlayerPrefs.SetString(prefs[i], own[i]);
                    else PlayerPrefs.DeleteKey(prefs[i]);
            }
        }

        // --- Someone else's lobby -----------------------------------------------------------------------------------------------

        // As it looks on the machine of a player who joined. Nobody is really connected: the lobby is written in by hand.
        [UnityTest]
        public IEnumerator WhoJoined_ReadsTheSettings_AndCannotChangeThem([ValueSource(nameof(Screens))] Vector2Int size)
        {
            screen = size;
            SiegeProfile.Lanes = 2;
            SetPhase("Connecting");
            yield return null;
            var seats = (Array)Field("seats");
            object Seat(ulong client, string name)
            {
                object seat = Activator.CreateInstance(seats.GetType().GetElementType());
                foreach ((string field, object value) in new (string, object)[] { ("used", true), ("clientId", client), ("name", name) })
                    seat.GetType().GetField(field, Any).SetValue(seat, value);
                return seat;
            }
            seats.SetValue(Seat(manager.LocalClientId + 5, "Ada"), 0);
            seats.SetValue(Seat(manager.LocalClientId, "Bram"), 1);
            FieldInfo mode = typeof(NetGame).GetField("mode", Any);
            mode.SetValue(game, NetGame.GameMode.Siege);
            SetField("partySize", 3);
            SiegeRules.Set(1, false); // the leader's
            SetPhase("Lobby");
            Look("lobby_joined");

            var chips = new Dictionary<string, Rect> { ["settings"] = SettingsButton, ["ready"] = Ready, ["back"] = LobbyBack, ["champion"] = new Rect(30f, 120f, 570f, 790f), ["filters"] = new Rect(Wide - 666f, 120f, 636f, 120f) };
            if (Wide > 1866f) chips["party"] = new Rect(620f, 860f, Wide - 686f - 620f, 88f);
            else (chips["party"], chips["size"]) = (new Rect(30f, 913f, Wide - 738f, 38f), new Rect(240f, 956f, 254f, 80f));
            AssertApart(chips);

            AssertClickable("GAME SETTINGS", SettingsButton, CloseScreen, () => Open == "Settings");
            Look("panel_joined");
            for (int n = 0; n < 3; n++) Click(OnPanel(0, n));
            for (int n = 0; n < 2; n++) Click(OnPanel(1, n));
            AssertRules(1, false, "changed by someone who only joined");
            AssertChosen(2, true, "their own were overwritten");
            Assert.AreEqual("Settings", Open);
            SetPhase("Menu");
        }

        void SetPhase(string name)
        {
            FieldInfo phase = typeof(NetGame).GetField("phase", Any);
            phase.SetValue(game, Enum.Parse(phase.FieldType, name));
        }

        [Test]
        public void TheTitleBeforeARun_NamesWhatIsNotTheDefault()
        {
            string Title() => (string)Ask("SiegeTitleLine");
            SiegeRules.Reset();
            StringAssert.DoesNotContain("LANE", Title());
            StringAssert.DoesNotContain("DUEL", Title());
            SiegeRules.Set(1, true);
            StringAssert.EndsWith("1 LANE", Title());
            StringAssert.DoesNotContain("DUEL", Title());
            SiegeRules.Set(2, false);
            StringAssert.Contains("2 LANES", Title());
            StringAssert.EndsWith("NO DUELS", Title());

            // With everything it can name, it fits a 4:3 screen.
            SetField("siegeTier", SiegeDifficulty.Highest);
            Pass(new Event { type = EventType.Layout }, default); // which makes the styles
            float wide = ((GUIStyle)Field("subtitle")).CalcSize(new GUIContent(Title())).x;
            Assert.That(wide, Is.InRange(700f, 1400f), Title());
        }

        // --- The run ------------------------------------------------------------------------------------------------------------

        // Chosen and started with clicks alone, then nine waves let in and hundreds of votes called.
        [UnityTest, Timeout(120000)]
        public IEnumerator TheRun_IsPlayedByWhatWasChosen([Values(1, 2, 3)] int lanes, [Values(false, true)] bool duels)
        {
            ToTheSiegePage();
            Click(Party(1));
            Click(OnPage(0, lanes - 1));
            Click(OnPage(1, duels ? 0 : 1));
            Click(Start);
            yield return null;
            Click(Ready);
            yield return UntilPlaying();
            AssertRules(lanes, duels, "in the run");
            Assert.AreEqual(lanes, Siege<List<Renderer>>("gates").Count);
            var scene = Object.FindAnyObjectByType<SiegeLanes>().transform;
            for (int lane = 0; lane < SiegeMap.MaxLanes; lane++)
                Assert.AreEqual(lane < lanes, scene.Find(SiegeMap.LaneName(lane)).gameObject.activeInHierarchy, SiegeMap.LaneName(lane));

            // All of these waves, enemy by enemy, with no time passing.
            Me.Health.Invulnerable = true;
            int everUsed = 0;
            for (int wave = 1; wave <= 9; wave++)
            {
                EndOfWave(wave);
                int open = SiegeTuning.OpenGates(wave), used = 0, came = 0;
                SetSiege("BreachMask", open);
                CallSiege("StartWave");
                int planned = Siege<List<SiegeSpawn>>("queue").Count;
                for (int step = 0; step < 500 && Siege<List<SiegeSpawn>>("queue").Count > 0; step++)
                {
                    typeof(SiegeGame).GetField("nextSpawn", Any).SetValue(Run, 0f);
                    CallSiege("TickSpawns");
                    foreach (SiegeEnemy e in SiegeEnemy.All.ToArray())
                    {
                        int lane = Array.FindIndex(new[] { 0, 1, 2 }, l => Vector3.Distance(e.transform.position, SiegeMap.Gate(l)) < 6f);
                        Assert.That(lane, Is.InRange(0, lanes - 1), $"{e.Kind} of wave {wave} came in at {e.transform.position}");
                        used |= 1 << lane;
                        came++;
                        Object.DestroyImmediate(e.gameObject);
                    }
                }
                Assert.AreEqual(planned, came, "wave " + wave);
                Assert.AreEqual(0, used & ~open, "a closed gate on wave " + wave);
                everUsed |= used;
            }
            Assert.AreEqual((1 << lanes) - 1, everUsed, "a lane nothing came through");

            // The vote before every wave, with the usual chance of a duel.
            int votes = 0, offered = 0;
            for (int seed = 0; seed < 100; seed++)
            {
                typeof(SiegeGame).GetField("random", Any).SetValue(Run, new System.Random(seed));
                for (int held = 0; held < SiegeEventTuning.Duels; held++)
                    for (int wave = 1; wave <= SiegeTuning.WaveCount; wave++)
                    {
                        if (SiegeTuning.IsBossWave(wave)) continue;
                        SetSiege("DuelsHeld", held);
                        SetSiege("Wave", wave);
                        CallSiege("ToNextWave");
                        Assert.AreEqual(SiegeStage.Vote, Run.Stage);
                        Assert.AreEqual(3, Run.VoteOptions.Count);
                        votes++;
                        if (Run.VoteOptions.Contains(SiegeRisk.Duel)) offered++;
                    }
            }
            if (duels) Assert.That(offered, Is.InRange(200, votes), "of " + votes);
            else Assert.AreEqual(0, offered, "of " + votes);
            SetSiege("DuelsHeld", 0);
        }
    }
}
