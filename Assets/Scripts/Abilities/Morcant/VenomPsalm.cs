using Anathema.Combat;
using UnityEngine;

namespace Anathema.Abilities.Morcant
{
    // Hold left mouse to spit globs of plague along the aim direction. Each glob does a little damage and adds a stack
    // of Festering to the target: a weak damage over time. Each stack lasts only 2.5 attack intervals, so the rot
    // only builds up while the hits keep landing; miss for a moment and it drains away.
    public class VenomPsalm : Ability
    {
        // How many attack intervals one stack of rot lasts.
        public const float StackIntervals = 2.5f;
        // Flat extra seconds added to each stack's duration.
        public const float RotBonusSeconds = 1f;

        [SerializeField] float damage = 6f;
        [SerializeField] float rotDamagePerSecond = 2.5f;
        [SerializeField] float range = 13f;
        [SerializeField] float projectileSpeed = 22f;
        [SerializeField] float projectileRadius = 0.3f;
        [SerializeField] float muzzleHeight = 1.3f;
        [SerializeField] float muzzleForward = 0.7f;
        [SerializeField] float energyPerHit = 6f;
        [SerializeField] Color globColor = new Color(0.99f, 0.23f, 0.48f);

        // How long one stack of rot lasts: follows the attack rate, so changing the cooldown rescales it.
        // Virulence makes every stack last a little longer.
        public float RotDuration => cooldown * StackIntervals + RotBonusSeconds
                                    + (MorcantUpgradeEffects.Has(gameObject, MorcantUpgrade.Virulence) ? MorcantUpgrade.VirulenceExtraSeconds : 0f);

        // One stack's rot damage per second (the fly lays the same rot: see MorcantUpgradeEffects.ApplySpitRot).
        public float RotDamagePerSecond => rotDamagePerSecond;

        Energy energy;
        Material globMaterial;
        Material haloMaterial;

        protected override float WindupDuration => 0.15f / AttackSpeed;
        protected override Color WindupColor => globColor;

        protected override void OnWindupStart() => MorcantPose.For(gameObject).ReadySpit(WindupRemaining + 0.1f);

        protected override void OnWindupCancel() => MorcantPose.For(gameObject).Release();

        public override string DisplayName => "Venom Psalm";
        public override string KeyLabel => "LMB";

        // Applied only when added in the editor.
        void Reset()
        {
            cooldown = 0.7f;
        }

        protected override void Awake()
        {
            base.Awake();
            energy = GetComponent<Energy>();
        }

        void OnDestroy()
        {
            if (globMaterial != null) Destroy(globMaterial);
            if (haloMaterial != null) Destroy(haloMaterial);
        }

        protected override bool IsTriggered()
        {
            return Input.GetMouseButton(0) && !PrimaryFireBlocked;
        }

        protected override void Activate()
        {
            Vector3 dir = Aim.AimDirection;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) dir = transform.forward;
            dir.Normalize();

            Vector3 origin = transform.position + Vector3.up * muzzleHeight + dir * muzzleForward;

            // Raise the palm, then fire along the original attack line.
            MorcantPose pose = MorcantPose.For(gameObject);
            pose.Spit();
            origin = pose.MuzzlePosition(dir, origin);

            // The hand sits off the body's centre line, so firing parallel to AimDirection misses the cursor by that
            // offset. Aim from the hand at the aim point instead (flat), unless the cursor is too close to be meaningful.
            Vector3 toAim = Aim.AimPoint - origin;
            toAim.y = 0f;
            if (toAim.sqrMagnitude > 0.25f) dir = toAim.normalized;

            if (globMaterial == null) globMaterial = VisualUtil.UnlitMaterial(globColor);
            if (haloMaterial == null) haloMaterial = VisualUtil.UnlitMaterial(new Color(globColor.r, globColor.g, globColor.b, 0.35f));

            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "Plague Glob";
            Destroy(go.GetComponent<Collider>());
            go.transform.position = origin;
            go.transform.localScale = Vector3.one * (projectileRadius * 1.6f);
            go.GetComponent<Renderer>().sharedMaterial = globMaterial;
            go.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            GameObject halo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            halo.name = "Halo";
            Destroy(halo.GetComponent<Collider>());
            halo.transform.SetParent(go.transform, false);
            halo.transform.localScale = Vector3.one * 1.8f;
            halo.GetComponent<Renderer>().sharedMaterial = haloMaterial;
            halo.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            TrailRenderer trail = go.AddComponent<TrailRenderer>();
            var toxin = Anathema.Player.ArenaRig.Find(transform.Find("Model"), "Toxin");
            if (toxin != null) trail.AddPosition(toxin.position);
            trail.time = 0.15f;
            trail.startWidth = projectileRadius;
            trail.endWidth = 0f;
            trail.sharedMaterial = haloMaterial;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            Sfx.PlayAt(Sfx.PlagueWeaponShot, transform.position, 0.4f, 0.95f, 1.1f, 0.8f);
            var glob = go.AddComponent<Projectile>();
            glob.Init(gameObject, Health.Team, damage, projectileSpeed, range, projectileRadius, dir, OnHit)
                .WithRiders(Hit.Direct(0f).AsBasic());
            // Healing Verse: globs stop on allies and heal them (a replica's glob stops there too, but only looks the part).
            if (MorcantUpgradeEffects.Has(gameObject, MorcantUpgrade.TonicSpit)) glob.WithAllyHit(OnAllyHit);
        }

        void OnAllyHit(Health ally)
        {
            if (IsReplica || ally == null || ally.IsDead) return;
            Healing.Apply(ally, MorcantUpgrade.TonicHeal, gameObject);
        }

        // The projectile only reports hits that actually dealt damage; a replica's visual glob never gets here.
        void OnHit(Health target)
        {
            HitMarkerSound.Play();
            if (energy != null) energy.Gain(energyPerHit);
            if (target.IsDead) return;

            // Last Rites: a target already at maximum rot bursts it all, then the new glob starts it over.
            if (MorcantUpgradeEffects.Has(gameObject, MorcantUpgrade.BurstingPustules)
                && target.TryGetComponent(out Festering rot) && !rot.IsReplica
                && rot.Stacks >= MorcantUpgradeEffects.MaxFesteringStacks(gameObject))
            {
                int popped = rot.Consume();
                Infestation.BurstEffect.Spawn(target.transform.position, MorcantUpgrade.PustuleFlashRadius);
                Sfx.PlayAt(Sfx.DiseaseBurst, transform.position, 0.35f, 1.15f, 1.3f, 1.2f);
                target.Strike(Hit.Direct(popped * MorcantUpgrade.PustuleDamagePerStack).AsBasic(), gameObject);
                if (target.IsDead) return;
            }

            Festering.Apply(target.gameObject, gameObject, energy, RotDuration, rotDamagePerSecond);
        }

        // Once the glob leaves there is nothing to cancel (a wind-up in progress is cancelled by the base class).
        protected override void Cancel()
        {
        }
    }
}
