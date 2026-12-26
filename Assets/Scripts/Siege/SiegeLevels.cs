using System.Globalization;
using UnityEngine;

namespace Anathema.Siege
{
    // How experience turns into levels, and what a level gives.
    public static class SiegeLevels
    {
        public const int MaxLevel = 20;

        // Experience needed to go from `level` to the next.
        public static int Cost(int level) => 100 + 40 * (level - 1);

        public static int LevelOf(int xp)
        {
            Split(ref xp, out int level);
            return level;
        }

        // Experience gathered since the level was reached.
        public static int Into(int xp)
        {
            Split(ref xp, out _);
            return xp;
        }

        // Share of the way to the next level, 1 at the last one.
        public static float Progress(int xp)
        {
            Split(ref xp, out int level);
            return level >= MaxLevel ? 1f : Mathf.Clamp01((float)xp / Cost(level));
        }

        // The level a total amounts to; `xp` becomes what is left over.
        static void Split(ref int xp, out int level)
        {
            level = 1;
            while (level < MaxLevel && xp >= Cost(level)) xp -= Cost(level++);
        }

        // Abilities grow mostly by their ranks (SiegeRanks), so a level alone adds little to them.
        static readonly SiegeStats PerLevel = new SiegeStats { Health = 10f, AttackDamage = 0.05f, AbilityDamage = 0.02f, AttackSpeed = 0.02f };

        public static SiegeStats Stats(int level) => PerLevel * (level - 1);

        // What so many levels give together: "+10 maximum health, +2% attack speed, ...". `middle` parts the two halves.
        public static string Describe(int levels, string middle = ", ")
        {
            SiegeStats s = PerLevel * levels;
            return $"+{Mathf.RoundToInt(s.Health)} maximum health, +{P(s.AttackSpeed)} attack speed{middle}+{P(s.AttackDamage)} LMB damage, +{P(s.AbilityDamage)} ability damage and healing";

            static string P(float share) => (share * 100f).ToString("0.#", CultureInfo.InvariantCulture) + "%";
        }
    }
}
