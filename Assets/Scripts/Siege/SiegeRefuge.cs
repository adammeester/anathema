using System.Collections.Generic;
using Anathema.Combat;
using UnityEngine;

namespace Anathema.Siege
{
    // The one clear place a boss leaves when it strikes the whole arena (SiegeBossBrain.Devastate): a round spot, a path, or the
    // ground behind a boulder.
    // Such a blow takes most of a hero's health, so it is only fair if the clear ground can always be reached: a place is
    // chosen only if every living player can walk there in time, by the way round corners rather than through walls.
    public static class SiegeRefuge
    {
        public const float SpotRadius = 3f, PathWidth = 4.5f, LeeWidth = 4.2f; // room for three champions
        // How far the blow reaches from its clear ground: from anywhere in the plaza, all of the plaza. Someone far out in
        // another lane is outside it.
        public const float Reach = SiegeMap.PlazaRadius * 2f;

        public const float Pace = 4.8f; // the slowest champion's walk, with no dash or leap
        public const float Reaction = 1f; // to see it, find the clear ground, and get past whatever stands in the way
        const float Stir = 3f;        // how far everyone should have to go, where the arena allows it
        const float Within = 0.5f;    // nobody stops right on the edge
        const float Elbow = 1.5f;     // floor and clear air round the place chosen, so it is never mostly wall or shrine

        public static HazardSpec Spot(Vector3 clear, float windup) => HazardSpec.Ring(clear, SpotRadius, Reach, windup).Tinted(HazardSpec.Ruin);
        public static HazardSpec Path(Vector3 clear, Vector3 direction, float windup) =>
            new HazardSpec { Shape = HazardShape.Path, Origin = clear, Direction = direction, Length = Reach, Width = PathWidth, Windup = windup, Tint = HazardSpec.Ruin };

        // `clear` is the middle of the sheltered ground: the boulder drops between it and `against`, which the blow comes from.
        public static HazardSpec Lee(Vector3 clear, Vector3 against, float windup)
        {
            Vector3 away = clear - against;
            away.y = 0f;
            away = away.sqrMagnitude > 0.01f ? away.normalized : Vector3.forward;
            return new HazardSpec { Shape = HazardShape.Lee, Origin = clear - away * ((HazardSpec.LeeFrom + HazardSpec.LeeTo) * 0.5f), Direction = away, Length = Reach, Width = LeeWidth, Windup = windup, Tint = HazardSpec.Ruin };
        }

        // How far someone can be from the clear ground and still make it.
        public static float WalkIn(float warning) => Mathf.Max(0f, warning - Reaction) * Pace;

        // Picks a random place for the clear ground that everybody can reach within `warning` seconds, and that nobody is
        // standing on yet if there is one. False if the players are too far apart for any.
        public static bool TryPlace(bool path, List<Vector3> players, float warning, System.Random random, out HazardSpec spec) =>
            TryPlace(at => path ? Path(at, Turned(random), warning) : Spot(at, warning), players, warning, random, out spec);

        // The same for any blow of this kind. `make`: the blow that leaves the ground round this place clear, or null if none can.
        public static bool TryPlace(System.Func<Vector3, HazardSpec?> make, List<Vector3> players, float warning, System.Random random, out HazardSpec spec)
        {
            const int Tries = 60;
            spec = default;
            float limit = WalkIn(warning), best = -1f;
            for (int i = 0; i < Tries && players.Count > 0; i++)
            {
                float distance = 4f + (float)random.NextDouble() * 7f;
                Vector3 at = players[random.Next(players.Count)] + Turned(random) * distance;
                at.y = 0f;
                if (!Standable(at, Elbow) || Cluttered(at) || SiegeHazard.Fouled(at, Elbow)) continue;

                if (!(make(at) is HazardSpec candidate)) continue;
                float nearest = float.MaxValue, furthest = 0f;
                foreach (Vector3 p in players)
                {
                    if (Flat(p, at) > Reach + 1f) continue; // it doesn't reach them
                    float walk = Nearest(candidate, p, out _);
                    nearest = Mathf.Min(nearest, walk);
                    furthest = Mathf.Max(furthest, walk);
                    if (furthest > limit) break;
                }
                if (furthest > limit || nearest <= best) continue;
                best = nearest;
                spec = candidate;
                if (best >= Stir) return true;
            }
            return best >= 0f;
        }

        public static Vector3 Turned(System.Random random) => Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f) * Vector3.forward;

        // The nearest clear ground there is room to stand on, and how far it is to walk there: 0 for someone already on it.
        public static float Nearest(HazardSpec spec, Vector3 from, out Vector3 ground)
        {
            from.y = 0f;
            ground = spec.Origin;
            bool lee = spec.Shape == HazardShape.Lee, strip = lee || spec.Shape == HazardShape.Path;
            float edge = (strip ? spec.Width * 0.5f : spec.Width) - Within;
            if (!strip) return Mathf.Max(0f, Walk(from, ground) - edge);

            // Along the middle of the strip, from the point beside `from` outwards both ways, until nothing further can be nearer.
            // Behind a boulder only the middle of its shelter counts, which leaves the same room on all sides.
            const float Step = 1.5f;
            Vector3 along = spec.Direction.normalized;
            float beside = Vector3.Dot(from - spec.Origin, along), best = float.MaxValue;
            if (lee) beside = Mathf.Clamp(beside, HazardSpec.LeeFrom + edge, HazardSpec.LeeTo - edge);
            float across = Flat(from, spec.Origin + along * beside);
            for (float off = 0f; off <= spec.Length * 2f && Mathf.Sqrt(across * across + off * off) < best; off += Step)
                foreach (float side in new[] { 1f, -1f })
                {
                    if (off == 0f && side < 0f || Mathf.Abs(beside + off * side) > spec.Length) continue;
                    if (lee && (beside + off * side < HazardSpec.LeeFrom + edge || beside + off * side > HazardSpec.LeeTo - edge)) continue;
                    Vector3 p = spec.Origin + along * (beside + off * side);
                    if (!Standable(p, 0.6f)) continue;
                    float walk = Walk(from, p);
                    if (walk >= best) continue;
                    best = walk;
                    ground = p;
                }
            return best < float.MaxValue ? Mathf.Max(0f, best - edge) : best;
        }

        // Open floor to stand on, away from the walls, the shrine and anything lying about.
        public static bool Roomy(Vector3 at, float room = Elbow) => Standable(at, room) && !Cluttered(at);

        static bool Standable(Vector3 at, float room) => SiegeMap.Inside(at, room) && Flat(at, SiegeMap.Shrine) >= SiegeShrine.Radius + room;

        // A wall or a fallen drum in the middle of it. Whoever happens to stand there doesn't count.
        static bool Cluttered(Vector3 at)
        {
            foreach (Collider c in Physics.OverlapSphere(at + Vector3.up, 0.8f, ~(1 << SiegeEnemy.Layer), QueryTriggerInteraction.Ignore))
                if (c.GetComponentInParent<Health>() == null) return true;
            return false;
        }

        // The length of the way from one place to another. float.MaxValue if none is found.
        static float Walk(Vector3 from, Vector3 to)
        {
            float walk = 0f;
            for (int corners = 0; corners < 10; corners++)
            {
                Vector3 next = SiegeMap.Next(from, to);
                walk += Flat(from, next);
                if (Flat(next, to) < 0.5f) return walk;
                from = next;
            }
            return float.MaxValue;
        }

        static float Flat(Vector3 a, Vector3 b)
        {
            a.y = b.y = 0f;
            return Vector3.Distance(a, b);
        }
    }
}
