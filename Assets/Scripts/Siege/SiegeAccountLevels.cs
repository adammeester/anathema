using UnityEngine;

namespace Anathema.Siege
{
    // The level a player's account experience amounts to (PlayerAccount.Xp). The first ones come quickly, then each costs the
    // same, and there is no last one: experience never goes unused, however long someone plays.
    //
    // A run won on tier 0 pays 1000: level 10 takes six or seven of those, and from level 18 on a level takes two. Harder runs
    // pay more. Only the total is saved, so changing these numbers moves every account's level.
    public static class SiegeAccountLevels
    {
        const int First = 300, Step = 100, Most = 2000;

        public const int Sigils = 10; // paid once for every level reached: a tenth of a win

        // Experience needed to go from `level` to the next.
        public static int Cost(int level) => Mathf.Min(First + Step * (level - 1), Most);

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

        // The level a total amounts to; `xp` becomes what is left over.
        static void Split(ref int xp, out int level)
        {
            level = 1;
            while (Cost(level) < Most && xp >= Cost(level)) xp -= Cost(level++);
            if (Cost(level) < Most) return;
            level += xp / Most; // in one step, since a damaged save may claim any total
            xp %= Most;
        }
    }
}
