using Anathema.Combat;
using UnityEngine;

namespace Anathema.Abilities.Sahar
{
    // LMB: Duskbolt. Hold to hurl bolts of enchanted sand. Each hit lays the Hourglass Curse: a time bomb that
    // bursts for extra damage a few seconds later (see HourglassMark). Several of Sahar's abilities set it off early.
    //
    // EX (Shift+LMB): Sunset Lance. A faster, longer-reaching bolt that hits harder, knocks the target back and sets
    // off their Hourglass Curse at once. It has a cooldown of its own.
    public class Duskbolt : Ability
    {
        [SerializeField] float damage = 10f;
        [SerializeField] float range = 13f;
        [SerializeField] float projectileSpeed = 22f;
        [SerializeField] float projectileRadius = 0.3f;
        [SerializeField] float windup = 0.4f;
        [SerializeField] float energyPerHit = 7f;
        [SerializeField] float markDamage = 10f;
        [SerializeField] float markSeconds = 3.5f;

        [Header("EX: Sunset Lance")]
        [SerializeField] float exEnergyCost = 25f;
        [SerializeField] float exCooldown = 0.6f;
        [SerializeField] float exDamage = 18f;
        [SerializeField] float exRange = 17f;
        [SerializeField] float exProjectileSpeed = 34f;
        [SerializeField] float exKnockback = 2.5f;
        [SerializeField] float exKnockbackDuration = 0.25f;

        const float MuzzleHeight = 1.6f;
        const float MuzzleForward = 0.7f;

        Energy energy;
        float exReadyAt;

        public override string DisplayName => "Duskbolt";
        public override string KeyLabel => "LMB";
        public override float ExCost => exEnergyCost;
        public override string ExName => "Sunset Lance";
        public override string ExDescription => "Sunset Lance";
        protected override bool ExReady => Time.time >= exReadyAt;

        protected override float WindupDuration => windup / AttackSpeed;
        protected override Color WindupColor => SaharFx.Sand;

        void Reset()
        {
            cooldown = 0.55f;
        }

        protected override void Awake()
        {
            base.Awake();
            energy = GetComponent<Energy>();
        }

        protected override bool IsTriggered() => Input.GetMouseButton(0) && !PrimaryFireBlocked;

        protected override void OnWindupStart()
        {
            // The free (non-staff) hand draws back for the throw, on the owner and replicas alike.
            SaharPose.For(gameObject).Raise(SaharPose.Hand.Free, WindupDuration, WindupProgress);
            if (IsReplica) return;
            ExActivation = Time.time >= exReadyAt && TrySpendEx(energy, exEnergyCost);
            if (ExActivation) exReadyAt = Time.time + exCooldown / AttackSpeed;
        }

        protected override void OnWindupCancel()
        {
            SaharPose.For(gameObject).Drop(SaharPose.Hand.Free);
            if (IsReplica || !ExActivation) return;
            if (energy != null) energy.Restore(exEnergyCost);
            exReadyAt = 0f;
        }

        protected override void Activate()
        {
            Vector3 dir = SaharFx.Flat(Aim.AimDirection, transform);
            SaharPose pose = SaharPose.For(gameObject);
            // Thrown from the free hand's side, flinging it out along the aim.
            Vector3 origin = transform.position + Vector3.up * MuzzleHeight + dir * MuzzleForward + pose.SideOffset(SaharPose.Hand.Free);
            pose.ReleaseFlash(origin);
            // The hand is off the body's centre line: aim from it at the cursor (flat) so the bolt lands on the reticle
            // rather than flying parallel to it, unless the cursor is too close for that to be sensible.
            Vector3 toAim = Aim.AimPoint - origin;
            toAim.y = 0f;
            if (toAim.sqrMagnitude > 1f) dir = toAim.normalized;
            pose.Strike(SaharPose.Hand.Free, transform.position + dir * 5f, 0.05f);

            if (ExActivation)
            {
                GameObject bolt = SaharFx.Bolt("Sunset Lance", origin, projectileRadius * 1.25f, SaharFx.Warp, SaharFx.Sand);
                Sfx.PlayAt(Sfx.BattlestaffShot, transform.position, 0.4f, 1.2f, 1.35f, 0.5f);
                Hit riders = Hit.Direct(0f).AsBasic().With(HitRider.HourglassBurst()).WithKnockback(dir, exKnockback, exKnockbackDuration);
                bolt.AddComponent<Projectile>().Init(gameObject, Health.Team, exDamage, exProjectileSpeed, exRange, projectileRadius, dir, OnExHit)
                    .WithRiders(riders);
                return;
            }

            GameObject sand = SaharFx.Bolt("Duskbolt", origin, projectileRadius, SaharFx.Sand, SaharFx.Warp);
            Sfx.PlayAt(Sfx.Any(Sfx.MagicAttack1, Sfx.MagicAttack3), transform.position, 0.32f, 0.85f, 0.95f, 0.3f);
            sand.AddComponent<Projectile>().Init(gameObject, Health.Team, damage, projectileSpeed, range, projectileRadius, dir, OnHit)
                .WithRiders(Hit.Direct(0f).AsBasic().With(HitRider.HourglassCurse(markDamage, markSeconds)));
        }

        void OnHit(Health target)
        {
            HitMarkerSound.Play();
            Sfx.PlayAt(Sfx.MagicImpact, transform.position, 0.28f, 1.1f, 1.25f, 0.6f);
            if (energy != null) energy.Gain(energyPerHit);
        }

        void OnExHit(Health target)
        {
            HitMarkerSound.Play();
            Sfx.PlayAt(Sfx.MagicImpact, transform.position, 0.4f, 0.8f, 0.9f, 0.6f);
        }

        protected override void Cancel()
        {
        }
    }
}
