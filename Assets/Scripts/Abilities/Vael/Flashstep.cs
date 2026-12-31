using Anathema.Combat;
using UnityEngine;

namespace Anathema.Abilities.Vael
{
    // Space: the Vael steps through the warp, vanishing and reappearing at the cursor (pulled in to max range; it
    // passes over walls but never lands inside one). She leaves a pool of burning warp-fire where she lands that burns enemies standing in
    // it. Replicas only play the flashes and the flames; the owner's synced position does the rest.
    public class Flashstep : Ability
    {
        [SerializeField] float range = 8f;
        [SerializeField] float fireRadius = 2.2f;
        [SerializeField] float fireDuration = 4f;
        [SerializeField] float fireDamagePerSecond = 12f;

        CharacterController controller;

        protected override float WindupDuration => 0.25f;
        protected override Color WindupColor => VaelFx.Cyan;

        public override string DisplayName => "Flashstep";
        public override float MovementRange => range;
        internal float CastProgress => WindupProgress;
        public override string KeyLabel => "Space";

        // Applied only when added in the editor.
        void Reset()
        {
            cooldown = 6f;
        }

        protected override void Awake()
        {
            base.Awake();
            controller = GetComponent<CharacterController>();
        }

        protected override bool IsTriggered()
        {
            return Input.GetKeyDown(KeyCode.Space);
        }

        protected override void Activate()
        {
            Vector3 from = transform.position;
            VaelFx.Ring(from, 0.2f, 1.6f, 0.3f, VaelFx.Cyan);

            // Both machines work out the same landing spot from the cast cue's aim point.
            Vector3 dir = Aim.AimPoint - from;
            dir.y = 0f;
            float distance = Mathf.Min(range, dir.magnitude);
            dir = dir.sqrMagnitude < 0.0001f ? transform.forward : dir.normalized;

            // The step passes over walls, but she can't land inside one: back off to the nearest clear spot.
            distance = LandingSpot.Clear(transform, from, dir, distance);

            Vector3 to = from + dir * distance;

            // The owner moves; a replica's position update carries the character to the new spot.
            if (!IsReplica && distance >= 0.5f)
            {
                if (controller != null) controller.enabled = false;
                transform.position = to;
                if (controller != null) controller.enabled = true;
            }

            if (distance >= 0.5f) AbilityFx.Teleport(from, to, VaelFx.Cyan);
            else VaelFx.Ring(to, 0.2f, 1.6f, 0.3f, VaelFx.Cyan);
            // Cloud Mantle upgrade: arriving through the warp wraps her in a shield (every machine shows it).
            if (Anathema.Upgrades.UpgradeState.Has(gameObject, VaelUpgrade.CloudMantle))
                GaleWardShield.Grant(gameObject, Health.IsAuthority, VaelUpgrade.CloudMantleStrength, VaelUpgrade.CloudMantleSeconds);

            float radius = VaelUpgrade.Has(gameObject, VaelUpgrade.ScorchedStep) ? VaelUpgrade.ScorchedStepRadius : fireRadius;
            FirePool.Spawn(gameObject, Health.Team, to, radius, fireDuration, fireDamagePerSecond, !IsReplica, FirePool.Storm);

            // Slip the Chains: the warp strips any slow off her and carries her on faster.
            if (!IsReplica && VaelUpgrade.Has(gameObject, VaelUpgrade.SlipTheChains))
            {
                Purge.Shed(gameObject, Purge.Slows);
                Hasted.Apply(gameObject, VaelUpgrade.SlipTheChainsSeconds);
            }
        }

        protected override void Cancel()
        {
        }
    }
}
