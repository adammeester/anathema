using System.Collections.Generic;
using Anathema.Abilities.GreyKnightInterceptor;
using Anathema.Combat;
using Anathema.Player;
using UnityEngine;

namespace Anathema.Abilities.OrkNob
{
    // RMB: the kombi-gun bolted to the side of his power klaw. Which one is his row 1 talent (NobUpgrade.GunOf):
    //   Kustom Shoota   - the spray described below.
    //   Burna           - a short cone of flame that he sweeps with his aim, moving slowly. Staying in it for a second
    //                     sets an enemy on fire.
    //   Rokkit Launcha  - after a short wind-up, one slow rocket that bursts on impact (see Rokkit).
    // All three live here because the prefab's ability list is fixed; each has its own cooldown.
    //
    // Kustom Shoota: a short channel of dakka: a dozen slugs sprayed at random inside a cone along his aim, while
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
        [SerializeField] float energyPerHit = 2f;
        [SerializeField] float moveSpeedScale = 0.6f;

        [Header("Burna")]
        [SerializeField] float burnaCooldown = 6f;
        [SerializeField] float burnaDuration = 1.5f;
        [SerializeField] float burnaRange = 4.5f;
        [SerializeField] float burnaArcDegrees = 40f;       // the whole cone
        [SerializeField] float burnaDamage = 24f;           // over the full duration
        [SerializeField] float burnaExposure = 1f;          // seconds in the flames, per use, that set an enemy on fire
        [SerializeField] float burnaBurnPerSecond = 4f;
        [SerializeField] float burnaBurnSeconds = 3f;
        [SerializeField] float burnaMoveSpeedScale = 0.6f;
        [SerializeField] float burnaEnergyPerTick = 3f;

        [Header("Rokkit Launcha")]
        [SerializeField] float rokkitCooldown = 7f;
        [SerializeField] float rokkitWindup = 0.35f;
        [SerializeField] float rokkitDamage = 28f;
        [SerializeField] float rokkitRadius = 2f;
        [SerializeField] float rokkitRange = 12f;
        [SerializeField] float rokkitSpeed = 13f;
        [SerializeField] float rokkitShieldBreak = 2f;
        [SerializeField] float rokkitEnergyPerHit = 10f;

        const float FlameTick = 0.25f;
        const float RokkitRecoil = 0.25f;

        // Where the kombi-gun's barrels end once the klaw arm is up (right, up, forward of his feet): the twin shoota
        // barrels, and the fat tube below them that is the Burna or the Rokkit Launcha. These match the klaw in
        // Art/ork_nob.py and the pose in NobKit.LevelKlawArm, so change them together.
        static readonly Vector3 ShootaMuzzle = new Vector3(-1.62f, 1.91f, 2.01f);
        static readonly Vector3 TubeMuzzle = new Vector3(-1.62f, 1.71f, 1.85f);

        // Shots fly a little below the barrels, so they can't pass over the shortest champions.
        const float SlugHeight = 1.7f;
        const float RokkitHeight = 1.6f;
        const float MinTargetDistance = 3f; // a cursor right at his feet doesn't turn the shots sideways

        static readonly string[] BoneNames = { "UpperArm_L", "Forearm_L" };

        Energy energy;
        LimbPose pose;
        bool posed;
        int left;
        float nextShot;
        float endTime;
        Material slugMaterial;

        // The gun this use was fired with, so a change between rounds can't alter a burst in progress.
        NobGun firing;
        Dictionary<Health, int> slugHits;                                              // Get Pinned!: hits per enemy, per use
        readonly Dictionary<Health, float> exposure = new Dictionary<Health, float>(); // Burna: seconds in the flames, per use
        readonly HashSet<Health> scorched = new HashSet<Health>();
        Smite.FlameJet jet;
        AudioSource roar;
        float nextFlame;
        float armUpUntil; // the Rokkit Launcha's aim and recoil

        NobGun Gun => NobUpgrade.GunOf(gameObject);
        bool Talent(int bit) => NobUpgrade.Has(gameObject, bit);
        float Spread => Talent(NobUpgrade.MoreDakka) ? NobUpgrade.MoreDakkaSpread : spreadDegrees;

        public bool Firing { get; private set; }
        public float MoveSpeedMultiplier => !Firing ? 1f
            : firing == NobGun.Burna ? burnaMoveSpeedScale
            : Talent(NobUpgrade.RunninDakka) ? NobUpgrade.RunninDakkaMove : moveSpeedScale;

        public override string DisplayName => Gun == NobGun.Burna ? "Burna" : Gun == NobGun.Rokkit ? "Rokkit Launcha" : "Kustom Shoota";
        public override string IconName => Gun == NobGun.Burna ? "KustomShoota_Burna" : Gun == NobGun.Rokkit ? "KustomShoota_Rokkit" : base.IconName;
        public override string KeyLabel => "RMB";

        // Only the rocket gives warning.
        protected override float WindupDuration => Gun == NobGun.Rokkit ? rokkitWindup : 0f;
        protected override Color WindupColor => NobKit.Red;

        protected override void OnWindupStart() => armUpUntil = Time.time + rokkitWindup + RokkitRecoil;
        protected override void OnWindupCancel() => armUpUntil = 0f;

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
            StopFlames();
        }

        protected override bool IsTriggered()
        {
            return Input.GetMouseButton(1) && !NobKit.Grabbing(gameObject);
        }

        protected override void Activate()
        {
            firing = Gun;
            if (firing == NobGun.Rokkit)
            {
                FireRokkit();
                return;
            }
            Firing = true;
            if (firing == NobGun.Burna)
            {
                StartFlames();
                return;
            }
            slugHits = new Dictionary<Health, int>();
            left = Mathf.Max(1, bullets);
            endTime = Time.time + channelDuration;
            nextShot = Time.time;
            FireLine(ShootaMuzzle, SlugHeight, range, out Vector3 from, out Vector3 dir, out float reach);
            from.y = transform.position.y + 0.08f;
            Anathema.Abilities.Psyker.PsykerFx.Arc(from, dir, Spread * 0.5f, reach,
                channelDuration, new Color(NobKit.Brass.r, NobKit.Brass.g, NobKit.Brass.b, 0.35f));
        }

        protected override void Cancel()
        {
            Firing = false;
            left = 0;
            armUpUntil = 0f;
            StopFlames();
        }

        protected override void Update()
        {
            // Each gun has its own cooldown. Set before the press is read, and only while ready, so a gun changed between
            // rounds never rescales a cooldown already running.
            if (CooldownRemaining <= 0f && cooldown > 0f)
                CooldownScale = (Gun == NobGun.Burna ? burnaCooldown : Gun == NobGun.Rokkit ? rokkitCooldown : cooldown) / cooldown;
            base.Update();
            if (!Firing) return;
            if (firing == NobGun.Burna)
            {
                UpdateFlames();
                return;
            }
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
            FireLine(ShootaMuzzle, SlugHeight, range, out Vector3 origin, out Vector3 dir, out float reach);
            dir = Quaternion.AngleAxis(Random.Range(-Spread, Spread) * 0.5f, Vector3.up) * dir;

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
            go.AddComponent<Projectile>().Init(gameObject, Health.Team, damage, projectileSpeed, reach, projectileRadius, dir, SlugLanded(slugHits));
        }

        Vector3 Muzzle(Vector3 offset, Vector3 aim) => transform.position + Quaternion.LookRotation(aim) * offset;

        // The straight line a shot flies: from the barrels to what he is aiming at, which is the first enemy on his aim or
        // else the cursor. The gun hangs well out to his left, so shots parallel to his aim would pass beside the target.
        void FireLine(Vector3 muzzle, float height, float distance, out Vector3 origin, out Vector3 dir, out float reach)
        {
            Vector3 aim = NobKit.FlatAim(Aim.AimDirection, transform);
            Vector3 toCursor = Aim.AimPoint - transform.position;
            toCursor.y = 0f;
            float target = Mathf.Clamp(toCursor.magnitude, MinTargetDistance, distance);
            Vector3 body = transform.position + Vector3.up * height;

            RaycastHit[] ahead = Physics.SphereCastAll(transform.position + Vector3.up * MouseAim.AimHeight, 0.25f, aim, distance, ~0, QueryTriggerInteraction.Ignore);
            System.Array.Sort(ahead, (x, y) => x.distance.CompareTo(y.distance));
            foreach (RaycastHit hit in ahead)
            {
                Health h = hit.collider.GetComponentInParent<Health>();
                if (h == null)
                {
                    if (hit.distance <= 0f) continue; // the floor or a wall he is already touching
                    break;                            // scenery: nobody behind it is a target
                }
                // An enemy he can't see gets no help from the gun, and isn't given away by it.
                if (h.IsDead || h.Team == Health.Team || FogOfWar.HiddenFrom(h.gameObject, Health.Team)) continue;
                target = Mathf.Max(0.5f, Vector3.Dot(h.transform.position - transform.position, aim));
                // Up close the enemy is beside the barrels, not in front of them: fire from further back along the gun.
                muzzle.z = Mathf.Clamp(target - 1.2f, 0.2f, muzzle.z);
                break;
            }

            muzzle.y = height;
            origin = Muzzle(muzzle, aim);
            // The gun can poke through a wall he stands against; its shots can't.
            Vector3 arm = origin - body;
            float clear = arm.magnitude;
            foreach (RaycastHit hit in Physics.RaycastAll(body, arm.normalized, arm.magnitude, ~0, QueryTriggerInteraction.Ignore))
                if (hit.collider.GetComponentInParent<Health>() == null) clear = Mathf.Min(clear, Mathf.Max(0f, hit.distance - 0.35f));
            origin = body + arm.normalized * clear;

            dir = (body + aim * target - origin).normalized;
            reach = (body + aim * distance - origin).magnitude;
        }

        // Counts the hits of one use, however late its last slugs land.
        System.Action<Health> SlugLanded(Dictionary<Health, int> hits) => target =>
        {
            if (energy != null) energy.Gain(energyPerHit);
            HitMarkerSound.Play(0.2f);
            hits.TryGetValue(target, out int n);
            hits[target] = ++n;
            // Get Pinned!: most of one burst into one enemy slows them, once.
            if (n == NobUpgrade.GetPinnedHits && Talent(NobUpgrade.GetPinned))
                Slowed.Apply(target.gameObject, NobUpgrade.GetPinnedSeconds, NobUpgrade.GetPinnedSlow);
        };

        void StartFlames()
        {
            StopFlames();
            endTime = Time.time + burnaDuration;
            nextFlame = Time.time;
            exposure.Clear();
            jet = Smite.FlameJet.Create();
            roar = Sfx.Loop(Sfx.Flamethrower, jet.transform, 0.2f, 0.85f, 0.1f);
        }

        void StopFlames()
        {
            Sfx.Stop(roar, 0.3f);
            roar = null;
            if (jet != null) jet.Stop(); // what is already in the air burns out
            jet = null;
        }

        void UpdateFlames()
        {
            if (Health.IsDead || Time.time >= endTime)
            {
                Firing = false;
                StopFlames();
                return;
            }
            if (!IsReplica && IsDisabled)
            {
                InterruptSelf();
                return;
            }

            Vector3 aim = NobKit.FlatAim(Aim.AimDirection, transform);
            if (jet != null)
            {
                // From the tube on his klaw toward the far end of the cone, so the flames cover the ground they burn.
                Vector3 nozzle = Muzzle(TubeMuzzle, aim);
                Vector3 reach = transform.position + Vector3.up * 1.1f + aim * burnaRange - nozzle;
                jet.Emit(nozzle, reach.normalized, reach.magnitude);
            }
            if (IsReplica) return;
            while (Time.time >= nextFlame && nextFlame < endTime - 0.01f)
            {
                nextFlame += FlameTick;
                Scorch(aim);
            }
        }

        // Owner: one tick of the cone.
        void Scorch(Vector3 aim)
        {
            Vector3 origin = transform.position;
            scorched.Clear();
            foreach (Collider c in Physics.OverlapSphere(origin + Vector3.up, burnaRange, ~0, QueryTriggerInteraction.Ignore))
            {
                Health target = c.GetComponentInParent<Health>();
                if (target == null || target.Team == Health.Team || target.IsDead || scorched.Contains(target)) continue;
                Vector3 to = c.ClosestPoint(origin) - origin;
                to.y = 0f;
                if (to.magnitude > burnaRange) continue;
                if (to.sqrMagnitude > 0.0001f && Vector3.Angle(aim, to) > burnaArcDegrees * 0.5f) continue;
                scorched.Add(target);

                exposure.TryGetValue(target, out float before);
                float now = before + FlameTick;
                exposure[target] = now;

                Hit flame = Hit.Direct(burnaDamage * FlameTick / burnaDuration).AsAoe().AsDot();
                if (before < burnaExposure - 0.001f && now >= burnaExposure - 0.001f)
                {
                    float seconds = Talent(NobUpgrade.HotterBurna) ? NobUpgrade.HotterBurnaSeconds : burnaBurnSeconds;
                    flame = flame.WithBurn(burnaBurnPerSecond, seconds);
                    if (Talent(NobUpgrade.ExtraCrispy)) flame = flame.With(HitRider.HealCut(NobUpgrade.ExtraCrispyHealCut, seconds));
                }
                target.Strike(flame, gameObject, landed =>
                {
                    if (landed && energy != null) energy.Gain(burnaEnergyPerTick);
                });
            }
        }

        void FireRokkit()
        {
            armUpUntil = Time.time + RokkitRecoil;
            FireLine(TubeMuzzle, RokkitHeight, rokkitRange, out Vector3 origin, out Vector3 dir, out float reach);
            bool busta = Talent(NobUpgrade.TankBusta), close = Talent(NobUpgrade.DangerClose);
            var settings = new Rokkit.Settings
            {
                Damage = rokkitDamage,
                Radius = rokkitRadius,
                Range = reach,
                Speed = rokkitSpeed * (Talent(NobUpgrade.FastaRokkits) ? NobUpgrade.FastaRokkitsScale : 1f),
                ShieldBreak = busta ? NobUpgrade.TankBustaShieldScale : rokkitShieldBreak,
                Pierce = busta ? NobUpgrade.TankBustaPierce : 0f,
                CloseRange = close ? NobUpgrade.DangerCloseRange : 0f,
                CloseDamage = close ? NobUpgrade.DangerCloseDamage : 0f
            };
            Rokkit.Fire(gameObject, Health.Team, origin, dir, settings, !IsReplica, () =>
            {
                if (energy != null) energy.Gain(rokkitEnergyPerHit);
                HitMarkerSound.Play();
            });
            Sfx.PlayAt(Sfx.PsycannonShot, transform.position, 0.4f, 0.65f, 0.75f, 0.6f);
        }

        void LateUpdate()
        {
            if (!Firing && Time.time >= armUpUntil)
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
            // The gun arm comes up level with the aim; the shoota kicks with every slug.
            float kick = Firing && firing == NobGun.Burna ? 0f : 6f * Mathf.Sin(Time.time * 60f);
            NobKit.LevelKlawArm(pose, transform, kick);
        }
    }
}
