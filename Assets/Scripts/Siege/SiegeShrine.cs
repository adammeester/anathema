using System.Collections.Generic;
using Anathema.Combat;
using Anathema.Net;
using UnityEngine;

namespace Anathema.Siege
{
    // What the players defend. Deliberately not a Health: healing, shields and other ally abilities would otherwise pick it
    // as a target. Enemies damage it directly (SiegeGame.DamageShrine), and its body works as cover for both sides.
    //
    // Its state reads without looking at the bar: the crystal turns from gold to red as the shrine fails, and the eight
    // votive fires round it go out one by one (and light again when it is mended). The model is Art/siege_shrine.py.
    public class SiegeShrine : MonoBehaviour
    {
        public const float Radius = 1.5f;
        public const string Prefab = "Siege/Shrine"; // under Resources; made with the map (SiegeSceneBuilder)
        public const int Fires = 8;

        // Which fires go out first: never two neighbours in a row, so what is left stays spread round the shrine.
        static readonly int[] GoingOut = { 0, 4, 2, 6, 1, 5, 3, 7 };

        static readonly Color Whole = new Color(1f, 0.6f, 0.13f), Failing = new Color(1f, 0.1f, 0.05f), Dead = new Color(0.16f, 0.13f, 0.14f);
        static readonly Color Fire = new Color(1f, 0.93f, 0.66f); // paler than the gold bowls they burn in
        static readonly int Emission = Shader.PropertyToID("_EmissionColor");

        const float Bob = 0.06f, Sunk = 0.5f; // metres
        const float LightRange = 7f, LightStrength = 1.05f;

        public float Max { get; private set; }
        public float Current { get; private set; }
        public float Normalized => Max > 0f ? Current / Max : 0f;

        // How many of the fires burn: the last one until the shrine falls.
        public int Burning => Mathf.CeilToInt(Normalized * Fires - 0.0001f);

        Transform crystal, ring;
        readonly Transform[] flames = new Transform[Fires];
        readonly Vector3[] flameSizes = new Vector3[Fires];
        readonly float[] lit = new float[Fires];
        readonly List<Material> materials = new List<Material>();
        Material crystalMaterial;
        Light glow;
        Vector3 crystalAt;
        Quaternion crystalTurn, ringTurn;
        float spin, sunk, flashUntil;

        public static SiegeShrine Build(Vector3 at, float max)
        {
            var go = new GameObject("Siege Shrine");
            go.transform.position = at;
            var shrine = go.AddComponent<SiegeShrine>();
            shrine.Max = shrine.Current = max;

            var body = go.AddComponent<CapsuleCollider>();
            body.radius = Radius;
            body.height = 5f;
            body.center = Vector3.up * 1.5f;

            if (!NetGame.IsDedicated) shrine.BuildModel();
            return shrine;
        }

        void BuildModel()
        {
            // Its front, with the runner up the steps, faces the camera.
            GameObject model = Instantiate(Resources.Load<GameObject>(Prefab), transform.position, Quaternion.LookRotation(Vector3.back), transform);
            Material fire = VisualUtil.UnlitMaterial(Fire);
            materials.Add(fire);
            foreach (Renderer r in model.GetComponentsInChildren<Renderer>())
            {
                if (r.name == "Crystal")
                {
                    crystal = r.transform;
                    materials.Add(crystalMaterial = r.material); // its own copy
                    crystalMaterial.EnableKeyword("_EMISSION");
                }
                else if (r.name == "Ring") ring = r.transform;
                else if (r.name.StartsWith("Flame"))
                {
                    int i = r.name[r.name.Length - 1] - '0';
                    flames[i] = r.transform;
                    flameSizes[i] = r.transform.localScale;
                    lit[i] = 1f;
                    r.sharedMaterial = fire;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
            crystalAt = crystal.position;
            crystalTurn = crystal.rotation;
            ringTurn = ring.rotation;

            glow = new GameObject("Glow").AddComponent<Light>();
            glow.transform.SetParent(transform, false);
            glow.transform.position = crystalAt + new Vector3(0f, 0.4f, -1.1f); // on the camera's side, where it is seen
            glow.type = LightType.Point;
            glow.range = LightRange;
            glow.shadows = LightShadows.None;
        }

        public void Set(float current)
        {
            current = Mathf.Clamp(current, 0f, Max);
            if (current < Current - 0.01f) flashUntil = Time.time + 0.12f;
            Current = current;
        }

        void Update()
        {
            if (crystal == null) return;
            float t = Normalized;
            bool fallen = Current <= 0f, flash = Time.time < flashUntil;

            // The crystal hangs over its bowl and turns, trembles as the shrine fails, and drops when it falls.
            sunk = Mathf.MoveTowards(sunk, fallen ? 1f : 0f, Time.deltaTime * 2f);
            spin += Time.deltaTime * (1f - sunk);
            float tremble = fallen ? 0f : 0.035f * (1f - t) * (1f - t);
            crystal.position = crystalAt + new Vector3(tremble * Mathf.Sin(Time.time * 47f), Bob * Mathf.Sin(Time.time * 1.6f) * (1f - sunk) - Sunk * sunk * sunk, tremble * Mathf.Sin(Time.time * 39f));
            crystal.rotation = Quaternion.AngleAxis(spin * 24f, Vector3.up) * crystalTurn;
            ring.rotation = Quaternion.AngleAxis(-spin * 15f, Vector3.up) * Quaternion.AngleAxis(9f + 9f * sunk, Vector3.right) * ringTurn;

            Color c = fallen ? Dead : Color.Lerp(Failing, Whole, t);
            crystalMaterial.color = flash ? Color.white : c;
            crystalMaterial.SetColor(Emission, flash ? Color.white : fallen ? Color.black : c * (0.34f + 0.06f * Mathf.Sin(Time.time * 2.3f)));
            glow.color = c;
            glow.intensity = fallen ? 0f : LightStrength * (0.55f + 0.45f * t) * (flash ? 1.6f : 1f);

            int dark = Fires - Burning;
            for (int i = 0; i < Fires; i++)
            {
                int fire = GoingOut[i];
                lit[fire] = Mathf.MoveTowards(lit[fire], i < dark ? 0f : 1f, Time.deltaTime * 3f);
                flames[fire].localScale = flameSizes[fire] * (lit[fire] * (1f + 0.1f * Mathf.Sin(Time.time * 9f + fire * 2.1f)));
            }
        }

        void OnDestroy()
        {
            foreach (Material m in materials)
                if (m != null) Destroy(m);
        }
    }

    // Placeholder bodies made of primitives.
    public static class SiegeBody
    {
        // One material per colour, shared by every body: a wave is hundreds of parts.
        static readonly System.Collections.Generic.Dictionary<Color, Material> materials = new System.Collections.Generic.Dictionary<Color, Material>();

        public static Transform Part(Transform parent, PrimitiveType shape, Color color, Vector3 position, Vector3 scale, Vector3 euler = default)
        {
            GameObject go = GameObject.CreatePrimitive(shape);
            go.name = "Part";
            Collider c = go.GetComponent<Collider>();
            c.enabled = false; // Destroy only lands at the end of the frame
            Object.Destroy(c);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = MaterialOf(color, r.sharedMaterial);
            return go.transform;
        }

        static Material MaterialOf(Color color, Material primitive)
        {
            color.a = 1f;
            if (materials.TryGetValue(color, out Material known) && known != null) return known;
            // Copied from the primitive's own material: a shader looked up by name could be missing from a build.
            return materials[color] = new Material(primitive) { color = color };
        }
    }
}
