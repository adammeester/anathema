using System.Collections.Generic;
using Anathema.Combat;
using UnityEngine;

namespace Anathema.Siege
{
    // How a breakable gate looks: iron claws round a core, in the middle of the doorway. The camera looks down from above, so the
    // claws open like a flower, and what matters is seen from the top.
    //
    // Sealed: shut, under a pale plate held by chains. Closed: the plate and chains are gone, the core is dark. Open: wide open, the
    // core burns, and a ring on the floor shows how wide the target is. The gate breaks bit by bit with its health, whatever its
    // state: pieces of the claws come off and cracks spread. Fallen: nothing of it is left but rubble in the doorway.
    public sealed class SiegeGateModel : MonoBehaviour
    {
        static readonly Color Iron = new Color(0.15f, 0.15f, 0.17f), Bronze = new Color(0.46f, 0.37f, 0.23f), Steel = new Color(0.58f, 0.63f, 0.7f);
        static readonly Color Stone = new Color(0.4f, 0.4f, 0.42f), DarkStone = new Color(0.22f, 0.225f, 0.245f); // the city walls'
        static readonly Color Hot = new Color(1f, 0.55f, 0.16f), Ember = new Color(1f, 0.42f, 0.1f), Mark = new Color(1f, 0.88f, 0.5f), Cold = new Color(0.72f, 0.86f, 1f);
        static readonly int Emission = Shader.PropertyToID("_EmissionColor");

        const float CoreHeight = 1.6f, CoreRadius = 0.72f, HingeRadius = 1.05f;
        const float RestTilt = 12f, OpenTilt = 42f; // degrees each claw leans outward; upright when sealed

        // A part that comes off.
        sealed class Piece
        {
            public GameObject Body;
            public float BreaksAt; // share of the gate's health lost
        }

        SiegeGate gate;
        SiegeGateState state = SiegeGateState.Sealed;
        Transform rig, core, halo, mark;
        GameObject seal;
        readonly List<Transform> claws = new List<Transform>();
        readonly List<Piece> pieces = new List<Piece>();
        readonly List<GameObject> litter = new List<GameObject>(); // what has come off, on the floor
        readonly List<GameObject> cracks = new List<GameObject>();
        readonly List<Transform> embers = new List<Transform>(), rubble = new List<Transform>();
        readonly List<Material> materials = new List<Material>();
        Material coreMaterial, haloMaterial, markMaterial, crackMaterial, emberMaterial;
        Light glow;
        float tilt, heat, struckAt = -10f, fellAt = -10f;
        int landed;

        public static SiegeGateModel Build(SiegeGate gate)
        {
            var go = new GameObject("Model");
            go.transform.SetParent(gate.transform, false);
            var model = go.AddComponent<SiegeGateModel>();
            model.gate = gate;
            model.BuildLock(SiegeMap.LaneColor(gate.Lane));
            model.BuildSeal();
            model.BuildGlow();
            model.BuildRubble();
            model.Pose(0f);
            return model;
        }

        // --- Building -----------------------------------------------------------------------------------------------------

        void BuildLock(Color lane)
        {
            rig = new GameObject("Lock").transform;
            rig.SetParent(transform, false);
            rig.localPosition = Vector3.forward * SiegeGate.TargetOut;

            SiegeBody.Part(rig, PrimitiveType.Cylinder, Bronze, new Vector3(0f, 0.07f, 0f), new Vector3(3.1f, 0.07f, 3.1f));
            SiegeBody.Part(rig, PrimitiveType.Cylinder, Iron, new Vector3(0f, 0.09f, 0f), new Vector3(2.75f, 0.09f, 2.75f));
            // What it is fixed to: dark, so the core stands out against the light in the doorway.
            SiegeBody.Part(rig, PrimitiveType.Cube, Iron, new Vector3(0f, 1.6f, -0.62f), new Vector3(2.5f, 3.2f, 0.3f));
            foreach (float side in new[] { -1f, 1f }) SiegeBody.Part(rig, PrimitiveType.Cube, Bronze, new Vector3(side * 1.3f, 1.65f, -0.55f), new Vector3(0.24f, 3.3f, 0.42f));
            SiegeBody.Part(rig, PrimitiveType.Cube, Bronze, new Vector3(0f, 3.25f, -0.55f), new Vector3(2.84f, 0.24f, 0.42f));

            Color accent = Color.Lerp(lane, Iron, 0.35f);
            // Which way they lean, and when their upper and their middle parts come off. The front is left open.
            AddClaw(-60f, 0.15f, 0.5f, accent);
            AddClaw(125f, 0.3f, 0.7f, accent);
            AddClaw(60f, 0.4f, 0.82f, accent);
            AddClaw(-125f, 0.6f, 0.92f, accent);

            var random = new System.Random(5);
            for (int i = 0; i < 6; i++)
            {
                float a = (-75f + 30f * i) * Mathf.Deg2Rad, far = 1.75f + (float)random.NextDouble() * 0.5f;
                litter.Add(SiegeBody.Part(rig, PrimitiveType.Cube, i % 3 == 1 ? Bronze : Iron, new Vector3(Mathf.Sin(a) * far, 0.16f, Mathf.Cos(a) * far),
                    new Vector3(0.28f, 0.16f, 0.5f + 0.25f * (float)random.NextDouble()), new Vector3(8f, random.Next(360), 12f)).gameObject);
            }
        }

        void AddClaw(float angle, float tipBreaks, float middleBreaks, Color accent)
        {
            Quaternion turn = Quaternion.Euler(0f, angle, 0f);
            var hinge = new GameObject("Claw").transform;
            hinge.SetParent(rig, false);
            hinge.localPosition = turn * Vector3.forward * HingeRadius + Vector3.up * 0.18f;
            hinge.localRotation = turn;
            var arm = new GameObject("Arm").transform;
            arm.SetParent(hinge, false);
            claws.Add(arm);

            // From one point to the next as (outward, up), with a ridge along its back.
            GameObject Length(Vector2 from, Vector2 to, float width)
            {
                var part = new GameObject("Piece").transform;
                part.SetParent(arm, false);
                Vector2 middle = (from + to) * 0.5f, way = to - from;
                part.localPosition = new Vector3(0f, middle.y, middle.x);
                part.localRotation = Quaternion.Euler(Mathf.Atan2(way.x, way.y) * Mathf.Rad2Deg, 0f, 0f);
                SiegeBody.Part(part, PrimitiveType.Cube, Iron, Vector3.zero, new Vector3(width, way.magnitude + 0.1f, 0.18f));
                SiegeBody.Part(part, PrimitiveType.Cube, accent, new Vector3(0f, 0f, 0.1f), new Vector3(width * 0.26f, way.magnitude + 0.04f, 0.1f));
                foreach (float side in new[] { -1f, 1f })
                    SiegeBody.Part(part, PrimitiveType.Cube, Bronze, new Vector3(side * width * 0.47f, 0f, 0.03f), new Vector3(0.08f, way.magnitude + 0.08f, 0.2f));
                return part.gameObject;
            }
            Length(Vector2.zero, new Vector2(0.3f, 0.95f), 1f);
            pieces.Add(new Piece { Body = Length(new Vector2(0.3f, 0.95f), new Vector2(0.05f, 1.85f), 0.86f), BreaksAt = middleBreaks });
            pieces.Add(new Piece { Body = Length(new Vector2(0.05f, 1.85f), new Vector2(-0.6f, 2.4f), 0.6f), BreaksAt = tipBreaks });
        }

        void BuildSeal()
        {
            seal = new GameObject("Seal");
            seal.transform.SetParent(rig, false);
            // Turned up towards the camera as much as down the lane, so it is seen as well in the lanes that run across the screen.
            var plate = new GameObject("Plate").transform;
            plate.SetParent(seal.transform, false);
            plate.localPosition = new Vector3(0f, 2.32f, 0.85f); // clear of the claws' tips
            plate.localRotation = Quaternion.Euler(38f, 0f, 0f);
            SiegeBody.Part(plate, PrimitiveType.Cylinder, Iron, Vector3.zero, new Vector3(2.5f, 0.08f, 2.5f));
            SiegeBody.Part(plate, PrimitiveType.Cylinder, Steel, new Vector3(0f, 0.05f, 0f), new Vector3(2.2f, 0.08f, 2.2f));
            foreach (float turn in new[] { 45f, -45f })
                SiegeBody.Part(plate, PrimitiveType.Cube, Iron, new Vector3(0f, 0.17f, 0f), new Vector3(0.34f, 0.14f, 2.5f), new Vector3(0f, turn, 0f));
            SiegeBody.Part(plate, PrimitiveType.Cylinder, Iron, new Vector3(0f, 0.2f, 0f), new Vector3(0.95f, 0.1f, 0.95f));
            Transform eye = SiegeBody.Part(plate, PrimitiveType.Cylinder, Cold, new Vector3(0f, 0.27f, 0f), new Vector3(0.6f, 0.06f, 0.6f));
            Unlit(eye, Own(Cold, 2992));

            if (chains == null) chains = BuildChains();
            Meshed(seal.transform, chains, Steel);
        }

        void BuildGlow()
        {
            core = SiegeBody.Part(rig, PrimitiveType.Sphere, Iron, Vector3.up * CoreHeight, Vector3.one * CoreRadius * 2f);
            if (crust == null) crust = BuildCrust();
            materials.Add(coreMaterial = core.GetComponent<Renderer>().material); // its own copy
            coreMaterial.EnableKeyword("_EMISSION");
            coreMaterial.SetTexture("_EmissionMap", crust);

            halo = SiegeBody.Part(rig, PrimitiveType.Sphere, Hot, Vector3.up * CoreHeight, Vector3.one);
            Unlit(halo, haloMaterial = Own(Hot, 2993));

            if (ring == null) ring = BuildRing();
            mark = Meshed(rig, ring, Mark);
            Unlit(mark, markMaterial = Own(Mark, 2992));

            crackMaterial = Own(Ember, 2991);
            for (int i = 0; i < CracksFrom.Length; i++)
            {
                if (crackMeshes[i] == null) crackMeshes[i] = BuildCracks(i);
                Transform crack = Meshed(rig, crackMeshes[i], Ember);
                Unlit(crack, crackMaterial);
                cracks.Add(crack.gameObject);
            }

            emberMaterial = Own(Ember, 2994);
            for (int i = 0; i < 10; i++)
            {
                embers.Add(SiegeBody.Part(rig, PrimitiveType.Cube, Ember, Vector3.zero, Vector3.one * 0.1f));
                Unlit(embers[i], emberMaterial);
            }

            glow = new GameObject("Glow").AddComponent<Light>();
            glow.transform.SetParent(rig, false);
            glow.transform.localPosition = new Vector3(0f, CoreHeight + 0.6f, 1.2f);
            glow.type = LightType.Point;
            glow.range = 7f;
            glow.color = Hot;
            glow.shadows = LightShadows.None;
        }

        void BuildRubble()
        {
            if (heaps[0] == null) BuildHeaps();
            for (int i = 0; i < Heaps; i++)
            {
                var layer = new GameObject("Rubble").transform;
                layer.SetParent(transform, false);
                Meshed(layer, heaps[i], Stone);
                Meshed(layer, darkHeaps[i], DarkStone);
                rubble.Add(layer);
            }
            // The claws, where they were thrown.
            foreach (Vector4 at in new[] { new Vector4(-1.7f, 0.95f, 1.15f, 35f), new Vector4(1.2f, 1.25f, 1f, -50f), new Vector4(2.9f, 0.6f, 1.5f, 80f) })
            {
                Transform iron = SiegeBody.Part(rubble[Heaps - 1], PrimitiveType.Cube, Iron, new Vector3(at.x, at.y, at.z), new Vector3(0.75f, 1.7f, 0.18f), new Vector3(48f, at.w, 20f));
                SiegeBody.Part(iron, PrimitiveType.Cube, Bronze, new Vector3(0f, 0f, 0.3f), new Vector3(0.25f, 1f, 1f));
            }
        }

        // A mesh in one of the shared, lit materials.
        static Transform Meshed(Transform parent, Mesh mesh, Color color)
        {
            Transform t = SiegeBody.Part(parent, PrimitiveType.Cube, color, Vector3.zero, Vector3.one);
            t.GetComponent<MeshFilter>().sharedMesh = mesh;
            return t;
        }

        Material Own(Color color, int queue)
        {
            Material m = VisualUtil.UnlitMaterial(color, queue);
            materials.Add(m);
            return m;
        }

        static void Unlit(Transform part, Material material)
        {
            var r = part.GetComponent<Renderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        void OnDestroy()
        {
            foreach (Material m in materials)
                if (m != null) Destroy(m);
        }

        // --- What happens to it ---------------------------------------------------------------------------------------------

        Vector3 Middle => rig.position + Vector3.up * CoreHeight;

        public void Show(SiegeGateState next)
        {
            state = next;
            if (next == SiegeGateState.Fallen) Fall();
            else if (next == SiegeGateState.Open)
            {
                SiegeFx.Play(SiegeFxKind.Ring, Hot, rig.position, 4f, 0.5f, default);
                Sfx.PlayAt(Sfx.Fissure, rig.position, 0.35f, 0.8f, 0.9f, 1.2f);
            }
            else if (next == SiegeGateState.Sealed)
            {
                // The plate is put on. Taking it off isn't marked: that is the start of a run.
                SiegeFx.Play(SiegeFxKind.Burst, Cold, rig.position, 2.5f, 0.5f, default);
                Sfx.PlayAt(Sfx.Impact, rig.position, 0.35f, 0.7f, 0.8f);
            }
        }

        // A blow landed. Several a second still show as one after the other.
        public void Struck()
        {
            if (Time.time - struckAt > 0.12f) struckAt = Time.time;
        }

        const int Heaps = 3;
        const float HeapGap = 0.16f, HeapFall = 0.36f, HeapHeight = 6f; // each layer of rubble comes down after the one before

        void Fall()
        {
            fellAt = Time.time;
            landed = 0;
            var thrown = new List<Transform>();
            foreach (Piece piece in pieces)
                if (piece.Body.activeSelf) thrown.Add(piece.Body.transform);
            SiegeGateDebris.Throw(thrown, Middle, 6f, 5, transform.forward);
            SiegeFx.Play(SiegeFxKind.Burst, Hot, rig.position, 5f, 0.6f, default);
            SiegeFx.Play(SiegeFxKind.Ring, Mark, rig.position, 7.5f, 0.45f, default);
            Sfx.PlayAt(Sfx.SlamExplosion, rig.position, 0.7f, 0.7f, 0.8f);
        }

        void Update() => Pose(Time.deltaTime);

        void Pose(float dt)
        {
            bool fallen = state == SiegeGateState.Fallen, open = state == SiegeGateState.Open;
            Switch(rig.gameObject, !fallen);
            for (int i = 0; i < Heaps; i++) PoseHeap(i, fallen);
            if (fallen) return;

            float lost = 1f - gate.Health.Normalized;
            Wear(lost);
            Switch(seal, state == SiegeGateState.Sealed);

            float sinceBlow = Time.time - struckAt;
            bool flash = sinceBlow < 0.07f;
            float shake = Mathf.Clamp01(1f - sinceBlow / 0.22f);
            rig.localPosition = new Vector3(0.07f * shake * Mathf.Sin(sinceBlow * 70f), 0f, SiegeGate.TargetOut - 0.05f * shake);

            tilt = Mathf.MoveTowards(tilt, open ? OpenTilt : state == SiegeGateState.Closed ? RestTilt : 0f, dt * 120f);
            foreach (Transform claw in claws) claw.localRotation = Quaternion.Euler(tilt + 5f * shake, 0f, 0f);

            // Hotter and less steady the closer it is to breaking.
            heat = Mathf.MoveTowards(heat, open ? 1f : 0f, dt * 3f);
            float beat = 0.5f + 0.5f * Mathf.Sin(Time.time * (lost < 0.65f ? 4f : 10f));
            float strength = heat * (0.85f + 0.15f * beat);
            Color burning = Color.Lerp(Hot, Mark, 0.55f * lost);
            coreMaterial.color = flash ? Color.white : Color.Lerp(Iron * 0.8f, Hot, heat * 0.5f);
            coreMaterial.SetColor(Emission, flash ? Color.white * 2f : burning * (2.1f * strength));
            core.localRotation = Quaternion.Euler(20f, Time.time * 40f, 0f);
            core.localScale = Vector3.one * (CoreRadius * 2f * (1f + 0.12f * shake));

            Switch(halo.gameObject, heat > 0f);
            burning.a = flash ? 0.6f : 0.26f * strength;
            haloMaterial.color = burning;
            halo.localScale = Vector3.one * (CoreRadius * (2.7f + 0.25f * beat + 0.5f * shake));
            glow.enabled = heat > 0f;
            glow.intensity = strength * (flash ? 2.6f : 1.7f);

            Switch(mark.gameObject, heat > 0f);
            Color ringColor = flash ? Color.white : Mark;
            ringColor.a = heat * (flash ? 1f : 0.75f + 0.2f * Mathf.Sin(Time.time * 4f));
            markMaterial.color = ringColor;

            Color crack = Color.Lerp(new Color(0.06f, 0.03f, 0.03f), Color.Lerp(Ember, Mark, 0.3f * beat), heat);
            crack.a = 0.95f;
            crackMaterial.color = crack;

            for (int i = 0; i < embers.Count; i++)
            {
                bool on = open && i < lost * embers.Count;
                Switch(embers[i].gameObject, on);
                if (!on) continue;
                float rise = Mathf.Repeat(Time.time * (0.5f + 0.07f * i) + i * 0.37f, 1f), around = i * 2.4f + Time.time * 0.6f, far = 0.7f + rise * 0.5f;
                embers[i].localPosition = new Vector3(Mathf.Sin(around) * far, CoreHeight + rise * 2.6f, Mathf.Cos(around) * far);
                embers[i].localScale = Vector3.one * (0.17f * (1f - rise));
            }
        }

        static void Switch(GameObject part, bool on)
        {
            if (part.activeSelf != on) part.SetActive(on);
        }

        // What has come off with this share of its health lost. All of it is back once it is rebuilt.
        void Wear(float lost)
        {
            foreach (Piece piece in pieces)
            {
                bool whole = lost < piece.BreaksAt;
                if (piece.Body.activeSelf == whole) continue;
                if (!whole && state == SiegeGateState.Open)
                {
                    SiegeGateDebris.Throw(new List<Transform> { piece.Body.transform }, Middle, 4f, 1, transform.forward);
                    Sfx.PlayAt(Sfx.HammerSmash, rig.position, 0.5f, 0.8f, 0.95f);
                }
                piece.Body.SetActive(whole);
            }
            for (int i = 0; i < litter.Count; i++) Switch(litter[i], lost >= 0.15f + 0.14f * i);
            for (int i = 0; i < cracks.Count; i++) Switch(cracks[i], lost >= CracksFrom[i]);
        }

        void PoseHeap(int i, bool fallen)
        {
            float t = (Time.time - fellAt - 0.1f - i * HeapGap) / HeapFall;
            Switch(rubble[i].gameObject, fallen && t > 0f);
            if (!fallen || t <= 0f) return;
            t = Mathf.Min(t, 1f);
            rubble[i].localPosition = Vector3.up * (HeapHeight * (1f - t * t));
            if (t < 1f || i < landed) return;
            landed = i + 1;
            SiegeGateDebris.Throw(null, transform.position + transform.forward * (0.6f + 0.5f * i), 0f, 5, transform.forward);
            Sfx.PlayAt(Sfx.HammerSmash, rig.position, 0.65f, 0.6f, 0.75f);
        }

        // --- Shapes, shared by every gate -----------------------------------------------------------------------------------

        static readonly float[] CracksFrom = { 0.12f, 0.4f, 0.68f };

        static Mesh chains, ring;
        static readonly Mesh[] crackMeshes = new Mesh[CracksFrom.Length], heaps = new Mesh[Heaps], darkHeaps = new Mesh[Heaps];
        static Texture2D crust;

        // Boxes with rough corners. Every face has points of its own, so that its edges stay hard.
        sealed class Blocks
        {
            static readonly int[] Faces = { 0, 2, 3, 1, 4, 5, 7, 6, 0, 1, 5, 4, 2, 6, 7, 3, 0, 4, 6, 2, 1, 3, 7, 5 };

            readonly List<Vector3> points = new List<Vector3>();
            readonly List<int> triangles = new List<int>();
            readonly Vector3[] corners = new Vector3[8];

            public void Box(Vector3 at, Quaternion turn, Vector3 size, System.Random wear = null)
            {
                float Half() => wear != null ? 0.5f - 0.17f * (float)wear.NextDouble() : 0.5f;
                for (int i = 0; i < 8; i++)
                    corners[i] = at + turn * Vector3.Scale(size, new Vector3((i & 1) != 0 ? Half() : -Half(), (i & 2) != 0 ? Half() : -Half(), (i & 4) != 0 ? Half() : -Half()));
                for (int f = 0; f < Faces.Length; f += 4) Face(corners[Faces[f]], corners[Faces[f + 1]], corners[Faces[f + 2]], corners[Faces[f + 3]]);
            }

            public void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                foreach (Vector3 p in new[] { a, b, c, a, c, d })
                {
                    triangles.Add(points.Count);
                    points.Add(p);
                }
            }

            public Mesh Build(string name)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(points);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        // From the plate to the towers and to the floor in front of them.
        static Mesh BuildChains()
        {
            var links = new Blocks();
            void Chain(Vector3 from, Vector3 to, float sag)
            {
                int count = Mathf.CeilToInt((to - from).magnitude / 0.3f);
                Vector3 At(float t) => Vector3.Lerp(from, to, t) + Vector3.down * (sag * 4f * t * (1f - t));
                for (int i = 0; i < count; i++)
                {
                    Vector3 a = At(i / (float)count), b = At((i + 1f) / count);
                    links.Box((a + b) * 0.5f, Quaternion.LookRotation(b - a) * Quaternion.Euler(0f, 0f, i % 2 * 90f), new Vector3(0.24f, 0.09f, 0.42f));
                }
                links.Box(to, Quaternion.LookRotation(to - from), Vector3.one * 0.5f);
            }
            foreach (float side in new[] { -1f, 1f })
            {
                Chain(new Vector3(side * 0.95f, 2.6f, 0.65f), new Vector3(side * 4.5f, 3.2f, -0.3f), 0.5f);
                Chain(new Vector3(side * 0.95f, 1.95f, 1.1f), new Vector3(side * 4.4f, 0.25f, 0.9f), 0.25f);
            }
            return links.Build("Siege Gate Chains");
        }

        // The target's own size on the floor, with arrows pointing inward.
        static Mesh BuildRing()
        {
            const float Outer = SiegeGate.TargetRadius + 0.12f, Inner = SiegeGate.TargetRadius - 0.06f, Y = 0.115f;
            var floor = new Blocks();
            Vector3 On(float degrees, float radius) => new Vector3(Mathf.Sin(degrees * Mathf.Deg2Rad) * radius, Y, Mathf.Cos(degrees * Mathf.Deg2Rad) * radius);
            for (int a = -108; a < 108; a += 6) floor.Face(On(a, Inner), On(a, Outer), On(a + 6, Outer), On(a + 6, Inner));
            foreach (float a in new[] { -80f, -40f, 0f, 40f, 80f })
                foreach (float side in new[] { -1f, 1f })
                    floor.Face(On(a, 2.05f), On(a, 2.3f), On(a + side * 9f, 2.62f), On(a + side * 9f, 2.37f));
            return floor.Build("Siege Gate Mark");
        }

        // Jagged lines on the floor and on the plate behind the core, more and longer with every step.
        static Mesh BuildCracks(int step)
        {
            var random = new System.Random(11 + step);
            float Between(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());
            var lines = new Blocks();
            void Line(Vector3 from, Vector3 way, Vector3 across, float length, float width)
            {
                Vector3 at = from;
                for (float gone = 0f; gone < length;)
                {
                    float stretch = Between(0.25f, 0.5f), before = width * (1f - gone / length);
                    gone += stretch;
                    Vector3 next = at + way * stretch + across * Between(-0.2f, 0.2f);
                    float after = width * Mathf.Max(0f, 1f - gone / length);
                    lines.Face(at - across * before, at + across * before, next + across * after, next - across * after);
                    at = next;
                }
            }
            for (int i = 0; i < 4 + step; i++)
            {
                Quaternion turn = Quaternion.Euler(0f, Mathf.Lerp(-85f, 85f, (i + Between(0.2f, 0.8f)) / (4 + step)), 0f);
                Line(turn * Vector3.forward * 1.5f + Vector3.up * 0.112f, turn * Vector3.forward, turn * Vector3.right, Between(1f, 1.5f) + step * 0.7f, 0.07f + step * 0.025f);
            }
            for (int i = 0; i < 2 + step; i++)
            {
                var way = new Vector3(Between(-0.6f, 0.6f), i % 2 == 0 ? 1f : -1f, 0f).normalized;
                Line(new Vector3(Between(-0.8f, 0.8f), 1.7f, -0.46f), way, new Vector3(-way.y, way.x, 0f), Between(0.9f, 1.4f), 0.05f + step * 0.02f);
            }
            return lines.Build("Siege Gate Cracks");
        }

        // Stone that fills the doorway and spills a little way down the lane: tall at the back, low enough in front that nobody
        // who walks up to it disappears. The bosses that come out of it stand clear of it (SiegeMap.Gate).
        static void BuildHeaps()
        {
            var random = new System.Random(3);
            float Between(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());
            Quaternion Tumbled(float most) => Quaternion.Euler(Between(-most, most), Between(0f, 360f), Between(-most, most));
            for (int layer = 0; layer < Heaps; layer++)
            {
                var light = new Blocks();
                var dark = new Blocks();
                void Block(Vector3 at, Quaternion turn, Vector3 size) => (random.NextDouble() < 0.6 ? light : dark).Box(at, turn, size, random);

                for (int i = 0; i < 8; i++) // against the doorway, one tier for each layer
                {
                    float middle = 1f - Mathf.Abs(i - 3.5f) / 3.5f, x = -4.05f + i * 1.157f;
                    if (layer == 2 && middle < 0.3f) continue;
                    Block(new Vector3(x + Between(-0.2f, 0.2f), 0.55f + layer * 1.05f, 0.25f - layer * 0.15f + Between(-0.15f, 0.15f)), Tumbled(16f),
                        new Vector3(Between(1.3f, 1.75f), Between(1.1f, 1.45f), Between(1.1f, 1.5f)));
                }
                for (int i = 0; i < 7 - layer; i++) // the slope in front, all there is to see of it where the wall hides the rest
                    Block(new Vector3(-3.9f + 7.8f * (i + Between(0.2f, 0.8f)) / (7 - layer), 0.25f + layer * 0.35f, 1.65f - layer * 0.35f + Between(-0.2f, 0.25f)),
                        Tumbled(30f), new Vector3(Between(0.9f, 1.4f), Between(0.5f, 0.85f), Between(0.8f, 1.2f)));
                for (int i = 0; i < 7; i++) // and what rolled on
                    Block(new Vector3(Between(-4.3f, 4.3f), 0.12f, Between(1.9f, 2.9f)), Tumbled(40f), Vector3.one * Between(0.2f, 0.45f));
                if (layer == 2)
                {
                    // Two lengths of the arch, whole enough to be told for what they were.
                    light.Box(new Vector3(-2.3f, 1.55f, 0.95f), Quaternion.Euler(8f, 24f, -24f), new Vector3(3f, 0.7f, 0.8f), random);
                    dark.Box(new Vector3(2.2f, 1.35f, 1f), Quaternion.Euler(-10f, -18f, 28f), new Vector3(2.7f, 0.65f, 0.75f), random);
                }
                heaps[layer] = light.Build("Siege Gate Rubble");
                darkHeaps[layer] = dark.Build("Siege Gate Rubble");
            }
        }

        // Bright veins in a dark skin.
        static Texture2D BuildCrust()
        {
            const int W = 64, H = 32;
            var texture = new Texture2D(W, H, TextureFormat.RGB24, false) { name = "Siege Gate Core", wrapMode = TextureWrapMode.Repeat };
            for (int x = 0; x < W; x++)
                for (int y = 0; y < H; y++)
                {
                    float a = x * Mathf.PI * 2f / W, around = Mathf.Sin(Mathf.PI * (y + 0.5f) / H) * 2.2f; // a circle, so its ends meet without a seam
                    float n = Mathf.PerlinNoise(10f + Mathf.Cos(a) * around + y * 0.16f, 10f + Mathf.Sin(a) * around - y * 0.09f);
                    float vein = 1f - Mathf.Clamp01(Mathf.Abs(n - 0.48f) * 7f);
                    texture.SetPixel(x, y, Color.white * Mathf.Lerp(0.3f, 1f, vein));
                }
            texture.Apply();
            return texture;
        }
    }

    // What comes off a gate: copies of its pieces that fly, land and disappear, and dust. Only for show, on each machine by itself.
    sealed class SiegeGateDebris : MonoBehaviour
    {
        const float Life = 2.4f, DustLife = 1.3f;

        readonly List<Transform> pieces = new List<Transform>(), puffs = new List<Transform>();
        readonly List<Vector3> speeds = new List<Vector3>(), drifts = new List<Vector3>();
        Material dust;
        float start;

        // `outward`: down the lane, away from the wall. No `originals` for dust alone.
        public static void Throw(List<Transform> originals, Vector3 from, float speed, int dustPuffs, Vector3 outward)
        {
            var debris = new GameObject("Siege Gate Debris").AddComponent<SiegeGateDebris>();
            debris.transform.position = from;
            debris.start = Time.time;
            if (originals != null)
                foreach (Transform original in originals)
                {
                    debris.pieces.Add(Instantiate(original, original.position, original.rotation, debris.transform));
                    Vector3 away = original.position - from + Random.insideUnitSphere * 0.4f + outward * 0.8f;
                    away.y = 0f;
                    debris.speeds.Add(away.normalized * (speed * Random.Range(0.5f, 1f)) + Vector3.up * Random.Range(3f, 6f));
                }
            debris.dust = VisualUtil.UnlitMaterial(Color.clear, 2998);
            Vector3 side = Vector3.Cross(Vector3.up, outward);
            for (int i = 0; i < dustPuffs; i++)
            {
                Vector3 at = side * (dustPuffs > 1 ? Random.Range(-3.8f, 3.8f) : 0f) + outward * Random.Range(0f, 1f);
                Transform puff = SiegeBody.Part(debris.transform, PrimitiveType.Sphere, Color.grey, at, Vector3.zero);
                var r = puff.GetComponent<Renderer>();
                r.sharedMaterial = debris.dust;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                debris.puffs.Add(puff);
                debris.drifts.Add(outward * Random.Range(0.6f, 1.8f) + Vector3.up * Random.Range(0.3f, 0.9f));
            }
        }

        void Update()
        {
            float age = Time.time - start;
            if (age >= Life)
            {
                Destroy(gameObject);
                return;
            }
            for (int i = 0; i < pieces.Count; i++)
            {
                Vector3 speed = speeds[i];
                if (pieces[i].position.y > 0.15f || speed.y > 0f)
                {
                    speed.y -= 18f * Time.deltaTime;
                    pieces[i].position += speed * Time.deltaTime;
                    pieces[i].Rotate(speed.z * 90f * Time.deltaTime, 0f, -speed.x * 90f * Time.deltaTime, Space.World);
                    if (pieces[i].position.y <= 0.15f) speed = speed.y < -4f ? new Vector3(speed.x * 0.4f, -speed.y * 0.3f, speed.z * 0.4f) : Vector3.zero;
                    speeds[i] = speed;
                }
                pieces[i].localScale = Vector3.one * Mathf.Clamp01((Life - age) * 2.5f);
            }
            float t = Mathf.Clamp01(age / DustLife);
            dust.color = new Color(0.5f, 0.48f, 0.47f, 0.34f * (1f - t));
            for (int i = 0; i < puffs.Count; i++)
            {
                puffs[i].position += drifts[i] * Time.deltaTime;
                puffs[i].localScale = Vector3.one * Mathf.Lerp(0.5f, 2.6f, 1f - (1f - t) * (1f - t));
            }
        }

        void OnDestroy()
        {
            if (dust != null) Destroy(dust);
        }
    }
}
