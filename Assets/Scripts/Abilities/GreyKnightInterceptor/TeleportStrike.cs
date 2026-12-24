using Anathema.Combat;
using Anathema.Upgrades;
using UnityEngine;

namespace Anathema.Abilities.GreyKnightInterceptor
{
    // E: Teleport Strike. The Interceptor's teleporter flares and he vanishes, reappearing at the cursor (pulled in to
    // max range, stopping short of walls and solid scenery; other characters don't block it) in a crack of psychic
    // force that damages every enemy around the landing spot. His way in and out of a fight; it does no crowd control.
    // Under the Purifier Order the burst sets enemies alight.
    //
    // Online: the owner moves (the server allows it through MovementRange) and deals the damage; every machine replays
    // the flash and the burst from the cue.
    public class TeleportStrike : Ability
    {
        [SerializeField] float range = 8f;
        [SerializeField] float burstRadius = 2.5f;
        [SerializeField] float damage = 12f;
        [SerializeField] float energyPerHit = 8f;
        [SerializeField] Color color = new Color(0.75f, 0.5f, 1f, 0.8f);

        CharacterController controller;
        Energy energy;
        Vector3 replicaFrom;

        public override string DisplayName => "Teleport Strike";
        public override string KeyLabel => "E";
        public override float MovementRange => range;
        public override float MovementWindow => 1f;

        // ---- Interceptor Order: two strikes in reserve, each recharging on its own -----------------------------------

        readonly float[] chargeReady = new float[2];

        bool TwoCharges => UpgradeState.Has(gameObject, GreyKnightUpgrade.InterceptorOrder);
        float ChargeCooldown => GreyKnightUpgrade.InterceptorChargeCooldown * CooldownScale;
        int ReadyCharges => (Time.time >= chargeReady[0] ? 1 : 0) + (Time.time >= chargeReady[1] ? 1 : 0);

        public override int ChargeCapacity => TwoCharges ? 2 : 1;
        public override int ChargesReady => TwoCharges ? ReadyCharges : 0;
        protected override bool HasSpareCharge => TwoCharges && ReadyCharges > 0;

        public override float CooldownRemaining =>
            TwoCharges ? (ReadyCharges > 0 ? 0f : Mathf.Max(0f, Mathf.Min(chargeReady[0], chargeReady[1]) - Time.time)) : base.CooldownRemaining;

        public override float CooldownNormalized
        {
            get
            {
                if (!TwoCharges) return base.CooldownNormalized;
                return ChargeCooldown > 0f ? Mathf.Clamp01(CooldownRemaining / ChargeCooldown) : 0f;
            }
        }

        public override float ChargeRechargeNormalized
        {
            get
            {
                if (!TwoCharges || ReadyCharges != 1 || ChargeCooldown <= 0f) return 0f;
                return Mathf.Clamp01((Mathf.Max(chargeReady[0], chargeReady[1]) - Time.time) / ChargeCooldown);
            }
        }

        public override void ResetCooldown()
        {
            base.ResetCooldown();
            chargeReady[0] = chargeReady[1] = 0f;
        }

        void Reset()
        {
            cooldown = 10f;
        }

        protected override void Awake()
        {
            base.Awake();
            controller = GetComponent<CharacterController>();
            energy = GetComponent<Energy>();
        }

        protected override bool IsTriggered() => Input.GetKeyDown(KeyCode.E) && !Rooted.IsRooted(gameObject);

        protected override void Activate()
        {
            // Spends a ready charge; only that one starts recharging.
            if (TwoCharges && !IsReplica) chargeReady[Time.time >= chargeReady[0] ? 0 : 1] = Time.time + ChargeCooldown;

            Vector3 from = transform.position;
            Vector3 to = FindDestination(from);

            // A replica is moved by the synced position, which may already have arrived; the flash still runs from
            // where the owner was aiming from.
            if (!IsReplica)
            {
                if (controller != null) controller.enabled = false;
                transform.position = to;
                if (controller != null) controller.enabled = true;
            }

            AbilityFx.Teleport(from, to, color);
            GreyKnightSound.Blink(at: transform.position);
            PsychicFireRing.Spawn(to, burstRadius, 0.3f);
            if (IsReplica) return;
            if (UpgradeState.Has(gameObject, GreyKnightUpgrade.ClosingFire) && TryGetComponent(out GreyKnightArmament armament))
                armament.BeginClosingFire();

            int hits = 0;
            foreach (Health h in FindObjectsByType<Health>())
            {
                if (h.IsDead || h.Team == Health.Team) continue;
                Vector3 d = h.transform.position - to;
                d.y = 0f;
                if (d.magnitude > burstRadius) continue;
                hits++;
                h.Strike(GreyKnightUpgrade.Ignited(gameObject, Hit.Direct(damage).AsAoe()), gameObject, landed =>
                {
                    if (!landed) return;
                    HitMarkerSound.Play();
                    if (energy != null) energy.Gain(energyPerHit);
                });
            }
            if (hits > 0) GreyKnightSound.PsychicImpact(hits, at: transform.position);
        }

        // The aimed ground point, limited to range and stopped short of walls and other solid scenery.
        Vector3 FindDestination(Vector3 from)
        {
            Vector3 to = Aim.AimPoint - from;
            to.y = 0f;
            float distance = Mathf.Min(to.magnitude, range);
            if (distance < 0.01f) return from;
            Vector3 direction = to.normalized;

            const float radius = 0.5f;
            foreach (RaycastHit hit in Physics.SphereCastAll(from + Vector3.up, radius, direction, distance, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.GetComponentInParent<Health>() != null) continue; // characters don't block a blink
                if (hit.distance <= 0f) continue; // already overlapping at the start
                distance = Mathf.Min(distance, hit.distance);
            }
            return from + direction * distance;
        }

        protected override void Cancel()
        {
        }
    }
}
