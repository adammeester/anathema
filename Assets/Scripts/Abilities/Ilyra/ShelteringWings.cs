using Anathema.Combat;
using UnityEngine;

namespace Anathema.Abilities.Ilyra
{
    // Space: Sheltering Wings, Ilyra's counter. The caught hit is negated; she and every ally near her are
    // healed, and the attacker is struck by a flash of light that silences them for a moment.
    [DefaultExecutionOrder(100)] // keep in step with Counter
    public class ShelteringWings : Counter
    {
        [SerializeField] float heal = 22f;
        [SerializeField] float healRadius = 6f;
        [SerializeField] float smiteDamage = 6f;
        [SerializeField] float silenceSeconds = 1.2f;

        public override string DisplayName => "Sheltering Wings";

        protected override void OnCounterSuccess(GameObject attacker)
        {
            IlyraFx.Burst(transform.position, healRadius, new Color(1f, 0.9f, 0.5f, 0.8f), 0.5f, 0.5f);
            // Sanctuary: a blow turned aside is faith rewarded. (This payoff runs on her own machine, where Faith lives.)
            if (IlyraUpgrade.Has(gameObject, IlyraUpgrade.Sanctuary))
                Faith.For(gameObject).AddStacks(IlyraUpgrade.SanctuaryFaith);
            // Vow of Protection: everyone she heals is shielded too.
            bool protection = IlyraUpgrade.Has(gameObject, IlyraUpgrade.VowOfProtection);
            foreach (Health h in FindObjectsByType<Health>())
            {
                if (h.IsDead || h.Structure || h.Team != Health.Team) continue;
                Vector3 d = h.transform.position - transform.position;
                d.y = 0f;
                if (d.magnitude > healRadius) continue;
                Healing.Apply(h, heal, gameObject);
                if (protection)
                    Barrier.Grant(h.gameObject, IlyraUpgrade.ProtectionBarrier, IlyraUpgrade.ProtectionSeconds, IlyraUpgrade.ProtectionBarrier, gameObject);
            }

            if (attacker == null) return;
            Health victim = attacker.GetComponent<Health>();
            if (victim != null && !victim.IsDead && victim.Team != Health.Team)
                victim.Strike(Hit.Direct(Woundkeeper.Scale(Health, smiteDamage)).WithSilence(silenceSeconds, true), gameObject);
        }
    }
}
