using Anathema.Combat;
using UnityEngine;

namespace Anathema.Abilities.Vael
{
    // Hold left mouse to hurl crackling bolts of warp energy along the aim line. Fast and accurate, with a modest
    // damage per bolt; every hit feeds the energy bar that powers Vael's ultimate.
    // Passive: bolts deal 40% more damage to Stormmarked targets (see Stormmarked).
    //
    // Stormstaff (weapon talent): this becomes Gale Sweep, a wide melee arc that hits everything in front of the
    // Vael. Every third swing of a chain is a finisher that hits harder and shoves enemies back. The Stormmarked passive
    // still applies. Hold to keep swinging.
    public class SparkLance : Ability
    {
        [SerializeField] float damage = 13f;
        [SerializeField] float range = 14f;
        [SerializeField] float projectileSpeed = 26f;
        [SerializeField] float projectileRadius = 0.28f;
        [SerializeField] float muzzleHeight = 1.25f;
        [SerializeField] float muzzleForward = 0.6f;
        [SerializeField] float energyPerHit = 8f;
        [SerializeField] float chargedBonus = 0.4f;   // extra damage against Stormmarked targets
        [SerializeField] Color boltColor = new Color(0.45f, 0.95f, 1f);

        [Header("Gale Sweep (Stormstaff)")]
        [SerializeField] float staveDamage = 16f;
        [SerializeField] float staveRange = 3.4f;
        [SerializeField] float staveArc = 110f;
        [SerializeField] float staveWindup = 0.2f;
        [SerializeField] float staveCooldown = 0.7f;
        [SerializeField] float staveKnockback = 1.8f;          // finisher only
        [SerializeField] float staveKnockbackDuration = 0.2f;
        [SerializeField] int staveComboLength = 3;             // every Nth swing in a chain is the finisher
        [SerializeField] float staveComboWindow = 1.1f;        // a pause longer than this resets the chain
        [SerializeField] float staveFinisherDamage = 1.3f;     // finisher damage multiplier

        Energy energy;
        int swingCount;
        float lastSwingTime = -99f;
        Material boltMaterial;
        Material haloMaterial;

        bool Stave => VaelUpgrade.HoldsStave(gameObject);

        protected override float WindupDuration => (Stave ? staveWindup : 0.15f) / AttackSpeed;
        protected override Color WindupColor => boltColor;

        public override string DisplayName => Stave ? "Gale Sweep" : "Spark Lance";
        internal float CastProgress => WindupProgress;
        public override string KeyLabel => "LMB";

        // Applied only when added in the editor.
        void Reset()
        {
            cooldown = 0.55f;
        }

        protected override void Awake()
        {
            base.Awake();
            if (GetComponent<VaelPose>() == null) gameObject.AddComponent<VaelPose>();
            energy = GetComponent<Energy>();
        }

        // The stave swings at its own pace; `cooldown` itself stays the bolt's.
        protected override void Update()
        {
            CooldownScale = Stave && cooldown > 0f ? staveCooldown / cooldown : 1f;
            base.Update();
        }

        void OnDestroy()
        {
            if (boltMaterial != null) Destroy(boltMaterial);
            if (haloMaterial != null) Destroy(haloMaterial);
        }

        protected override bool IsTriggered()
        {
            return Input.GetMouseButton(0) && !PrimaryFireBlocked;
        }

        // Gale Sweep: every enemy in the arc in front of the Vael is struck and shoved back. Every machine shows the
        // arc; only the owner's copy deals the damage.
        void Sweep(Vector3 dir)
        {
            Vector3 origin = transform.position;
            VaelFx.Arc(origin, dir, staveArc * 0.5f, staveRange, 0.2f, VaelFx.Cyan);
            if (IsReplica)
            {
                MeleeSound.Slash(at: transform.position);
                return;
            }
            int hits = 0;

            // Combo: the first swings just cut; the last swing of a chain hits harder and shoves.
            if (Time.time - lastSwingTime > staveComboWindow) swingCount = 0;
            lastSwingTime = Time.time;
            swingCount++;
            bool finisher = swingCount >= Mathf.Max(1, staveComboLength);
            if (finisher) swingCount = 0;
            float swingScale = finisher ? staveFinisherDamage : 1f;
            foreach (Health h in FindObjectsByType<Health>())
            {
                if (h.IsDead || h.Team == Health.Team) continue;

                Vector3 to = h.transform.position - origin;
                to.y = 0f;
                float distance = to.magnitude;
                if (distance > staveRange + 0.4f) continue; // a little allowance for the target's body
                if (distance > 0.05f && Vector3.Angle(dir, to) > staveArc * 0.5f) continue;

                Hit swing = Hit.Direct(staveDamage * swingScale * ChargedScale(h)).AsBasic();
                if (finisher) swing = swing.WithKnockback(to,
                    VaelUpgrade.Has(gameObject, VaelUpgrade.HeavyThird) ? VaelUpgrade.HeavyThirdKnockback : staveKnockback, staveKnockbackDuration);
                Health struckTarget = h;
                hits++;
                h.Strike(swing, gameObject, landed => { if (landed) OnHit(struckTarget); });
            }
            MeleeSound.Swing(hits > 0, at: transform.position);
            MeleeSound.Impact(hits, at: transform.position);
        }

        protected override void Activate()
        {
            Vector3 dir = Aim.AimDirection;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) dir = transform.forward;
            dir.Normalize();

            if (Stave)
            {
                Sweep(dir);
                return;
            }

            Vector3 origin = transform.position + Vector3.up * muzzleHeight + dir * muzzleForward;

            if (boltMaterial == null) boltMaterial = VisualUtil.UnlitMaterial(boltColor);
            if (haloMaterial == null) haloMaterial = VisualUtil.UnlitMaterial(new Color(boltColor.r, boltColor.g, boltColor.b, 0.3f));

            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "Spark Lance";
            Destroy(go.GetComponent<Collider>());
            go.transform.position = origin;
            go.transform.localScale = Vector3.one * (projectileRadius * 1.3f);
            go.GetComponent<Renderer>().sharedMaterial = boltMaterial;
            go.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            GameObject halo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            halo.name = "Halo";
            Destroy(halo.GetComponent<Collider>());
            halo.transform.SetParent(go.transform, false);
            halo.transform.localScale = Vector3.one * 2.2f;
            halo.GetComponent<Renderer>().sharedMaterial = haloMaterial;
            halo.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            TrailRenderer trail = go.AddComponent<TrailRenderer>();
            trail.time = 0.2f;
            trail.startWidth = projectileRadius * 1.1f;
            trail.endWidth = 0f;
            trail.sharedMaterial = haloMaterial;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            Sfx.PlayAt(Sfx.Any(Sfx.MagicAttack1, Sfx.MagicAttack3), transform.position, 0.35f, 0.3f);
            go.AddComponent<Projectile>().Init(gameObject, Health.Team, damage, projectileSpeed, range, projectileRadius, dir, OnHit, ChargedScale)
                .WithRiders(Hit.Direct(0f).AsBasic());
        }

        // Passive: Spark Lances hit Stormmarked enemies harder.
        float ChargedScale(Health target)
        {
            return Charged.IsCharged(target.gameObject) ? 1f + chargedBonus : 1f;
        }

        void OnHit(Health target)
        {
            if (!Stave) HitMarkerSound.Play(); // the stave is a melee weapon: its hits thud instead
            if (!Stave) Sfx.PlayAt(Sfx.MagicImpact, transform.position, 0.3f, 1.05f, 1.2f, 0.8f);
            if (energy != null) energy.Gain(energyPerHit);
        }

        protected override void Cancel()
        {
        }
    }
}
