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
        Path,   // Length = radius, Width = full width of the safe strip that runs through the middle along Direction
        Rock,   // a circle a rock falls into: Length = radius
        Lee,    // everything within Length but the ground behind a boulder at Origin, on its far side along Direction; Width = full width of it
        Wall,   // beams across the whole floor that travel Length along Direction; Width = full width of the gap, which starts at Origin
        Eye,    // everything but a clear circle, Width in radius, that drifts Length along Direction
        Pool,   // Length = radius, Width = the seconds it stays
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
        // Everything but one clear place. Darker than the others, so that ordinary marks still show on top of it.
        public static readonly Color Ruin = new Color(0.8f, 0.04f, 0.1f), Clear = new Color(0.6f, 1f, 0.95f);

        public static HazardSpec Circle(Vector3 at, float radius, float windup) =>
            new HazardSpec { Shape = HazardShape.Circle, Origin = at, Length = radius, Windup = windup, Tint = Danger };
        public static HazardSpec Ring(Vector3 at, float safe, float outer, float windup) =>
            new HazardSpec { Shape = HazardShape.Ring, Origin = at, Length = outer, Width = safe, Windup = windup, Tint = Danger };
        public static HazardSpec Cone(Vector3 at, Vector3 direction, float reach, float degrees, float windup) =>
            new HazardSpec { Shape = HazardShape.Cone, Origin = at, Direction = direction, Length = reach, Width = degrees, Windup = windup, Tint = Danger };
        public static HazardSpec Line(Vector3 at, Vector3 direction, float reach, float width, float windup) =>
            new HazardSpec { Shape = HazardShape.Line, Origin = at, Direction = direction, Length = reach, Width = width, Windup = windup, Tint = Danger };

        public HazardSpec Tinted(Color tint) { Tint = tint; return this; }

        // It takes the whole arena apart from one clear place (SiegeRefuge).
        public bool HasRefuge => Shape == HazardShape.Eye || Shape == HazardShape.Lee || (Shape == HazardShape.Ring || Shape == HazardShape.Path) && Length > SiegeMap.PlazaRadius;

        // A boulder shelters the ground from just behind it to this far away.
        public const float LeeFrom = 0.9f, LeeTo = 7.5f;
        // Champions walk at 4.8 to 5.2: nobody outruns a wall, and everybody keeps up with the eye.
        public const float WallSpeed = 7f, EyeSpeed = 2.2f;
        public const float WallSpan = 24f; // how far a wall reaches to either side of its gap

        // How long it goes on once the warning is over. 0 for everything that strikes once.
        public float Seconds => Shape == HazardShape.Wall ? Length / WallSpeed : Shape == HazardShape.Eye ? Length / EyeSpeed : Shape == HazardShape.Pool ? Width : 0f;

        public bool Contains(Vector3 point, float extra = Reach)
        {
            Vector3 to = point - Origin;
            to.y = 0f;
            float distance = to.magnitude;
            switch (Shape)
            {
                case HazardShape.Circle:
                case HazardShape.Rock:
                case HazardShape.Pool: return distance <= Length + extra;
                case HazardShape.Eye: return distance >= Width && distance <= SiegeRefuge.Reach + extra;
                case HazardShape.Lee:
                {
                    float behind = Vector3.Dot(to, Direction.normalized), beside = Mathf.Abs(Vector3.Dot(to, Vector3.Cross(Vector3.up, Direction.normalized)));
                    return distance <= Length + extra && !(behind >= LeeFrom && behind <= LeeTo && beside < Width * 0.5f);
                }
                case HazardShape.Wall: // anywhere it will pass over, now or later
                {
                    float ahead = Vector3.Dot(to, Direction.normalized), beside = Mathf.Abs(Vector3.Dot(to, Vector3.Cross(Vector3.up, Direction.normalized)));
                    return ahead >= -extra && ahead <= Length + extra && beside >= Width * 0.5f && beside <= WallSpan;
                }
                case HazardShape.Ring: return distance <= Length + extra && distance >= Width;
                case HazardShape.Cone:
                    return distance <= Length + extra && (distance < 0.5f || Vector3.Angle(Direction, to) <= Width * 0.5f + 3f);
                case HazardShape.Path:
                    return distance <= Length + extra && Mathf.Abs(Vector3.Dot(to, Vector3.Cross(Vector3.up, Direction.normalized))) >= Width * 0.5f;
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
        public float HealthShare;        // takes this share of the victim's maximum health instead, on any wave and through any armour
        public float ShrineDamage;       // dealt to the shrine if it stands in the area
        public bool Aoe;                 // true: goes through counters. Leave false so a counter is an answer to it
        public bool Interruptible = true;// a stun, silence, panic or shove on the attacker stops it
        public bool Heavy;               // a boss's big blow: turned aside, it staggers the boss
        public bool Channel;             // interrupting it staggers the boss
        public float Recovery = 0.5f;    // the attacker stands open for this long afterwards
        public Func<Health, Hit, Hit> Riders; // adds effects to the hit on this victim
        public Action Struck;            // runs as it strikes, before damage (fire a volley, call adds)
    }

    // Marks that move or stay after their warning are in SiegeHazard.Lasting.
    public partial class SiegeHazard : MonoBehaviour
    {
        const float Height = 0.13f; // just above the arena's visible floor discs

        static readonly Dictionary<int, SiegeHazard> active = new Dictionary<int, SiegeHazard>();

        public HazardSpec Spec { get; private set; }
        SiegeEnemy owner;
        SiegeAttack attack;
        int id;
        float start;
        Transform fill;
        Material baseMaterial, fillMaterial, frontMaterial, clearMaterial, edgeMaterial;
        Mesh mesh, frontMesh, clearMesh;
        Transform[] closing; // the red edges that close in on the clear ground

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
            if (active.TryGetValue(id, out SiegeHazard hazard) && hazard != null) hazard.StopWarning();
            active.Remove(id);
        }

        void StopWarning()
        {
            enabled = false;
            if (owner != null) owner.CancelWindup(id);
            Destroy(gameObject);
        }

        public static void ClearAll()
        {
            foreach (SiegeHazard hazard in active.Values)
                if (hazard != null) hazard.StopWarning();
            active.Clear();
        }

        // Something that decides where everybody has to stand is under way: a blow with one clear place, the eye or a wall. The
        // next one waits until it is over, whichever boss it comes from, or the two could leave nowhere to go.
        public static bool ArenaTaken
        {
            get
            {
                foreach (SiegeHazard hazard in active.Values)
                    if (hazard != null && (hazard.Spec.HasRefuge || hazard.Spec.Shape == HazardShape.Wall)) return true;
                return false;
            }
        }

        // Where somebody at `from` has to go, if they are standing in such a blow right now.
        public static bool MustReach(Vector3 from, out Vector3 ground)
        {
            foreach (SiegeHazard hazard in active.Values)
                if (hazard != null && hazard.Spec.HasRefuge && hazard.Now.Contains(from))
                {
                    SiegeRefuge.Nearest(hazard.Now, from, out ground);
                    return true;
                }
            ground = default;
            return false;
        }

        const float ClosesFrom = 12f, EdgeWidth = 0.3f;
        float closingFrom; // where along the clear strip its edges begin

        // The floor turns red but stays readable, the clear ground is lit and outlined, and red edges close in on it: they arrive
        // as the blow does, so the time left can be seen from the clear ground as well as from outside it. Only what is safe is blue.
        void BuildRefuge()
        {
            Color c = Spec.Tint, clear = HazardSpec.Clear;
            baseMaterial = VisualUtil.UnlitMaterial(new Color(c.r, c.g, c.b, 0.12f), 2993);
            fillMaterial = VisualUtil.UnlitMaterial(new Color(c.r, c.g, c.b, 0f), 2994);
            clearMaterial = VisualUtil.UnlitMaterial(new Color(clear.r, clear.g, clear.b, 0.09f), 2994);
            edgeMaterial = VisualUtil.UnlitMaterial(new Color(clear.r, clear.g, clear.b, 0.6f), 2998);
            frontMaterial = VisualUtil.UnlitMaterial(new Color(1f, 0.3f, 0.15f, 0.6f), 2997);
            mesh = BuildMesh(Spec.Shape == HazardShape.Eye ? HazardSpec.Ring(default, Spec.Width, SiegeRefuge.Reach, 0f) : Spec);
            Layer("Area", baseMaterial, mesh, 0f);
            Layer("Fill", fillMaterial, mesh, 0.01f);

            bool lee = Spec.Shape == HazardShape.Lee, path = lee || Spec.Shape == HazardShape.Path;
            float half = Spec.Width * 0.5f, run = lee ? HazardSpec.LeeTo - HazardSpec.LeeFrom : Spec.Length * 2f;
            clearMesh = path ? BuildMesh(HazardSpec.Line(default, Vector3.forward, run, Spec.Width, 0f)) : BuildMesh(HazardSpec.Circle(default, Spec.Width, 0f));
            frontMesh = path ? BuildMesh(HazardSpec.Line(default, Vector3.forward, run, EdgeWidth, 0f)) : BuildMesh(HazardSpec.Ring(default, Spec.Width, Spec.Width + EdgeWidth, 0f));
            Vector3 back = lee ? Vector3.forward * HazardSpec.LeeFrom : path ? Vector3.back * Spec.Length : Vector3.zero;
            closingFrom = back.z;
            Layer("Clear", clearMaterial, clearMesh, 0.01f).localPosition += back;
            foreach (float side in path ? new[] { -1f, 1f } : new[] { 0f }) Layer("Edge", edgeMaterial, frontMesh, 0.02f).localPosition += back + Vector3.right * (half * side);
            closing = new Transform[path ? 2 : 1];
            for (int i = 0; i < closing.Length; i++) closing[i] = Layer("Closing", frontMaterial, frontMesh, 0.03f);
            CloseIn(0f);
        }

        void CloseIn(float t)
        {
            Color c = Spec.Tint;
            fillMaterial.color = new Color(c.r, c.g, c.b, 0.22f * t);
            float away = ClosesFrom * (1f - t);
            if (closing.Length == 2)
                for (int i = 0; i < closing.Length; i++)
                    closing[i].localPosition = new Vector3((Spec.Width * 0.5f + away) * (i == 0 ? -1f : 1f), 0.03f, closingFrom);
            else
            {
                float scale = (Spec.Width + away) / Spec.Width;
                closing[0].localScale = new Vector3(scale, 1f, scale);
            }
        }

        void Build()
        {
            BuildArena();
            if (Spec.HasRefuge)
            {
                BuildRefuge();
                return;
            }
            if (Spec.Shape == HazardShape.Wall) return; // all of it is drawn as it goes (SiegeHazard.Lasting)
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
            else if (spec.Shape == HazardShape.Path || spec.Shape == HazardShape.Lee)
            {
                if (spec.Shape == HazardShape.Lee)
                {
                    // The strip itself, on this side of the boulder and beyond its shelter.
                    float wide = spec.Width * 0.5f;
                    foreach ((float from, float to) in new[] { (-spec.Length, HazardSpec.LeeFrom), (HazardSpec.LeeTo, spec.Length) })
                    {
                        int first = points.Count;
                        points.AddRange(new[] { new Vector3(-wide, 0f, from), new Vector3(-wide, 0f, to), new Vector3(wide, 0f, to), new Vector3(wide, 0f, from) });
                        Quad(first, first + 1, first + 2, first + 3);
                    }
                }
                // The two parts of the circle either side of the strip.
                const int Steps = 32;
                float half = spec.Width * 0.5f, end = Mathf.Sqrt(spec.Length * spec.Length - half * half);
                foreach (float side in new[] { -1f, 1f })
                    for (int i = 0; i <= Steps; i++)
                    {
                        float z = Mathf.Lerp(-end, end, i / (float)Steps);
                        points.Add(new Vector3(half * side, 0f, z));
                        points.Add(new Vector3(Mathf.Sqrt(Mathf.Max(half * half, spec.Length * spec.Length - z * z)) * side, 0f, z));
                        int n = points.Count;
                        if (i > 0) Quad(n - 4, n - 3, n - 1, n - 2);
                    }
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
            if (closing != null) CloseIn(t);
            ShowArena(t);
            if (fill != null)
            {
                if (Spec.Shape == HazardShape.Line) fill.localScale = new Vector3(1f, 1f, Mathf.Max(0.01f, t));
                else if (Spec.Shape == HazardShape.Ring) fillMaterial.color = new Color(Spec.Tint.r, Spec.Tint.g, Spec.Tint.b, 0.55f * t);
                else fill.localScale = new Vector3(Mathf.Max(0.01f, t), 1f, Mathf.Max(0.01f, t));
            }
            if (t < 1f) return;
            if (Spec.Seconds > 0f)
            {
                if (GoOn()) return;
                active.Remove(id);
                Destroy(gameObject);
                return;
            }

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
            if (attack.HealthShare > 0f) TakeShare();
            else if (attack.Damage > 0f)
            {
                GameObject source = owner != null ? owner.gameObject : game.gameObject;
                float damage = attack.Damage * game.EnemyDamageScale * (owner != null && owner.Elite ? SiegeTuning.EliteDamage : 1f);
                foreach (NetPlayer p in NetPlayer.All.ToArray())
                {
                    if (p == null || p.Health.IsDead || !Spec.Contains(p.transform.position)) continue;
                    Hit hit = Hit.Direct(damage);
                    if (attack.Aoe) hit = hit.AsAoe();
                    if (attack.Riders != null) hit = attack.Riders(p.Health, hit);
                    bool heavy = attack.Heavy;
                    SiegeEnemy attacker = owner;
                    p.Health.Strike(hit, source, landed =>
                    {
                        // Countered, or passed through on i-frames: the timing is rewarded.
                        if (!landed && heavy && attacker != null) attacker.Stagger();
                    }, true);
                }
            }
            if (attack.ShrineDamage > 0f && game.Shrine != null && Spec.Contains(game.Shrine.transform.position, SiegeShrine.Radius + 0.3f))
                game.DamageShrine(attack.ShrineDamage, owner != null && owner.IsBoss);
        }

        // The same for everyone it catches, or it would be nothing to an armoured hero late in a run and the end of a fragile one.
        // Shields, i-frames and whatever carries damage for the victim still help.
        void TakeShare()
        {
            GameObject source = owner != null ? owner.gameObject : SiegeGame.Current.gameObject;
            foreach (NetPlayer p in NetPlayer.All.ToArray())
            {
                if (p == null || p.Health.IsDead || !Spec.Contains(p.transform.position)) continue;
                Hit hit = Hit.Direct(p.Health.Max * attack.HealthShare).WithPierce(1f);
                if (attack.Aoe) hit = hit.AsAoe();
                if (attack.Riders != null) hit = attack.Riders(p.Health, hit);
                p.Health.DamageAlreadyScaled = true;
                try { p.Health.Strike(hit, source, null, true); }
                finally { p.Health.DamageAlreadyScaled = false; }
            }
        }

        void OnDestroy()
        {
            DropArena();
            if (clearMesh != null) Destroy(clearMesh);
            if (clearMaterial != null) Destroy(clearMaterial);
            if (edgeMaterial != null) Destroy(edgeMaterial);
            if (mesh != null) Destroy(mesh);
            if (baseMaterial != null) Destroy(baseMaterial);
            if (fillMaterial != null) Destroy(fillMaterial);
            if (frontMesh != null) Destroy(frontMesh);
            if (frontMaterial != null) Destroy(frontMaterial);
        }
    }
}
