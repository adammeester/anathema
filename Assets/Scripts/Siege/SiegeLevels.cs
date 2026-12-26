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
            int level = 1;
            while (level < MaxLevel && xp >= Cost(level)) xp -= Cost(level++);
            return level;
        }

        // Share of the way to the next level, 1 at the last one.
        public static float Progress(int xp)
        {
            int level = 1;
            while (level < MaxLevel && xp >= Cost(level)) xp -= Cost(level++);
            return level >= MaxLevel ? 1f : Mathf.Clamp01((float)xp / Cost(level));
        }

        static readonly SiegeStats PerLevel = new SiegeStats { Health = 10f, AttackDamage = 0.05f, AbilityDamage = 0.05f, AttackSpeed = 0.02f };

        public static SiegeStats Stats(int level) => PerLevel * (level - 1);
    }
}
