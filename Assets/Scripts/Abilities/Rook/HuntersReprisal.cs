using Anathema.Combat;
using UnityEngine;

namespace Anathema.Abilities.Rook
{
    // Rook's counter payoff: the negated hit is answered with a half-charged Hexpiercer shot fired
    // straight back at whoever triggered it, and Raven Vault is ready again.
    [DefaultExecutionOrder(100)] // keep in step with Hunter's Reprisal; not every Unity version inherits the attribute
    public class HuntersReprisal : Counter
    {
        public override string DisplayName => "Hunter's Reprisal";

        [Tooltip("Fraction of a full Hexpiercer charge the return shot carries (0.5 = half the charge duration).")]
        [SerializeField] float chargeFraction = 0.5f;

        protected override void OnCounterSuccess(GameObject attacker)
        {
            var vault = GetComponent<RavenVault>();
            if (vault != null) vault.Refresh();

            if (attacker == null) return;
            var shot = GetComponent<Hexpiercer>();
            if (shot == null || shot.RunLocked) return;

            Vector3 toAttacker = attacker.transform.position - transform.position;
            shot.CounterShot(toAttacker, chargeFraction);
        }
    }
}
