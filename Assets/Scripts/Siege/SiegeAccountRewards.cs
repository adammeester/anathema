using System;
using System.Collections.Generic;
using UnityEngine;

namespace Anathema.Siege
{
    // One thing a run paid the account for.
    public struct SiegeAccountLine
    {
        public string Label;
        public int Sigils;
    }

    // What a run pays the account, from what the player did in it. The number of players doesn't come into it: waves already
    // grow with the party.
    //
    // On tier 0 a won run pays 100 Sigils, one lost on wave 8 pays 38 and one lost on wave 3 pays 8. Bosses are worth more than
    // the waves around them, so playing on always pays better than starting over for the short first waves.
    public static class SiegeAccountRewards
    {
        public const int Wave = 4, Boss = 10, Victory = 10;
        // For each gate destroyed. With it, even the shortest run that can be won (every gate down on the first wave they can be
        // broken) pays what one won on the last wave does, and losing to the final bosses never pays less than having left the gates.
        public const int Gate = 6;
        public const int WaveBeyond = 6;        // each wave past the last of an ordinary run: longer and harder than those before
        public const float CurseShare = 0.1f;   // added to all of the above by each curse, and curses add up
        public const int FirstWin = 50;         // once for each champion, on any tier, so nobody saves it for a harder one
        public const int XpPerSigil = 10;       // experience comes with every Sigil a run pays

        // Clearing the last ordinary wave is the victory, unless every gate is down: then it is up to the final bosses, who may
        // come later than that.
        public static bool Won(SiegeRunResult run) => run.Won || run.WavesCleared >= SiegeTuning.WaveCount && run.GatesDown < SiegeMap.Lanes;

        // Every part of the pay; what a run pays is the sum of them, so what a player is shown always adds up.
        public static List<SiegeAccountLine> Itemise(SiegeRunResult run, bool firstWin)
        {
            var lines = new List<SiegeAccountLine>();
            int waves = Mathf.Clamp(run.WavesCleared, 0, SiegeTuning.WaveCount), beyond = Mathf.Max(0, run.WavesCleared - waves);
            Add(waves == 1 ? "1 wave cleared" : $"{waves} waves cleared", waves * Wave);
            Add(beyond == 1 ? $"1 wave past {SiegeTuning.WaveCount}" : $"{beyond} waves past {SiegeTuning.WaveCount}", beyond * WaveBeyond);
            Add(run.BossesKilled == 1 ? "1 boss defeated" : $"{run.BossesKilled} bosses defeated", run.BossesKilled * Boss);
            Add(run.GatesDown == 1 ? "1 gate destroyed" : $"{run.GatesDown} gates destroyed", run.GatesDown * Gate);
            if (Won(run)) Add("Victory", Victory);

            float curses = run.Curses * CurseShare;
            Add($"{(run.Curses == 1 ? "1 curse" : run.Curses + " curses")} (+{Mathf.RoundToInt(curses * 100f)}%)", Mathf.RoundToInt(Total(lines) * curses));

            float harder = SiegeDifficulty.AccountScale(run.Tier) - 1f;
            string tier = SiegeDifficulty.Name(run.Tier);
            if (string.IsNullOrEmpty(tier)) tier = "Difficulty " + run.Tier;
            Add($"{tier} (+{Mathf.RoundToInt(harder * 100f)}%)", Mathf.RoundToInt(Total(lines) * harder));

            if (firstWin) Add("First win with this champion", FirstWin);
            return lines;

            void Add(string label, int sigils)
            {
                if (sigils != 0) lines.Add(new SiegeAccountLine { Label = label, Sigils = sigils });
            }
        }

        public static int Total(List<SiegeAccountLine> lines)
        {
            int sum = 0;
            foreach (SiegeAccountLine line in lines) sum += line.Sigils;
            return sum;
        }
    }

    // Pays one run to this machine's account as it goes: at every new stage, what the run has come to by then less what it has
    // paid already. So the waves a player cleared are theirs however the run ends for them (defeat, leaving, a lost connection,
    // closing the game), nothing has to happen as they leave, and no wave can be paid twice. A retry is a new run with a new one
    // of these; nobody can join a run that is on, so nobody can come back to one they were paid for.
    public sealed class SiegeAccountRun
    {
        // The account this run belongs to. Tests go back to the player's own when they end, maybe with a run still going.
        readonly string account = SiegeProfile.Prefix;
        bool firstWin;

        // What has been paid so far, for the result screen.
        public IReadOnlyList<SiegeAccountLine> Lines { get; private set; } = Array.Empty<SiegeAccountLine>();
        public int Sigils { get; private set; }      // the sum of Lines
        public int Xp => Sigils * SiegeAccountRewards.XpPerSigil;
        public int XpBefore { get; private set; }    // the account's total when the run started to pay
        public int LevelsGained => SiegeAccountLevels.LevelOf(XpBefore + Xp) - SiegeAccountLevels.LevelOf(XpBefore);
        public int LevelSigils => LevelsGained * SiegeAccountLevels.Sigils; // on top of Sigils

        public void Settle(SiegeGame run)
        {
            SiegeRunResult result = run.Result;
            if (run.Stage == SiegeStage.Boons)
            {
                // The cards come up before the wave number moves on, but the boss has fallen.
                result.WavesCleared = run.Wave;
                result.BossesKilled = run.BossesDown;
            }
            Settle(result);
        }

        public void Settle(SiegeRunResult result)
        {
            if (SiegeProfile.Prefix != account) return;
            firstWin |= SiegeAccountRewards.Won(result) && PlayerAccount.RecordWin(result.Champion);
            List<SiegeAccountLine> lines = SiegeAccountRewards.Itemise(result, firstWin);
            int more = SiegeAccountRewards.Total(lines) - Sigils;
            if (more <= 0) return;

            if (Sigils == 0) XpBefore = PlayerAccount.Xp;
            int levelled = LevelSigils;
            Lines = lines;
            Sigils += more;
            PlayerAccount.Earn(more * SiegeAccountRewards.XpPerSigil, more + LevelSigils - levelled);
        }
    }
}
