using System.Collections.Generic;
using Anathema.Combat;
using UnityEngine;

namespace Anathema.Siege
{
    // The marks that are objects of their own instead of shapes on the shared sheet (SiegeSheet): a blow that leaves one clear place,
    // and what the arena itself does (SiegeHazard.Lasting). There is hardly ever more than one of them, and they move or change
    // in ways the sheet has no shapes for.
    public partial class SiegeHazard
    {
        Material baseMaterial, fillMaterial, frontMaterial, clearMaterial, edgeMaterial;
        Mesh mesh, frontMesh, clearMesh;
        Transform[] closing; // the red edges that close in on the clear ground

        // A final boss's channel leaves a free circle too, but fills the floor in its own way (Front).
        bool ShowsRefuge => Spec.HasRefuge && !Everywhere;

        // Drawn with all the others. A pool only until it is there, and a wall never: all of that is drawn as it goes.
        bool OnSheet => !ShowsRefuge && Spec.Shape != HazardShape.Wall && !(Spec.Shape == HazardShape.Pool && begun);

        void BuildOwn()
        {
            if (Spec.Shape == HazardShape.Pool)
            {
                // Clear until its warning is over (ShowArena).
                fillMaterial = VisualUtil.UnlitMaterial(Color.clear, 2996);
                mesh = BuildMesh(Spec);
                Layer("Fill", fillMaterial, mesh, 0.01f);
            }
            BuildArena();
            if (ShowsRefuge) BuildRefuge();
        }

        const float ClosesFrom = 12f, EdgeWidth = 0.3f;
        float closingFrom; // where along the clear strip its edges begin

        // The floor turns red but stays readable, the clear ground is lit and outlined, and red edges close in on it: they arrive
        // as the blow does, so the time left can be seen from the clear ground as well as from outside it. Only what is safe is blue.
        void BuildRefuge()
        {
            Color c = Spec.Tint, clear = HazardSpec.Clear;
            baseMaterial = VisualUtil.UnlitMaterial(new Color(c.r, c.g, c.b, 0.12f), 2993);
            fillMaterial = VisualUtil.UnlitMaterial(new Color(c.r, c.g, c.b, 0f), 2994);
            clearMaterial = VisualUtil.UnlitMaterial(new Color(clear.r, clear.g, clear.b, 0.09f), 2994);
            edgeMaterial = VisualUtil.UnlitMaterial(new Color(clear.r, clear.g, clear.b, 0.6f), 2998);
            frontMaterial = VisualUtil.UnlitMaterial(new Color(1f, 0.3f, 0.15f, 0.6f), 2997);
            mesh = BuildMesh(Spec.Shape == HazardShape.Eye ? HazardSpec.Ring(default, Spec.Width, SiegeRefuge.Reach, 0f) : Spec);
            Layer("Area", baseMaterial, mesh, 0f);
            Layer("Fill", fillMaterial, mesh, 0.01f);

            bool lee = Spec.Shape == HazardShape.Lee, path = lee || Spec.Shape == HazardShape.Path;
            float half = Spec.Width * 0.5f, run = lee ? HazardSpec.LeeTo - HazardSpec.LeeFrom : Spec.Length * 2f;
            clearMesh = path ? BuildMesh(HazardSpec.Line(default, Vector3.forward, run, Spec.Width, 0f)) : BuildMesh(HazardSpec.Circle(default, Spec.Width, 0f));
            frontMesh = path ? BuildMesh(HazardSpec.Line(default, Vector3.forward, run, EdgeWidth, 0f)) : BuildMesh(HazardSpec.Ring(default, Spec.Width, Spec.Width + EdgeWidth, 0f));
            Vector3 back = lee ? Vector3.forward * HazardSpec.LeeFrom : path ? Vector3.back * Spec.Length : Vector3.zero;
            closingFrom = back.z;
            Layer("Clear", clearMaterial, clearMesh, 0.01f).localPosition += back;
            foreach (float side in path ? new[] { -1f, 1f } : new[] { 0f }) Layer("Edge", edgeMaterial, frontMesh, 0.02f).localPosition += back + Vector3.right * (half * side);
            closing = new Transform[path ? 2 : 1];
            for (int i = 0; i < closing.Length; i++) closing[i] = Layer("Closing", frontMaterial, frontMesh, 0.03f);
            CloseIn(0f);
        }

        void CloseIn(float t)
        {
            Color c = Spec.Tint;
            fillMaterial.color = new Color(c.r, c.g, c.b, 0.22f * t);
            float away = ClosesFrom * (1f - t);
            if (closing.Length == 2)
                for (int i = 0; i < closing.Length; i++)
                    closing[i].localPosition = new Vector3((Spec.Width * 0.5f + away) * (i == 0 ? -1f : 1f), 0.03f, closingFrom);
            else
            {
                float scale = (Spec.Width + away) / Spec.Width;
                closing[0].localScale = new Vector3(scale, 1f, scale);
            }
        }

        Transform Layer(string layerName, Material material, Mesh shape, float y)
        {
            var go = new GameObject(layerName);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = Vector3.up * y;
            go.AddComponent<MeshFilter>().sharedMesh = shape;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go.transform;
        }

        // Drawn from both sides, so the winding order doesn't matter.
        static Mesh BuildMesh(HazardSpec spec)
        {
            var points = new List<Vector3>();
            var triangles = new List<int>();
            void Quad(int a, int b, int c, int d) => triangles.AddRange(new[] { a, b, c, a, c, d, a, c, b, a, d, c });

            if (spec.Shape == HazardShape.Line)
            {
                float half = spec.Width * 0.5f;
                points.AddRange(new[] { new Vector3(-half, 0f, 0f), new Vector3(-half, 0f, spec.Length), new Vector3(half, 0f, spec.Length), new Vector3(half, 0f, 0f) });
                Quad(0, 1, 2, 3);
            }
            else if (spec.Shape == HazardShape.Path || spec.Shape == HazardShape.Lee)
            {
                if (spec.Shape == HazardShape.Lee)
                {
                    // The strip itself, on this side of the boulder and beyond its shelter.
                    float wide = spec.Width * 0.5f;
                    foreach ((float from, float to) in new[] { (-spec.Length, HazardSpec.LeeFrom), (HazardSpec.LeeTo, spec.Length) })
                    {
                        int first = points.Count;
                        points.AddRange(new[] { new Vector3(-wide, 0f, from), new Vector3(-wide, 0f, to), new Vector3(wide, 0f, to), new Vector3(wide, 0f, from) });
                        Quad(first, first + 1, first + 2, first + 3);
                    }
                }
                // The two parts of the circle either side of the strip.
                const int Steps = 32;
                float half = spec.Width * 0.5f, end = Mathf.Sqrt(spec.Length * spec.Length - half * half);
                foreach (float side in new[] { -1f, 1f })
                    for (int i = 0; i <= Steps; i++)
                    {
                        float z = Mathf.Lerp(-end, end, i / (float)Steps);
                        points.Add(new Vector3(half * side, 0f, z));
                        points.Add(new Vector3(Mathf.Sqrt(Mathf.Max(half * half, spec.Length * spec.Length - z * z)) * side, 0f, z));
                        int n = points.Count;
                        if (i > 0) Quad(n - 4, n - 3, n - 1, n - 2);
                    }
            }
            else
            {
                float degrees = spec.Shape == HazardShape.Cone ? spec.Width : 360f;
                float inner = spec.Shape == HazardShape.Ring ? spec.Width : 0f;
                int steps = Mathf.Max(8, Mathf.CeilToInt(degrees / 8f));
                for (int i = 0; i <= steps; i++)
                {
                    float a = (-degrees * 0.5f + degrees * i / steps) * Mathf.Deg2Rad;
                    var dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                    points.Add(dir * inner);
                    points.Add(dir * spec.Length);
                    if (i > 0) Quad(i * 2 - 2, i * 2 - 1, i * 2 + 1, i * 2);
                }
            }
            var built = new Mesh();
            built.SetVertices(points);
            built.SetTriangles(triangles, 0);
            built.RecalculateBounds();
            return built;
        }

        void OnDestroy()
        {
            DropArena();
            foreach (Object made in new Object[] { mesh, frontMesh, clearMesh, baseMaterial, fillMaterial, frontMaterial, clearMaterial, edgeMaterial })
                if (made != null) Destroy(made);
        }
    }
}
