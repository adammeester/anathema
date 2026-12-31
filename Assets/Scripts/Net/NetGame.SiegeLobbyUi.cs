using System.Collections.Generic;
using System.Globalization;
using Anathema.Siege;
using UnityEngine;

namespace Anathema.Net
{
    // Setting up a Siege run: the menu page where the number of players is chosen, and the party in the lobby. The rules
    // behind both are in NetGame.SiegeParty.cs.
    public partial class NetGame
    {
        GameMode hostMode; // what the lobby this player is about to host should open on

        // The page is set to entering someone else's lobby. Static like menuPage: whoever is turned away can try again at once.
        static bool siegeJoining;

        void ChooseSiegeParty(int size)
        {
            siegeJoining = false;
            SiegeProfile.PartySize = size;
            notice = ""; // it was about what was chosen before
        }

        // --- The page on the main menu ------------------------------------------------------------------------------------

        void DrawSiegePage(float w, float h)
        {
            DrawMenuPageHeader(w, "SIEGE", $"1 - {SiegeTuning.MaxPlayers} PLAYERS  ·  DEFEND THE SHRINE");
            DrawAccountBadge(w);
            DrawPassivesMenuButton(w);

            var panel = new Rect(w * 0.5f - 460f, 218f, 920f, 646f);
            MenuPanel(panel);
            int size = siegeJoining ? 0 : SiegeProfile.PartySize; // 0: whatever the lobby being joined is set to
            bool enter = size != 1 && EnterInField();

            // Joining stands beside the sizes, not behind one of them: a player who was invited has no size to choose.
            float x = panel.x + 30f, inner = panel.width - 60f, y = panel.y + 50f, sizes = SiegePartySizes;
            SiegeLabel(new Rect(x, panel.y + 14f, sizes, 30f), "START A RUN   ·   NUMBER OF PLAYERS", 20, SiegeMuted);
            for (int n = 1; n <= SiegeTuning.MaxPlayers; n++)
                if (MenuChoice(SiegePartyOption(w, n), n == 1 ? "SOLO" : n.ToString(), size == n)) ChooseSiegeParty(n);
            Rect(new Rect(x + sizes + 19f, panel.y + 20f, 2f, 98f), DarkGold);
            SiegeLabel(new Rect(x + inner - SiegeJoinWide, panel.y + 14f, SiegeJoinWide, 30f), "ENTER A LOBBY", 20, SiegeMuted);
            if (MenuChoice(SiegePartyOption(w, 0), "JOIN", size == 0))
            {
                siegeJoining = true;
                notice = "";
            }

            SiegeParagraph(new Rect(x + 10f, y + 68f, inner - 20f, 60f), PartyText(size), 21, 16, SiegeText, TextAnchor.MiddleCenter);
            // Whoever joins has nothing to set: the leader of that lobby does.
            if (size == 0) MenuArt.Draw(new Rect(panel.center.x - 280f, y + 160f, 560f, 26f), "rule", 0.8f);
            else DrawSiegePageSettings(w);

            // The same place for the button whatever is chosen, with what it needs above it.
            float bw = SiegeStartButton(w).width;
            float bx = SiegeStartButton(w).x, top = y + 220f;
            if (size == 1) DrawRunFacts(new Rect(x + 10f, top, inner - 20f, OnlineFieldsHeight));
            else DrawOnlineFields(bx, top, bw);

            bool go = MenuButton(SiegeStartButton(w), size == 1 ? "PLAY SOLO" : size == 0 ? "JOIN LOBBY" : "HOST LOBBY", MenuButtonKind.Primary) || enter;
            if (size == 1) DrawKeyHints(w, "ESC", "Back");
            else DrawKeyHints(w, "ENTER", size == 0 ? "Join lobby" : "Host lobby", "ESC", "Back");

            Rect(new Rect(x, panel.yMax - 66f, inner, 2f), DarkGold);
            string record = SiegeProfile.BestWave > 0 || SiegeProfile.Victories > 0
                ? $"Best wave {SiegeProfile.BestWave}   ·   {(SiegeProfile.Victories == 1 ? "1 victory" : SiegeProfile.Victories + " victories")}"
                : "No runs recorded yet";
            SiegeLabel(new Rect(x, panel.yMax - 56f, inner - 200f, 44f), record, 21, SiegeMuted, TextAnchor.MiddleLeft, false);
            if (MenuButton(new Rect(x + inner - 180f, panel.yMax - 56f, 180f, 44f), "UNLOCKS", MenuButtonKind.Quiet)) siegeScreen = SiegeScreen.Record;

            if (!go) return;
            if (size == 1) StartSolo();
            else if (size == 0) JoinGame();
            else HostGame(GameMode.Siege);
            FocusMissingField();
        }

        const float SiegeJoinWide = 210f, SiegePartySizes = 860f - SiegeJoinWide - 40f; // the sizes' width together

        // Party sizes from 1 on, and for 0 the way into someone else's lobby.
        static Rect SiegePartyOption(float w, int size)
        {
            const float gap = 14f, each = (SiegePartySizes - gap * (SiegeTuning.MaxPlayers - 1)) / SiegeTuning.MaxPlayers;
            float x = w * 0.5f - 430f;
            return size == 0 ? new Rect(x + 860f - SiegeJoinWide, 268f, SiegeJoinWide, 64f) : new Rect(x + (size - 1) * (each + gap), 268f, each, 64f);
        }

        static Rect SiegeStartButton(float w) => new Rect(w * 0.5f - 240f, 688f, 480f, 84f);

        static string PartyText(int size)
        {
            if (size == 0) return "Enter the lobby that is already open on this server.\nIts leader decides the mode, the number of players and the game settings.";
            if (size == 1) return "You defend the shrine alone, on this machine.\nNo player name, server or connection is needed.";
            string Times(float scale) => scale.ToString("0.#", CultureInfo.InvariantCulture);
            return $"Opens a lobby for {size} players. The run starts when {(size == 2 ? "both" : $"all {size}")} are in it and ready.\n" +
                $"{Times(SiegeTuning.CountScale(size))} times as many enemies as solo, and bosses and elites with {Times(SiegeTuning.BossHealthScale(size))} times the health.";
        }

        void DrawRunFacts(Rect r)
        {
            string[] facts =
            {
                $"Waves grow stronger until you win or lose. Every {SiegeTuning.BossEvery}th brings a boss.",
                SiegeProfile.Lanes == 1
                    ? $"Destroying the gate closes the lane, makes enemies {Percent(SiegeGateTuning.EnemyGrowth)}% stronger and brings the final bosses, always at full strength. Only beating them wins the run."
                    : $"Destroying a gate closes its lane but makes enemies {Percent(SiegeGateTuning.EnemyGrowth)}% stronger. Once every lane is closed the final bosses come, always at full strength. Only beating them wins the run.",
                "Kills give experience and gold. The merchant on the map sells equipment.",
                $"If you fall, you return after {SiegeTuning.RespawnSeconds:0} seconds. The run is lost when the shrine's health reaches 0."
            };
            float row = r.height / facts.Length;
            for (int i = 0; i < facts.Length; i++)
                SiegeParagraph(new Rect(r.x, r.y + i * row, r.width, row), facts[i], 21, 16, SiegeMuted, TextAnchor.MiddleCenter);
        }

        // --- The party in champion select -----------------------------------------------------------------------------------

        // Is there room for the party between the side panels? Only from 16:9 on.
        static bool PartyStripFits(float w) => w >= 1866f;

        // Who is here, in the strip between the side panels that ends at `end`. On a narrow screen (4:3 leaves it 134 wide) the
        // players stand in a row under the panels instead, in every mode. Returns false if the ordinary chips are to be drawn.
        bool DrawLobbyParty(float w, float end)
        {
            if (solo) return true;
            const float left = 620f;
            bool wide = PartyStripFits(w);
            int players = UsedSeats(), places = SiegeMode ? Mathf.Max(partySize, players) : players;
            bool fits = SiegeMode && players <= SiegeTuning.MaxPlayers;
            if (wide && !fits) return false;

            if (wide)
            {
                // Three rows are as high as the party size beside them; a larger party's strip grows upwards, over the model's feet.
                float high = 13f + 25f * Mathf.Max(3, places);
                var strip = new Rect(left, 948f - high, end - left, high);
                Frame(strip, Panel, DarkGold);
                DrawPartySize(new Rect(strip.x + 14f, strip.center.y - 36f, 198f, 72f), players);
                float x = strip.x + 222f;
                for (int i = 0; i < places; i++) DrawPlace(new Rect(x, strip.y + 7f + i * 25f, strip.xMax - 8f - x, 24f), SeatAt(i));
                return true;
            }

            // Up to what is kept for the mode and its settings on the right (w - 700).
            const float gap = 8f;
            float each = (w - 708f - 30f - gap * (Mathf.Max(3, places) - 1)) / Mathf.Max(3, places);
            for (int i = 0; i < places; i++) DrawPlace(new Rect(30f + i * (each + gap), 913f, each, 38f), SeatAt(i));
            if (fits) // where Teams has its team buttons
            {
                Frame(new Rect(240f, 956f, 254f, 80f), Panel, DarkGold);
                DrawPartySize(new Rect(250f, 961f, 234f, 72f), players);
            }
            return true;
        }

        // The seat of the i-th player present, or -1: a place nobody has taken yet.
        int SeatAt(int i)
        {
            for (int s = 0; s < seats.Length; s++)
                if (seats[s].used && i-- == 0) return s;
            return -1;
        }

        // Caption and choice, 72 high. Only the leader can change it, and nobody is put out by it: sizes below the players
        // present can't be chosen.
        void DrawPartySize(Rect r, int players)
        {
            SiegeLabel(new Rect(r.x, r.y - 2f, r.width, 22f), "PARTY SIZE", 16, Gold);
            if (!IAmLeader)
            {
                SiegeLabel(new Rect(r.x, r.y + 18f, r.width, 34f), partySize.ToString(), 30, Color.white);
                SiegeLabel(new Rect(r.x, r.y + 50f, r.width, 20f), "set by the leader", 15, SiegeMuted, TextAnchor.MiddleCenter, false);
                return;
            }
            // The slim plates of the difficulty beside it: on the usual ones the rivets leave no room for a number.
            const float gap = 6f;
            float each = (r.width - gap * (SiegeTuning.MaxPlayers - 1)) / SiegeTuning.MaxPlayers;
            for (int n = 1; n <= SiegeTuning.MaxPlayers; n++)
            {
                var plate = new Rect(r.x + (n - 1) * (each + gap), r.y + 26f, each, 40f);
                bool open = n >= players, chosen = partySize == n;
                if (GUI.Button(plate, GUIContent.none, chosen ? quietChosen : open ? quietButton : quietLocked) && open) SetPartySize(n);
                SiegeLabel(plate, n.ToString(), 22, chosen ? PlateInk : open ? Gold : new Color(0.47f, 0.44f, 0.4f));
            }
        }

        // One player: name, champion, and whether they are ready. On one line if there is room, else on two.
        void DrawPlace(Rect r, int seat)
        {
            if (seat < 0)
            {
                Frame(r, new Color(0.03f, 0.035f, 0.05f, 0.95f), new Color(0.25f, 0.24f, 0.22f), 2f);
                SiegeLabel(r, "Open place", 15, SiegeMuted, TextAnchor.MiddleCenter, false);
                return;
            }

            Seat s = seats[seat];
            Color tint = mode == GameMode.Teams ? (s.team == 0 ? TeamAColor : TeamBColor) : s.ready ? Gold : DarkGold;
            Frame(r, new Color(0.05f, 0.06f, 0.09f, 0.95f), tint, 2f);
            string who = SeatName(seat), champion = CharacterNames[Mathf.Clamp(s.character, 0, CharacterNames.Length - 1)];
            string state = s.ready ? "READY" : "choosing";
            Color stateColor = s.ready ? SiegeGreen : SiegeMuted;
            const float pad = 10f;
            float inner = r.width - pad * 2f;
            if (r.height < 34f)
            {
                float name = inner * 0.38f, last = 74f;
                DrawFitted(new Rect(r.x + pad, r.y, name, r.height), who, 16, Color.white, true);
                DrawFitted(new Rect(r.x + pad + name, r.y, inner - name - last, r.height), champion, 15, SiegeText, false);
                SiegeLabel(new Rect(r.xMax - pad - last, r.y, last, r.height), state, 15, stateColor, TextAnchor.MiddleRight, s.ready);
                return;
            }
            bool roomy = inner >= 180f; // six players on a narrow screen leave only the border to say who is ready
            float right = roomy ? 74f : 0f;
            DrawFitted(new Rect(r.x + pad, r.y + 1f, inner - right, 21f), who, 16, roomy || !s.ready ? Color.white : SiegeGreen, true);
            DrawFitted(new Rect(r.x + pad, r.y + 19f, inner - right, 19f), champion, 13, SiegeMuted, false);
            if (roomy) SiegeLabel(new Rect(r.xMax - pad - right, r.y, right, r.height), state, 15, stateColor, TextAnchor.MiddleRight, s.ready);
        }

        // One line, made smaller if it has to be.
        void DrawFitted(Rect r, string text, int size, Color color, bool bold)
        {
            siegeContent.text = text;
            while (size > 10 && SiegeStyle(size, TextAnchor.MiddleLeft, bold, false).CalcSize(siegeContent).x > r.width) size--;
            SiegeLabel(r, text, size, color, TextAnchor.MiddleLeft, bold);
        }

        // What the run is waiting for, under the READY button.
        string SiegeLobbyStatus(int mine, int players)
        {
            if (CanStart()) return "Everyone is ready: starting...";
            int missing = partySize - players;
            if (missing > 0)
                return $"Waiting for {Plural(missing, "more player")} to join" +
                    (IAmLeader && players > 0 ? $". To start without them, set the party size to {players}" : "");

            var waiting = new List<string>();
            for (int i = 0; i < seats.Length; i++)
                if (seats[i].used && !seats[i].ready) waiting.Add(i == mine ? "you" : SeatName(i));
            if (waiting.Count == 1 && waiting[0] == "you") return "Ready up to start the run";
            string last = waiting[waiting.Count - 1];
            waiting.RemoveAt(waiting.Count - 1);
            return $"Waiting for {(waiting.Count > 0 ? string.Join(", ", waiting) + " and " : "")}{last} to ready up";
        }
    }
}
