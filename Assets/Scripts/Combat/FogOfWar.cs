using System.Collections.Generic;
using Anathema.CameraRig;
using Anathema.Net;
using UnityEngine;
using UnityEngine.Rendering;

namespace Anathema.Combat
{
    // Line-of-sight fog of war, Battlerite style. Purely a view on this machine: nothing here changes what hits what.
    //
    // Your team shares one sight: you and every living teammate see out to SightRange until a wall, pillar or other solid
    // scenery blocks the line (the same blockers that stop shots: colliders without Health, tall enough to reach eye height).
    // "Characters" are everything with Health that isn't a structure: players, and offline the practice-arena dummies
    // (enemies) and training allies (teammates, who share their sight like players do).
    // - Enemy characters nobody on your team can see are not drawn: every renderer on them (body, bars, weapon, status
    //   effects) is switched off with Renderer.forceRenderingOff (so it never fights the code that toggles `enabled`:
    //   Stealthed, the Respawner), their lights stop lighting anything and their floating name tag is dropped (NetGame).
    //   Projectiles, telegraphs and ground effects they leave in the world stay visible, as in Battlerite.
    // - The floor your team can't see is shaded: each viewer casts a fan of rays (one per degree plus a pair grazing each
    //   corner and pillar edge, so shadow edges are exact), with feathered rims and penumbra strips for soft edges. The
    //   darkness goes through the framebuffer's alpha (Resources/Shaders/FogOfWar.shader explains the three draws). It
    //   follows the smoothed model, not the 60 Hz movement steps.
    // An enemy standing within RevealRadius of a viewer is always seen (someone hugging the far side of a thin pillar).
    // While your own character is dead you see what your living teammates see; with none left the fog lifts.
    // Offline your character is whoever the camera follows.
    [DefaultExecutionOrder(1000)] // after PlayerMovement has placed the smoothed models for this frame
    public class FogOfWar : MonoBehaviour
    {
        public static bool Enabled = true;

        public const float SightRange = 45f;
        public const float EyeHeight = 1.3f;
        public const float RevealRadius = 1.5f;
        // After the last ray that reached an enemy, they stay drawn this long, so a body brushing a pillar edge doesn't flicker.
        const float Linger = 0.15f;
        // Fan rays per viewer (one per degree).
        const int Rays = 360;
        // Each fan ray runs this far past the wall it hits, so the foot of the wall isn't shaded.
        const float WallBleed = 0.25f;
        // The shading sits just above the floor and its painted cracks (top at about 0.075), under every telegraph.
        const float FloorY = 0.09f;
        const float ShadeRadius = 90f;
        static readonly Color ShadeColor = new Color(0.01f, 0.01f, 0.03f, 0.6f);

        static FogOfWar instance;
        static readonly HashSet<GameObject> HiddenSet = new HashSet<GameObject>();

        readonly Dictionary<Collider, bool> blocksSight = new Dictionary<Collider, bool>();
        readonly Dictionary<GameObject, float> lastSeen = new Dictionary<GameObject, float>();
        readonly Dictionary<Light, int> mutedLights = new Dictionary<Light, int>();
        readonly List<Transform> viewers = new List<Transform>();
        readonly List<Transform> teamViewers = new List<Transform>();
        readonly List<GameObject> scratch = new List<GameObject>();
        static readonly RaycastHit[] Hits = new RaycastHit[24];

        Mesh sightMesh;
        Material clearMaterial;
        Material sightMaterial;
        Material shadeMaterial;
        Mesh shadeMesh;
        readonly List<Vector3> sightVerts = new List<Vector3>();
        readonly List<int> sightTris = new List<int>();

        // True when `target` is an enemy character this machine's team can't see, so it is not drawn here.
        public static bool HiddenHere(GameObject target) => target != null && HiddenSet.Contains(target);

        // True when `target` is an enemy of `team` that abilities picking their own targets from the caster (nearest
        // enemy, everyone in range) must skip: stealthed, or a character no living member of `team` has a line of sight
        // to. Bounces (Chain Lightning's jumps, Brood Fly's split) use Stealthed.HiddenFrom instead: once something has
        // landed it carries on to enemies in the fog.
        // Unlike HiddenHere it doesn't depend on who is watching, so every machine (the server included) gives about
        // the same answer. With no living character on `team` the fog check passes.
        public static bool HiddenFrom(GameObject target, int team)
        {
            if (Stealthed.HiddenFrom(target, team)) return true;
            if (!Enabled || instance == null || target == null || !target.TryGetComponent(out Health h)) return false;
            if (h.Structure || h.IsDead || h.Team == team) return false;

            instance.ListCharacters();
            List<Transform> eyes = instance.teamViewers;
            eyes.Clear();
            foreach (Health c in instance.characters)
                if (c != null && c.Team == team && !c.IsDead) eyes.Add(c.transform);
            return eyes.Count > 0 && !instance.Sees(ViewPos(target.transform), eyes);
        }

        // True when nothing solid stands between the two points (characters don't block sight).
        public static bool ClearLine(Vector3 from, Vector3 to) => instance == null || instance.Clear(from, to);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (instance != null) return;
            var go = new GameObject("Fog Of War") { hideFlags = HideFlags.HideInHierarchy };
            DontDestroyOnLoad(go);
            instance = go.AddComponent<FogOfWar>();
        }

        void Awake()
        {
            Shader shader = Shader.Find("Anathema/FogOfWar");
            if (shader != null)
            {
                clearMaterial = FogMaterial(shader, 2980, BlendMode.One, BlendMode.Zero, BlendOp.Add, ColorWriteMask.Alpha);
                sightMaterial = FogMaterial(shader, 2981, BlendMode.One, BlendMode.One, BlendOp.Min, ColorWriteMask.Alpha);
                shadeMaterial = FogMaterial(shader, 2982, BlendMode.DstAlpha, BlendMode.OneMinusDstAlpha, BlendOp.Add,
                    ColorWriteMask.Red | ColorWriteMask.Green | ColorWriteMask.Blue);
            }
            else Debug.LogWarning("FogOfWar: shader missing, the floor won't be shaded (enemies are still hidden).");

            sightMesh = new Mesh { name = "Fog Sight", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            sightMesh.MarkDynamic();
            shadeMesh = BuildDisc(ShadeRadius, 96);
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
        }

        void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
        {
            blocksSight.Clear();
            blockersListed = float.NegativeInfinity;
            charactersListed = float.NegativeInfinity;
        }

        void LateUpdate()
        {
            // Which colliders block sight is cached; dropped now and then so destroyed scenery (scene swaps) doesn't pile up.
            if (Time.frameCount % 600 == 0) blocksSight.Clear();

            int viewerTeam = -1;
            if (!Enabled || !CollectViewers(out viewerTeam))
            {
                RevealAll();
                return;
            }

            UpdateEnemies(viewerTeam);
            DrawFog();
        }

        // ---- Who is looking ------------------------------------------------------------------------------------------

        // Every character in the scene: players, practice-arena dummies, training allies (anything with Health that isn't
        // a structure). Listed now and then; players spawned in between are picked up from NetPlayer.All every frame.
        readonly List<Health> characters = new List<Health>();
        float charactersListed = float.NegativeInfinity;
        const float CharacterRelist = 1f;

        void ListCharacters()
        {
            if (Time.unscaledTime - charactersListed >= CharacterRelist)
            {
                charactersListed = Time.unscaledTime;
                characters.Clear();
                foreach (Health h in FindObjectsByType<Health>())
                    if (!h.Structure) characters.Add(h);
            }
            foreach (NetPlayer p in NetPlayer.All)
                if (p != null && p.Health != null && !characters.Contains(p.Health)) characters.Add(p.Health);
        }

        bool CollectViewers(out int team)
        {
            viewers.Clear();
            team = -1;
            ListCharacters();

            // Online, your own character; offline, whoever the camera follows.
            Health me = NetPlayer.Local != null ? NetPlayer.Local.Health : null;
            if (me == null)
            {
                var cam = Camera.main != null ? Camera.main.GetComponent<TopDownCamera>() : null;
                if (cam != null && cam.Target != null) cam.Target.TryGetComponent(out me);
            }
            if (me == null) return false;

            team = me.Team;
            foreach (Health h in characters)
                if (h != null && h.Team == team && !h.IsDead) viewers.Add(h.transform);
            return viewers.Count > 0; // everyone on the team is down: no fog
        }

        // ---- Enemies -------------------------------------------------------------------------------------------------

        void UpdateEnemies(int team)
        {
            float now = Time.time;
            foreach (Health h in characters)
            {
                if (h == null) continue;
                GameObject go = h.gameObject;
                bool hide = false;
                if (h.Team != team && !h.IsDead)
                {
                    if (Sees(ViewPos(go.transform), viewers)) lastSeen[go] = now;
                    hide = !lastSeen.TryGetValue(go, out float seen) || now - seen > Linger;
                }
                SetHidden(go, hide);
            }

            // Characters that left (disconnects, scene changes).
            scratch.Clear();
            foreach (GameObject go in HiddenSet) if (go == null) scratch.Add(go);
            foreach (GameObject go in scratch) HiddenSet.Remove(go);
        }

        bool Sees(Vector3 target, List<Transform> from)
        {
            Vector3 chest = target + Vector3.up * EyeHeight;
            foreach (Transform v in from)
            {
                Vector3 eye = ViewPos(v) + Vector3.up * EyeHeight;
                Vector3 to = chest - eye;
                to.y = 0f;
                float d = to.magnitude;
                if (d <= RevealRadius) return true;
                if (d > SightRange) continue;

                // The middle of the body and both shoulders: half a body poking out from cover is enough.
                Vector3 side = Vector3.Cross(Vector3.up, to / d) * 0.45f;
                if (Clear(eye, chest) || Clear(eye, chest + side) || Clear(eye, chest - side)) return true;
            }
            return false;
        }

        void SetHidden(GameObject go, bool hide)
        {
            if (hide)
            {
                HiddenSet.Add(go);
                // Every frame: effects can be parented to the character at any moment (a stun's stars, a wind-up orb).
                foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = true;
                foreach (Light l in go.GetComponentsInChildren<Light>(true))
                {
                    if (mutedLights.ContainsKey(l)) continue;
                    mutedLights[l] = l.cullingMask;
                    l.cullingMask = 0;
                }
            }
            else if (HiddenSet.Remove(go))
            {
                foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = false;
                foreach (Light l in go.GetComponentsInChildren<Light>(true))
                {
                    if (!mutedLights.TryGetValue(l, out int mask)) continue;
                    l.cullingMask = mask;
                    mutedLights.Remove(l);
                }
            }
        }

        void RevealAll()
        {
            if (HiddenSet.Count > 0)
            {
                scratch.Clear();
                scratch.AddRange(HiddenSet);
                foreach (GameObject go in scratch)
                {
                    if (go != null) SetHidden(go, false);
                    else HiddenSet.Remove(go);
                }
            }
            lastSeen.Clear();
        }

        // ---- Sight lines ---------------------------------------------------------------------------------------------

        bool Clear(Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            float length = d.magnitude;
            if (length < 0.001f) return true;
            return !FirstBlock(from, d / length, length, out _);
        }

        // Where a character is drawn this frame. The local player's character steps at the movement tick and only its
        // model is smoothed in between; following the steps would make the fog judder while walking.
        static Vector3 ViewPos(Transform t) =>
            t.TryGetComponent(out Anathema.Player.PlayerMovement m) ? m.SmoothedPosition : t.position;

        // The nearest solid blocker along the ray, if any.
        bool FirstBlock(Vector3 from, Vector3 dir, float length, out float distance)
        {
            distance = length;
            // Usually the nearest thing hit is scenery or nothing; only look past it when it's a character.
            if (!Physics.Raycast(from, dir, out RaycastHit first, length, ~0, QueryTriggerInteraction.Ignore)) return false;
            if (BlocksSight(first.collider))
            {
                distance = first.distance;
                return true;
            }
            bool found = false;
            int n = Physics.RaycastNonAlloc(from, dir, Hits, length, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                if (Hits[i].distance >= distance || !BlocksSight(Hits[i].collider)) continue;
                distance = Hits[i].distance;
                found = true;
            }
            return found;
        }

        // Scenery blocks sight; characters (anything with Health: players, dummies, a Living Wall) and their proxy
        // colliders don't.
        bool BlocksSight(Collider c)
        {
            if (blocksSight.TryGetValue(c, out bool blocks)) return blocks;
            blocks = c.GetComponentInParent<Health>() == null && c.GetComponentInParent<CharacterController>() == null;
            blocksSight[c] = blocks;
            return blocks;
        }

        // ---- Shading -------------------------------------------------------------------------------------------------

        // Solid scenery, listed now and then (caskets get destroyed, scenes swap). Besides the regular rays, the fan casts
        // a pair of rays just either side of every box corner and pillar edge in sight, so shadow edges are exact and slide
        // smoothly as a viewer walks instead of snapping from one regular ray to the next.
        readonly List<Collider> blockers = new List<Collider>();
        readonly List<float> angles = new List<float>();
        float blockersListed = float.NegativeInfinity;
        const float BlockerRelist = 2f;
        const float EdgeNudge = 0.0004f; // radians either side of an edge
        const float TwoPi = Mathf.PI * 2f;

        void ListBlockers()
        {
            if (Time.unscaledTime - blockersListed < BlockerRelist) return;
            blockersListed = Time.unscaledTime;
            blockers.Clear();
            foreach (Collider c in FindObjectsByType<Collider>())
                if (!c.isTrigger && BlocksSight(c)) blockers.Add(c);
        }

        void AddEdges(Vector3 eye)
        {
            foreach (Collider c in blockers)
            {
                if (c == null || !c.enabled || !c.gameObject.activeInHierarchy) continue;
                Bounds b = c.bounds;
                if (b.min.y > eye.y || b.max.y < eye.y || b.SqrDistance(eye) > SightRange * SightRange) continue;
                switch (c)
                {
                    case BoxCollider box:
                    {
                        Vector3 h = box.size * 0.5f;
                        for (int i = 0; i < 4; i++)
                        {
                            var local = box.center + new Vector3(i < 2 ? -h.x : h.x, 0f, (i & 1) == 0 ? -h.z : h.z);
                            AddEdge(eye, box.transform.TransformPoint(local));
                        }
                        break;
                    }
                    case CapsuleCollider cap when cap.direction == 1: // upright: pillars, columns (Unity's cylinders)
                    {
                        Vector3 s = cap.transform.lossyScale;
                        AddRound(eye, cap.transform.TransformPoint(cap.center), cap.radius * Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.z)));
                        break;
                    }
                    case SphereCollider sphere:
                    {
                        Vector3 s = sphere.transform.lossyScale;
                        float scale = Mathf.Max(Mathf.Abs(s.x), Mathf.Max(Mathf.Abs(s.y), Mathf.Abs(s.z)));
                        AddRound(eye, sphere.transform.TransformPoint(sphere.center), sphere.radius * scale);
                        break;
                    }
                    default: // mesh colliders and the rest: the corners of their bounds
                        AddEdge(eye, new Vector3(b.min.x, 0f, b.min.z));
                        AddEdge(eye, new Vector3(b.min.x, 0f, b.max.z));
                        AddEdge(eye, new Vector3(b.max.x, 0f, b.min.z));
                        AddEdge(eye, new Vector3(b.max.x, 0f, b.max.z));
                        break;
                }
            }
        }

        void AddEdge(Vector3 eye, Vector3 corner)
        {
            float a = Mathf.Atan2(corner.z - eye.z, corner.x - eye.x);
            AddAngle(a - EdgeNudge);
            AddAngle(a + EdgeNudge);
        }

        // The two lines from the eye that graze a round blocker.
        void AddRound(Vector3 eye, Vector3 centre, float radius)
        {
            float dx = centre.x - eye.x, dz = centre.z - eye.z;
            float d = Mathf.Sqrt(dx * dx + dz * dz);
            if (d <= radius + 0.01f) return;
            float a = Mathf.Atan2(dz, dx);
            float off = Mathf.Asin(radius / d);
            AddAngle(a - off - EdgeNudge);
            AddAngle(a - off + EdgeNudge);
            AddAngle(a + off - EdgeNudge);
            AddAngle(a + off + EdgeNudge);
        }

        void AddAngle(float a)
        {
            a %= TwoPi;
            if (a < 0f) a += TwoPi;
            angles.Add(a);
        }

        // Soft edges: the far rim of the fan fades over Feather metres (mostly behind the wall face, so the floor in front
        // of a wall stays lit), and where one ray stops at a corner and the next runs on, a strip along the shadow's side
        // fades into the shadow, narrow at the corner and widening with distance, like a penumbra.
        const float Feather = 1.4f;
        const float PenumbraMin = 0.15f;
        const float PenumbraGrowth = 0.09f; // extra width per metre past the corner
        const float PenumbraMax = 3f;
        const float EdgeJump = 1f;          // neighbouring rays whose reach differs by more than this have a shadow edge between them
        readonly List<Color32> sightColors = new List<Color32>();
        readonly List<float> reaches = new List<float>();
        static readonly Color32 Seen = new Color32(255, 255, 255, 255);
        static readonly Color32 Unseen = new Color32(255, 255, 255, 0);

        void DrawFog()
        {
            if (clearMaterial == null || sightMaterial == null || shadeMaterial == null) return;

            ListBlockers();
            sightVerts.Clear();
            sightColors.Clear();
            sightTris.Clear();
            const float step = TwoPi / Rays;
            foreach (Transform v in viewers)
            {
                Vector3 eye = ViewPos(v) + Vector3.up * EyeHeight;
                angles.Clear();
                for (int i = 0; i < Rays; i++) angles.Add(i * step);
                AddEdges(eye);
                angles.Sort();

                int count = angles.Count;
                reaches.Clear();
                foreach (float a in angles)
                {
                    var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    reaches.Add(FirstBlock(eye, dir, SightRange, out float hit) ? Mathf.Min(SightRange, hit + WallBleed) : SightRange);
                }

                // Centre, then an inner (fully seen) and outer (unseen) point per ray.
                int centre = AddVert(eye, Vector3.zero, 0f, Seen);
                for (int i = 0; i < count; i++)
                {
                    Vector3 dir = Dir(angles[i]);
                    float r = reaches[i];
                    float inner = r >= SightRange ? r - Feather : r - Feather * 0.2f;
                    float outer = r >= SightRange ? r : r + Feather * 0.8f;
                    AddVert(eye, dir, Mathf.Max(0f, inner), Seen);
                    AddVert(eye, dir, outer, Unseen);
                }
                for (int i = 0; i < count; i++)
                {
                    int j = (i + 1) % count;
                    int inI = centre + 1 + i * 2, outI = inI + 1;
                    int inJ = centre + 1 + j * 2, outJ = inJ + 1;
                    Tri(centre, inJ, inI);
                    Tri(inI, inJ, outJ);
                    Tri(inI, outJ, outI);

                    // A shadow's side edge between rays i and j: soften it into the shadow.
                    float ri = reaches[i], rj = reaches[j];
                    if (Mathf.Abs(ri - rj) <= EdgeJump) continue;
                    bool iFar = ri > rj;
                    Vector3 farDir = Dir(angles[iFar ? i : j]);
                    Vector3 nearDir = Dir(angles[iFar ? j : i]);
                    float near = Mathf.Min(ri, rj), far = Mathf.Max(ri, rj);
                    var side = new Vector3(-farDir.z, 0f, farDir.x);
                    if (Vector3.Dot(side, nearDir) < 0f) side = -side; // toward the shadow
                    float wNear = PenumbraMin;
                    float wFar = Mathf.Min(PenumbraMax, PenumbraMin + PenumbraGrowth * (far - near));
                    Vector3 c = eye + farDir * near, e = eye + farDir * far;
                    int q = AddPoint(c, Seen);
                    AddPoint(e, Seen);
                    AddPoint(e + side * wFar, Unseen);
                    AddPoint(c + side * wNear, Unseen);
                    Tri(q, q + 1, q + 2);
                    Tri(q, q + 2, q + 3);
                }
            }

            sightMesh.Clear();
            sightMesh.SetVertices(sightVerts);
            sightMesh.SetColors(sightColors);
            sightMesh.SetTriangles(sightTris, 0);
            sightMesh.RecalculateBounds();

            // Darkness into alpha, sight takes it away, then the colour is darkened by what's left. Material queues keep
            // the three in that order and ahead of the game's transparent effects, so telegraphs draw on top of the shade.
            // Only the main camera: portrait and other render-texture cameras stay unshaded.
            Camera cam = Camera.main;
            if (cam == null) return;
            Vector3 middle = ViewPos(viewers[0]);
            Matrix4x4 disc = Matrix4x4.Translate(new Vector3(middle.x, FloorY, middle.z));
            Graphics.DrawMesh(shadeMesh, disc, clearMaterial, 0, cam);
            Graphics.DrawMesh(sightMesh, Matrix4x4.identity, sightMaterial, 0, cam);
            Graphics.DrawMesh(shadeMesh, disc, shadeMaterial, 0, cam);
        }

        static Vector3 Dir(float angle) => new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));

        int AddVert(Vector3 eye, Vector3 dir, float distance, Color32 color) => AddPoint(eye + dir * distance, color);

        int AddPoint(Vector3 p, Color32 color)
        {
            sightVerts.Add(new Vector3(p.x, FloorY, p.z));
            sightColors.Add(color);
            return sightVerts.Count - 1;
        }

        void Tri(int a, int b, int c)
        {
            sightTris.Add(a);
            sightTris.Add(b);
            sightTris.Add(c);
        }

        static Material FogMaterial(Shader shader, int queue, BlendMode src, BlendMode dst, BlendOp op, ColorWriteMask mask)
        {
            var m = new Material(shader) { renderQueue = queue };
            m.SetColor("_Color", ShadeColor);
            m.SetFloat("_Strength", ShadeColor.a);
            m.SetFloat("_SrcBlend", (float)src);
            m.SetFloat("_DstBlend", (float)dst);
            m.SetFloat("_BlendOp", (float)op);
            m.SetFloat("_ColorMask", (float)mask);
            return m;
        }

        static Mesh BuildDisc(float radius, int segments)
        {
            var verts = new Vector3[segments + 1];
            var colors = new Color32[segments + 1];
            var tris = new int[segments * 3];
            verts[0] = Vector3.zero;
            for (int i = 0; i < segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                verts[i + 1] = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius;
                tris[i * 3] = 0;
                tris[i * 3 + 1] = 1 + (i + 1) % segments;
                tris[i * 3 + 2] = 1 + i;
            }
            for (int i = 0; i < colors.Length; i++) colors[i] = Unseen; // full darkness
            var mesh = new Mesh { name = "Fog Shade", vertices = verts, colors32 = colors, triangles = tris };
            mesh.RecalculateBounds();
            return mesh;
        }

        void OnDestroy()
        {
            RevealAll();
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
            if (instance == this) instance = null;
            if (sightMesh != null) Destroy(sightMesh);
            if (shadeMesh != null) Destroy(shadeMesh);
            if (clearMaterial != null) Destroy(clearMaterial);
            if (sightMaterial != null) Destroy(sightMaterial);
            if (shadeMaterial != null) Destroy(shadeMaterial);
        }
    }
}
