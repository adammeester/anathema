using System.Collections.Generic;
using UnityEngine;

namespace Anathema.Siege
{
    // The ground a run is fought on: a round plaza with the shrine in its middle, up to three walled lanes leading out to the gates
    // the enemy comes through, and the merchant's room off its side. Everything beyond is a drop. The scene is built from the
    // same numbers (SiegeSceneBuilder), so what players see and what enemies walk on can't disagree.
    //
    // Angles are in degrees, anticlockwise from the right-hand side of the screen: 90 is the top, away from the camera.
    public static class SiegeMap
    {
        public const string Scene = "Siege";

        public static readonly Vector3 Shrine = Vector3.zero;
        public const float PlazaRadius = 17f;
        public const float SpawnRing = 5f; // players start (and come back) this far from the shrine

        // --- The shop -------------------------------------------------------------------------------------------------------

        // A room of its own between the blue and the green lane, off the enemy's way but no shelter from it. It stands square
        // to the screen: customers come in through its right-hand side, and the counter runs along the top, so the merchant
        // looks over it at the camera and nothing tall is ever between the camera and a hero. The floor ends at the counter.
        // Seen from above: x runs to the right, y is the world's z.
        public static readonly Rect ShopRoom = Rect.MinMaxRect(-28.2f, -1.5f, -18.2f, 5.5f);
        public const float ShopBack = 3f; // from the front of the counter to the wall behind the merchant
        // The way in, from well inside the room to well inside the plaza. What shows of it is the short passage between them.
        public static readonly Rect ShopDoor = Rect.MinMaxRect(-22f, -0.5f, -12.5f, 4.5f);
        // Where a customer stands, and which way the counter faces them.
        public static readonly Vector3 Shop = new Vector3(ShopRoom.center.x, 0f, ShopRoom.yMax - 1.3f);
        public static readonly Vector3 ShopFacing = Vector3.back;

        // --- Lanes ----------------------------------------------------------------------------------------------------------

        public const int MaxLanes = 3; // what the scene is built with
        public static int Lanes => SiegeRules.Lanes; // what this run is fought on: always the first of them
        public const float LaneWidth = 9.5f;
        const float Half = LaneWidth * 0.5f;
        const float Straight = 27f, Bent = 24f; // from the shrine to the bend, and on from there to the gate
        const float Mouth = 15f;                // on a lane's middle line, just inside the plaza
        const float GateDepth = 1.8f;           // enemies appear this far in front of the lane's end
        public const float Reach = 53f;         // no floor lies further from the shrine than this

        sealed class Lane
        {
            public string Name;
            public Color Color;
            public Vector3[] Path; // the middle line, from the shrine to the lane's end
        }

        // The two lower lanes bend towards the sides of the screen, which shows more of them at once.
        static readonly Lane[] lanes =
        {
            Lay("BLUE LANE", new Color(0.25f, 0.55f, 1f), 90f, 74f),
            Lay("GREEN LANE", new Color(0.3f, 0.9f, 0.4f), 210f, 194f),
            Lay("GOLD LANE", new Color(1f, 0.85f, 0.25f), 330f, 346f),
        };

        static Lane Lay(string name, Color color, float angle, float bentAngle) => new Lane
        {
            Name = name,
            Color = color,
            Path = new[] { Vector3.zero, Round(angle, Straight), Round(angle, Straight) + Round(bentAngle, Bent) },
        };

        static Vector3 Round(float angle, float distance) =>
            new Vector3(Mathf.Cos(angle * Mathf.Deg2Rad), 0f, Mathf.Sin(angle * Mathf.Deg2Rad)) * distance;

        // The middle line of a lane, from the shrine to its end.
        public static IReadOnlyList<Vector3> Path(int lane) => lanes[lane].Path;

        // Where a lane's enemies appear, on its middle line.
        public static Vector3 Gate(int lane)
        {
            Vector3[] path = lanes[lane].Path;
            return path[path.Length - 1] + GateFacing(lane) * GateDepth;
        }

        // The way an enemy standing in the gate faces: down the lane.
        public static Vector3 GateFacing(int lane)
        {
            Vector3[] path = lanes[lane].Path;
            return (path[path.Length - 2] - path[path.Length - 1]).normalized;
        }

        public static string LaneName(int lane) => lanes[lane].Name;
        public static Color LaneColor(int lane) => lanes[lane].Color;

        // --- Where the floor ends ---------------------------------------------------------------------------------------------

        // How far a point is from the edge of the floor: negative outside. Never more than the real distance, so one can
        // always go that far in any direction.
        static float Room(Vector3 p)
        {
            p.y = 0f;
            int arena = SiegeArenas.At(p);
            if (arena >= 0) return SiegeArenas.Room(arena, p);
            float room = PlazaRadius - p.magnitude;
            for (int i = 0; i < Lanes; i++) // where the others would be there is only the drop
                for (int leg = 0; leg < lanes[i].Path.Length - 1; leg++) room = Mathf.Max(room, RoomInLeg(lanes[i], leg, p));
            // Two at a time: given three or more, Mathf.Max and Min make an array, and a crowd on the march asks this thousands of
            // times a frame.
            return Mathf.Max(room, Mathf.Max(RoomIn(ShopRoom, p), RoomIn(ShopDoor, p)));
        }

        static readonly Rect[] shopFloor = { ShopRoom, ShopDoor };

        static float RoomIn(Rect floor, Vector3 p) =>
            Mathf.Min(Mathf.Min(p.x - floor.xMin, floor.xMax - p.x), Mathf.Min(p.z - floor.yMin, floor.yMax - p.z));

        static float RoomInLeg(Lane lane, int leg, Vector3 p)
        {
            Vector3 from = lane.Path[leg], along = lane.Path[leg + 1] - from;
            float length = along.magnitude;
            along /= length;
            float t = Vector3.Dot(p - from, along);
            bool last = leg == lane.Path.Length - 2;
            float side = (p - from - along * Mathf.Clamp(t, 0f, last ? t : length)).magnitude;
            return last ? Mathf.Min(Half - side, length - t) : Half - side; // the gate end is flat, a bend is round
        }

        // A body of this radius can stand here, scenery aside.
        public static bool Inside(Vector3 p, float radius = 0f) => Room(p) >= radius - 0.01f;

        // The nearest place to `p` that a body of this radius can stand on, scenery aside.
        public static Vector3 Keep(Vector3 p, float radius)
        {
            p.y = 0f;
            if (Inside(p, radius)) return p;
            int arena = SiegeArenas.At(p);
            if (arena >= 0) return SiegeArenas.Keep(arena, p, radius);
            Vector3 best = Vector3.ClampMagnitude(p, PlazaRadius - radius);
            foreach (Rect floor in shopFloor)
            {
                var kept = new Vector3(Mathf.Clamp(p.x, floor.xMin + radius, floor.xMax - radius), 0f, Mathf.Clamp(p.z, floor.yMin + radius, floor.yMax - radius));
                if ((kept - p).sqrMagnitude < (best - p).sqrMagnitude) best = kept;
            }
            for (int i = 0; i < Lanes; i++)
            {
                Lane lane = lanes[i];
                for (int leg = 0; leg < lane.Path.Length - 1; leg++)
                {
                    Vector3 from = lane.Path[leg], along = lane.Path[leg + 1] - from;
                    float length = along.magnitude;
                    along /= length;
                    bool last = leg == lane.Path.Length - 2;
                    float t = Vector3.Dot(p - from, along);
                    Vector3 middle = from + along * Mathf.Clamp(t, 0f, last ? length - radius : length);
                    Vector3 side = p - middle;
                    if (last && t > length - radius) side -= along * Vector3.Dot(side, along);
                    Vector3 kept = middle + Vector3.ClampMagnitude(side, Half - radius);
                    if ((kept - p).sqrMagnitude < (best - p).sqrMagnitude) best = kept;
                }
            }
            return best;
        }

        // How far a body can go in a straight line before it leaves the floor, up to `want`. Scenery aside.
        public static float Run(Vector3 from, Vector3 direction, float want, float radius = 0f)
        {
            float gone = 0f;
            for (float next = 0f; next < want;)
            {
                float room = Room(from + direction * next) - radius;
                if (room < -0.01f) return gone;
                gone = next;
                next += Mathf.Max(room, 0.2f);
            }
            return Room(from + direction * want) - radius < -0.01f ? gone : want;
        }

        // Nothing but floor lies between the two points. (Bodies are at least 0.4 wide, so one pressed against a wall passes.)
        public static bool Open(Vector3 from, Vector3 to)
        {
            Vector3 way = to - from;
            way.y = 0f;
            float distance = way.magnitude;
            return distance < 0.01f || Run(from, way / distance, distance, 0.35f) >= distance;
        }

        // Players: every leap and blink looks for clear ground to land on, and everything round the floor is solid, so nobody
        // should ever end up out there. This is for whatever slips through. It is part of the movement step the owner and the
        // server share, so both put the character back in the same place and nothing is corrected. A leap takes no movement
        // steps, so its landing asks for this itself (Ability.SetAirborne).
        public static void HoldInside(CharacterController body)
        {
            Vector3 at = body.transform.position;
            if (SiegeGame.Current == null || Inside(at)) return;
            Vector3 kept = Keep(at, body.radius);
            kept.y = at.y;
            Player.MovementSim.Place(body, body.transform, kept);
        }

        // --- Finding the way --------------------------------------------------------------------------------------------------

        const float CornerRoom = 1.5f; // walk past corners at this distance: room enough for a boss

        static readonly List<Vector3> route = new List<Vector3>();

        // The next point to head for on the way from one place to another: the goal itself when nothing stands between. The
        // lanes and the shop only meet in the plaza, so the way is known: out of this one, bend by bend, and into the other.
        // Heads for the furthest point of it in plain sight.
        public static Vector3 Next(Vector3 from, Vector3 goal)
        {
            from.y = 0f;
            goal = Keep(goal, 0.4f);
            // An event's arena is one open floor, with no way from it to anywhere else.
            int arena = SiegeArenas.At(from);
            if (arena >= 0) return SiegeArenas.At(goal) == arena ? goal : SiegeArenas.Centre(arena);
            if (Clear(from, goal)) return goal;

            Locate(from, out int here, out int leg);
            Locate(goal, out int there, out int goalLeg);
            route.Clear();
            if (here != there)
            {
                if (here >= 0 && here != InShop)
                {
                    for (int joint = leg; joint > 0; joint--) route.Add(Pass(here, joint, from));
                    route.Add(Pass(here, 0, from));
                }
                if (here == InShop || there == InShop)
                {
                    route.Add(AtDoor(from));
                    route.Add(AtDoor(goal));
                }
                if (there >= 0 && there != InShop)
                    for (int joint = 0; joint <= goalLeg; joint++) route.Add(Pass(there, joint, from));
            }
            else if (here == InShop)
            {
                if (InDoorway(from) || InDoorway(goal))
                {
                    route.Add(AtDoor(from));
                    route.Add(AtDoor(goal));
                }
            }
            else if (here >= 0)
            {
                for (int joint = leg; joint > goalLeg; joint--) route.Add(Pass(here, joint, from));
                for (int joint = leg + 1; joint <= goalLeg; joint++) route.Add(Pass(here, joint, from));
            }

            for (int i = route.Count - 1; i > 0; i--)
                if (Clear(from, route[i])) return route[i];
            return route.Count > 0 ? route[0] : goal;
        }

        const int InShop = MaxLanes; // where Locate finds a point that is in no lane but in the shop

        // Which lane (-1: the plaza) and which straight part of it a point is on.
        static void Locate(Vector3 p, out int lane, out int leg)
        {
            lane = -1;
            leg = 0;
            if (InDoorway(p)) lane = InShop;
            if (InDoorway(p) || p.magnitude <= PlazaRadius) return;
            float best = float.MinValue;
            for (int i = 0; i < Lanes; i++)
                for (int j = 0; j < lanes[i].Path.Length - 1; j++)
                {
                    float room = RoomInLeg(lanes[i], j, p);
                    if (room <= best) continue;
                    best = room;
                    lane = i;
                    leg = j;
                }
            if (RoomIn(ShopRoom, p) > best) lane = InShop;
        }

        // The shop's doorway is square and as deep as its wall. A wide body aimed past one of its four corners would press
        // against the wall beside it for ever, so the way in and out follows a line through the middle of it, between these two
        // ends, and is only left for a straight one that keeps clear of the corners. The outer end is far enough into the plaza
        // to have a clear way from there to anywhere along its edge.
        static readonly float InnerDoor = ShopRoom.xMax - CornerRoom, OuterDoor = PlazaEdge(ShopDoor.yMax) + 2.4f;

        static readonly Vector3[] doorPosts =
        {
            new Vector3(ShopRoom.xMax, 0f, ShopDoor.yMin), new Vector3(ShopRoom.xMax, 0f, ShopDoor.yMax),
            new Vector3(PlazaEdge(ShopDoor.yMin), 0f, ShopDoor.yMin), new Vector3(PlazaEdge(ShopDoor.yMax), 0f, ShopDoor.yMax),
        };

        static float PlazaEdge(float z) => -Mathf.Sqrt(PlazaRadius * PlazaRadius - z * z);

        static bool InDoorway(Vector3 p) => p.x > ShopRoom.xMax && p.x < OuterDoor && p.z >= ShopDoor.yMin && p.z <= ShopDoor.yMax;

        // Where somebody at `p` joins or leaves the line through the doorway.
        static Vector3 AtDoor(Vector3 p)
        {
            float x = InDoorway(p) ? p.x : ShopRoom.Contains(new Vector2(p.x, p.z)) ? InnerDoor : OuterDoor;
            return new Vector3(x, 0f, Mathf.Clamp(p.z, ShopDoor.yMin + CornerRoom, ShopDoor.yMax - CornerRoom));
        }

        // Nothing in between, and no doorpost to catch on. A post that either end stands next to only counts if the way
        // leads closer to it still. Once a way is clear it stays so to its end, or a body would turn back and forth on it.
        static bool Clear(Vector3 from, Vector3 to)
        {
            if (!Open(from, to)) return false;
            foreach (Vector3 post in doorPosts)
            {
                Vector3 way = to - from;
                float along = Mathf.Clamp01(Vector3.Dot(post - from, way) / Mathf.Max(way.sqrMagnitude, 0.0001f));
                float beside = Mathf.Min(Vector3.Distance(from, post), Vector3.Distance(to, post)) - 0.1f;
                if (Vector3.Distance(from + way * along, post) < Mathf.Min(CornerRoom - 0.25f, beside)) return false;
            }
            return true;
        }

        // The point nearest to `from` on the line across a lane at one of its bends (0: at its mouth in the plaza). Enemies
        // keep to their own side of the lane that way, instead of all squeezing through its middle.
        static Vector3 Pass(int lane, int joint, Vector3 from)
        {
            Vector3[] path = lanes[lane].Path;
            Vector3 along = path[joint + 1] - path[joint];
            Vector3 middle = path[joint];
            if (joint == 0) middle = along.normalized * Mouth;
            else along = along.normalized + (path[joint] - path[joint - 1]).normalized;
            Vector3 across = Vector3.Cross(Vector3.up, along).normalized;
            return middle + across * Mathf.Clamp(Vector3.Dot(from - middle, across), CornerRoom - Half, Half - CornerRoom);
        }

        // --- The final bosses -----------------------------------------------------------------------------------------------------

        // Where they appear, and the enemies the last one calls: on the plaza, between two lanes. By then every lane is
        // closed, and nothing comes out of a closed lane. The same places however many lanes the map has.
        public const int FinalePlaces = 3;
        public static Vector3 FinalePlace(int index) => Round(30f + 120f * (index % FinalePlaces), PlazaRadius - 6f); // clear of the cover

        // --- The Hold Ground risk -----------------------------------------------------------------------------------------------

        // A place worth holding: just inside a lane, where its enemies have to pass. `laneMask`: a bit per lane to choose from.
        public static Vector3 HoldPoint(System.Random random, int laneMask = ~0)
        {
            var open = new List<int>();
            for (int i = 0; i < Lanes; i++)
                if ((laneMask & 1 << i) != 0) open.Add(i);
            return lanes[open.Count > 0 ? open[random.Next(open.Count)] : random.Next(Lanes)].Path[1].normalized * (PlazaRadius + 5f);
        }
    }
}
