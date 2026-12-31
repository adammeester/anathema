using Anathema.Abilities.Bullgryn;
using Anathema.Abilities.Hospitaller;
using Anathema.Abilities.SanguinaryGuard;

namespace Anathema.Siege
{
    // What an ability does differently in Siege, added to its tooltip during a run. The roster's own text is the arena's and
    // stays as it is (CharacterSelectView). The rules themselves are in the abilities, behind Ability.SiegeRules.
    public static class SiegeKitText
    {
        // Empty for an ability that plays as it does in the arena. `ability` is its class name.
        public static string For(string ability, bool ex)
        {
            switch (ability)
            {
                case nameof(SanctifiedTether):
                    return $"Siege: when an enemy held by a beam dies, the beam moves to the nearest enemy within {N(SanctifiedTether.MoveReach)} m for its remaining time. Burning enemies builds 1 Faith per {N(HospitallerUpgrade.ZealDamagePerStack)} damage.";
                case nameof(Martyrdom):
                    return "Siege: if no ally is bound, the damage you take yourself increases the burst.";
                case nameof(ChaliceOffering):
                    return ex ? "" : $"Siege: also damages every enemy within its radius and can be used with only enemies in reach. If no teammate is healed, each enemy hit fills {N(ChaliceOffering.VitaePerCut)} Vitae, for up to {ChaliceOffering.MaxCutVitae} enemies.";
                case "DustForm":
                    return "Siege: if you pass through no ally, the heal is yours.";
                case nameof(BullCharge):
                    return "Siege: bosses can't be carried. Charging into one stuns it as a wall would.";
                case nameof(ChainHaul):
                    return "Siege: bosses can't be hauled. The hook stuns them instead.";
                default: return "";
            }
        }

        static string N(float value) => SiegeBoonCatalog.N(value);
    }
}
