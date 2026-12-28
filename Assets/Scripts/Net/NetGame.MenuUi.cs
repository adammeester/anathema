using UnityEngine;

namespace Anathema.Net
{
    // The menus in front of a session: the home page, where a mode is chosen, and the arena page behind it. The Siege page is
    // in NetGame.SiegeLobbyUi.cs. The look every menu button shares is here too.
    public partial class NetGame
    {
        enum MenuPage { Home, Arena, Siege }

        // Static, because leaving a session makes a new NetGame: the player comes back to the page they set out from.
        static MenuPage menuPage = MenuPage.Home;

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

        // Called once the basic styles exist (see BuildStyles).
        void BuildMenuStyles() { }

        bool MenuButton(Rect r, string text, MenuButtonKind kind = MenuButtonKind.Normal) =>
            GUI.Button(r, text, kind == MenuButtonKind.Primary ? buttonBig : kind == MenuButtonKind.Quiet ? SiegeSmallButton : button);

        // One of a row of options, of which one is chosen: party size, game mode, match length.
        bool MenuChoice(Rect r, string text, bool selected)
        {
            if (selected) Rect(new Rect(r.x - 4, r.y - 4, r.width + 8, r.height + 8), Gold);
            return GUI.Button(r, text, button);
        }

        // Title of a page behind the home page, and the way back. Esc goes back too.
        void DrawMenuPageHeader(float w, string text, string line)
        {
            GUI.Label(new Rect(0, 60, w, 80), text, headline);
            GUI.Label(new Rect(0, 140, w, 40), line, subtitle);
            Rect(new Rect(w * 0.5f - 260, 190, 520, 3), DarkGold);
            Event e = Event.current;
            bool escape = e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape;
            if (escape) e.Use();
            if (MenuButton(new Rect(30, 970, 200, 60), "BACK", MenuButtonKind.Normal) || escape) menuPage = MenuPage.Home;
        }

        // Player name and server address, each with its caption; `width` wide and 176 high. Everything online needs both.
        const float OnlineFieldsHeight = 176f;
        void DrawOnlineFields(float x, float y, float width)
        {
            GUI.Label(new Rect(x, y, width, 32), "PLAYER NAME", labelCentered);
            playerName = GUI.TextField(new Rect(x, y + 34, width, 50), playerName, MaxNameLength, field);
            if (string.IsNullOrEmpty(playerName))
                GUI.Label(new Rect(x, y + 34, width, 50), "enter a name", new GUIStyle(labelSmall) { alignment = TextAnchor.MiddleCenter, normal = { textColor = new Color(1f, 1f, 1f, 0.3f) } });
            GUI.Label(new Rect(x, y + 92, width, 32), "SERVER ADDRESS", labelCentered);
            joinAddress = GUI.TextField(new Rect(x, y + 126, width, 50), joinAddress, 64, field);
        }

        // Why the last session ended, or why one couldn't start.
        void DrawNotice(float w)
        {
            if (string.IsNullOrEmpty(notice)) return;
            var warn = new GUIStyle(labelCentered);
            warn.normal.textColor = new Color(1f, 0.55f, 0.4f);
            GUI.Label(new Rect(w * 0.5f - 480, 890, 960, 80), notice, warn);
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

            switch (menuPage)
            {
                case MenuPage.Arena: DrawArenaPage(w, h); break;
                case MenuPage.Siege: DrawSiegePage(w, h); break;
                default: DrawHomePage(w, h); break;
            }
            DrawNotice(w);
        }

        void DrawHomePage(float w, float h)
        {
            GUI.Label(new Rect(0, 60, w, 150), "ANATHEMA", title);
            GUI.Label(new Rect(0, 200, w, 40), "AN  ARENA  BRAWLER  FOR  1 - 6  PLAYERS", subtitle);
            DrawAccountBadge(w);
            DrawPassivesMenuButton(w);

            float bx = w * 0.5f - 230;
            if (MenuButton(new Rect(bx, 400, 460, 90), "ARENA", MenuButtonKind.Primary)) menuPage = MenuPage.Arena;
            if (MenuButton(new Rect(bx, 520, 460, 90), "SIEGE", MenuButtonKind.Primary)) menuPage = MenuPage.Siege;
            if (MenuButton(new Rect(bx, 700, 460, 62), "QUIT")) QuitGame();
        }

        void DrawArenaPage(float w, float h)
        {
            DrawMenuPageHeader(w, "ARENA", "2 - 6 PLAYERS  ·  FREE FOR ALL OR TEAMS");
            float bx = w * 0.5f - 230;
            DrawOnlineFields(bx, 330, 460);
            if (MenuButton(new Rect(bx, 560, 460, 74), "HOST GAME", MenuButtonKind.Primary)) HostGame(GameMode.FreeForAll);
            if (MenuButton(new Rect(bx, 650, 460, 74), "JOIN GAME", MenuButtonKind.Primary)) JoinGame();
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
            GUI.Label(new Rect(0, h * 0.40f, w, 80), "CONNECTING...", headline);
            GUI.Label(new Rect(0, h * 0.40f + 90, w, 40), joinAddress, labelCentered);
            if (MenuButton(new Rect(w * 0.5f - 160, h * 0.40f + 170, 320, 64), "CANCEL")) LeaveToMenu("");
        }
    }
}
