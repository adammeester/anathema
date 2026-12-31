using Anathema.Abilities.Vesper;
using Anathema.Combat;
using UnityEngine;

namespace Anathema.Abilities.Haldren
{
    // R: Silencing Howl. The Haldren throws his chest out and howls: after a
    // short wind-up a frontal cone of fury rolls out, and every enemy in it takes a little damage, has whatever they are
    // casting or channelling cut off, and is Silenced (no abilities) for a moment. His answer to kiting: shut off the
    // dash or blink before it happens, then Tendon Cut, Rush or Chop the target who can no longer run.
    // C, a stun, silence, panic or knockback during the wind-up cancels it and refunds the cooldown (the Ability base
    // handles that). Enraged or Unstoppable targets ignore the silence but still take the damage.
    [DefaultExecutionOrder(50)] // after ProceduralWalk, which also writes Spine and the arms every LateUpdate
    public class SilencingHowl : Ability
    {
        [SerializeField] float windup = 0.25f;
        [SerializeField] float damage = 6f;
        [SerializeField] float range = 5f;
        [SerializeField] float arcDegrees = 60f;
        [SerializeField] float silenceDuration = 1.25f;
        [SerializeField] float energyPerHit = 8f;
        [SerializeField] Color roarColor = new Color(0.96f, 0.34f, 0.06f, 0.85f);
        [SerializeField] Color roarCoreColor = new Color(1f, 0.86f, 0.55f, 0.8f);

        [Header("Pose")]
        [SerializeField] float leanBack = 16f;      // chest thrown back during the wind-up
        [SerializeField] float armsSpread = 55f;    // both axes flung out to the sides
        [SerializeField] float holdDuration = 0.25f;
        [SerializeField] float recoverDuration = 0.25f;

        static readonly string[] BoneNames = { "Spine", "UpperArm_L", "UpperArm_R" };

        LimbPose pose;
        Energy energy;
        bool posed;
        bool roaring;        // winding up (pose builds with the wind-up)
        float holdEndTime;   // after the roar: pose held, then eased out
        float recoverEndTime;
        float lastT;         // pose strength 0..1 at the moment the wind-up stopped (for a smooth cancel)

        public override string DisplayName => "Silencing Howl";
        public override string KeyLabel => "R";

        protected override float WindupDuration => windup;
        protected override Color WindupColor => roarColor;

        // Applied only when added in the editor.
        void Reset()
        {
            cooldown = 12f;
        }

        protected override void Awake()
        {
            base.Awake();
            energy = GetComponent<Energy>();
            pose = new LimbPose(transform.Find("Model"), BoneNames);
        }

        protected override bool IsTriggered() => Input.GetKeyDown(KeyCode.R);

        protected override void OnWindupStart()
        {
            roaring = true;
            holdEndTime = recoverEndTime = 0f;
        }

        protected override void OnWindupCancel()
        {
            EaseOut();
        }

        // Drawn on every machine; only the owner's copy strikes.
        protected override void Activate()
        {
            roaring = false;
            lastT = 1f;
            holdEndTime = Time.time + holdDuration;
            recoverEndTime = holdEndTime + recoverDuration;

            Vector3 dir = Aim.AimDirection;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) dir = transform.forward;
            dir.Normalize();

            SlashEffect.Spawn(transform.position, dir, range, arcDegrees, 0.45f, roarColor);
            SlashEffect.Spawn(transform.position, dir, range * 0.6f, arcDegrees * 0.7f, 0.3f, roarCoreColor);
            MeleeSound.PowerImpact(0.55f, at: transform.position);
            if (IsReplica) return;

            int hits = 0;
            foreach (Health target in HaldrenWeapons.EnemiesInCone(gameObject, Health, transform.position, dir, range, arcDegrees))
            {
                hits++;
                target.Strike(Hit.Direct(damage).WithSilence(silenceDuration, interrupt: true), gameObject, landed =>
                {
                    if (landed && energy != null) energy.Gain(energyPerHit);
                });
            }
            if (hits > 0) MeleeSound.Impact(hits, at: transform.position);
        }

        protected override void Cancel()
        {
            if (roaring) EaseOut();
        }

        void EaseOut()
        {
            roaring = false;
            holdEndTime = Time.time;
            recoverEndTime = Time.time + recoverDuration;
        }

        void LateUpdate()
        {
            ApplyPose();
        }

        // Wind-up: lean back with the axes flung wide. Roar: hold it. Then ease back to neutral.
        void ApplyPose()
        {
            float now = Time.time;
            float t;

            if (roaring && windup > 0f)
            {
                t = Mathf.SmoothStep(0f, 1f, 1f - WindupRemaining / windup);
                lastT = t;
            }
            else if (now < holdEndTime)
            {
                t = lastT;
            }
            else if (now < recoverEndTime)
            {
                t = lastT * Mathf.SmoothStep(1f, 0f, 1f - (recoverEndTime - now) / recoverDuration);
            }
            else
            {
                if (posed)
                {
                    pose.Reset();
                    posed = false;
                }
                return;
            }

            posed = true;
            pose.Reset();
            pose.Rotate("Spine", transform.right, -leanBack * t);
            // The model faces +Z, so its left (_L) arm hangs on -X and lifts with a negative roll (as BladeTempest).
            if (TwoHandedGrip.Swing(gameObject, pose, -armsSpread * t)) return;
            pose.Rotate("UpperArm_L", transform.forward, -armsSpread * t);
            pose.Rotate("UpperArm_R", transform.forward, armsSpread * t);
        }
    }
}
