using System.Collections.Generic;

namespace Anathema.Siege
{
    // Curses taken from relics; each lasts for the rest of the run. Every one makes the run harder in one way and a little
    // easier in another, so which ones suit depends on what the players have built. Bit n of a mask is curse n.
    public static class SiegeCurses
    {
        sealed class Curse
        {
            public string Name;
            public uint Unlock; // the SiegeProfile.Unlocks bit it needs; 0 = in the pool from the first run
            public SiegeModifiers Effect;
        }

        static SiegeModifiers With(float health = 1f, float damage = 1f, float speed = 1f, float count = 1f, float heal = 1f, float respawn = 1f, float shrine = 1f) =>
            new SiegeModifiers { EnemyHealth = health, EnemyDamage = damage, EnemySpeed = speed, EnemyCount = count, WaveHeal = heal, RespawnDelay = respawn, ShrineDamage = shrine };

        // Add new ones at the end: the index is what travels between machines.
        static readonly Curse[] all =
        {
            new Curse { Name = "Swelling Tide", Effect = With(count: 1.3f, health: 0.9f) },
            new Curse { Name = "Iron Hides", Effect = With(health: 1.3f, speed: 0.9f) },
            new Curse { Name = "Frenzy", Effect = With(speed: 1.2f, health: 0.9f) },
            new Curse { Name = "Brutality", Effect = With(damage: 1.35f, count: 0.85f) },
            new Curse { Name = "Bitter Wounds", Effect = With(heal: 0.5f, respawn: 0.75f) },
            new Curse { Name = "Cracked Altar", Effect = With(shrine: 1.4f, damage: 0.9f) },
            new Curse { Name = "Long Night", Effect = With(respawn: 1.6f, heal: 1.3f), Unlock = SiegeProfile.WaveSix },
            new Curse { Name = "Few and Terrible", Effect = With(health: 1.5f, damage: 1.4f, count: 0.65f), Unlock = SiegeProfile.StrongShrine },
        };

        public static int Count => all.Length;

        // A curse not in play yet, or -1 when none is left.
        public static int Roll(uint active, uint unlocks, System.Random random)
        {
            var pool = new List<int>();
            for (int i = 0; i < all.Length; i++)
                if ((active & 1u << i) == 0 && (all[i].Unlock & ~unlocks) == 0) pool.Add(i);
            return pool.Count > 0 ? pool[random.Next(pool.Count)] : -1;
        }

        public static string Name(int curse) => Known(curse) ? all[curse].Name : "";

        // Written from the numbers, so the text can't disagree with the effect. The harder part comes first.
        public static string Description(int curse)
        {
            if (!Known(curse)) return "";
            SiegeModifiers m = all[curse].Effect;
            var harder = new List<string>();
            var easier = new List<string>();
            Say(m.EnemyHealth, "Enemies have {0} more health.", "Enemies have {0} less health.");
            Say(m.EnemyDamage, "Enemies deal {0} more damage.", "Enemies deal {0} less damage.");
            Say(m.EnemySpeed, "Enemies move {0} faster.", "Enemies move {0} slower.");
            Say(m.EnemyCount, "Waves bring {0} more enemies.", "Waves bring {0} fewer enemies.");
            Say(m.ShrineDamage, "The shrine takes {0} more damage.", "The shrine takes {0} less damage.");
            Say(m.RespawnDelay, "Fallen players return {0} later.", "Fallen players return {0} sooner.");
            // The one number where less is worse.
            if (m.WaveHeal < 1f) harder.Add("Healing after a wave is " + SiegeBoonCatalog.P(1f - m.WaveHeal) + " weaker.");
            else if (m.WaveHeal > 1f) easier.Add("Healing after a wave is " + SiegeBoonCatalog.P(m.WaveHeal - 1f) + " stronger.");
            harder.AddRange(easier);
            return string.Join(" ", harder);

            void Say(float value, string more, string less)
            {
                if (value > 1f) harder.Add(string.Format(more, SiegeBoonCatalog.P(value - 1f)));
                else if (value < 1f) easier.Add(string.Format(less, SiegeBoonCatalog.P(1f - value)));
            }
        }

        // Everything in play at once: the effects multiply.
        public static SiegeModifiers Modifiers(uint active)
        {
            SiegeModifiers total = SiegeModifiers.None;
            for (int i = 0; i < all.Length; i++)
            {
                if ((active & 1u << i) == 0) continue;
                SiegeModifiers m = all[i].Effect;
                total.EnemyHealth *= m.EnemyHealth;
                total.EnemyDamage *= m.EnemyDamage;
                total.EnemySpeed *= m.EnemySpeed;
                total.EnemyCount *= m.EnemyCount;
                total.WaveHeal *= m.WaveHeal;
                total.RespawnDelay *= m.RespawnDelay;
                total.ShrineDamage *= m.ShrineDamage;
            }
            return total;
        }

        static bool Known(int curse) => curse >= 0 && curse < all.Length;
    }
}
