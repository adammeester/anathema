using Anathema.Abilities.Torvald;
using Anathema.Abilities.Ilyra;
using Anathema.Abilities.Caelith;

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
                case nameof(Heartstring):
                    return $"Siege: when an enemy held by a beam dies, the beam moves to the nearest enemy within {N(Heartstring.MoveReach)} m for its remaining time. Burning enemies builds 1 Faith per {N(IlyraUpgrade.ZealDamagePerStack)} damage.";
                case nameof(LastLight):
                    return "Siege: if no ally is bound, the damage you take yourself increases the burst.";
                case nameof(BloodGift):
                    return ex ? "" : $"Siege: also damages every enemy within its radius and can be used with only enemies in reach. If no teammate is healed, each enemy hit fills {N(BloodGift.HeartstonePerCut)} Heartstone, for up to {BloodGift.MaxCutHeartstone} enemies.";
                case "Driftwind":
                    return "Siege: if you pass through no ally, the heal is yours.";
                case nameof(Stampede):
                    return "Siege: bosses can't be carried. Charging into one stuns it as a wall would.";
                case nameof(IronHook):
                    return "Siege: bosses can't be hauled. The hook stuns them instead.";
                default: return "";
            }
        }

        static string N(float value) => SiegeBoonCatalog.N(value);
    }
}
