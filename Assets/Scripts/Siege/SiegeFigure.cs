using System.Collections.Generic;
using Anathema.Combat;
using UnityEngine;

namespace Anathema.Siege
{
    // The placeholder bodies of the common enemies. A crowd is mostly these, and as three to five objects each they were most of
    // what it cost to draw one (every object is drawn again for each step of the sun's shadow). So a kind's parts are joined into
    // one mesh, and all kinds share one material whose texture holds a colour per part: all swarmers can be drawn in one go.
    public static class SiegeFigure
    {
        // With "instancing" ticked. A material made in code can't bring that along: a build leaves out what no material in it asks for.
        const string MaterialPath = "Siege/Crowd";

        readonly struct Part
        {
            public readonly PrimitiveType Shape;
            public readonly Color Color;
            public readonly Vector3 Position, Scale;

            public Part(PrimitiveType shape, Color color, Vector3 position, Vector3 scale)
            {
                Shape = shape;
                Color = color;
                Position = position;
                Scale = scale;
            }
        }

        static readonly Color Red = new Color(0.5f, 0.18f, 0.2f), Blue = new Color(0.25f, 0.4f, 0.5f), Brown = new Color(0.45f, 0.3f, 0.2f);

        static readonly Part[] swarmer =
        {
            new Part(PrimitiveType.Capsule, Red, new Vector3(0f, 0.7f, 0f), new Vector3(0.6f, 0.6f, 0.6f)),
            new Part(PrimitiveType.Sphere, Red * 1.4f, new Vector3(0f, 1.35f, 0.1f), Vector3.one * 0.4f),
            new Part(PrimitiveType.Cube, new Color(0.6f, 0.6f, 0.62f), new Vector3(0.35f, 0.8f, 0.45f), new Vector3(0.07f, 0.16f, 0.8f)),
        };

        static readonly Part[] marksman =
        {
            new Part(PrimitiveType.Capsule, Blue, new Vector3(0f, 0.95f, 0f), new Vector3(0.6f, 0.8f, 0.6f)),
            new Part(PrimitiveType.Sphere, Blue * 1.5f, new Vector3(0f, 1.85f, 0f), Vector3.one * 0.42f),
            new Part(PrimitiveType.Cube, new Color(0.12f, 0.12f, 0.14f), new Vector3(0.28f, 1.15f, 0.55f), new Vector3(0.12f, 0.12f, 1.3f)),
        };

        static readonly Part[] brute =
        {
            new Part(PrimitiveType.Cube, Brown, new Vector3(0f, 1.25f, 0f), new Vector3(1.5f, 1.5f, 1f)),
            new Part(PrimitiveType.Cube, Brown * 0.7f, new Vector3(-0.4f, 0.3f, 0f), new Vector3(0.45f, 0.7f, 0.5f)),
            new Part(PrimitiveType.Cube, Brown * 0.7f, new Vector3(0.4f, 0.3f, 0f), new Vector3(0.45f, 0.7f, 0.5f)),
            new Part(PrimitiveType.Sphere, Brown * 1.4f, new Vector3(0f, 2.2f, 0.15f), Vector3.one * 0.55f),
            new Part(PrimitiveType.Cube, new Color(0.3f, 0.3f, 0.33f), new Vector3(0.95f, 1.1f, 0.5f), new Vector3(0.45f, 0.45f, 1.1f)),
        };

        // Puts the body of a common enemy on `body`. Returns its height. That and the radius are what attacks hit and what keeps
        // a crowd apart, so they go by the kind alone: no theme is easier to hit than another.
        public static float Build(SiegeTheme theme, SiegeEnemyKind kind, bool elite, int id, Transform body, out float radius, out string model, out string displayName)
        {
            model = SiegeThemes.ModelOf(theme, kind, elite, id);
            displayName = SiegeThemes.NameOf(model);
            switch (kind)
            {
                case SiegeEnemyKind.Marksman:
                    Show(kind, marksman, body);
                    radius = 0.42f;
                    return 2.1f;
                case SiegeEnemyKind.Brute:
                    Show(kind, brute, body);
                    radius = 0.8f;
                    return 2.6f;
                default:
                    Show(kind, swarmer, body);
                    radius = 0.4f;
                    return 1.6f;
            }
        }

        static readonly Dictionary<SiegeEnemyKind, Mesh> meshes = new Dictionary<SiegeEnemyKind, Mesh>();
        static readonly Dictionary<PrimitiveType, Mesh> shapes = new Dictionary<PrimitiveType, Mesh>();
        static Material material;

        static void Show(SiegeEnemyKind kind, Part[] parts, Transform body)
        {
            if (Net.NetGame.IsDedicated) return;
            if (!meshes.TryGetValue(kind, out Mesh mesh) || mesh == null) meshes[kind] = mesh = Join(kind.ToString(), parts, kind == SiegeEnemyKind.Marksman ? 1 : kind == SiegeEnemyKind.Brute ? 2 : 0);
            if (material == null) material = Paint();
            body.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            body.gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
        }

        // --- Colours: a column of the texture per part, a row per kind ------------------------------------------------------------

        const int Columns = 8, Rows = 4;

        static Material Paint()
        {
            var colors = new Texture2D(Columns, Rows, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "Siege Crowd" };
            int row = 0;
            foreach (Part[] parts in new[] { swarmer, marksman, brute })
            {
                for (int i = 0; i < parts.Length; i++)
                {
                    Color c = parts[i].Color;
                    c.a = 1f;
                    colors.SetPixel(i, row, c);
                }
                row++;
            }
            colors.Apply();
            return new Material(Resources.Load<Material>(MaterialPath)) { mainTexture = colors };
        }

        static Mesh Join(string name, Part[] parts, int row)
        {
            var points = new List<Vector3>();
            var normals = new List<Vector3>();
            var paint = new List<Vector2>();
            var corners = new List<int>();
            for (int i = 0; i < parts.Length; i++)
            {
                Mesh shape = ShapeOf(parts[i].Shape);
                Matrix4x4 place = Matrix4x4.TRS(parts[i].Position, Quaternion.identity, parts[i].Scale), turn = place.inverse.transpose;
                int first = points.Count;
                foreach (Vector3 p in shape.vertices) points.Add(place.MultiplyPoint3x4(p));
                foreach (Vector3 n in shape.normals) normals.Add(turn.MultiplyVector(n).normalized);
                foreach (int c in shape.triangles) corners.Add(first + c);
                while (paint.Count < points.Count) paint.Add(new Vector2((i + 0.5f) / Columns, (row + 0.5f) / Rows));
            }
            var mesh = new Mesh { name = "Siege " + name };
            mesh.SetVertices(points);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, paint);
            mesh.SetTriangles(corners, 0);
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            return mesh;
        }

        static Mesh ShapeOf(PrimitiveType shape)
        {
            if (shapes.TryGetValue(shape, out Mesh known) && known != null) return known;
            GameObject go = GameObject.CreatePrimitive(shape);
            Mesh mesh = go.GetComponent<MeshFilter>().sharedMesh;
            go.SetActive(false); // Destroy only lands at the end of the frame
            Object.Destroy(go);
            return shapes[shape] = mesh;
        }
    }
}
