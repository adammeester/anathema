using System.Collections.Generic;
using Anathema.Abilities.Vael;
using Anathema.Combat;
using Anathema.Upgrades;
using UnityEngine;

namespace Anathema.Abilities.Vesper
{
    // Vigil is a one-handed sword. The weapon tracks the right wrist, leaving
    // the casting bracer free. The existing attack phases drive the cut.
    [DefaultExecutionOrder(50)] // after ProceduralWalk, which also writes Spine and both arms every LateUpdate
    public class VigilArc : Ability
    {
        [SerializeField] float damage = 20f;
        [SerializeField] float range = 2.5f;
        [SerializeField] float arcDegrees = 120f;
        [SerializeField] float windupDuration = 0.3f;
        [SerializeField] float swingDuration = 0.2f;
        [SerializeField] float recoverDuration = 0.15f;
        [SerializeField] float energyPerHit = 8f;
        [SerializeField] Color slashColor = new Color(0.43f, 1f, 0.87f, 0.8f);

        [Header("Pose")]
        [Tooltip("Fraction of the sweep yaw taken by the torso; the shaft itself always follows the full yaw.")]
        [SerializeField] float torsoTwistShare = 0.75f;
        [Tooltip("The chest turns a quarter of this angle to draw back the sword arm.")]
        [SerializeField] float chestCross = 35f;
        [SerializeField] float windupLean = 26f;        // leans back while winding up
        [SerializeField] float followThroughLean = 20f; // and drives forward through the cut
        [Tooltip("Visual only: how far past the edge of the damage arc the sword is drawn back in the wind-up.")]
        [SerializeField] float windupOverrotate = 30f;
        [Tooltip("Visual only: how far past the far edge of the damage arc the swing carries through.")]
        [SerializeField] float followThroughOverrotate = 25f;
        [Tooltip("Shaft angle above horizontal at the top of the wind-up (cocked high over the shoulder).")]
        [SerializeField] float windupPitch = 65f;
        [Tooltip("Shaft angle above horizontal at the end of the cut (negative = chopping down through the arc).")]
        [SerializeField] float swingPitch = -8f;

        [Header("Sword reach")]
        [Tooltip("Extra reach on the cut, in metres.")]
        [SerializeField] float gripSpacing = 0.42f;
        [Tooltip("Sword wrist position in front of and below the shoulder, in metres.")]
        [SerializeField] float gripForward = 0.4f;
        [SerializeField] float gripDrop = 0.22f;

        [Header("Psychic empowerment (granted by the counter's teleport)")]
        [SerializeField] float empoweredDamageMultiplier = 1.75f;
        [SerializeField] Color empoweredSlashColor = new Color(1f, 0.83f, 0.36f, 0.9f);
        [SerializeField] float empoweredRangeBonus = 0.5f;

        // Blade Discipline: an empowered sweep reaches further still.
        float EmpoweredRangeBonus => empoweredRangeBonus
            + (UpgradeState.Has(gameObject, VesperUpgrade.BladeDiscipline) ? VesperUpgrade.BladeDisciplineRange : 0f);

        static readonly string[] BoneNames =
        {
            "Spine", "UpperArm_L", "Forearm_L", "Hand_L", "UpperArm_R", "Forearm_R", "Hand_R", "Vigil"
        };

        VigilGlow psychicEffect;
        [SerializeField] float empoweredArcBonus = 30f;
        float empoweredUntil;
        bool swingEmpowered;       // this swing was started empowered
        float currentArc = 120f;   // arc of the swing in progress (wider when empowered)
        public bool IsEmpowered => Time.time < empoweredUntil;

        // Charges the sword for `duration` seconds; the next sweep to land is empowered and uses the charge up.
        public void Empower(float duration)
        {
            empoweredUntil = Time.time + duration;
            VesperSound.Empower(at: transform.position);
            if (psychicEffect != null && Vigil) psychicEffect.SetActive(true); // no sword, no glowing blade
        }

        // Online: the owner publishes the charge; other machines show the glowing blade and swing it empowered.
        public override bool ShowsEmpowered => IsEmpowered;

        public override void ShowReplicaEmpowered(bool on)
        {
            if (!IsReplica) return;
            if (on) Empower(ReplicaHold); // held until the owner says it is gone (or the replayed swing uses it)
            else EndEmpowerment();
        }

        const float ReplicaHold = 3600f;

        void EndEmpowerment()
        {
            empoweredUntil = 0f;
            if (psychicEffect != null) psychicEffect.SetActive(false);
        }

        LimbPose pose;
        Energy energy;
        bool active;           // wind-up or swing in progress (recovery is separate)
        bool posed;             // bones are currently away from rest
        bool strikePending;
        bool cooldownPending;   // strike has landed, waiting for the swing to finish before the cooldown starts
        float windupEndTime;
        float swingEndTime;
        float recoverEndTime;
        float swingDirection = 1f;
        float recoverFromYaw;
        float recoverFromLean;
        float recoverFromPitch;
        float recoverFromGrip;
        float lastYaw;
        float lastLean;
        float lastPitch;
        float lastGrip;

        ArmIk armR;
        Transform vigil, shoulderL, shoulderR;
        readonly HashSet<Health> struck = new HashSet<Health>();

        // With a weapon upgrade this slot becomes the weapon's own move (the hammer slam or the cannon bash), driven by
        // VesperArmament; the sword and its pose are then put away.
        VesperArmament armament;
        VesperWeapon Mode => VesperUpgrade.WeaponOf(gameObject);
        bool Vigil => Mode == VesperWeapon.Vigil || armament == null;

        protected override bool CooldownStartsOnStrike => Vigil;
        protected override float WindupDuration => Vigil ? 0f : armament.QWindup;
        protected override Color WindupColor => new Color(1f, 0.8f, 0.4f, 1f);

        public override string DisplayName => Vigil ? "Vigil Arc" : Mode == VesperWeapon.Greathammer ? "Toll of Dusk" : "Falling Star";
        public override string KeyLabel => "Q";

        // The Falling Star needs the knight to plant his feet while the shell charges.
        public override bool RootsMovement => IsWindingUp && Mode == VesperWeapon.Battlestaff && armament != null;

        protected override void OnWindupStart()
        {
            if (armament != null) armament.QBegin();
        }

        // Applied only when added in the editor.
        void Reset()
        {
            cooldown = 0.9f;
        }

        protected override void Awake()
        {
            base.Awake();
            energy = GetComponent<Energy>();
            Transform model = transform.Find("Model");
            Transform sword = model != null ? model.Find("VesperClassic") : null;
            pose = new LimbPose(sword != null ? sword : model, BoneNames);
            psychicEffect = VigilGlow.Create(sword != null ? sword : model);
            vigil = pose.Get("Vigil");
            shoulderL = pose.Get("UpperArm_L");
            shoulderR = pose.Get("UpperArm_R");
            Transform foreR = pose.Get("Forearm_R"), handR = pose.Get("Hand_R");
            if (vigil && shoulderL && shoulderR && foreR && handR)
                armR = new ArmIk(shoulderR, foreR, handR);
        }

        protected override void Update()
        {
            // The armament is added at runtime by UpgradeState, so look for it until it turns up.
            if (armament == null) armament = GetComponent<VesperArmament>();
            CooldownScale = !Vigil && cooldown > 0f ? armament.QCooldown / cooldown : 1f;
            base.Update();

            // The charge fades if no sweep is made in time.
            if (psychicEffect != null && !IsEmpowered && empoweredUntil > 0f) EndEmpowerment();

            if (strikePending && Time.time >= windupEndTime)
            {
                strikePending = false;
                cooldownPending = true;
                bool empowered = swingEmpowered;
                int hits = DealDamage(empowered ? empoweredDamageMultiplier : 1f, empowered ? EmpoweredRangeBonus : 0f);
                VesperSound.Swing(empowered, hits > 0 || IsReplica, at: transform.position);
                MeleeSound.Impact(hits, at: transform.position);
                bool purifier = VesperUpgrade.HasEmber(gameObject);
                float reach = range + (empowered ? EmpoweredRangeBonus : 0f);
                SlashEffect.Spawn(transform.position, Aim.AimDirection, reach,
                    currentArc, swingDuration * 2f, purifier ? new Color(1f, 0.5f, 0.15f, 0.9f) : empowered ? empoweredSlashColor : slashColor);
                // Oath of Embers: the swing leaves burning ground (damaging only on the owner's machine).
                if (purifier)
                    FirePool.Spawn(gameObject, Health.Team, transform.position + Aim.AimDirection * (reach * 0.55f),
                        VesperUpgrade.GroundFireRadius, VesperUpgrade.GroundFireSeconds, VesperUpgrade.GroundFirePerSecond, !IsReplica);
                if (empowered) EndEmpowerment();
            }

            // The cooldown starts once the swing has finished.
            if (cooldownPending && Time.time >= swingEndTime)
            {
                cooldownPending = false;
                StartCooldown();
            }
        }

        void LateUpdate()
        {
            ApplyPose();
        }

        protected override bool IsTriggered()
        {
            return Input.GetKey(KeyCode.Q);
        }

        protected override void Activate()
        {
            if (!Vigil)
            {
                // The weapon's move lands now (the wind-up has just finished). An empowered charge boosts it too.
                float boost = IsEmpowered ? empoweredDamageMultiplier : 1f;
                if (IsEmpowered) EndEmpowerment();
                armament.QStrike(boost);
                return;
            }

            swingDirection = -swingDirection;
            swingEmpowered = IsEmpowered;
            currentArc = arcDegrees + (swingEmpowered ? empoweredArcBonus : 0f);
            strikePending = true;
            active = true;
            windupEndTime = Time.time + windupDuration;
            swingEndTime = windupEndTime + swingDuration;
            recoverEndTime = swingEndTime + recoverDuration;
            recoverFromYaw = (currentArc * 0.5f + followThroughOverrotate) * swingDirection;
            recoverFromLean = followThroughLean;
            recoverFromPitch = swingPitch;
            recoverFromGrip = 1f;
        }

        protected override void Cancel()
        {
            if (armament != null) armament.CancelPose();

            // Cancelled mid-swing (the strike already landed): the cooldown starts now, not refunded.
            if (cooldownPending)
            {
                cooldownPending = false;
                StartCooldown();
            }

            if (!active) return;

            // Cancelled during the wind-up, before the strike lands: no cooldown.
            if (strikePending) RefundCooldown();

            // Ease back to rest from wherever the pose currently is.
            active = false;
            strikePending = false;
            recoverFromYaw = lastYaw;
            recoverFromLean = lastLean;
            recoverFromPitch = lastPitch;
            recoverFromGrip = lastGrip;
            recoverEndTime = Time.time + recoverDuration;
        }

        int DealDamage(float damageMultiplier, float rangeBonus)
        {
            int hits = 0;
            struck.Clear();
            Vector3 origin = transform.position;
            Collider[] colliders = Physics.OverlapSphere(origin + Vector3.up, range + rangeBonus, ~0, QueryTriggerInteraction.Ignore);

            foreach (Collider c in colliders)
            {
                Health target = c.GetComponentInParent<Health>();
                if (target == null || target.Team == Health.Team || target.IsDead || !struck.Add(target)) continue;

                Vector3 to = c.ClosestPoint(origin) - origin;
                to.y = 0f;
                if (to.sqrMagnitude > 0.0001f && Vector3.Angle(Aim.AimDirection, to) > currentArc * 0.5f) continue;

                // Counted when sent (for the impact sound); energy only for hits that land.
                hits++;
                target.Strike(VesperUpgrade.Ignited(gameObject, Hit.Direct(damage * damageMultiplier)), gameObject, landed =>
                {
                    if (landed && energy != null) energy.Gain(energyPerHit);
                });
            }

            return hits;
        }

        // Wind-up: twist back to one edge of the arc and lean away. Swing: whip through to the other edge, leaning in.
        // Recovery: ease back to rest.
        void ApplyPose()
        {
            // With a weapon upgrade the armament poses the arms; this pose only ever drives the sword.
            if (!Vigil && !posed && !active) return;
            float now = Time.time;
            float yaw;
            float lean;
            float pitch;
            float grip; // 0 = arms at rest, 1 = both hands on the shaft

            if (active && now < windupEndTime)
            {
                float t = Mathf.SmoothStep(0f, 1f, 1f - (windupEndTime - now) / windupDuration);
                yaw = Mathf.Lerp(0f, -(currentArc * 0.5f + windupOverrotate) * swingDirection, t);
                lean = Mathf.Lerp(0f, -windupLean, t);
                pitch = Mathf.Lerp(0f, windupPitch, t);
                grip = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t * 1.8f)); // reach forward early
            }
            else if (active && now < swingEndTime)
            {
                float t = 1f - (swingEndTime - now) / swingDuration;
                t = 1f - (1f - t) * (1f - t); // fast start, settles at the end
                float half = currentArc * 0.5f;
                yaw = Mathf.Lerp(-(half + windupOverrotate), half + followThroughOverrotate, t) * swingDirection;
                lean = Mathf.Lerp(-windupLean, followThroughLean, t);
                pitch = Mathf.Lerp(windupPitch, swingPitch, t); // chops down out of the cocked position through the arc
                grip = 1f;
            }
            else if (now < recoverEndTime)
            {
                active = false;
                float t = Mathf.SmoothStep(0f, 1f, 1f - (recoverEndTime - now) / recoverDuration);
                yaw = Mathf.Lerp(recoverFromYaw, 0f, t);
                lean = Mathf.Lerp(recoverFromLean, 0f, t);
                pitch = Mathf.Lerp(recoverFromPitch, 0f, t);
                grip = Mathf.Lerp(recoverFromGrip, 0f, t);
            }
            else
            {
                active = false;
                if (posed)
                {
                    pose.Reset();
                    posed = false;
                }
                lastYaw = 0f;
                lastLean = 0f;
                lastPitch = 0f;
                lastGrip = 0f;
                return;
            }

            lastYaw = yaw;
            lastLean = lean;
            lastPitch = pitch;
            lastGrip = grip;
            posed = true;

            pose.Reset();
            float chestYaw = yaw * torsoTwistShare - chestCross * 0.25f * grip;
            pose.Rotate("Spine", Vector3.up, chestYaw);
            pose.Rotate("Spine", transform.right, lean);
            if (armR == null || grip <= 0.001f) return;

            Vector3 up = Vector3.up;
            Vector3 forward = Quaternion.AngleAxis(yaw, up) * transform.forward;
            Vector3 cut = forward * Mathf.Cos(pitch * Mathf.Deg2Rad) + up * Mathf.Sin(pitch * Mathf.Deg2Rad);
            Vector3 side = (shoulderR.position - shoulderL.position).normalized;
            Vector3 target = shoulderR.position + forward * gripForward + cut * (gripSpacing * 0.45f) - up * gripDrop;
            armR.Solve(target, side * 0.6f - up, grip);
            // The blade's long axis is local Y. Rotate the wrist with the sword
            // so its hilt remains seated in the palm even at full extension.
            Quaternion rotation = Quaternion.FromToRotation(vigil.up, cut);
            armR.Hand.rotation = Quaternion.Slerp(Quaternion.identity, rotation, grip) * armR.Hand.rotation;
        }
    }
}
