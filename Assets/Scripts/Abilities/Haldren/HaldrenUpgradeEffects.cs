using System.Collections.Generic;
using Anathema.Combat;
using Anathema.Upgrades;
using UnityEngine;

namespace Anathema.Abilities.Haldren
{
    // Applies Haldren's non-weapon upgrades and the Hunting Fury passive plumbing. Added by UpgradeState at runtime.
    // Owner machine only: damage, healing and cooldowns are all resolved there.
    public class HaldrenUpgradeEffects : MonoBehaviour
    {
        Health health;
        UpgradeState upgrades;
        HuntingFury rage;
        WolfRush rush;
        SavageReversal counter;
        bool defiantUsed;

        void Awake()
        {
            health = GetComponent<Health>();
            upgrades = GetComponent<UpgradeState>();
            rush = GetComponent<WolfRush>();
            counter = GetComponent<SavageReversal>();
            rage = HuntingFury.EnsureOn(gameObject); // the Hunting Fury passive is part of the base kit
        }

        void OnEnable()
        {
            if (health == null) health = GetComponent<Health>();
            health.Damaged += OnDamaged;
        }

        void OnDisable()
        {
            health.Damaged -= OnDamaged;
        }

        void Update()
        {
            // Defiant Roar is once per round: it rearms in the prep phase before each round (healing back to full
            // mid-round must not rearm it). It fires where damage is resolved (see OnDamaged), so it rearms there.
            if (health.IsAuthority && Anathema.Net.NetGame.InPrep) defiantUsed = false;

            // Relentless Pursuit's speed per Hunting Fury stack: every copy needs it, since the server simulates movement too.
            rage.MovePerStack = upgrades.Has(HaldrenUpgrade.RelentlessPursuit) ? HaldrenUpgrade.PursuitMovePerStack : 0f;

            if (health.IsReplica) return;

            if (rush != null) rush.CooldownScale = upgrades.Has(HaldrenUpgrade.GoreRush) ? HaldrenUpgrade.GoreRushCooldownScale : 1f;
            if (counter != null) counter.CooldownScale = upgrades.Has(HaldrenUpgrade.VengefulBlood) ? HaldrenUpgrade.VengefulCooldownScale : 1f;

            bool furious = upgrades.Has(HaldrenUpgrade.HaldrensFury) && !health.IsDead
                           && health.Normalized < HaldrenUpgrade.FuryHealthThreshold;
            // Hunting Fury is the twin axes' passive; the Claymore and Greataxe replace it with their own.
            rage.Suppressed = HaldrenWeapons.Of(gameObject) != HaldrenWeapon.TwinAxes;
            rage.ExtraAttackSpeed = furious ? HaldrenUpgrade.FuryAttackSpeed : 0f;
        }

        // Runs where damage is resolved (the server's copy online): Iron Hide's armour must be there to count, and
        // Defiant Roar's heal and enrage are decided there (the enrage is forwarded to Haldren's own machine).
        void OnDamaged(Health _, float amount, GameObject source)
        {
            if (!health.IsAuthority || health.IsDead) return;

            if (upgrades.Has(HaldrenUpgrade.FeelNoPain) && amount >= HaldrenUpgrade.FeelNoPainHit)
                health.GrantTemporaryArmor(HaldrenUpgrade.FeelNoPainReduction, HaldrenUpgrade.FeelNoPainSeconds);

            if (upgrades.Has(HaldrenUpgrade.DefiantRoar) && !defiantUsed && health.Normalized < HaldrenUpgrade.DefiantThreshold)
            {
                defiantUsed = true;
                health.HealPermanent(health.Max * HaldrenUpgrade.DefiantHealFraction);
                Enraged.Apply(gameObject, HaldrenUpgrade.DefiantEnrageSeconds);
            }
        }

        // ---- Called by Haldren's attacks ---------------------------------------------------------------------

        // A melee hit landed for `dealt` damage: build Hunting Fury and drink the blood.
        public static void RegisterHit(GameObject berserker, float dealt)
        {
            if (berserker == null) return;

            GainHuntingFury(berserker);

            if (UpgradeState.Has(berserker, HaldrenUpgrade.CrimsonCommunion) && berserker.TryGetComponent(out Health health))
                health.Heal(dealt * HaldrenUpgrade.CommunionHealFraction);
        }

        // One Hunting Fury stack (with Crimson Momentum's bigger cap and longer window).
        public static void GainHuntingFury(GameObject berserker)
        {
            bool momentum = UpgradeState.Has(berserker, HaldrenUpgrade.CrimsonMomentum);
            HuntingFury.Gain(berserker,
                HuntingFury.DefaultMaxStacks + (momentum ? HaldrenUpgrade.MomentumExtraStacks : 0),
                momentum ? HaldrenUpgrade.MomentumWindow : HuntingFury.DefaultWindow);
        }

        // The Claymore's armour piercing / shield breaking: its base value, or Whetted Edge's stronger one.
        public static float Pierce(GameObject berserker, float basePierce)
        {
            return UpgradeState.Has(berserker, HaldrenUpgrade.WhettedEdge) ? HaldrenUpgrade.WhettedPierce : basePierce;
        }

        public static float ShieldBreak(GameObject berserker, float baseShieldBreak)
        {
            return UpgradeState.Has(berserker, HaldrenUpgrade.WhettedEdge) ? HaldrenUpgrade.WhettedShieldBreak : baseShieldBreak;
        }

        // Hamstring and Gore Rush leave the target bleeding (only if the hit lands).
        public static Hit WithUpgradeBleed(Hit hit)
        {
            return hit.WithBleed(HaldrenUpgrade.UpgradeBleedPerSecond, HaldrenUpgrade.UpgradeBleedSeconds);
        }

        // What every landed Haldren melee hit does for its owner: energy, Hunting Fury, Crimson Communion and the blood spray.
        public static System.Action<bool> OnMeleeResult(GameObject berserker, Energy energy, float energyGain, float dealt,
            Health target, Vector3 direction, float bloodScale, bool squelchy = false)
        {
            return landed =>
            {
                if (!landed) return;
                if (energy != null) energy.Gain(energyGain);
                RegisterHit(berserker, dealt);
                MeleeSound.ChainImpact(at: berserker != null ? berserker.transform.position : (Vector3?)null);
                if (target != null) BloodImpact.Play(target.transform.position + Vector3.up, direction, bloodScale, squelchy);
            };
        }

        // Winter Cull: finishing the wounded hurts more.
        public static float DamageScale(GameObject berserker, Health target)
        {
            if (target != null && target.Normalized < HaldrenUpgrade.SkulltakerThreshold
                && UpgradeState.Has(berserker, HaldrenUpgrade.Skulltaker))
                return 1f + HaldrenUpgrade.SkulltakerBonus;
            return 1f;
        }
    }

    // Which weapon the Haldren is wielding (weapon talents). Works on replicas too: the owned mask is synced.
    public enum HaldrenWeapon
    {
        TwinAxes,
        Greataxe,
        Claymore
    }

    public static class HaldrenWeapons
    {
        public static HaldrenWeapon Of(GameObject berserker)
        {
            if (UpgradeState.Has(berserker, HaldrenUpgrade.Greataxe)) return HaldrenWeapon.Greataxe;
            if (UpgradeState.Has(berserker, HaldrenUpgrade.Claymore)) return HaldrenWeapon.Claymore;
            return HaldrenWeapon.TwinAxes;
        }

        // Every living enemy whose body lies within `reach` of `origin` and inside the `arc` around `aim`.
        // The returned list and the collider buffer are reused between calls (no allocation per swing), so enumerate
        // the result straight away and do not keep it.
        static readonly Collider[] hitBuffer = new Collider[256];
        static readonly List<Health> foundBuffer = new List<Health>();

        public static List<Health> EnemiesInCone(GameObject attacker, Health self, Vector3 origin, Vector3 aim, float reach, float arc)
        {
            var found = foundBuffer;
            found.Clear();
            int count = Physics.OverlapSphereNonAlloc(origin + Vector3.up, reach, hitBuffer, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider c = hitBuffer[i];
                Health target = c.GetComponentInParent<Health>();
                if (target == null || target.Team == self.Team || target.IsDead || found.Contains(target)) continue;

                Vector3 to = c.ClosestPoint(origin) - origin;
                to.y = 0f;
                if (to.sqrMagnitude > 0.0001f && Vector3.Angle(aim, to) > arc * 0.5f) continue;
                found.Add(target);
            }
            return found;
        }
    }
}
