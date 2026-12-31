using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Anathema.Net;
using Anathema.Siege;
using Anathema.Upgrades;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Anathema.Tests
{
    // The menu pages, used as a player uses them: clicks and keys sent through the game's own drawing code, aimed at where the pages
    // say their buttons are.
    public class MenuPageTests
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
        const string AddressPref = "Anathema.ServerAddress"; // asking for a session saves the address, also when it is refused

        NetGame game;
        NetworkManager manager;
        object controls; // which control has the keyboard, and the like: one for as long as the same NetGame draws
        bool hadAddress;
        string savedAddress;

        object Field(string name) => typeof(NetGame).GetField(name, Any).GetValue(game);
        void SetField(string name, object value)
        {
            FieldInfo f = typeof(NetGame).GetField(name, Any);
            f.SetValue(game, f.FieldType.IsEnum && value is string s ? Enum.Parse(f.FieldType, s) : value);
        }
        object Call(string name, params object[] args) => typeof(NetGame).GetMethod(name, Any).Invoke(game, args);

        string Page => Field("menuPage").ToString();
        string Phase => Field("phase").ToString();
        string Notice => (string)Field("notice");
        static string Text(string constant) => (string)typeof(NetGame).GetField(constant, Any).GetRawConstantValue();
        static float Wide => Screen.width * 1080f / Screen.height;
        Rect Card(int index) => (Rect)Call("ModeCard", Wide, index);
        Rect SiegeCard => Card(0);
        Rect ArenaCard => Card(1);
        Rect TitleButton(int index) => (Rect)Call("TitleButton", Wide, index);
        Rect Host => (Rect)Call("HostButton", Wide);
        Rect Join => (Rect)Call("JoinButton", Wide);
        Rect Talents => (Rect)Call("TalentsButton", Wide);
        TalentLibrary Library => (TalentLibrary)Field("library");
        static Rect Back => (Rect)typeof(NetGame).GetProperty("MenuBackButton", Any).GetValue(null);

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            SiegeProfile.Prefix = SiegeDifficultyRuleTests.TestPrefix; // the player's own progress is never touched
            SiegeProfile.Clear();
            hadAddress = PlayerPrefs.HasKey(AddressPref);
            savedAddress = PlayerPrefs.GetString(AddressPref, "");
            SceneManager.LoadScene(NetGame.MenuScene);
            yield return null;
            yield return null;
            Meet(NetGame.Instance);
            SetField("menuPage", "Home"); // static: another test may have left it elsewhere
        }

        void Meet(NetGame instance)
        {
            game = instance;
            manager = game.GetComponent<NetworkManager>();
            controls = Activator.CreateInstance(typeof(GUIUtility).Assembly.GetType("UnityEngine.ObjectGUIState"), true);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            SetField("menuPage", "Home");
            SiegeRules.Reset();
            GUIUtility.hotControl = 0;
            GUIUtility.keyboardControl = 0;
            if (hadAddress) PlayerPrefs.SetString(AddressPref, savedAddress);
            else PlayerPrefs.DeleteKey(AddressPref);
            SiegeProfile.Clear();
            SiegeProfile.Prefix = SiegeProfile.RealPrefix;
            if (manager != null) manager.Shutdown();
            yield return null;
            yield return null;
            if (game != null) Object.Destroy(game.gameObject);
            Scene last = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("After menu " + Time.frameCount));
            yield return SceneManager.UnloadSceneAsync(last);
        }

        // --- Hands ----------------------------------------------------------------------------------------------------------

        // One event through `gui`, or through the menu, with the pointer at `at`. Setting GUI.matrix makes Unity look up the real
        // cursor again, whatever the event says, so what OnGUI does is done here step by step and the pointer comes after the matrix.
        void Pass(Event e, Vector2 at, Action gui)
        {
            Event before = Event.current;
            Event.current = e;
            Type utility = typeof(GUIUtility);
            utility.GetMethod("BeginContainer", Any).Invoke(null, new[] { controls });
            utility.GetMethod("BeginGUI", Any).Invoke(null, new object[] { 0, typeof(Object).GetMethod("GetEntityId").Invoke(game, null), 1 });
            try
            {
                Call("BuildStyles");
                float scale = Screen.height / 1080f;
                GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
                Event.current.mousePosition = at;
                if (gui == null) Call("DrawMainMenu", Wide, 1080f);
                else gui();
            }
            finally
            {
                GUI.matrix = Matrix4x4.identity;
                utility.GetMethod("EndGUI", Any).Invoke(null, new object[] { 0 });
                utility.GetMethod("EndContainer", Any).Invoke(null, null);
                Event.current = before;
            }
        }

        void Send(Event e, Vector2 at = default, Action gui = null)
        {
            Pass(new Event { type = EventType.Layout }, at, gui);
            Pass(e, at, gui);
        }

        void Click(Rect r, Action gui = null)
        {
            Send(new Event { type = EventType.MouseDown, clickCount = 1 }, r.center, gui);
            Send(new Event { type = EventType.MouseUp, clickCount = 1 }, r.center, gui);
        }

        void Press(KeyCode key) => Send(new Event { type = EventType.KeyDown, keyCode = key });

        // Draws the screen, into a picture nobody looks at.
        void Paint()
        {
            var picture = new RenderTexture(Screen.width, Screen.height, 0);
            RenderTexture before = RenderTexture.active;
            RenderTexture.active = picture;
            GL.PushMatrix();
            GL.LoadPixelMatrix(0, Screen.width, Screen.height, 0);
            Send(new Event { type = EventType.Repaint });
            GL.PopMatrix();
            RenderTexture.active = before;
            Object.Destroy(picture);
        }

        IEnumerator LeaveSession(string message)
        {
            NetGame old = game;
            game.LeaveToMenu(message);
            for (float end = Time.realtimeSinceStartup + 10f; (NetGame.Instance == null || NetGame.Instance == old) && Time.realtimeSinceStartup < end;) yield return null;
            yield return null;
            Assert.IsTrue(NetGame.Instance != null && NetGame.Instance != old, "no new menu");
            Meet(NetGame.Instance);
        }

        void AssertNoSession()
        {
            Assert.AreEqual("Menu", Phase);
            Assert.IsFalse(manager.IsListening);
            Assert.IsFalse(manager.IsClient);
        }

        // --- Pages ----------------------------------------------------------------------------------------------------------

        [UnityTest]
        public IEnumerator Title_LeadsToTheModesAndTheSettings_AndEachLeadsBack([Values(false, true)] bool byKey)
        {
            SetField("menuPage", "Title");
            Paint();
            string[] pages = { "Home", "Settings" };
            for (int i = 0; i < pages.Length; i++)
            {
                Click(TitleButton(i));
                Assert.AreEqual(pages[i], Page);
                Paint();
                if (byKey) Press(KeyCode.Escape);
                else Click(Back);
                Assert.AreEqual("Title", Page, "back from " + pages[i]);
                AssertNoSession();
                yield return null;
            }
            Press(KeyCode.Escape);
            Assert.AreEqual("Title", Page, "nothing is behind the title");
        }

        [UnityTest]
        public IEnumerator Settings_SwitchVSync_AndRememberIt()
        {
            const string pref = "Anathema.VSync";
            bool had = PlayerPrefs.HasKey(pref);
            int saved = PlayerPrefs.GetInt(pref, 0), before = QualitySettings.vSyncCount;
            try
            {
                SetField("menuPage", "Settings");
                Paint();
                Rect Half(int index) => (Rect)Call("SwitchHalf", Wide * 0.5f - 300f, (float)Call("SettingRow", 1), 600f, index);
                Click(Half(1));
                Assert.AreEqual(0, QualitySettings.vSyncCount);
                Assert.AreEqual(0, PlayerPrefs.GetInt(pref, -1));
                Click(Half(0));
                Assert.AreEqual(1, QualitySettings.vSyncCount);
                Assert.AreEqual(1, PlayerPrefs.GetInt(pref, -1));
                Assert.AreEqual("Settings", Page);
            }
            finally
            {
                if (had) PlayerPrefs.SetInt(pref, saved);
                else PlayerPrefs.DeleteKey(pref);
                PlayerPrefs.Save();
                QualitySettings.vSyncCount = before;
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator Home_LeadsToBothModes_AndEachLeadsBack([Values(false, true)] bool byKey)
        {
            string[] pages = { "Siege", "Arena" }; // from left to right
            for (int i = 0; i < pages.Length; i++)
            {
                Assert.AreEqual("Home", Page);
                Click(Card(i));
                Assert.AreEqual(pages[i], Page);
                Paint();
                if (byKey) Press(KeyCode.Escape);
                else Click(Back);
                Assert.AreEqual("Home", Page, "back from " + pages[i]);
                AssertNoSession();
                yield return null;
            }
        }

        [Test]
        public void HomePage_KeepsItsPiecesApart([Values(1920f, 1440f)] float width)
        {
            Rect siege = (Rect)Call("ModeCard", width, 0), arena = (Rect)Call("ModeCard", width, 1);
            Assert.Less(siege.xMax, arena.xMin, "Siege is on the left");
            Rect[] kept = { new Rect(width - 430f, 24f, 400f, 96f), new Rect(width - 430f, 132f, 400f, 52f), new Rect(0f, 972f, width, 32f) }; // account, passives, their line
            Assert.IsFalse(arena.Overlaps(siege));
            foreach (Rect card in new[] { arena, siege })
            {
                Assert.GreaterOrEqual(card.xMin, 30f);
                Assert.LessOrEqual(card.xMax, width - 30f);
                Assert.IsFalse(card.Overlaps(Back));
                foreach (Rect place in kept) Assert.IsFalse(card.Overlaps(place), place.ToString());
            }
            foreach (Rect place in kept) Assert.IsFalse(Back.Overlaps(place), place.ToString());
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator LeavingASession_ReturnsToThePageItWasStartedFrom()
        {
            Click(SiegeCard);
            Call("StartSolo");
            Assert.AreEqual("Lobby", Phase, Notice);
            yield return null;
            yield return LeaveSession("");
            Assert.AreEqual("Siege", Page);
            Assert.AreEqual("", Notice);
            AssertNoSession();

            // Why a session ended is said on that page, and is gone on the next.
            Click(Back);
            Click(ArenaCard);
            yield return LeaveSession("The host left.");
            Assert.AreEqual("Arena", Page);
            Assert.AreEqual("The host left.", Notice);
            Paint();
            Click(Back);
            Assert.AreEqual("", Notice);
        }

        // --- Talents --------------------------------------------------------------------------------------------------------

        // The Arena page leads to the talent trees and the presets, with no name or server asked for, and Esc leads back to it.
        [UnityTest]
        public IEnumerator ArenaPage_OpensTheTalents_AndTheyLeadBack()
        {
            var kept = new Dictionary<string, string>(); // the player's own presets are set aside
            foreach (CharacterSelectView.CharacterInfo info in CharacterSelectView.Roster)
            {
                // Presets saved before the heroes were renamed are still read under their old names.
                string champ = CharacterSelectView.KeyOf(info);
                string old = (string)typeof(SavedBuilds).GetMethod("PreviousName", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic).Invoke(null, new object[] { champ });
                foreach (string key in new[] { "Anathema.Presets." + champ, "Anathema.Presets." + old })
                {
                    if (!PlayerPrefs.HasKey(key)) continue;
                    kept[key] = PlayerPrefs.GetString(key);
                    PlayerPrefs.DeleteKey(key);
                }
            }
            TalentPresets.Reload();
            string champion = CharacterSelectView.KeyOf(CharacterSelectView.Roster[1]);
            try
            {
                SetField("playerName", "");
                SetField("myCharacter", 1);
                Click(Talents);
                Assert.IsFalse(Library.IsOpen, "the button is on the Arena page, not on the home page");
                SetField("menuPage", "Home"); // whatever was clicked there

                Click(ArenaCard);
                Assert.AreEqual("none saved yet", Call("PresetCount"));
                Paint();
                Click(Talents);
                Assert.IsTrue(Library.IsOpen);
                Assert.AreEqual(champion, Library.Character, "opens on the champion last chosen");
                Assert.AreEqual("", Notice);
                Paint();
                yield return null;

                Click(Host); // covered by the trees
                AssertNoSession();
                Assert.AreEqual("", Notice);
                Click(Back);
                Assert.AreEqual("Arena", Page);
                Library.Save();
                Assert.AreEqual(1, TalentPresets.For(champion).Count);

                Press(KeyCode.Escape);
                Assert.IsFalse(Library.IsOpen);
                Assert.AreEqual("Arena", Page, "Esc closes the trees, not the page behind them as well");
                Assert.AreEqual("1 saved", Call("PresetCount"));
                Paint();
                Press(KeyCode.Escape);
                Assert.AreEqual("Home", Page);
                AssertNoSession();
            }
            finally
            {
                PlayerPrefs.DeleteKey("Anathema.Presets." + champion);
                foreach (KeyValuePair<string, string> preset in kept) PlayerPrefs.SetString(preset.Key, preset.Value);
                PlayerPrefs.Save();
                TalentPresets.Reload();
            }
        }

        [Test]
        public void ArenaPage_KeepsItsPiecesApart([Values(1920f, 1440f)] float width)
        {
            Rect host = (Rect)Call("HostButton", width), join = (Rect)Call("JoinButton", width), talents = (Rect)Call("TalentsButton", width);
            Assert.IsFalse(host.Overlaps(join));
            foreach (Rect button in new[] { host, join, talents })
            {
                Assert.GreaterOrEqual(button.xMin, 30f);
                Assert.LessOrEqual(button.xMax, width - 30f);
                Assert.LessOrEqual(button.yMax, 850f, "a notice is drawn from 874 down");
                Assert.IsFalse(button.Overlaps(Back));
            }
            Assert.Greater(talents.yMin, host.yMax + 100f, "what hosting and joining do is written between them");
        }

        // --- Asking for a session -------------------------------------------------------------------------------------------

        [UnityTest]
        public IEnumerator WithoutAName_NothingIsStarted_AndTheFieldIsMarked([Values("Host", "Join")] string button)
        {
            Click(ArenaCard);
            SetField("playerName", "  ");
            SetField("joinAddress", "127.0.0.1");
            Click(button == "Host" ? Host : Join);
            Assert.AreEqual(Text("NameNotice"), Notice);
            Assert.IsTrue((bool)typeof(NetGame).GetProperty("NameMissing", Any).GetValue(game));
            Assert.IsFalse((bool)typeof(NetGame).GetProperty("AddressMissing", Any).GetValue(game));
            AssertNoSession();
            Paint();
            yield return null;
            Assert.AreEqual("Arena", Page);

            SetField("playerName", "V"); // typing one takes the mark away
            Paint();
            Assert.AreEqual("", Notice);
        }

        [UnityTest]
        public IEnumerator WithoutAnAddress_NothingIsStarted_AndTheFieldIsMarked()
        {
            Click(ArenaCard);
            SetField("playerName", "Varek");
            SetField("joinAddress", "");
            Click(Host);
            Assert.AreEqual(Text("AddressNotice"), Notice);
            Assert.IsTrue((bool)typeof(NetGame).GetProperty("AddressMissing", Any).GetValue(game));
            Assert.IsFalse((bool)typeof(NetGame).GetProperty("NameMissing", Any).GetValue(game));
            AssertNoSession();
            yield return null;
        }

        // Enter hosts, but only from a field: anywhere else on the page it was not meant for that.
        [UnityTest]
        public IEnumerator Enter_HostsFromAField()
        {
            Click(ArenaCard);
            SetField("playerName", "");
            SetField("joinAddress", "127.0.0.1");
            GUIUtility.keyboardControl = 0;
            Press(KeyCode.Return);
            Assert.AreEqual("", Notice);

            var name = new Rect(Wide * 0.5f - 270f, 306f, 540f, 50f);
            Click(name);
            Press(KeyCode.Return);
            Assert.AreEqual(Text("NameNotice"), Notice);
            AssertNoSession();
            yield return null;
        }

        // The Siege page asks for a name only where one is needed, and Enter does what its main button does.
        [UnityTest]
        public IEnumerator SiegePage_AsksForANameOnlineOnly([Values(false, true)] bool joining)
        {
            SetField("playerName", "");
            SetField("joinAddress", "127.0.0.1");
            Click(SiegeCard);
            Assert.AreEqual("Siege", Page);
            Call("ChooseSiegeParty", 2);
            SetField("siegeJoining", joining);
            GUIUtility.keyboardControl = 0;
            Press(KeyCode.Return);
            Assert.AreEqual("", Notice, "Enter outside a field");

            Click(new Rect(Wide * 0.5f - 240f, 502f, 480f, 50f));
            Press(KeyCode.Return);
            Assert.AreEqual(Text("NameNotice"), Notice);
            Assert.IsTrue((bool)Field("nameWanted"));
            AssertNoSession();
            Paint();

            Call("ChooseSiegeParty", 1); // alone, no name is needed, so nothing asks for one any more
            Assert.AreEqual("", Notice);
            Paint();
            GUIUtility.keyboardControl = 0;
            Click(new Rect(Wide * 0.5f - 240f, 666f, 480f, 84f));
            Assert.AreEqual("Lobby", Phase, Notice);
            yield return null;
        }

        // The game settings in champion select, opened, changed and closed as a player does it. The page under them is out of reach.
        [UnityTest]
        public IEnumerator GameSettings_AreChangedInChampionSelect([Values(false, true)] bool byKey)
        {
            Call("StartSolo");
            Assert.AreEqual("Lobby", Phase, Notice);
            yield return null;
            void Lobby() => Call("DrawLobby", Wide, 1080f);
            Rect Option(int row, int option, int count) => (Rect)Call("SiegeSettingOption", Wide, row, option, count);

            Click((Rect)Call("SiegeSettingsButton", Wide), Lobby);
            Assert.AreEqual("Settings", Field("siegeScreen").ToString());
            Click(Option(0, 0, 3), Lobby);
            Assert.AreEqual(1, SiegeRules.Lanes);
            Click(Option(0, 1, 3), Lobby);
            Assert.AreEqual(2, SiegeRules.Lanes);
            Click(Option(1, 1, 2), Lobby);
            Assert.IsFalse(SiegeRules.Duels);
            Click(Option(1, 0, 2), Lobby);
            Assert.IsTrue(SiegeRules.Duels);
            Assert.AreEqual(2, SiegeRules.Lanes);

            Click(new Rect(Wide * 0.5f - 220f, 954f, 440f, 80f), Lobby); // where the page has START RUN
            Assert.IsFalse((bool)Field("myReady"));
            if (byKey) Send(new Event { type = EventType.KeyDown, keyCode = KeyCode.Escape }, default, Lobby);
            else Click((Rect)Call("SiegeSettingsClose", Wide), Lobby);
            Assert.AreEqual("None", Field("siegeScreen").ToString());
            Assert.AreEqual("Lobby", Phase);
        }

        // --- Buttons --------------------------------------------------------------------------------------------------------

        bool Button(Rect r, string text, int kind) =>
            (bool)Call("MenuButton", r, text, Enum.ToObject(typeof(NetGame).GetNestedType("MenuButtonKind", Any), kind));

        [UnityTest]
        public IEnumerator ADisabledButton_IgnoresClicks_AndTheOneAfterItStillWorks([Values(0, 1, 2)] int kind)
        {
            Paint(); // the first drawing makes the styles
            Rect first = new Rect(100f, 100f, 300f, 60f), second = new Rect(100f, 200f, 300f, 60f);
            bool usable = false;
            int firstClicks = 0, secondClicks = 0;
            void Gui()
            {
                GUI.enabled = usable;
                if (Button(first, "READY", kind)) firstClicks++;
                Assert.AreEqual(usable, GUI.enabled, "the button changed GUI.enabled for what follows");
                GUI.enabled = true;
                if (Button(second, "BACK", kind)) secondClicks++;
            }

            Click(first, Gui);
            Assert.AreEqual(0, firstClicks);
            Click(second, Gui);
            Assert.AreEqual(1, secondClicks);
            usable = true;
            Click(first, Gui);
            Assert.AreEqual(1, firstClicks);
            Assert.AreEqual(1, secondClicks);
            yield return null;
        }

        [UnityTest]
        public IEnumerator AnOptionThatCantBeChosen_IgnoresClicks([Values(false, true)] bool selected)
        {
            Paint();
            var option = new Rect(100f, 100f, 70f, 44f);
            bool usable = false;
            int clicks = 0;
            void Gui()
            {
                GUI.enabled = usable;
                if ((bool)Call("MenuChoice", option, "1", selected)) clicks++;
                Assert.AreEqual(usable, GUI.enabled);
                GUI.enabled = true;
            }

            Click(option, Gui);
            Assert.AreEqual(0, clicks);
            usable = true;
            Click(option, Gui);
            Assert.AreEqual(1, clicks);
            yield return null;
        }

        // The longest texts in the narrowest and lowest buttons the menus use, and the same in a disabled one.
        [UnityTest]
        public IEnumerator ButtonTexts_Fit()
        {
            Paint();
            (string text, float width, float height)[] buttons =
            {
                ("HOST GAME", 350f, 88f), ("BACK TO CHAMPIONS", 384f, 64f), ("CHARACTER SELECT", 354f, 60f), ("READY!  (cancel)", 440f, 80f), ("READY!  (cancel)", 190f, 80f),
                ("FREE FOR ALL", 200f, 44f), ("TEAMS", 116f, 44f), ("BEST OF 3", 180f, 56f), ("SUPPORT", 187f, 52f), ("UNLOCKS", 140f, 36f), ("TEAM A", 170f, 60f)
            };
            foreach (string name in new[] { "button", "buttonBig", "quietButton", "chosenButton", "disabledButton" })
                foreach ((string text, float width, float height) in buttons)
                {
                    var style = (GUIStyle)Call("FitButton", Field(name), text, new Rect(0f, 0f, width, height), 40);
                    Vector2 size = style.CalcSize(new GUIContent(text)); // with the style's own padding
                    Assert.LessOrEqual(size.x - style.padding.horizontal, width - 30f, $"{text} on {name}");
                    Assert.LessOrEqual(style.fontSize, height * 0.56f, $"{text} on {name}");
                    Assert.GreaterOrEqual(style.fontSize, 14, $"{text} on {name}");
                }
            yield return null;
        }

        static readonly string[] Pictures =
        {
            "button", "button_hover", "button_pressed", "button_chosen", "button_chosen_hover", "button_disabled", "primary", "primary_hover", "primary_pressed",
            "quiet", "quiet_hover", "quiet_pressed", "quiet_chosen", "quiet_locked", "field", "field_focused", "field_missing", "panel", "key", "thumb", "shade", "rule",
            "card", "card_hover", "card_pressed", "logo", "word_arena", "word_siege", "mode_arena", "mode_siege"
        };

        // Every return to the menu makes a new NetGame: it must take the pictures that are already there.
        [UnityTest, Timeout(120000)]
        public IEnumerator Pictures_AreThere_AndASecondMenuUsesTheSameOnes()
        {
            Paint();
            var first = new Texture2D[Pictures.Length];
            for (int i = 0; i < Pictures.Length; i++)
            {
                first[i] = MenuArt.Get(Pictures[i]);
                Assert.IsNotNull(first[i], Pictures[i]);
            }
            foreach (string name in new[] { "button", "buttonBig", "quietButton" })
            {
                var style = (GUIStyle)Field(name);
                Assert.AreNotSame(style.normal.background, style.hover.background, name);
                Assert.AreNotSame(style.normal.background, style.active.background, name);
                Assert.AreNotSame(style.hover.background, style.active.background, name);
            }
            Assert.AreNotSame(((GUIStyle)Field("button")).normal.background, ((GUIStyle)Field("chosenButton")).normal.background);
            Texture2D plate = ((GUIStyle)Field("button")).normal.background;
            int textures = Loaded();

            for (int i = 0; i < 2; i++)
            {
                yield return LeaveSession("");
                Paint();
            }
            Assert.AreSame(plate, ((GUIStyle)Field("button")).normal.background);
            for (int i = 0; i < Pictures.Length; i++) Assert.AreSame(first[i], MenuArt.Get(Pictures[i]), Pictures[i]);
            Assert.AreEqual(textures, Loaded());
        }

        static int Loaded()
        {
            int count = 0;
            foreach (Texture2D texture in Resources.FindObjectsOfTypeAll<Texture2D>())
                if (Array.IndexOf(Pictures, texture.name) >= 0) count++;
            return count;
        }
    }
}
