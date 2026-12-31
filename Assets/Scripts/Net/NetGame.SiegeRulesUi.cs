using Anathema.Siege;
using UnityEngine;

namespace Anathema.Net
{
    // The game settings of a Siege run in champion select: a button that says what they are, and the panel behind it where the
    // leader changes them and everyone else reads what they do. The rules behind it are in NetGame.SiegeRules.cs.
    public partial class NetGame
    {
        // Upper right corner, above the filters. It is the one place that is free alone and in a party, for the leader and for the
        // others: the bottom row is full, and on a narrow screen (4:3) so is the strip above it. There the line under the page's
        // title ends 10 before the button.
        static Rect SiegeSettingsButton(float w) => new Rect(w - 410f, 24f, 380f, 60f);

        static Rect SiegeSettingsPanel(float w) => new Rect(w * 0.5f - 410f, 254f, 820f, 572f);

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
            if (GUI.Button(r, GUIContent.none, quietButton)) siegeScreen = SiegeScreen.Settings;
            SiegeLabel(new Rect(r.x, r.y + 5f, r.width, 26f), "GAME SETTINGS", 19, Gold);
            string line = $"{Plural(SiegeRules.Lanes, "lane").ToUpperInvariant()}  ·  DUELS {(SiegeRules.Duels ? "ON" : "OFF")}" + (IAmLeader ? "" : "  ·  set by the leader");
            SiegeFitted(new Rect(r.x + 12f, r.y + 30f, r.width - 24f, 24f), line, 17, 12, Color.white, TextAnchor.MiddleCenter);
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

            DrawSetting(panel, 0, "LANES", SiegeRules.Lanes.ToString(),
                "How many lanes lead to the shrine. The number of enemies stays the same: on fewer lanes, more of them come through each gate.");
            DrawSetting(panel, 1, "DUELS", SiegeRules.Duels ? "ON" : "OFF",
                "Whether votes can offer a duel, the only way to get artefacts. The Survival and Gold Rush events are held either way.");
            if (IAmLeader)
            {
                for (int n = SiegeRules.MinLanes; n <= SiegeMap.MaxLanes; n++)
                    if (MenuChoice(SiegeSettingOption(w, 0, n - SiegeRules.MinLanes, SiegeMap.MaxLanes - SiegeRules.MinLanes + 1), n.ToString(), SiegeRules.Lanes == n)) SetSiegeLanes(n);
                if (MenuChoice(SiegeSettingOption(w, 1, 0, 2), "ON", SiegeRules.Duels)) SetSiegeDuels(true);
                if (MenuChoice(SiegeSettingOption(w, 1, 1, 2), "OFF", !SiegeRules.Duels)) SetSiegeDuels(false);
            }

            if (MenuButton(SiegeSettingsClose(w), "BACK TO CHAMPIONS")) siegeScreen = SiegeScreen.None;
        }

        // Its name and what it does, and for whoever can't change it the value, where the leader has the options.
        void DrawSetting(Rect panel, int row, string setting, string value, string does)
        {
            float x = panel.x + SettingInset, y = SettingRowY(panel, row), inner = panel.width - SettingInset * 2f;
            Rect(new Rect(x, y - 18f, inner, 2f), DarkGold);
            SiegeLabel(new Rect(x, y, inner - SettingOptions - 20f, SettingHigh), setting, 28, Gold, TextAnchor.MiddleLeft);
            if (!IAmLeader) SiegeLabel(new Rect(x + inner - SettingOptions, y, SettingOptions, SettingHigh), value, 32, Color.white, TextAnchor.MiddleRight);
            SiegeParagraph(new Rect(x, y + 68f, inner, 78f), does, 21, 16, SiegeText);
        }
    }
}
