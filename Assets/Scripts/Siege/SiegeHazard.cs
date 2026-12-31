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
        // No ground to leave: the light at the feet of a boss about to use its basic attack. It goes where the boss goes.
        public static readonly Color Basic = new Color(0.8f, 0.8f, 1f);
        public bool OfBasic => Tint == Basic;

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
        public HashSet<Health> Once;     // shared by the marks of one blow: where they cross, only the first one strikes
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
        float start, filled;

        // One of a crowd's small blows. Its mark is drawn under all others and much fainter, and where many lie on each other they
        // don't add up: ten swarmers round a hero must not hide the brute's slam that is worth dodging. Every machine can tell
        // from whose attack it is, so nothing about it has to be sent.
        public bool Faint { get; private set; }

        public static SiegeHazard Show(int id, SiegeEnemy owner, HazardSpec spec, SiegeAttack attack)
        {
            var go = new GameObject("Siege Hazard");
            Vector3 at = spec.Origin;
            at.y = Height;
            Vector3 flat = spec.Direction;
            flat.y = 0f;
            go.transform.SetPositionAndRotation(at, flat.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(flat) : Quaternion.identity);
            var hazard = go.AddComponent<SiegeHazard>();
            hazard.Faint = owner != null && owner.Kind == SiegeEnemyKind.Swarmer && !owner.Elite;
            hazard.id = id;
            hazard.owner = owner;
            hazard.Spec = spec;
            hazard.attack = attack;
            hazard.start = Time.time;
            SiegeCanvas.Ensure();
            if (!NetGame.IsDedicated) hazard.BuildOwn();
            active[id] = hazard;
            return hazard;
        }

        // Whether it is still filling: neither struck nor called off.
        public static bool Pending(int id) => active.ContainsKey(id);

        public static void Cancel(int id)
        {
            if (active.TryGetValue(id, out SiegeHazard hazard) && hazard != null) hazard.StopWarning();
            active.Remove(id);
        }

        void StopWarning()
        {
            enabled = false;
            if (owner != null) owner.HazardCancelled(id);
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

        // --- Drawn ------------------------------------------------------------------------------------------------------------

        // Strength of the marked ground and of the part of it that has filled, drawn over each other.
        static readonly float Area = SiegeSheet.BothSides(0.2f), Fill = SiegeSheet.BothSides(0.42f);
        const float FaintArea = 0.14f, FaintFill = 0.26f;

        // Everything marked at the moment: a crowd's marks on sheets of their own, the others above them.
        public static void Draw(SiegeSheet crowdArea, SiegeSheet crowdFill, SiegeSheet marks)
        {
            foreach (SiegeHazard h in active.Values)
                if (h != null && h.OnSheet)
                {
                    if (h.Faint) h.Shape(crowdArea, 0f, 1f, FaintArea);
                    else h.Shape(marks, 0f, 1f, h.Everywhere ? SiegeSheet.BothSides(0.07f) : Area);
                }
            foreach (SiegeHazard h in active.Values)
                if (h != null && h.OnSheet)
                {
                    float t = Mathf.Max(0.01f, h.filled);
                    if (h.Faint) h.Shape(crowdFill, 0.01f, t, FaintFill);
                    else if (h.Spec.Shape == HazardShape.Ring && h.Everywhere) h.Shape(marks, 0.01f, 1f, SiegeSheet.BothSides(0.12f * h.filled));
                    else if (h.Spec.Shape == HazardShape.Ring) h.Shape(marks, 0.01f, 1f, SiegeSheet.BothSides(0.55f * h.filled));
                    else h.Shape(marks, 0.01f, t, h.Everywhere ? SiegeSheet.BothSides(0.1f) : Fill);
                }
            foreach (SiegeHazard h in active.Values)
                if (h != null && h.Everywhere) h.Front(marks);
        }

        // A blow the whole map is under has no edge to step over, so its mark is only a haze: the floor and everything on it
        // must stay readable. A bright front sweeping outward shows the time left instead.
        // The channel of a final boss is one too, but for the free circle in its middle, whose edge is drawn.
        bool Everywhere => Spec.Shape == HazardShape.Circle && Spec.Length > SiegeMap.PlazaRadius || Spec.Shape == HazardShape.Ring && Spec.Tint == HazardSpec.Channel;

        void Front(SiegeSheet sheet)
        {
            float at = Spec.Length * Mathf.Max(0.01f, filled);
            if (Spec.Shape == HazardShape.Ring)
            {
                at = Mathf.Lerp(Spec.Width, Spec.Length, filled);
                Color edge = Tint(SiegeSheet.BothSides(0.8f));
                sheet.Fan(transform.position + Vector3.up * 0.02f, Vector3.forward, 360f, Spec.Width, Spec.Width + 0.25f, edge);
                sheet.Fan(transform.position + Vector3.up * 0.02f, Vector3.forward, 360f, Spec.Length - 0.25f, Spec.Length, edge);
            }
            sheet.Fan(transform.position + Vector3.up * 0.02f, Vector3.forward, 360f, at * 0.97f, at, Tint(SiegeSheet.BothSides(0.7f)));
        }

        Color Tint(float alpha) => new Color(Spec.Tint.r, Spec.Tint.g, Spec.Tint.b, alpha);

        void Shape(SiegeSheet sheet, float height, float share, float alpha)
        {
            Vector3 at = transform.position + Vector3.up * height, forward = transform.forward;
            if (Spec.Shape == HazardShape.Line)
            {
                Vector3 aside = transform.right * (Spec.Width * 0.5f), end = at + forward * (Spec.Length * share);
                sheet.Quad(at - aside, end - aside, end + aside, at + aside, Tint(alpha));
            }
            else
                sheet.Fan(at, forward, Spec.Shape == HazardShape.Cone ? Spec.Width : 360f, Spec.Shape == HazardShape.Ring ? Spec.Width : 0f, Spec.Length * share, Tint(alpha));
        }

        void Update()
        {
            if (NetGame.Frozen) return;
            float t = Spec.Windup > 0f ? Mathf.Clamp01((Time.time - start) / Spec.Windup) : 1f;
            if (closing != null) CloseIn(t);
            ShowArena(t);
            filled = t;
            if (Spec.OfBasic && owner != null) Carry(owner.transform.position);
            if (t < 1f) return;
            if (Spec.Seconds > 0f)
            {
                if (GoOn()) return;
                active.Remove(id);
                Destroy(gameObject);
                return;
            }

            active.Remove(id);
            if (!NetGame.IsDedicated) SiegeFx.PlayStrike(Spec, Faint);
            if (attack != null) Resolve();
            if (owner != null) owner.AttackLanded(id);
            Destroy(gameObject);
        }

        void Carry(Vector3 at)
        {
            at.y = Height;
            transform.position = at;
            HazardSpec spec = Spec;
            spec.Origin = at;
            Spec = spec;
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
                float damage = attack.Damage * game.DamageScaleOf(owner) * (owner != null && owner.Elite ? SiegeTuning.EliteDamage : 1f);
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
    }
}
