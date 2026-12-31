using Anathema.Player;
using Anathema.Combat;
using UnityEngine;

namespace Anathema.Abilities.Caelith
{
    // Two ribbons of ember light spill from the wings as Caelith gathers for flight.
    // Charge and release follow the same wind-up and leap cues on replicas.
    [DefaultExecutionOrder(200)] // after the bones have been posed this frame
    public class WingFlareFx : MonoBehaviour
    {
        static readonly Color FlameOuter = new Color(1f, 0.08f, 0.04f, 0.5f);
        static readonly Color FlameCore = new Color(1f, 0.73f, 0.36f, 0.95f);
        static readonly Color Smoke = new Color(1f, 0.16f, 0.045f, 0.65f);

        const float FlameLength = 1.1f;   // at full thrust
        const float SmokePerSecond = 28f;  // per nozzle at full thrust

        sealed class Nozzle
        {
            public string socket;
            public Vector3 fallback;      // offset from the character when there is no bone
            public Transform outer, core;
            public Light light;
            public float smokeDebt;
        }

        Transform model;
        Nozzle[] nozzles;
        Material outerMaterial, coreMaterial;
        float thrust;
        float target;
        float rampSeconds = 0.1f;

        public static WingFlareFx For(GameObject guard)
        {
            if (!guard.TryGetComponent(out WingFlareFx fx)) fx = guard.AddComponent<WingFlareFx>();
            return fx;
        }

        // Eases the flames toward `level` over `seconds`.
        public void SetThrust(float level, float seconds = 0.1f)
        {
            target = Mathf.Clamp01(level);
            rampSeconds = Mathf.Max(0.01f, seconds);
        }

        // A big billow of smoke from both nozzles at once (launch, landing, a spool that is cancelled).
        public void Puff(int perNozzle, float size)
        {
            if (nozzles == null) Build();
            foreach (Nozzle n in nozzles)
            {
                Vector3 at = NozzlePosition(n, out Vector3 down);
                for (int i = 0; i < perNozzle; i++)
                    SmokePuff.Spawn(at + down * Random.Range(0.1f, 0.5f) + Random.insideUnitSphere * 0.25f, size * Random.Range(0.8f, 1.3f),
                        Random.insideUnitSphere * 1.2f + Vector3.up * 0.4f);
            }
        }

        void Build()
        {
            model = transform.Find("Model");
            outerMaterial = VisualUtil.UnlitMaterial(FlameOuter, 3010);
            coreMaterial = VisualUtil.UnlitMaterial(FlameCore, 3011);
            nozzles = new Nozzle[2];
            for (int i = 0; i < 2; i++)
            {
                string side = i == 0 ? "L" : "R";
                var n = new Nozzle { fallback = new Vector3(i == 0 ? 0.34f : -0.34f, 0.95f, -0.44f) };
                n.socket = "Wing_" + side;
                n.outer = Cone("Wing Flame " + side, outerMaterial);
                n.core = Cone("Wing Core " + side, coreMaterial);
                var lightGo = new GameObject("Wing Light " + side);
                lightGo.transform.SetParent(transform, false);
                n.light = lightGo.AddComponent<Light>();
                n.light.type = LightType.Point;
                n.light.color = new Color(1f, 0.25f, 0.08f);
                n.light.range = 3.5f;
                n.light.shadows = LightShadows.None;
                nozzles[i] = n;
            }
            Apply();
        }

        Transform Cone(string name, Material material)
        {
            GameObject g = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            g.name = name;
            Destroy(g.GetComponent<Collider>());
            var r = g.GetComponent<Renderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            g.transform.SetParent(transform, false);
            return g.transform;
        }

        Vector3 NozzlePosition(Nozzle n, out Vector3 down)
        {
            Transform wing = ArenaRig.Find(model, n.socket);
            float side = Mathf.Sign(n.fallback.x);
            if (wing != null) side = Mathf.Sign(Vector3.Dot(wing.position - transform.position, transform.right));
            down = (Vector3.down + 0.26f * side * transform.right - 0.15f * transform.forward).normalized;
            return wing == null ? transform.TransformPoint(n.fallback) :
                wing.position + side * 0.65f * transform.right - 0.25f * transform.forward;
        }

        void LateUpdate()
        {
            if (nozzles == null)
            {
                if (target <= 0f) return;
                Build();
            }
            thrust = Mathf.MoveTowards(thrust, target, Time.deltaTime / rampSeconds);
            Apply();
        }

        void Apply()
        {
            bool on = thrust > 0.01f;
            foreach (Nozzle n in nozzles)
            {
                n.outer.gameObject.SetActive(on);
                n.core.gameObject.SetActive(on);
                n.light.enabled = on;
                if (!on) continue;

                Vector3 at = NozzlePosition(n, out Vector3 down);
                float flicker = 1f + 0.15f * Mathf.Sin(Time.time * 47f + n.fallback.x * 10f) + Random.Range(-0.08f, 0.08f);
                float length = FlameLength * thrust * flicker;
                Quaternion along = Quaternion.FromToRotation(Vector3.up, down);
                n.outer.SetPositionAndRotation(at + down * (length * 0.5f), along);
                float width = 0.26f * (0.6f + 0.4f * thrust);
                n.outer.localScale = new Vector3(width, length * 0.5f, width);
                n.core.SetPositionAndRotation(at + down * (length * 0.3f), along);
                n.core.localScale = new Vector3(0.13f, length * 0.55f, 0.13f);
                n.light.transform.position = at + down * 0.3f;
                n.light.intensity = 3f * thrust * flicker;

                // Smoke rolls off the end of the flame and hangs where it was made, so the leap leaves a trail.
                n.smokeDebt += SmokePerSecond * thrust * thrust * Time.deltaTime;
                while (n.smokeDebt >= 1f)
                {
                    n.smokeDebt -= 1f;
                    SmokePuff.Spawn(at + down * length * Random.Range(0.6f, 1f) + Random.insideUnitSphere * 0.12f,
                        Random.Range(0.35f, 0.6f), Random.insideUnitSphere * 0.4f + Vector3.up * 0.3f);
                }
            }
        }

        void OnDestroy()
        {
            if (outerMaterial != null) Destroy(outerMaterial);
            if (coreMaterial != null) Destroy(coreMaterial);
        }

        // One puff of smoke: swells, drifts and fades out.
        sealed class SmokePuff : MonoBehaviour
        {
            static Material shared;
            Material material;
            Vector3 velocity;
            float start, life, size;

            public static void Spawn(Vector3 at, float size, Vector3 velocity)
            {
                if (shared == null) shared = VisualUtil.UnlitMaterial(Smoke, 3005);
                GameObject g = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                g.name = "Wing Ember";
                Destroy(g.GetComponent<Collider>());
                var r = g.GetComponent<Renderer>();
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var p = g.AddComponent<SmokePuff>();
                p.material = new Material(shared);
                r.sharedMaterial = p.material;
                p.velocity = velocity;
                p.start = Time.time;
                p.life = Random.Range(0.38f, 0.8f);
                p.size = size;
                g.transform.position = at;
                g.transform.localScale = Vector3.one * size * 0.1f;
            }

            void Update()
            {
                float t = (Time.time - start) / life;
                if (t >= 1f)
                {
                    Destroy(gameObject);
                    return;
                }
                velocity *= 1f - 1.5f * Time.deltaTime;
                transform.position += (velocity + Vector3.up * 0.5f) * Time.deltaTime;
                transform.localScale = new Vector3(0.12f, 0.37f, 0.06f) * size * (1f - t);
                Color c = Smoke;
                c.a = Smoke.a * (1f - t) * Mathf.Clamp01(t * 8f);
                material.color = c;
            }

            void OnDestroy()
            {
                if (material != null) Destroy(material);
            }
        }
    }
}
