using System.Collections.Generic;
using Anathema.Abilities.Bullgryn;
using Anathema.Abilities.GreyKnightInterceptor;
using Anathema.Abilities.Hospitaller;
using Anathema.Abilities.KhorneBerserker;
using Anathema.Abilities.Mandrake;
using Anathema.Abilities.OrkNob;
using Anathema.Abilities.PlagueSurgeon;
using Anathema.Abilities.Psyker;
using Anathema.Abilities.SkitariiRanger;
using Anathema.Abilities.Sorcerer;

namespace Anathema.Upgrades
{
    // Every talent in the game and its passive stats, per character. Characters are keyed the same way as
    // Resources/Stats/<Character>.json ("KhorneBerserker", ...). The trees players choose from are in TalentTrees.
    public static class UpgradeCatalog
    {
        static readonly Dictionary<string, UpgradeDef[]> ByCharacter = new Dictionary<string, UpgradeDef[]>
        {
            { "KhorneBerserker", BerserkerUpgrade.All },
            { "Psyker", PsykerUpgrade.All },
            { "GreyKnight", GreyKnightUpgrade.All },
            { "PlagueSurgeon", PlagueSurgeonUpgrade.All },
            { "Mandrake", MandrakeUpgrade.All },
            { "SkitariiRanger", RangerUpgrade.All },
            { "Hospitaller", HospitallerUpgrade.All },
            { "Bullgryn", BullgrynUpgrade.All },
            { "Sorcerer", SorcererUpgrade.All },
            { "SanguinaryGuard", Anathema.Abilities.SanguinaryGuard.GuardUpgrade.All },
            { "OrkNob", NobUpgrade.All },
        };

        public static UpgradeDef[] For(string character)
        {
            return character != null && ByCharacter.TryGetValue(character, out UpgradeDef[] list) ? list : null;
        }

        public static bool HasUpgrades(string character) => For(character) != null;

    }
}
