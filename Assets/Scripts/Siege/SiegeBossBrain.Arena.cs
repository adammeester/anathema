using System.Collections.Generic;
using Anathema.Combat;
using Anathema.Net;
using UnityEngine;

namespace Anathema.Siege
{
    // The bosses' moves that use the arena itself. Where things go is decided in SiegeArena, how they go on in
    // SiegeHazard.Lasting. All of them end when the boss is staggered or falls.
    public abstract partial class SiegeBossBrain
    {
        // A blow at its own feet that goes with something bigger: it shows who is doing it, and keeps people off it.
        protected SiegeAttack Cast(float windup, float recovery) => new SiegeAttack
        {
            Spec = CircleAt(At, Me.Radius + 1.6f, windup),
            Damage = 14f,
            Interruptible = false,
            Recovery = recovery,
        };

        // --- The leap ---------------------------------------------------------------------------------------------------------

        const float LeapSeconds = 0.4f;
        Vector3 leapFrom, leapTo;
        float leapEnds;

        // Marks where it will come down, waits, and is there as the blow lands.
        protected void Pounce(SiegeAttack landing)
        {
            Act(landing);
            leapEnds = Time.time + landing.Spec.Windup;
            leapFrom = At;
            leapTo = landing.Spec.Origin;
        }

        // While the blow winds up, which is what holds it in place otherwise.
        void Leap()
        {
            if (leapEnds <= 0f || Time.time < leapEnds - LeapSeconds || Rooted.IsRooted(Me.gameObject)) return;
            float t = Mathf.Clamp01(1f - (leapEnds - Time.time) / LeapSeconds);
            Me.transform.position = Vector3.Lerp(leapFrom, leapTo, t);
            if (t >= 1f) leapEnds = 0f;
        }

        // The closest it can come to `target` without landing on the shrine or in something. Where it stands if there is nowhere,
        // or if a root holds it there.
        protected Vector3 Landing(Vector3 target)
        {
            if (Rooted.IsRooted(Me.gameObject)) return At;
            Vector3 back = -Toward(target);
            for (float off = 0f; off < Flat(target, At); off += 0.5f)
            {
                Vector3 at = SiegeMap.Keep(target + back * off, Me.Radius);
                if (SiegeRefuge.Roomy(at, Me.Radius + 0.1f)) return at;
            }
            return At;
        }

        // Gone from here and somewhere else in the plaza at once, away from everybody but still in sight of them.
        protected bool Blink(Color tint)
        {
            if (Rooted.IsRooted(Me.gameObject)) return false;
            foreach (Vector3 at in SiegeArena.Scattered(Standing(), 6, 7f, 11f, 1f, random))
            {
                if (at.magnitude > SiegeMap.PlazaRadius - 2f || Nearer(at, 6.5f)) continue;
                Game.Fx(SiegeFxKind.Burst, tint, At, 2.5f, 0.35f);
                Game.Fx(SiegeFxKind.Beam, tint, At + Vector3.up * 1.5f, 0.3f, 0.35f, at + Vector3.up * 1.5f);
                Me.transform.position = at;
                Game.Fx(SiegeFxKind.Burst, tint, at, 2.5f, 0.35f);
                return true;
            }
            return false;
        }

        static bool Nearer(Vector3 at, float distance)
        {
            foreach (Vector3 p in Standing()) if (Flat(p, at) < distance) return true;
            return false;
        }

        // --- Falling rocks ----------------------------------------------------------------------------------------------------

        // Shaken loose from above: one over everybody and `strays` around them. Beside whatever the boss is doing.
        protected void Rockfall(int strays, float damage, float windup)
        {
            foreach (Vector3 at in SiegeArena.Rocks(Standing(), strays, random))
            {
                HazardSpec rock = CircleAt(at, SiegeArena.RockRadius, windup);
                rock.Shape = HazardShape.Rock;
                Extra(new SiegeAttack { Spec = rock, Damage = damage, Interruptible = false });
            }
        }

        // --- Walls of beams -----------------------------------------------------------------------------------------------------

        public const float WallWarning = 2f;

        // Walls that cross the arena one after the other: go through the gap in each. The boss fights on meanwhile. False if
        // the arena is taken, or if somebody in the way couldn't make it.
        protected bool Walls(int count, float damage)
        {
            if (SiegeHazard.ArenaTaken) return false;
            if (!SiegeArena.TryWalls(Standing(), count, Paced(WallWarning), Paced(SiegeArena.WallInterval), random, out List<HazardSpec> walls)) return false;
            for (int i = 0; i < walls.Count; i++)
            {
                HazardSpec wall = walls[i];
                wall.Windup = WallWarning; // Extra sets the pace
                void Raise() => Extra(new SiegeAttack { Spec = wall, Damage = damage, Interruptible = false });
                if (i == 0) Raise();
                else After(i * SiegeArena.WallInterval, Raise);
            }
            return true;
        }

        // --- The lattice ----------------------------------------------------------------------------------------------------------

        // Half of the plaza in strips, then the other half. `crossed`: then the first half again, turned a quarter.
        protected void Lattice(float damage, float windup, bool crossed)
        {
            const float Change = 1.3f; // from one half to the next
            Vector3 way = SiegeRefuge.Turned(random);
            float recovery = Change * (crossed ? 2f : 1f) + 1.4f;
            Act(Cast(windup, recovery));
            Strips(way, false);
            After(windup, () => Strips(way, true));
            if (crossed) After(windup + Change, () => Strips(Vector3.Cross(Vector3.up, way), false));

            void Strips(Vector3 along, bool second)
            {
                foreach (HazardSpec strip in SiegeArena.Lattice(along, second, second || along != way ? Change : windup))
                    Extra(new SiegeAttack { Spec = strip, Damage = damage, Interruptible = false });
            }
        }

        // --- The storm --------------------------------------------------------------------------------------------------------------

        // A storm over the whole arena with a clear eye that drifts: stay in it. What it does to those outside comes in small bites.
        protected bool Storm(float bite, float warning)
        {
            if (SiegeHazard.ArenaTaken || !SiegeArena.TryEye(Standing(), Paced(warning), random, out HazardSpec eye)) return false;
            eye.Windup = warning;
            Extra(new SiegeAttack { Spec = eye, Damage = bite, Interruptible = false });
            return true;
        }

        // --- Pools --------------------------------------------------------------------------------------------------------------------

        public const float PoolRadius = 2.3f, PoolSeconds = 14f;
        public const int PoolLimit = 9; // about a sixth of the plaza

        // Under everybody and beside them, and they stay: the floor there is lost for a while.
        protected List<SiegeAttack> Pools(int strays, float bite, float windup)
        {
            var pools = new List<SiegeAttack>();
            int room = PoolLimit - SiegeHazard.Pools;
            foreach (Vector3 at in BlastPoints(Standing(), strays, random))
            {
                if (pools.Count >= room) break;
                HazardSpec pool = CircleAt(at, PoolRadius, windup);
                pool.Shape = HazardShape.Pool;
                pool.Width = PoolSeconds;
                pools.Add(new SiegeAttack { Spec = pool, Damage = bite, Interruptible = false });
            }
            return pools;
        }

        // --- Nests --------------------------------------------------------------------------------------------------------------------

        public const float NestRadius = 1.7f, NestSeconds = 4f, NestInterval = 1.6f;
        protected static readonly Color CallTint = new Color(0.3f, 0.85f, 0.5f); // green: enemies come out of it

        // They hatch one after the other. Whoever stands on one as it does crushes it.
        protected void Nests(int count, int brood)
        {
            List<Vector3> places = SiegeArena.Scattered(Standing(), count, 3.5f, 8f, 4.5f, random);
            for (int i = 0; i < places.Count; i++)
            {
                HazardSpec nest = CircleAt(places[i], NestRadius, NestSeconds + NestInterval * i).Tinted(CallTint);
                Vector3 at = places[i];
                Extra(new SiegeAttack
                {
                    Spec = nest,
                    Interruptible = false,
                    Struck = () =>
                    {
                        foreach (Vector3 p in Standing())
                            if (nest.Contains(p))
                            {
                                Game.Fx(SiegeFxKind.Burst, CallTint, at, NestRadius, 0.4f);
                                return;
                            }
                        for (int n = 0; n < brood; n++)
                            Game.SpawnEnemy(SiegeEnemyKind.Swarmer, false, SiegeMap.Keep(at + Quaternion.Euler(0f, 360f * n / brood, 0f) * Vector3.forward * 0.6f, 0.5f));
                    },
                });
            }
        }
    }
}
