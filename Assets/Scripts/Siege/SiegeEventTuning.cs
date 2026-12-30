using System.Collections.Generic;
using Anathema.Net;
using UnityEngine;

namespace Anathema.Siege
{
    // What takes the players out of the lanes between two waves. The order is what travels between machines.
    public enum SiegeEventKind : byte
    {
        None,
        Survival, // everyone against a giant that can't be hurt: stay on your feet until the time is up
        Farming,  // everyone against a stream of weak enemies that pay gold and experience
        Duel,     // each player alone against a champion, for an artefact
        Mirror,   // the same against the image of their own champion
    }

    public enum SiegeEventPhase : byte
    {
        Call,  // still at the shrine: what is coming, its rules, and in a duel the choice of prize
        Ready, // in the arena, counting down; nothing can be hurt yet
        Fight,
        Over,  // how it went, and nothing can be hurt any more
    }

    public enum SiegeEventState : byte { In, Won, Lost }

    // One player's part in the event being held.
    public struct SiegeEntrant
    {
        public int Arena;             // SiegeArenas
        public SiegeEventState State; // Lost: fell, or ran out of time in a duel
        public int Prize;             // duels: which of SiegeEventTuning.Prizes they fight for; -1 until chosen
    }

    // Every number of the special events, and when they are held. An event comes between two waves, in the place of nothing:
    // the vote and the break follow it as they always do. All of them last five and a half minutes together at the very most, so a run stays within
    // its 20 to 30 minutes.
    //
    // Two are held after a fixed wave. The duels are opened by the enemies the party has killed, counted together, because
    // everyone is paid for every kill and nobody should have to race for them. How many it takes comes from the waves as they
    // are planned, so it follows whenever those change.
    public static class SiegeEventTuning
    {
        // --- When ---------------------------------------------------------------------------------------------------------

        public const int SurvivalAfter = 3, FarmingAfter = 9; // waves; never one led by a boss, which brings upgrades already
        public const int Duels = 2;
        static readonly int[] duelBy = { 6, 12 };             // the kills are reached by the end of these waves at the latest
        public static SiegeEventKind DuelKind(int duel) => duel == 0 ? SiegeEventKind.Duel : SiegeEventKind.Mirror;

        // The event that always follows this wave.
        public static SiegeEventKind After(int wave) =>
            wave == SurvivalAfter ? SiegeEventKind.Survival : wave == FarmingAfter ? SiegeEventKind.Farming : SiegeEventKind.None;

        // The next one from this wave on, or 0 when there is none left.
        public static int NextFixed(int wave)
        {
            for (; wave < SiegeTuning.WaveCount; wave++)
                if (After(wave) != SiegeEventKind.None) return wave;
            return 0;
        }

        // The enemies a party this large has to kill, all together, before the first or the second duel. Only ordinary waves
        // are counted: a boss that falls early takes the rest of its wave along before it has come through the gates.
        public static int DuelKills(int duel, int players)
        {
            int kills = 0;
            for (int wave = 1; wave <= duelBy[duel]; wave++)
                if (!SiegeTuning.IsBossWave(wave)) kills += SiegeTuning.Plan(wave, players, 1f, new System.Random(wave)).Count;
            return kills / 5 * 5; // a round number is easier to keep in mind
        }

        // --- How long -----------------------------------------------------------------------------------------------------

        public const float CallSeconds = 6f, PrizeSeconds = 15f; // the second for a duel, cut short once everyone has chosen
        public const float ReadySeconds = 3f, OverSeconds = 4f;
        public const float SurvivalSeconds = 60f, FarmingSeconds = 45f, DuelSeconds = 75f;

        public static bool IsDuel(SiegeEventKind kind) => kind == SiegeEventKind.Duel || kind == SiegeEventKind.Mirror;

        public static float FightSeconds(SiegeEventKind kind) =>
            kind == SiegeEventKind.Survival ? SurvivalSeconds : kind == SiegeEventKind.Farming ? FarmingSeconds : DuelSeconds;

        // --- What they pay --------------------------------------------------------------------------------------------------

        // As shares of what the enemies of the wave before it paid. The survival bonus is for whoever still stands at the end;
        // the other is what the whole stream of enemies comes to, for each player.
        public const float SurvivalPay = 0.6f, FarmingPay = 0.9f;

        static readonly Dictionary<int, float> wavePay = new Dictionary<int, float>();

        // The gold a wave's ordinary enemies pay each player. A boss's own reward is left out.
        public static float WavePay(int wave)
        {
            if (wavePay.TryGetValue(wave, out float pay)) return pay;
            foreach (SiegeSpawn s in SiegeTuning.Plan(wave, 1, 1f, new System.Random(wave)))
                if (!SiegeTuning.IsBoss(s.Kind)) pay += SiegeRewards.Gold(s.Kind, false, wave, 1);
            return wavePay[wave] = pay;
        }

        // Experience goes with gold at the same rate as for any kill.
        public static float XpFor(float gold, int wave) =>
            gold * SiegeRewards.Xp(SiegeEnemyKind.Swarmer, false, wave, 1) / SiegeRewards.Gold(SiegeEnemyKind.Swarmer, false, wave, 1);

        // --- Farming --------------------------------------------------------------------------------------------------------

        // It has to feel like more than any wave does: as many at once, and clearly more in all than the wave it follows.
        const int FarmingFewest = 60;           // for one player; more for a larger party, as in a wave
        const float FarmingOverWave = 1.5f;
        public const int FarmingAlive = SiegeTuning.MaxAlive; // at once; the rest wait
        public const float FarmingArrive = 36f; // they come in evenly over this long, so the last can still be reached

        public static int FarmingCount(int players)
        {
            int wave = SiegeTuning.Plan(FarmingAfter, 1, 1f, new System.Random(FarmingAfter)).Count;
            return Mathf.RoundToInt(Mathf.Max(FarmingFewest, wave * FarmingOverWave) * SiegeTuning.CountScale(players));
        }

        // --- Duels ----------------------------------------------------------------------------------------------------------

        // The artefacts a duel's winner can choose from.
        public static IReadOnlyList<int> Prizes(SiegeEventKind kind) => SiegeArtefacts.Prizes(kind);

        // --- Wording --------------------------------------------------------------------------------------------------------

        public static string Name(SiegeEventKind kind)
        {
            switch (kind)
            {
                case SiegeEventKind.Survival: return "SURVIVAL";
                case SiegeEventKind.Farming: return "GOLD RUSH";
                case SiegeEventKind.Duel: return "DUEL";
                case SiegeEventKind.Mirror: return "MIRROR DUEL";
                default: return "";
            }
        }

        // The same in a sentence or a row of a list.
        public static string Title(SiegeEventKind kind)
        {
            switch (kind)
            {
                case SiegeEventKind.Survival: return "Survival";
                case SiegeEventKind.Farming: return "Gold rush";
                case SiegeEventKind.Duel: return "Duel";
                case SiegeEventKind.Mirror: return "Mirror duel";
                default: return "";
            }
        }

        // What a fall in it costs.
        public static string Falling(SiegeEventKind kind, bool alone)
        {
            switch (kind)
            {
                case SiegeEventKind.Survival: return "You lose this bonus and nothing else";
                case SiegeEventKind.Farming: return alone ? "The event ends. You keep what you have earned" : "You stop fighting, but are still paid for what the others kill";
                default: return "The duel is lost. It costs nothing else";
            }
        }

        public static string Goal(SiegeEventKind kind)
        {
            switch (kind)
            {
                case SiegeEventKind.Survival: return $"Stay alive for {SurvivalSeconds:0} seconds. The giant can't be damaged";
                case SiegeEventKind.Farming: return $"Kill as many weak enemies as you can in {FarmingSeconds:0} seconds";
                case SiegeEventKind.Duel: return $"Defeat the champion alone within {DuelSeconds:0} seconds";
                case SiegeEventKind.Mirror: return $"Defeat the image of your own champion within {DuelSeconds:0} seconds";
                default: return "";
            }
        }

        // What it pays, for a party that has just cleared `wave`.
        public static string Reward(SiegeEventKind kind, int wave, float scale)
        {
            switch (kind)
            {
                case SiegeEventKind.Survival: return $"{Mathf.FloorToInt(WavePay(wave) * SurvivalPay * scale)} gold and experience for each player still alive at the end";
                case SiegeEventKind.Farming: return $"Up to {Mathf.FloorToInt(WavePay(wave) * FarmingPay * scale)} gold and experience for each player";
                default: return "The artefact you choose. Losing costs nothing else";
            }
        }
    }
}
