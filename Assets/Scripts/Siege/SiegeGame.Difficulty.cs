using System;
using System.Collections.Generic;
using Anathema.Net;
using UnityEngine;

namespace Anathema.Siege
{
    // What a difficulty tier adds to a run (SiegeDifficulty), and what comes after a victory: it counts from the
    // moment the last of the final bosses falls, and then the players may play on until the shrine does. Whatever happens after that, the run
    // stays a won one.
    public partial class SiegeGame
    {
        public const int GoOn = 0, EndRun = 1; // what a player can vote for in SiegeStage.GoOn

        public bool Victory { get; private set; }                   // the last of the final bosses has fallen
        public bool Endless => Victory && Wave > WonAt;             // playing on after it
        public int EndlessWave => Endless ? Wave - WonAt : 0;
        public float BossTime => SiegeDifficulty.BossTime(Tier);

        // Each relic brought one curse, on top of any the run began with. Those pay nothing by themselves, neither here nor to the
        // account: the tier they belong to does.
        int RelicCurses => Mathf.Max(0, CountBits(Curses) - SiegeDifficulty.StartingCurses(Tier));

        bool Won => Victory || Stage == SiegeStage.Won;
        // Up to the victory the wave number stands at the last wave cleared; from then on it is the one being fought again.
        int WavesCleared => Won && !Endless ? Wave : Wave - 1;

        int vanguard; // server: the id of this wave's elite that no hunt is after

        bool BossesToCome => Boss != null || queue.Exists(s => SiegeTuning.IsBoss(s.Kind));

        // --- The tier's rules (server) ----------------------------------------------------------------------------------------

        void TakeStartingCurses()
        {
            for (int i = 0; i < SiegeDifficulty.StartingCurses(Tier); i++)
            {
                int curse = SiegeCurses.Roll(Curses, AllUnlocks(), random);
                if (curse >= 0) SetCurses(Curses | 1u << curse);
            }
        }

        // The line under the wave's number: who leads it, or the curse the run begins with. Null for any other wave.
        string WaveLine()
        {
            if (InFinale) return FinaleLine();
            if (SiegeTuning.IsBossWave(Wave))
            {
                string leader = SiegeBosses.Title(SiegeTuning.BossOf(Wave));
                return SiegeDifficulty.HasSecondBoss(Tier, Wave) ? $"{leader}. {SiegeBosses.Name(SiegeDifficulty.SecondBossOf(Wave))} returns beside it" : leader;
            }
            if (Wave == 1)
                for (int i = 0; i < SiegeCurses.Count; i++)
                    if ((Curses & 1u << i) != 0) return $"{SiegeCurses.Name(i)}: {SiegeCurses.Description(i)}";
            return null;
        }

        // --- After the victory ------------------------------------------------------------------------------------------------

        // Recorded before anybody is asked: playing on can't lose it.
        void WinRun()
        {
            Victory = true;
            Risk = SiegeRisk.Steady;
            Votes.Clear();
            VoteOptions.Clear();
            SiegeHazard.ClearAll();
            EnterStage(SiegeStage.GoOn, SiegeTuning.GoOnSeconds);
            RecordRun();
            Announce("VICTORY", "Every gate is destroyed and the final bosses have fallen");
            SendState();
        }

        // Any machine: this player's choice, GoOn or EndRun.
        public void CastGoOn(int choice)
        {
            if (Stage != SiegeStage.GoOn || choice < GoOn || choice > EndRun) return;
            Votes[NetGame.Instance.LocalClientId] = choice;
            NetGame.Instance.SiegeSendGoOn(choice);
        }

        public void ServerGoOn(ulong client, int choice)
        {
            if (!authority || Stage != SiegeStage.GoOn || choice < GoOn || choice > EndRun || PlayerOf(client) == null) return;
            Votes[client] = choice;
            SendState();
        }

        // Going on takes more than half of the players. Otherwise the run ends: a tie or silence must not hold anybody in a run
        // they wanted to stop, and those who want more can start another.
        void SettleGoOn()
        {
            if (NetPlayer.All.Count == 0) return; // the session is closing, and there is nobody left to end it for
            int on = 0;
            foreach (int choice in Votes.Values) if (choice == GoOn) on++;
            Votes.Clear();
            if (on * 2 <= NetPlayer.All.Count)
            {
                Finish(true);
                return;
            }
            if (picksEarned > 0) OfferUpgrades(); // for the last boss: there was no use for them until now
            else NextWave();
        }

        // --- What is remembered of it (every machine with a player) -------------------------------------------------------------

        bool recorded;

        // Once per run: at the victory, or when the shrine falls before it.
        void RecordRun()
        {
            if (NetGame.IsDedicated || recorded || TestRun) return;
            recorded = true;
            int open = SiegeProfile.OpenTier;
            List<string> unlocked = SiegeProfile.RecordRun(Result);
            if (SiegeProfile.OpenTier > open) unlocked.Add("Difficulty: " + SiegeDifficulty.Name(SiegeProfile.OpenTier));
            NewUnlocks = unlocked;
        }

        // As each wave starts rather than when the run ends: leaving for the menu is the usual way out of a run without an end.
        void NoteEndlessWave()
        {
            if (Endless && !NetGame.IsDedicated && !TestRun) SiegeProfile.RecordWave(Tier, Wave);
        }
    }
}
