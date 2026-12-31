using Anathema.Combat;
using UnityEngine;

namespace Anathema.Abilities.Varkesh
{
    // World-space billboarded bar just above Varkesh's health bar: the Pain he is carrying (Ravenous Scales), drawn on
    // every screen so enemies can see when he's holding a lot of it. Dark red, pulsing faster the fuller it is. The bar
    // is full at `fullAt` of his maximum health. Hidden while the pool is empty and when he is down. Added by the scene
    // builder alongside RavenousScales.
    public class PainBar : MonoBehaviour
    {
        [SerializeField] float height = 3.18f;     // his health bar sits at 3.0 (ArenaSceneBuilder)
        [SerializeField] float width = 1.6f;
        [SerializeField] float thickness = 0.08f;
        [SerializeField] float fullAt = 0.25f;

        static readonly Color Pain = new Color(0.75f, 0.08f, 0.05f);

        RavenousScales pain;
        Health health;
        Transform holder;
        Transform fill;
        Material fillMaterial;
        Camera cam;

        void Awake()
        {
            pain = GetComponent<RavenousScales>();
            health = GetComponent<Health>();

            holder = new GameObject("PainBar").transform;
            holder.SetParent(transform, false);
            holder.localPosition = new Vector3(0f, height, 0f);

            CreateQuad("Border", new Color(0.25f, 0.06f, 0.04f), 3000, 0.005f, width + 0.04f, thickness + 0.04f);
            CreateQuad("Background", new Color(0.05f, 0.05f, 0.05f, 0.9f), 3001, 0f, width, thickness);
            fill = CreateQuad("Fill", Pain, 3002, -0.01f, width, thickness);
            fillMaterial = fill.GetComponent<Renderer>().material;
        }

        Transform CreateQuad(string quadName, Color color, int renderQueue, float z, float w, float h)
        {
            GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = quadName;
            Destroy(quad.GetComponent<Collider>());
            quad.transform.SetParent(holder, false);
            quad.transform.localPosition = new Vector3(0f, 0f, z);
            quad.transform.localScale = new Vector3(w, h, 1f);

            Renderer r = quad.GetComponent<Renderer>();
            r.material = VisualUtil.UnlitMaterial(color, renderQueue);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return quad.transform;
        }

        void LateUpdate()
        {
            bool show = pain != null && !health.IsDead && pain.Pool >= 0.5f;
            if (holder.gameObject.activeSelf != show) holder.gameObject.SetActive(show);
            if (!show) return;

            if (cam == null) cam = Camera.main;
            if (cam != null) holder.rotation = cam.transform.rotation;

            float t = Mathf.Clamp01(pain.Pool / Mathf.Max(1f, health.Max * fullAt));
            fill.localScale = new Vector3(width * t, thickness, 1f);
            fill.localPosition = new Vector3(-width * 0.5f * (1f - t), 0f, -0.01f);
            float pulse = 0.7f + 0.3f * Mathf.Sin(Time.time * Mathf.Lerp(4f, 14f, t));
            fillMaterial.color = new Color(Pain.r * (0.7f + 0.5f * pulse), Pain.g, Pain.b, 1f);
        }

        void OnDestroy()
        {
            if (holder == null) return;
            foreach (Renderer r in holder.GetComponentsInChildren<Renderer>()) Destroy(r.material);
        }
    }
}
