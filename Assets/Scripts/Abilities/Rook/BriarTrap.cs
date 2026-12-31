using System.Collections.Generic;
using Anathema.Combat;
using UnityEngine;

namespace Anathema.Abilities.Rook
{
    // Rook plants a hidden jaw trap. The first enemy to cross it trips a blast of ghostlight.
    // Two snares can coexist. A third replaces the oldest, and overlapping snares replace each other.
    // Online: every machine plants its own copy from the cue (enemies' copies stay invisible). The owner's copy
    // decides when it is tripped, deals the damage and stun, and sends a second cue (the EX flag) so the other
    // machines set off their copies too.
    public class BriarTrap : Ability
    {
        [SerializeField] float range = 6f;
        [SerializeField] float plantWindup = 0.35f;
        [SerializeField] float armTime = 1f;
        [SerializeField] float lifetime = 25f;
        [SerializeField] float triggerRadius = 1.1f;
        [SerializeField] float blastRadius = 2.2f;
        [SerializeField] float damage = 20f;
        [SerializeField] float stunDuration = 1.25f;
        [SerializeField] float energyPerHit = 10f;
        [SerializeField] int maxSnares = 2;
        [SerializeField] float minSpacing = 3f;   // a snare planted closer than this to another replaces it

        public static readonly Color Core = new Color(1f, 0.41f, 0.08f, 1f);

        Energy energy;
        // Oldest first. Every machine plants and replaces in the same order from the same cues, so the lists agree.
        readonly List<Snare> active = new List<Snare>();

        public override string DisplayName => "Briar Trap";
        public override string KeyLabel => "R";

        // The detonation cue on a replica fires at once; only planting winds up.
        protected override float WindupDuration => IsReplica && ExActivation ? 0f : plantWindup;
        protected override Color WindupColor => Core;

        // Trapper plants it further away; Fast Arming readies it sooner.
        float PlantRange => RangerUpgrade.Has(gameObject, RangerUpgrade.Trapper) ? RangerUpgrade.TrapperRange : range;
        float ArmTime => RangerUpgrade.Has(gameObject, RangerUpgrade.FastArming) ? RangerUpgrade.FastArmingTime : armTime;

        void Reset()
        {
            cooldown = 14f;
        }

        protected override void Awake()
        {
            base.Awake();
            energy = GetComponent<Energy>();
        }

        protected override void OnWindupStart()
        {
            RangerPose.For(gameObject).Aim(plantWindup + 0.1f, false);
            Sfx.PlayAt(Sfx.TeleportCrackle, transform.position, 0.25f, 1.5f, 1.7f, 0.4f);
        }

        protected override void OnWindupCancel() => RangerPose.For(gameObject).Release();

        protected override bool IsTriggered() => Input.GetKeyDown(KeyCode.R);

        protected override void Activate()
        {
            active.RemoveAll(s => s == null);

            // A replica told one of the owner's snares went off (the cue's aim point is where it stood): set off this
            // machine's copy of it.
            if (IsReplica && ExActivation)
            {
                Snare nearest = Nearest(Aim.AimPoint, float.MaxValue);
                if (nearest != null)
                {
                    active.Remove(nearest);
                    nearest.Detonate(false);
                }
                return;
            }

            Vector3 from = transform.position;
            Vector3 to = Aim.AimPoint - from;
            to.y = 0f;
            if (to.magnitude > PlantRange) to = to.normalized * PlantRange;
            Vector3 at = new Vector3(from.x + to.x, from.y, from.z + to.z);

            // Too close to another snare: that one is replaced. Otherwise, at the limit, the oldest goes.
            for (Snare near = Nearest(at, minSpacing); near != null; near = Nearest(at, minSpacing))
            {
                active.Remove(near);
                near.Dismantle();
            }
            while (active.Count >= Mathf.Max(1, maxSnares))
            {
                active[0].Dismantle();
                active.RemoveAt(0);
            }

            active.Add(Snare.Plant(this, at));
            Sfx.PlayAt(Sfx.HammerSmash, transform.position, 0.2f, 1.6f, 1.8f, 0.3f);
        }

        // The planted snare closest to `point` on the ground, within `within`, or null.
        Snare Nearest(Vector3 point, float within)
        {
            Snare best = null;
            float bestDistance = within;
            foreach (Snare s in active)
            {
                if (s == null) continue;
                Vector3 d = s.transform.position - point;
                d.y = 0f;
                if (d.magnitude <= bestDistance)
                {
                    bestDistance = d.magnitude;
                    best = s;
                }
            }
            return best;
        }

        // Owner: a snare was tripped. Hit everything in the blast and tell the other machines.
        void OnTripped(Snare snare)
        {
            if (!active.Remove(snare)) return;
            Vector3 at = snare.transform.position;
            snare.Detonate(true);

            if (Health.Net != null && Health.Net.IsSpawned)
            {
                int index = System.Array.IndexOf(GetComponents<Ability>(), this);
                Health.Net.SendCue(index + ExCueOffset, at);
            }
        }

        void Strike(Vector3 at, List<Health> struck)
        {
            Hit hit = Hit.Direct(damage).AsAoe().WithStun(stunDuration);
            foreach (Health target in struck)
            {
                target.Strike(hit, gameObject, landed =>
                {
                    if (!landed) return;
                    HitMarkerSound.Play();
                    if (energy != null) energy.Gain(energyPerHit);
                });
            }
        }

        // C doesn't recall planted snares; only the Ranger's death does.
        protected override void Cancel()
        {
            if (Health != null && Health.IsDead) DismantleAll();
        }

        void OnDestroy() => DismantleAll();

        void DismantleAll()
        {
            foreach (Snare s in active) if (s != null) s.Dismantle();
            active.Clear();
        }

        // True when this machine's player is on `team`, or there is no local player (offline): they see the snare.
        static bool VisibleHere(int team)
        {
            var local = Anathema.Net.NetPlayer.Local;
            return local == null || local.Health == null || local.Health.Team == team;
        }

        // The planted Briar trap.
        sealed class Snare : MonoBehaviour
        {
            const int Threads = 3;

            BriarTrap owner;
            int team;
            bool real;
            float plantedAt;
            float expires;
            bool done;

            GameObject jaws;
            AnimationClip snap;
            float snappedAt;
            Transform core;
            readonly List<Renderer> renderers = new List<Renderer>();
            readonly List<LineRenderer> threads = new List<LineRenderer>();
            readonly List<Material> materials = new List<Material>();
            Material coreMaterial;
            Material threadMaterial;

            public static Snare Plant(BriarTrap owner, Vector3 at)
            {
                var go = new GameObject("Briar Trap");
                go.transform.position = at;
                var s = go.AddComponent<Snare>();
                s.owner = owner;
                s.team = owner.Health.Team;
                s.real = !owner.IsReplica;
                s.plantedAt = Time.time;
                s.expires = Time.time + owner.lifetime;
                s.Build();
                return s;
            }

            void Build()
            {
                coreMaterial = VisualUtil.UnlitMaterial(Core, 3002);
                threadMaterial = VisualUtil.UnlitMaterial(new Color(Core.r, Core.g, Core.b, 0.5f), 3001);
                materials.Add(coreMaterial);
                materials.Add(threadMaterial);

                // The FBX carries the open pose. Its snap clip plays once on detonation.
                const string path = "HeroEffects/Briar";
                var asset = Resources.Load<GameObject>(path);
                if (asset != null)
                {
                    jaws = Instantiate(asset, transform, false);
                    jaws.transform.localPosition = Vector3.up * 0.04f;
                    Anathema.Player.ArenaIdle.Prepare(jaws);
                    renderers.AddRange(jaws.GetComponentsInChildren<Renderer>(true));
                    foreach (var clip in Resources.LoadAll<AnimationClip>(path))
                        if (clip.name.EndsWith("BriarSnap", System.StringComparison.OrdinalIgnoreCase))
                            snap = clip;
                }

                core = Part(PrimitiveType.Sphere, transform, Vector3.up * 0.12f, Vector3.one * 0.18f, coreMaterial);

                // A wisp of ghostlight warns allies where the trap is armed.
                for (int i = 0; i < Threads; i++)
                {
                    var t = new GameObject("Ghostlight Wisp").AddComponent<LineRenderer>();
                    t.transform.SetParent(transform, false);
                    t.useWorldSpace = true;
                    t.positionCount = 6;
                    t.startWidth = 0.025f;
                    t.endWidth = 0f;
                    t.sharedMaterial = threadMaterial;
                    t.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    threads.Add(t);
                    renderers.Add(t);
                }
                ApplyVisibility();
            }

            Transform Part(PrimitiveType type, Transform parent, Vector3 localPosition, Vector3 scale, Material material)
            {
                GameObject p = GameObject.CreatePrimitive(type);
                Destroy(p.GetComponent<Collider>());
                p.transform.SetParent(parent, false);
                p.transform.localPosition = localPosition;
                p.transform.localScale = scale;
                var r = p.GetComponent<Renderer>();
                r.sharedMaterial = material;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderers.Add(r);
                return p.transform;
            }

            void ApplyVisibility()
            {
                bool show = VisibleHere(team);
                foreach (Renderer r in renderers)
                    if (r != null && r.enabled != show) r.enabled = show;
            }

            bool Armed => Time.time >= plantedAt + owner.ArmTime;

            void Update()
            {
                if (done)
                {
                    if (snap != null && jaws != null)
                        snap.SampleAnimation(jaws, Mathf.Min(Time.time - snappedAt, snap.length));
                    return;
                }
                if (owner == null || Time.time >= expires)
                {
                    Dismantle();
                    return;
                }

                // Decided every frame (cheap), so the local player spawning late is picked up.
                ApplyVisibility();
                Animate();

                if (!real || !Armed || Anathema.Net.NetGame.Frozen) return;
                foreach (Health h in FindObjectsByType<Health>())
                {
                    if (h.IsDead || h.Team == team || h.Structure) continue;
                    Vector3 d = h.transform.position - transform.position;
                    d.y = 0f;
                    if (d.magnitude > owner.triggerRadius) continue;
                    owner.OnTripped(this);
                    return;
                }
            }

            void Animate()
            {
                float arming = Mathf.Clamp01((Time.time - plantedAt) / owner.ArmTime);
                float pulse = Armed ? 0.75f + 0.25f * Mathf.Sin(Time.time * 5f) : 0.3f + 0.4f * arming;
                Color c = Core;
                c.a = pulse;
                coreMaterial.color = c;
                core.localScale = Vector3.one * (0.14f + 0.06f * pulse);

                // Ghostlight flickering up from the core.
                Vector3 baseAt = transform.position + Vector3.up * 0.12f;
                for (int i = 0; i < threads.Count; i++)
                {
                    LineRenderer t = threads[i];
                    float phase = Time.time * 2f + i * 2.1f;
                    for (int k = 0; k < t.positionCount; k++)
                    {
                        float f = k / (float)(t.positionCount - 1);
                        Vector3 sway = new Vector3(Mathf.Sin(phase + f * 6f), 0f, Mathf.Cos(phase * 1.3f + f * 5f)) * 0.08f * f;
                        t.SetPosition(k, baseAt + Vector3.up * (f * 0.9f) + sway);
                    }
                }
            }

            // The ghostlight burst. Every machine draws it (enemies too: the snare reveals itself as it fires); with
            // `strike`, this is the owner's copy and it deals the hit.
            public void Detonate(bool strike)
            {
                if (done) return;
                done = true;
                Vector3 at = transform.position;
                Vector3 centre = at + Vector3.up * 0.3f;
                float radius = owner != null ? owner.blastRadius : 2.2f;

                var struck = new List<Health>();
                foreach (Health h in FindObjectsByType<Health>())
                {
                    if (h.IsDead || h.Team == team || h.Structure) continue;
                    Vector3 d = h.transform.position - at;
                    d.y = 0f;
                    if (d.magnitude <= radius) struck.Add(h);
                }

                // Ghostlight arcs: one to each victim, the rest lashing out at random along the ground.
                foreach (Health h in struck) Arc(centre, h.transform.position + Vector3.up * 1f);
                for (int i = 0; i < 6; i++)
                {
                    float a = Random.Range(0f, Mathf.PI * 2f);
                    Arc(centre, at + new Vector3(Mathf.Cos(a), 0.1f, Mathf.Sin(a)) * radius);
                }
                RangerFx.Tracer(at + Vector3.up * 0.05f, at + Vector3.up * 1.6f, 0.5f, Core, 0.2f, 0.6f);
                Sfx.PlayAt(Sfx.ElectricShock, transform.position, 0.55f, 0.95f, 1.1f, 1f);

                if (strike && owner != null && struck.Count > 0) owner.Strike(at, struck);

                // All teams see the jaws close. The hit and stun are already resolved above.
                if (snap == null || jaws == null)
                {
                    Destroy(gameObject);
                    return;
                }
                snappedAt = Time.time;
                foreach (var renderer in renderers) renderer.enabled = true;
                core.gameObject.SetActive(false);
                foreach (var wisp in threads) wisp.enabled = false;
                snap.SampleAnimation(jaws, 0f);
                Destroy(gameObject, snap.length);
            }

            // A jagged lightning arc from a to b, drawn as short tracer segments.
            static void Arc(Vector3 a, Vector3 b)
            {
                const int Segments = 5;
                Vector3 prev = a;
                for (int i = 1; i <= Segments; i++)
                {
                    float f = i / (float)Segments;
                    Vector3 next = Vector3.Lerp(a, b, f);
                    if (i < Segments) next += Random.insideUnitSphere * 0.25f;
                    RangerFx.Tracer(prev, next, 0.06f, Core, 0.25f);
                    prev = next;
                }
            }

            // Powered down (time ran out, a new one replaced it, or the Ranger died): it just goes dark.
            public void Dismantle()
            {
                if (done) return;
                done = true;
                Destroy(gameObject);
            }

            void OnDestroy()
            {
                foreach (Material m in materials) if (m != null) Destroy(m);
            }
        }
    }
}
