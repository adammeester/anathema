using UnityEngine;

namespace Anathema.Siege
{
    // The ground a run is fought on: where everything stands, how enemies find their way, and where the edges are. The scene
    // is built from the same numbers (SiegeSceneBuilder), so the two can't disagree.
    public static class SiegeMap
    {
        public const string Scene = "Versus";

        public static readonly Vector3 Shrine = Vector3.zero;
        public static readonly Vector3 Shop = new Vector3(-7f, 0f, 7f);
        public const float SpawnRing = 5f; // players start (and come back) this far from the shrine

        // --- Lanes ----------------------------------------------------------------------------------------------------------

        public const int Lanes = 3;
        static readonly float[] angles = { 90f, 210f, 330f };

        // Where a lane's enemies appear, on its middle line.
        public static Vector3 Gate(int lane)
        {
            float a = angles[lane] * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 25f;
        }

        public static string LaneName(int lane) => "BREACH";

        // The way an enemy standing in the gate faces.
        public static Vector3 GateFacing(int lane) => (Shrine - Gate(lane)).normalized;

        // --- Finding the way --------------------------------------------------------------------------------------------------

        // The next point to head for on the way from one place to another: the goal itself when nothing stands between.
        public static Vector3 Next(Vector3 from, Vector3 goal) => goal;

        // The nearest place to `p` that a body of this radius can stand on, scenery aside.
        public static Vector3 Keep(Vector3 p, float radius)
        {
            p.y = 0f;
            return p.magnitude > 26.5f ? p.normalized * 26.5f : p;
        }

        // A place worth holding, for the Hold Ground risk.
        public static Vector3 HoldPoint(System.Random random)
        {
            float a = (random.Next(4) * 90f + 45f) * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 12f;
        }
    }
}
