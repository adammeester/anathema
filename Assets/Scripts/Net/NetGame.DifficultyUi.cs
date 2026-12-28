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

            float line = leads && !solo ? 17f : 24f;
            string pay = siegeTier > 0 ? $"   ·   pays the account {Percent(SiegeDifficulty.AccountScale(siegeTier) - 1f)}% more" : "";
            string who = leads ? "" : "  (set by host)";
            SiegeFitted(new Rect(left, y, right - left, line), $"{SiegeDifficulty.Name(siegeTier).ToUpperInvariant()}{who}{pay}   ·   {TierRecord(siegeTier)}", leads && !solo ? 16 : 20, 12, Gold, TextAnchor.MiddleRight);
            y += line;
            string rules = siegeTier == 0 ? SiegeDifficulty.Rule(0) : TierRuleNames(siegeTier);
            SiegeParagraph(new Rect(left, y, right - left, area.yMax - y), rules, leads && !solo ? 15 : 18, 11, SiegeText, TextAnchor.UpperRight);

            if (described >= 0) DrawTierRules(described, right, area.y - 8f, false);
        }

        const float TierChipFirst = 110f, TierChip = 62f, TierChipGap = 8f;
        const float TierChipsWidth = TierChipFirst + (TierChip + TierChipGap) * SiegeDifficulty.Highest; // as wide as the game mode buttons

        // True when it was clicked and may be chosen.
        bool DrawTierChip(Rect r, int tier, Vector2 mouse)
        {
            bool open = tier <= SiegeProfile.OpenTier, chosen = tier == siegeTier, over = open && GUI.enabled && r.Contains(mouse);
            if (chosen) Rect(new Rect(r.x - 4f, r.y - 4f, r.width + 8f, r.height + 8f), Gold);
            Frame(r, over ? new Color(0.30f, 0.24f, 0.12f, 0.98f) : new Color(0.16f, 0.15f, 0.14f, open ? 0.95f : 0.6f), open ? DarkGold : new Color(0.22f, 0.21f, 0.2f), 2f);
            int size = r.height > 30f ? 20 : 17;
            string text = tier == 0 ? "NORMAL" : tier.ToString();
            if (open)
            {
                SiegeLabel(r, text, size, chosen ? Color.white : Gold);
                // Won on: a line along the bottom, so a glance shows how far this player has come.
                if (SiegeProfile.WonOn(tier)) Rect(new Rect(r.x + 8f, r.yMax - 6f, r.width - 16f, 3f), SiegeGreen);
                return GUI.Button(r, GUIContent.none, GUIStyle.none);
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

        static string TierRuleNames(int tier)
        {
            string names = SiegeDifficulty.RuleName(1);
            for (int i = 2; i <= tier; i++) names += "   ·   " + SiegeDifficulty.RuleName(i);
            return names;
        }

        // This player's own, whoever leads.
        static string TierRecord(int tier)
        {
            int best = SiegeProfile.BestWaveOn(tier);
            if (SiegeProfile.WonOn(tier)) return $"won, your best wave {best}";
            return best > 0 ? $"your best wave {best} of {SiegeTuning.WaveCount}" : "not played yet";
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
            string record = open ? TierRecord(tier) : $"Locked: win a run on {SiegeDifficulty.Name(SiegeProfile.OpenTier)} first";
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

        // Under the title before the run.
        string SiegeTitleLine()
        {
            string line = $"DEFEND THE SHRINE      ·      {SiegeTuning.WaveCount} WAVES";
            return siegeTier > 0 ? $"{line}      ·      {SiegeDifficulty.Name(siegeTier).ToUpperInvariant()}" : line;
        }

        // Beside the wave's number: the tier on the left, and how far past the last wave on the right. An ordinary run has neither.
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
            const string gap = "      ·      ";
            string text = result.Tier > 0 ? SiegeDifficulty.Name(result.Tier).ToUpperInvariant() + gap : "";
            text += game.Endless ? $"WON AT WAVE {SiegeTuning.WaveCount}{gap}WAVES CLEARED  {result.WavesCleared}{gap}YOUR BEST  {SiegeProfile.BestWaveOn(result.Tier)}"
                : $"WAVES CLEARED  {result.WavesCleared} / {SiegeTuning.WaveCount}";
            text += $"{gap}BOSSES DEFEATED  {SiegeDifficulty.BossesBy(result.Tier, result.WavesCleared)}{gap}{(SiegeDifficulty.StartingCurses(result.Tier) > 0 ? "CURSES TAKEN" : "CURSES")}  {result.Curses}{gap}YOUR DEATHS  {result.Deaths}";
            SiegeFitted(r, text, 24, 15, Gold, TextAnchor.MiddleCenter);
        }

        // --- After the last wave ------------------------------------------------------------------------------------------------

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
                $"Waves without an end, with a boss every {SiegeTuning.BossEvery}. In each, enemies have {Percent(SiegeTuning.EndlessPerWave)}% more health and deal {Percent(SiegeTuning.EndlessPerWave)}% more damage than in the one before, and it adds up.",
                "WHAT YOU GAIN", $"{SiegeTuning.BoonPicks} upgrades now and after every boss. Every further wave adds to what the run pays your account.");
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
