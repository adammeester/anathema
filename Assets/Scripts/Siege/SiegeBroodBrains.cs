using Anathema.Combat;
using Anathema.Net;
using UnityEngine;

namespace Anathema.Siege
{
    // The Rift Brood: slow and tough, and it fights over ground. It tests whether the players can hold theirs: the lobs drive them
    // off it, the claws drag them back into the crowd.
    public static class SiegeBroodBrains
    {
        public static SiegeBrain For(SiegeEnemyKind kind, bool elite)
        {
            switch (kind)
            {
                case SiegeEnemyKind.Marksman: return new BroodLobberBrain();
                case SiegeEnemyKind.Brute: return elite ? new BroodCrusherBrain() : (SiegeBrain)new BroodClawBrain();
                default: return new BroodSwarmerBrain();
            }
        }

        // The wide blow of its brutes: it drags whoever it hits up to them rather than throwing them back. A brute stands where it
        // struck until the drag is over, so the gap between the two says how far: nobody is pulled past it or into it, and walls
        // stop a drag as they do a shove.
        const float DragSeconds = 0.25f, DragStop = 0.6f; // how far from its body they end up
        public const float LongestDrag = 3f;

        public static SiegeAttack Sweep(SiegeEnemy me, Vector3 aim, float reach, float degrees)
        {
            Vector3 from = me.transform.position;
            float stop = me.Radius + DragStop;
            return new SiegeAttack
            {
                Spec = HazardSpec.Cone(from, aim, reach, degrees, 1.1f).Tinted(HazardSpec.Heavy),
                Heavy = true,
                Riders = (victim, hit) =>
                {
                    Vector3 back = from - victim.transform.position;
                    back.y = 0f;
                    float drag = Mathf.Min(back.magnitude - stop, LongestDrag);
                    return drag > 0.05f ? hit.WithKnockback(back, drag, DragSeconds) : hit;
                },
            };
        }
    }

    // Goes for the shrine and turns on whoever comes close, as the Choir's do. Its swing takes longer and hits a little harder, for
    // the same damage over time. What tells it apart is that it is slow to arrive and slow to fall.
    public class BroodSwarmerBrain : SiegeBrain
    {
        const float NoticeRange = 5f, LetGoRange = 5.6f, Reach = 1.6f; // lets go further away than it notices, or it would dither
        bool chasing;

        public override void Tick()
        {
            NetPlayer player = Nearest(chasing ? LetGoRange : NoticeRange);
            chasing = player != null;
            Vector3 target = player != null ? player.transform.position : Game.Shrine.transform.position;
            if (!Me.WalkTo(target, player != null ? Reach : SiegeShrine.Radius + 0.9f) || !Me.Ready) return;
            float blow = 5f * SiegeTuning.SwarmerStrength(Game.StrengthWave); // lighter the more of them come
            Me.Begin(new SiegeAttack
            {
                Spec = HazardSpec.Cone(At, Toward(target), 2.3f, 90f, 0.65f),
                Damage = blow,
                ShrineDamage = SiegeTuning.SwarmerShrineDamage(Game.StrengthWave, 5f),
                Recovery = 0.85f,
            });
        }
    }

    // Keeps its distance and lobs a blast at the hero's feet: whoever stands their ground is hit, whoever walks on isn't. It flies
    // over scenery and the shrine, so hiding behind them is no help. With nobody in range it wears the shrine down instead.
    public class BroodLobberBrain : SiegePatternBrain
    {
        const float Range = 11f, TooClose = 5f;
        public const float BlastRadius = 2f, Windup = 1.1f;
        // Between the middles of two blasts. A body needs 2.3 m to be out of one, so round each there is always a path that no
        // other blast covers, and whoever leaves one by the shortest way is safe there, however many are lobbed.
        public const float Spacing = 5.2f;
        public const int Together = 3; // blasts at most on one and the same spot

        static readonly float[] Beside = { 0f, 60f, -60f, 120f, -120f, 180f };
        static readonly Color Slime = new Color(1f, 0.35f, 0.5f);

        Vector3 lobbedAt;
        bool atHero;
        float lookAgain;

        protected override void Think()
        {
            NetPlayer player = Nearest(Range + 2f);
            if (player == null)
            {
                Vector3 shrine = Game.Shrine.transform.position;
                if (Me.WalkTo(shrine, Range - 1f) && Me.Ready) Lob(shrine, false);
                return;
            }

            Vector3 target = player.transform.position;
            float distance = Flat(target, At);
            bool clear = SiegeMap.Open(At, target); // over a drum, but not round the corner of a lane, where nobody would see who it was
            if (!clear) Me.WalkTo(target, 0f);
            else if (distance > Range) Me.WalkTo(target, Range);
            else if (distance < TooClose && !Me.Recovering) Me.Walk(-Toward(target));
            if (!Me.Ready || distance > Range || !clear || Time.time < lookAgain) return;
            if (FindSpot(target, out Vector3 spot)) Lob(spot, true);
            else lookAgain = Time.time + 0.2f; // the ground round the hero is full: soon there is room again
        }

        // Where to lob at a hero without closing the way out of a blast that is already coming down: at their feet; on the very
        // spot of the blast they still stand in; or beside it, on the side they are leaving by.
        bool FindSpot(Vector3 hero, out Vector3 spot)
        {
            hero.y = 0f;
            spot = hero;
            float nearest = Spacing;
            BroodLobberBrain closest = null;
            foreach (SiegeEnemy e in SiegeEnemy.All)
            {
                if (!Lobbing(e, out BroodLobberBrain other)) continue;
                float d = Flat(other.lobbedAt, hero);
                if (d >= nearest) continue;
                nearest = d;
                closest = other;
            }
            if (closest == null) return true;

            if (nearest <= BlastRadius + 0.3f)
            {
                int there = 0;
                foreach (SiegeEnemy e in SiegeEnemy.All)
                    if (Lobbing(e, out BroodLobberBrain other) && Flat(other.lobbedAt, closest.lobbedAt) < 0.1f) there++;
                spot = closest.lobbedAt;
                if (there < Together) return true;
            }
            Vector3 way = nearest > 0.1f ? (hero - closest.lobbedAt) / nearest : Toward(hero);
            foreach (float turn in Beside)
            {
                spot = closest.lobbedAt + Quaternion.Euler(0f, turn, 0f) * way * (Spacing + 0.01f);
                if (Flat(spot, At) <= Range + 2f && SiegeMap.Inside(spot, 0.5f) && Free(spot)) return true;
            }
            return false;
        }

        static bool Free(Vector3 spot)
        {
            foreach (SiegeEnemy e in SiegeEnemy.All)
                if (Lobbing(e, out BroodLobberBrain other) && Flat(other.lobbedAt, spot) < Spacing) return false;
            return true;
        }

        // Those at the shrine don't count: there is always a way out on the side away from it.
        static bool Lobbing(SiegeEnemy e, out BroodLobberBrain brain)
        {
            brain = e.Brain as BroodLobberBrain;
            return brain != null && brain.atHero && e.Attacking;
        }

        void Lob(Vector3 at, bool hero)
        {
            at.y = 0f;
            lobbedAt = at;
            atHero = hero;
            // Seen from its thrower to the ground, bit by bit. It comes down as the mark is full.
            Vector3 from = At + Vector3.up * 1.6f;
            const float Thrown = 0.3f;
            const int Bits = 6;
            for (int i = 0; i < Bits; i++)
            {
                float a = i / (float)Bits, b = (i + 1f) / Bits;
                After(Mathf.Lerp(Thrown, Windup, a), () => Game.Fx(SiegeFxKind.Beam, Slime, Arc(from, at, a), 0.24f, 0.45f, Arc(from, at, b)));
            }
            Me.Begin(new SiegeAttack
            {
                Spec = CircleAt(at, BlastRadius, Windup),
                // Less than the Choir's bolt, and less often: lobs land all over the ground a hero has to walk on, and catch even
                // those who dodge well more often than a line does.
                Damage = 7f,
                ShrineDamage = hero ? 0f : 7f, // as the Choir's bolts: only what is meant for the shrine harms it
                Recovery = hero ? 2f : 1.7f,
            });
        }

        static Vector3 Arc(Vector3 from, Vector3 to, float t) => Vector3.Lerp(from, to, t) + Vector3.up * (12f * t * (1f - t));
    }

    // Wades in and rakes everything before it with one wide claw. Step out of its reach or behind it, or end up at its feet with
    // the rest of the brood.
    public class BroodClawBrain : SiegeBrain
    {
        public override void Tick()
        {
            NetPlayer player = Nearest(8f);
            Vector3 target = player != null ? player.transform.position : Game.Shrine.transform.position;
            if (!Me.WalkTo(target, player != null ? 2.4f : SiegeShrine.Radius + 1.4f) || !Me.Ready) return;
            SiegeAttack sweep = SiegeBroodBrains.Sweep(Me, Toward(target), 4f, 140f);
            sweep.Damage = 30f;
            sweep.ShrineDamage = 20f;
            sweep.Recovery = 1.4f;
            Me.Begin(sweep);
        }
    }

    // The elite: a longer and wider sweep, and at once a slam all round itself, right where the sweep has dragged them. Behind it is
    // safe from the first but not from the second. Whoever was dragged still has time to walk out of the slam, and afterwards it
    // stands open. The two together do somewhat less over their longer cycle than the brute's one does: whoever is dragged is often
    // hit by both.
    public class BroodCrusherBrain : SiegePatternBrain
    {
        public const float SlamRadius = 3.2f, SlamWindup = 1.2f;
        float slamBy;

        protected override void Think()
        {
            if (Time.time < slamBy)
            {
                if (!Me.Ready) return;
                slamBy = 0f;
                Me.Begin(new SiegeAttack
                {
                    Spec = HazardSpec.Circle(At, SlamRadius, SlamWindup).Tinted(HazardSpec.Heavy),
                    Damage = 24f,
                    ShrineDamage = 15f,
                    Heavy = true,
                    Recovery = 1.5f,
                });
                return;
            }

            NetPlayer player = Nearest(8f);
            Vector3 target = player != null ? player.transform.position : Game.Shrine.transform.position;
            if (!Me.WalkTo(target, player != null ? 2.4f : SiegeShrine.Radius + 1.4f) || !Me.Ready) return;
            SiegeAttack sweep = SiegeBroodBrains.Sweep(Me, Toward(target), 4.5f, 160f);
            sweep.Damage = 15f;
            sweep.ShrineDamage = 15f;
            sweep.Recovery = 0f;
            sweep.Struck = () => slamBy = Time.time + 0.4f; // the next frame, once this blow is done with
            Me.Begin(sweep);
        }

        // Stunned or shoved between the two, or turned aside: no slam.
        protected override void DropPlans()
        {
            base.DropPlans();
            slamBy = 0f;
        }
    }
}
