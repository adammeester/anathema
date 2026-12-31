using Anathema.Siege;
using UnityEngine;

namespace Anathema.Net
{
    // The game settings of a Siege run, wherever one is set up: with their choices on the Siege page of the main menu, and in
    // champion select as a button that says what they are, with a panel behind it where the leader changes them and everyone else
    // reads what they do. The rules behind it are in NetGame.SiegeRules.cs.
    public partial class NetGame
    {
        // --- What they are, in words ----------------------------------------------------------------------------------------

        static bool SiegeSettingsChanged(int lanes, bool duels) => lanes != SiegeRules.DefaultLanes || duels != SiegeRules.DefaultDuels;

        static string SiegeSettingsLine(int lanes, bool duels) => $"{Plural(lanes, "lane").ToUpperInvariant()}  ·  DUELS {(duels ? "ON" : "OFF")}";

        // What a run set like this is like, on one line.
        static string SiegeSettingsEffect(int lanes, bool duels) =>
            (lanes == SiegeRules.DefaultLanes ? $"Enemies attack through {lanes} gates" : $"The same number of enemies attack through {Plural(lanes, "gate")}") +
            (duels ? "  ·  Votes can offer duels, the only way to get artefacts" : "  ·  No duels, so no artefacts");

        // --- The Siege page ---------------------------------------------------------------------------------------------------

        // Between the party size and the button that starts, with every choice in sight: nobody has to know that there are any.
        static Rect SiegePageSettings(float w) => new Rect(w * 0.5f - 430f, 402f, 860f, 80f);

        // Row 0 is lanes, 1 is duels, as on the panel; here they stand side by side.
        static Rect SiegePageSetting(float w, int row, int option)
        {
            Rect strip = SiegePageSettings(w);
            return row == 0 ? new Rect(strip.x + 330f + option * 74f, strip.y + 8f, 66f, 42f) : new Rect(strip.x + 662f + option * 94f, strip.y + 8f, 86f, 42f);
        }

        // This player's own choice, for the run or the lobby they are about to open. Champion select changes the same one.
        void DrawSiegePageSettings(float w)
        {
            Rect strip = SiegePageSettings(w);
            int lanes = SiegeProfile.Lanes;
            bool duels = SiegeProfile.Duels, changed = SiegeSettingsChanged(lanes, duels);
            Frame(strip, Panel, changed ? Gold : DarkGold, 2f);
            SiegeLabel(new Rect(strip.x + 16f, strip.y + 7f, 220f, 26f), "GAME SETTINGS", 21, Gold, TextAnchor.MiddleLeft);
            SiegeLabel(new Rect(strip.x + 16f, strip.y + 30f, 220f, 24f), changed ? "changed from the default" : "the default", 15, changed ? Warning : SiegeMuted, TextAnchor.MiddleLeft, false);

            Rect first = SiegePageSetting(w, 0, 0);
            SiegeLabel(new Rect(first.x - 90f, first.y, 80f, first.height), "LANES", 20, Gold, TextAnchor.MiddleRight);
            for (int n = SiegeRules.MinLanes; n <= SiegeMap.MaxLanes; n++)
                if (MenuChoice(SiegePageSetting(w, 0, n - SiegeRules.MinLanes), n.ToString(), lanes == n)) SiegeProfile.Lanes = n;

            first = SiegePageSetting(w, 1, 0);
            SiegeLabel(new Rect(first.x - 90f, first.y, 80f, first.height), "DUELS", 20, Gold, TextAnchor.MiddleRight);
            if (MenuChoice(first, "ON", duels)) SiegeProfile.Duels = true;
            if (MenuChoice(SiegePageSetting(w, 1, 1), "OFF", !duels)) SiegeProfile.Duels = false;

            SiegeFitted(new Rect(strip.x + 16f, strip.y + 50f, strip.width - 32f, 28f), SiegeSettingsEffect(lanes, duels), 17, 13, SiegeText, TextAnchor.MiddleCenter);
        }

        // --- Champion select --------------------------------------------------------------------------------------------------

        // Beside the button that starts, as wide as the way back leaves room for. Only a party on a narrow screen (16:10, 4:3) has
        // its places and its size there (DrawLobbyParty); then it is in the upper right corner, above the filters.
        Rect SiegeSettingsButton(float w)
        {
            if (!solo && !PartyStripFits(w)) return new Rect(w - 410f, 22f, 380f, 80f);
            float right = w * 0.5f - 234f, width = Mathf.Min(380f, right - 240f);
            return new Rect(right - width, 954f, width, 80f);
        }

        static Rect SiegeSettingsPanel(float w) => new Rect(w * 0.5f - 410f, 240f, 820f, 606f);

        const float SettingInset = 40f, SettingOptions = 384f, SettingHigh = 56f; // the options' width together, whether two or three

        static float SettingRowY(Rect panel, int row) => panel.y + 140f + row * 180f;

        static Rect SiegeSettingOption(float w, int row, int option, int count)
        {
            Rect panel = SiegeSettingsPanel(w);
            const float gap = 12f;
            float each = (SettingOptions - gap * (count - 1)) / count;
            return new Rect(panel.xMax - SettingInset - SettingOptions + option * (each + gap), SettingRowY(panel, row), each, SettingHigh);
        }

        static Rect SiegeSettingsClose(float w)
        {
            Rect panel = SiegeSettingsPanel(w);
            return new Rect(panel.center.x - 200f, panel.yMax - 78f, 400f, 56f);
        }

        void DrawSiegeSettingsButton(float w)
        {
            Rect r = SiegeSettingsButton(w);
            bool changed = SiegeSettingsChanged(SiegeRules.Lanes, SiegeRules.Duels);
            if (GUI.Button(r, GUIContent.none, button)) siegeScreen = SiegeScreen.Settings;
            string note = IAmLeader ? changed ? "changed from the default" : "the default" : changed ? "set by the leader, not the default" : "set by the leader";
            SiegeLabel(new Rect(r.x, r.y + 5f, r.width, 28f), "GAME SETTINGS", 20, Gold);
            SiegeFitted(new Rect(r.x + 14f, r.y + 27f, r.width - 28f, 28f), SiegeSettingsLine(SiegeRules.Lanes, SiegeRules.Duels), 19, 12, Color.white, TextAnchor.MiddleCenter);
            SiegeFitted(new Rect(r.x + 14f, r.y + 49f, r.width - 28f, 24f), note, 15, 11, changed ? Warning : SiegeMuted, TextAnchor.MiddleCenter);
        }

        // In place of the page, like the passives, so nothing under it can be clicked. The run may still begin while a player who is
        // ready has it open.
        void DrawSiegeSettings(float w)
        {
            Rect panel = SiegeSettingsPanel(w);
            MenuPanel(panel);
            SiegeLabel(new Rect(panel.x, panel.y + 20f, panel.width, 52f), "GAME SETTINGS", 42, Gold);
            string who = solo ? "They hold for the whole run and are kept for your next one"
                : IAmLeader ? "They hold for the whole run. A change un-readies every player" : "Set by the leader. They hold for the whole run";
            SiegeLabel(new Rect(panel.x + SettingInset, panel.y + 76f, panel.width - SettingInset * 2f, 28f), who, 20, SiegeMuted, TextAnchor.MiddleCenter, false);

            DrawSetting(panel, 0, "LANES", SiegeRules.Lanes.ToString(), SiegeRules.DefaultLanes.ToString(),
                "How many lanes lead to the shrine. The number of enemies stays the same: on fewer lanes, more of them come through each gate.");
            DrawSetting(panel, 1, "DUELS", SiegeRules.Duels ? "ON" : "OFF", SiegeRules.DefaultDuels ? "on" : "off",
                "Whether votes can offer a duel, the only way to get artefacts. The Survival and Gold Rush events are held either way.");
            if (IAmLeader)
            {
                for (int n = SiegeRules.MinLanes; n <= SiegeMap.MaxLanes; n++)
                    if (MenuChoice(SiegeSettingOption(w, 0, n - SiegeRules.MinLanes, SiegeMap.MaxLanes - SiegeRules.MinLanes + 1), n.ToString(), SiegeRules.Lanes == n)) SetSiegeLanes(n);
                if (MenuChoice(SiegeSettingOption(w, 1, 0, 2), "ON", SiegeRules.Duels)) SetSiegeDuels(true);
                if (MenuChoice(SiegeSettingOption(w, 1, 1, 2), "OFF", !SiegeRules.Duels)) SetSiegeDuels(false);
            }

            // The rest of what the leader sets, so that all of it can be read here. Both are chosen on the page itself.
            string rest = solo ? $"Also set for this run: difficulty {SiegeDifficulty.Name(siegeTier)}" : $"Also set for this run: a party of {partySize}, difficulty {SiegeDifficulty.Name(siegeTier)}";
            SiegeLabel(new Rect(panel.x + SettingInset, panel.yMax - 116f, panel.width - SettingInset * 2f, 28f), rest, 19, SiegeMuted, TextAnchor.MiddleCenter, false);

            if (MenuButton(SiegeSettingsClose(w), "BACK TO CHAMPIONS")) siegeScreen = SiegeScreen.None;
        }

        // Its name and what it does, and for whoever can't change it the value, where the leader has the options.
        void DrawSetting(Rect panel, int row, string setting, string value, string usual, string does)
        {
            float x = panel.x + SettingInset, y = SettingRowY(panel, row), inner = panel.width - SettingInset * 2f;
            Rect(new Rect(x, y - 18f, inner, 2f), DarkGold);
            SiegeLabel(new Rect(x, y, 130f, SettingHigh), setting, 28, Gold, TextAnchor.MiddleLeft);
            SiegeLabel(new Rect(x + 130f, y, inner - SettingOptions - 150f, SettingHigh), "default: " + usual, 19, SiegeMuted, TextAnchor.MiddleLeft, false);
            if (!IAmLeader) SiegeLabel(new Rect(x + inner - SettingOptions, y, SettingOptions, SettingHigh), value, 32, Color.white, TextAnchor.MiddleRight);
            SiegeParagraph(new Rect(x, y + 68f, inner, 78f), does, 21, 16, SiegeText);
        }
    }
}
