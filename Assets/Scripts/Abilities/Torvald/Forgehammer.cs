using Anathema.Abilities.Vesper;
using Anathema.Combat;
using UnityEngine;

namespace Anathema.Abilities.Torvald
{
    // LMB (click or hold): Torvald's weapon. Both weapons live here so the HUD slot, cues and prefab never change.
    //
    // Forgehammer (default): a slow, heavy swing in a wide frontal arc. Every third swing in a row that connects also
    // shoves what it hits.
    // Furnace Bombard (weapon talent): lobs a shell to the cursor, clamped between a minimum and maximum
    // range. A ring marks the landing spot and fills during the flight; it bursts for area damage on every enemy inside.
    // The shell arcs over characters and cover.
    //
    // Iron Resolve: with a full Iron Resolve bar the next attack is empowered and spends every stack. The hammer's Anvil Crash hits harder
    // and stuns; the bombard's Cinder Shell bursts wider and slows. Online, "empowered" travels as the cue's EX flag, so
    // every copy spends its Iron Resolve with the same swing.
    [DefaultExecutionOrder(50)] // after ProceduralWalk, which also writes the spine and arms every LateUpdate
    public class Forgehammer : Ability
    {
        [Header("Forgehammer")]
        [SerializeField] float damage = 16f;
        [SerializeField] float range = 2.6f;
        [SerializeField] float arcDegrees = 110f;
        [SerializeField] float windupDuration = 0.3f;
        [SerializeField] float swingDuration = 0.15f;
        [SerializeField] float recoverDuration = 0.3f;
        [SerializeField] float comboWindow = 2.5f;          // a swing later than this after the last starts the count over
        [SerializeField] float shoveDistance = 1.5f;        // every third connecting swing
        [SerializeField] float shoveDuration = 0.2f;
        [SerializeField] float slamDamageScale = 1.6f;      // Anvil Crash (full Iron Resolve)
        [SerializeField] float slamStun = 0.75f;
        [SerializeField] float energyPerHit = 8f;

        [Header("Furnace Bombard")]
        [SerializeField] float gauntletCooldown = 1.1f;
        [SerializeField] float gauntletWindup = 0.12f;
        [SerializeField] float minRange = 4f;
        [SerializeField] float maxRange = 11f;
        [SerializeField] float flightTime = 0.6f;
        [SerializeField] float blastRadius = 2.2f;
        [SerializeField] float grenadeDamage = 13f;
        [SerializeField] float cinderRadius = 3.2f;           // Cinder Shell (full Iron Resolve)
        [SerializeField] float cinderSlow = 0.4f;
        [SerializeField] float cinderSlowDuration = 1.5f;
        [SerializeField] float grenadeEnergyPerHit = 8f;

        [Header("Pose")]
        [SerializeField] float spineTwist = 30f;
        [SerializeField] float armRaise = 95f;

        static readonly string[] BoneNames = { "Spine", "UpperArm_R", "Forearm_R" };

        Energy energy;
        IronResolve grit;
        LimbPose pose;
        bool posed;
        bool active;
        bool empowered;
        bool firingGauntlet;
        float strikeAt, swingEnd, recoverEnd, curWindup, curRecover;
        Vector3 target;
        int connectStreak;
        float lastConnect = float.NegativeInfinity;
        // Haymaker: a passive charge on a cooldown. While it is ready the hammer glows, and the next hammer swing that
        // connects is a Haymaker and starts the cooldown. Replicas learn "ready" from the published primed flag.
        float haymakerReadyAt;
        bool replicaPrimed;
        MaulGlowEffect glow;

        bool Gauntlet => TorvaldUpgrade.HasGauntlet(gameObject);
        bool HaymakerReady => !Gauntlet && TorvaldUpgrade.Has(gameObject, TorvaldUpgrade.Haymaker) && Time.time >= haymakerReadyAt;
        // What the glow shows on this machine.
        internal bool HaymakerGlowing => Health != null && !Health.IsDead && (IsReplica ? replicaPrimed && !Gauntlet : HaymakerReady);

        // Short Fuse: grenades can land closer to him and burst sooner.
        bool ShortFuse => TorvaldUpgrade.Has(gameObject, TorvaldUpgrade.ShortFuse);
        float FlightTime => ShortFuse ? TorvaldUpgrade.ShortFuseFlightTime : flightTime;

        public override string DisplayName => Gauntlet ? "Furnace Shot" : "Forgehammer";
        public override string KeyLabel => "LMB";
        public override bool ShowsEmpowered => grit != null && grit.Full;
        public override bool ShowsPrimed => HaymakerReady;
        public override void ShowReplicaPrimed(bool on) => replicaPrimed = on;

        void Reset()
        {
            cooldown = 1f;
        }

        protected override void Awake()
        {
            base.Awake();
            energy = GetComponent<Energy>();
            grit = GetComponent<IronResolve>();
            pose = new LimbPose(transform.Find("Model"), BoneNames);
            // Built now, while the skeleton is still in its rest pose (it reads the hammer's direction from it).
            glow = MaulGlowEffect.Create(transform.Find("Model"), this);
        }

        void OnDestroy()
        {
            if (glow != null) Destroy(glow.gameObject);
        }

        protected override bool IsTriggered()
        {
            if (PrimaryFireBlocked || TorvaldKit.Busy(gameObject)) return false;
            if (TryGetComponent(out Stampede charge) && charge.IsCharging) return false;
            return Input.GetMouseButton(0);
        }

        protected override void Activate()
        {
            firingGauntlet = Gauntlet;
            // The owner decides whether this is the empowered attack; replicas are told through the cue's EX flag.
            if (!IsReplica) ExActivation = grit != null && grit.Full;
            empowered = ExActivation;
            if (empowered && grit != null) grit.Spend();

            float speed = AttackSpeed;
            curWindup = (firingGauntlet ? gauntletWindup : windupDuration) / speed;
            curRecover = recoverDuration / speed;
            strikeAt = BeginWindup(curWindup, Strike);
            swingEnd = strikeAt + swingDuration / speed;
            recoverEnd = swingEnd + curRecover;
            active = true;

            if (firingGauntlet)
            {
                target = LandingPoint();
                float radius = empowered ? cinderRadius : blastRadius;
                TorvaldKit.GroundCircle(target, radius, curWindup + FlightTime, empowered ? TorvaldKit.Hazard : TorvaldKit.Steel);
            }
        }

        // The cursor (the owner's aim from the cue on a replica), pulled in to the bombard's range band.
        Vector3 LandingPoint()
        {
            Vector3 here = transform.position;
            Vector3 aim = IsReplica && Health.Net != null ? Health.Net.ReplicaAimPoint : Aim.AimPoint;
            Vector3 to = aim - here;
            to.y = 0f;
            Vector3 dir = to.sqrMagnitude < 0.0001f ? transform.forward : to.normalized;
            float dist = Mathf.Clamp(to.magnitude, ShortFuse ? TorvaldUpgrade.ShortFuseMinRange : minRange, maxRange);
            return new Vector3(here.x + dir.x * dist, here.y, here.z + dir.z * dist);
        }

        protected override void Cancel()
        {
            if (!active) return;
            active = false;
            recoverEnd = Time.time + curRecover;
        }

        protected override void Update()
        {
            // The bombard fires at its own rate (only changed while ready, so the HUD's cooldown sweep stays consistent).
            if (CooldownRemaining <= 0f && cooldown > 0f) CooldownScale = Gauntlet ? gauntletCooldown / cooldown : 1f;
            base.Update();
        }

        // The end of the wind-up.
        void Strike()
        {
            if (firingGauntlet) Fire();
            else Swing();
        }

        void Swing()
        {
            Vector3 dir = TorvaldKit.FlatAim(Aim.AimDirection, transform);
            bool big = TorvaldUpgrade.Has(gameObject, TorvaldUpgrade.BigSwings);
            // Ground Pounder: Anvil Crash strikes the whole ring around him.
            bool pound = empowered && TorvaldUpgrade.Has(gameObject, TorvaldUpgrade.GroundPounder);
            float reach = pound ? TorvaldUpgrade.GroundPounderRadius : range + (big ? TorvaldUpgrade.BigSwingsRangeBonus : 0f);
            float arc = pound ? 360f : big ? TorvaldUpgrade.BigSwingsArc : arcDegrees;
            float stun = pound ? TorvaldUpgrade.GroundPounderStun : slamStun;

            if (Time.time - lastConnect > comboWindow) connectStreak = 0;
            // Haymaker: with the charge ready (the hammer glowing), this swing is the heavy blow. An Anvil Crash keeps the charge.
            bool haymaker = !empowered && !IsReplica && HaymakerReady;
            bool shove = haymaker || connectStreak == (big ? 1 : 2);
            bool heavyLook = empowered || (IsReplica ? HaymakerGlowing : haymaker);

            SlashEffect.Spawn(transform.position, dir, reach, Mathf.Min(arc, 359f), swingDuration * 2f, heavyLook ? TorvaldKit.Hazard : TorvaldKit.Power);
            MeleeSound.Swing(false, 0.45f, 0.7f, 0.8f, at: transform.position);

            int hits = 0;
            if (!IsReplica)
            {
                foreach (Health enemy in TorvaldKit.EnemiesInCone(Health, transform.position, dir, reach, arc).ToArray())
                {
                    float dealt = damage * (empowered ? slamDamageScale : haymaker ? TorvaldUpgrade.HaymakerDamageScale : 1f);
                    Hit hit = Hit.Direct(dealt).AsBasic();
                    if (empowered) hit = hit.WithStun(stun);
                    bool pinned = false;
                    float shoveSeconds = 0f, wallDistance = 0f;
                    Vector3 impact = Vector3.zero;
                    if (shove || empowered)
                    {
                        Vector3 push = enemy.transform.position - transform.position;
                        push.y = 0f;
                        Vector3 pushDir = push.sqrMagnitude > 0.0001f ? push.normalized : dir;
                        float distance = haymaker ? TorvaldUpgrade.HaymakerShove : shoveDistance;
                        shoveSeconds = shoveDuration * distance / Mathf.Max(0.01f, shoveDistance);
                        hit = hit.WithKnockback(pushDir, distance, shoveSeconds);
                        // Haymaker: knocked into terrain, they are stunned on impact.
                        if (haymaker) pinned = TorvaldKit.FindWall(enemy, pushDir, distance, out wallDistance, out impact);
                        if (pinned) wallDistance = Mathf.Clamp01(wallDistance / distance);
                    }
                    hits++;
                    float firedAt = Time.time;
                    Health target = enemy;
                    enemy.Strike(hit, gameObject, landed =>
                    {
                        if (!landed) return;
                        if (energy != null) energy.Gain(energyPerHit);
                        if (pinned) StartCoroutine(PinLater(target, Mathf.Max(0f, shoveSeconds * wallDistance - (Time.time - firedAt)), impact));
                    });
                }
                if (hits > 0)
                {
                    connectStreak = shove ? 0 : connectStreak + 1;
                    lastConnect = Time.time;
                    // The charge is spent only by a Haymaker that connects; a whiff keeps the hammer glowing.
                    if (haymaker) haymakerReadyAt = Time.time + TorvaldUpgrade.HaymakerCooldown;
                }
                else connectStreak = 0;
                // Anvil Crash hits the ground hard enough to send a Hoarfrost casket across the ice.
                if (empowered) Anathema.Arena.CasketField.Cone(gameObject, transform.position, dir, reach, arc);
            }

            if (hits > 0 || IsReplica)
            {
                Sfx.PlayAt(Sfx.HammerSmash, transform.position, empowered ? 0.6f : 0.4f, empowered ? 0.75f : 0.95f, empowered ? 0.85f : 1.1f, 0.6f);
                if (hits > 0) MeleeSound.Impact(hits, at: transform.position);
            }
            if (pound)
            {
                Anathema.Abilities.Vael.VaelFx.Ring(transform.position + Vector3.up * 0.1f, 0.4f, reach, 0.35f, TorvaldKit.Hazard, 0.3f);
                Sfx.PlayAt(Sfx.SlamExplosion, transform.position, 0.55f, 0.7f, 0.8f, 0.7f);
            }
            else if (empowered) Anathema.Abilities.Vael.VaelFx.Ring(transform.position + dir * reach * 0.6f, 0.3f, 1.8f, 0.3f, TorvaldKit.Hazard, 0.2f);
        }

        // Haymaker: a target knocked into terrain is stunned when it gets there.
        System.Collections.IEnumerator PinLater(Health target, float delay, Vector3 impact)
        {
            if (delay > 0f) yield return new WaitForSeconds(delay);
            if (target == null || target.IsDead) yield break;
            Stunned.Apply(target.gameObject, TorvaldUpgrade.HaymakerPinStun);
            Anathema.Abilities.Vael.VaelFx.Ring(new Vector3(impact.x, target.transform.position.y, impact.z), 0.2f, 1.4f, 0.3f, TorvaldKit.Hazard, 0.25f);
            Sfx.PlayAt(Sfx.SlamExplosion, transform.position, 0.45f, 0.8f, 0.9f, 0.5f);
        }

        void Fire()
        {
            Transform socket = Anathema.Player.ArenaRig.Find(transform.Find("Model"), "Muzzle");
            Vector3 muzzle = socket != null ? socket.position : transform.position + Vector3.up * 1.3f - transform.right * 0.9f + transform.forward * 0.9f;
            bool cinder = empowered;
            float radius = cinder ? cinderRadius : blastRadius;
            bool owner = !IsReplica;
            Sfx.PlayAt(Sfx.GhostlightShot, transform.position, 0.4f, 0.55f, 0.65f, 0.4f);
            GrenadeShell.Launch(muzzle, target, FlightTime, cinder, () => Burst(target, radius, cinder, owner));
        }

        void Burst(Vector3 centre, float radius, bool cinder, bool owner)
        {
            Explode(centre, radius, cinder, owner, false);
            // Cluster Shell: a Cinder Shell goes off a second time on the same spot.
            if (cinder && this != null && TorvaldUpgrade.Has(gameObject, TorvaldUpgrade.ClusterShell))
                StartCoroutine(ClusterBurst(centre, radius, owner));
        }

        System.Collections.IEnumerator ClusterBurst(Vector3 centre, float radius, bool owner)
        {
            yield return new WaitForSeconds(TorvaldUpgrade.ClusterDelay);
            Explode(centre, radius, true, owner, true);
        }

        // `cluster`: the second explosion, which only does its own damage (no slow, no energy).
        void Explode(Vector3 centre, float radius, bool cinder, bool owner, bool cluster)
        {
            if (this == null) return;
            Anathema.Abilities.Vael.VaelFx.Ring(centre + Vector3.up * 0.1f, 0.2f, radius, 0.3f, cinder ? TorvaldKit.Hazard : new Color(1f, 0.55f, 0.2f, 0.9f), 0.25f);
            Sfx.PlayAt(Sfx.SlamExplosion, transform.position, cinder ? 0.55f : 0.4f, cinder ? 0.8f : 1f, cinder ? 0.9f : 1.15f, 0.8f);
            if (!owner || Health == null) return;

            bool marked = false;
            var struck = new System.Collections.Generic.List<Health>();
            foreach (Collider col in Physics.OverlapSphere(centre + Vector3.up, radius + 1f, ~0, QueryTriggerInteraction.Ignore))
            {
                Health enemy = col.GetComponentInParent<Health>();
                if (enemy == null || enemy.Team == Health.Team || enemy.IsDead || struck.Contains(enemy)) continue;
                Vector3 to = col.ClosestPoint(centre) - centre;
                to.y = 0f;
                if (to.magnitude > radius) continue;
                struck.Add(enemy);

                Hit blast = Hit.Direct(cluster ? TorvaldUpgrade.ClusterDamage : grenadeDamage).AsBasic().AsAoe();
                if (cinder && !cluster)
                    blast = blast.WithSlow(TorvaldUpgrade.Has(gameObject, TorvaldUpgrade.Suppression) ? TorvaldUpgrade.SuppressionSlowSeconds : cinderSlowDuration, cinderSlow);
                enemy.Strike(blast, gameObject, landed =>
                {
                    if (!landed) return;
                    if (energy != null && !cluster) energy.Gain(grenadeEnergyPerHit);
                    if (marked) return;
                    marked = true;
                    HitMarkerSound.Play();
                });
            }
        }

        void LateUpdate()
        {
            float now = Time.time;
            float twist, arm;

            if (firingGauntlet)
            {
                // A short recoil: the bombard arm lifts to aim, kicks, and settles.
                if (active && now < strikeAt) arm = Mathf.Lerp(0f, -50f, 1f - (strikeAt - now) / Mathf.Max(0.01f, curWindup));
                else if (now < recoverEnd)
                {
                    active = false;
                    arm = Mathf.Lerp(-65f, 0f, Mathf.Clamp01(1f - (recoverEnd - now) / Mathf.Max(0.01f, recoverEnd - strikeAt)));
                }
                else
                {
                    EndPose();
                    return;
                }
                posed = true;
                pose.Reset();
                pose.Rotate("UpperArm_R", transform.right, arm);
                return;
            }

            if (active && now < strikeAt)
            {
                float t = Mathf.SmoothStep(0f, 1f, 1f - (strikeAt - now) / Mathf.Max(0.01f, curWindup));
                twist = Mathf.Lerp(0f, spineTwist, t);
                arm = Mathf.Lerp(0f, -armRaise, t);
            }
            else if (active && now < swingEnd)
            {
                float t = 1f - (swingEnd - now) / Mathf.Max(0.01f, swingEnd - strikeAt);
                twist = Mathf.Lerp(spineTwist, -spineTwist, t);
                arm = Mathf.Lerp(-armRaise, 20f, t);
            }
            else if (now < recoverEnd)
            {
                active = false;
                float t = Mathf.SmoothStep(0f, 1f, 1f - (recoverEnd - now) / Mathf.Max(0.01f, curRecover));
                twist = Mathf.Lerp(-spineTwist, 0f, t);
                arm = Mathf.Lerp(20f, 0f, t);
            }
            else
            {
                EndPose();
                return;
            }

            posed = true;
            pose.Reset();
            pose.Rotate("Spine", Vector3.up, twist);
            pose.Rotate("UpperArm_R", transform.right, arm);
        }

        void EndPose()
        {
            active = false;
            if (!posed) return;
            pose.Reset();
            posed = false;
        }
    }

    // A shell in flight: a small shell on a high arc from the muzzle to the landing point, then `onLand`. Purely
    // visual (it passes over characters and cover); the burst is resolved by the callback.
    public class GrenadeShell : MonoBehaviour
    {
        const float ApexHeight = 3f;

        Vector3 from, to;
        float start, duration;
        System.Action onLand;
        Material material;

        public static void Launch(Vector3 from, Vector3 to, float duration, bool cinder, System.Action onLand, Color? tint = null)
        {
            GameObject shell = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            shell.name = cinder ? "Cinder Shell" : "Frag Grenade";
            Destroy(shell.GetComponent<Collider>());
            shell.transform.localScale = Vector3.one * (cinder ? 0.38f : 0.28f);
            var g = shell.AddComponent<GrenadeShell>();
            g.from = from;
            g.to = to + Vector3.up * 0.15f;
            g.start = Time.time;
            g.duration = Mathf.Max(0.05f, duration);
            g.onLand = onLand;
            g.material = VisualUtil.UnlitMaterial(tint ?? (cinder ? TorvaldKit.Hazard : new Color(0.9f, 0.42f, 0.1f, 1f)));
            var r = shell.GetComponent<Renderer>();
            r.sharedMaterial = g.material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            shell.transform.position = from;
        }

        void Update()
        {
            float t = Mathf.Clamp01((Time.time - start) / duration);
            Vector3 p = Vector3.Lerp(from, to, t);
            p.y += ApexHeight * 4f * t * (1f - t);
            transform.position = p;
            transform.Rotate(720f * Time.deltaTime, 0f, 0f, Space.Self);
            if (t < 1f) return;
            onLand?.Invoke();
            Destroy(gameObject);
        }

        void OnDestroy()
        {
            if (material != null) Destroy(material);
        }
    }
}
