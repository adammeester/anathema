using System;

namespace Anathema.Siege
{
    // A champion's primary attribute is the one that grows fastest: "primary" in Resources/SiegeRanks/<Character>.json.
    public enum SiegeAttribute { None = -1, Strength, Agility, Intelligence }

    // Strength, Agility and Intelligence during a run. Each does one thing, for every champion: maximum health, attack speed,
    // or ability damage and healing. All three grow with every level, the primary one twice as fast, and from hero level 10
    // an ability point can buy more of any of them instead of an ability rank. They count from 0 at level 1, where a hero
    // is exactly the arena's champion.
    public static class SiegeAttributes
    {
        public const int Count = 3;
        public static readonly string[] Names = { "Strength", "Agility", "Intelligence" }, Short = { "STR", "AGI", "INT" };
        public static readonly string[] Raises = { "maximum health", "attack speed", "ability damage and healing" };

        public const int PrimaryPerLevel = 2, OtherPerLevel = 1;
        public const int FirstRankLevel = 10, LevelsPerRank = 2; // each attribute opens one more rank every two levels, for ever

        static readonly SiegeStats[] perPoint =
        {
            new SiegeStats { Health = 4f }, new SiegeStats { AttackSpeed = 0.015f }, new SiegeStats { AbilityDamage = 0.015f }
        };

        // Attack speed raises everything LMB does, so a rank of Agility holds fewer points than the others.
        static readonly int[] rankPoints = { 4, 2, 4 };

        public static SiegeAttribute Parse(string name) => (SiegeAttribute)Array.FindIndex(Names, n => string.Equals(n, name, StringComparison.OrdinalIgnoreCase));

        // A bare test player has no primary attribute and gets the smaller share of all three.
        public static int PerLevel(int attribute, SiegeAttribute primary) => attribute == (int)primary ? PrimaryPerLevel : OtherPerLevel;

        public static SiegeStats Worth(int attribute, int points) => perPoint[attribute] * points;

        // --- Ranks: bought with ability points, on the slots after the abilities' (SiegeRanks) ----------------------------------

        public const int MaxRank = 255; // only what the network's number holds: no run comes near it

        public static int SlotOf(int attribute) => SiegeRanks.Count + attribute;
        public static int OfSlot(int slot) => slot - SiegeRanks.Count;
        public static bool IsSlot(int slot) => slot >= SiegeRanks.Count && slot < SiegeRanks.Count + Count;

        public static int RankPoints(int attribute) => rankPoints[attribute];
        public static int LevelFor(int rank) => FirstRankLevel + (rank - 1) * LevelsPerRank;

        const int Bits = 8;

        // The ranks of all three in one number. `ranks` is by slot, as the hero holds them.
        public static int Pack(int[] ranks)
        {
            int packed = 0;
            for (int i = 0; i < Count; i++) packed |= ranks[SlotOf(i)] << (i * Bits);
            return packed;
        }

        public static int Unpack(int packed, int attribute) => (packed >> (attribute * Bits)) & MaxRank;

        // --- Words ---------------------------------------------------------------------------------------------------------------

        // "+2 Strength, +1 Agility, +1 Intelligence": what so many levels add.
        public static string DescribeLevels(int levels, SiegeAttribute primary)
        {
            var parts = new string[Count];
            for (int i = 0; i < Count; i++) parts[i] = $"+{PerLevel(i, primary) * levels} {Names[i]}";
            return string.Join(", ", parts);
        }
    }
}
