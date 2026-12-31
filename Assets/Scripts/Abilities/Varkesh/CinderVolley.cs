using System.Collections.Generic;
using Anathema.Combat;
using Anathema.Player;
using UnityEngine;

namespace Anathema.Abilities.Varkesh
{
    // RMB: his mouth attack, selected by the first talent row (VarkeshUpgrade.GunOf):
    //   Cinder Volley   - the spray described below.
    //   Infernal Breath           - a short cone of flame that he sweeps with his aim, moving slowly. Staying in it for a second
    //                     sets an enemy on fire.
    //   Furnace Spit  - after a short wind-up, one slow molten orb that bursts on impact (see FurnaceGlob).
    // All three live here because the prefab's ability list is fixed; each has its own cooldown.
    //
    // Cinder Volley: a short burst of fire, a dozen embers sprayed at random inside a cone along his aim, while
    // he lumbers on at reduced speed. Up close most of them land; at range most of them miss. The cone is drawn on the
    // ground as he opens up. Stuns, silence, panic and knockback cut the burst short; C stops it.
    //
    // Every copy fires its own embers from the cue (each picks its own spread, so the visuals differ slightly); only the
    // owner's embers do damage.
    [DefaultExecutionOrder(60)]
    public class CinderVolley : Ability, IMoveSpeedModifier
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

        [Header("Infernal Breath")]
        [SerializeField] float breathCooldown = 6f;
        [SerializeField] float breathDuration = 1.5f;
        [SerializeField] float breathRange = 4.5f;
        [SerializeField] float breathArcDegrees = 40f;       // the whole cone
        [SerializeField] float breathDamage = 24f;           // over the full duration
        [SerializeField] float breathExposure = 1f;          // seconds in the flames, per use, that set an enemy on fire
        [SerializeField] float breathBurnPerSecond = 4f;
        [SerializeField] float breathBurnSeconds = 3f;
        [SerializeField] float breathMoveSpeedScale = 0.6f;
        [SerializeField] float breathEnergyPerTick = 3f;

        [Header("Furnace Spit")]
        [SerializeField] float globCooldown = 7f;
        [SerializeField] float globWindup = 0.35f;
        [SerializeField] float globDamage = 28f;
        [SerializeField] float globRadius = 2f;
        [SerializeField] float globRange = 12f;
        [SerializeField] float globSpeed = 13f;
        [SerializeField] float globShieldBreak = 2f;
        [SerializeField] float globEnergyPerHit = 10f;

        const float FlameTick = 0.25f;
        const float FurnaceGlobRecoil = 0.25f;

        // Retain original trajectory, cursor convergence and wall checks. A trail
        // connects the mouth socket to the first simulated position on each shot.
        static readonly Vector3 VolleyMuzzle = new Vector3(-1.62f, 1.91f, 2.01f);
        static readonly Vector3 TubeMuzzle = new Vector3(-1.62f, 1.71f, 1.85f);

        // Shots fly a little below the barrels, so they can't pass over the shortest champions.
        const float SlugHeight = 1.7f;
        const float FurnaceGlobHeight = 1.6f;
        const float MinTargetDistance = 3f; // a cursor right at his feet doesn't turn the shots sideways

        Energy energy;
        Transform model, mouth;
        int left;
        float nextShot;
        float endTime;
        Material slugMaterial;

        // The breath attack this use was fired with, so a change between rounds can't alter a burst in progress.
        VarkeshBreath firing;
        Dictionary<Health, int> slugHits;                                              // Searing Bind: hits per enemy, per use
        readonly Dictionary<Health, float> exposure = new Dictionary<Health, float>(); // Infernal Breath: seconds in the flames, per use
        readonly HashSet<Health> scorched = new HashSet<Health>();
        GameObject jet;
        Mesh fireMesh;
        Material fireMaterial;
        AudioSource roar;
        float nextFlame;
        float armUpUntil; // the Furnace Spit's aim and recoil

        VarkeshBreath Gun => VarkeshUpgrade.GunOf(gameObject);
        bool Talent(int bit) => VarkeshUpgrade.Has(gameObject, bit);
        float Spread => Talent(VarkeshUpgrade.FocusedHeat) ? VarkeshUpgrade.FocusedHeatSpread : spreadDegrees;

        public bool Firing { get; private set; }
        public float MoveSpeedMultiplier => !Firing ? 1f
            : firing == VarkeshBreath.InfernalBreath ? breathMoveSpeedScale
            : Talent(VarkeshUpgrade.StalkingFire) ? VarkeshUpgrade.StalkingFireMove : moveSpeedScale;

        public override string DisplayName => Gun == VarkeshBreath.InfernalBreath ? "Infernal Breath" : Gun == VarkeshBreath.FurnaceGlob ? "Furnace Spit" : "Cinder Volley";
        public override string IconName => Gun == VarkeshBreath.InfernalBreath ? "CinderVolley_InfernalBreath" : Gun == VarkeshBreath.FurnaceGlob ? "CinderVolley_FurnaceGlob" : base.IconName;
        public override string KeyLabel => "RMB";

        // Only the molten orb gives warning.
        protected override float WindupDuration => Gun == VarkeshBreath.FurnaceGlob ? globWindup : 0f;
        protected override Color WindupColor => VarkeshKit.Red;

        protected override void OnWindupStart() => armUpUntil = Time.time + globWindup + FurnaceGlobRecoil;
        protected override void OnWindupCancel() => armUpUntil = 0f;

        void Reset()
        {
            cooldown = 5f;
        }

        protected override void Awake()
        {
            base.Awake();
            energy = GetComponent<Energy>();
            model = transform.Find("Model");
            mouth = ArenaRig.Find(model, "Mouth");
        }

        void OnDestroy()
        {
            if (slugMaterial != null) Destroy(slugMaterial);
            if (fireMaterial != null) Destroy(fireMaterial);
            if (fireMesh != null) Destroy(fireMesh);
            StopFlames();
            if (jet != null) Destroy(jet);
        }

        protected override bool IsTriggered()
        {
            return Input.GetMouseButton(1) && !VarkeshKit.Grabbing(gameObject);
        }

        protected override void Activate()
        {
            firing = Gun;
            if (firing == VarkeshBreath.FurnaceGlob)
            {
                FireFurnaceGlob();
                return;
            }
            Firing = true;
            if (firing == VarkeshBreath.InfernalBreath)
            {
                StartFlames();
                return;
            }
            slugHits = new Dictionary<Health, int>();
            left = Mathf.Max(1, bullets);
            endTime = Time.time + channelDuration;
            nextShot = Time.time;
            FireLine(VolleyMuzzle, SlugHeight, range, out Vector3 from, out Vector3 dir, out float reach);
            from.y = transform.position.y + 0.08f;
            Anathema.Abilities.Vael.VaelFx.Arc(from, dir, Spread * 0.5f, reach,
                channelDuration, new Color(VarkeshKit.Brass.r, VarkeshKit.Brass.g, VarkeshKit.Brass.b, 0.35f));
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
            // Each breath attack has its own cooldown. Set before the press is read, and only while ready, so a breath attack changed between
            // rounds never rescales a cooldown already running.
            if (CooldownRemaining <= 0f && cooldown > 0f)
                CooldownScale = (Gun == VarkeshBreath.InfernalBreath ? breathCooldown : Gun == VarkeshBreath.FurnaceGlob ? globCooldown : cooldown) / cooldown;
            base.Update();
            if (!Firing) return;
            if (firing == VarkeshBreath.InfernalBreath)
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
            FireLine(VolleyMuzzle, SlugHeight, range, out Vector3 origin, out Vector3 dir, out float reach);
            dir = Quaternion.AngleAxis(Random.Range(-Spread, Spread) * 0.5f, Vector3.up) * dir;

            if (slugMaterial == null) slugMaterial = VisualUtil.UnlitMaterial(VarkeshKit.Brass);
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "Cinder Shot";
            Destroy(go.GetComponent<Collider>());
            go.transform.position = origin;
            go.transform.localScale = Vector3.one * (projectileRadius * 1.1f);
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = slugMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            TrailRenderer trail = go.AddComponent<TrailRenderer>();
            trail.time = 0.1f;
            if (mouth != null) trail.AddPosition(mouth.position);
            trail.startWidth = projectileRadius;
            trail.endWidth = 0f;
            trail.sharedMaterial = slugMaterial;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            if (left % 2 == 0) Sfx.PlayAt(Sfx.MagicAttack2, transform.position, 0.22f, 1.15f, 1.35f, 0.25f);
            go.AddComponent<Projectile>().Init(gameObject, Health.Team, damage, projectileSpeed, reach, projectileRadius, dir, SlugLanded(slugHits));
        }

        Vector3 Muzzle(Vector3 offset, Vector3 aim) => transform.position + Quaternion.LookRotation(aim) * offset;

        // The straight line a shot flies: from the barrels to what he is aiming at, which is the first enemy on his aim or
        // else the cursor. The breath attack hangs well out to his left, so shots parallel to his aim would pass beside the target.
        void FireLine(Vector3 muzzle, float height, float distance, out Vector3 origin, out Vector3 dir, out float reach)
        {
            Vector3 aim = VarkeshKit.FlatAim(Aim.AimDirection, transform);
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
                // An enemy he can't see gets no help from the breath attack, and isn't given away by it.
                if (h.IsDead || h.Team == Health.Team || FogOfWar.HiddenFrom(h.gameObject, Health.Team)) continue;
                target = Mathf.Max(0.5f, Vector3.Dot(h.transform.position - transform.position, aim));
                // Up close the enemy is beside the barrels, not in front of them: fire from further back along the breath attack.
                muzzle.z = Mathf.Clamp(target - 1.2f, 0.2f, muzzle.z);
                break;
            }

            muzzle.y = height;
            origin = Muzzle(muzzle, aim);
            // The breath attack can poke through a wall he stands against; its shots can't.
            Vector3 arm = origin - body;
            float clear = arm.magnitude;
            foreach (RaycastHit hit in Physics.RaycastAll(body, arm.normalized, arm.magnitude, ~0, QueryTriggerInteraction.Ignore))
                if (hit.collider.GetComponentInParent<Health>() == null) clear = Mathf.Min(clear, Mathf.Max(0f, hit.distance - 0.35f));
            origin = body + arm.normalized * clear;

            dir = (body + aim * target - origin).normalized;
            reach = (body + aim * distance - origin).magnitude;
        }

        // Counts the hits of one use, however late its last embers land.
        System.Action<Health> SlugLanded(Dictionary<Health, int> hits) => target =>
        {
            if (energy != null) energy.Gain(energyPerHit);
            HitMarkerSound.Play(0.2f);
            hits.TryGetValue(target, out int n);
            hits[target] = ++n;
            // Searing Bind: most of one burst into one enemy slows them, once.
            if (n == VarkeshUpgrade.SearingBindHits && Talent(VarkeshUpgrade.SearingBind))
                Slowed.Apply(target.gameObject, VarkeshUpgrade.SearingBindSeconds, VarkeshUpgrade.SearingBindSlow);
        };

        void StartFlames()
        {
            StopFlames();
            endTime = Time.time + breathDuration;
            nextFlame = Time.time;
            exposure.Clear();
            if (jet == null) BuildJet();
            jet.SetActive(true);
            roar = Sfx.Loop(Sfx.Flamethrower, jet.transform, 0.2f, 0.85f, 0.1f);
        }

        void StopFlames()
        {
            Sfx.Stop(roar, 0.3f);
            roar = null;
            if (jet != null) jet.SetActive(false);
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

            Vector3 aim = VarkeshKit.FlatAim(Aim.AimDirection, transform);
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
            foreach (Collider c in Physics.OverlapSphere(origin + Vector3.up, breathRange, ~0, QueryTriggerInteraction.Ignore))
            {
                Health target = c.GetComponentInParent<Health>();
                if (target == null || target.Team == Health.Team || target.IsDead || scorched.Contains(target)) continue;
                Vector3 to = c.ClosestPoint(origin) - origin;
                to.y = 0f;
                if (to.magnitude > breathRange) continue;
                if (to.sqrMagnitude > 0.0001f && Vector3.Angle(aim, to) > breathArcDegrees * 0.5f) continue;
                scorched.Add(target);

                exposure.TryGetValue(target, out float before);
                float now = before + FlameTick;
                exposure[target] = now;

                Hit flame = Hit.Direct(breathDamage * FlameTick / breathDuration).AsAoe().AsDot();
                if (before < breathExposure - 0.001f && now >= breathExposure - 0.001f)
                {
                    float seconds = Talent(VarkeshUpgrade.LingeringHeat) ? VarkeshUpgrade.LingeringHeatSeconds : breathBurnSeconds;
                    flame = flame.WithBurn(breathBurnPerSecond, seconds);
                    if (Talent(VarkeshUpgrade.ScorchedFlesh)) flame = flame.With(HitRider.HealCut(VarkeshUpgrade.ScorchedFleshHealCut, seconds));
                }
                target.Strike(flame, gameObject, landed =>
                {
                    if (landed && energy != null) energy.Gain(breathEnergyPerTick);
                });
            }
        }

        void FireFurnaceGlob()
        {
            armUpUntil = Time.time + FurnaceGlobRecoil;
            FireLine(TubeMuzzle, FurnaceGlobHeight, globRange, out Vector3 origin, out Vector3 dir, out float reach);
            bool busta = Talent(VarkeshUpgrade.ScaleBreaker), close = Talent(VarkeshUpgrade.PointBlank);
            var settings = new FurnaceGlob.Settings
            {
                Damage = globDamage,
                Radius = globRadius,
                Range = reach,
                Speed = globSpeed * (Talent(VarkeshUpgrade.Flashpoint) ? VarkeshUpgrade.FlashpointScale : 1f),
                ShieldBreak = busta ? VarkeshUpgrade.ScaleBreakerShieldScale : globShieldBreak,
                Pierce = busta ? VarkeshUpgrade.ScaleBreakerPierce : 0f,
                CloseRange = close ? VarkeshUpgrade.PointBlankRange : 0f,
                CloseDamage = close ? VarkeshUpgrade.PointBlankDamage : 0f
            };
            FurnaceGlob.Fire(gameObject, Health.Team, origin, dir, settings, !IsReplica, () =>
            {
                if (energy != null) energy.Gain(globEnergyPerHit);
                HitMarkerSound.Play();
            }, mouth);
            Sfx.PlayAt(Sfx.MagicAttack3, transform.position, 0.4f, 0.65f, 0.75f, 0.6f);
        }

        // The supplied flame atlas animates three crossed planes. One mesh and
        // material are reused per caster. Only Scorch determines who gets hit.
        void BuildJet()
        {
            jet = new GameObject("Infernal Breath");
            jet.transform.SetParent(transform, false);
            var points = new Vector3[12];
            var uv = new Vector2[12];
            var layers = new Vector2[12];
            var indices = new int[18];
            int[] order = { 0, 1, 2, 1, 3, 2 };
            for (int i = 0; i < 3; i++)
            {
                for (int j = 0; j < 4; j++)
                {
                    int k = i * 4 + j;
                    float u = j % 2, h = j / 2;
                    points[k] = new Vector3(0f, 2f * h - 1f, u);
                    uv[k] = new Vector2(u, h);
                    layers[k] = new Vector2(i, 0f);
                }
                for (int j = 0; j < 6; j++) indices[6 * i + j] = i * 4 + order[j];
            }
            fireMesh = new Mesh { vertices = points, uv = uv, uv2 = layers, triangles = indices };
            fireMesh.bounds = new Bounds(Vector3.forward * 0.5f, new Vector3(2f, 2f, 1f));
            jet.AddComponent<MeshFilter>().sharedMesh = fireMesh;
            fireMaterial = new Material(Resources.Load<Shader>("Varkesh/HellfireLayers"));
            fireMaterial.mainTexture = Resources.Load<Texture2D>("Varkesh/Hellfire");
            var renderer = jet.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = fireMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        void LateUpdate()
        {
            if (IsWindingUp)
            {
                ArenaIdle.Sample(model, "Blast", 14f / 32f * WindupProgress);
                return;
            }
            if (!Firing)
            {
                if (Time.time < armUpUntil)
                    ArenaIdle.Sample(model, "Blast", Mathf.Lerp(14f / 32f, 1f, 1f - (armUpUntil - Time.time) / FurnaceGlobRecoil));
                return;
            }
            if (firing != VarkeshBreath.InfernalBreath)
            {
                ArenaIdle.Sample(model, "Volley", 1f - (endTime - Time.time) / Mathf.Max(0.01f, channelDuration));
                return;
            }
            float progress = Mathf.Clamp01(1f - (endTime - Time.time) / Mathf.Max(0.01f, breathDuration));
            ArenaIdle.Sample(model, "Breath", progress);
            if (jet == null) return;
            Vector3 aim = VarkeshKit.FlatAim(Aim.AimDirection, transform);
            Vector3 nozzle = mouth != null ? mouth.position : Muzzle(TubeMuzzle, aim);
            Vector3 reach = transform.position + Vector3.up * 1.1f + aim * breathRange - nozzle;
            float radius = breathRange * Mathf.Tan(breathArcDegrees * 0.5f * Mathf.Deg2Rad);
            jet.transform.SetPositionAndRotation(nozzle, Quaternion.LookRotation(reach));
            jet.transform.localScale = new Vector3(radius, radius, reach.magnitude);
            fireMaterial.SetFloat("_Frame", progress * 60f);
        }
    }
}
