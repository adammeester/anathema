using Anathema.Upgrades;
using UnityEngine;

namespace Anathema.Abilities.Varkesh
{
    public enum VarkeshBreath { Volley, InfernalBreath, FurnaceGlob }

    // Varkesh's talents. The bit numbers are the saved/synced identity of each one, so only ever append new ones;
    // never renumber. The breath attack (RMB) is his row 1 choice. The claw, tendrils and the rest of his
    // kit are the same in every build. How they are arranged into rows is in TalentTrees.
    public static class VarkeshUpgrade
    {
        public const int CinderVolley = 0;
        public const int FocusedHeat = 1;
        public const int StalkingFire = 2;
        public const int SearingBind = 3;
        public const int InfernalBreath = 4;
        public const int LingeringHeat = 5;
        public const int SmoulderingGround = 6;
        public const int ScorchedFlesh = 7;
        public const int FurnaceSpit = 8;
        public const int Flashpoint = 9;
        public const int ScaleBreaker = 10;
        public const int PointBlank = 11;
        public const int SharpenedTalons = 12;
        public const int EndlessHunt = 13;
        public const int DeepEruption = 14;
        public const int IronScales = 15;
        public const int SlowBurn = 16;
        public const int PatientPredator = 17;

        public const string WeaponGroup = "breath attack";

        // Cinder Volley.
        public const float FocusedHeatSpread = 14f;               // degrees, instead of 20
        public const float StalkingFireMove = 0.85f;             // movement speed while firing, instead of 60%
        public const int SearingBindHits = 8;                     // of the 12 bullets, on one enemy
        public const float SearingBindSlow = 0.3f;
        public const float SearingBindSeconds = 1.5f;

        // Infernal Breath.
        public const float LingeringHeatSeconds = 4.5f;           // instead of 3s
        public const float SmoulderingGroundRadius = 2f;
        public const float SmoulderingGroundSeconds = 3f;
        public const float SmoulderingGroundDamagePerSecond = 6f;
        public const float ScorchedFleshHealCut = 0.3f;

        // Furnace Spit.
        public const float FlashpointScale = 1.3f;
        public const float ScaleBreakerShieldScale = 2.5f;         // instead of 2x
        public const float ScaleBreakerPierce = 0.5f;
        public const float PointBlankRange = 4f;
        public const float PointBlankDamage = 6f;

        // Shared.
        public const float ItchinChargeTime = 6f;               // the claw's charge, instead of 8s
        public const float EndlessHuntDamage = 12f;              // Hunting Rush's second enemy
        public const float DeepEruptionRadius = 3f;              // instead of 2.4m
        public const float IronScalesShare = 0.3f;              // of damage deferred to the Pain pool, instead of 20%
        public const float SlowBurnSeconds = 4.5f;            // the Pain pool's length, instead of 3s
        public const float PatientPredatorGuard = 1.5f;              // Bared Fangs's guard, instead of 1.2s

        public static bool Has(GameObject nob, int bit) => UpgradeState.Has(nob, bit);

        public static VarkeshBreath GunOf(GameObject nob)
        {
            if (Has(nob, InfernalBreath)) return VarkeshBreath.InfernalBreath;
            if (Has(nob, FurnaceSpit)) return VarkeshBreath.FurnaceGlob;
            return VarkeshBreath.Volley;
        }

        public static readonly UpgradeDef[] All =
        {
            new UpgradeDef(CinderVolley, UpgradeCategory.Armament, "Cinder Volley",
                "Sustained fire that rewards close range. Up to 36 damage, 5s cooldown.").InGroup(WeaponGroup),
            new UpgradeDef(FocusedHeat, UpgradeCategory.Ferocity, "Focused Heat",
                "Spread reduced to 14 degrees."),
            new UpgradeDef(StalkingFire, UpgradeCategory.Ferocity, "Stalking Fire",
                "Movement speed while firing increased to 85%."),
            new UpgradeDef(SearingBind, UpgradeCategory.Ferocity, "Searing Bind",
                "8+ hits on one enemy slow by 30% for 1.5s."),
            new UpgradeDef(InfernalBreath, UpgradeCategory.Armament, "Infernal Breath",
                "Close-range cone. 24 damage over 1.5s and burning, 6s cooldown.").InGroup(WeaponGroup),
            new UpgradeDef(LingeringHeat, UpgradeCategory.Ferocity, "Lingering Heat",
                "Burning lasts 4.5s."),
            new UpgradeDef(SmoulderingGround, UpgradeCategory.Ferocity, "Smouldering Ground",
                "Magma Seed burns a 2m area for 3s, 6 damage per second."),
            new UpgradeDef(ScorchedFlesh, UpgradeCategory.Ferocity, "Scorched Flesh",
                "Burning reduces healing by 30%."),
            new UpgradeDef(FurnaceSpit, UpgradeCategory.Armament, "Furnace Spit",
                "Slow area projectile. 28 damage, 7s cooldown, double damage to shields.").InGroup(WeaponGroup),
            new UpgradeDef(Flashpoint, UpgradeCategory.Ferocity, "Flashpoint",
                "Projectile speed increased by 30%."),
            new UpgradeDef(ScaleBreaker, UpgradeCategory.Ferocity, "Scale Breaker",
                "2.5x shield damage, 50% armour penetration."),
            new UpgradeDef(PointBlank, UpgradeCategory.Ferocity, "Point Blank",
                "6 additional damage within 4m."),
            new UpgradeDef(SharpenedTalons, UpgradeCategory.Ferocity, "Sharpened Talons",
                "The claw charges in 6s."),
            new UpgradeDef(EndlessHunt, UpgradeCategory.Ferocity, "Endless Hunt",
                "Hunting Rush can hit a second enemy, for 12 damage."),
            new UpgradeDef(DeepEruption, UpgradeCategory.Ferocity, "Deep Eruption",
                "Magma Seed's radius increased to 3m."),
            new UpgradeDef(IronScales, UpgradeCategory.Endurance, "Iron Scales",
                "30% of damage taken is deferred to the Pain pool."),
            new UpgradeDef(SlowBurn, UpgradeCategory.Endurance, "Slow Burn",
                "The Pain pool lasts 4.5s."),
            new UpgradeDef(PatientPredator, UpgradeCategory.Endurance, "Patient Predator",
                "Bared Fangs guards you for 1.5s."),
        };
    }
}
