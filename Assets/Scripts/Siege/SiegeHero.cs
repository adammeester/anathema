using System;
using Anathema.Abilities;
using Anathema.Combat;
using Anathema.Net;
using Anathema.Player;
using UnityEngine;

namespace Anathema.Siege
{
    // One player's growth during a run: experience, level, gold and equipment, and what they add up to. On that player's
    // object on every machine. The server's copy decides (Award, TrySpend) and sends the result with Changed(); the others
    // are told (Receive). Every copy works the bonuses out for itself from the same few numbers:
    //   - The server's copy: damage dealt and taken, healing, shields.
    //   - The owner's copy: cooldowns.
    //   - Every copy: maximum health, attack speed (swing timings are replayed) and movement speed (predicted).
    public class SiegeHero : MonoBehaviour, IAttackSpeedModifier, IMoveSpeedModifier
    {
        public const float MaxArmour = 0.6f, MaxCooldownReduction = 0.4f;

        public int Xp { get; private set; }     // in total, over the whole run
        public int Gold { get; private set; }
        public int Level { get; private set; } = 1;
        public float LevelProgress => SiegeLevels.Progress(Xp);
        public SiegeInventory Items { get; } = new SiegeInventory();
        public SiegeStats Stats { get; private set; } // levels and equipment together

        // Raised on every machine: (hero, new level), and (hero, gold gained, experience gained).
        public static event Action<SiegeHero, int> LevelledUp;
        public static event Action<SiegeHero, int, int> Gained;

        Health health;
        NetPlayer player;
        SiegeTrinkets trinkets;

        void Awake()
        {
            health = GetComponent<Health>();
            player = GetComponent<NetPlayer>();
            trinkets = gameObject.AddComponent<SiegeTrinkets>();
            Refresh();
        }

        void OnDestroy()
        {
            if (trinkets != null) Destroy(trinkets);
            if (health != null) health.SetRunMaxHealth(0f);
            foreach (Ability a in GetComponents<Ability>()) a.RunCooldownScale = 1f;
        }

        public static SiegeHero Of(GameObject go) => go != null && go.TryGetComponent(out SiegeHero hero) ? hero : null;

        // --- Gaining and spending (server) ------------------------------------------------------------------------------

        public void Award(int gold, int xp)
        {
            if (gold <= 0 && xp <= 0) return;
            Set(Xp + xp, Gold + gold);
            Send();
        }

        // Takes the price if it can be paid. The caller changes the equipment and then calls Changed().
        public bool TrySpend(int gold)
        {
            if (gold < 0 || gold > Gold) return false;
            Gold -= gold;
            return true;
        }

        // Server: gold or equipment changed. Works the bonuses out again and tells the other machines.
        public void Changed()
        {
            Refresh();
            Send();
        }

        void Send() => NetGame.Instance.SiegeSendHero(player.OwnerClientId, Xp, Gold, Items.ToArray());

        // Other machines: the server's numbers.
        public void Receive(int xp, int gold, int[] items)
        {
            Items.Set(items);
            Set(xp, gold);
        }

        void Set(int xp, int gold)
        {
            int before = Level, moreXp = xp - Xp, moreGold = gold - Gold;
            Xp = xp;
            Gold = gold;
            Level = SiegeLevels.LevelOf(xp);
            Refresh();
            if (moreXp > 0) Gained?.Invoke(this, Mathf.Max(0, moreGold), moreXp);
            if (Level > before) LevelledUp?.Invoke(this, Level);
        }

        // --- What it adds up to -----------------------------------------------------------------------------------------

        // Also called when a taken upgrade changes a cooldown: RunCooldownScale is the product of both.
        public void Refresh()
        {
            Stats = SiegeLevels.Stats(Level) + Items.Total;
            health.SetRunMaxHealth(Stats.Health);
            TryGetComponent(out SiegeBoons boons);
            float cut = 1f - Mathf.Min(MaxCooldownReduction, Stats.CooldownReduction);
            foreach (Ability a in GetComponents<Ability>())
                a.RunCooldownScale = (SiegeBoons.SlotOf(a) == "LMB" ? 1f : cut) * (boons != null ? boons.CooldownScale(a) : 1f);
        }

        public float AttackSpeedMultiplier => 1f + Stats.AttackSpeed;
        public float MoveSpeedMultiplier => 1f + Stats.MoveSpeed;

        // Server: how much of a hit on this player goes through (Health.DamageScale). Upgrades included.
        public float TakenScale(GameObject source)
        {
            float scale = 1f - Mathf.Min(MaxArmour, Stats.Armour);
            return TryGetComponent(out SiegeBoons boons) ? scale * boons.TakenScale(source) : scale;
        }

        // Server: how much harder `source` hits `victim`, which is being hit right now.
        public static float DealtScale(GameObject source, Health victim)
        {
            SiegeHero hero = Of(source);
            if (hero == null) return 1f;
            return 1f + (victim.ResolvingBasic ? hero.Stats.AttackDamage : hero.Stats.AbilityDamage);
        }
    }
}
