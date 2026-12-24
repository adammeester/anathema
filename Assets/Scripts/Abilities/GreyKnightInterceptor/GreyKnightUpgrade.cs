using Anathema.Combat;
using Anathema.Upgrades;
using UnityEngine;

namespace Anathema.Abilities.GreyKnightInterceptor
{
    public enum GreyKnightWeapon
    {
        Halberd,       // the starting Nemesis halberd and storm bolter
        Daemonhammer,
        Psycannon
    }

    // The Grey Knight's upgrade list. The bit numbers are the saved/synced identity of each upgrade, so only ever append
    // new ones; never renumber.
    //
    //   Armament - weapon transformations (one at a time).
    //       Daemonhammer: a two-handed hammer. LMB becomes a heavy sweep, Q a ground-shaking slam; Smite is kept.
    //       Psycannon:    a two-handed cannon. LMB fires an energy shell that explodes on contact or at the end of its
    //                     range; Q becomes a cannon bash. Smite is kept.
    //   Ferocity - Purifier Order, a passive: the helmet turns white and the Grey Knight's attacks set enemies alight.
    public static class GreyKnightUpgrade
    {
        public const int Daemonhammer = 0;
        public const int Psycannon = 1;
        public const int PurifierOrder = 2;

        public const int PaladinOrder = 3;

        public const string WeaponGroup = "weapon";
        public const string OrderGroup = "order";   // the Purifier and Paladin Orders are mutually exclusive

        public static GreyKnightWeapon WeaponOf(GameObject player)
        {
            if (UpgradeState.Has(player, Daemonhammer)) return GreyKnightWeapon.Daemonhammer;
            if (UpgradeState.Has(player, Psycannon)) return GreyKnightWeapon.Psycannon;
            return GreyKnightWeapon.Halberd;
        }

        public static bool HasPaladin(GameObject player) => UpgradeState.Has(player, PaladinOrder);

        public static bool HasPurifier(GameObject player) => UpgradeState.Has(player, PurifierOrder);

        // Purifier Order tunables.
        public const float BurnPerSecond = 6f;
        public const float BurnSeconds = 4f;
        public const float GroundFireRadius = 1.8f;
        public const float GroundFireSeconds = 4f;
        public const float GroundFirePerSecond = 8f;

        // Under the Purifier Order, the hit also sets its target alight (only if it lands).
        public static Hit Ignited(GameObject attacker, Hit hit)
        {
            return attacker != null && HasPurifier(attacker) ? hit.WithBurn(BurnPerSecond, BurnSeconds) : hit;
        }

        // ---- Talents (appended with the talent trees; TalentTrees arranges them into rows) ----

        public const int HalberdStormBolter = 4;
        public const int BladeDiscipline = 5;
        public const int ClosingFire = 6;
        public const int Aftershock = 7;
        public const int Momentum = 8;
        public const int RapidOvercharge = 9;
        public const int Shockburst = 10;
        public const int InterceptorOrder = 11;
        public const int BindingSigil = 12;
        public const int LongStep = 13;
        public const int ClearMind = 14;

        public const float BladeDisciplineRange = 0.8f;         // extra reach on an empowered sweep
        public const float ClosingFireAttackSpeed = 0.3f;
        public const float ClosingFireSeconds = 3f;
        public const float AftershockDelay = 0.5f;
        public const float AftershockDamageScale = 0.5f;        // of the slam (14 -> 7); the repeat does not stun
        public const float MomentumWindupScale = 0.6f;          // the next hammer sweep after a slam that hits
        public const float MomentumWindow = 3f;
        public const float RapidOverchargeWindup = 0.6f;        // instead of 0.8s
        public const float ShockburstKnockback = 2f;
        public const float ShockburstSeconds = 0.2f;
        public const float InterceptorChargeCooldown = 10f;     // each of the two Teleport Strike charges
        public const float BindingSigilRoot = 1.75f;            // instead of 1.25s
        public const float LongStepRange = 11f;                 // instead of 9m
        public const float ClearMindCooldownScale = 0.75f;
        public const float PaladinArmour = 0.1f;

        public static readonly UpgradeDef[] All =
        {
            new UpgradeDef(Daemonhammer, UpgradeCategory.Armament, "Daemonhammer - The Purge",
                "Two-handed melee control. Attack becomes a slower, wider hammer sweep with more reach; Sweep (Q) becomes a light ground slam that stuns everything it catches. Less damage than the halberd and no ranged attack, in exchange for the stun. Smite is kept. Replaces the halberd and storm bolter.")
                .InGroup(WeaponGroup),
            new UpgradeDef(Psycannon, UpgradeCategory.Armament, "Psycannon - The Cleanser",
                "Two-handed heavy weapon. Attack fires a ball of psychic energy that explodes on contact or at the end of its range, damaging everything around it; Sweep (Q) becomes the Overcharged Round, a slow-charging shell with a huge blast that panics everything it hits. Smite is kept. Replaces the halberd and storm bolter.")
                .InGroup(WeaponGroup),
            new UpgradeDef(PurifierOrder, UpgradeCategory.Ferocity, "Purifier Order",
                "Your helmet and shoulders turn white. Purifying Flame replaces Smite: a 2s short-range flame-thrower that damages every enemy in its cone and keeps them burning while they stay in it. Consecrate, Teleport Strike, Purgatus, Sweep, the Psycannon and the Daemonhammer also set enemies on fire (6 damage per second for 4s); the halberd sweep leaves burning ground, and so does the hammer slam (but not its swings).")
                .InGroup(OrderGroup),
            new UpgradeDef(PaladinOrder, UpgradeCategory.Endurance, "Paladin Order",
                "Your helmet and shoulders turn gold. Sanctified armour: 10% less damage from every hit. Martyr's Resolve: once per round, a hit that would kill you leaves you on 1 health and immune for 2s.")
                .Armour(PaladinArmour).LastStand().InGroup(OrderGroup),

            new UpgradeDef(HalberdStormBolter, UpgradeCategory.Armament, "Halberd & Storm Bolter",
                "Sustained ranged damage with a melee area attack.").InGroup(WeaponGroup),
            new UpgradeDef(BladeDiscipline, UpgradeCategory.Ferocity, "Blade Discipline",
                "Empowered sweep range increased by 0.8m."),
            new UpgradeDef(ClosingFire, UpgradeCategory.Ferocity, "Closing Fire",
                "Teleport Strike grants 30% bolter attack speed for 3s."),
            new UpgradeDef(Aftershock, UpgradeCategory.Ferocity, "Aftershock",
                "Ground slam repeats after 0.5s for 7 damage."),
            new UpgradeDef(Momentum, UpgradeCategory.Ferocity, "Momentum",
                "Slam hits reduce the next sweep's wind-up by 40%."),
            new UpgradeDef(RapidOvercharge, UpgradeCategory.Ferocity, "Rapid Overcharge",
                "Overcharged Round's charge time reduced to 0.6s."),
            new UpgradeDef(Shockburst, UpgradeCategory.Ferocity, "Shockburst",
                "Overcharged Round knocks enemies back 2m."),
            new UpgradeDef(InterceptorOrder, UpgradeCategory.Ferocity, "Interceptor Order",
                "Teleport Strike gains a second charge, 10s recharge each."),
            new UpgradeDef(BindingSigil, UpgradeCategory.Endurance, "Binding Sigil",
                "Consecrate's root lasts 1.75s."),
            new UpgradeDef(LongStep, UpgradeCategory.Endurance, "Long Step",
                "Counter teleport range increased to 11m."),
            new UpgradeDef(ClearMind, UpgradeCategory.Endurance, "Clear Mind",
                "Smite and Purifying Flame recharge 25% faster."),
        };
    }
}
