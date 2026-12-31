using Anathema.Combat;
using UnityEngine;

namespace Anathema.Abilities.Sorcerer
{
    // RMB: Mending Sands. The Sorcerer winds up the cast (cancellable like any wind-up: C, a stun, silence or knockback
    // stops it and no charge is spent), then healing dust bursts on the ground where the cursor was (held within range)
    // as the cast began: every teammate inside the circle, the Sorcerer included, is healed. The circle shows on the
    // ground through the wind-up, filling as the cast completes. Three charges, each recharging on its own.
    // Rejuvenate (talent): everyone healed is also left with Mending, a second, smaller heal a few seconds later (Dust
    // Form sets it off at once). Shifting Dunes (talent): Sinking Sands hits add bonus charges that don't recharge.
    public class MendingSands : Ability
    {
        public const int MaxCharges = 3;

        [SerializeField] float heal = 12f;
        [SerializeField] float mendHeal = 6f;
        [SerializeField] float mendSeconds = 3.5f;
        [SerializeField] float range = 11f;
        [SerializeField] float radius = 2.2f;
        [SerializeField] float windup = 0.5f;
        [SerializeField] float rechargeTime = 6f;
        [SerializeField] float energyPerHeal = 6f;

        readonly float[] chargeReady = new float[MaxCharges];
        protected override float[] ChargeTimers => chargeReady;
        int bonusCharges; // Shifting Dunes: spent first, never recharge
        Energy energy;

        public override string DisplayName => "Mending Sands";
        public override string KeyLabel => "RMB";
        public override int ChargeCapacity => MaxCharges + bonusCharges;
        public override int ChargesReady => ReadyCharges;

        protected override float WindupDuration => windup;
        protected override Color WindupColor => Mending.Glow;

        float Recharge => rechargeTime * CooldownFactor;

        int ReadyCharges
        {
            get
            {
                int n = 0;
                foreach (float t in chargeReady) if (Time.time >= t) n++;
                return n + bonusCharges;
            }
        }

        float NextCharge
        {
            get
            {
                float next = float.MaxValue;
                foreach (float t in chargeReady) if (t > Time.time && t < next) next = t;
                return next;
            }
        }

        // With a charge in hand only the short gap between throws counts; with none, the wait for the next charge.
        public override float CooldownRemaining =>
            ReadyCharges > 0 ? base.CooldownRemaining : Mathf.Max(0f, NextCharge - Time.time);
        public override float CooldownNormalized =>
            ReadyCharges > 0 ? base.CooldownNormalized : (Recharge > 0f ? Mathf.Clamp01(CooldownRemaining / Recharge) : 0f);
        public override float ChargeRechargeNormalized
        {
            get
            {
                int ready = ReadyCharges;
                if (ready == 0 || ready >= MaxCharges + bonusCharges || Recharge <= 0f) return 0f;
                return Mathf.Clamp01((NextCharge - Time.time) / Recharge);
            }
        }

        public override void ReduceCooldown(float seconds)
        {
            base.ReduceCooldown(seconds);
            ReduceNextCharge(chargeReady, seconds);
        }

        void Reset()
        {
            cooldown = 0.4f;
        }

        protected override void Awake()
        {
            base.Awake();
            energy = GetComponent<Energy>();
        }

        protected override bool IsTriggered() => Input.GetMouseButtonDown(1) && ReadyCharges > 0;

        // The wind-up is the cast animation: the staff rises gradually overhead (owner and replicas alike). The spot is
        // chosen as the cast starts, and the circle shows on the ground there (filling as the cast completes) on every
        // screen, so allies can step in and enemies can see it coming.
        protected override void OnWindupStart()
        {
            SorcererPose.For(gameObject).Raise(SorcererPose.Hand.Staff, windup);
            castSpot = TargetSpot();
            hasCastSpot = true;
            ClearTemplate();
            template = Anathema.Abilities.Bullgryn.BullgrynKit.GroundCircle(castSpot, radius, windup, Mending.Glow);
        }

        protected override void OnWindupCancel()
        {
            SorcererPose.For(gameObject).Drop(SorcererPose.Hand.Staff);
            hasCastSpot = false;
            ClearTemplate();
        }

        Vector3 castSpot;
        bool hasCastSpot;
        GameObject template;

        void ClearTemplate()
        {
            if (template != null) Destroy(template);
            template = null;
        }

        void OnDestroy() => ClearTemplate();

        // The cursor, held within range. Every machine works it out the same way from the cast cue's aim point.
        Vector3 TargetSpot()
        {
            Vector3 offset = Aim.AimPoint - transform.position;
            offset.y = 0f;
            if (offset.magnitude > range) offset = offset.normalized * range;
            return transform.position + offset;
        }

        protected override void Activate()
        {
            if (!IsReplica && bonusCharges > 0)
            {
                bonusCharges--;
            }
            else if (!IsReplica)
            {
                int used = 0;
                for (int i = 1; i < MaxCharges; i++)
                    if (chargeReady[i] < chargeReady[used]) used = i;
                chargeReady[used] = Time.time + Recharge;
            }

            // Where the template was shown (chosen as the cast started), or the cursor now if there was no wind-up.
            Vector3 spot = hasCastSpot ? castSpot : TargetSpot();
            hasCastSpot = false;
            ClearTemplate();

            SorcererPose.For(gameObject).Strike(SorcererPose.Hand.Staff, spot);
            Sfx.PlayAt(Sfx.MagicAttack2, transform.position, 0.3f, 1.25f, 1.4f, 0.6f);
            Land(spot);
        }

        void Land(Vector3 centre)
        {
            Anathema.Abilities.Psyker.PsykerFx.Ring(centre + Vector3.up * 0.1f, 0.2f, radius, 0.35f, Mending.Glow, 0.18f);
            Anathema.Abilities.Psyker.PsykerFx.Ring(centre + Vector3.up * 0.12f, radius, radius * 0.4f, 0.5f, SorcererFx.Sand, 0.12f);
            Sfx.PlayAt(Sfx.MagicImpact, transform.position, 0.28f, 1.35f, 1.5f, 0.5f);
            if (IsReplica || Health.IsDead) return;

            bool any = false;
            foreach (Health ally in FindObjectsByType<Health>())
            {
                if (ally.IsDead || ally.Structure || ally.Team != Health.Team) continue;
                Vector3 d = ally.transform.position - centre;
                d.y = 0f;
                if (d.magnitude > radius + 0.3f) continue; // a little allowance for the body
                ally.Heal(heal, gameObject);
                if (SorcererUpgrade.Has(gameObject, SorcererUpgrade.Rejuvenate))
                    Mending.Apply(ally.gameObject, gameObject, mendHeal, mendSeconds);
                any = true;
            }
            if (any && energy != null) energy.Gain(energyPerHeal);
        }

        // Owner: Shifting Dunes. One more charge, up to the cap; it is spent before the normal ones and never recharges.
        public void AddBonusCharge()
        {
            if (bonusCharges < SorcererUpgrade.ShiftingDunesMaxBonus) bonusCharges++;
        }

        protected override void Cancel()
        {
        }
    }
}
