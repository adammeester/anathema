using Anathema.Abilities.Vael;
using Anathema.Combat;
using UnityEngine;

namespace Anathema.Abilities.Rook
{
    // E: a quick servo-assisted leap straight away from the cursor, stopping short of walls. Gets the Ranger out of
    // melee and back to sniping range. Replicas only play the flashes; the owner's synced position does the rest.
    public class RavenVault : Ability
    {
        [SerializeField] float distance = 7f;
        [SerializeField] float duration = 0.22f;
        [SerializeField] float wallPadding = 0.8f;
        [SerializeField] float arcHeight = 3f;
        [SerializeField] float maxVaultHeight = 2.5f;
        [Header("EX: Thorn Trail (tick to enable; off = no EX on this ability)")]
        [SerializeField] bool thornTrailEnabled = false;
        [SerializeField] float exEnergyCost = 30f;
        [SerializeField] float caltropRadius = 3f;
        [SerializeField] float caltropDuration = 4f;
        [SerializeField] float caltropDamagePerSecond = 12f;
        [SerializeField] float caltropSlow = 0.4f;

        Energy energy;
        CharacterController controller;
        bool dashing;
        float dashStart, dashEnd, dashTravel;
        Vector3 dashVelocity, dashOrigin, dashAway;

        public override string DisplayName => "Raven Vault";
        public override float MovementRange => distance;
        protected override bool DefensiveGrace => true; // airborne from the press (defender's grace)
        public override string KeyLabel => "E";
        public override bool RootsMovement => dashing;
        public override float ExCost => CaltropsOn ? exEnergyCost : 0f;
        public override string ExName => "Thorn Trail";
        public override string ExDescription => "Thorn Trail";

        // The EX is on when ticked in the editor or unlocked by the Thorn Trail upgrade.
        bool CaltropsOn => thornTrailEnabled || RangerUpgrade.Has(gameObject, RangerUpgrade.ThornTrail);

        // ---- Raven's Flight: two leaps in reserve, each recharging on its own -------------------------------------------

        readonly float[] chargeReady = new float[2];
        protected override float[] ChargeTimers => chargeReady;

        bool TwoCharges => RangerUpgrade.Has(gameObject, RangerUpgrade.RavensFlight);
        float ChargeCooldown => RangerUpgrade.RavensFlightChargeCooldown * CooldownFactor;

        int ReadyCharges
        {
            get
            {
                int n = 0;
                foreach (float t in chargeReady) if (Time.time >= t) n++;
                return n;
            }
        }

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
                float full = ChargeCooldown;
                return full > 0f ? Mathf.Clamp01(CooldownRemaining / full) : 0f;
            }
        }

        public override float ChargeRechargeNormalized
        {
            get
            {
                if (!TwoCharges || ReadyCharges != 1) return 0f;
                float full = ChargeCooldown;
                if (full <= 0f) return 0f;
                float pending = Time.time >= chargeReady[0] ? chargeReady[1] : chargeReady[0];
                return Mathf.Clamp01((pending - Time.time) / full);
            }
        }

        public override void ReduceCooldown(float seconds)
        {
            if (TwoCharges) ReduceNextCharge(chargeReady, seconds);
            else base.ReduceCooldown(seconds);
        }

        // Spends a ready charge (else the one closest to ready); only that one starts recharging.
        void SpendCharge()
        {
            int used = Time.time >= chargeReady[0] ? 0 : Time.time >= chargeReady[1] ? 1 : (chargeReady[0] <= chargeReady[1] ? 0 : 1);
            chargeReady[used] = Time.time + ChargeCooldown;
        }

        // The counter's payoff: Raven Vault is ready again (with Raven's Flight, the charge closest to ready comes back).
        public void Refresh()
        {
            ResetCooldown();
            if (!TwoCharges) return;
            int sooner = chargeReady[0] <= chargeReady[1] ? 0 : 1;
            chargeReady[Time.time >= chargeReady[sooner] ? 1 - sooner : sooner] = 0f;
        }

        // Applied only when added in the editor.
        void Reset()
        {
            cooldown = 7f;
        }

        protected override void Awake()
        {
            base.Awake();
            controller = GetComponent<CharacterController>();
            energy = GetComponent<Energy>();
        }

        protected override bool IsTriggered()
        {
            return Input.GetKeyDown(KeyCode.E);
        }

        protected override void Activate()
        {
            // The EX energy is spent here (owner only); replicas already have ExActivation from the owner's cue.
            if (!IsReplica) ExActivation = CaltropsOn && TrySpendEx(energy, exEnergyCost);
            if (TwoCharges && !IsReplica) SpendCharge();
            // Skirmisher: the next burst is longer (every copy fires it, so every copy is told).
            if (RangerUpgrade.Has(gameObject, RangerUpgrade.Skirmisher) && TryGetComponent(out GhostfireBurst shot)) shot.PrimeSkirmisher();

            Vector3 from = transform.position;
            Vector3 aim = IsReplica && Health.Net != null ? Health.Net.ReplicaAimPoint : Aim.AimPoint;
            Vector3 away = from - aim;
            away.y = 0f;
            away = away.sqrMagnitude < 0.0001f ? -transform.forward : away.normalized;

            // Low obstacles (barricades, bunkers) are leaped over; tall ones (the perimeter wall) still stop the dash.
            float travel = distance;
            foreach (RaycastHit hit in Physics.SphereCastAll(from + Vector3.up, 0.4f, away, travel, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.transform.IsChildOf(transform) || hit.collider.GetComponentInParent<Health>() != null) continue;
                if (hit.collider.bounds.max.y - from.y <= maxVaultHeight) continue;
                if (hit.distance > 0f) travel = Mathf.Min(travel, Mathf.Max(0f, hit.distance - wallPadding));
            }

            // Don't land inside something we vaulted: shorten until the landing spot is clear.
            // During prep, don't vault out of the ready room either.
            while (travel >= 0.5f && (!LandingClear(from + away * travel)
                                      || Anathema.Arena.ReadyRoom.LeavesRoomInPrep(from, from + away * travel))) travel -= 0.5f;

            Vector3 to = from + away * travel;
            VaelFx.Ring(from, 0.3f, 2.2f, 0.3f, RangerFx.Ghostlight, 0.25f);
            RangerFx.Tracer(from + Vector3.up * 0.9f, to + Vector3.up * 0.9f, 0.5f, RangerFx.Ghostlight, 0.3f);
            VaelFx.Ring(to, 0.2f, 1.6f, 0.35f, RangerFx.Ghostlight, 0.18f);

            // EX: the launch point is left strewn with caltrops that cut and slow anyone chasing through it.
            if (ExActivation && CaltropsOn)
            {
                VaelFx.Ring(from, 0.3f, caltropRadius, 0.4f, RangerFx.Ember, 0.25f);
                ShrapnelPool.Spawn(gameObject, Health.Team, from, caltropRadius, caltropDuration, caltropDamagePerSecond, caltropSlow, !IsReplica);
            }

            // Untouchable while airborne. Every machine runs this (the server's copy is the one that counts online), on a
            // timer since only the owner flies the dash itself.
            if (travel >= 0.5f)
            {
                SetAirborne(true);
                airborneUntil = Time.time + duration;
            }

            if (IsReplica) return;
            if (travel < 0.5f)
            {
                GrantRefractor(); // a blocked leap still counts as a landing
                return;
            }

            dashing = true;
            dashStart = Time.time;
            dashEnd = dashStart + duration;
            dashVelocity = away * (travel / duration);
            dashOrigin = from;
            dashTravel = travel;
            dashAway = away;
        }

        bool LandingClear(Vector3 p)
        {
            foreach (Collider c in Physics.OverlapCapsule(p + Vector3.up * 0.5f, p + Vector3.up * 1.4f, 0.4f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (c.transform.IsChildOf(transform) || c.GetComponentInParent<Health>() != null) continue;
                return false;
            }
            return true;
        }

        protected override void Update()
        {
            base.Update();
            if (airborneUntil > 0f && Time.time >= airborneUntil)
            {
                airborneUntil = -1f;
                SetAirborne(false);
            }
            if (!dashing) return;

            if (Health.IsDead || Time.time >= dashEnd)
            {
                dashing = false;
                if (!Health.IsDead)
                {
                    SetPosition(dashOrigin + dashAway * dashTravel);
                    GrantRefractor();
                }
                return;
            }

            // Follow a fixed arc (collision-free so it clears low walls); the landing was validated in Activate.
            float t = Mathf.Clamp01((Time.time - dashStart) / duration);
            Vector3 p = dashOrigin + dashAway * (dashTravel * t) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * arcHeight);
            SetPosition(p);
        }

        // Ember Ward: a short barrier on landing. Owner only (Barrier.Grant hands it to the server online).
        void GrantRefractor()
        {
            if (IsReplica || !RangerUpgrade.Has(gameObject, RangerUpgrade.RefractorField)) return;
            Barrier.Grant(gameObject, RangerUpgrade.RefractorBarrier, RangerUpgrade.RefractorSeconds, RangerUpgrade.RefractorBarrier, gameObject);
        }

        void SetPosition(Vector3 p)
        {
            if (controller != null && controller.enabled)
            {
                controller.enabled = false;
                transform.position = p;
                controller.enabled = true;
            }
            else transform.position = p;
        }

        protected override void Cancel()
        {
            dashing = false;
            airborneUntil = -1f;
            SetAirborne(false);
        }

        float airborneUntil = -1f;
    }
}
