using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Anathema.Siege;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Anathema.EditorTools
{
    // Turns the enemy models in Assets/Art/SiegeEnemies into what Siege's crowds are drawn from (SiegeModel): one mesh with the
    // colours of its materials in its vertices, and a texture with the place of every bone in every frame of its clips. The
    // models themselves stay out of the build. Run it after adding or changing one of them.
    public static class SiegeModelBaker
    {
        const string From = "Assets/Art/SiegeEnemies", To = "Assets/Resources/Siege/Enemies", ShaderPath = "Assets/Resources/Siege/SiegeModel.shader";
        static readonly string[] clipNames = { "Idle", "Move", "Attack", "Death" };
        static readonly string[] socketNames = { "CastPoint", "Bolt.L", "Bolt.R", "Mouth" };

        // How metallic each material is, by the end of its name: an FBX has no place for it that Unity reads. All others are cloth,
        // skin or bone.
        static readonly Dictionary<string, float> metal = new Dictionary<string, float>
        {
            { "Iron", 0.7f }, { "Edge", 0.8f }, { "Brass", 0.76f }, { "Scale", 0.47f }, { "Rib", 0.45f }, { "Chitin", 0.37f }, { "Spur", 0.35f }, { "Crest", 0.2f },
        };

        // The models have up to 32,000 triangles, most of them in rivets and teeth a few pixels wide from the game's camera. Sixty of
        // them are drawn at once, and again for the shadows.
        const int MostTriangles = 11600;

        [MenuItem("Anathema/Bake Siege Enemy Models")]
        public static void BakeAll()
        {
            Directory.CreateDirectory(To);
            Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
            foreach (string path in Directory.GetFiles(From, "*.fbx", SearchOption.AllDirectories).Select(p => p.Replace('\\', '/')).OrderBy(p => p)) Bake(path, shader);
            AssetDatabase.SaveAssets();
        }

        // Unity.exe -batchmode -quit -projectPath <path> -executeMethod Anathema.EditorTools.SiegeModelBaker.BakeBatch
        public static void BakeBatch() => BakeAll();

        static void Import(string path)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            if (importer.isReadable && importer.animationType == ModelImporterAnimationType.Generic && !importer.optimizeGameObjects
                && importer.animationCompression == ModelImporterAnimationCompression.Off && importer.importTangents == ModelImporterTangents.None) return;
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.importAnimation = true;
            importer.optimizeGameObjects = false;
            importer.animationCompression = ModelImporterAnimationCompression.Off;
            importer.importNormals = ModelImporterNormals.Import;
            importer.importTangents = ModelImporterTangents.None;
            importer.importCameras = importer.importLights = false;
            importer.isReadable = true;
            importer.SaveAndReimport();
        }

        static void Bake(string path, Shader shader)
        {
            Import(path);
            string name = Path.GetFileNameWithoutExtension(path);
            GameObject go = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));
            try
            {
                go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                go.transform.localScale = Vector3.one;
                var skin = go.GetComponentInChildren<SkinnedMeshRenderer>();
                List<AnimationClip> clips = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__")).ToList();
                Transform[] bones = skin.bones;
                Matrix4x4[] binds = skin.sharedMesh.bindposes;

                // Every frame of every clip, one after the other: from the mesh as it was modelled to where that bone has it.
                var frames = new List<Matrix4x4[]>();
                var rows = new SiegeModel.Clip[clipNames.Length];
                var sockets = new List<SiegeModel.Socket>();
                for (int c = 0; c < clipNames.Length; c++)
                {
                    AnimationClip clip = clips.FirstOrDefault(x => x.name.EndsWith(clipNames[c]));
                    if (clip == null)
                    {
                        if (c != SiegeModel.Death) throw new InvalidOperationException($"{path} has no {clipNames[c]}: {string.Join(", ", clips.Select(x => x.name))}");
                        continue;
                    }
                    int steps = Mathf.RoundToInt(clip.length * SiegeModel.Fps);
                    rows[c] = new SiegeModel.Clip { First = frames.Count, Last = frames.Count + steps };
                    for (int f = 0; f <= steps; f++)
                    {
                        clip.SampleAnimation(go, Mathf.Min(f / SiegeModel.Fps, clip.length));
                        frames.Add(bones.Select((b, i) => go.transform.worldToLocalMatrix * b.localToWorldMatrix * binds[i]).ToArray());
                        if (c == SiegeModel.Attack && f == Mathf.RoundToInt(SiegeModel.Impact * SiegeModel.Fps))
                            foreach (Transform t in go.GetComponentsInChildren<Transform>())
                                if (socketNames.Contains(t.name)) sockets.Add(new SiegeModel.Socket { Name = t.name, AtImpact = t.position });
                    }
                }

                // The mesh is kept as it stands in the first frame, and the texture says how each bone has moved since. That way
                // it is in metres and upright whatever the file was, and looks right in the inspector.
                Matrix4x4[] rest = frames[0];
                Matrix4x4[] back = rest.Select(m => m.inverse).ToArray();
                frames = frames.Select(f => f.Select((m, i) => m * back[i]).ToArray()).ToList();

                Mesh mesh = Join(name, skin, rest, out Vector3[] points, out int[] boneOf);
                int before = Enumerable.Range(0, skin.sharedMesh.subMeshCount).Sum(s => (int)skin.sharedMesh.GetIndexCount(s)) / 3;
                float height = points.Max(p => p.y);
                mesh.bounds = Reach(points, boneOf, frames, rows);
                bool walks = bones.Any(b => System.Text.RegularExpressions.Regex.IsMatch(b.name, "Foot|Paw|^Leg")); // a floating one only trails its staff
                float stride = walks ? Stride(points, boneOf, frames, rows[SiegeModel.Move], height) : 0f;

                Texture2D texture = Write(name, frames);
                string asset = $"{To}/{name}.asset";
                // Filled in again rather than made anew, so that its id, and those of its parts, stay the same.
                var model = AssetDatabase.LoadAssetAtPath<SiegeModel>(asset);
                if (model == null)
                {
                    model = ScriptableObject.CreateInstance<SiegeModel>();
                    AssetDatabase.CreateAsset(model, asset);
                }
                model.Mesh = Keep(model.Mesh, mesh, model);
                texture = Keep(model.Material != null ? (Texture2D)model.Material.GetTexture("_Bones") : null, texture, model);
                if (model.Material == null)
                {
                    model.Material = new Material(shader) { name = name };
                    AssetDatabase.AddObjectToAsset(model.Material, model);
                }
                model.Material.shader = shader;
                model.Material.enableInstancing = true; // asked for by an asset, or a build would leave those variants out
                model.Material.SetTexture("_Bones", texture);
                model.Height = height;
                model.Stride = stride;
                model.Clips = rows;
                model.Sockets = sockets.ToArray();
                EditorUtility.SetDirty(model.Material);
                EditorUtility.SetDirty(model);
                Bounds b = new Bounds(points[0], Vector3.zero);
                foreach (Vector3 p in points) b.Encapsulate(p);
                Debug.Log($"[bake] {name}: {before} -> {model.Mesh.GetIndexCount(0) / 3} triangles, {model.Mesh.vertexCount} vertices, {bones.Length} bones, {frames.Count} frames, height {height:0.00}, stride {stride:0.00}, z {b.min.z:0.00}..{b.max.z:0.00}, y from {b.min.y:0.00}, sockets {string.Join(" ", sockets.Select(s => s.Name + s.AtImpact))}");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        static T Keep<T>(T old, T made, SiegeModel owner) where T : UnityEngine.Object
        {
            if (old == null)
            {
                AssetDatabase.AddObjectToAsset(made, owner);
                return made;
            }
            EditorUtility.CopySerialized(made, old);
            EditorUtility.SetDirty(old);
            UnityEngine.Object.DestroyImmediate(made);
            return old;
        }

        // One part, with the colour of each material in its vertices, and beside it the bone, how metallic and smooth it is, and
        // how much it glows. `all` and `boneOf`: every point of the model as it was, to measure it by.
        static Mesh Join(string name, SkinnedMeshRenderer skin, Matrix4x4[] rest, out Vector3[] all, out int[] boneOf)
        {
            Mesh source = skin.sharedMesh;
            Vector3[] points = source.vertices, normals = source.normals;
            BoneWeight[] weights = source.boneWeights;

            var outPoints = new List<Vector3>();
            var outNormals = new List<Vector3>();
            var outColors = new List<Color32>();
            var outExtra = new List<Vector4>();
            var corners = new List<int>();
            for (int s = 0; s < source.subMeshCount; s++)
            {
                Material m = skin.sharedMaterials[s];
                Color color = m.color.gamma; // the files hold linear colours, the game draws in gamma space
                Color glowing = m.IsKeywordEnabled("_EMISSION") || m.HasProperty("_EmissionColor") ? m.GetColor("_EmissionColor") : Color.black;
                bool glows = glowing.maxColorComponent > 0.05f;
                float metallic = metal.TryGetValue(m.name.Substring(m.name.LastIndexOf('_') + 1), out float known) ? known : 0.1f, smooth = m.HasProperty("_Glossiness") ? m.GetFloat("_Glossiness") : 0.5f;
                color.a = 1f;
                var moved = new Dictionary<int, int>();
                foreach (int corner in source.GetIndices(s))
                {
                    if (!moved.TryGetValue(corner, out int at))
                    {
                        moved[corner] = at = outPoints.Count;
                        int bone = weights[corner].boneIndex0;
                        outPoints.Add(rest[bone].MultiplyPoint3x4(points[corner]));
                        outNormals.Add(rest[bone].inverse.transpose.MultiplyVector(normals[corner]).normalized);
                        outColors.Add(color);
                        outExtra.Add(new Vector4(bone, metallic, smooth, glows ? 1f : 0f));
                    }
                    corners.Add(at);
                }
            }

            var full = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            full.SetVertices(outPoints);
            full.SetNormals(outNormals);
            full.SetTriangles(corners, 0);
            corners = Simpler(full, corners);
            UnityEngine.Object.DestroyImmediate(full);

            // Only the vertices that are left.
            var kept = new Dictionary<int, int>();
            var order = new List<int>();
            for (int i = 0; i < corners.Count; i++)
            {
                if (!kept.TryGetValue(corners[i], out int at))
                {
                    kept[corners[i]] = at = order.Count;
                    order.Add(corners[i]);
                }
                corners[i] = at;
            }
            all = outPoints.ToArray();
            boneOf = outExtra.Select(e => (int)e.x).ToArray();

            var mesh = new Mesh { name = name };
            var layout = new[]
            {
                new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
                new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4),
                new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float16, 4),
            };
            mesh.SetVertexBufferParams(order.Count, layout);
            mesh.SetVertices(order.Select(i => outPoints[i]).ToList());
            mesh.SetNormals(order.Select(i => outNormals[i]).ToList());
            mesh.SetColors(order.Select(i => outColors[i]).ToList());
            mesh.SetUVs(0, order.Select(i => outExtra[i]).ToList());
            mesh.SetTriangles(corners, 0);
            mesh.Optimize();
            return mesh;
        }

        // Unity's own levels of detail for meshes, of which the first that is simple enough becomes the model.
        static List<int> Simpler(Mesh full, List<int> corners)
        {
            if (corners.Count / 3 <= MostTriangles) return corners;
            MeshLodUtility.GenerateMeshLods(full, -1);
            int[] all = full.GetIndices(0, 0);
            Debug.Log($"[bake] {full.name} levels: {string.Join(" ", Enumerable.Range(0, full.lodCount).Select(l => full.GetIndexCount(0, l) / 3))}");
            for (int level = 0; level < full.lodCount; level++)
            {
                int[] found = full.GetIndices(0, level);
                if (found.Length / 3 > MostTriangles) continue;
                return found.ToList();
            }
            Debug.LogWarning($"[bake] {full.name}: no simpler level found among {full.lodCount}");
            return all.ToList();
        }

        // Everything it can reach in any clip, so it isn't left out while an arm is still on screen.
        static Bounds Reach(Vector3[] points, int[] boneOf, List<Matrix4x4[]> frames, SiegeModel.Clip[] rows)
        {
            var bounds = new Bounds(points[0], Vector3.zero);
            for (int f = 0; f < frames.Count; f += 2)
                for (int i = 0; i < points.Length; i += 3) bounds.Encapsulate(frames[f][boneOf[i]].MultiplyPoint3x4(points[i]));
            bounds.Expand(0.1f);
            return bounds;
        }

        // How far the ground goes by in one cycle: whatever is on the floor is carried back by that much.
        static float Stride(Vector3[] points, int[] boneOf, List<Matrix4x4[]> frames, SiegeModel.Clip move, float height)
        {
            var speeds = new List<float>();
            for (int f = move.First; f < move.Last; f++)
                for (int i = 0; i < points.Length; i++)
                {
                    Vector3 a = frames[f][boneOf[i]].MultiplyPoint3x4(points[i]), b = frames[f + 1][boneOf[i]].MultiplyPoint3x4(points[i]);
                    if (a.y < 0.02f * height && b.y < 0.02f * height) speeds.Add(a.z - b.z);
                }
            if (speeds.Count == 0) return 0f;
            // Not the average: a foot is slow as it is set down and taken up.
            speeds.Sort();
            float stride = speeds[speeds.Count * 4 / 5] * (move.Last - move.First);
            return Mathf.Max(0f, stride);
        }

        static Texture2D Write(string name, List<Matrix4x4[]> frames)
        {
            int bones = frames[0].Length;
            var texture = new Texture2D(bones * 3, frames.Count, TextureFormat.RGBAHalf, false, true) { name = name + " Bones", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color[bones * 3 * frames.Count];
            for (int f = 0; f < frames.Count; f++)
                for (int b = 0; b < bones; b++)
                    for (int r = 0; r < 3; r++) pixels[(f * bones + b) * 3 + r] = frames[f][b].GetRow(r);
            texture.SetPixels(pixels);
            texture.Apply(false, false);
            return texture;
        }
    }
}
