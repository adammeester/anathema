using Anathema.Combat;
using UnityEngine;

namespace Anathema.Abilities
{
    // For abilities that pass over walls (Warp Step, Winged Escape, Dust Form): finds a landing point along a flight path
    // that isn't inside a wall or pillar, backing off from the intended point if it is. Characters don't count as
    // obstacles. A landing that would leave any part of the body in a wall backs off through it, so the character ends
    // up on the side they came from rather than on top of it.
    public static class LandingSpot
    {
        // Used when the character has no CharacterController.
        const float Radius = 0.4f;
        const float Height = 1.6f;
        // The checked body starts this far above the feet, so the floor itself never counts.
        const float FloorClearance = 0.1f;
        const float Step = 0.5f;

        // 'distance' is the intended flight length from 'from' along 'dir'; returns the usable length (0 if nowhere is clear).
        public static float Clear(Transform self, Vector3 from, Vector3 dir, float distance)
        {
            for (float d = distance; d > 0f; d -= Step)
            {
                // During prep a leap can't carry anyone out of their ready room (over the gate or a wall).
                if (Anathema.Arena.ReadyRoom.LeavesRoomInPrep(from, from + dir * d)) continue;
                if (!Blocked(self, from + dir * d)) return d;
            }
            return 0f;
        }

        static bool Blocked(Transform self, Vector3 pos)
        {
            // The whole body as the character controller sees it (radius plus its skin): a smaller check let a landing
            // overlap a wall's face, and the controller then pushed the character up onto the wall.
            float radius = Radius, bottom = 0f, top = Height;
            if (self.TryGetComponent(out CharacterController cc))
            {
                radius = cc.radius + cc.skinWidth;
                bottom = cc.center.y - cc.height * 0.5f;
                top = cc.center.y + cc.height * 0.5f;
            }
            float low = bottom + FloorClearance + radius;
            float high = Mathf.Max(low, top - radius);
            Vector3 a = pos + Vector3.up * low;
            Vector3 b = pos + Vector3.up * high;
            foreach (Collider c in Physics.OverlapCapsule(a, b, radius, ~0, QueryTriggerInteraction.Ignore))
            {
                if (c.transform.IsChildOf(self) || c.GetComponentInParent<Health>() != null) continue;
                return true;
            }
            return false;
        }
    }
}
