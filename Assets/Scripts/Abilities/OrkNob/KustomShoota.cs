using Anathema.Combat;
using Anathema.Player;
using UnityEngine;

namespace Anathema.Abilities.OrkNob
{
    // RMB: Kustom Shoota. A short channel of dakka: a dozen slugs sprayed at random inside a cone along his aim, while
    // he lumbers on at reduced speed. Up close most of them land; at range most of them miss. The cone is drawn on the
    // ground as he opens up. Stuns, silence, panic and knockback cut the burst short; C stops it.
    //
    // Every copy fires its own slugs from the cue (each picks its own spread, so the visuals differ slightly); only the
    // owner's slugs do damage.
    [DefaultExecutionOrder(50)]
    public class KustomShoota : Ability, IMoveSpeedModifier
    {
        [SerializeField] float channelDuration = 1f;
        [SerializeField] int bullets = 12;
        [SerializeField] float spreadDegrees = 20f;    // the whole cone
        [SerializeField] float range = 12f;
        [SerializeField] float damage = 3f;
        [SerializeField] float projectileSpeed = 30f;
        [SerializeField] float projectileRadius = 0.18f;
        [SerializeField] float muzzleHeight = 1.6f;    // the barrels strapped on top of the power klaw
        [SerializeField] float muzzleForward = 1.2f;
        [SerializeField] float energyPerHit = 2f;
        [SerializeField] float moveSpeedScale = 0.6f;
        [SerializeField] float armRaise = 75f;

        static readonly string[] BoneNames = { "UpperArm_L" };

        Energy energy;
        LimbPose pose;
        bool posed;
        int left;
        float nextShot;
        float endTime;
        Material slugMaterial;

        public bool Firing { get; private set; }
        public float MoveSpeedMultiplier => Firing ? moveSpeedScale : 1f;

        public override string DisplayName => "Kustom Shoota";
        public override string KeyLabel => "RMB";

        void Reset()
        {
            cooldown = 5f;
        }

        protected override void Awake()
        {
            base.Awake();
            energy = GetComponent<Energy>();
            pose = new LimbPose(transform.Find("Model"), BoneNames);
        }

        void OnDestroy()
        {
            if (slugMaterial != null) Destroy(slugMaterial);
        }

        protected override bool IsTriggered()
        {
            return Input.GetMouseButton(1) && !NobKit.Grabbing(gameObject);
        }

        protected override void Activate()
        {
            Firing = true;
            left = Mathf.Max(1, bullets);
            endTime = Time.time + channelDuration;
            nextShot = Time.time;
            Vector3 dir = NobKit.FlatAim(Aim.AimDirection, transform);
            Anathema.Abilities.Psyker.PsykerFx.Arc(transform.position + Vector3.up * 0.08f, dir, spreadDegrees * 0.5f, range,
                channelDuration, new Color(NobKit.Brass.r, NobKit.Brass.g, NobKit.Brass.b, 0.35f));
        }

        protected override void Cancel()
        {
            Firing = false;
            left = 0;
        }

        protected override void Update()
        {
            base.Update();
            if (!Firing) return;
            if (Health.IsDead || left <= 0)
            {
                Firing = false;
                return;
            }
            if (!IsReplica && IsDisabled)
            {
                InterruptSelf();
                return;
            }
            float interval = channelDuration / Mathf.Max(1, bullets);
            while (Firing && left > 0 && Time.time >= nextShot)
            {
                FireSlug();
                nextShot += interval;
            }
            if (left <= 0 || Time.time >= endTime + interval) Firing = false;
        }

        void FireSlug()
        {
            left--;
            Vector3 aim = NobKit.FlatAim(Aim.AimDirection, transform);
            Vector3 dir = Quaternion.AngleAxis(Random.Range(-spreadDegrees, spreadDegrees) * 0.5f, Vector3.up) * aim;
            Vector3 origin = transform.position + Vector3.up * muzzleHeight + aim * muzzleForward + transform.right * 0.85f;

            if (slugMaterial == null) slugMaterial = VisualUtil.UnlitMaterial(NobKit.Brass);
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "Shoota Slug";
            Destroy(go.GetComponent<Collider>());
            go.transform.position = origin;
            go.transform.localScale = Vector3.one * (projectileRadius * 1.1f);
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = slugMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            TrailRenderer trail = go.AddComponent<TrailRenderer>();
            trail.time = 0.1f;
            trail.startWidth = projectileRadius;
            trail.endWidth = 0f;
            trail.sharedMaterial = slugMaterial;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            if (left % 2 == 0) Sfx.PlayAt(Sfx.HeavyBolterShot, transform.position, 0.22f, 1.15f, 1.35f, 0.25f);
            go.AddComponent<Projectile>().Init(gameObject, Health.Team, damage, projectileSpeed, range, projectileRadius, dir, OnHit);
        }

        void OnHit(Health target)
        {
            if (energy != null) energy.Gain(energyPerHit);
            HitMarkerSound.Play(0.2f);
        }

        void LateUpdate()
        {
            if (!Firing)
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
            // The shoota arm comes up level with the aim and kicks with every slug.
            float kick = 6f * Mathf.Sin(Time.time * 60f);
            pose.Rotate("UpperArm_L", transform.right, -armRaise + kick);
        }
    }
}
