using Anathema.Combat;
using Anathema.Upgrades;
using UnityEngine;

namespace Anathema.Abilities.Vesper
{
    public enum VesperWeapon
    {
        Vigil,       // the starting sword and bracer
        Greathammer,
        Battlestaff
    }

    // Vesper's upgrade list. The bit numbers are the saved/synced identity of each upgrade, so only ever append
    // new ones; never renumber.
    //
    //   Armament - weapon transformations (one at a time).
    //       Greathammer: a two-handed hammer. LMB becomes a heavy sweep, Q a ground-shaking slam; Dusk Lance is kept.
    //       Battlestaff: LMB fires Starfall Orb, which explodes on contact or at the end of its
    //                     range. Q becomes Falling Star.
    //   Ferocity - Oath of Embers, a passive: Vesper's attacks set enemies alight.
    public static class VesperUpgrade
    {
        public const int Greathammer = 0;
        public const int Battlestaff = 1;
        public const int EmberOath = 2;

        public const int GoldOath = 3;

        public const string WeaponGroup = "weapon";
        public const string OrderGroup = "order";   // the Ember and Paladin Orders are mutually exclusive

        public static VesperWeapon WeaponOf(GameObject player)
        {
            if (UpgradeState.Has(player, Greathammer)) return VesperWeapon.Greathammer;
            if (UpgradeState.Has(player, Battlestaff)) return VesperWeapon.Battlestaff;
            return VesperWeapon.Vigil;
        }

        public static bool HasPaladin(GameObject player) => UpgradeState.Has(player, GoldOath);

        public static bool HasEmber(GameObject player) => UpgradeState.Has(player, EmberOath);

        // Oath of Embers tunables.
        public const float BurnPerSecond = 6f;
        public const float BurnSeconds = 4f;
        public const float GroundFireRadius = 1.8f;
        public const float GroundFireSeconds = 4f;
        public const float GroundFirePerSecond = 8f;

        // Under the Oath of Embers, the hit also sets its target alight (only if it lands).
        public static Hit Ignited(GameObject attacker, Hit hit)
        {
            return attacker != null && HasEmber(attacker) ? hit.WithBurn(BurnPerSecond, BurnSeconds) : hit;
        }

        // ---- Talents (appended with the talent trees; TalentTrees arranges them into rows) ----

        public const int VigilStormBracer = 4;
        public const int BladeDiscipline = 5;
        public const int ClosingFire = 6;
        public const int Aftershock = 7;
        public const int Momentum = 8;
        public const int RapidOvercharge = 9;
        public const int Shockburst = 10;
        public const int PathOath = 11;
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
        public const float InterceptorChargeCooldown = 10f;     // each of the two Veilstep charges
        public const float BindingSigilRoot = 1.75f;            // instead of 1.25s
        public const float LongStepRange = 11f;                 // instead of 9m
        public const float ClearMindCooldownScale = 0.75f;
        public const float PaladinArmour = 0.1f;

        public static readonly UpgradeDef[] All =
        {
            new UpgradeDef(Greathammer, UpgradeCategory.Armament, "Greathammer",
                "Bell Strike replaces Vigil Bolt with a wide hammer sweep. Toll of Dusk replaces Vigil Arc and stuns nearby enemies. You keep Dusk Lance.")
                .InGroup(WeaponGroup),
            new UpgradeDef(Battlestaff, UpgradeCategory.Armament, "Battlestaff",
                "Starfall Orb replaces Vigil Bolt and explodes on contact or at maximum range. Falling Star replaces Vigil Arc with a charged blast that panics enemies. You keep Dusk Lance.")
                .InGroup(WeaponGroup),
            new UpgradeDef(EmberOath, UpgradeCategory.Ferocity, "Oath of Embers",
                "Ember Torrent replaces Dusk Lance with a 2s cone of flame. Twilight Seal, Veilstep, Nightfall, Vigil Arc, Starfall Orb and hammer hits ignite enemies for 6 damage per second for 4s. Vigil Arc and Toll of Dusk leave burning ground.")
                .InGroup(OrderGroup),
            new UpgradeDef(GoldOath, UpgradeCategory.Endurance, "Oath of Gold",
                "Take 10% less damage from every hit. Once per round, a lethal hit leaves you at 1 health and grants immunity for 2s.")
                .Armour(PaladinArmour).LastStand().InGroup(OrderGroup),

            new UpgradeDef(VigilStormBracer, UpgradeCategory.Armament, "Vigil & Bracer",
                "Sustained ranged damage with a melee area attack.").InGroup(WeaponGroup),
            new UpgradeDef(BladeDiscipline, UpgradeCategory.Ferocity, "Blade Discipline",
                "Empowered Vigil Arc range increased by 0.8m."),
            new UpgradeDef(ClosingFire, UpgradeCategory.Ferocity, "Fading Light",
                "Veilstep grants 30% Vigil Bolt attack speed for 3s."),
            new UpgradeDef(Aftershock, UpgradeCategory.Ferocity, "Aftershock",
                "Toll of Dusk repeats after 0.5s for 7 damage."),
            new UpgradeDef(Momentum, UpgradeCategory.Ferocity, "Momentum",
                "Toll of Dusk hits reduce the next Bell Strike wind-up by 40%."),
            new UpgradeDef(RapidOvercharge, UpgradeCategory.Ferocity, "Rapid Overcharge",
                "Falling Star's charge time reduced to 0.6s."),
            new UpgradeDef(Shockburst, UpgradeCategory.Ferocity, "Shockburst",
                "Falling Star knocks enemies back 2m."),
            new UpgradeDef(PathOath, UpgradeCategory.Ferocity, "Oath of Paths",
                "Veilstep gains a second charge, 10s recharge each."),
            new UpgradeDef(BindingSigil, UpgradeCategory.Endurance, "Binding Sigil",
                "Twilight Seal's root lasts 1.75s."),
            new UpgradeDef(LongStep, UpgradeCategory.Endurance, "Long Step",
                "Mirror Guard teleport range increased to 11m."),
            new UpgradeDef(ClearMind, UpgradeCategory.Endurance, "Clear Mind",
                "Dusk Lance and Ember Torrent recharge 25% faster."),
        };
    }
}
