using UnityEngine;

namespace Anathema.Siege
{
    // How experience turns into levels, and what a level gives.
    public static class SiegeLevels
    {
        public const int MaxLevel = 99; // out of reach: a run is meant to end before growth does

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

        // What a level adds besides attributes. Abilities grow mostly by their ranks (SiegeRanks), so a level alone adds little
        // to them.
        static readonly SiegeStats PerLevel = new SiegeStats { Health = 5f, AttackDamage = 0.05f };

        // LMB damage and attack speed multiply, so a hero whose attack speed grows fastest gains a little less of the other.
        const float AgilityHeroAttackDamage = 0.9f;

        static SiegeStats Flat(int levels, SiegeAttribute primary)
        {
            SiegeStats s = PerLevel * levels;
            if (primary == SiegeAttribute.Agility) s.AttackDamage *= AgilityHeroAttackDamage;
            return s;
        }

        // All that levels give a hero with this primary attribute, the attributes' worth included.
        public static SiegeStats Stats(int level, SiegeAttribute primary)
        {
            SiegeStats s = Flat(level - 1, primary);
            for (int i = 0; i < SiegeAttributes.Count; i++) s += SiegeAttributes.Worth(i, SiegeAttributes.PerLevel(i, primary) * (level - 1));
            return s;
        }

        // What so many levels give together: "+2 Strength, +1 Agility, +1 Intelligence, +5 maximum health, +5% LMB damage".
        // `middle` parts the attributes from the rest.
        public static string Describe(int levels, SiegeAttribute primary, string middle = ", ") =>
            SiegeAttributes.DescribeLevels(levels, primary) + middle + SiegeStatKind.Describe(Flat(levels, primary));
    }
}
