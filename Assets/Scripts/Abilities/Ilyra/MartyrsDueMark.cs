using Anathema.Combat;
using UnityEngine;

namespace Anathema.Abilities.Ilyra
{
    // Status effect for Keeper's Due: an enemy held by Ilyra's Ruby Verdict. Every direct hit one of her allies lands
    // on them heals that ally for a share of the damage (her own hits and damage over time don't count).
    // Held on the copy where the enemy's damage is resolved (the server online). The tether refreshes it from that same
    // copy for as long as Ruby Verdict holds, so it needs no network message; it lapses a moment after Ruby Verdict ends.
    public class MartyrsDueMark : MonoBehaviour
    {
        Health ilyra;
        Health health;
        float endTime;

        public static void Refresh(Health target, Health ilyra, float seconds)
        {
            if (target == null || ilyra == null || seconds <= 0f || !target.IsAuthority) return;
            if (target.IsDead || target.Structure) return;

            var mark = target.GetComponent<MartyrsDueMark>();
            if (mark == null) mark = target.gameObject.AddComponent<MartyrsDueMark>();
            mark.ilyra = ilyra;
            mark.endTime = Mathf.Max(mark.endTime, Time.time + seconds);
        }

        void OnEnable()
        {
            health = GetComponent<Health>();
            if (health != null) health.Damaged += OnDamaged;
        }

        void OnDisable()
        {
            if (health != null) health.Damaged -= OnDamaged;
        }

        void Update()
        {
            if (health == null || health.IsDead || ilyra == null || Time.time >= endTime) Destroy(this);
        }

        void OnDamaged(Health _, float amount, GameObject source)
        {
            if (health.LastHitDot || amount <= 0f || source == null || ilyra == null) return;
            if (source == ilyra.gameObject) return;
            if (!source.TryGetComponent(out Health attacker) || attacker.IsDead) return;
            if (attacker.Team != ilyra.Team || attacker.Team == health.Team) return;

            Healing.Apply(attacker, amount * IlyraUpgrade.MartyrsDueFraction, ilyra.gameObject);
        }
    }
}
