using Anathema.Abilities.Vesper;
using Anathema.Combat;
using UnityEngine;

namespace Anathema.Abilities.Neth
{
    // R: Venom Cut. A short, vicious cut in front of the Neth that stuns everything it hits. Thrown as a strike
    // from stealth (out of Night Shroud or an Blindside) it also deals bonus damage and poisons; a waiting Shadow
    // Jump charge adds its bonus too. C during the short wind-up cancels it and refunds the cooldown.
    public class VenomCut : Ability
    {
        [SerializeField] float windup = 0.15f;
        [SerializeField] float damage = 14f;
        [SerializeField] float stealthBonusDamage = 14f;
        [SerializeField] float stunDuration = 1.25f;
        [SerializeField] int stealthPoisonStacks = 2;
        [SerializeField] float poisonDamagePerSecond = 1f;  // per stack
        [SerializeField] float poisonDuration = 4f;
        [SerializeField] float range = 3f;
        [SerializeField] float arcDegrees = 80f;
        [SerializeField] float energyPerHit = 10f;

        Energy energy;
        bool replicaFromStealth;

        public override string DisplayName => "Venom Cut";
        public override string KeyLabel => "R";

        protected override float WindupDuration => windup;
        internal float CutProgress => Mathf.SmoothStep(0f, 1f, WindupProgress);
        protected override Color WindupColor => NethKit.BaleflameBright;

        void Reset()
        {
            cooldown = 13f;
        }

        protected override void Awake()
        {
            base.Awake();
            energy = GetComponent<Energy>();
        }

        // A replica can only tell the cut came from stealth by whether the veil is still drawn as the wind-up begins.
        protected override void OnWindupStart()
        {
            if (IsReplica) replicaFromStealth = Stealthed.IsStealthed(gameObject);
        }

        protected override bool IsTriggered() => Input.GetKeyDown(KeyCode.R);

        // Drawn on every machine; only the owner's copy strikes.
        protected override void Activate()
        {
            Vector3 dir = NethKit.FlatAim(Aim.AimDirection, transform);
            bool fromStealth = replicaFromStealth;
            float bonus = 0f;
            if (!IsReplica) bonus = NethKit.BeginStrike(gameObject, out fromStealth);

            SlashEffect.Spawn(transform.position, dir, range, arcDegrees, 0.25f, fromStealth ? NethKit.BaleflameBright : NethKit.Baleflame);
            if (fromStealth) SlashEffect.Spawn(transform.position, dir, range * 0.7f, arcDegrees * 0.6f, 0.35f, NethKit.Shadow);
            MeleeSound.Slash(0.6f, fromStealth ? 0.75f : 0.95f, fromStealth ? 0.85f : 1.05f, at: transform.position);
            if (IsReplica) return;

            // Deep Rend: a cut out of stealth stuns for longer.
            float stun = fromStealth && NethUpgradeEffects.Has(gameObject, NethUpgrade.DeepRend) ? NethUpgrade.DeepRendStun : stunDuration;
            int stacks = (fromStealth ? stealthPoisonStacks : 0) + NethKit.JumpVenomStacks(gameObject, bonus);

            int hits = 0;
            foreach (Health target in NethKit.EnemiesInCone(Health, transform.position, dir, range, arcDegrees))
            {
                float dealt = (damage + (fromStealth ? stealthBonusDamage : 0f) + bonus) * NethKit.VenomScale(gameObject, target);
                Hit hit = Hit.Direct(dealt).WithStun(stun);
                if (stacks > 0)
                    hit = hit.WithPoison(stacks, poisonDamagePerSecond, poisonDuration);
                hits++;
                target.Strike(hit, gameObject, landed =>
                {
                    if (landed && energy != null) energy.Gain(energyPerHit);
                });
            }
            if (hits > 0) MeleeSound.Impact(hits, at: transform.position);
        }

        protected override void Cancel()
        {
        }
    }
}
