using System.Collections.Generic;

namespace Anathema.Siege
{
    // Whose creatures the common enemies are: their looks and names, how fast and tough they are, and how they fight
    // (SiegeBrain.ForGrunt). How wide and tall one is, how many come and what a kill pays go by its kind alone.
    public enum SiegeTheme : byte
    {
        Choir,
        Brood,
        Hunt,
        Court,
    }

    // Every destroyed gate brings the next theme. An enemy keeps the one it came with, so those on the field when a gate falls
    // don't change their shape in front of the players.
    public static class SiegeThemes
    {
        public static readonly SiegeTheme[] All = { SiegeTheme.Choir, SiegeTheme.Brood, SiegeTheme.Hunt, SiegeTheme.Court };

        public static SiegeTheme After(int gatesDown) => All[gatesDown <= 0 ? 0 : gatesDown >= All.Length ? All.Length - 1 : gatesDown];

        public static string Name(SiegeTheme theme)
        {
            switch (theme)
            {
                case SiegeTheme.Brood: return "The Rift Brood";
                case SiegeTheme.Hunt: return "The Wild Hunt";
                case SiegeTheme.Court: return "The Fell Court";
                default: return "The Ashen Choir";
            }
        }

        // Against the same kind of the first theme. None is meant to be harder than another, since a fallen gate already makes
        // everybody stronger (SiegeGateTuning.EnemyGrowth): the slow are tough, the fast fall quickly.
        public static float HealthScale(SiegeTheme theme, SiegeEnemyKind kind)
        {
            if (kind > SiegeEnemyKind.Brute) return 1f;
            switch (theme)
            {
                case SiegeTheme.Brood: return kind == SiegeEnemyKind.Swarmer ? 15f / 11f : 1.1f;
                case SiegeTheme.Hunt: return kind == SiegeEnemyKind.Swarmer ? 8f / 11f : 0.85f;
                case SiegeTheme.Court: return kind == SiegeEnemyKind.Swarmer ? 13f / 11f : 1f;
                default: return 1f;
            }
        }

        // The Hunt's swarmers are the only common enemies faster than a champion walks (4.8 to 5.2).
        public static float SpeedScale(SiegeTheme theme, SiegeEnemyKind kind)
        {
            if (kind > SiegeEnemyKind.Brute) return 1f;
            switch (theme)
            {
                case SiegeTheme.Brood: return kind == SiegeEnemyKind.Swarmer ? 3.7f / 4.3f : 0.9f;
                case SiegeTheme.Hunt: return kind == SiegeEnemyKind.Swarmer ? 5.3f / 4.3f : 1.2f;
                default: return 1f;
            }
        }

        // The models a kind has in a theme; an elite, whatever its kind, has its own. Empty for bosses, gate wardens and the
        // enemies of events, which belong to no theme.
        public static IReadOnlyList<string> ModelsOf(SiegeTheme theme, SiegeEnemyKind kind, bool elite)
        {
            if (kind > SiegeEnemyKind.Brute) return none;
            return System.Array.ConvertAll(LooksOf(theme, kind, elite), look => look.Model);
        }

        static Look[] LooksOf(SiegeTheme theme, SiegeEnemyKind kind, bool elite)
        {
            Cast cast = casts[(int)theme];
            return elite ? cast.Elite : kind == SiegeEnemyKind.Marksman ? cast.Marksmen : kind == SiegeEnemyKind.Brute ? cast.Brutes : cast.Swarmers;
        }

        // Which of them this enemy is; null for one that belongs to no theme. Decided by its number, which every machine knows,
        // so all of them show the same.
        public static string ModelOf(SiegeTheme theme, SiegeEnemyKind kind, bool elite, int id)
        {
            return kind > SiegeEnemyKind.Brute ? null : LookOf(theme, kind, elite, id).Model;
        }

        // The same with the size it is shown at. For the common kinds only.
        public static Look LookOf(SiegeTheme theme, SiegeEnemyKind kind, bool elite, int id)
        {
            Look[] looks = LooksOf(theme, kind, elite);
            // Stirred first: a kind that comes every so many enemies would otherwise be the same model each time.
            uint mixed = unchecked((uint)id * 2654435761u) >> 16;
            return looks[(int)(mixed % (uint)looks.Length)];
        }

        // A model, and what its size is multiplied by. All of a kind are hit alike (SiegeFigure), so its body should fill about
        // the space that kind takes up: 0.8 m wide and 1.6 m tall for a swarmer, 0.84 and 2.1 for a marksman, 1.6 and 2.6 for a
        // brute. Horns, wings, tails and weapons may stick out. An elite is a brute shown another 1.35 times as large (SiegeEnemy).
        public readonly struct Look
        {
            public readonly string Model;
            public readonly float Size;

            public Look(string model, float size)
            {
                Model = model;
                Size = size;
            }

            public static implicit operator Look((string model, float size) look) => new Look(look.model, look.size);
        }

        // What players read. The model's own name if it has no other.
        public static string NameOf(string model) => names.TryGetValue(model, out string name) ? name : model;

        sealed class Cast
        {
            public Look[] Swarmers, Marksmen, Brutes, Elite;
        }

        static readonly string[] none = { };

        // Few enemies come once the last gate is down, so the Fell Court would hardly be seen. Its creatures are the elites of the
        // other three families, and so they come as those too.
        static readonly Cast[] casts = // by theme
        {
            new Cast
            {
                Swarmers = new Look[] { ("CinderKnives", 1.25f), ("Tollguard", 1.25f) },
                Marksmen = new Look[] { ("Rotshot", 1.6f), ("FrostWick", 1.5f) },
                Brutes = new Look[] { ("IronAbbot", 1.05f) },
                Elite = new Look[] { ("VeilMother", 1f), ("KnifeSaint", 1f), ("TollBastion", 1f) },
            },
            new Cast
            {
                Swarmers = new Look[] { ("Briarling", 2f), ("Coalreaver", 1.3f) },
                Marksmen = new Look[] { ("Riftbloom", 1.4f) },
                Brutes = new Look[] { ("Undertow", 1.7f) },
                Elite = new Look[] { ("Tidecrusher", 0.85f), ("FurnaceKing", 0.92f), ("BloomRegent", 0.95f) },
            },
            new Cast
            {
                Swarmers = new Look[] { ("Cindermaw", 0.95f), ("Pitweaver", 0.75f) },
                Marksmen = new Look[] { ("Spinebile", 1.05f), ("Veilskate", 0.8f) },
                Brutes = new Look[] { ("Goreplough", 0.9f) },
                Elite = new Look[] { ("Rimehart", 0.95f), ("Ashfang", 0.8f), ("Broodspire", 0.75f) },
            },
            new Cast
            {
                Swarmers = new Look[] { ("KnifeSaint", 0.68f), ("Ashfang", 0.55f), ("TollBastion", 0.68f) },
                Marksmen = new Look[] { ("Rotwarden", 0.85f), ("WinterOracle", 0.87f), ("NightSail", 0.5f), ("BileCrown", 0.55f) },
                Brutes = new Look[] { ("FurnaceKing", 1.1f), ("Tidecrusher", 0.9f), ("Broodspire", 0.85f) },
                Elite = new Look[] { ("BloomRegent", 1f) },
            },
        };

        // Only where the model's name is more than one word.
        static readonly Dictionary<string, string> names = new Dictionary<string, string>
        {
            { "CinderKnives", "Cinder Knives" },
            { "FrostWick", "Frostwick" },
            { "IronAbbot", "Iron Abbot" },
            { "VeilMother", "Veil Mother" },
            { "KnifeSaint", "Knife Saint" },
            { "TollBastion", "Toll Bastion" },
            { "WinterOracle", "Winter Oracle" },
            { "NightSail", "Night Sail" },
            { "BileCrown", "Bile Crown" },
            { "FurnaceKing", "Furnace King" },
            { "BloomRegent", "Bloom Regent" },
        };
    }
}
