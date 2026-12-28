using System.Collections.Generic;
using UnityEngine;

namespace Anathema.Siege
{
    // How hard a run is. Tier 0 is the run as it is tuned in SiegeTuning. Every tier above it adds one rule to all of those
    // below, so a higher one is always the harder one, and changes what players have to do rather than how large the numbers
    // are. Winning on a tier opens the next (SiegeProfile.OpenTier). The rules hold past the last wave too.
    public static class SiegeDifficulty
    {
        public const int Highest = 5;

        // The tier each rule comes in on.
        const int Vanguard = 1, Cursed = 2, ShortBreaks = 3, FastBosses = 4, SecondBoss = 5;

        public const float ShortBreakSeconds = 12f;  // enough to buy one thing at the merchant and be back at a gate
        public const float DenseArrival = 0.7f;      // share of the usual time a wave comes in over, or a player who never waits for the break wouldn't notice the rule
        public const float FastBossTime = 0.8f;      // share of the usual time a boss's blows take: the quickest still gives over half a second of warning
        public const float SecondBossHealth = 0.7f;  // share of its own: about half as much as the boss it joins

        // Players choose the hardest tier they can win, so each step pays for more lost runs along the way than the one before.
        static readonly float[] pay = { 1f, 1.25f, 1.5f, 1.8f, 2.1f, 2.5f };

        public static int Clamp(int tier) => Mathf.Clamp(tier, 0, Highest);

        // What a run on this tier pays the account, times what tier 0 pays.
        public static float AccountScale(int tier) => pay[Clamp(tier)];

        public static string Name(int tier) => Clamp(tier) == 0 ? "Normal" : "Tier " + Clamp(tier);

        // --- What the rules do ----------------------------------------------------------------------------------------------

        public static int StartingCurses(int tier) => tier >= Cursed ? 1 : 0;
        public static float BreakSeconds(int tier) => tier >= ShortBreaks ? ShortBreakSeconds : SiegeTuning.BreakSeconds;
        public static float ArrivalTime(int tier) => tier >= ShortBreaks ? DenseArrival : 1f;
        public static float BossTime(int tier) => tier >= FastBosses ? FastBossTime : 1f;
        // The first boss has none before it.
        public static bool HasSecondBoss(int tier, int wave) => tier >= SecondBoss && SiegeTuning.IsBossWave(wave) && wave > SiegeTuning.BossEvery;
        public static SiegeEnemyKind SecondBossOf(int wave) => SiegeTuning.BossOf(wave - SiegeTuning.BossEvery);

        // How many bosses have fallen once this many waves are cleared, those that came back included.
        public static int BossesBy(int tier, int waves) =>
            SiegeTuning.BossesBy(waves) + (tier >= SecondBoss ? Mathf.Max(0, SiegeTuning.BossesBy(waves) - 1) : 0);

        // Changes the enemies of a wave as planned (SiegeTuning.Plan).
        public static void Apply(int tier, int wave, List<SiegeSpawn> plan)
        {
            if (tier >= Vanguard && !SiegeTuning.IsBossWave(wave))
            {
                // One of the wave's own brutes rather than one more, so the wave is worth what it was. The order is random already.
                int brute = plan.FindIndex(s => s.Kind == SiegeEnemyKind.Brute);
                if (brute >= 0) plan[brute] = new SiegeSpawn { Kind = SiegeEnemyKind.Brute, Elite = true, Vanguard = true };
            }
            if (HasSecondBoss(tier, wave)) plan.Insert(1, new SiegeSpawn { Kind = SecondBossOf(wave), Returning = true });
        }

        // --- What the player reads ------------------------------------------------------------------------------------------

        // The rule a tier adds, in two or three words.
        public static string RuleName(int tier)
        {
            switch (tier)
            {
                case Vanguard: return "Elite brutes";
                case Cursed: return "Cursed start";
                case ShortBreaks: return "Shorter breaks";
                case FastBosses: return "Faster bosses";
                case SecondBoss: return "Second boss";
                default: return "";
            }
        }

        // The rule a tier adds, written from the numbers.
        public static string Rule(int tier)
        {
            switch (tier)
            {
                case Vanguard:
                    return $"From wave {SiegeTuning.BruteFrom}, one brute in every wave without a boss is an elite: {SiegeTuning.EliteHealth:0.#} times the health and {Percent(SiegeTuning.EliteDamage - 1f)} more damage.";
                case Cursed:
                    return "The run starts under a random curse. Unlike a relic's, it doesn't raise the gold and experience from kills.";
                case ShortBreaks:
                    return $"Breaks last {ShortBreakSeconds:0} seconds instead of {SiegeTuning.BreakSeconds:0}, and the enemies of a wave arrive in {Percent(1f - DenseArrival)} less time.";
                case FastBosses:
                    return $"Every attack of a boss takes {Percent(1f - FastBossTime)} less time: a shorter warning, and a shorter opening after it.";
                case SecondBoss:
                    return $"From wave {SiegeTuning.BossEvery * 2}, the boss before it returns beside every boss, with {Percent(SecondBossHealth)} of its health. The wave lasts until both have fallen.";
                default:
                    return $"Defend the shrine through {SiegeTuning.WaveCount} waves, alone or with up to {SiegeTuning.MaxPlayers - 1} others.";
            }
        }

        static string Percent(float share) => Mathf.RoundToInt(share * 100f) + "%";
    }
}
