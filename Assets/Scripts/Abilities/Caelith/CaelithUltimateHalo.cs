using UnityEngine;

// Votive light kit, driven by the same normalized gather as the wing lift.
[DisallowMultipleComponent]
public sealed class CaelithUltimateHalo : MonoBehaviour
{
    private Transform haloPivot;
    [SerializeField, Range(0f, 0.05f)] private float pulseAmount = 0.012f;
    [SerializeField, Range(0f, 2f)] private float brightness = 0.85f;
    [SerializeField, Range(0f, 2f)] private float glow = 0.9f;
    [SerializeField, Range(0f, 1f)] private float opacity = 0.22f;
    [SerializeField, Range(0f, 2f)] private float wingBrightness = 1f;
    [SerializeField, Range(0f, 2f)] private float wingGlow = 1f;
    private Material wingLight;
    private readonly System.Collections.Generic.List<SkinnedMeshRenderer> wingEdges =
        new System.Collections.Generic.List<SkinnedMeshRenderer>();

    private void BindWings()
    {
        foreach (var r in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (!r.name.StartsWith("WingRadiance") &&
                (!r.sharedMesh || !r.sharedMesh.name.StartsWith("WingRadiance"))) continue;
            r.enabled = false;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            wingEdges.Add(r);
        }
        if (wingEdges.Count == 0) return;
        Shader shader = Resources.Load<Shader>("CaelithWingGlow");
        if (!shader || !shader.isSupported)
        {
            Debug.LogWarning("Wing light shader missing or unsupported.", this);
            return;
        }
        wingLight = new Material(shader) { name = "Caelith feather edges" };
        foreach (var r in wingEdges) r.sharedMaterial = wingLight;
    }

    private void SetWingLight(float fade)
    {
        if (!wingLight) return;
        wingLight.SetFloat("_Intensity", fade * wingBrightness);
        wingLight.SetFloat("_Aura", wingGlow);
        foreach (var r in wingEdges)
            if (r) r.enabled = fade > 0f && wingBrightness > 0f;
    }
    private Material[] lightMaterials;
    private Material glowMaterial;
    private GameObject glowObject;
    private readonly Vector4[] palette = {
        new Vector4(1.38f, .258f, .001f, .23f),
        new Vector4(.72f, .031f, .001f, .16f),
        new Vector4(4.5f, 3.19f, .626f, .12f),
        new Vector4(.56f, .001f, .006f, .19f),
        new Vector4(1.8f, .002f, .016f, .34f),
        new Vector4(3.9f, .264f, .023f, .16f)
    };
    private static readonly string[] Names = {
        "ReliquaryGold", "Patina", "VotiveLight", "OxbloodEnamel", "Heartstone", "EmberVein"
    };
    private int[] slots;
    private MeshRenderer crown;
    private Material[] originals;

    private bool BuildLights()
    {
        Shader shader = Resources.Load<Shader>("VotiveRadiance");
        Texture2D image = Resources.Load<Texture2D>("RadiantMap");
        crown = haloPivot.GetComponentInChildren<MeshRenderer>(true);
        if (!shader || !shader.isSupported || !image || !crown || crown.sharedMaterials.Length != Names.Length)
        {
            Debug.LogError("Check VotiveCrown, its six material slots, and the supplied Resources files.", this);
            return false;
        }
        originals = crown.sharedMaterials;
        slots = new int[originals.Length];
        lightMaterials = new Material[originals.Length];
        for (int i = 0; i < originals.Length; ++i)
        {
            int index = i;
            if (originals[i])
                for (int n = 0; n < Names.Length; ++n)
                    if (originals[i].name.Contains(Names[n])) { index = n; break; }
            slots[i] = index;
            lightMaterials[i] = new Material(shader) { name = Names[index] + " (light)" };
        }
        crown.sharedMaterials = lightMaterials;
        crown.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        crown.receiveShadows = false;
        glowObject = GameObject.CreatePrimitive(PrimitiveType.Quad);
        glowObject.name = "Votive glow";
        Collider hit = glowObject.GetComponent<Collider>();
        if (hit) { hit.enabled = false; Destroy(hit); }
        glowObject.layer = crown.gameObject.layer;
        glowObject.transform.SetParent(haloPivot, false);
        glowObject.transform.localScale = Vector3.one * 2.72f;
        glowMaterial = new Material(shader) { name = "Votive soft light", mainTexture = image, renderQueue = 3001 };
        glowMaterial.SetFloat("_Cull", 0f);
        MeshRenderer quad = glowObject.GetComponent<MeshRenderer>();
        quad.sharedMaterial = glowMaterial;
        quad.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        quad.receiveShadows = false;
        return true;
    }

    private void LightEnvelope(float fade)
    {
        float pulse = 1f + pulseAmount * 5f * Mathf.Sin(age * Mathf.PI * 1.6f);
        SetWingLight(fade * pulse);
        for (int i = 0; i < lightMaterials.Length; ++i)
        {
            Vector4 c = palette[slots[i]];
            float intensity = pulse * brightness;
            lightMaterials[i].SetVector("_Radiance", new Vector4(c.x*intensity, c.y*intensity, c.z*intensity, Mathf.Clamp01(c.w*opacity/.22f)));
            lightMaterials[i].SetFloat("_Fade", fade);
        }
        glowMaterial.SetVector("_Radiance", new Vector4(glow,glow,glow,0f)*pulse);
        glowMaterial.SetFloat("_Fade",fade);
    }

    private void OnDestroy()
    {
        if (crown && originals != null) crown.sharedMaterials = originals;
        if (lightMaterials != null) foreach (Material m in lightMaterials) if (m) Destroy(m);
        if (glowMaterial) Destroy(glowMaterial);
        if (glowObject) Destroy(glowObject);
        if (wingLight) Destroy(wingLight);
    }

    private Transform model;
    private float age;

    private void Awake()
    {
        model = transform.Find("Model");
        if (!model) return;
        BindWings();
        var asset = Resources.Load<GameObject>("HeroEffects/VotiveCrown");
        if (!asset) return;
        haloPivot = new GameObject("Votive Crown").transform;
        haloPivot.SetParent(transform, false);
        Instantiate(asset, haloPivot, false).transform.localPosition = Vector3.zero;
        haloPivot.gameObject.SetActive(false);
        BuildLights();
    }

    public void Draw(float fade, float flare)
    {
        if (!model) return;
        bool lit = fade > 0.001f;
        if (haloPivot && haloPivot.gameObject.activeSelf != lit) haloPivot.gameObject.SetActive(lit);
        if (!lit || lightMaterials == null)
        {
            SetWingLight(fade);
            age = 0f;
            return;
        }
        age += Time.deltaTime;
        LightEnvelope(fade);
        haloPivot.position = model.TransformPoint(0f, 1.715f, -0.06f);
        haloPivot.localRotation = Quaternion.Euler(-16f, 0f, 0f);
        haloPivot.localScale = Vector3.one * (fade * (1f + flare + pulseAmount * Mathf.Sin(age * Mathf.PI * 1.6f)));
    }
}
