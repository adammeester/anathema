using Anathema.Combat;
using UnityEngine;

namespace Anathema.Abilities.OrkNob
{
    // The Big Choppa's blade glowing while a Krump is charged (BigChoppa.Charged): a pulsing green sheath and a light.
    // Everyone sees it, so it doubles as the warning that his next swing silences. BigChoppa adds it at runtime.
    [DefaultExecutionOrder(200)] // after BigChoppa (50) has posed the bones this frame
    public class ChoppaGlow : MonoBehaviour
    {
        // Where the blade sits on the model (Art/ork_nob.py, big_choppa): it leans forward from the grip.
        const float LeanDegrees = 25f;
        const float BladeMiddle = 0.98f;
        static readonly Vector3 SheathSize = new Vector3(0.16f, 1.3f, 0.56f);

        BigChoppa choppa;
        Health health;
        Transform bone;
        Quaternion bladeInBone;   // the blade's own frame (up = along it, forward = its edge) in the bone's space
        GameObject sheath;
        Material material;
        Light glow;

        public void Init(BigChoppa owner, Transform model)
        {
            choppa = owner;
            health = GetComponent<Health>();
            if (model != null)
                foreach (Transform t in model.GetComponentsInChildren<Transform>(true))
                    if (t.name == "Choppa") { bone = t; break; }
            if (bone == null)
            {
                enabled = false;
                return;
            }
            Quaternion blade = transform.rotation * Quaternion.AngleAxis(LeanDegrees, Vector3.right);
            bladeInBone = Quaternion.Inverse(bone.rotation) * blade;

            sheath = GameObject.CreatePrimitive(PrimitiveType.Cube);
            sheath.name = "Choppa Glow";
            Destroy(sheath.GetComponent<Collider>());
            material = VisualUtil.UnlitMaterial(NobKit.Waaagh, 3000);
            var r = sheath.GetComponent<Renderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            sheath.transform.SetParent(transform, false);

            var lightGo = new GameObject("Choppa Light");
            lightGo.transform.SetParent(sheath.transform, false);
            glow = lightGo.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = NobKit.Waaagh;
            glow.range = 4f;
            glow.shadows = LightShadows.None;
            sheath.SetActive(false);
        }

        void LateUpdate()
        {
            if (sheath == null) return;
            bool on = choppa.Charged && !health.IsDead;
            if (sheath.activeSelf != on) sheath.SetActive(on);
            if (!on) return;

            Quaternion blade = bone.rotation * bladeInBone;
            sheath.transform.SetPositionAndRotation(bone.position + blade * Vector3.up * BladeMiddle, blade);
            sheath.transform.localScale = SheathSize;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 9f);
            Color c = NobKit.Waaagh;
            c.a = Mathf.Lerp(0.25f, 0.5f, pulse);
            material.color = c;
            glow.intensity = Mathf.Lerp(1.5f, 3f, pulse);
        }

        void OnDestroy()
        {
            if (material != null) Destroy(material);
        }
    }
}
