using System.Collections.Generic;
using Anathema.Combat;
using Anathema.Siege;
using Anathema.Upgrades;
using UnityEngine;

namespace Anathema.Net
{
    // The menus in front of a session: the title page the game opens on, its settings, the home page, where a mode is chosen, and
    // the arena page behind that. The Siege page is in NetGame.SiegeLobbyUi.cs. The look every menu button shares is here too.
    public partial class NetGame
    {
        enum MenuPage { Title, Settings, Home, Arena, Siege }

        // Static, because leaving a session makes a new NetGame: the player comes back to the page they set out from.
        static MenuPage menuPage = MenuPage.Title;

        // How dark the arena behind a screen is drawn: a menu page has little on it, the lobby is full of text.
        const float MenuDim = 0.38f, LobbyDim = 0.55f;
        static Texture2D backdropShade;

        void DrawBackdrop(float w, float h, float dim = LobbyDim)
        {
            if (MenuBackdrop.Showing)
            {
                if (Event.current.type != EventType.Repaint) return;
                if (backdropShade == null) backdropShade = BuildBackdropShade();
                Rect(new Rect(0, 0, w, h), new Color(0.03f, 0.015f, 0.015f, dim));
                GUI.DrawTexture(new Rect(0, 0, w, h), backdropShade, ScaleMode.StretchToFill, true);
                return;
            }
            Rect(new Rect(0, 0, w, h), new Color(0.06f, 0.03f, 0.03f, 1f));
            // Ember glow along the bottom and a gold rule under the header.
            for (int i = 0; i < 12; i++)
                Rect(new Rect(0, h - 12 * (i + 1) * 4f, w, 48f), new Color(0.55f, 0.12f, 0.05f, 0.05f));
        }

        // Shade over the arena on top of the even dimming: deep along the top and bottom and in the corners, where titles and small
        // print are, and a soft column down the middle, where the pages put their buttons and fields. The arena is clearest on
        // either side of that.
        static Texture2D BuildBackdropShade()
        {
            const int width = 256, height = 144;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { name = "Backdrop Shade", wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[width * height];
            var grain = new System.Random(1); // keeps the slow gradients from showing as steps
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float across = (x + 0.5f) / width * 2f - 1f, up = (y + 0.5f) / height; // -1..1, 0..1
                float top = 0.8f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1f, up));
                float bottom = 0.75f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 0f, up));
                float column = 0.55f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.62f, 0.12f, Mathf.Abs(across)));
                float sides = 0.45f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.7f, 1.05f, Mathf.Abs(across)));
                float light = (1f - top) * (1f - bottom) * (1f - column) * (1f - sides);
                pixels[y * width + x] = new Color32(8, 4, 4, (byte)Mathf.Clamp((1f - light) * 255f + (float)grain.NextDouble(), 0f, 255f));
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        // --- Shared pieces -------------------------------------------------------------------------------------------------

        enum MenuButtonKind
        {
            Primary, // the one thing a page is for: START, HOST, READY
            Normal,
            Quiet    // small print: unlocks, back, close
        }

        static readonly Color Parchment = new Color(0.78f, 0.72f, 0.58f), PlateInk = new Color(0.11f, 0.06f, 0.02f), Warning = new Color(1f, 0.52f, 0.36f);

        GUIStyle quietButton, quietChosen, quietLocked, chosenButton, disabledButton, fieldMissing, panelStyle, keyStyle, cardStyle, warningStyle;
        readonly Dictionary<(GUIStyle, int), GUIStyle> menuSizes = new Dictionary<(GUIStyle, int), GUIStyle>();
        readonly GUIContent menuContent = new GUIContent();

        // Called once the basic styles exist (see BuildStyles). `button` and `buttonBig` are drawn with directly all over the game, so
        // they carry the look by themselves.
        void BuildMenuStyles()
        {
            button = MenuArt.Dress(new GUIStyle(GUI.skin.button) { fontSize = 28, fontStyle = FontStyle.Bold }, "button", 19, Gold, Color.white);
            buttonBig = MenuArt.Dress(new GUIStyle(button) { fontSize = 40 }, "primary", 22, new Color(1f, 0.87f, 0.6f), Color.white);
            quietButton = MenuArt.Dress(new GUIStyle(button) { fontSize = 20 }, "quiet", 10, Parchment, Color.white);
            quietChosen = MenuArt.Still(new GUIStyle(quietButton), "quiet_chosen", 10, PlateInk);
            quietLocked = MenuArt.Still(new GUIStyle(quietButton), "quiet_locked", 10, Parchment);
            // Chosen: a brass plate with dark lettering, so it stands out from its neighbours without its colour too.
            chosenButton = MenuArt.Dress(new GUIStyle(button), "button_chosen", 19, PlateInk, PlateInk);
            chosenButton.active.background = chosenButton.normal.background;
            disabledButton = MenuArt.Still(new GUIStyle(button), "button_disabled", 19, new Color(0.47f, 0.44f, 0.4f));

            field = MenuArt.Still(new GUIStyle(GUI.skin.textField) { fontSize = 28, alignment = TextAnchor.MiddleCenter }, "field", 18, Color.white);
            fieldMissing = MenuArt.Still(new GUIStyle(field), "field_missing", 18, Color.white);
            field.focused.background = MenuArt.Get("field_focused");

            panelStyle = MenuArt.Still(new GUIStyle(), "panel", 42, Color.white);
            keyStyle = MenuArt.Still(new GUIStyle(), "key", 10, Color.white);
            // The frame of a mode's panel; its glow falls outside the panel itself.
            cardStyle = MenuArt.Dress(new GUIStyle { overflow = new RectOffset(20, 20, 20, 20) }, "card", 76, Color.white, Color.white);
            warningStyle = new GUIStyle(labelCentered) { fontSize = 24, fontStyle = FontStyle.Bold };
            warningStyle.normal.textColor = Warning;
            // Unity's label turns white under the pointer, and what lights up looks as if it could be clicked.
            foreach (GUIStyle text in new[] { title, subtitle, headline, warningStyle }) text.hover.textColor = text.normal.textColor;

            sliderTrack = new GUIStyle(); // invisible: the bar is drawn by hand under it (see DrawVolume)
            sliderThumb = MenuArt.Still(new GUIStyle { fixedWidth = 20 }, "thumb", 0, Color.white);
        }

        // The style with lettering that fits the button: `largest` (its own size if left out), or smaller in a low or a narrow one.
        GUIStyle FitButton(GUIStyle style, string text, Rect r, int largest = 0)
        {
            menuContent.text = text;
            int size = Mathf.Min(largest > 0 ? largest : style.fontSize, Mathf.RoundToInt(r.height * 0.54f));
            float room = r.width - 32f, wide = style.CalcSize(menuContent).x * size / style.fontSize;
            if (wide > room) size = Mathf.Max(10, Mathf.FloorToInt(size * room / wide));
            if (size == style.fontSize) return style;
            if (!menuSizes.TryGetValue((style, size), out GUIStyle fitted))
                menuSizes[(style, size)] = fitted = new GUIStyle(style) { fontSize = size };
            return fitted;
        }

        bool MenuButton(Rect r, string text, MenuButtonKind kind = MenuButtonKind.Normal)
        {
            GUIStyle style = kind == MenuButtonKind.Primary ? buttonBig : kind == MenuButtonKind.Quiet ? quietButton : button;
            return GUI.enabled ? GUI.Button(r, text, FitButton(style, text, r)) : DisabledButton(r, text, style.fontSize);
        }

        // IMGUI would draw it as itself, half see-through. A button that can't be used is a bare plate that has lost its brass.
        bool DisabledButton(Rect r, string text, int largest)
        {
            GUI.Button(r, GUIContent.none, GUIStyle.none); // so that the controls after it keep their ids
            GUI.enabled = true;
            GUI.Label(r, text, FitButton(disabledButton, text, r, largest));
            GUI.enabled = false;
            return false;
        }

        // One of a row of options, of which one is chosen: party size, game mode, match length.
        // What can't be chosen looks like a disabled button; the chosen one keeps its brass, so it can still be told apart.
        bool MenuChoice(Rect r, string text, bool selected) => GUI.enabled || selected
            ? GUI.Button(r, text, FitButton(selected ? chosenButton : button, text, r))
            : DisabledButton(r, text, button.fontSize);

        // What text stands on: over the moving arena nothing is readable without it. At least 100 high.
        void MenuPanel(Rect r) => GUI.Label(r, GUIContent.none, panelStyle);

        // A mode's name or a page's title, lettered where there is lettering for it. `capital` is the height of the letters.
        void MenuTitle(float centre, float y, float capital, string text)
        {
            Texture2D lettering = MenuArt.Get("word_" + text.ToLowerInvariant());
            if (lettering == null)
            {
                GUI.Label(new Rect(centre - 700f, y, 1400f, capital * 1.2f), text, headline);
                return;
            }
            float scale = capital / 72f, high = 116f * scale, wide = high * lettering.width / lettering.height; // the letters are 72 of the picture's 116, 20 down
            GUI.DrawTexture(new Rect(centre - wide * 0.5f, y - 20f * scale, wide, high), lettering, ScaleMode.StretchToFill, true);
        }

        static Rect MenuBackButton => new Rect(30, 1010, 180, 50);

        // Title of a page behind the title or the home page, and the way back.
        void DrawMenuPageHeader(float w, string text, string line)
        {
            MenuArt.Draw(new Rect(w * 0.5f - 480, 14, 960, 214), "shade", 1f, 0.8f);
            MenuTitle(w * 0.5f, 42, 70, text);
            GUI.Label(new Rect(0, 133, w, 40), line, subtitle);
            MenuArt.Draw(new Rect(w * 0.5f - 280, 180, 560, 26), "rule");
            DrawMenuBack();
        }

        // One page back: from a mode to the home page, from there and from the settings to the title. Esc does the same.
        void DrawMenuBack()
        {
            Event e = Event.current;
            bool escape = e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape;
            if (escape) e.Use();
            if (!MenuButton(MenuBackButton, "BACK") && !escape) return;
            if (menuPage == MenuPage.Settings) GameVolume.Save();
            GoToPage(menuPage is MenuPage.Arena or MenuPage.Siege ? MenuPage.Home : MenuPage.Title);
        }

        void GoToPage(MenuPage page)
        {
            menuPage = page;
            notice = "";
            GUIUtility.keyboardControl = 0; // or what is typed on the next page would go to a field on this one
            nameWanted = page is MenuPage.Arena or MenuPage.Siege && string.IsNullOrEmpty(playerName); // on the Siege page it waits until the field is shown
        }

        // Player name and server address, each with its caption; `width` wide and 176 high. Everything online needs both.
        const float OnlineFieldsHeight = 176f;
        const string NameField = "menu name", AddressField = "menu address";
        const string NameNotice = "Enter a player name first.", AddressNotice = "Enter the server's address.";
        bool nameWanted, addressWanted; // put the cursor there

        // Asked for a session without the one or the other: which it was is marked until something is typed.
        bool NameMissing => notice == NameNotice && string.IsNullOrWhiteSpace(playerName);
        bool AddressMissing => notice == AddressNotice && string.IsNullOrWhiteSpace(joinAddress);
        static bool WritingInField => GUI.GetNameOfFocusedControl() is NameField or AddressField;

        // Enter pressed in one of the two. Asked before they are drawn, because they would take the key.
        static bool EnterInField()
        {
            Event e = Event.current;
            if (e.type != EventType.KeyDown || (e.keyCode != KeyCode.Return && e.keyCode != KeyCode.KeypadEnter) || !WritingInField) return false;
            e.Use();
            return true;
        }

        // After asking for a session: the cursor goes to what was missing.
        void FocusMissingField()
        {
            nameWanted = NameMissing;
            addressWanted = AddressMissing;
        }

        void DrawOnlineFields(float x, float y, float width)
        {
            playerName = OnlineField(new Rect(x, y, width, 84), "PLAYER NAME", NameField, "Enter a name", playerName, MaxNameLength, NameMissing, ref nameWanted);
            joinAddress = OnlineField(new Rect(x, y + 92, width, 84), "SERVER ADDRESS", AddressField, "Enter an address", joinAddress, 64, AddressMissing, ref addressWanted);
            if ((notice == NameNotice && !NameMissing) || (notice == AddressNotice && !AddressMissing)) notice = "";
        }

        string OnlineField(Rect r, string caption, string control, string empty, string value, int longest, bool missing, ref bool wanted)
        {
            var box = new Rect(r.x, r.y + 34, r.width, 50);
            GUI.Label(new Rect(r.x, r.y, r.width, 32), missing ? caption + "  ·  REQUIRED" : caption, missing ? warningStyle : labelCentered);
            GUI.SetNextControlName(control);
            value = GUI.TextField(box, value, longest, missing ? fieldMissing : field);
            if (string.IsNullOrEmpty(value)) SiegeLabel(box, empty, 22, new Color(0.6f, 0.56f, 0.5f), TextAnchor.MiddleCenter, false);
            if (wanted && Event.current.type == EventType.Repaint)
            {
                GUI.FocusControl(control);
                wanted = false;
            }
            return value;
        }

        // Why the last session ended, or why one couldn't start. Between a page's panel and the keys along the bottom.
        void DrawNotice(float w)
        {
            if (string.IsNullOrEmpty(notice)) return;
            menuContent.text = notice;
            const float top = 874f;
            float wide = Mathf.Min(w - 80f, 1240f), text = Mathf.Min(warningStyle.CalcSize(menuContent).x + 8f, wide - 60f);
            float high = warningStyle.CalcHeight(menuContent, text);
            GUI.Label(new Rect(w * 0.5f - text * 0.5f - 30f, top, text + 60f, high + 28f), GUIContent.none, fieldMissing);
            GUI.Label(new Rect(w * 0.5f - text * 0.5f, top + 14f, text, high), notice, warningStyle);
        }

        // A row of keys and what each does, along the bottom of a page.
        void DrawKeyHints(float w, params string[] keysAndMeanings)
        {
            const int size = 19;
            const float gap = 34f;
            float wide = -gap;
            for (int i = 0; i < keysAndMeanings.Length; i++) wide += SiegeWidth(keysAndMeanings[i], size) + (i % 2 == 0 ? 34f : gap);
            float x = w * 0.5f - wide * 0.5f;
            MenuArt.Draw(new Rect(x - 90f, 1004f, wide + 180f, 62f), "shade", 1f, 0.8f);
            for (int i = 0; i < keysAndMeanings.Length; i += 2)
            {
                float key = SiegeWidth(keysAndMeanings[i], size) + 24f;
                GUI.Label(new Rect(x, 1019f, key, 32f), GUIContent.none, keyStyle);
                SiegeLabel(new Rect(x, 1019f, key, 32f), keysAndMeanings[i], size, Parchment);
                x += key + 10f;
                float meaning = SiegeWidth(keysAndMeanings[i + 1], size);
                SiegeLabel(new Rect(x, 1019f, meaning + 4f, 32f), keysAndMeanings[i + 1], size, SiegeText, TextAnchor.MiddleLeft, false);
                x += meaning + gap;
            }
        }

        // --- Pages ---------------------------------------------------------------------------------------------------------

        void DrawMainMenu(float w, float h)
        {
            DrawBackdrop(w, h, siegeScreen != SiegeScreen.None ? LobbyDim : MenuDim);
            if (siegeScreen != SiegeScreen.None)
            {
                DrawSiegeScreen(w, h);
                return;
            }
            if (library.IsOpen)
            {
                library.Draw(w, h); // covers the page it was opened from, and takes Esc
                return;
            }

            switch (menuPage)
            {
                case MenuPage.Arena: DrawArenaPage(w, h); break;
                case MenuPage.Siege: DrawSiegePage(w, h); break;
                case MenuPage.Home: DrawHomePage(w, h); break;
                case MenuPage.Settings: DrawSettingsPage(w); break;
                default: DrawTitlePage(w); break;
            }
            DrawNotice(w);
        }

        // What the game opens on.
        void DrawTitlePage(float w)
        {
            const float wide = 1240f, high = wide * 214f / 980f, middle = 300f;
            MenuArt.Draw(new Rect(w * 0.5f - wide * 0.62f, middle - high * 0.75f, wide * 1.24f, high * 1.5f), "shade", 1f, 0.7f);
            MenuArt.Draw(new Rect(w * 0.5f - wide * 0.5f, middle - high * 0.5f, wide, high), "logo");

            if (MenuButton(TitleButton(w, 0), "PLAY", MenuButtonKind.Primary)) GoToPage(MenuPage.Home);
            if (MenuButton(TitleButton(w, 1), "SETTINGS")) GoToPage(MenuPage.Settings);
            if (MenuButton(TitleButton(w, 2), "QUIT")) QuitGame();
        }

        // Play, settings and quit, from the top down.
        static Rect TitleButton(float w, int index) => new Rect(w * 0.5f - 210f, 520f + index * 112f, 420f, 88f);

        void DrawSettingsPage(float w)
        {
            DrawMenuPageHeader(w, "SETTINGS", "SOUND AND DISPLAY");
            const float wide = 600f;
            float x = w * 0.5f - wide * 0.5f;
            MenuPanel(new Rect(x - 60f, 270f, wide + 120f, 470f));

            DrawVolume(x, 310f, wide);
            bool full = Screen.fullScreen;
            if (DrawSwitch(x, SettingRow(0), wide, "DISPLAY", "FULLSCREEN", "WINDOWED", full) != full) DisplaySettings.SetFullScreen(!full);
            bool sync = DisplaySettings.VSync;
            if (DrawSwitch(x, SettingRow(1), wide, "V-SYNC", "ON", "OFF", sync) != sync) DisplaySettings.VSync = !sync;

            DrawKeyHints(w, "ESC", "Back");
        }

        static float SettingRow(int index) => 420f + index * 146f;

        // A setting with two answers side by side under its caption, `width` wide and 114 high. Returns the one that is chosen now.
        bool DrawSwitch(float x, float y, float width, string caption, string yes, string no, bool value)
        {
            SiegeLabel(new Rect(x, y, width, 34f), caption, 24, Color.white, TextAnchor.MiddleLeft);
            if (MenuChoice(SwitchHalf(x, y, width, 0), yes, value)) value = true;
            if (MenuChoice(SwitchHalf(x, y, width, 1), no, !value)) value = false;
            return value;
        }

        static Rect SwitchHalf(float x, float y, float width, int index) =>
            new Rect(x + index * (width * 0.5f + 8f), y + 44f, width * 0.5f - 8f, 70f);

        void DrawHomePage(float w, float h)
        {
            // The logo is as large as the account's corner leaves room for, about the same middle line.
            float wide = Mathf.Min(980f, 2f * (w * 0.5f - 430f) - 30f), high = wide * 214f / 980f;
            MenuArt.Draw(new Rect(w * 0.5f - wide * 0.62f, 140f - high * 0.75f, wide * 1.24f, high * 1.5f), "shade", 1f, 0.7f);
            MenuArt.Draw(new Rect(w * 0.5f - wide * 0.5f, 140f - high * 0.5f, wide, high), "logo");
            DrawAccountBadge(w);
            DrawPassivesMenuButton(w);

            if (DrawModeCard(ModeCard(w, 1), "ARENA", $"2 - {MaxSeats} PLAYERS", "Teams or free for all, best of 3 or 5 rounds")) GoToPage(MenuPage.Arena);
            if (DrawModeCard(ModeCard(w, 0), "SIEGE", $"1 - {SiegeTuning.MaxPlayers} PLAYERS", $"Solo or co-op, defend a shrine through {SiegeTuning.WaveCount} waves")) GoToPage(MenuPage.Siege);

            DrawMenuBack();
            DrawKeyHints(w, "WASD", "Move", "MOUSE", "Aim", "LMB", "Attack", "ESC", "Match menu");
        }

        // Where the two modes stand on the home page: Siege on the left, the arena on the right.
        static Rect ModeCard(float w, int index) => new Rect(w * 0.5f + (index == 0 ? -642f : 22f), 284f, 620f, 540f);

        // A mode as one large button: its picture and lettering, how many can play and what it is. Under the pointer it lights up
        // and comes forward; held down it sinks back.
        bool DrawModeCard(Rect r, string modeName, string players, string line)
        {
            bool hover = GUI.enabled && r.Contains(Event.current.mousePosition), held = hover && GUIUtility.hotControl != 0;
            float grow = hover && !held ? 6f : 0f;
            var card = new Rect(r.x - grow, r.y - grow, r.width + grow * 2f, r.height + grow * 2f);
            MenuArt.Draw(new Rect(card.x + 8f, card.y + 8f, card.width - 16f, card.height - 16f), "mode_" + modeName.ToLowerInvariant(), held ? 0.6f : hover ? 1.08f : 0.78f);
            bool chosen = GUI.Button(r, GUIContent.none, GUIStyle.none);
            if (Event.current.type == EventType.Repaint) cardStyle.Draw(card, hover, held, false, false);

            float middle = card.center.x, down = held ? 3f : 0f;
            MenuTitle(middle, card.y + 366f + down, 58f, modeName);
            SiegeLabel(new Rect(card.x, card.y + 442f + down, card.width, 32f), players, 26, hover ? Color.white : Gold);
            SiegeLabel(new Rect(card.x, card.y + 478f + down, card.width, 30f), line, 21, SiegeText, TextAnchor.MiddleCenter, false);
            return chosen;
        }

        void DrawArenaPage(float w, float h)
        {
            DrawMenuPageHeader(w, "ARENA", $"2 - {MaxSeats} PLAYERS  ·  TEAMS OR FREE FOR ALL");
            bool enter = EnterInField();

            float cx = w * 0.5f;
            var panel = new Rect(cx - 420, 238, 840, 626);
            MenuPanel(panel);
            DrawOnlineFields(cx - 270, panel.y + 34, 540);
            MenuArt.Draw(new Rect(cx - 280, panel.y + 228, 560, 26), "rule", 0.8f);

            const float column = 350f;
            bool host = MenuButton(HostButton(w), "HOST GAME", MenuButtonKind.Primary) || enter;
            SiegeLabel(new Rect(cx - 20 - column, panel.y + 372, column, 90), "Opens the lobby on this server. You choose the game mode and the match length.", 21, SiegeText, TextAnchor.UpperCenter, false, true);
            bool join = MenuButton(JoinButton(w), "JOIN GAME");
            SiegeLabel(new Rect(cx + 20, panel.y + 372, column, 90), "Enters the lobby that is already open on this server.", 21, SiegeText, TextAnchor.UpperCenter, false, true);
            SiegeLabel(new Rect(panel.x, panel.y + 466, panel.width, 30), "The last side standing wins a round.", 19, SiegeMuted, TextAnchor.MiddleCenter, false);
            DrawTalentsEntry(w, panel);
            DrawKeyHints(w, "ENTER", "Host game", "ESC", "Back");

            if (host) HostGame(GameMode.FreeForAll);
            else if (join) JoinGame();
            if (host || join) FocusMissingField();
        }

        static Rect HostButton(float w) => new Rect(w * 0.5f - 370, 510, 350, 88);
        static Rect JoinButton(float w) => new Rect(w * 0.5f + 20, 510, 350, 88);
        static Rect TalentsButton(float w) => new Rect(w * 0.5f + 90, 772, 280, 64);

        // The way to every champion's talent tree and the player's presets for it. It needs neither a name nor a server, so it
        // stands apart, along the bottom of the page's panel.
        void DrawTalentsEntry(float w, Rect panel)
        {
            Rect button = TalentsButton(w);
            float x = w * 0.5f - 370f, wide = button.x - 20f - x;
            Rect(new Rect(x, panel.yMax - 112f, 740f, 2f), DarkGold);
            SiegeLabel(new Rect(x, button.y - 2f, wide, 34f), "TALENT PRESETS", 24, Gold, TextAnchor.MiddleLeft);
            SiegeLabel(new Rect(x, button.y + 32f, wide, 30f), $"Builds to load in a match  ·  {PresetCount()}", 20, SiegeText, TextAnchor.MiddleLeft, false);
            if (MenuButton(button, "TALENTS")) library.Open(CharacterSelectView.KeyOf(CharacterSelectView.Roster[Mathf.Clamp(myCharacter, 0, CharacterSelectView.Roster.Length - 1)]));
        }

        static string PresetCount()
        {
            int saved = 0;
            foreach (CharacterSelectView.CharacterInfo info in CharacterSelectView.Roster) saved += TalentPresets.For(CharacterSelectView.KeyOf(info)).Count;
            return saved == 0 ? "none saved yet" : $"{saved} saved";
        }

        void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        void DrawConnecting(float w, float h)
        {
            DrawBackdrop(w, h, LobbyDim);
            MenuPanel(new Rect(w * 0.5f - 420, h * 0.40f - 40, 840, 320));
            GUI.Label(new Rect(0, h * 0.40f, w, 80), "CONNECTING...", headline);
            GUI.Label(new Rect(0, h * 0.40f + 90, w, 40), joinAddress, labelCentered);
            if (MenuButton(new Rect(w * 0.5f - 160, h * 0.40f + 170, 320, 64), "CANCEL")) LeaveToMenu("");
        }
    }
}
