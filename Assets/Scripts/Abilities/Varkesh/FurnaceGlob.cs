using System.Collections.Generic;
using Anathema.Abilities.Vesper;
using Anathema.Combat;
using UnityEngine;

namespace Anathema.Abilities.Varkesh
{
    // The Furnace Spit's molten orb: it flies straight, slowly enough to be sidestepped, and bursts on the first enemy or
    // wall it touches, or at the end of its range. Everyone in the blast takes the same damage; it is hardest on shields.
    // Every machine flies its own copy so the shot always shows; only the owner's copy (`deals`) does damage.
    public class FurnaceGlob : MonoBehaviour
    {
        const float TouchRadius = 0.3f;

        static readonly RaycastHit[] Hits = new RaycastHit[16];

        public struct Settings
        {
            public float Damage, Radius, Range, Speed;
            public float ShieldBreak;   // multiplies the damage done to shields
            public float Pierce;        // share of armour ignored
            public float CloseRange;    // enemies this close to the Varkesh when it bursts...
            public float CloseDamage;   // ...take this much more (Point Blank)
        }

        GameObject owner;
        int team;
        Vector3 direction;
        Settings settings;
        float remaining;
        bool deals;
        System.Action onLanded;
        float catchUp; // another player's molten orb starts as far along as it really is (see Projectile's catch-up)
        Material body, flame;

        public static void Fire(GameObject owner, int team, Vector3 origin, Vector3 direction, Settings settings, bool deals, System.Action onLanded, Transform mouth = null)
        {
            var go = new GameObject("FurnaceGlob");
            go.transform.SetPositionAndRotation(origin, Quaternion.LookRotation(direction));
            var r = go.AddComponent<FurnaceGlob>();
            r.owner = owner;
            r.team = team;
            r.direction = direction.normalized;
            r.settings = settings;
            r.remaining = settings.Range;
            r.deals = deals;
            r.onLanded = onLanded;
            r.catchUp = Anathema.Net.NetPlayer.ReplayLagOf(owner);
            r.Build(mouth);
        }

        void Build(Transform mouth)
        {
            body = VisualUtil.UnlitMaterial(VarkeshKit.Red, 3002);
            flame = VisualUtil.UnlitMaterial(new Color(1f, 0.6f, 0.15f, 0.7f), 3003);
            Part(PrimitiveType.Sphere, body, Vector3.zero, Vector3.one * 0.54f);
            Part(PrimitiveType.Sphere, flame, Vector3.back * 0.15f, Vector3.one * 0.47f);

            TrailRenderer trail = gameObject.AddComponent<TrailRenderer>();
            trail.time = 0.35f;
            if (mouth != null) trail.AddPosition(mouth.position);
            trail.startWidth = 0.35f;
            trail.endWidth = 0f;
            trail.sharedMaterial = flame;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        void Part(PrimitiveType type, Material material, Vector3 local, Vector3 scale)
        {
            GameObject p = GameObject.CreatePrimitive(type);
            Destroy(p.GetComponent<Collider>());
            var r = p.GetComponent<Renderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            p.transform.SetParent(transform, false);
            p.transform.localPosition = local;
            p.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); // a capsule stands upright: lay it along the flight
            p.transform.localScale = scale;
        }

        void OnDestroy()
        {
            if (body != null) Destroy(body);
            if (flame != null) Destroy(flame);
        }

        void Update()
        {
            float step = Mathf.Min(settings.Speed * (Time.deltaTime + catchUp), remaining);
            catchUp = 0f;
            if (Touches(step, out Vector3 point))
            {
                Explode(point);
                return;
            }
            transform.position += direction * step;
            remaining -= step;
            if (remaining <= 0f) Explode(transform.position);
        }

        // The first enemy or solid thing along this frame's step. His own side and the dead are skipped.
        bool Touches(float distance, out Vector3 point)
        {
            point = default;
            int count = Physics.SphereCastNonAlloc(transform.position, TouchRadius, direction, Hits, distance, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                Health hp = Hits[i].collider.GetComponentInParent<Health>();
                if (hp != null && (hp.Team == team || hp.IsDead)) continue;
                if (Hits[i].distance >= best) continue;
                best = Hits[i].distance;
                point = transform.position + direction * best;
            }
            return best < float.MaxValue;
        }

        void Explode(Vector3 point)
        {
            BlastFx.Spawn(point, settings.Radius, true);
            Sfx.PlayAt(Sfx.SlamExplosion, point, 0.45f, 0.8f, 0.9f, 0.8f);
            Destroy(gameObject);
            if (!deals || owner == null) return;

            var struck = new HashSet<Health>();
            foreach (Collider c in Physics.OverlapSphere(point, settings.Radius + 1f, ~0, QueryTriggerInteraction.Ignore))
            {
                Health target = c.GetComponentInParent<Health>();
                if (target == null || target.Team == team || target.IsDead || struck.Contains(target)) continue;
                Vector3 to = c.ClosestPoint(point) - point;
                to.y = 0f;
                if (to.magnitude > settings.Radius) continue;
                struck.Add(target);

                Vector3 gap = target.transform.position - owner.transform.position;
                gap.y = 0f;
                float damage = settings.Damage + (gap.magnitude <= settings.CloseRange ? settings.CloseDamage : 0f);
                Hit blast = Hit.Direct(damage).AsAoe().WithShieldBreak(settings.ShieldBreak).WithPierce(settings.Pierce);
                System.Action landedCallback = onLanded;
                target.Strike(blast, owner, landed => { if (landed) landedCallback?.Invoke(); });
            }
        }
    }
}
