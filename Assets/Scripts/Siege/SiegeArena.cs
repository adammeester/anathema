using System.Collections.Generic;
using UnityEngine;

namespace Anathema.Siege
{
    // Where the arena's own dangers go: walls of beams, the eye of a storm, falling rocks and the lattice. Like the clear ground of
    // a blow on the whole arena (SiegeRefuge), a wall and the eye are laid only where every living player they reach can walk to
    // safety in time.
    public static class SiegeArena
    {
        // --- Walls of beams ---------------------------------------------------------------------------------------------------

        public const float GapWidth = 4.2f;
        public const float WallInterval = 2.4f;                 // seconds between two walls of a volley: about 17 m
        const float Start = SiegeMap.PlazaRadius + 3f;          // before the shrine, just outside the plaza
        const float NearestGap = 3.8f, FurthestGap = 10f;       // from the shrine, so it never stands in the gap
        const float LeastStep = 3.5f, MostStep = 6.5f;          // sideways from one gap to the next
        const float Glance = 0.6f;                              // to see where the next gap is; its light shows as the last wall passes

        // `count` walls crossing the plaza the same way, one after the other. Their gaps are all on one side of the shrine, each a
        // few steps from the one before. False if somebody couldn't make it through all of them.
        public static bool TryWalls(List<Vector3> players, int count, float warning, float interval, System.Random random, out List<HazardSpec> walls)
        {
            const int Tries = 60;
            walls = null;
            float best = -1f;
            for (int i = 0; i < Tries; i++)
            {
                Vector3 way = SiegeRefuge.Turned(random);
                float side = random.Next(2) == 0 ? -1f : 1f, gap = Roll(random, NearestGap, FurthestGap);
                var volley = new List<HazardSpec> { Wall(way, gap * side, warning) };
                float step = Mathf.Min(MostStep, (interval - Glance) * SiegeRefuge.Pace);
                while (volley.Count < count)
                {
                    gap = NextGap(gap, step, random);
                    volley.Add(Wall(way, gap * side, warning));
                }
                float nearest = float.MaxValue;
                bool all = true;
                foreach (Vector3 p in players)
                {
                    all = GetsThrough(volley, p, warning, interval, out float walk);
                    if (!all) break;
                    nearest = Mathf.Min(nearest, walk);
                }
                // Somebody has to be in its way, and preferably nobody in its gap already.
                if (!all || nearest == float.MaxValue || nearest <= best) continue;
                best = nearest;
                walls = volley;
                if (best >= 3f) break;
            }
            return walls != null;
        }

        // Walks somebody from gap to gap, each time to the closest ground in it. A few steps sideways are not always enough: a gap
        // can run down the lane they stand in while the next one misses that lane, and then they have to be out of it in time.
        // Nor may only some of the walls reach them: on the way to a later gap they would run into a wall that had spared them.
        // `first`: how far they have to go to begin with, or endlessly far if no wall reaches them.
        static bool GetsThrough(List<HazardSpec> volley, Vector3 at, float warning, float interval, out float first)
        {
            first = float.MaxValue;
            Vector3 from = at;
            int reach = volley.FindAll(w => Reaches(w, from)).Count;
            if (reach < volley.Count) return reach == 0;
            float free = 0f; // when the last wall went past them
            for (int n = 0; n < volley.Count; n++)
            {
                HazardSpec wall = volley[n];
                var gap = new HazardSpec { Shape = HazardShape.Path, Origin = wall.Origin, Direction = wall.Direction, Length = wall.Length, Width = GapWidth };
                float walk = SiegeRefuge.Nearest(gap, at, out Vector3 ground), shown = n * interval;
                float here = Vector3.Dot(at - wall.Origin, wall.Direction), there = Vector3.Dot(ground - wall.Origin, wall.Direction);
                float comes = shown + warning + Mathf.Max(0f, Mathf.Min(here, there)) / HazardSpec.WallSpeed;
                float sets = n == 0 ? SiegeRefuge.Reaction : Mathf.Max(free, shown) + Glance;
                if (walk > Mathf.Max(0f, comes - sets) * SiegeRefuge.Pace) return false;
                if (n == 0) first = walk;
                if (walk > 0f) at = Vector3.MoveTowards(ground, at, GapWidth * 0.5f - 0.5f); // just inside it
                free = shown + warning + Mathf.Max(0f, Vector3.Dot(at - wall.Origin, wall.Direction)) / HazardSpec.WallSpeed;
            }
            return true;
        }

        static bool Reaches(HazardSpec wall, Vector3 at)
        {
            float ahead = Vector3.Dot(at - wall.Origin, wall.Direction), beside = Vector3.Dot(at - wall.Origin, Vector3.Cross(Vector3.up, wall.Direction));
            return ahead >= -0.5f && ahead <= wall.Length + 0.5f && Mathf.Abs(beside) <= HazardSpec.WallSpan + 0.5f;
        }

        static HazardSpec Wall(Vector3 way, float gap, float warning) => new HazardSpec
        {
            Shape = HazardShape.Wall,
            Origin = SiegeMap.Shrine - way * Start + Vector3.Cross(Vector3.up, way) * gap,
            Direction = way,
            Length = Start * 2f,
            Width = GapWidth,
            Windup = warning,
            Tint = HazardSpec.Danger,
        };

        // Towards the shrine or away from it, whichever leaves more room for the step.
        static float NextGap(float gap, float most, System.Random random)
        {
            float step = Roll(random, Mathf.Min(LeastStep, most), most);
            bool outward = FurthestGap - gap > gap - NearestGap;
            return Mathf.Clamp(outward ? gap + step : gap - step, NearestGap, FurthestGap);
        }

        // --- The eye of the storm -----------------------------------------------------------------------------------------------

        public const float EyeRadius = 5f;
        const float FurthestDrift = 16f, LeastDrift = 7f;

        // A clear circle everyone can reach in time, and a long straight way for it to drift that leads past the shrine rather
        // than over it.
        public static bool TryEye(List<Vector3> players, float warning, System.Random random, out HazardSpec eye)
        {
            if (!SiegeRefuge.TryPlace(at => HazardSpec.Ring(at, EyeRadius, SiegeRefuge.Reach, warning), players, warning, random, out eye)) return false;
            float best = 0f;
            Vector3 way = Vector3.forward, from = eye.Origin;
            for (int i = 0; i < 24; i++)
            {
                Vector3 turned = SiegeRefuge.Turned(random);
                float run = SiegeMap.Run(from, turned, FurthestDrift, 2.5f);
                run = SiegeBossBrain.RunBefore(from, turned, run, SiegeMap.Shrine, SiegeShrine.Radius + 1.5f);
                if (run <= best) continue;
                best = run;
                way = turned;
            }
            if (best < LeastDrift) return false;
            eye = new HazardSpec { Shape = HazardShape.Eye, Origin = from, Direction = way, Length = best, Width = EyeRadius, Windup = warning, Tint = HazardSpec.Ruin };
            return true;
        }

        // --- Rocks -----------------------------------------------------------------------------------------------------------------

        public const float RockRadius = 2.2f;
        const float RockScatter = 13f;

        // One over everybody, and `strays` all over the floor around them. Never so close together that two could hit the same
        // person, so there is always a way out between them.
        public static List<Vector3> Rocks(List<Vector3> players, int strays, System.Random random)
        {
            List<Vector3> points = SiegeBossBrain.BlastPoints(players, 0, random);
            for (int tries = strays * 10; points.Count > 0 && strays > 0 && tries > 0; tries--)
            {
                Vector3 at = players[random.Next(players.Count)] + SiegeRefuge.Turned(random) * (RockScatter * Mathf.Sqrt((float)random.NextDouble()));
                at.y = 0f;
                if (!SiegeMap.Inside(at, 0.5f) || !Apart(points, at, RockRadius * 2f + 0.8f)) continue;
                points.Add(at);
                strays--;
            }
            return points;
        }

        // `count` places on open floor, some way from everybody and from each other.
        public static List<Vector3> Scattered(List<Vector3> players, int count, float from, float to, float apart, System.Random random)
        {
            var points = new List<Vector3>();
            for (int tries = count * 30; players.Count > 0 && count > points.Count && tries > 0; tries--)
            {
                Vector3 at = players[random.Next(players.Count)] + SiegeRefuge.Turned(random) * Roll(random, from, to);
                at.y = 0f;
                if (SiegeRefuge.Roomy(at) && Apart(points, at, apart)) points.Add(at);
            }
            return points;
        }

        static bool Apart(List<Vector3> points, Vector3 at, float distance)
        {
            foreach (Vector3 other in points)
                if ((other - at).sqrMagnitude < distance * distance) return false;
            return true;
        }

        // --- The lattice ------------------------------------------------------------------------------------------------------------

        public const float StripWidth = 3.2f;

        // Every other strip of the plaza, across `way`. The `second` half is exactly the strips the first left out, so the floor
        // that has just been struck is where to go next.
        public static List<HazardSpec> Lattice(Vector3 way, bool second, float windup)
        {
            var strips = new List<HazardSpec>();
            Vector3 right = Vector3.Cross(Vector3.up, way);
            for (int i = -6; i <= 6; i++)
            {
                if (i % 2 == 0 == second) continue;
                float off = i * StripWidth, half = Mathf.Sqrt(Mathf.Max(0f, SiegeMap.PlazaRadius * SiegeMap.PlazaRadius - off * off));
                if (half < 2f) continue;
                strips.Add(HazardSpec.Line(SiegeMap.Shrine + right * off - way * half, way, half * 2f, StripWidth, windup));
            }
            return strips;
        }

        static float Roll(System.Random random, float from, float to) => Mathf.Lerp(from, to, (float)random.NextDouble());
    }
}
