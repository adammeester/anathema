using Anathema.Combat;
using UnityEngine;

namespace Anathema.Siege
{
    // What the players defend. Deliberately not a Health: healing, shields and other ally abilities would otherwise pick it
    // as a target. Enemies damage it directly (SiegeGame.DamageShrine), and its body works as cover for both sides.
    public class SiegeShrine : MonoBehaviour
    {
        public const float Radius = 1.5f;

        public float Max { get; private set; }
        public float Current { get; private set; }
        public float Normalized => Max > 0f ? Current / Max : 0f;

        Transform flame;
        Material flameMaterial;
        float flashUntil;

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

            var stone = new Color(0.3f, 0.29f, 0.33f);
            SiegeBody.Part(go.transform, PrimitiveType.Cylinder, stone, new Vector3(0f, 0.2f, 0f), new Vector3(3f, 0.2f, 3f));
            SiegeBody.Part(go.transform, PrimitiveType.Cylinder, stone * 1.25f, new Vector3(0f, 0.6f, 0f), new Vector3(2.2f, 0.25f, 2.2f));
            SiegeBody.Part(go.transform, PrimitiveType.Cube, stone * 1.1f, new Vector3(0f, 1.6f, 0f), new Vector3(0.7f, 1.8f, 0.7f));
            shrine.flame = SiegeBody.Part(go.transform, PrimitiveType.Sphere, Color.white, new Vector3(0f, 2.9f, 0f), Vector3.one * 0.9f);
            shrine.flameMaterial = VisualUtil.UnlitMaterial(Color.white);
            shrine.flame.GetComponent<Renderer>().sharedMaterial = shrine.flameMaterial;
            return shrine;
        }

        public void Set(float current)
        {
            current = Mathf.Clamp(current, 0f, Max);
            if (current < Current - 0.01f) flashUntil = Time.time + 0.12f;
            Current = current;
        }

        // The flame dims from gold to red as the shrine fails, so its state reads without looking at the bar.
        void Update()
        {
            if (flame == null) return;
            float t = Normalized;
            Color c = Color.Lerp(new Color(1f, 0.15f, 0.08f), new Color(1f, 0.85f, 0.4f), t);
            flameMaterial.color = Time.time < flashUntil ? Color.white : c;
            flame.localScale = Vector3.one * (0.45f + 0.45f * t) * (1f + 0.07f * Mathf.Sin(Time.time * 5f));
        }

        void OnDestroy()
        {
            if (flameMaterial != null) Destroy(flameMaterial);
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
