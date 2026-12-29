using System.Collections.Generic;
using Anathema.Siege;
using UnityEngine;

namespace Anathema.Net
{
    // The account: its level and currency on the main menu, its own screen, and what a run paid on the result screen. The
    // numbers all come from SiegeAccountRewards and SiegeAccountLevels.
    public partial class NetGame
    {
        static readonly Color AccountXp = new Color(0.50f, 0.30f, 0.88f);    // as a hero's experience, on PlayerHud's bar
        static readonly Color AccountXpGained = new Color(0.68f, 0.50f, 1f), AccountXpHad = new Color(0.34f, 0.20f, 0.62f);
        static readonly Color AccountXpText = new Color(0.86f, 0.76f, 1f);

        // The way through the level that `xp` is on. What was gained since `before` is brighter.
        void DrawAccountBar(Rect r, int before, int xp, int size)
        {
            int level = SiegeAccountLevels.LevelOf(xp), into = SiegeAccountLevels.Into(xp), cost = SiegeAccountLevels.Cost(level);
            SiegeBar(r, (float)into / cost, xp > before ? AccountXpGained : AccountXp, DarkGold);
            if (xp > before && SiegeAccountLevels.LevelOf(before) == level)
                Rect(new Rect(r.x + 3f, r.y + 3f, (r.width - 6f) * SiegeAccountLevels.Into(before) / cost, r.height - 6f), AccountXpHad);
            SiegeWorldLabel(r, $"{into:N0} / {cost:N0} XP", size, Color.white);
        }

        // Main menu, upper right corner: Rect(w - 430, 24, 400, 96) is its own. Narrower on a 4:3 screen, where the game's
        // title reaches under that.
        void DrawAccountBadge(float w)
        {
            float width = Mathf.Min(400f, w * 0.5f - 405f);
            var r = new Rect(w - 30f - width, 24f, width, 96f);
            bool over = GUI.enabled && r.Contains(Event.current.mousePosition);
            Frame(r, over ? new Color(0.11f, 0.12f, 0.17f, 0.95f) : Panel, over ? Gold : DarkGold);
            var inside = new Rect(r.x + 16f, r.y, r.width - 32f, r.height);
            int xp = PlayerAccount.Xp, level = SiegeAccountLevels.LevelOf(xp);
            SiegeLabel(new Rect(inside.x, r.y + 8f, inside.width, 32f), "LEVEL " + level, 26, Gold, TextAnchor.MiddleLeft);
            SiegeLabel(new Rect(inside.x, r.y + 8f, inside.width, 32f), $"{PlayerAccount.Balance:N0} {PlayerAccount.Currency}", 22, SiegeText, TextAnchor.MiddleRight);
            DrawAccountBar(new Rect(inside.x, r.y + 42f, inside.width, 20f), xp, xp, 14);
            SiegeLabel(new Rect(inside.x, r.y + 65f, inside.width, 24f), "SIEGE ACCOUNT", 15, over ? Gold : SiegeMuted, TextAnchor.MiddleCenter);
            if (GUI.Button(r, GUIContent.none, GUIStyle.none)) siegeScreen = SiegeScreen.Account;
            // Below the notice that says why a session ended.
            SiegeLabel(new Rect(0f, 972f, w, 32f), accountLeft, 21, Gold, TextAnchor.MiddleCenter, false);
        }

        // --- The account's own screen ------------------------------------------------------------------------------------------

        void DrawAccountScreen(float w, float h)
        {
            var panel = new Rect(w * 0.5f - 600f, 70f, 1200f, h - 140f);
            Frame(panel, Panel, DarkGold);
            float x = panel.x + 40f, width = panel.width - 80f, y = panel.y + 16f;
            SiegeLabel(new Rect(panel.x, y, panel.width, 56f), "SIEGE ACCOUNT", 42, Gold);

            int xp = PlayerAccount.Xp, level = SiegeAccountLevels.LevelOf(xp);
            y = panel.y + 88f;
            SiegeLabel(new Rect(x, y, 230f, 48f), "LEVEL " + level, 38, Color.white, TextAnchor.MiddleLeft);
            DrawAccountBar(new Rect(x + 240f, y + 6f, width - 240f, 36f), xp, xp, 20);
            y += 50f;
            SiegeLabel(new Rect(x + 240f, y, width - 240f, 28f), $"{SiegeAccountLevels.Cost(level) - SiegeAccountLevels.Into(xp):N0} XP to level {level + 1}", 18, SiegeText, TextAnchor.MiddleLeft, false);
            SiegeLabel(new Rect(x + 240f, y, width - 240f, 28f), $"{xp:N0} XP in total", 18, SiegeMuted, TextAnchor.MiddleRight, false);
            Rect(new Rect(panel.x + 30f, y + 40f, panel.width - 60f, 2f), DarkGold);

            y += 58f;
            const float column = 470f;
            DrawAccountRecords(new Rect(x, y, column, 400f));
            DrawAccountRates(new Rect(x + column + 50f, y, width - column - 50f, 400f));
            DrawAccountWins(new Rect(x, panel.y + 640f, width, 200f));
            if (GUI.Button(new Rect(panel.center.x - 150f, panel.yMax - 76f, 300f, 56f), "CLOSE", button)) siegeScreen = SiegeScreen.None;
        }

        void DrawAccountRecords(Rect r)
        {
            SiegeLabel(new Rect(r.x, r.y, r.width, 30f), PlayerAccount.Currency.ToUpperInvariant(), 21, Gold, TextAnchor.MiddleLeft);
            SiegeLabel(new Rect(r.x, r.y + 30f, r.width, 62f), PlayerAccount.Balance.ToString("N0"), 50, Color.white, TextAnchor.MiddleLeft);
            SiegeParagraph(new Rect(r.x, r.y + 96f, r.width, 76f),
                $"{PlayerAccount.Currency} unlock passives, each for one champion. A champion starts a run with the unlocked passives chosen for them.", 18, 14, SiegeMuted);

            float y = r.y + 190f;
            SiegeLabel(new Rect(r.x, y, r.width, 30f), "RECORDS", 21, Gold, TextAnchor.MiddleLeft);
            y += 38f;
            int unlocked = 0, best = SiegeProfile.BestWave;
            foreach (SiegeMilestone m in SiegeProfile.Milestones) if (m.Unlocked) unlocked++;
            Row("Best wave", best > SiegeTuning.WaveCount ? best.ToString() : $"{best} / {SiegeTuning.WaveCount}");
            Row("Victories", SiegeProfile.Victories.ToString());
            Row("Upgrades and curses unlocked", $"{unlocked} / {SiegeProfile.Milestones.Count}");

            void Row(string name, string value)
            {
                var row = new Rect(r.x, y, r.width, 38f);
                Rect(row, new Color(1f, 1f, 1f, 0.04f));
                SiegeLabel(new Rect(row.x + 14f, row.y, row.width - 28f, row.height), name, 18, SiegeText, TextAnchor.MiddleLeft, false);
                SiegeLabel(new Rect(row.x + 14f, row.y, row.width - 28f, row.height), value, 20, Color.white, TextAnchor.MiddleRight);
                y += 42f;
            }
        }

        // What each thing done in a run is worth.
        void DrawAccountRates(Rect r)
        {
            const float pay = 104f;
            SiegeLabel(new Rect(r.x, r.y, r.width, 30f), "WHAT A RUN PAYS", 21, Gold, TextAnchor.MiddleLeft);
            SiegeLabel(new Rect(r.xMax - pay * 2f, r.y, pay - 14f, 30f), PlayerAccount.Currency.ToUpperInvariant(), 17, SiegeMuted, TextAnchor.MiddleRight);
            SiegeLabel(new Rect(r.xMax - pay, r.y, pay - 14f, 30f), "XP", 17, SiegeMuted, TextAnchor.MiddleRight);
            float y = r.y + 34f;
            Row("Each wave cleared", SiegeAccountRewards.Wave);
            Row($"Each wave cleared past {SiegeTuning.WaveCount}", SiegeAccountRewards.WaveBeyond);
            Row("Each boss defeated", SiegeAccountRewards.Boss);
            Row("Each gate destroyed", SiegeAccountRewards.Gate);
            Row("Victory", SiegeAccountRewards.Victory);
            string curse = $"+{Percent(SiegeAccountRewards.CurseShare)}%";
            Line("Each relic curse taken, on all of the above", curse, curse);
            string harder = $"+{Percent(SiegeDifficulty.AccountScale(1) - 1f)}%";
            if (SiegeDifficulty.AccountScale(1) > 1f) Line("Higher difficulty, on all of the above, from", harder, harder);
            Row("First win with each champion", SiegeAccountRewards.FirstWin);
            Line("Each account level reached", "+" + SiegeAccountLevels.Sigils, "");
            SiegeParagraph(new Rect(r.x, y + 6f, r.width, r.yMax - y - 6f),
                "Paid as each wave is cleared, so leaving a run keeps what it has earned. The pay is the same alone and in co-op.", 17, 14, SiegeMuted);

            void Row(string name, int sigils) => Line(name, "+" + sigils, "+" + sigils * SiegeAccountRewards.XpPerSigil);
            void Line(string name, string sigils, string xp)
            {
                var row = new Rect(r.x, y, r.width, 34f);
                Rect(row, new Color(1f, 1f, 1f, 0.04f));
                SiegeLabel(new Rect(row.x + 14f, row.y, row.width, row.height), name, 18, SiegeText, TextAnchor.MiddleLeft, false);
                SiegeLabel(new Rect(row.xMax - pay * 2f, row.y, pay - 14f, row.height), sigils, 19, Gold, TextAnchor.MiddleRight);
                SiegeLabel(new Rect(row.xMax - pay, row.y, pay - 14f, row.height), xp, 19, AccountXpText, TextAnchor.MiddleRight);
                y += 38f;
            }
        }

        // Which champions still have their first win to pay.
        void DrawAccountWins(Rect r)
        {
            CharacterSelectView.CharacterInfo[] roster = CharacterSelectView.Roster;
            int won = 0;
            foreach (CharacterSelectView.CharacterInfo c in roster) if (PlayerAccount.HasWon(UpgradeKey(c))) won++;
            Rect(new Rect(r.x - 10f, r.y - 14f, r.width + 20f, 2f), DarkGold);
            SiegeLabel(new Rect(r.x, r.y, r.width, 30f), $"FIRST WINS   {won} / {roster.Length}", 21, Gold, TextAnchor.MiddleLeft);
            SiegeLabel(new Rect(r.x, r.y, r.width, 30f), "A champion's first win pays once, on any difficulty", 17, SiegeMuted, TextAnchor.MiddleRight, false);

            const int across = 4;
            const float gap = 8f, row = 36f;
            float width = (r.width - gap * (across - 1)) / across;
            for (int i = 0; i < roster.Length; i++)
            {
                bool done = PlayerAccount.HasWon(UpgradeKey(roster[i]));
                var chip = new Rect(r.x + i % across * (width + gap), r.y + 38f + i / across * (row + gap), width, row);
                Rect(chip, new Color(1f, 1f, 1f, done ? 0.08f : 0.03f));
                Rect(new Rect(chip.x, chip.y, 4f, chip.height), done ? Gold : new Color(0.25f, 0.24f, 0.22f));
                SiegeLabel(new Rect(chip.x + 14f, chip.y, chip.width - 74f, chip.height), roster[i].name, 16, done ? Color.white : SiegeMuted, TextAnchor.MiddleLeft);
                SiegeLabel(new Rect(chip.x, chip.y, chip.width - 10f, chip.height), done ? "WON" : "+" + SiegeAccountRewards.FirstWin, 16, done ? Gold : SiegeMuted, TextAnchor.MiddleRight);
            }
        }

        // --- What a run paid ---------------------------------------------------------------------------------------------------

        static string accountLeft = ""; // outlives this object: the menu comes with a new one

        // On the way to the main menu. A run that is still on never got to its result screen, so the menu says what it paid.
        void NoteAccountLeave()
        {
            SiegeAccountRun run = MatchLive && SiegeGame.Current != null ? SiegeGame.Current.Account : null;
            accountLeft = run == null || run.Sigils == 0 ? ""
                : $"The waves you cleared in your last run paid {run.Sigils + run.LevelSigils} {PlayerAccount.Currency} and {run.Xp:N0} XP";
        }

        const float EarningsWidth = 1100f, EarningsHeight = 160f;

        // Result screen: every part of the pay, their sum, and what it did to the account's level.
        void DrawAccountEarnings(float cx, float y, SiegeGame game)
        {
            SiegeAccountRun run = game.Account;
            if (run == null) return;
            var panel = new Rect(cx - EarningsWidth * 0.5f, y, EarningsWidth, EarningsHeight);
            Frame(panel, Panel, DarkGold);
            float x = panel.x + 20f, width = panel.width - 40f;
            SiegeLabel(new Rect(x, y + 8f, width, 30f), "EARNED FOR YOUR ACCOUNT", 19, Gold, TextAnchor.MiddleLeft);
            int xp = PlayerAccount.Xp;
            if (run.Sigils > 0)
            {
                xp = run.XpBefore + run.Xp;
                SiegeLabel(new Rect(x, y + 8f, width, 30f), $"+{run.Sigils + run.LevelSigils} {PlayerAccount.Currency}   ·   +{run.Xp:N0} XP", 24, Color.white, TextAnchor.MiddleRight);
                DrawEarningsParts(new Rect(x, y + 44f, width, 66f), run);
            }
            else
            {
                SiegeLabel(new Rect(x, y + 44f, width, 66f), $"A run pays {PlayerAccount.Currency} and XP from the first wave it clears.", 19, SiegeMuted, TextAnchor.MiddleCenter, false);
            }

            int level = SiegeAccountLevels.LevelOf(xp);
            SiegeLabel(new Rect(x, y + 118f, 180f, 30f), "LEVEL " + level, 24, Color.white, TextAnchor.MiddleLeft);
            DrawAccountBar(new Rect(x + 180f, y + 121f, width - 440f, 24f), xp - run.Xp, xp, 16);
            string next = run.LevelsGained > 0 ? $"LEVEL {level} REACHED" : $"{SiegeAccountLevels.Cost(level) - SiegeAccountLevels.Into(xp):N0} XP to level {level + 1}";
            SiegeLabel(new Rect(x, y + 118f, width, 30f), next, run.LevelsGained > 0 ? 20 : 17, run.LevelsGained > 0 ? SiegeGreen : SiegeMuted, TextAnchor.MiddleRight, run.LevelsGained > 0);
        }

        readonly List<SiegeAccountLine> earningsParts = new List<SiegeAccountLine>();

        // One box per part, side by side.
        void DrawEarningsParts(Rect r, SiegeAccountRun run)
        {
            earningsParts.Clear();
            earningsParts.AddRange(run.Lines);
            if (run.LevelsGained > 0)
                earningsParts.Add(new SiegeAccountLine { Label = run.LevelsGained == 1 ? "1 account level" : $"{run.LevelsGained} account levels", Sigils = run.LevelSigils });

            const float gap = 8f;
            float width = Mathf.Min(200f, (r.width - gap * (earningsParts.Count - 1)) / earningsParts.Count);
            for (int i = 0; i < earningsParts.Count; i++)
            {
                var box = new Rect(r.x + i * (width + gap), r.y, width, r.height);
                Rect(box, new Color(1f, 1f, 1f, 0.05f));
                SiegeLabel(new Rect(box.x, box.y + 1f, box.width, 28f), earningsParts[i].Sigils.ToString("+0;-0"), 22, Gold);
                SiegeParagraph(new Rect(box.x + 4f, box.y + 26f, box.width - 8f, 40f), earningsParts[i].Label, 14, 11, SiegeText, TextAnchor.UpperCenter);
            }
        }
    }
}
