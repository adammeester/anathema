using Anathema.Combat;
using UnityEngine;

namespace Anathema.Abilities.Morcant
{
    // Ultimate (F): Amber Reliquary. Costs a full energy bar. Wraps an ally in a shield of plague-light: aim at the ally
    // nearest the cursor (within range) and press F. With no ally near the cursor, Morcant wards himself.
    // The ward absorbs damage until its strength is spent or its time runs out; either way it ruptures and infects every
    // enemy near the holder with a heavy Festering (see PlagueWard).
    public class AmberReliquary : Ability
    {
        [SerializeField] float energyCost = 100f;
        [SerializeField] float range = 14f;
        [SerializeField] float pickRadius = 3f;   // how close to the cursor an ally must be to be chosen
        [SerializeField] float wardStrength = 60f;
        [SerializeField] float wardDuration = 8f;

        Energy energy;

        public override string DisplayName => "Amber Reliquary";
        public override string KeyLabel => "F";

        protected override float WindupDuration => 0.6f;
        protected override Color WindupColor => new Color(1f, 0.69f, 0.16f, 1f);

        // Energy is only spent when the ward lands, so cancelling the wind-up costs nothing.
        protected override void OnWindupStart() => MorcantPose.For(gameObject).Conjure(WindupRemaining + 0.1f);

        protected override void OnWindupCancel() => MorcantPose.For(gameObject).Release();

        // The HUD greys the slot out until the bar is full.
        public override bool Available => energy != null && energy.Current >= energyCost && !Silenced.IsSilenced(gameObject) && !Panicked.IsPanicked(gameObject);

        // Applied only when added in the editor.
        void Reset()
        {
            cooldown = 1f;
        }

        protected override void Awake()
        {
            base.Awake();
            energy = GetComponent<Energy>();
            Voice.AnnounceUltimateReady(energy, Health, Voice.MorcantUltimateReady, () => ReadyCost(energyCost));
        }

        protected override bool IsTriggered()
        {
            return Input.GetKeyDown(KeyCode.F) && energy != null && energy.Current >= energyCost;
        }

        protected override void Activate()
        {
            MorcantPose.For(gameObject).Conjure(0.6f);
            // The owner's machine does the casting; a replica has nothing to show (the ward appears on its holder).
            if (IsReplica) return;

            if (energy == null || !energy.TrySpend(energyCost))
            {
                RefundCooldown();
                return;
            }

            Health target = PickAlly();
            float strength = wardStrength
                             * (MorcantUpgradeEffects.Has(gameObject, MorcantUpgrade.FecundWard) ? MorcantUpgrade.FecundStrengthScale : 1f);
            PlagueWard.Apply(target.gameObject, gameObject, strength, wardDuration);
        }

        // The ally closest to the cursor, within range of Morcant; Morcant himself if there is no other.
        Health PickAlly()
        {
            Health best = null;
            float bestDistance = pickRadius;

            foreach (Health h in FindObjectsByType<Health>())
            {
                if (h.IsDead || h.Team != Health.Team || h.gameObject == gameObject) continue;

                Vector3 fromSurgeon = h.transform.position - transform.position;
                fromSurgeon.y = 0f;
                if (fromSurgeon.magnitude > range) continue;

                Vector3 fromCursor = h.transform.position - Aim.AimPoint;
                fromCursor.y = 0f;
                if (fromCursor.magnitude < bestDistance)
                {
                    bestDistance = fromCursor.magnitude;
                    best = h;
                }
            }

            return best != null ? best : Health;
        }

        protected override void Cancel()
        {
            // Instant cast: nothing to cancel.
        }
    }
}
