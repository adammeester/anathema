using UnityEngine;

namespace Anathema.Siege
{
    // Where everybody stands, copied out once a frame as plain numbers. Every enemy asks about all the others every frame, and
    // asking sixty objects for their transforms sixty times over was a third of what a crowd on the march cost.
    // Server only: elsewhere enemies follow the snapshots.
    public static class SiegeCrowd
    {
        struct Body
        {
            public SiegeEnemy Enemy;
            public float X, Z, Radius;
            public int Weight;
            public bool Claims; // on its way to a place in a ring round somebody ...
            public bool Waits;  // ... or behind that ring for want of one
            public float ClaimX, ClaimZ;
            public float GoalX, GoalZ; // whoever it is after
        }

        // How far apart two enemies keep, on top of touching: on the move, and side by side in a ring.
        const float Spacing = 0.15f, Elbow = 0.05f;

        static Body[] bodies = new Body[128];
        static int[] near = new int[128];
        static int count, frame = -1;

        static void Refresh()
        {
            if (frame == Time.frameCount) return;
            frame = Time.frameCount;
            int was = count;
            count = 0;
            foreach (SiegeEnemy e in SiegeEnemy.All)
                if (e != null && !e.Health.IsDead) Add(e);
            for (int i = count; i < was; i++) bodies[i] = default; // holds on to nobody who is gone
        }

        static void Add(SiegeEnemy e)
        {
            if (count == bodies.Length)
            {
                System.Array.Resize(ref bodies, count * 2);
                System.Array.Resize(ref near, count * 2);
            }
            e.Slot = count++;
            bodies[e.Slot].Enemy = e;
            bodies[e.Slot].Radius = e.Radius;
            bodies[e.Slot].Weight = e.Weight;
            Write(e);
        }

        static void Write(SiegeEnemy e)
        {
            ref Body me = ref bodies[e.Slot];
            Vector3 at = e.transform.position;
            me.X = at.x;
            me.Z = at.z;
            me.Claims = e.HasPlace;
            me.Waits = e.Waiting;
            me.ClaimX = e.Place.x;
            me.ClaimZ = e.Place.z;
            me.GoalX = e.Goal.x;
            me.GoalZ = e.Goal.z;
        }

        // Its own entry. Whoever joined since the frame began is added.
        static int IndexOf(SiegeEnemy e)
        {
            Refresh();
            if (e.Slot >= count || !ReferenceEquals(bodies[e.Slot].Enemy, e)) Add(e);
            return e.Slot;
        }

        // It has moved, or changed its mind about where to stand: the ones after it this frame go by that.
        public static void Moved(SiegeEnemy e)
        {
            IndexOf(e);
            Write(e);
        }

        public enum Pressed { No, ByEarlier, ByHeavier }

        // Fell since the frame began. Asked only of the few that would matter.
        static bool Gone(in Body body) => body.Enemy.Health.IsDead;

        // Away from everybody closer than there should be room between two, the more so the closer. Somebody who stands only
        // minds being stood on, so a ring at rest stays at rest. A brute isn't moved by anything lighter, which yields to it.
        // `from`: whether one of them has the better right to the spot.
        public static Vector3 Apart(SiegeEnemy e, bool standing, out Pressed from)
        {
            from = Pressed.No;
            int index = IndexOf(e);
            Body me = bodies[index];
            float x = 0f, z = 0f;
            for (int i = 0; i < count; i++)
            {
                ref Body other = ref bodies[i];
                if (i == index || other.Weight < me.Weight) continue;
                bool yields = other.Weight > me.Weight;
                float dx = me.X - other.X, dz = me.Z - other.Z, room = me.Radius + other.Radius + (!standing ? Spacing : yields ? Elbow : 0f);
                float square = dx * dx + dz * dz;
                if (square >= room * room || Gone(other)) continue;
                float distance = Mathf.Sqrt(square), push = (1f - distance / room) * (yields ? 2f : 1f);
                if (yields) from = Pressed.ByHeavier;
                else if (from == Pressed.No && i < index && distance < 0.6f * room) from = Pressed.ByEarlier;
                if (distance > 0.01f)
                {
                    x += dx / distance * push;
                    z += dz / distance * push;
                }
                else
                {
                    // On the very same spot: each its own way.
                    float a = index * 2.4f;
                    x += Mathf.Cos(a) * push;
                    z += Mathf.Sin(a) * push;
                }
            }
            return new Vector3(x, 0f, z);
        }

        // Up against another enemy that is closer to where this one is going. `gap`: how far away still counts as up against it.
        public static bool Queueing(SiegeEnemy e, Vector3 goal, float gap)
        {
            int index = IndexOf(e);
            Body me = bodies[index];
            float mine = Square(goal.x - me.X, goal.z - me.Z);
            for (int i = 0; i < count; i++)
            {
                ref Body other = ref bodies[i];
                if (i == index || other.Weight < me.Weight) continue; // it goes through those
                float room = me.Radius + other.Radius + gap;
                if (Square(other.X - me.X, other.Z - me.Z) < room * room && Square(goal.x - other.X, goal.z - other.Z) < mine && !Gone(other)) return true;
            }
            return false;
        }

        // --- Places in a ring -------------------------------------------------------------------------------------------------

        // The nearest place `far` from `goal` with room for this one, as an angle to go round the goal from where it is now.
        // Taken is any place where somebody stands or is on the way to. One that somebody else who waits for a place in the
        // same ring is clearly nearer to is left to them, so a gap is filled from behind and not by a race from all sides. `Usable`: the floor there.
        public static bool FindPlace(SiegeEnemy e, Vector3 goal, float far, System.Func<Vector3, bool> usable, out float turn)
        {
            const float Step = 5f; // degrees: 0.2 m round the shrine, so little room is wasted between two
            int index = IndexOf(e);
            Body me = bodies[index];

            // Only these can be in the way of any place in the ring.
            int close = 0;
            for (int i = 0; i < count; i++)
            {
                ref Body other = ref bodies[i];
                if (i == index || other.Weight < me.Weight) continue;
                float reach = far + me.Radius + other.Radius + Elbow;
                float x = other.Claims ? other.ClaimX : other.X, z = other.Claims ? other.ClaimZ : other.Z;
                if (Square(x - goal.x, z - goal.z) < reach * reach && !Gone(other)) near[close++] = i;
            }

            Vector3 side = new Vector3(me.X - goal.x, 0f, me.Z - goal.z);
            side = side.sqrMagnitude > 0.0001f ? side.normalized : Vector3.forward;
            for (int i = 0; i <= (int)(360f / Step); i++)
            {
                turn = (i + 1) / 2 * (i % 2 == 0 ? -Step : Step);
                Vector3 place = goal + Quaternion.Euler(0f, turn, 0f) * side * far;
                if (!Taken(place, me, close) && !NearerToAnother(place, index, goal) && usable(place)) return true;
            }
            turn = 0f;
            return false;
        }

        // Whether the place it is on its way to is still its own.
        public static bool StillFree(SiegeEnemy e, Vector3 place)
        {
            int index = IndexOf(e);
            Body me = bodies[index];
            for (int i = 0; i < count; i++)
            {
                ref Body other = ref bodies[i];
                if (i == index || other.Weight < me.Weight || other.Claims || other.Waits) continue;
                float room = me.Radius + other.Radius;
                if (Square(place.x - other.X, place.z - other.Z) < room * room && !Gone(other)) return false;
            }
            return true;
        }

        static bool Taken(Vector3 place, in Body me, int close)
        {
            for (int k = 0; k < close; k++)
            {
                ref Body other = ref bodies[near[k]];
                float room = me.Radius + other.Radius + Elbow;
                if (Square(place.x - (other.Claims ? other.ClaimX : other.X), place.z - (other.Claims ? other.ClaimZ : other.Z)) < room * room) return true;
            }
            return false;
        }

        static bool NearerToAnother(Vector3 place, int index, Vector3 goal)
        {
            float mine = Mathf.Sqrt(Square(place.x - bodies[index].X, place.z - bodies[index].Z)) - 1f;
            if (mine <= 0f) return false;
            for (int i = 0; i < count; i++)
            {
                ref Body other = ref bodies[i];
                if (i != index && other.Waits && other.Weight == bodies[index].Weight && Square(goal.x - other.GoalX, goal.z - other.GoalZ) < 1f && Square(place.x - other.X, place.z - other.Z) < mine * mine && !Gone(other)) return true;
            }
            return false;
        }

        static float Square(float x, float z) => x * x + z * z;
    }
}
