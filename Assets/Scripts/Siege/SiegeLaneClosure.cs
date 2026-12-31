using Anathema.Combat;
using Anathema.Net;
using UnityEngine;

namespace Anathema.Siege
{
    // What shows from the plaza that a lane is closed for the rest of the run, since its ruined gate is far out of view: its fires
    // go out (SiegeLanes.Darken), and two crossed bars lie on the floor of its mouth. Only to be seen: a gate warden still has to
    // come out of there, and players may walk in. Each machine shows its own, from the run's state.
    public sealed class SiegeLaneClosure : MonoBehaviour
    {
        static readonly Color Steel = new Color(0.62f, 0.64f, 0.68f, 0.85f);
        static Mesh bars;
        static Material material;

        int lane;
        public bool Closed { get; private set; }

        // The middle of the bars, where the HUD writes that the lane is closed.
        public static Vector3 Mouth(int lane) => SiegeMap.Path(lane)[1].normalized * SiegeMap.PlazaRadius;

        public static SiegeLaneClosure Build(int lane, Transform parent)
        {
            var go = new GameObject("Closed Lane " + lane);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(Mouth(lane), Quaternion.LookRotation(Mouth(lane)));
            var closure = go.AddComponent<SiegeLaneClosure>();
            closure.lane = lane;
            if (!NetGame.IsDedicated)
            {
                if (bars == null) bars = BuildBars();
                if (material == null) material = VisualUtil.UnlitMaterial(Steel, 2970); // under marked attacks, over the light on the floor
                go.AddComponent<MeshFilter>().sharedMesh = bars;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = material;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            go.SetActive(false);
            return closure;
        }

        public void Show(bool closed)
        {
            if (closed == Closed) return;
            Closed = closed;
            gameObject.SetActive(closed);
            if (NetGame.IsDedicated) return;
            SiegeLanes map = FindAnyObjectByType<SiegeLanes>();
            if (map != null) map.Darken(lane, closed);
        }

        // A cross from wall to wall between two beams.
        static Mesh BuildBars()
        {
            const float Half = SiegeMap.LaneWidth * 0.5f - 0.4f, Deep = 1.9f, Wide = 0.28f, Y = 0.09f; // under marked attacks
            var points = new Vector3[16];
            var triangles = new int[24];
            int n = 0;
            void Bar(Vector3 from, Vector3 to)
            {
                Vector3 across = Vector3.Cross(Vector3.up, (to - from).normalized) * Wide;
                int p = n * 4, t = n * 6;
                points[p] = from - across;
                points[p + 1] = to - across;
                points[p + 2] = to + across;
                points[p + 3] = from + across;
                new[] { p, p + 1, p + 2, p, p + 2, p + 3 }.CopyTo(triangles, t);
                n++;
            }
            Bar(new Vector3(-Half, Y, -Deep), new Vector3(Half, Y, Deep));
            Bar(new Vector3(-Half, Y, Deep), new Vector3(Half, Y, -Deep));
            Bar(new Vector3(-Half, Y, -Deep), new Vector3(Half, Y, -Deep));
            Bar(new Vector3(-Half, Y, Deep), new Vector3(Half, Y, Deep));
            var mesh = new Mesh { name = "Siege Closed Lane", vertices = points, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
