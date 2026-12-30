using System.Collections.Generic;
using Anathema.Combat;
using UnityEngine;

namespace Anathema.Siege
{
    // Flat coloured shapes gathered anew every frame and drawn as one mesh. What stands round a crowd (marked ground, health
    // bars, bursts) is hundreds of small shapes, and as objects with a material each they cost more than the crowd itself.
    // They are drawn in the order they are added. Its materials show both sides, so the winding order doesn't matter.
    public sealed class SiegeSheet
    {
        readonly List<Vector3> points = new List<Vector3>();
        readonly List<Color32> colors = new List<Color32>();
        readonly List<int> corners = new List<int>();
        readonly Mesh mesh;
        readonly Material material;
        readonly MeshRenderer shown;

        public SiegeSheet(string name, Transform parent, Material drawnWith)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            material = drawnWith;
            mesh = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; // no crowd is too big for it
            mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            shown = go.AddComponent<MeshRenderer>();
            shown.sharedMaterial = material;
            shown.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            shown.receiveShadows = false;
            shown.enabled = false;
        }

        public int Point(Vector3 at, Color32 color)
        {
            points.Add(at);
            colors.Add(color);
            return points.Count - 1;
        }

        public void Triangle(int a, int b, int c)
        {
            corners.Add(a);
            corners.Add(b);
            corners.Add(c);
        }

        // Four corners, in order round the edge.
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color32 color)
        {
            int first = Point(a, color);
            Point(b, color);
            Point(c, color);
            Point(d, color);
            Four(first, first + 1, first + 2, first + 3);
        }

        // The same between points added before.
        public void Four(int a, int b, int c, int d)
        {
            Triangle(a, b, c);
            Triangle(a, c, d);
        }

        // Joins two pairs of points, each added one after the other.
        public void Strip(int from, int to) => Four(from, from + 1, to + 1, to);

        // A flat disc, a slice of one `degrees` wide round `forward`, or what is left of either without its middle (`inner`).
        public void Fan(Vector3 centre, Vector3 forward, float degrees, float inner, float outer, Color32 color)
        {
            int steps = Mathf.Max(8, Mathf.CeilToInt(degrees / 8f));
            float start = Mathf.Atan2(forward.x, forward.z) - degrees * 0.5f * Mathf.Deg2Rad, step = degrees * Mathf.Deg2Rad / steps;
            int middle = inner > 0f ? -1 : Point(centre, color), before = 0;
            for (int i = 0; i <= steps; i++)
            {
                float a = start + step * i;
                var way = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                int at = Point(centre + way * outer, color);
                if (middle < 0) Point(centre + way * inner, color);
                if (i > 0)
                {
                    if (middle < 0) Strip(before, at);
                    else Triangle(middle, before, at);
                }
                before = at;
            }
        }

        // The strength of a colour drawn once that looks as if it had been drawn twice, one side showing through the other. The
        // marks and shards used to be made that way, and how strong they look is how they are read.
        public static float BothSides(float alpha) => 1f - (1f - alpha) * (1f - alpha);

        // Shows what was added since the last time, and nothing of what was there before.
        public void Show()
        {
            bool any = corners.Count > 0;
            if (any)
            {
                mesh.Clear(true);
                mesh.SetVertices(points);
                mesh.SetColors(colors);
                mesh.SetTriangles(corners, 0, false);
                mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 400f); // always in view: working it out costs more than drawing it
            }
            if (shown.enabled != any) shown.enabled = any;
            points.Clear();
            colors.Clear();
            corners.Clear();
        }

        public void Destroy()
        {
            Object.Destroy(mesh);
            Object.Destroy(material);
        }
    }

    // Everything that is drawn round the bodies of a fight, on every machine with a screen: marked ground, effects and the
    // enemies' health bars. Made when the first of them turns up, and gone with the scene.
    [DefaultExecutionOrder(1000)] // once everybody, and the camera, is where they will be drawn
    public class SiegeCanvas : MonoBehaviour
    {
        static SiegeCanvas current;

        SiegeSheet crowdArea, crowdFill, marks, effects, bars;

        public static void Ensure()
        {
            if (current == null && !Net.NetGame.IsDedicated) current = new GameObject("Siege Canvas").AddComponent<SiegeCanvas>();
        }

        // The floor's glow at an open gate is at 2990. A swarmer's mark is under every other, and bars are over everything.
        void Awake()
        {
            crowdArea = new SiegeSheet("Crowd Marks", transform, OncePerSpot(2991, 64));
            crowdFill = new SiegeSheet("Crowd Marks Filling", transform, OncePerSpot(2992, 128));
            marks = new SiegeSheet("Marks", transform, VisualUtil.UnlitMaterial(Color.white, 2995));
            effects = new SiegeSheet("Effects", transform, VisualUtil.UnlitMaterial(Color.white, 3000));
            bars = new SiegeSheet("Health Bars", transform, VisualUtil.UnlitMaterial(Color.white, 3001));
        }

        static Material OncePerSpot(int queue, int bit)
        {
            Shader shader = Shader.Find("Anathema/SiegeMark");
            if (shader == null) return VisualUtil.UnlitMaterial(Color.white, queue);
            var material = new Material(shader) { renderQueue = queue };
            material.SetFloat("_Bit", bit);
            return material;
        }

        void LateUpdate()
        {
            Camera camera = Camera.main;
            Transform view = camera != null ? camera.transform : null;
            SiegeHazard.Draw(crowdArea, crowdFill, marks);
            SiegeFx.Draw(effects, view);
            SiegeBars.Draw(bars, view);
            crowdArea.Show();
            crowdFill.Show();
            marks.Show();
            effects.Show();
            bars.Show();
        }

        void OnDestroy()
        {
            foreach (SiegeSheet sheet in new[] { crowdArea, crowdFill, marks, effects, bars }) sheet?.Destroy();
            if (current == this) SiegeFx.Clear();
        }
    }
}
