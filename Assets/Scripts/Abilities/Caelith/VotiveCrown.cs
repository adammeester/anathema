using Anathema.Combat;
using UnityEngine;

namespace Anathema.Abilities.Caelith
{
    // F, ultimate (costs a full energy bar): Votive Crown. A rooted gather while his own wings spread and blaze gold,
    // then a leap to the cursor (clamped to range, over walls) that crashes down in a wide ring: teammates inside are
    // healed, enemies take damage and are pushed back. For `ascendDuration` afterwards every Tithe swing is an
    // Harvest Arc (on a slower cadence) without spending the stone. Stuns, silence, panic and knockback during
    // the gather interrupt it; C cancels and refunds.
    //
    // The authored rim follows the existing feather skeleton on each loadout.
    public class VotiveCrown : Ability
    {
        [SerializeField] float energyCost = 100f;
        [SerializeField] float windup = 0.6f;
        [SerializeField] float range = 9f;
        [SerializeField] float flightDuration = 0.5f;
        [SerializeField] float apexHeight = 3f;
        [SerializeField] float radius = 6f;
        [SerializeField] float allyHeal = 30f;
        [SerializeField] float damage = 20f;
        [SerializeField] float knockbackDistance = 2f;
        [SerializeField] float knockbackDuration = 0.3f;
        [SerializeField] float ascendDuration = 5f;

        [Header("Blazing wings")]
        [SerializeField] float wingSpread = 28f;      // degrees each wing lifts while blazing
        [SerializeField] float wingBeat = 8f;         // degrees of the slow beat (three times that in flight)
        [SerializeField] float motesPerSecond = 14f;

        static readonly Color WingTipBlaze = new Color(1f, 0.93f, 0.62f, 1f);
        LimbPose wingPose;
        Transform wingL, wingR;
        float sideL, sideR;                   // +1 for a wing on his right, -1 on his left (what lifts it)
        bool wingsPosed;
        Material moteMaterial;
        float blaze;                          // 0..1, eased toward the target each frame
        Light wingLight;
        float moteDebt;

        Energy energy;
        Transform model;
        float liftApplied; // height this flight has added to the model; changed by difference so other offsets on it survive
        bool gathering;
        bool flying;
        Vector3 direction;
        float speed, flightStart, flightEnd;
        float ascendEnd = float.NegativeInfinity;
        GameObject telegraph;

        const float RadianceFadeOut = 0.6f;
        CaelithUltimateHalo halo;
        float flareAt = float.NegativeInfinity;

        public bool Ascended => Time.time < ascendEnd && !Health.IsDead;

        public override string DisplayName => "Votive Crown";
        public override string KeyLabel => "F";
        public override float MovementRange => range;
        public override bool CarriesCharacter => flying;   // the flight carries the character over walls itself
        public override bool EscapesCasket => false; // an ultimate, not a dedicated movement ability
        public override bool RootsMovement => gathering;
        public override bool Available => energy != null && energy.Current >= energyCost && !Silenced.IsSilenced(gameObject) && !Panicked.IsPanicked(gameObject);

        protected override float WindupDuration => windup;
        protected override Color WindupColor => CaelithKit.Gold;

        void Reset()
        {
            cooldown = 0.5f;
        }

        protected override void Awake()
        {
            base.Awake();
            energy = GetComponent<Energy>();
            model = transform.Find("Model");
            if (model == null) return;
            halo = gameObject.AddComponent<CaelithUltimateHalo>();
            wingPose = new LimbPose(model, "Wing_L", "Wing_R");
            wingL = wingPose.Get("Wing_L");
            wingR = wingPose.Get("Wing_R");
            sideL = SideOf(wingL);
            sideR = SideOf(wingR);

            var lightGo = new GameObject("Wing Light");
            lightGo.transform.SetParent(transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 2.2f, -0.9f);
            wingLight = lightGo.AddComponent<Light>();
            wingLight.type = LightType.Point;
            wingLight.color = new Color(1f, 0.78f, 0.35f);
            wingLight.range = 6f;
            wingLight.shadows = LightShadows.None;
            wingLight.enabled = false;
        }

        float SideOf(Transform bone)
        {
            if (bone == null) return 0f;
            return Vector3.Dot(bone.position - transform.position, transform.right) >= 0f ? 1f : -1f;
        }

        // Every frame: ease the blaze toward on/off, then colour, spread and beat the wings, light them and shed motes.
        void UpdateWings()
        {
            bool on = !Health.IsDead && (gathering || flying || Ascended);
            float target = on ? 1f : 0f;
            if (on && Ascended && !flying) target = Mathf.Clamp01((ascendEnd - Time.time) / RadianceFadeOut);
            // Casting and replay catch-up use the same phase that decides the launch.
            blaze = gathering && on ? Mathf.SmoothStep(0f, 1f, WindupProgress) : target;
            if (wingPose != null)
            {
                wingL = wingPose.Get("Wing_L");
                wingR = wingPose.Get("Wing_R");
            }
            if (wingLight != null)
            {
                wingLight.enabled = blaze > 0.01f;
                wingLight.intensity = blaze * (2.2f + 0.4f * Mathf.Sin(Time.time * 6f));
            }

            if (blaze > 0.01f && wingL != null) ShedMotes();
        }

        void LateUpdate()
        {
            if (halo != null) halo.Draw(blaze, 0.32f * Mathf.Clamp01(1f - (Time.time - flareAt) / 0.4f));
            PoseWings();
        }

        // Lift and beat. Runs after the walk cycle; the sword's pose only touches the spine and arms, so the wings keep
        // their own rotation on top of whatever the spine does.
        void PoseWings()
        {
            if (wingPose == null || wingL == null) return;
            if (blaze <= 0.001f)
            {
                if (wingsPosed) wingPose.Reset();
                wingsPosed = false;
                return;
            }
            float beat = Mathf.Sin(Time.time * (flying ? 14f : 4f)) * (flying ? wingBeat * 3f : wingBeat);
            float lift = (wingSpread + beat) * blaze;
            wingPose.Reset();
            wingPose.Rotate("Wing_L", transform.forward, sideL * lift);
            wingPose.Rotate("Wing_R", transform.forward, sideR * lift);
            wingsPosed = true;
        }

        // Golden motes drifting off the wings and falling away.
        void ShedMotes()
        {
            moteDebt += motesPerSecond * blaze * Time.deltaTime;
            if (moteMaterial == null) moteMaterial = VisualUtil.UnlitMaterial(WingTipBlaze, 3001);
            while (moteDebt >= 1f)
            {
                moteDebt -= 1f;
                Transform bone = Random.value < 0.5f ? wingL : wingR;
                if (bone == null) continue;
                float side = bone == wingL ? sideL : sideR;
                Vector3 spot = bone.position + transform.right * (side * Random.Range(0.1f, 0.9f))
                               + Vector3.up * Random.Range(-0.3f, 0.8f) - transform.forward * Random.Range(0.05f, 0.3f);
                WingMote.Spawn(spot, moteMaterial);
            }
        }

        // A small golden speck that drifts down and out, shrinking away. Every machine.
        sealed class WingMote : MonoBehaviour
        {
            Vector3 velocity;
            float born, life, size;

            public static void Spawn(Vector3 at, Material material)
            {
                GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                go.name = "Wing Mote";
                Destroy(go.GetComponent<Collider>());
                var r = go.GetComponent<Renderer>();
                r.sharedMaterial = material;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                go.transform.position = at;
                var m = go.AddComponent<WingMote>();
                m.size = Random.Range(0.05f, 0.1f);
                m.life = Random.Range(0.6f, 1.1f);
                m.born = Time.time;
                m.velocity = new Vector3(Random.Range(-0.4f, 0.4f), Random.Range(-0.9f, -0.3f), Random.Range(-0.4f, 0.4f));
                go.transform.localScale = Vector3.one * m.size;
            }

            void Update()
            {
                float t = (Time.time - born) / life;
                if (t >= 1f)
                {
                    Destroy(gameObject);
                    return;
                }
                transform.position += velocity * Time.deltaTime;
                transform.localScale = Vector3.one * (size * (1f - t));
            }
        }

        void OnDestroy()
        {
            if (moteMaterial != null) Destroy(moteMaterial);
            if (telegraph != null) Destroy(telegraph);
        }


        protected override bool IsTriggered() => Input.GetKeyDown(KeyCode.F) && energy != null && energy.Current >= energyCost;

        protected override void OnWindupStart()
        {
            gathering = true;
            if (!IsReplica && energy != null) energy.TrySpend(energyCost);
            Sfx.PlayAt(Sfx.MagicAttack3, transform.position, 0.4f, 0.7f, 0.8f, windup + 0.2f);
        }

        protected override void OnWindupCancel()
        {
            gathering = false;
            if (!IsReplica && energy != null) energy.Restore(energyCost);
        }

        protected override void Activate()
        {
            gathering = false;
            Vector3 origin = transform.position;
            Vector3 aim = IsReplica && Health.Net != null ? Health.Net.ReplicaAimPoint : Aim.AimPoint;
            Vector3 to = CaelithKit.Flat(aim - origin);
            if (to.sqrMagnitude < 0.01f) to = transform.forward;
            direction = to.normalized;
            float distance = LandingSpot.Clear(transform, origin, direction, Mathf.Min(to.magnitude, range));
            speed = distance / flightDuration;
            flightStart = Time.time;
            flightEnd = flightStart + flightDuration;
            flying = true;
            SetAirborne(true);   // untouchable in the air

            if (telegraph != null) Destroy(telegraph);
            telegraph = Torvald.TorvaldKit.GroundCircle(origin + direction * distance, radius, flightDuration, CaelithKit.Gold);
        }

        protected override void Cancel()
        {
            gathering = false;
            if (flying)
            {
                flying = false;
                SetAirborne(false);
                SetLift(0f);
                if (telegraph != null) Destroy(telegraph);
            }
        }

        protected override void Update()
        {
            base.Update();

            if (flying)
            {
                if (!IsReplica)
                {
                    transform.position += direction * (speed * Time.deltaTime);
                    Physics.SyncTransforms();
                }
                float t = Mathf.Clamp01((Time.time - flightStart) / flightDuration);
                SetLift(apexHeight * 4f * t * (1f - t));
                if (Time.time >= flightEnd) Crash();
            }

            UpdateWings();
        }

        void SetLift(float height)
        {
            if (model != null) model.localPosition += Vector3.up * (height - liftApplied);
            liftApplied = height;
        }

        void Crash()
        {
            flying = false;
            SetAirborne(false);
            SetLift(0f);
            if (telegraph != null) Destroy(telegraph);
            if (Health.IsDead) return;

            ascendEnd = Time.time + (GuardUpgrade.Has(gameObject, GuardUpgrade.SeraphicAscension) ? GuardUpgrade.SeraphicSeconds : ascendDuration);
            flareAt = Time.time;
            Vector3 here = transform.position;
            Vael.VaelFx.Ring(here + Vector3.up * 0.1f, 0.5f, radius, 0.45f, CaelithKit.Gold, 0.3f);
            Vael.VaelFx.Ring(here + Vector3.up * 0.15f, 0.3f, radius * 0.7f, 0.35f, CaelithKit.BrightBlood, 0.2f);
            Ilyra.IlyraFx.Burst(here, 2f, CaelithKit.Gold, 0.5f, 1.6f);
            Sfx.PlayAt(Sfx.SlamExplosion, transform.position, 0.55f, 0.8f, 0.9f, 0.9f);
            if (IsReplica)
            {
                foreach (Health ally in CaelithKit.AlliesNear(Health, here, radius, includeSelf: false).ToArray())
                    CaelithKit.BloodStream(here, ally.transform);
                return;
            }

            CameraRig.TopDownCamera.Shake(0.25f, 0.35f);
            bool marked = false;
            foreach (Health enemy in Neth.NethKit.EnemiesInCone(Health, here, transform.forward, radius, 360f).ToArray())
            {
                Vector3 push = CaelithKit.Flat(enemy.transform.position - here);
                if (push.sqrMagnitude < 0.0001f) push = direction;
                Hit hit = Hit.Direct(damage).AsAoe().WithKnockback(push.normalized, knockbackDistance, knockbackDuration);
                enemy.Strike(hit, gameObject, landed =>
                {
                    if (!landed || marked) return;
                    marked = true;
                    HitMarkerSound.Play();
                });
            }
            foreach (Health ally in CaelithKit.AlliesNear(Health, here, radius).ToArray())
            {
                CaelithKit.Heal(gameObject, ally, allyHeal);
                if (ally != Health) CaelithKit.BloodStream(here, ally.transform);
            }
            Anathema.Arena.DestructibleFloor.Slam(gameObject, here, here, 2.5f);
        }
    }
}
