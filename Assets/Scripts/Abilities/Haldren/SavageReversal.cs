using Anathema.Abilities.Vesper;
using Anathema.Combat;
using Anathema.Upgrades;
using UnityEngine;

namespace Anathema.Abilities.Haldren
{
    // Haldren's counter payoff: blood rage. The negated hit is answered with a savage axe burst that
    // damages the attacker, and the Haldren drinks in some of the violence as health. It also resets the axe rush
    // (Q) and empowers the next axe chop.
    [DefaultExecutionOrder(100)] // keep in step with Counter; not every Unity version inherits the attribute
    public class SavageReversal : Counter
    {
        [SerializeField] float retaliationDamage = 18f;
        [SerializeField] float healFraction = 0.1f; // of max health
        [SerializeField] float energyPerHit = 10f;
        [SerializeField] float burstRadius = 2.2f;
        [SerializeField] float enrageDuration = 4f;
        [SerializeField] Color burstColor = new Color(1f, 0.63f, 0.16f, 0.9f);

        public override string DisplayName => "Savage Reversal";
        protected override Color GlowColor => new Color(1f, 0.53f, 0.11f, 0.55f);
        protected override Color GuardColor => new Color(1f, 0.53f, 0.11f, 0.24f);

        protected override void OnCounterSuccess(GameObject attacker)
        {
            SlashEffect.Spawn(transform.position, Aim.AimDirection, burstRadius, 360f, 0.4f, burstColor);
            Health.Heal(Health.Max * healFraction, share: true);
            Enraged.Apply(gameObject, enrageDuration);

            // Blood rage: the rush is ready again and the next axe chop hits harder.
            var rush = GetComponent<WolfRush>();
            if (rush != null) rush.ResetCooldown();
            var chop = GetComponent<TwinFangs>();
            if (chop != null) chop.Empower();

            if (attacker == null) return;
            Health target = attacker.GetComponentInParent<Health>();
            if (target != null && target.Team != Health.Team)
            {
                float retaliation = retaliationDamage * (UpgradeState.Has(gameObject, HaldrenUpgrade.VengefulBlood) ? HaldrenUpgrade.VengefulRetaliationScale : 1f);
                Energy energy = GetComponent<Energy>();
                target.Strike(Hit.Direct(retaliation), gameObject, landed =>
                {
                    if (landed && energy != null) energy.Gain(energyPerHit);
                });
            }
        }
    }
}
