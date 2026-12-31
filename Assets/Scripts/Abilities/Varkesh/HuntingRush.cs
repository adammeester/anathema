using System.Collections.Generic;
using Anathema.Combat;
using Anathema.Player;
using UnityEngine;

namespace Anathema.Abilities.Varkesh
{
    // R: Hunting Rush No wind-up: he breaks into a lumbering sprint (much faster for a moment, steered as normal).
    // The first enemy he runs into while sprinting is bowled over: knocked aside to whichever side they were on, with a
    // brief stun. One bowl per sprint (two different
    // enemies with Endless Hunt). Not a leap, so no invulnerability: it's his only gap-closer, and a ranger who
    // saves a disengage for it wins the race.
    //
    // The sprint is replayed on every copy from the cue (the server moves him at the same speed the owner predicts);
    // the owner decides the bowl.
    [DefaultExecutionOrder(50)]
    public class HuntingRush : Ability, IMoveSpeedModifier
    {
        [SerializeField] float duration = 1.5f;
        [SerializeField] float speedBonus = 0.7f;
        [SerializeField] float bowlDamage = 12f;
        [SerializeField] float bowlDistance = 2f;
        [SerializeField] float bowlKnockDuration = 0.2f;
        [SerializeField] float bowlStun = 0.3f;
        [SerializeField] float catchRadius = 0.9f;
        [SerializeField] float energyPerHit = 8f;
        [SerializeField] float lean = 18f;

        static readonly string[] BoneNames = { "Spine" };

        CharacterController controller;
        Energy energy;
        LimbPose pose;
        bool posed;
        float endTime;
        readonly HashSet<Health> bowled = new HashSet<Health>(); // this sprint
        int MaxBowls => VarkeshUpgrade.Has(gameObject, VarkeshUpgrade.EndlessHunt) ? 2 : 1;
        Vector3 lastPosition;
        Vector3 heading;
        TrailRenderer dust;

        public bool Sprinting => Time.time < endTime && Health != null && !Health.IsDead;
        public float MoveSpeedMultiplier => Sprinting ? 1f + speedBonus : 1f;

        public override string DisplayName => "Hunting Rush";
        public override string KeyLabel => "R";

        void Reset()
        {
            cooldown = 9f;
        }

        protected override void Awake()
        {
            base.Awake();
            controller = GetComponent<CharacterController>();
            energy = GetComponent<Energy>();
            pose = new LimbPose(transform.Find("Model"), BoneNames);
        }

        protected override bool IsTriggered()
        {
            return Input.GetKeyDown(KeyCode.R) && !VarkeshKit.Grabbing(gameObject);
        }

        protected override void Activate()
        {
            endTime = Time.time + duration;
            bowled.Clear();
            lastPosition = transform.position;
            heading = transform.forward;
            Sfx.PlayAt(Sfx.Fissure, transform.position, 0.3f, 1.3f, 1.45f, 0.5f);
            if (dust == null)
            {
                var go = new GameObject("Sprint Dust");
                go.transform.SetParent(transform, false);
                go.transform.localPosition = Vector3.up * 0.15f;
                dust = go.AddComponent<TrailRenderer>();
                dust.time = 0.35f;
                dust.startWidth = 0.9f;
                dust.endWidth = 0.1f;
                dust.sharedMaterial = VisualUtil.UnlitMaterial(new Color(0.55f, 0.5f, 0.4f, 0.35f), 2999);
                dust.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            dust.Clear();
            dust.emitting = true;
        }

        protected override void Cancel()
        {
            // The sprint itself has no wind-up to stop; C ends nothing (the server keeps the same speed either way).
        }

        protected override void Update()
        {
            base.Update();
            bool sprinting = Sprinting;
            if (dust != null && dust.emitting != sprinting) dust.emitting = sprinting;
            if (!sprinting) return;

            // Which way he's actually going (he faces the cursor, which needn't be where he runs).
            Vector3 moved = transform.position - lastPosition;
            moved.y = 0f;
            lastPosition = transform.position;
            if (moved.sqrMagnitude > 0.0004f) heading = moved.normalized;

            // Planted behind his guard, he bowls no one.
            if (!IsReplica && bowled.Count < MaxBowls && controller != null && !VarkeshKit.Guarding(gameObject)) TryBowl();
        }

        void TryBowl()
        {
            Vector3 probe = transform.position + Vector3.up + heading * (catchRadius + 0.3f);
            Health best = null;
            float bestDistance = float.PositiveInfinity;
            foreach (Collider c in Physics.OverlapSphere(probe, catchRadius, ~0, QueryTriggerInteraction.Ignore))
            {
                Health h = c.GetComponentInParent<Health>();
                if (h == null || h == Health || h.Team == Health.Team || h.IsDead || h.Structure || bowled.Contains(h)) continue;
                float d = (h.transform.position - transform.position).sqrMagnitude;
                if (d >= bestDistance) continue;
                bestDistance = d;
                best = h;
            }
            if (best == null) return;

            float damage = bowled.Count == 0 ? bowlDamage : VarkeshUpgrade.EndlessHuntDamage;
            bowled.Add(best);
            // Knocked aside: off to whichever side of his path they stood on.
            Vector3 right = Vector3.Cross(Vector3.up, heading);
            Vector3 to = best.transform.position - transform.position;
            Vector3 side = Vector3.Dot(right, to) >= 0f ? right : -right;
            Hit hit = Hit.Direct(damage).WithKnockback((side + heading * 0.5f).normalized, bowlDistance, bowlKnockDuration)
                .WithStun(bowlStun);
            best.Strike(hit, gameObject, landed =>
            {
                if (!landed) return;
                if (energy != null) energy.Gain(energyPerHit);
                MeleeSound.Impact(at: transform.position);
                Sfx.PlayAt(Sfx.HammerSmash, transform.position, 0.4f, 0.9f, 1f, 0.5f);
            });
        }

        void LateUpdate()
        {
            if (!Sprinting)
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
            pose.Rotate("Spine", transform.right, lean);
        }

        void OnDestroy()
        {
            if (dust != null) Destroy(dust.sharedMaterial);
        }
    }
}
