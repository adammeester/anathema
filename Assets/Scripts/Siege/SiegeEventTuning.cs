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
        Versus,      // two players drawn at random against each other, for an artefact, while the others watch
        FinalVersus, // the same for the artefacts of the second set
    }

    public enum SiegeEventPhase : byte
    {
        Call,  // still at the shrine: what is coming, its rules, and in a duel the choice of prize
        Ready, // in the arena, counting down; nothing can be hurt yet
        Fight,
        Over,  // how it went, and nothing can be hurt any more
    }

    // Watching: a duel between two others. Such a player stands at the shrine and sees the duel's arena.
    public enum SiegeEventState : byte { In, Won, Lost, Watching }

    // One player's part in the event being held.
    public struct SiegeEntrant
    {
        public int Arena;             // SiegeArenas; for whoever watches, the one they look at
        public SiegeEventState State; // Lost: fell, or ran out of time in a duel
        public int Prize;             // duels: which of SiegeEventTuning.Prizes they fight for; -1 until chosen
    }

    // Every number of the special events, and when they are held. An event comes between two waves, in the place of nothing:
    // the break follows it as it always does, and so does the vote, unless it was the vote that called for it. All of them last five and a half minutes together at the very most, so a run stays within
    // its 20 to 30 minutes.
    //
    // Two are held after a fixed wave. A duel turns up at random among the choices of the vote before a wave, and is held only
    // if it wins that vote. With two players or more it is one between two of them, drawn at random each time; a player alone
    // meets a champion, and the second time their own image.
    public static class SiegeEventTuning
    {
        // --- When ---------------------------------------------------------------------------------------------------------

        public const int SurvivalAfter = 3, FarmingAfter = 9; // waves; never one led by a boss, which brings upgrades already
        public const int Duels = 2;
        // The first wave whose vote can offer the first and the second duel. The artefacts of the second set are worth more, so
        // they wait until the shop sells equipment to match.
        static readonly int[] duelFrom = { 6, 11 };
        public const float DuelChance = 0.5f; // that such a vote offers one
        public static int DuelFrom(int duel) => duelFrom[duel];

        public static SiegeEventKind DuelKind(int duel, int players) =>
            players > 1 ? (duel == 0 ? SiegeEventKind.Versus : SiegeEventKind.FinalVersus) : duel == 0 ? SiegeEventKind.Duel : SiegeEventKind.Mirror;

        // Can the vote before this wave offer the duel that comes after `held` others? Not right after another event: two in one
        // break would keep the players from the shop for minutes. A boss wave has no vote. Never when the leader has switched duels off:
        // a duel that is not offered is not held, and the HUD's list asks here as well.
        public static bool CanOffer(int held, int wave) =>
            SiegeRules.Duels && held < Duels && wave >= duelFrom[held] && wave <= SiegeTuning.WaveCount && !SiegeTuning.IsBossWave(wave) && After(wave - 1) == SiegeEventKind.None;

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

        // --- How long -----------------------------------------------------------------------------------------------------

        public const float CallSeconds = 6f, PrizeSeconds = 15f; // the second for a duel, cut short once everyone has chosen
        public const float ReadySeconds = 3f, OverSeconds = 4f;
        public const float SurvivalSeconds = 60f, FarmingSeconds = 45f, DuelSeconds = 75f;

        public static bool IsVersus(SiegeEventKind kind) => kind == SiegeEventKind.Versus || kind == SiegeEventKind.FinalVersus;
        public static bool IsDuel(SiegeEventKind kind) => kind == SiegeEventKind.Duel || kind == SiegeEventKind.Mirror || IsVersus(kind);

        public static float FightSeconds(SiegeEventKind kind) =>
            kind == SiegeEventKind.Survival ? SurvivalSeconds : kind == SiegeEventKind.Farming ? FarmingSeconds : DuelSeconds;

        // --- What they pay --------------------------------------------------------------------------------------------------

        // As shares of what the enemies of the wave before it paid. The survival bonus is for whoever still stands at the end;
        // the other is what the whole stream of enemies comes to, for each player.
        public const float SurvivalPay = 0.6f, FarmingPay = 0.9f;
        // For everyone a duel between two players gives no artefact: whoever lost it and whoever watched. Only one can win it, and
        // the mode shares what it pays everywhere else.
        public const float VersusPay = 0.3f;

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

        // It has to feel like more than any wave until then: a full field, and more in all than the wave it follows.
        const int FarmingFewest = 60;           // for one player; more for a larger party, as in a wave
        // Not by much: in the time there is, a hero who fells one at a time gets about three quarters of them, and is paid by the head.
        const float FarmingOverWave = 1.1f;
        public const int FarmingAlive = 60;     // at once; the rest wait. All of them go for the player, so it stays below what a wave may have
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
                case SiegeEventKind.Duel: case SiegeEventKind.Versus: case SiegeEventKind.FinalVersus: return "DUEL";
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
                case SiegeEventKind.Duel: case SiegeEventKind.Versus: case SiegeEventKind.FinalVersus: return "Duel";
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
                case SiegeEventKind.Versus: case SiegeEventKind.FinalVersus: return "The duel is lost. You are paid like everyone who watched";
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
                case SiegeEventKind.Versus: case SiegeEventKind.FinalVersus: return $"Defeat the other player. After {DuelSeconds:0} seconds the higher share of health left wins";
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
                case SiegeEventKind.Versus: case SiegeEventKind.FinalVersus: return $"The winner's choice of artefact. Everyone else gains {VersusGold(wave, scale)} gold, and experience";
                default: return "The artefact you choose. Losing costs nothing else";
            }
        }

        public static int VersusGold(int wave, float scale) => Mathf.FloorToInt(WavePay(wave) * VersusPay * scale);
    }
}
