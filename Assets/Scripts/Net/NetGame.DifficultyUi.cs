using Anathema.Siege;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace Anathema.Net
{
    // How hard a Siege run is: choosing the tier in the lobby, showing it during a run, and the choice to play on after the
    // last wave.
    public partial class NetGame
    {
        // --- The tier (server) ------------------------------------------------------------------------------------------------

        int siegeTier;      // set by the leader in the lobby, and kept for a retry
        ulong tierChosenBy; // server: the leader who set it

        void SetTier(int value)
        {
            if (manager.IsServer)
            {
                ServerSetTier(value, SiegeProfile.OpenTier, manager.LocalClientId);
                return;
            }
            if (!IAmLeader) return;
            using var writer = new FastBufferWriter(8, Allocator.Temp);
            writer.WriteValueSafe(value);
            writer.WriteValueSafe(SiegeProfile.OpenTier);
            manager.CustomMessagingManager.SendNamedMessage("tier", NetworkManager.ServerClientId, writer);
        }

        void OnTierMessage(ulong sender, FastBufferReader reader)
        {
            if (!manager.IsServer) return;
            reader.ReadValueSafe(out int value);
            reader.ReadValueSafe(out int open);
            if (SenderIsLeader(sender)) ServerSetTier(value, open, sender);
        }

        // `open`: the highest tier the leader may choose. Progress is saved on each player's own machine, so for a leader who
        // isn't the host this is their word.
        void ServerSetTier(int value, int open, ulong leader)
        {
            if (!manager.IsServer || phase != Phase.Lobby || !SiegeMode || value == siegeTier) return;
            if (value < 0 || value > Mathf.Min(open, SiegeDifficulty.Highest)) return;
            siegeTier = value;
            tierChosenBy = leader;
            ServerUnreadyAll(); // as with every other rule: nobody starts a run they didn't agree to
            BroadcastLobby();
        }

        // Whoever takes over from a leader may not have opened the tier that one chose. Not asked during a run: a retry is the
        // same run again for the same players.
        void ServerCheckTier()
        {
            if (siegeTier == 0 || SenderIsLeader(tierChosenBy)) return;
            siegeTier = 0;
            ServerUnreadyAll();
        }

        void ServerUnreadyAll()
        {
            for (int i = 0; i < seats.Length; i++) seats[i].ready = false;
            myReady = false;
        }

        // --- The lobby --------------------------------------------------------------------------------------------------------

        // Champion select during Siege, lower right, in place of the match length: Rect(w - 700, 914, 670, 110), except that a
        // co-op leader's game mode buttons take the top 44 of it. On a narrow screen the ready button reaches into its left end
        // from y 954 on.
        void DrawSiegeDifficulty(float w)
        {
            bool leads = IAmLeader;
            float right = w - 30f, left = Mathf.Max(w - 700f, w * 0.5f + 230f);
            var area = new Rect(left, solo ? 914f : 960f, right - left, solo ? 110f : 64f);
            Vector2 mouse = Event.current.mousePosition;
            int described = area.Contains(mouse) ? siegeTier : -1;

            float y = area.y;
            if (leads)
            {
                // Alone there is the height for larger ones: no mode buttons above them.
                float height = solo ? 36f : 26f, x = right - TierChipsWidth;
                for (int tier = 0; tier <= SiegeDifficulty.Highest; tier++)
                {
                    var chip = new Rect(x, y + (solo ? 0f : 2f), tier == 0 ? TierChipFirst : TierChip, height);
                    if (DrawTierChip(chip, tier, mouse)) SetTier(tier);
                    if (chip.Contains(mouse)) described = tier;
                    x += chip.width + TierChipGap;
                }
                y += solo ? 42f : 30f;
            }

            string pay = siegeTier > 0 ? $"pays the account {Percent(SiegeDifficulty.AccountScale(siegeTier) - 1f)}% more   ·   " : "";
            string record = TierRecord(siegeTier);
            if (leads && !solo)
            {
                // One line each, and no room for the name: the chip above has it.
                SiegeFitted(new Rect(left, y, right - left, 18f), pay + record, 16, 13, Gold, TextAnchor.MiddleRight);
                string rules = siegeTier == 0 ? SiegeDifficulty.Rule(0) : TierRuleNames(1, siegeTier, "  ·  ");
                // Too long for a narrow screen: the pop-up lists them all.
                if (siegeTier > 2 && SiegeWidth(rules, 14) > right - left) rules = $"The rules of tiers 1 to {siegeTier - 1}, and: {SiegeDifficulty.RuleName(siegeTier)}";
                SiegeFitted(new Rect(left, y + 18f, right - left, area.yMax - y - 18f), rules, 15, 13, SiegeText, TextAnchor.MiddleRight);
            }
            else
            {
                string who = leads ? "" : "  (set by host)";
                SiegeFitted(new Rect(left, y, right - left, 24f), $"{SiegeDifficulty.Name(siegeTier).ToUpperInvariant()}{who}   ·   {pay}{record}", 20, 14, Gold, TextAnchor.MiddleRight);
                // In two rows where one is too narrow, and never broken within a name.
                const int size = 17;
                string rules = siegeTier == 0 ? SiegeDifficulty.Rule(0) : TierRuleNames(1, siegeTier, "   ·   ");
                if (siegeTier > 3 && SiegeWidth(rules, size) > right - left) rules = TierRuleNames(1, 3, "   ·   ") + "\n" + TierRuleNames(4, siegeTier, "   ·   ");
                SiegeLabel(new Rect(left, y + 26f, right - left, area.yMax - y - 26f), rules, size, SiegeText, TextAnchor.UpperRight, false, true);
            }

            if (described >= 0) DrawTierRules(described, right, area.y - 8f, false);
        }

        const float TierChipFirst = 110f, TierChip = 62f, TierChipGap = 8f;
        const float TierChipsWidth = TierChipFirst + (TierChip + TierChipGap) * SiegeDifficulty.Highest; // as wide as the game mode buttons

        // True when it was clicked and may be chosen.
        bool DrawTierChip(Rect r, int tier, Vector2 mouse)
        {
            bool open = tier <= SiegeProfile.OpenTier, chosen = tier == siegeTier, over = open && GUI.enabled && r.Contains(mouse);
            bool clicked = GUI.Button(r, GUIContent.none, !open ? quietLocked : chosen ? quietChosen : quietButton) && open;
            int size = r.height > 30f ? 20 : 17;
            string text = tier == 0 ? "NORMAL" : tier.ToString();
            if (open)
            {
                SiegeLabel(r, text, size, chosen ? PlateInk : over ? Color.white : Gold);
                // Won on: a line along the bottom, so a glance shows how far this player has come.
                if (SiegeProfile.WonOn(tier)) Rect(new Rect(r.x + 14f, r.yMax - 5f, r.width - 28f, 3f), SiegeGreen);
                return clicked;
            }
            var locked = new Color(0.5f, 0.48f, 0.45f);
            SiegeLabel(new Rect(r.x + 10f, r.y, 16f, r.height), text, size, locked);
            // A padlock: shackle and body.
            float x = r.xMax - 24f, y = r.center.y;
            Rect(new Rect(x + 2f, y - 8f, 10f, 2f), locked);
            Rect(new Rect(x + 2f, y - 8f, 2f, 7f), locked);
            Rect(new Rect(x + 10f, y - 8f, 2f, 7f), locked);
            Rect(new Rect(x, y - 1f, 14f, 9f), locked);
            return false;
        }

        static string TierRuleNames(int from, int to, string between)
        {
            string names = SiegeDifficulty.RuleName(from);
            for (int i = from + 1; i <= to; i++) names += between + SiegeDifficulty.RuleName(i);
            return names;
        }

        // This player's own, whoever leads.
        static string TierRecord(int tier)
        {
            int best = SiegeProfile.BestWaveOn(tier);
            if (SiegeProfile.WonOn(tier)) return $"won, your best wave {best}";
            return best > 0 ? $"your best wave {best}" : "not played yet";
        }

        // Everything about a tier: over the screen like the other pop-ups, ending at `y` or, with `below`, starting there.
        void DrawTierRules(int tier, float right, float y, bool below)
        {
            const float width = 640f, pad = 18f, nameWidth = 150f;
            const int size = 17;
            GUIStyle style = SiegeStyle(size, TextAnchor.UpperLeft, false, true);
            float textWidth = width - pad * 2f - nameWidth, height = 56f;
            for (int i = tier == 0 ? 0 : 1; i <= tier; i++) height += RuleHeight(i);
            bool open = tier <= SiegeProfile.OpenTier;
            height += 34f;

            var r = new Rect(right - width, below ? y : y - height, width, height);
            Frame(r, new Color(0.04f, 0.05f, 0.08f, 0.98f), Gold, 2f);
            SiegeLabel(new Rect(r.x + pad, r.y + 8f, 300f, 34f), SiegeDifficulty.Name(tier).ToUpperInvariant(), 26, Gold, TextAnchor.MiddleLeft);
            float more = SiegeDifficulty.AccountScale(tier) - 1f;
            SiegeLabel(new Rect(r.x + pad, r.y + 8f, width - pad * 2f, 34f), more > 0f ? $"Pays the account {Percent(more)}% more" : "The usual pay", 18, SiegeGreen, TextAnchor.MiddleRight);
            Rect(new Rect(r.x + pad, r.y + 46f, width - pad * 2f, 1f), DarkGold);

            float at = r.y + 54f;
            for (int i = tier == 0 ? 0 : 1; i <= tier; i++)
            {
                // The one this tier adds stands out from those it takes over.
                bool added = i == tier;
                SiegeLabel(new Rect(r.x + pad, at, nameWidth, 24f), i == 0 ? "The run" : SiegeDifficulty.RuleName(i), size, added ? Ember : SiegeMuted, TextAnchor.UpperLeft);
                SiegeLabel(new Rect(r.x + pad + nameWidth, at, textWidth, RuleHeight(i)), SiegeDifficulty.Rule(i), size, added ? Color.white : SiegeText, TextAnchor.UpperLeft, false, true);
                at += RuleHeight(i);
            }
            string record = open ? TierRecord(tier) : $"Locked: win a run on {SiegeDifficulty.Name(tier - 1)} first";
            SiegeLabel(new Rect(r.x + pad, r.yMax - 34f, width - pad * 2f, 26f), char.ToUpperInvariant(record[0]) + record.Substring(1), size, open ? SiegeMuted : SiegeRed, TextAnchor.MiddleLeft);

            float RuleHeight(int rule)
            {
                siegeContent.text = SiegeDifficulty.Rule(rule);
                return style.CalcHeight(siegeContent, textWidth) + 6f;
            }
        }

        // One line in the largest size between `max` and `min` at which it fits.
        void SiegeFitted(Rect r, string text, int max, int min, Color color, TextAnchor anchor)
        {
            int size = max;
            while (size > min && SiegeWidth(text, size) > r.width) size--;
            SiegeLabel(r, text, size, color, anchor);
        }

        // --- During a run -----------------------------------------------------------------------------------------------------

        // Under the title before the run. Settings are named where they are not the default: they may have been chosen days ago, or
        // by someone else.
        string SiegeTitleLine()
        {
            var parts = new System.Collections.Generic.List<string> { "DEFEND THE SHRINE", "DESTROY THE GATES" };
            if (siegeTier > 0) parts.Add(SiegeDifficulty.Name(siegeTier).ToUpperInvariant());
            if (SiegeRules.Lanes != SiegeRules.DefaultLanes) parts.Add(Plural(SiegeRules.Lanes, "lane").ToUpperInvariant());
            if (SiegeRules.Duels != SiegeRules.DefaultDuels) parts.Add(SiegeRules.Duels ? "DUELS" : "NO DUELS");
            return string.Join(parts.Count > 3 ? "   ·   " : "      ·      ", parts); // closer together, or a narrow screen would cut it off
        }

        // In the menu during a run: everything the leader set for it.
        string SiegeRunSettings() => $"{SiegeDifficulty.Name(siegeTier).ToUpperInvariant()}  ·  {SiegeSettingsLine(SiegeRules.Lanes, SiegeRules.Duels)}";

        // Beside the wave's number: the tier on the left, and how far past the victory on the right. An ordinary run has neither.
        void DrawSiegeTopTabs(Rect strip, SiegeGame game)
        {
            if (game.Tier > 0)
            {
                string tier = SiegeDifficulty.Name(game.Tier).ToUpperInvariant();
                float width = SiegeWidth(tier, 22) + 28f;
                var tab = new Rect(strip.x - 8f - width, strip.y, width, strip.height);
                Frame(tab, Panel, DarkGold);
                SiegeLabel(tab, tier, 22, Ember);
                // The cursor only exists while Alt is held, a choice is open or this player is down.
                if (Cursor.visible && !menuOpen && tab.Contains(Event.current.mousePosition)) DrawTierRules(game.Tier, tab.x + 640f, tab.yMax + 8f, true);
            }
            if (game.Endless)
            {
                string past = $"ENDLESS  +{game.EndlessWave}";
                var tab = new Rect(strip.xMax + 8f, strip.y, SiegeWidth(past, 22) + 28f, strip.height);
                Frame(tab, Panel, Gold);
                SiegeLabel(tab, past, 22, Gold);
            }
        }

        // The result screen's line of numbers.
        void DrawSiegeOverStats(Rect r, SiegeGame game, SiegeRunResult result)
        {
            string text = Text("      ·      ");
            // Closer together before smaller.
            SiegeFitted(r, SiegeWidth(text, 22) <= r.width ? text : Text("   ·   "), 24, 15, Gold, TextAnchor.MiddleCenter);

            string Text(string gap)
            {
                string line = result.Tier > 0 ? SiegeDifficulty.Name(result.Tier).ToUpperInvariant() + gap : "";
                line += game.Endless ? $"WON AT WAVE {game.WonAt}{gap}WAVES CLEARED  {result.WavesCleared}{gap}YOUR BEST  {SiegeProfile.BestWaveOn(result.Tier)}"
                    : $"WAVES CLEARED  {result.WavesCleared}";
                if (result.GatesDown > 0) line += $"{gap}GATES DESTROYED  {result.GatesDown}";
                // Worded for what the account counts: a second boss and the starting curse are part of the tier.
                string bosses = SiegeDifficulty.HasSecondBoss(result.Tier, SiegeTuning.BossEvery * 2) ? "BOSS WAVES" : "BOSSES DEFEATED";
                string curses = SiegeDifficulty.StartingCurses(result.Tier) > 0 ? "CURSES TAKEN" : "CURSES";
                return line + $"{gap}{bosses}  {result.BossesKilled}{gap}{curses}  {result.Curses}{gap}YOUR DEATHS  {result.Deaths}";
            }
        }

        // --- After the victory --------------------------------------------------------------------------------------------------

        // The victory is safe by now, so both cards say what happens next and neither is the wrong one.
        void DrawGoOn(float w, float h, SiegeGame game)
        {
            int mine = game.MyVote, players = NetPlayer.All.Count, seconds = Mathf.CeilToInt(game.StageRemaining);
            string line = mine >= 0 ? $"Vote cast   ·   press the other number to change it   ·   {seconds} s"
                : players > 1 ? $"Going on takes more than half of the votes   ·   otherwise the run ends in {seconds} s"
                : $"With no choice, the run ends in {seconds} s";
            DrawCardHeader(w, h, "THE RUN IS WON:  GO ON?", line, game.StageRemaining, SiegeTuning.GoOnSeconds, mine < 0);

            int chosen = CardKey(2);
            Card(SiegeGame.GoOn, "GO ON", Ember, "WHAT COMES",
                $"Waves without an end, and a boss every {SiegeTuning.BossEvery} waves. Enemies gain {Percent(SiegeTuning.EndlessPerWave)}% health and damage with each wave past {SiegeTuning.WaveCount}, and keep the {Percent(SiegeGateTuning.EnemyScale(game.GatesDown) - 1f)}% from the gates. The gates are rebuilt for good, and every lane is used again.",
                "WHAT YOU GAIN", $"{UpgradesAfterVictory(game)} upgrades now and {SiegeTuning.BoonPicks} for every further boss. Every further wave adds to what the run pays your account.");
            Card(SiegeGame.EndRun, "END THE RUN", SiegeGreen, "WHAT COMES", "The run ends here and pays your account.",
                "EITHER WAY", $"The victory is recorded. If you go on, the run lasts until the shrine falls, and that doesn't take the victory back.");
            if (chosen >= 0 && chosen != mine) game.CastGoOn(chosen);

            void Card(int index, string name, Color tint, string firstHeading, string first, string secondHeading, string second)
            {
                Rect r = CardRect(w, index, 2);
                if (DrawCardFrame(r, index, index == mine ? Gold : tint, index == mine)) chosen = index;
                SiegeLabel(new Rect(r.x + 12f, r.y + 10f, r.width - 24f, 46f), name, 30, tint);
                Rect(new Rect(r.x + 36f, r.y + 60f, r.width - 72f, 2f), DarkGold);
                SiegeLabel(new Rect(r.x + 22f, r.y + 70f, 300f, 24f), firstHeading, 17, SiegeMuted, TextAnchor.MiddleLeft);
                SiegeParagraph(new Rect(r.x + 22f, r.y + 96f, r.width - 44f, 112f), first, 20, 15, SiegeText);
                SiegeLabel(new Rect(r.x + 22f, r.y + 212f, 300f, 24f), secondHeading, 17, SiegeMuted, TextAnchor.MiddleLeft);
                SiegeParagraph(new Rect(r.x + 22f, r.y + 238f, r.width - 44f, 78f), second, 20, 15, SiegeText);
                if (players < 2) return;
                int votes = 0;
                foreach (int v in game.Votes.Values) if (v == index) votes++;
                SiegeLabel(new Rect(r.x, r.yMax - 72f, r.width, 28f), index == mine ? $"{Plural(votes, "vote")}   ·   yours" : Plural(votes, "vote"), 20,
                    index == mine ? Gold : votes > 0 ? Color.white : SiegeMuted);
            }
        }
    }
}
