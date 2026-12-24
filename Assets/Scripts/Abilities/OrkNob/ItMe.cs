using Anathema.Combat;
using UnityEngine;

namespace Anathema.Abilities.OrkNob
{
    // Space: 'It Me!, the Nob's counter. He throws his arms wide and dares someone to have a go. The first hit he takes is
    // negated (with its stun or slow), and he makes them pay for it himself: the choppa is charged on the spot, so his
    // next swing is the Krump, his gun is ready again, and an attacker within reach is stopped dead, easing back
    // to full speed, so they are still there when the Krump comes down. Catching nothing gives nothing.
    [DefaultExecutionOrder(100)] // keep in step with Counter
    public class ItMe : Counter
    {
        [SerializeField] float energyGain = 10f;
        [SerializeField] float snareRange = 4f;      // an attacker this close counts as a melee attacker
        [SerializeField] float snareSeconds = 1.5f;  // a full stop that wears off evenly over this long
        [SerializeField] float armSpread = 55f;

        static readonly string[] BoneNames = { "UpperArm_R", "UpperArm_L" };

        LimbPose pose;
        bool posed;

        protected override Color GuardColor => new Color(0.45f, 1f, 0.2f, 0.4f);
        protected override Color GlowColor => new Color(0.4f, 1f, 0.2f, 0.4f);

        // Come On Then!
        protected override float GuardDuration => NobUpgrade.Has(gameObject, NobUpgrade.ComeOnThen) ? NobUpgrade.ComeOnThenGuard : base.GuardDuration;

        public override string DisplayName => "'It Me!";

        void Reset()
        {
            cooldown = 8f;
        }

        protected override void Awake()
        {
            base.Awake();
            pose = new LimbPose(transform.Find("Model"), BoneNames);
        }

        protected override bool IsTriggered()
        {
            return base.IsTriggered() && !NobKit.Grabbing(gameObject);
        }

        protected override void Activate()
        {
            base.Activate();
            Sfx.PlayAt(Sfx.Fissure, transform.position, 0.35f, 0.7f, 0.8f, 0.6f);
        }

        protected override void PoseGuard(float blend)
        {
            posed = true;
            pose.Reset();
            pose.Rotate("UpperArm_R", transform.forward, armSpread * blend);
            pose.Rotate("UpperArm_L", transform.forward, -armSpread * blend);
        }

        protected override void Cancel()
        {
            base.Cancel();
            if (!posed) return;
            posed = false;
            pose.Reset();
        }

        protected override void OnCounterSuccess(GameObject attacker)
        {
            if (TryGetComponent(out Energy energy)) energy.Gain(energyGain);
            if (TryGetComponent(out BigChoppa choppa)) choppa.FillCharge();
            if (TryGetComponent(out KustomShoota shoota)) shoota.ResetCooldown();
            Anathema.Abilities.Psyker.PsykerFx.Ring(transform.position + Vector3.up * 0.1f, 0.5f, 2.4f, 0.3f, NobKit.Waaagh, 0.25f);

            if (attacker == null || !attacker.TryGetComponent(out Health foe) || foe.IsDead || foe.Structure || foe.Team == Health.Team) return;
            Vector3 to = attacker.transform.position - transform.position;
            to.y = 0f;
            if (to.magnitude <= snareRange) Slowed.Apply(attacker, snareSeconds, 1f, true);
        }
    }
}
