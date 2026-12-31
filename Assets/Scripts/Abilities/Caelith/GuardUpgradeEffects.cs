using Anathema.Combat;
using Anathema.Upgrades;
using UnityEngine;

namespace Anathema.Abilities.Caelith
{
    // Applies Caelith's upgrades that aren't read straight from the abilities: cooldown scales and Iron
    // Halo. Added by UpgradeState at runtime. Owner machine only (cooldowns and the shield are decided there; the
    // shield is handed to the server by Barrier.Grant).
    public class GuardUpgradeEffects : MonoBehaviour
    {
        Health health;
        UpgradeState upgrades;
        Wingstrike rush;
        bool haloUsed;

        void Awake()
        {
            health = GetComponent<Health>();
            upgrades = GetComponent<UpgradeState>();
            rush = GetComponent<Wingstrike>();
        }

        void Update()
        {
            if (health == null || upgrades == null || health.IsReplica) return;

            // Gilded Ward is once per round: it rearms in the prep phase before each round.
            if (Anathema.Net.NetGame.InPrep) haloUsed = false;

            if (rush != null) rush.CooldownScale = upgrades.Has(GuardUpgrade.CrimsonMomentum) ? GuardUpgrade.MomentumCooldownScale : 1f;

            if (upgrades.Has(GuardUpgrade.IronHalo) && !haloUsed && !health.IsDead && health.Normalized <= GuardUpgrade.IronHaloThreshold)
            {
                haloUsed = true;
                Barrier.Grant(gameObject, GuardUpgrade.IronHaloShield, GuardUpgrade.IronHaloSeconds, GuardUpgrade.IronHaloShield, gameObject);
                Ilyra.IlyraFx.Burst(transform.position, 1.6f, CaelithKit.Gold, 0.5f, 1f);
                Sfx.PlayAt(Sfx.MagicImpact, transform.position, 0.35f, 1.1f, 1.2f, 0.6f);
            }
        }
    }
}
