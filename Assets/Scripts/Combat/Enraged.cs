using UnityEngine;

namespace Anathema.Combat
{
    // A component that speeds up its character's basic attack (the ability with ScalesWithAttackSpeed), read through
    // Enraged.AttackSpeedMultiplier. Must give the same answer on every machine (derive it from replicated state).
    public interface IAttackSpeedModifier
    {
        float AttackSpeedMultiplier { get; }
    }

    // Status effect: the owner is consumed by rage. While present they are immune to crowd control (stun, silence,
    // root, panic, maim and knockback all refuse to apply, in each status's Apply), attack 20% faster
    // (Ability.Update shortens the cooldown of abilities that opt in via ScalesWithAttackSpeed) and move 10% faster
    // (PlayerMovement reads MoveSpeedMultiplier). Applying it also breaks any crowd control already on the owner.
    // Shows a pulsing red ring on the floor. Added to the owner at runtime; re-applying extends the duration.
    public class Enraged : MonoBehaviour
    {
        public const float AttackSpeedBonus = 0.2f;
        public const float MoveSpeedBonus = 0.1f;

        static readonly Color RingColor = new Color(1f, 0.1f, 0.05f, 0.7f);

        float endTime;
        GameObject ring;
        Material ringMaterial;

        public static Enraged Apply(GameObject target, float duration)
        {
            // Online: decided on the server (e.g. Defiant Roar, triggered by damage resolved there), run by the
            // character's own machine.
            if (Anathema.Net.NetPlayer.TryGetRemote(target, out var remote))
            {
                if (remote.IsServer) remote.ForwardStatusToOwner(Anathema.Net.NetPlayer.StatusKind.Enrage, duration, 0f, Vector3.zero, null);
                return null;
            }

            var enraged = target.GetComponent<Enraged>();
            if (enraged == null)
            {
                enraged = target.AddComponent<Enraged>();
                enraged.BreakCrowdControl();
            }
            enraged.endTime = Mathf.Max(enraged.endTime, Time.time + duration);
            return enraged;
        }

        // Online: draws this on a replica (driven by NetPlayer's published status mask); lasts until the mask clears.
        public static void ShowReplica(GameObject target)
        {
            if (target == null || target.TryGetComponent(out Enraged _)) return;
            target.AddComponent<Enraged>().endTime = float.MaxValue;
        }

        public static bool IsEnraged(GameObject target)
        {
            return target.TryGetComponent(out Enraged _);
        }

        static readonly System.Collections.Generic.List<IAttackSpeedModifier> attackModifiers = new();

        // 1.2 while enraged, times whatever the HuntingFury passive has built up (see HuntingFury), times any IAttackSpeedModifier on
        // the character (e.g. Caelith's Last Ember); otherwise 1.
        public static float AttackSpeedMultiplier(GameObject target)
        {
            float multiplier = (IsEnraged(target) ? 1f + AttackSpeedBonus : 1f) * HuntingFury.AttackSpeedMultiplier(target);
            target.GetComponents(attackModifiers);
            foreach (IAttackSpeedModifier m in attackModifiers) multiplier *= m.AttackSpeedMultiplier;
            attackModifiers.Clear();
            return multiplier;
        }

        // 1.1 while enraged, times HuntingFury's movement bonus (Relentless Pursuit); otherwise 1.
        public static float MoveSpeedMultiplier(GameObject target)
        {
            return (IsEnraged(target) ? 1f + MoveSpeedBonus : 1f) * HuntingFury.MoveSpeedMultiplier(target);
        }

        void BreakCrowdControl()
        {
            DestroyIfPresent<Stunned>();
            DestroyIfPresent<Silenced>();
            DestroyIfPresent<Rooted>();
            DestroyIfPresent<Panicked>();
            DestroyIfPresent<Hamstrung>();
            DestroyIfPresent<Slowed>();
            DestroyIfPresent<Knockback>();
        }

        void DestroyIfPresent<T>() where T : Component
        {
            if (TryGetComponent(out T component)) Destroy(component);
        }

        void Awake()
        {
            ringMaterial = VisualUtil.UnlitMaterial(RingColor);
            ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = "Enraged Aura";
            Destroy(ring.GetComponent<Collider>());
            ring.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ring.GetComponent<Renderer>().sharedMaterial = ringMaterial;
            ring.transform.SetParent(transform, false);
            ring.transform.localPosition = new Vector3(0f, 0.17f, 0f); // above the arena's visible floor discs
            ring.transform.localScale = new Vector3(2f, 0.01f, 2f);
        }

        void Update()
        {
            var health = GetComponent<Health>();
            if (Time.time >= endTime || (health != null && health.IsDead))
            {
                Destroy(this);
                return;
            }

            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 12f);
            Color c = RingColor;
            c.a = RingColor.a * (0.4f + 0.6f * pulse);
            ringMaterial.color = c;
            float size = 2f + 0.25f * pulse;
            ring.transform.localScale = new Vector3(size, 0.01f, size);
        }

        void OnDestroy()
        {
            if (ring != null) Destroy(ring);
            if (ringMaterial != null) Destroy(ringMaterial);
        }
    }
}
