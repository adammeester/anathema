using Anathema.Combat;
using UnityEngine;

namespace Anathema.Abilities.OrkNob
{
    // The mark a charged Krump leaves on what it hits: for a moment the Nob's own Big Choppa hits on
    // them deal extra damage and heal him (BigChoppa). It only matters to the Nob who laid it, so it lives on his machine
    // alone, drawn as a green spike hanging over the victim's head; other screens don't show it.
    public class Krumped : MonoBehaviour
    {
        const float Height = 3.1f;

        GameObject by;
        float endTime;
        Health health;
        GameObject marker;
        Material material;

        public static void Mark(GameObject victim, GameObject nob, float seconds)
        {
            if (victim == null || seconds <= 0f) return;
            if (!victim.TryGetComponent(out Krumped mark)) mark = victim.AddComponent<Krumped>();
            mark.by = nob;
            mark.endTime = Time.time + seconds;
        }

        public static bool IsMarked(GameObject victim, GameObject nob)
        {
            return victim.TryGetComponent(out Krumped mark) && mark.by == nob && Time.time < mark.endTime;
        }

        void Awake()
        {
            health = GetComponent<Health>();
            marker = GameObject.CreatePrimitive(PrimitiveType.Cube);
            marker.name = "Krumped Mark";
            Destroy(marker.GetComponent<Collider>());
            material = VisualUtil.UnlitMaterial(NobKit.Waaagh);
            var r = marker.GetComponent<Renderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            marker.transform.localScale = Vector3.one * 0.28f;
            Place();
        }

        void Place()
        {
            // A cube stood on its corner, turning slowly.
            marker.transform.SetPositionAndRotation(transform.position + Vector3.up * Height,
                Quaternion.AngleAxis(Time.time * 180f, Vector3.up) * Quaternion.Euler(45f, 0f, 35.26f));
        }

        void Update()
        {
            if (Time.time >= endTime || (health != null && health.IsDead))
            {
                Destroy(this);
                return;
            }
            Place();
        }

        void OnDestroy()
        {
            if (marker != null) Destroy(marker);
            if (material != null) Destroy(material);
        }
    }
}
