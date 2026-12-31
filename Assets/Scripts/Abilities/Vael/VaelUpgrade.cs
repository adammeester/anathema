using Anathema.Upgrades;
using UnityEngine;

namespace Anathema.Abilities.Vael
{
    // Vael's upgrade list. The bit numbers are the saved/synced identity of each upgrade, so only ever append
    // new ones; never renumber.
    //
    //   Armament  - Stormstaff (Spark Lance becomes Gale Sweep, Forked Sky becomes Stormbreak, and Siphon Current unlocks).
    //   Endurance - Storm Shelter (more max health), Cloud Mantle (a shield when she teleports).
    //   Ferocity  - Arc Conduit (Forked Sky bounces to every Stormmarked enemy).
    public static class VaelUpgrade
    {
        public const int ArcConduit = 0;
        public const int WardedMind = 1;
        public const int CloudMantle = 2;
        public const int ForceStave = 3;

        public const string WeaponGroup = "weapon";

        // True while this Vael wields the Stormstaff. Reads the synced upgrade mask, so replicas agree with the owner.
        public static bool HoldsStave(GameObject player) => UpgradeState.Has(player, ForceStave);

        // Tunables shared with the code that applies them.
        public const float WardedMindHealth = 50f;
        public const float ConduitDamageScale = 0.6f;     // of Forked Sky's base damage, per bounce
        public const float CloudMantleStrength = 35f;
        public const float CloudMantleSeconds = 4f;

        // ---- Talents (appended with the talent trees; TalentTrees arranges them into rows) ----

        public const int Skycaller = 4;
        public const int LingeringCharge = 5;
        public const int HeavyThird = 6;
        public const int RollingThunder = 7;
        public const int QuickSnap = 8;
        public const int Overload = 9;
        public const int ScorchedStep = 10;
        public const int Backlash = 11;
        public const int SlipTheChains = 12;

        public const float LingeringChargeSeconds = 9f;         // instead of 6s
        public const float HeavyThirdKnockback = 3f;            // instead of 1.8m
        public const float RollingThunderRefund = 1f;                // seconds off Stormbreak per enemy hit...
        public const float RollingThunderMaxRefund = 2f;             // ...up to this much per slam
        public const float QuickSnapWindup = 0.3f;              // instead of 0.5s
        public const float OverloadStun = 2f;                   // Fulminating Bind on a Stormmarked enemy, instead of 1.5s
        public const float ScorchedStepRadius = 2.7f;           // instead of 2.2m
        public const float BacklashRadius = 3f;
        public const float BacklashKnockback = 2.5f;
        public const float BacklashSeconds = 0.25f;
        public const float SlipTheChainsSeconds = 2f;           // of Hasted's standard speed

        public static bool Has(GameObject vael, int bit) => vael != null && UpgradeState.Has(vael, bit);

        // How long her attacks leave an enemy Stormmarked (Lingering Storm lengthens it).
        public static float ChargedSeconds(GameObject vael, float normal) => Has(vael, LingeringCharge) ? LingeringChargeSeconds : normal;

        public static readonly UpgradeDef[] All =
        {
            new UpgradeDef(ForceStave, UpgradeCategory.Armament, "Stormstaff - The Sentinel",
                "Close-range control. Spark Lance becomes Gale Sweep, a wide melee arc whose third swing hits harder and shoves enemies back; Forked Sky becomes Stormbreak, a shockwave around you that damages and marks everything it hits. Unlocks Siphon Current (Shift+RMB) but loses Howling Gale (Shift+E).")
                .InGroup(WeaponGroup),
            new UpgradeDef(ArcConduit, UpgradeCategory.Ferocity, "Arc Conduit",
                "Forked Sky also bounces once to every Stormmarked enemy it has not already struck, for 60% damage each (plus the usual 40% for being Stormmarked)."),
            new UpgradeDef(WardedMind, UpgradeCategory.Endurance, "Storm Shelter",
                "+50 maximum health.").Health(WardedMindHealth),
            new UpgradeDef(CloudMantle, UpgradeCategory.Endurance, "Cloud Mantle",
                "Flashstep wraps you in a shield that soaks 35 damage for 4s."),

            new UpgradeDef(Skycaller, UpgradeCategory.Armament, "Skycaller",
                "Ranged attacks deal extra damage against Stormmarked enemies.").InGroup(WeaponGroup),
            new UpgradeDef(LingeringCharge, UpgradeCategory.Ferocity, "Lingering Storm",
                "Stormmarked lasts 9s."),
            new UpgradeDef(HeavyThird, UpgradeCategory.Ferocity, "Third Squall",
                "Third Gale Sweep knocks back 3m."),
            new UpgradeDef(RollingThunder, UpgradeCategory.Ferocity, "Rolling Thunder",
                "Stormbreak's cooldown reduced by 1s per enemy hit (max 2s)."),
            new UpgradeDef(QuickSnap, UpgradeCategory.Ferocity, "Sudden Thunder",
                "Thunderclap's wind-up reduced to 0.3s."),
            new UpgradeDef(Overload, UpgradeCategory.Ferocity, "Overload",
                "Fulminating Bind stuns Stormmarked enemies for 2s."),
            new UpgradeDef(ScorchedStep, UpgradeCategory.Ferocity, "Blue Cinders",
                "Flashstep's fire radius increased to 2.7m."),
            new UpgradeDef(Backlash, UpgradeCategory.Endurance, "Backlash",
                "Gale Ward knocks enemies within 3m back 2.5m when destroyed."),
            new UpgradeDef(SlipTheChains, UpgradeCategory.Endurance, "Slip the Chains",
                "Flashstep removes slows and grants 15% movement speed for 2s."),
        };
    }
}
