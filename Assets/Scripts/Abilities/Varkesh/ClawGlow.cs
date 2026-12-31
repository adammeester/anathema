using Anathema.Combat;
using UnityEngine;

namespace Anathema.Abilities.Varkesh
{
    // The Fang Rake's blade glowing while a Rend is charged (FangRake.Charged): a pulsing ember and a light.
    // Everyone sees it, so it doubles as the warning that his next swing silences. FangRake adds it at runtime.
    [DefaultExecutionOrder(200)] // after FangRake (50) has posed the bones this frame
    public class ClawGlow : MonoBehaviour
    {
        FangRake claw;
        Health health;
        Transform bone;
        GameObject sheath;
        Material material;
        Light glow;

        public void Init(FangRake owner, Transform model)
        {
            claw = owner;
            health = GetComponent<Health>();
            bone = Player.ArenaRig.Find(model, "Hand_R");
            if (bone == null)
            {
                enabled = false;
                return;
            }
            sheath = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sheath.name = "Claw Glow";
            Destroy(sheath.GetComponent<Collider>());
            material = VisualUtil.UnlitMaterial(VarkeshKit.DevouringRoar, 3000);
            var r = sheath.GetComponent<Renderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            sheath.transform.SetParent(transform, false);

            var lightGo = new GameObject("Claw Light");
            lightGo.transform.SetParent(sheath.transform, false);
            glow = lightGo.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = VarkeshKit.DevouringRoar;
            glow.range = 4f;
            glow.shadows = LightShadows.None;
            sheath.SetActive(false);
        }

        void LateUpdate()
        {
            if (sheath == null) return;
            bool on = claw.Charged && !health.IsDead;
            if (sheath.activeSelf != on) sheath.SetActive(on);
            if (!on) return;

            sheath.transform.position = bone.position;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 9f);
            sheath.transform.localScale = Vector3.one * Mathf.Lerp(0.58f, 0.8f, pulse);
            Color c = VarkeshKit.DevouringRoar;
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
