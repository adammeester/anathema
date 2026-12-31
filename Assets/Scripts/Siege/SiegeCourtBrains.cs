using System.Collections.Generic;
using Anathema.Combat;
using Anathema.Net;
using UnityEngine;

namespace Anathema.Siege
{
    // The Fell Court: its attacks come in patterns with safe ground in them. It tests reading them.
    public static class SiegeCourtBrains
    {
        public static SiegeBrain For(SiegeEnemyKind kind, bool elite)
        {
            switch (kind)
            {
                case SiegeEnemyKind.Marksman: return new CourtMarksmanBrain();
                case SiegeEnemyKind.Brute: return new CourtBruteBrain(elite);
                // The Choir's plain swing. Swinging from the left and the right in turn was tried: from three swarmers on, one's
                // safe side lies under another's swing, and nobody can read it.
                default: return new SwarmerBrain();
            }
        }
    }

    // Three bolts at once, each down a thin line of its own: step into a gap between them, and no further. Up close, where the
    // gaps would be too narrow for a body, the fan opens wider.
    public class CourtMarksmanBrain : SiegePatternBrain
    {
        public const float Range = 11f, TooClose = 5f, Bolt = 0.25f;
        // Between two lines where the hero stands. The widest champion and the bolts on either side of them take up 1.7 of it.
        public const float Gap = 2.6f, Narrowest = 1.8f;
        // Never less, or the lines would lie close together for everybody nearer than the one it aims at.
        const float LeastSpread = 22f, MostSpread = 60f;

        // Degrees between two lines of a fan aimed at somebody this far away.
        public static float Spread(float distance) =>
            Mathf.Clamp(2f * Mathf.Rad2Deg * Mathf.Asin(Mathf.Clamp01(Gap * 0.5f / Mathf.Max(distance, 0.01f))), LeastSpread, MostSpread);

        // Nearer than this to the marksman, the gaps of a fan are too narrow to stand in.
        public static float Merged(float spread) => Narrowest * 0.5f / Mathf.Sin(spread * 0.5f * Mathf.Deg2Rad);

        protected override void Think()
        {
            NetPlayer player = Nearest(Range + 2f);
            if (player == null)
            {
                BesiegeShrine();
                return;
            }

            // Where it goes, and when it has a shot, is as with the Choir's.
            Vector3 target = player.transform.position;
            float distance = Flat(target, At);
            bool clear = SiegeMap.Open(At, target) && !Me.Blocked(Toward(target), distance);
            if (!clear) Me.WalkTo(target, 0f);
            else if (distance > Range) Me.WalkTo(target, Range);
            else if (distance < TooClose && !Me.Recovering) Me.Walk(-Toward(target));
            if (!Me.Ready || distance > Range || !clear) return;

            Vector3 aim = Toward(target);
            float spread = Spread(distance), merged = Merged(spread);
            if (distance > merged) // toe to toe with it no fan is wide enough, and it fires a single bolt
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 way = Quaternion.Euler(0f, side * spread, 0f) * aim;
                    Extra(new SiegeAttack
                    {
                        Spec = LineTo(way, Range + 3f, 0.3f, 0.9f),
                        // Whoever ran in to where the lines meet would be struck by all three, so only the middle one comes.
                        Struck = () =>
                        {
                            if (!AnyoneWithin(merged)) Fire(way);
                        },
                    });
                }
            Me.Begin(new SiegeAttack
            {
                Spec = LineTo(aim, Range + 3f, 0.3f, 0.9f),
                Recovery = 1.6f,
                Struck = () => Fire(aim),
            });
        }

        // Each does less than the Choir's one: with three in the air, whoever moves about is struck more often.
        void Fire(Vector3 way) => Game.Shoot(Me, way, 7f, 20f, Range + 3f, Bolt);

        // The same fan, of which only the middle line reaches the shrine. Whoever steps into the lines is struck once.
        void BesiegeShrine()
        {
            Vector3 shrine = Game.Shrine.transform.position;
            if (!Me.WalkTo(shrine, Range - 1f) || !Me.Ready) return;
            Vector3 aim = Toward(shrine);
            float distance = Flat(At, shrine), spread = Spread(distance);
            var once = new HashSet<Health>();
            Extra(Line(-spread, 0f));
            Extra(Line(spread, 0f));
            Me.Begin(Line(0f, 7f));

            SiegeAttack Line(float turn, float shrineDamage) => new SiegeAttack
            {
                Spec = LineTo(Quaternion.Euler(0f, turn, 0f) * aim, distance, 0.35f, 1f),
                Damage = 12f,
                ShrineDamage = shrineDamage,
                Recovery = 1.8f,
                Once = once,
            };
        }

        // Those in stealth as well: they can be struck like anybody else.
        bool AnyoneWithin(float range)
        {
            foreach (NetPlayer p in NetPlayer.All)
                if (p != null && !p.Health.IsDead && Flat(p.transform.position, At) < range) return true;
            return false;
        }
    }

    // Its slam sends a ring outward round the place it struck: step out of the slam, then back in to where it was. An elite
    // slams that same place once more, a little wider, and stands open for longer afterwards.
    //
    // Several at one hero take turns. Where two patterns cross, one's safe ground lies under the other's ring, and with three
    // of them whoever read one mark at a time was hit more than twice as often as by the Choir's. Strictly one after another they were
    // far too easy, so the next one's slam already fills while the last blow of the one before it is still to come.
    public class CourtBruteBrain : SiegePatternBrain
    {
        public const float Slam = 2.4f, Outer = 5.5f, SecondSlam = 3f; // radii; the ring is safe within the first slam's
        // Each mark shows only once the one before it has struck, so there is one thing to read at a time.
        public const float SlamTime = 1.1f, RingTime = 1.2f, Open = 1.4f, EliteOpen = 2f;
        // How long before the end of another's pattern the next may begin. Less than a player takes to react changes nothing. From half a
        // second on it isn't fair: whoever has to stay in the safe middle until the ring strikes has only the rest of the slam's
        // wind-up to walk out from its very middle, and the slowest champion needs 0.56 s for that.
        public const float Overlap = 0.4f;
        public const float Cycle = SlamTime + RingTime + Open, EliteCycle = SlamTime + RingTime * 2f + EliteOpen;

        // Whoever takes the slam is thrown into the ring, and not so far that the ring or an elite's second slam misses them.
        const float Throw = 2.5f;

        readonly bool elite;
        Vector3 centre;                                // of the pattern it has running, or waits to begin
        float runsUntil;                               // slam and rings; not the time it stands open afterwards
        float lastBegan = float.NegativeInfinity;
        int askedAt = -10;                             // the frame in which it last wanted to begin one

        public CourtBruteBrain(bool elite) { this.elite = elite; }

        float RingsTime => elite ? RingTime * 2f : RingTime;
        bool Running => Time.time < runsUntil;
        // Asked anew every frame, so one that is stunned, has fallen or walks after its hero holds nobody up.
        bool Waiting => !Running && Time.frameCount - askedAt <= 1;

        // Not while another's pattern would cross this one, but for the last moment of it. Of those who wait, the one that struck longest ago goes first, or two
        // of them could pass the turn to and fro and a third would never get it.
        bool MyTurn()
        {
            askedAt = Time.frameCount;
            foreach (SiegeEnemy e in SiegeEnemy.All)
            {
                if (e == null || ReferenceEquals(e, Me) || e.Health.IsDead || !(e.Brain is CourtBruteBrain other)) continue;
                if (Time.time >= other.runsUntil - Overlap && !(other.Waiting && other.lastBegan < lastBegan)) continue;
                if (Flat(other.centre, centre) < Outer + Slam) return false;
            }
            return true;
        }

        // Cut short, it frees the others at once.
        protected override void DropPlans()
        {
            base.DropPlans();
            runsUntil = 0f;
        }

        protected override void Think()
        {
            NetPlayer player = Nearest(8f);
            Vector3 target = player != null ? player.transform.position : Game.Shrine.transform.position;
            if (!Me.WalkTo(target, player != null ? 2.4f : SiegeShrine.Radius + 1.4f) || !Me.Ready) return;
            centre = At + Toward(target) * 1.8f;
            if (player == null)
            {
                Me.Begin(Blow(centre, Slam, SlamTime, 0f, 20f, 1.4f)); // nobody to read a pattern: the Choir's slam, blow for blow
                return;
            }

            if (!MyTurn()) return;
            lastBegan = Time.time;
            runsUntil = Time.time + SlamTime + RingsTime;

            // A slam that takes in the shrine as well costs it as much over the whole pattern as the Choir's would.
            SiegeAttack slam = elite ? Blow(centre, Slam, SlamTime, 26f, 22f, RingsTime + EliteOpen) : Blow(centre, Slam, SlamTime, 28f, 30f, RingTime + Open);
            // Laid as the slam strikes. If that blow is turned aside or kills it, the ring goes with everything else it had begun.
            slam.Struck = Ring;
            Me.Begin(slam);
        }

        void Ring()
        {
            runsUntil = Time.time + RingsTime; // from here, not from when it was due: a long frame may have come between
            HazardSpec ring = HazardSpec.Ring(centre, Slam, Outer, RingTime);
            ring.Direction = Toward(centre);
            Extra(new SiegeAttack
            {
                Spec = ring,
                Damage = elite ? 14f : 16f,
                Struck = () =>
                {
                    if (!elite || Me.Health.IsDead) return;
                    runsUntil = Time.time + RingTime;
                    Me.Begin(Blow(centre, SecondSlam, RingTime, 26f, 22f, EliteOpen));
                },
            });
        }

        SiegeAttack Blow(Vector3 centre, float radius, float windup, float damage, float shrineDamage, float recovery)
        {
            Vector3 from = At;
            return new SiegeAttack
            {
                Spec = CircleAt(centre, radius, windup).Tinted(HazardSpec.Heavy),
                Damage = damage,
                ShrineDamage = shrineDamage,
                Heavy = true,
                Recovery = recovery,
                Riders = (victim, hit) => hit.WithKnockback(victim.transform.position - from, Throw, 0.25f),
            };
        }
    }
}
