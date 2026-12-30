using System;
using System.Collections.Generic;
using Anathema.Combat;
using Anathema.Net;
using UnityEngine;

namespace Anathema.Siege
{
    public enum HazardShape : byte
    {
        Circle, // Length = radius
        Cone,   // Length = reach, Width = full angle in degrees
        Line,   // Length = reach, Width = full width in metres
        Ring,   // Length = outer radius, Width = the safe radius inside it
    }

    // The marked ground of one enemy attack: what every player sees filling up before it strikes.
    public struct HazardSpec
    {
        public HazardShape Shape;
        public Vector3 Origin, Direction; // circles and rings have no direction unless their owner should face one
        public float Length, Width, Windup;
        public Color Tint;

        // How far a body reaches past its centre when judging whether it stands in the marked ground.
        const float Reach = 0.3f;

        public static readonly Color Danger = new Color(1f, 0.25f, 0.12f), Heavy = new Color(1f, 0.6f, 0.1f), Channel = new Color(0.65f, 0.35f, 1f);

        public static HazardSpec Circle(Vector3 at, float radius, float windup) =>
            new HazardSpec { Shape = HazardShape.Circle, Origin = at, Length = radius, Windup = windup, Tint = Danger };
        public static HazardSpec Ring(Vector3 at, float safe, float outer, float windup) =>
            new HazardSpec { Shape = HazardShape.Ring, Origin = at, Length = outer, Width = safe, Windup = windup, Tint = Danger };
        public static HazardSpec Cone(Vector3 at, Vector3 direction, float reach, float degrees, float windup) =>
            new HazardSpec { Shape = HazardShape.Cone, Origin = at, Direction = direction, Length = reach, Width = degrees, Windup = windup, Tint = Danger };
        public static HazardSpec Line(Vector3 at, Vector3 direction, float reach, float width, float windup) =>
            new HazardSpec { Shape = HazardShape.Line, Origin = at, Direction = direction, Length = reach, Width = width, Windup = windup, Tint = Danger };

        public HazardSpec Tinted(Color tint) { Tint = tint; return this; }

        public bool Contains(Vector3 point, float extra = Reach)
        {
            Vector3 to = point - Origin;
            to.y = 0f;
            float distance = to.magnitude;
            switch (Shape)
            {
                case HazardShape.Circle: return distance <= Length + extra;
                case HazardShape.Ring: return distance <= Length + extra && distance >= Width;
                case HazardShape.Cone:
                    return distance <= Length + extra && (distance < 0.5f || Vector3.Angle(Direction, to) <= Width * 0.5f + 3f);
                default:
                    Vector3 forward = Direction.normalized;
                    float along = Vector3.Dot(to, forward);
                    return along >= -extra && along <= Length + extra && Mathf.Abs(Vector3.Dot(to, Vector3.Cross(Vector3.up, forward))) <= Width * 0.5f + extra;
            }
        }
    }

    // What the marked ground does when it fills. Lives on the server only; everyone else just sees the HazardSpec.
    public class SiegeAttack
    {
        public HazardSpec Spec;
        public float Damage;
        public float ShrineDamage;       // dealt to the shrine if it stands in the area
        public bool Aoe;                 // true: goes through counters. Leave false so a counter is an answer to it
        public bool Interruptible = true;// a stun, silence, panic or shove on the attacker stops it
        public bool Heavy;               // a boss's big blow: turned aside, it staggers the boss
        public bool Channel;             // interrupting it staggers the boss
        public float Recovery = 0.5f;    // the attacker stands open for this long afterwards
        public Func<Health, Hit, Hit> Riders; // adds effects to the hit on this victim
        public Action Struck;            // runs as it strikes, before damage (fire a volley, call adds)
        public HashSet<Health> Once;     // shared by the marks of one blow: where they cross, only the first one strikes
    }

    public class SiegeHazard : MonoBehaviour
    {
        const float Height = 0.13f; // just above the arena's visible floor discs

        static readonly Dictionary<int, SiegeHazard> active = new Dictionary<int, SiegeHazard>();

        public HazardSpec Spec { get; private set; }
        SiegeEnemy owner;
        SiegeAttack attack;
        int id;
        float start;
        Transform fill;
        Material baseMaterial, fillMaterial, frontMaterial;
        Mesh mesh, frontMesh;

        public static SiegeHazard Show(int id, SiegeEnemy owner, HazardSpec spec, SiegeAttack attack)
        {
            var go = new GameObject("Siege Hazard");
            Vector3 at = spec.Origin;
            at.y = Height;
            Vector3 flat = spec.Direction;
            flat.y = 0f;
            go.transform.SetPositionAndRotation(at, flat.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(flat) : Quaternion.identity);
            var hazard = go.AddComponent<SiegeHazard>();
            hazard.id = id;
            hazard.owner = owner;
            hazard.Spec = spec;
            hazard.attack = attack;
            hazard.start = Time.time;
            if (!NetGame.IsDedicated) hazard.Build();
            active[id] = hazard;
            return hazard;
        }

        public static void Cancel(int id)
        {
            if (active.TryGetValue(id, out SiegeHazard hazard) && hazard != null) Destroy(hazard.gameObject);
            active.Remove(id);
        }

        public static void ClearAll()
        {
            foreach (SiegeHazard hazard in active.Values)
                if (hazard != null) Destroy(hazard.gameObject);
            active.Clear();
        }

        void Build()
        {
            mesh = BuildMesh(Spec);
            Color c = Spec.Tint;
            // A blow the whole map is under has no edge to step over, so its mark is only a haze: the floor and everything on it
            // must stay readable. A bright front sweeping outward shows the time left instead.
            bool everywhere = Spec.Shape == HazardShape.Circle && Spec.Length > SiegeMap.PlazaRadius;
            baseMaterial = VisualUtil.UnlitMaterial(new Color(c.r, c.g, c.b, everywhere ? 0.07f : 0.2f), 2995);
            fillMaterial = VisualUtil.UnlitMaterial(new Color(c.r, c.g, c.b, everywhere ? 0.1f : 0.42f), 2996);
            Layer("Area", baseMaterial, mesh, 0f);
            fill = Layer("Fill", fillMaterial, mesh, 0.01f);
            if (!everywhere) return;
            frontMaterial = VisualUtil.UnlitMaterial(new Color(c.r, c.g, c.b, 0.7f), 2997);
            frontMesh = BuildMesh(HazardSpec.Ring(Spec.Origin, Spec.Length * 0.97f, Spec.Length, Spec.Windup));
            Layer("Front", frontMaterial, frontMesh, 0.02f).SetParent(fill, false);
        }

        Transform Layer(string layerName, Material material, Mesh shape, float y)
        {
            var go = new GameObject(layerName);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = Vector3.up * y;
            go.AddComponent<MeshFilter>().sharedMesh = shape;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go.transform;
        }

        // Drawn from both sides, so the winding order doesn't matter.
        static Mesh BuildMesh(HazardSpec spec)
        {
            var points = new List<Vector3>();
            var triangles = new List<int>();
            void Quad(int a, int b, int c, int d) => triangles.AddRange(new[] { a, b, c, a, c, d, a, c, b, a, d, c });

            if (spec.Shape == HazardShape.Line)
            {
                float half = spec.Width * 0.5f;
                points.AddRange(new[] { new Vector3(-half, 0f, 0f), new Vector3(-half, 0f, spec.Length), new Vector3(half, 0f, spec.Length), new Vector3(half, 0f, 0f) });
                Quad(0, 1, 2, 3);
            }
            else
            {
                float degrees = spec.Shape == HazardShape.Cone ? spec.Width : 360f;
                float inner = spec.Shape == HazardShape.Ring ? spec.Width : 0f;
                int steps = Mathf.Max(8, Mathf.CeilToInt(degrees / 8f));
                for (int i = 0; i <= steps; i++)
                {
                    float a = (-degrees * 0.5f + degrees * i / steps) * Mathf.Deg2Rad;
                    var dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                    points.Add(dir * inner);
                    points.Add(dir * spec.Length);
                    if (i > 0) Quad(i * 2 - 2, i * 2 - 1, i * 2 + 1, i * 2);
                }
            }
            var built = new Mesh();
            built.SetVertices(points);
            built.SetTriangles(triangles, 0);
            built.RecalculateBounds();
            return built;
        }

        void Update()
        {
            if (NetGame.Frozen) return;
            float t = Spec.Windup > 0f ? Mathf.Clamp01((Time.time - start) / Spec.Windup) : 1f;
            if (fill != null)
            {
                if (Spec.Shape == HazardShape.Line) fill.localScale = new Vector3(1f, 1f, Mathf.Max(0.01f, t));
                else if (Spec.Shape == HazardShape.Ring) fillMaterial.color = new Color(Spec.Tint.r, Spec.Tint.g, Spec.Tint.b, 0.55f * t);
                else fill.localScale = new Vector3(Mathf.Max(0.01f, t), 1f, Mathf.Max(0.01f, t));
            }
            if (t < 1f) return;

            active.Remove(id);
            if (!NetGame.IsDedicated) SiegeFx.PlayStrike(Spec);
            if (attack != null) Resolve();
            if (owner != null) owner.AttackLanded(id);
            Destroy(gameObject);
        }

        // Server: the blow lands on everyone standing in the marked ground right now.
        void Resolve()
        {
            SiegeGame game = SiegeGame.Current;
            if (game == null) return;
            attack.Struck?.Invoke();
            if (attack.Damage > 0f)
            {
                GameObject source = owner != null ? owner.gameObject : game.gameObject;
                float damage = attack.Damage * game.EnemyDamageScale * (owner != null && owner.Elite ? SiegeTuning.EliteDamage : 1f);
                foreach (NetPlayer p in NetPlayer.All.ToArray())
                {
                    if (p == null || p.Health.IsDead || !Spec.Contains(p.transform.position)) continue;
                    if (attack.Once != null && !attack.Once.Add(p.Health)) continue;
                    Hit hit = Hit.Direct(damage);
                    if (attack.Aoe) hit = hit.AsAoe();
                    if (attack.Riders != null) hit = attack.Riders(p.Health, hit);
                    bool heavy = attack.Heavy;
                    SiegeEnemy attacker = owner;
                    bool saved = p.Health.LastStandRunning;
                    p.Health.Strike(hit, source, landed =>
                    {
                        // Countered, or passed through on i-frames: the timing is rewarded. Being saved by an item takes none.
                        if (!landed && heavy && !saved && attacker != null) attacker.Stagger();
                    }, true);
                }
            }
            if (attack.ShrineDamage > 0f && game.Shrine != null && Spec.Contains(game.Shrine.transform.position, SiegeShrine.Radius + 0.3f))
                game.DamageShrine(attack.ShrineDamage, owner != null && owner.IsBoss);
        }

        void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
            if (baseMaterial != null) Destroy(baseMaterial);
            if (fillMaterial != null) Destroy(fillMaterial);
            if (frontMesh != null) Destroy(frontMesh);
            if (frontMaterial != null) Destroy(frontMaterial);
        }
    }
}
