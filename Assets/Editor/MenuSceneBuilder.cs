using System.Collections.Generic;
using Anathema.Arena;
using Anathema.Net;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Anathema.EditorTools
{
    // Builds the Menu scene: the menus' camera and, behind everything they draw, one of the arenas (MenuBackdrop pans the camera
    // round it). It is built into the scene instead of loaded at run time, so Netcode's scene management never hears of it.
    //
    // Only the look of the arena is kept. What can be seen of its objects is merged into a few meshes per part of the map, saved
    // inside the scene, and the objects are thrown away with their colliders and scripts; its lights and servo-skulls are all
    // that stay as they were. So there is nothing in the scene that could act on a match, and it costs no more to draw than the
    // arena in a match does, though the camera sees much more of it at once.
    public static class MenuSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/" + NetGame.MenuScene + ".unity";

        // The Crucible: seen from low down its forge towers and pouring crucibles fill the skyline, and its iron, brass and embers
        // are the menus' own colours. (MenuBackdrop's pan clears everything in it; look at the pan again after a change.)
        const int Arena = ArenaSceneBuilder.MapCrucible;
        static readonly string[] MatchScenes = { "Versus", "Versus_Shrine", "Versus_Crucible", "Versus_Hoarfrost" }; // by map

        // Side of the squares the arena is merged by: small enough that no piece is lit by more lights than are drawn properly.
        const float Part = 15f;
        const int Swatches = 32; // the most colours an arena may use
        // Ground wider than this lies under the whole arena and out to the horizon.
        const float Horizon = 100f;

        [MenuItem("Anathema/Rebuild Menu Scene")]
        public static void Build()
        {
            // Run from the command line, Unity starts in an untitled scene, and none can be made beside that.
            if (Application.isBatchMode) EditorSceneManager.OpenScene(ScenePath);
            Scene previous = SceneManager.GetActiveScene();
            BuildScene();
            if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
            AssetDatabase.SaveAssets();
        }

        // Built beside whatever is open, which is left untouched.
        internal static void BuildScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);

            // ArenaAtmosphere sets the haze when the game runs. It is saved switched on here because a build leaves out whatever no
            // scene uses: without this there is no haze in it, and the ground behind the menus ends in a hard line.
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;

            ArenaSceneBuilder.CreateLight(Arena);
            ArenaSceneBuilder.CreateArena(Arena);
            Light sun = null;
            var arena = new GameObject("Arena").transform;
            Merge(scene, arena);
            foreach (Light light in arena.GetComponentsInChildren<Light>())
                if (light.type == LightType.Directional) sun = light;
            arena.gameObject.SetActive(false); // switched on by MenuBackdrop

            var cameraObject = new GameObject("Main Camera") { tag = "MainCamera" };
            var camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.06f, 0.03f, 0.03f);
            camera.farClipPlane = 200f;
            cameraObject.AddComponent<AudioListener>();

            new GameObject("Menu").AddComponent<MenuBootstrap>();
            new GameObject("Backdrop").AddComponent<MenuBackdrop>().Configure(arena.gameObject, MatchScenes[Arena], sun, camera);

            // A scene that is open can't be written over, so the new one takes its place.
            Scene open = SceneManager.GetSceneByPath(ScenePath);
            bool wasOpen = open.IsValid() && open.isLoaded;
            if (wasOpen) EditorSceneManager.CloseScene(open, true);
            EditorSceneManager.SaveScene(scene, ScenePath);
            if (!wasOpen) EditorSceneManager.CloseScene(scene, true);
        }

        // Moves the look of everything in the scene to `arena` and deletes the rest.
        static void Merge(Scene scene, Transform arena)
        {
            var pieces = new Dictionary<(Material material, Vector2Int part, bool shadow), Piece>();
            GameObject[] built = scene.GetRootGameObjects();
            foreach (GameObject root in built)
            {
                if (root.transform == arena) continue;
                foreach (ServoSkull skull in root.GetComponentsInChildren<ServoSkull>()) skull.transform.SetParent(arena, true); // they move
                foreach (Light light in root.GetComponentsInChildren<Light>())
                    if (light.transform != root.transform) light.transform.SetParent(arena, true);
            }
            // Materials with nothing but a colour of their own are drawn as one, which takes the colours from a strip of pixels.
            var paint = new Material(Shader.Find("Standard")) { name = "Paint" };
            var colors = new List<Color>();
            Renderer ground = null;
            foreach (GameObject root in built)
                foreach (MeshRenderer shown in root.GetComponentsInChildren<MeshRenderer>())
                    if (shown.bounds.size.x > Horizon && (ground == null || shown.bounds.max.y > ground.bounds.max.y)) ground = shown;
            int wide = 0;
            foreach (GameObject root in built)
            {
                if (root == null || root.transform == arena || root.transform.IsChildOf(arena)) continue;
                foreach (MeshRenderer shown in root.GetComponentsInChildren<MeshRenderer>())
                {
                    if (shown.bounds.size.x > Horizon && shown != ground) continue; // covered by the uppermost
                    Material material = shown.sharedMaterial;
                    bool lit = material.shader.name == "Standard";
                    if (shown.bounds.size.x > Horizon)
                    {
                        // From down here the ground is seen to the horizon: it has to reach further, and into the haze, which the
                        // unlit material doesn't know.
                        Vector3 scale = shown.transform.localScale;
                        shown.transform.localScale = new Vector3(scale.x * 2.5f, scale.y, scale.z * 2.5f);
                        if (!lit) material = new Material(Shader.Find("Unlit/Color")) { name = material.name + " Hazy", color = material.color };
                    }
                    int swatch = -1;
                    if (lit && material.mainTexture == null && material.GetFloat("_Glossiness") == paint.GetFloat("_Glossiness") && material.GetFloat("_Metallic") == paint.GetFloat("_Metallic"))
                    {
                        if (!colors.Contains(material.color)) colors.Add(material.color);
                        swatch = colors.IndexOf(material.color);
                        material = paint;
                    }
                    Bounds bounds = shown.bounds;
                    Vector2Int part = bounds.size.x > Part * 2f ? new Vector2Int(1000, wide++)
                        : new Vector2Int(Mathf.FloorToInt(bounds.center.x / Part), Mathf.FloorToInt(bounds.center.z / Part));
                    // What lies flat on the floor has no shadow to see, and only its upper side shows.
                    bool flat = lit && bounds.max.y < 0.3f, shadow = lit && !flat && shown.shadowCastingMode != ShadowCastingMode.Off;
                    if (!pieces.TryGetValue((material, part, shadow), out Piece piece)) pieces[(material, part, shadow)] = piece = new Piece();
                    piece.Add(shown.GetComponent<MeshFilter>().sharedMesh, shown.transform.localToWorldMatrix, flat, swatch);
                }
            }

            var strip = new Texture2D(Swatches, 1, TextureFormat.RGBA32, false) { name = "Paint", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            colors.AddRange(new Color[Swatches - colors.Count]);
            strip.SetPixels(colors.ToArray());
            strip.Apply();
            paint.mainTexture = strip;

            foreach (var p in pieces)
            {
                Material material = p.Key.material;
                bool lit = material.shader.name == "Standard";
                var go = new GameObject(material.name);
                go.transform.SetParent(arena, false);
                go.AddComponent<MeshFilter>().sharedMesh = p.Value.ToMesh(material.name, lit, material.mainTexture != null);
                var shown = go.AddComponent<MeshRenderer>();
                shown.sharedMaterial = material;
                shown.shadowCastingMode = p.Key.shadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
                shown.receiveShadows = lit;
            }

            foreach (GameObject root in built)
            {
                if (root == null || root.transform == arena || root.transform.IsChildOf(arena)) continue;
                if (root.TryGetComponent(out Light _)) root.transform.SetParent(arena, true); // the sun, and lights of their own
                else Object.DestroyImmediate(root);
            }
        }

        // One mesh made of many, without the sides the camera can't see: it is above everything, so nothing shows from below.
        sealed class Piece
        {
            readonly List<Vector3> corners = new List<Vector3>(), normals = new List<Vector3>();
            readonly List<Vector2> uvs = new List<Vector2>();
            readonly List<int> triangles = new List<int>();

            // With a `swatch` all of it takes that colour of the strip.
            public void Add(Mesh mesh, Matrix4x4 place, bool topOnly, int swatch)
            {
                Vector3[] from = mesh.vertices, facing = mesh.normals;
                Vector2[] uv = mesh.uv;
                int[] sides = mesh.triangles;
                Matrix4x4 turn = place.inverse.transpose;
                var taken = new Dictionary<int, int>();
                for (int i = 0; i < sides.Length; i += 3)
                {
                    Vector3 a = place.MultiplyPoint3x4(from[sides[i]]), b = place.MultiplyPoint3x4(from[sides[i + 1]]), c = place.MultiplyPoint3x4(from[sides[i + 2]]);
                    float up = Vector3.Cross(b - a, c - a).normalized.y;
                    if (up < -0.95f || (topOnly && up < 0.5f)) continue;
                    for (int k = i; k < i + 3; k++)
                    {
                        if (!taken.TryGetValue(sides[k], out int index))
                        {
                            taken[sides[k]] = index = corners.Count;
                            corners.Add(place.MultiplyPoint3x4(from[sides[k]]));
                            normals.Add(turn.MultiplyVector(facing[sides[k]]).normalized);
                            uvs.Add(swatch < 0 ? uv[sides[k]] : new Vector2((swatch + 0.5f) / Swatches, 0.5f));
                        }
                        triangles.Add(index);
                    }
                }
            }

            public Mesh ToMesh(string name, bool lit, bool textured)
            {
                var mesh = new Mesh { name = name, indexFormat = corners.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                mesh.SetVertices(corners);
                if (lit) mesh.SetNormals(normals);
                if (textured) mesh.SetUVs(0, uvs);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateBounds();
                return mesh;
            }
        }
    }
}
