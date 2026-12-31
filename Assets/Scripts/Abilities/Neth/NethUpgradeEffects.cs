using Anathema.Combat;
using Anathema.Upgrades;
using UnityEngine;

namespace Anathema.Abilities.Neth
{
    // Applies Neth's upgrades that are not part of one ability's own code. Added by UpgradeState at runtime.
    //   Owner machine: Veilwalker (his stealth lives there; the heal is sent to the server).
    //   Where damage is resolved (the server online, which holds a copy of every Neth): Crippling Toxin (poison
    //   lives there) and the Wispflare burst upgrades (Smouldering Venom, Spreading Flame, Smothering Fire).
    // Everything else reads the upgrade mask in the ability it changes (NethUpgrade has the numbers).
    public class NethUpgradeEffects : MonoBehaviour
    {
        const float VeilwalkerInterval = 0.5f;

        static readonly Collider[] spreadBuffer = new Collider[128];

        Health health;
        UpgradeState upgrades;
        float nextVeilHeal;

        void Awake()
        {
            health = GetComponent<Health>();
            upgrades = GetComponent<UpgradeState>();
        }

        void OnEnable()
        {
            Poisoned.Applied += OnPoison;
            Poisoned.Ticked += OnPoison;
            WispBurn.Burst += OnWispBurnBurst;
        }

        void OnDisable()
        {
            Poisoned.Applied -= OnPoison;
            Poisoned.Ticked -= OnPoison;
            WispBurn.Burst -= OnWispBurnBurst;
        }

        public static bool Has(GameObject neth, int bit) => UpgradeState.Has(neth, bit);

        void Update()
        {
            if (health == null || health.IsReplica || health.IsDead || upgrades == null) return;

            // Veilwalker: a steady trickle of healing while hidden.
            if (!upgrades.Has(NethUpgrade.Veilwalker) || !Stealthed.IsStealthed(gameObject))
            {
                nextVeilHeal = Time.time + VeilwalkerInterval;
                return;
            }
            if (Time.time < nextVeilHeal) return;
            nextVeilHeal += VeilwalkerInterval;
            health.Heal(NethUpgrade.VeilwalkerHealPerSecond * VeilwalkerInterval, gameObject);
        }

        // Authority: Crippling Toxin. Every time this Neth's poison is laid or ticks, the victim is slowed by its
        // current stack count. The slow is short and topped up by each tick, so it fades soon after the poison ends
        // or bursts.
        void OnPoison(Health victim, GameObject source)
        {
            if (source != gameObject || victim == null || victim.IsDead || upgrades == null) return;
            if (!upgrades.Has(NethUpgrade.CripplingToxin)) return;
            if (!victim.TryGetComponent(out Poisoned poison) || poison.Stacks <= 0) return;

            int stacks = Mathf.Min(poison.Stacks, NethUpgrade.CripplingMaxStacks);
            Slowed.Apply(victim.gameObject, NethUpgrade.CripplingRefreshSeconds, stacks * NethUpgrade.CripplingSlowPerStack);
        }

        // Authority: a wispfire this Neth lit has just burst on `victim`.
        void OnWispBurnBurst(Health victim, GameObject source, float damagePerSecond, float duration)
        {
            if (source != gameObject || victim == null || upgrades == null) return;

            // Path of Wispflare: the burst brings the next bolt closer (his own machine runs the cooldown).
            if (upgrades.Has(NethUpgrade.PathOfWispBurn) && TryGetComponent(out Wispflare bolt))
                bolt.RefundFromAuthority(NethUpgrade.PathOfWispBurnRefund);

            // Smothering Fire: a deeper healing cut (CutHealing keeps the stronger share).
            if (!victim.IsDead && upgrades.Has(NethUpgrade.SmotheringFire))
                victim.CutHealing(NethUpgrade.SmotheringHealingCut, WispBurn.BurstHealingCutSeconds);

            // Smouldering Venom: the burst sets the poison off too.
            if (!victim.IsDead && upgrades.Has(NethUpgrade.WitchfireVenom))
                Poisoned.DetonateNow(victim.gameObject);

            // Spreading Flame: nearby enemies catch a weaker wispfire (lit by this Neth, so his hits burst it too).
            if (upgrades.Has(NethUpgrade.SpreadingFlame) && health != null)
            {
                float spreadDps = damagePerSecond * NethUpgrade.SpreadingFlameStrength;
                Vector3 at = victim.transform.position + Vector3.up;
                int count = Physics.OverlapSphereNonAlloc(at, NethUpgrade.SpreadingFlameRadius, spreadBuffer, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < count; i++)
                {
                    Health other = spreadBuffer[i].GetComponentInParent<Health>();
                    if (other == null || other == victim || other == health || other.IsDead || other.Structure || other.Team == health.Team) continue;
                    if (WispBurn.IsBurningForReal(other.gameObject)) continue; // don't weaken or refresh a burn already going
                    WispBurn.Apply(other.gameObject, gameObject, spreadDps, duration);
                }
            }
        }
    }
}
