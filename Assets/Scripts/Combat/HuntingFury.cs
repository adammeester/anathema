using UnityEngine;

namespace Anathema.Combat
{
    // Passive status: consecutive hits build HuntingFury stacks. Each stack speeds up attacks; stacks fall away all at once if
    // no hit lands within the window. Upgrades can raise the cap, stretch the window, add movement speed per stack or
    // add a flat attack speed bonus (ExtraAttackSpeed). Owner machine only (it follows the hits that machine lands).
    public class HuntingFury : MonoBehaviour
    {
        public const int DefaultMaxStacks = 5;
        public const float DefaultWindow = 2.2f;
        public const float AttackSpeedPerStack = 0.06f;
        public const float FullHuntingFuryBonusWindow = 0.8f; // extra seconds once stacks are maxed

        int stacks;
        float expireTime;
        Health health;

        // Flat attack speed bonus from other sources (e.g. Haldren's Fury); set by the owner's upgrade effects.
        public float ExtraAttackSpeed { get; set; }
        // Movement speed gained per stack (Relentless Pursuit); 0 when not owned.
        public float MovePerStack { get; set; }

        // Set by the owner's upgrade effects while a transformed weapon is held: the weapon's own passive replaces HuntingFury,
        // so stacks neither build nor count. Flat bonuses (ExtraAttackSpeed) still apply.
        public bool Suppressed { get; set; }

        public int Stacks => !Suppressed && Time.time < expireTime ? stacks : 0;
        public int LastMax { get; private set; } = DefaultMaxStacks;
        public const float ExpiringSeconds = 0.9f; // the last stretch of the window, shown as a pulse

        // Display state, valid on every machine. The owner reads its own stacks; other clients read what the owner
        // published (NetPlayer.HuntingFuryState: stacks | max << 4 | expiring << 8).
        public int DisplayStacks { get; private set; }
        public int DisplayMax { get; private set; } = DefaultMaxStacks;
        public bool DisplayExpiring { get; private set; }

        public static int NetState(GameObject owner)
        {
            if (!owner.TryGetComponent(out HuntingFury rage)) return 0;
            int s = rage.Stacks;
            if (s <= 0) return 0;
            bool expiring = rage.expireTime - Time.time < ExpiringSeconds;
            return (s & 15) | ((rage.LastMax & 15) << 4) | (expiring ? 1 << 8 : 0);
        }

        void RefreshDisplay()
        {
            if (health != null && health.IsReplica && health.Net != null)
            {
                int state = health.Net.HuntingFuryState;
                DisplayStacks = state & 15;
                DisplayMax = Mathf.Max(1, (state >> 4) & 15);
                DisplayExpiring = (state & (1 << 8)) != 0;
            }
            else
            {
                DisplayStacks = Stacks;
                DisplayMax = LastMax;
                DisplayExpiring = DisplayStacks > 0 && expireTime - Time.time < ExpiringSeconds;
            }
        }

        public static HuntingFury EnsureOn(GameObject owner)
        {
            return owner.TryGetComponent(out HuntingFury rage) ? rage : owner.AddComponent<HuntingFury>();
        }

        // Register a landed hit.
        public static void Gain(GameObject owner, int maxStacks = DefaultMaxStacks, float window = DefaultWindow)
        {
            HuntingFury rage = EnsureOn(owner);
            if (rage.Suppressed) return;
            rage.LastMax = maxStacks;
            rage.stacks = Mathf.Min(maxStacks, rage.Stacks + 1);
            // At full HuntingFury (the rune is out) the window is longer, and every further hit refreshes it.
            rage.expireTime = Time.time + (rage.stacks >= maxStacks ? window + FullHuntingFuryBonusWindow : window);
        }

        // 1 + stack and flat attack speed bonuses.
        public static float AttackSpeedMultiplier(GameObject owner)
        {
            // Another player's character: HuntingFury is tracked on its owner's machine, which publishes the bonus.
            if (owner.TryGetComponent(out Health health) && health.IsReplica && health.Net != null)
                return 1f + health.Net.HuntingFuryAttackBonus;

            return owner.TryGetComponent(out HuntingFury rage) ? 1f + rage.Stacks * AttackSpeedPerStack + rage.ExtraAttackSpeed : 1f;
        }

        public static float MoveSpeedMultiplier(GameObject owner)
        {
            if (!owner.TryGetComponent(out HuntingFury rage)) return 1f;
            // Another player's character (e.g. the server simulating its movement): stacks are tracked on its owner's
            // machine, which publishes them.
            int stacks = owner.TryGetComponent(out Health health) && health.IsReplica && health.Net != null
                ? health.Net.HuntingFuryState & 15
                : rage.Stacks;
            return 1f + stacks * rage.MovePerStack;
        }

        void Awake()
        {
            health = GetComponent<Health>();
            if (!TryGetComponent(out HuntingFuryIndicator _)) gameObject.AddComponent<HuntingFuryIndicator>();
        }

        void Update()
        {
            if (health != null && health.IsDead) stacks = 0;
            RefreshDisplay();
        }
    }
}
