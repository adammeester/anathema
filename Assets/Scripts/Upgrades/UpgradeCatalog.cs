using System.Collections.Generic;
using Anathema.Abilities.Torvald;
using Anathema.Abilities.Vesper;
using Anathema.Abilities.Ilyra;
using Anathema.Abilities.Haldren;
using Anathema.Abilities.Neth;
using Anathema.Abilities.Varkesh;
using Anathema.Abilities.Morcant;
using Anathema.Abilities.Vael;
using Anathema.Abilities.Rook;
using Anathema.Abilities.Sahar;

namespace Anathema.Upgrades
{
    // Every talent in the game and its passive stats, per character. Characters are keyed the same way as
    // Resources/Stats/<Character>.json ("Haldren", ...). The trees players choose from are in TalentTrees.
    public static class UpgradeCatalog
    {
        static readonly Dictionary<string, UpgradeDef[]> ByCharacter = new Dictionary<string, UpgradeDef[]>
        {
            { "Haldren", HaldrenUpgrade.All },
            { "Vael", VaelUpgrade.All },
            { "Vesper", VesperUpgrade.All },
            { "Morcant", MorcantUpgrade.All },
            { "Neth", NethUpgrade.All },
            { "Rook", RangerUpgrade.All },
            { "Ilyra", IlyraUpgrade.All },
            { "Torvald", TorvaldUpgrade.All },
            { "Sahar", SaharUpgrade.All },
            { "Caelith", Anathema.Abilities.Caelith.GuardUpgrade.All },
            { "Varkesh", VarkeshUpgrade.All },
        };

        public static UpgradeDef[] For(string character)
        {
            return character != null && ByCharacter.TryGetValue(character, out UpgradeDef[] list) ? list : null;
        }

        public static bool HasUpgrades(string character) => For(character) != null;

    }
}
