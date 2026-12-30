using System.Collections.Generic;

namespace Anathema.Siege
{
    // Whose creatures the common enemies are. Only their looks and names: what a swarmer, a marksman or a brute does, and how
    // tough and wide it is, is the same in every theme.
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

        // The models a kind has in a theme; an elite, whatever its kind, has its own. Empty for bosses, gate wardens and the
        // enemies of events, which belong to no theme.
        public static IReadOnlyList<string> ModelsOf(SiegeTheme theme, SiegeEnemyKind kind, bool elite)
        {
            if (kind > SiegeEnemyKind.Brute) return none;
            Cast cast = casts[(int)theme];
            return elite ? cast.Elite : kind == SiegeEnemyKind.Marksman ? cast.Marksmen : kind == SiegeEnemyKind.Brute ? cast.Brutes : cast.Swarmers;
        }

        // Which of them this enemy is; null for one that belongs to no theme. Decided by its number, which every machine knows,
        // so all of them show the same.
        public static string ModelOf(SiegeTheme theme, SiegeEnemyKind kind, bool elite, int id)
        {
            IReadOnlyList<string> models = ModelsOf(theme, kind, elite);
            return models.Count == 0 ? null : models[(int)((uint)id % models.Count)];
        }

        // What players read. The model's own name if it has no other.
        public static string NameOf(string model) => names.TryGetValue(model, out string name) ? name : model;

        sealed class Cast
        {
            public string[] Swarmers, Marksmen, Brutes, Elite;
        }

        static readonly string[] none = { };

        static readonly Cast[] casts = // by theme
        {
            new Cast
            {
                Swarmers = new[] { "CinderKnives", "Tollguard" },
                Marksmen = new[] { "Rotshot", "FrostWick" },
                Brutes = new[] { "IronAbbot" },
                Elite = new[] { "VeilMother" },
            },
            new Cast
            {
                Swarmers = new[] { "Briarling", "Coalreaver" },
                Marksmen = new[] { "Riftbloom" },
                Brutes = new[] { "Undertow" },
                Elite = new[] { "Undertow" },
            },
            new Cast
            {
                Swarmers = new[] { "Cindermaw", "Pitweaver" },
                Marksmen = new[] { "Spinebile", "Veilskate" },
                Brutes = new[] { "Goreplough" },
                Elite = new[] { "Rimehart" },
            },
            new Cast
            {
                Swarmers = new[] { "KnifeSaint", "Ashfang", "TollBastion" },
                Marksmen = new[] { "Rotwarden", "WinterOracle", "NightSail", "BileCrown" },
                Brutes = new[] { "FurnaceKing", "Tidecrusher", "Broodspire" },
                Elite = new[] { "BloomRegent" },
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
