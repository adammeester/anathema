using System;
using System.Collections.Generic;
using UnityEngine;

namespace Anathema.Siege
{
    // Something a player works towards between runs.
    public sealed class SiegeMilestone
    {
        public readonly string Name;        // what is unlocked
        public readonly string Requirement; // how
        readonly uint bit;

        internal SiegeMilestone(uint bit, string name, string requirement)
        {
            this.bit = bit;
            Name = name;
            Requirement = requirement;
        }

        internal uint Bit => bit;
        public bool Unlocked => (SiegeProfile.Unlocks & bit) != 0;
    }

    // What this player has unlocked between runs: more options, never more power. Kept in this machine's PlayerPrefs, so
    // anything missing or unreadable there simply counts as not done yet.
    public static class SiegeProfile
    {
        // The bits of Unlocks. They are saved: never renumber them.
        public const uint FirstBoss = 1u << 0, WaveEight = 1u << 1, Victory = 1u << 2, CursedVictory = 1u << 3, SoloVictory = 1u << 4,
                          Champions = 1u << 5, WaveSix = 1u << 6, StrongShrine = 1u << 7;

        const int CursesNeeded = 2, ChampionsNeeded = 3;
        const float ShrineNeeded = 0.5f;

        public const string RealPrefix = "Anathema.Siege.";
        // Tests point this somewhere else, so they never touch the player's own progress.
        public static string Prefix { get; set; } = RealPrefix;

        static string UnlocksKey => Prefix + "Unlocks";
        static string BestWaveKey => Prefix + "BestWave";
        static string VictoriesKey => Prefix + "Victories";
        static string ChampionsKey => Prefix + "Champions"; // comma-separated
        static string PartySizeKey => Prefix + "PartySize";
        static string LastFinalBossKey => Prefix + "LastFinalBoss";
        static string LanesKey => Prefix + "Lanes";
        static string DuelsKey => Prefix + "Duels";
        static string TierWinsKey => Prefix + "TierWins";   // a bit per difficulty tier won on
        static string TierWaveKey(int tier) => Prefix + "TierWave" + tier; // the furthest wave on it, those past a victory included

        static readonly SiegeMilestone[] milestones =
        {
            new SiegeMilestone(FirstBoss, Upgrade(SiegeBoonCatalog.BreakersEye), "Defeat a boss"),
            new SiegeMilestone(WaveSix, Curse(6), "Reach wave 6"),
            new SiegeMilestone(WaveEight, Upgrade(SiegeBoonCatalog.ThornBurst), "Reach wave 8"),
            new SiegeMilestone(Champions, Upgrade(SiegeBoonCatalog.PractisedHands), "Finish runs with " + ChampionsNeeded + " different champions"),
            new SiegeMilestone(Victory, Upgrade(SiegeBoonCatalog.Skyfall), "Win a run"),
            new SiegeMilestone(SoloVictory, Upgrade(SiegeBoonCatalog.KineticFlow), "Win a run alone"),
            new SiegeMilestone(CursedVictory, Upgrade(SiegeBoonCatalog.GlassOath), "Win a run with " + CursesNeeded + " or more curses"),
            new SiegeMilestone(StrongShrine, Curse(7), "Win a run with the shrine at " + Mathf.RoundToInt(ShrineNeeded * 100f) + "% health or more"),
        };

        static string Upgrade(int id) => "Upgrade: " + SiegeBoonCatalog.Get(id).Name;
        static string Curse(int id) => "Curse: " + SiegeCurses.Name(id);

        public static IReadOnlyList<SiegeMilestone> Milestones => milestones;

        public static uint Unlocks
        {
            get
            {
                uint known = 0;
                foreach (SiegeMilestone m in milestones) known |= m.Bit;
                return (uint)PlayerPrefs.GetInt(UnlocksKey, 0) & known;
            }
        }

        // The furthest wave ever reached on the way to a victory, 0 before the first run.
        public static int BestWave => Mathf.Clamp(PlayerPrefs.GetInt(BestWaveKey, 0), 0, MostWaves);
        public static int Victories => Mathf.Max(0, PlayerPrefs.GetInt(VictoriesKey, 0));

        // The number of players last chosen on the Siege page; alone until one is. Not progress, just not asked for twice.
        public static int PartySize
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(PartySizeKey, 1), 1, SiegeTuning.MaxPlayers);
            set => PlayerPrefs.SetInt(PartySizeKey, Mathf.Clamp(value, 1, SiegeTuning.MaxPlayers));
        }

        // The final boss last met in a run this machine decided, so that the next run ends with another. Null before the first.
        public static SiegeEnemyKind? LastFinalBoss
        {
            get
            {
                var kind = (SiegeEnemyKind)Mathf.Clamp(PlayerPrefs.GetInt(LastFinalBossKey, 0), 0, 255);
                return Array.IndexOf(SiegeFinalBosses.All, kind) >= 0 ? kind : (SiegeEnemyKind?)null;
            }
            set => PlayerPrefs.SetInt(LastFinalBossKey, value.HasValue ? (int)value.Value : 0);
        }

        // The game settings (SiegeRules) this player last chose, alone or as a lobby's leader: what the next one they open is set to.
        public static int Lanes
        {
            get
            {
                int lanes = PlayerPrefs.GetInt(LanesKey, SiegeRules.DefaultLanes);
                return lanes >= SiegeRules.MinLanes && lanes <= SiegeMap.MaxLanes ? lanes : SiegeRules.DefaultLanes;
            }
            set
            {
                PlayerPrefs.SetInt(LanesKey, Mathf.Clamp(value, SiegeRules.MinLanes, SiegeMap.MaxLanes));
                PlayerPrefs.Save(); // kept even if the game is ended the hard way
            }
        }

        public static bool Duels
        {
            get => PlayerPrefs.GetInt(DuelsKey, SiegeRules.DefaultDuels ? 1 : 0) != 0;
            set
            {
                PlayerPrefs.SetInt(DuelsKey, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        // --- Per difficulty tier (SiegeDifficulty) ------------------------------------------------------------------------
        // Progress saved before there were tiers was all made on tier 0, and counts as that until something is recorded.

        const int MostWaves = 999; // what is shown for a record beyond it

        static int TierWins => PlayerPrefs.HasKey(TierWinsKey) ? PlayerPrefs.GetInt(TierWinsKey, 0) : Victories > 0 ? 1 : 0;

        public static bool WonOn(int tier) => tier >= 0 && tier <= SiegeDifficulty.Highest && (TierWins & 1 << tier) != 0;

        // The furthest wave reached on this tier, 0 if it was never played.
        public static int BestWaveOn(int tier) =>
            Mathf.Clamp(PlayerPrefs.GetInt(TierWaveKey(tier), tier == 0 ? BestWave : 0), 0, MostWaves);

        // The highest tier this player may choose: the one above the highest they have won on. A tier has every rule of those
        // below it, so winning on one a friend had opened makes up for those in between.
        public static int OpenTier
        {
            get
            {
                for (int tier = SiegeDifficulty.Highest; tier >= 0; tier--)
                    if (WonOn(tier)) return SiegeDifficulty.Clamp(tier + 1);
                return 0;
            }
        }

        // A wave reached past the victory. The run itself is recorded already.
        public static void RecordWave(int tier, int wave)
        {
            KeepTiersApart();
            if (wave <= BestWaveOn(tier)) return;
            PlayerPrefs.SetInt(TierWaveKey(tier), wave);
            PlayerPrefs.Save();
        }

        // From here on the older keys count runs on every tier, so what they say of tier 0 is written down first.
        static void KeepTiersApart()
        {
            if (!PlayerPrefs.HasKey(TierWinsKey)) PlayerPrefs.SetInt(TierWinsKey, TierWins);
            if (!PlayerPrefs.HasKey(TierWaveKey(0))) PlayerPrefs.SetInt(TierWaveKey(0), BestWaveOn(0));
        }

        // Every machine, once, when a run is won or lost: notes this player's progress and returns what it newly unlocked. What
        // follows a victory only counts for the furthest wave (RecordWave).
        public static List<string> RecordRun(SiegeRunResult result)
        {
            int reached = Mathf.Clamp(result.Won ? result.WavesCleared : result.WavesCleared + 1, 1, MostWaves);
            RecordWave(result.Tier, reached);
            if (result.Won) PlayerPrefs.SetInt(TierWinsKey, TierWins | 1 << SiegeDifficulty.Clamp(result.Tier));
            PlayerPrefs.SetInt(BestWaveKey, Mathf.Max(BestWave, reached));
            if (result.Won) PlayerPrefs.SetInt(VictoriesKey, Victories + 1);

            var champions = new SortedSet<string>(StringComparer.Ordinal);
            foreach (string name in PlayerPrefs.GetString(ChampionsKey, "").Split(','))
                if (name.Trim().Length > 0) champions.Add(Upgrades.SavedBuilds.CurrentName(name.Trim()));
            if (!string.IsNullOrWhiteSpace(result.Champion)) champions.Add(result.Champion.Trim().Replace(",", ""));
            PlayerPrefs.SetString(ChampionsKey, string.Join(",", champions));

            uint before = Unlocks, earned = 0;
            if (result.BossesKilled >= 1) earned |= FirstBoss;
            if (reached >= 6) earned |= WaveSix;
            if (reached >= 8) earned |= WaveEight;
            if (champions.Count >= ChampionsNeeded) earned |= Champions;
            if (result.Won)
            {
                earned |= Victory;
                if (result.Players == 1) earned |= SoloVictory;
                // Every curse the run was under, wherever it came from.
                if (result.Curses + SiegeDifficulty.StartingCurses(result.Tier) >= CursesNeeded) earned |= CursedVictory;
                if (result.ShrineShare >= ShrineNeeded) earned |= StrongShrine;
            }
            PlayerPrefs.SetInt(UnlocksKey, (int)(before | earned));
            PlayerPrefs.Save();

            var names = new List<string>();
            foreach (SiegeMilestone m in milestones)
                if ((earned & ~before & m.Bit) != 0) names.Add(m.Name);
            return names;
        }

        // Forgets everything saved under the current Prefix, the account included.
        public static void Clear()
        {
            foreach (string key in new[] { UnlocksKey, BestWaveKey, VictoriesKey, ChampionsKey, TierWinsKey, PartySizeKey, LanesKey, DuelsKey, LastFinalBossKey }) PlayerPrefs.DeleteKey(key);
            for (int tier = 0; tier <= SiegeDifficulty.Highest; tier++) PlayerPrefs.DeleteKey(TierWaveKey(tier));
            PlayerAccount.Clear();
        }
    }
}
