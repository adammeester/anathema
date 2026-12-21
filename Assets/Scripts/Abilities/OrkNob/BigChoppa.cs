using Anathema.Abilities.GreyKnightInterceptor;
using Anathema.Combat;
using UnityEngine;

namespace Anathema.Abilities.OrkNob
{
    // LMB (click or hold): Big Choppa. A three-swing chain: two quick cleaves across the front, forehand then backhand,
    // then the Krump: a slower overhead slam that hits harder and shoves what it hits. The chain starts over after a
    // pause in swinging. During WAAAGH! he swings faster and every second swing is a Krump.
    //
    // Online: whether a swing is the Krump travels as the cue's EX flag, so every copy shows the same swing.
    [DefaultExecutionOrder(50)] // after ProceduralWalk, which also writes the spine and arms every LateUpdate
    public class BigChoppa : Ability
    {
        [Header("Cleave")]
        [SerializeField] float damage = 13f;
        [SerializeField] float range = 2.6f;
        [SerializeField] float arcDegrees = 110f;
        [SerializeField] float windupDuration = 0.15f;
        [SerializeField] float swingDuration = 0.12f;
        [SerializeField] float recoverDuration = 0.25f;
        [SerializeField] float energyPerHit = 6f;

        [Header("Krump (every third swing)")]
        [SerializeField] float krumpDamage = 22f;
        [SerializeField] float krumpRange = 2.9f;
        [SerializeField] float krumpArcDegrees = 90f;
        [SerializeField] float krumpWindup = 0.3f;
        [SerializeField] float krumpShove = 1.2f;
        [SerializeField] float krumpShoveDuration = 0.18f;
        [SerializeField] float krumpEnergyPerHit = 10f;

        [Header("Chain")]
        [SerializeField] float comboWindow = 1.2f;  // a swing later than this after the last starts the chain over
        [SerializeField] int chainLength = 3;
        [SerializeField] int waaaghChainLength = 2;

        [Header("Pose")]
        [SerializeField] float spineTwist = 32f;
        [SerializeField] float armSwing = 70f;
        [SerializeField] float krumpRaise = 140f;

        static readonly string[] BoneNames = { "Spine", "UpperArm_R", "Forearm_R" };

        Energy energy;
        LimbPose pose;
        bool posed;
        bool active;
        bool krump;
        bool backhand;
        int chainIndex;
        float lastSwing = float.NegativeInfinity;
        float speed = 1f;
        float strikeAt, swingEnd, recoverEnd, curWindup;

        public override string DisplayName => "Big Choppa";
        public override string KeyLabel => "LMB";
        protected override bool ScalesWithAttackSpeed => true;

        void Reset()
        {
            cooldown = 0.75f;
        }

        protected override void Awake()
        {
            base.Awake();
            energy = GetComponent<Energy>();
            pose = new LimbPose(transform.Find("Model"), BoneNames);
        }

        protected override bool IsTriggered()
        {
            if (PrimaryFireBlocked || NobKit.Grabbing(gameObject) || NobKit.Shooting(gameObject)) return false;
            return Input.GetMouseButton(0);
        }

        // Which link of the chain the next swing is, counting from 0.
        int NextIndex() => Time.time - lastSwing > comboWindow ? 0 : chainIndex;

        protected override void Activate()
        {
            int length = NobKit.Waaaghing(gameObject) ? waaaghChainLength : chainLength;
            if (!IsReplica)
            {
                int index = NextIndex();
                ExActivation = index >= length - 1;
                chainIndex = ExActivation ? 0 : index + 1;
            }
            krump = ExActivation;
            lastSwing = Time.time;
            if (!krump) backhand = !backhand;

            speed = Enraged.AttackSpeedMultiplier(gameObject);
            curWindup = (krump ? krumpWindup : windupDuration) / speed;
            strikeAt = BeginWindup(curWindup, Strike);
            swingEnd = strikeAt + swingDuration / speed;
            recoverEnd = swingEnd + recoverDuration / speed;
            active = true;
        }

        protected override void Cancel()
        {
            if (!active) return;
            active = false;
            recoverEnd = Time.time + recoverDuration;
        }

        void Strike()
        {
            Vector3 dir = NobKit.FlatAim(Aim.AimDirection, transform);
            float reach = krump ? krumpRange : range;
            float arc = krump ? krumpArcDegrees : arcDegrees;

            SlashEffect.Spawn(transform.position, dir, reach, arc, swingDuration * 2f, krump ? NobKit.Red : NobKit.Iron);
            MeleeSound.Swing(false, krump ? 0.5f : 0.4f, krump ? 0.7f : 0.85f, krump ? 0.8f : 0.98f, at: transform.position);
            if (krump)
            {
                Anathema.Abilities.Psyker.PsykerFx.Ring(transform.position + dir * reach * 0.6f + Vector3.up * 0.1f, 0.3f, 1.6f, 0.3f, NobKit.Red, 0.2f);
                Sfx.PlayAt(Sfx.HammerSmash, transform.position, 0.5f, 0.75f, 0.85f, 0.6f);
            }
            if (IsReplica) return;

            int hits = 0;
            foreach (Health enemy in NobKit.EnemiesInCone(Health, transform.position, dir, reach, arc).ToArray())
            {
                Hit hit = Hit.Direct(krump ? krumpDamage : damage);
                if (krump)
                {
                    Vector3 push = enemy.transform.position - transform.position;
                    push.y = 0f;
                    hit = hit.WithKnockback(push.sqrMagnitude > 0.0001f ? push.normalized : dir, krumpShove, krumpShoveDuration);
                }
                hits++;
                float gain = krump ? krumpEnergyPerHit : energyPerHit;
                enemy.Strike(hit, gameObject, landed =>
                {
                    if (landed && energy != null) energy.Gain(gain);
                });
            }
            if (hits > 0) MeleeSound.Impact(hits, at: transform.position);
            // A Krump hits the ground hard enough to send a Hoarfrost casket across the ice.
            if (krump) Anathema.Arena.CasketField.Cone(gameObject, transform.position, dir, reach, arc);
        }

        void LateUpdate()
        {
            float now = Time.time;
            float twist = 0f, arm = 0f, lean = 0f;
            float side = backhand ? -1f : 1f;

            if (active && now < strikeAt)
            {
                float t = Mathf.SmoothStep(0f, 1f, 1f - (strikeAt - now) / Mathf.Max(0.01f, curWindup));
                if (krump) { arm = Mathf.Lerp(0f, -krumpRaise, t); lean = Mathf.Lerp(0f, -10f, t); }
                else { twist = Mathf.Lerp(0f, spineTwist * side, t); arm = Mathf.Lerp(0f, -armSwing * 0.6f, t); }
            }
            else if (active && now < swingEnd)
            {
                float t = 1f - (swingEnd - now) / Mathf.Max(0.01f, swingEnd - strikeAt);
                t = 1f - (1f - t) * (1f - t);
                if (krump) { arm = Mathf.Lerp(-krumpRaise, 25f, t); lean = Mathf.Lerp(-10f, 22f, t); }
                else { twist = Mathf.Lerp(spineTwist * side, -spineTwist * side, t); arm = Mathf.Lerp(-armSwing * 0.6f, -armSwing * 0.2f, t); }
            }
            else if (now < recoverEnd)
            {
                active = false;
                float t = Mathf.SmoothStep(0f, 1f, 1f - (recoverEnd - now) / Mathf.Max(0.01f, recoverEnd - swingEnd));
                if (krump) { arm = Mathf.Lerp(25f, 0f, t); lean = Mathf.Lerp(22f, 0f, t); }
                else { twist = Mathf.Lerp(-spineTwist * side, 0f, t); arm = Mathf.Lerp(-armSwing * 0.2f, 0f, t); }
            }
            else
            {
                active = false;
                if (posed)
                {
                    pose.Reset();
                    posed = false;
                }
                return;
            }

            posed = true;
            pose.Reset();
            pose.Rotate("Spine", Vector3.up, twist);
            pose.Rotate("Spine", transform.right, lean);
            pose.Rotate("UpperArm_R", transform.right, arm);
        }
    }
}
