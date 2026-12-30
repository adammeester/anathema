using Anathema.Upgrades;
using UnityEngine;

namespace Anathema.Abilities.Psyker
{
    // The Psyker's upgrade list. The bit numbers are the saved/synced identity of each upgrade, so only ever append
    // new ones; never renumber.
    //
    //   Armament  - Force Stave (Warp Bolt becomes Stave Sweep, Chain Lightning becomes Kine Slam, and Mind Leech unlocks).
    //   Endurance - Warded Mind (more max health), Warp Ward (a shield when she teleports).
    //   Ferocity  - Arc Conduit (Chain Lightning bounces to every Charged enemy).
    public static class PsykerUpgrade
    {
        public const int ArcConduit = 0;
        public const int WardedMind = 1;
        public const int WarpWard = 2;
        public const int ForceStave = 3;

        public const string WeaponGroup = "weapon";

        // True while this Psyker wields the Force Stave. Reads the synced upgrade mask, so replicas agree with the owner.
        public static bool HoldsStave(GameObject player) => UpgradeState.Has(player, ForceStave);

        // Tunables shared with the code that applies them.
        public const float WardedMindHealth = 50f;
        public const float ConduitDamageScale = 0.6f;     // of Chain Lightning's base damage, per bounce
        public const float WarpWardStrength = 35f;
        public const float WarpWardSeconds = 4f;

        // ---- Talents (appended with the talent trees; TalentTrees arranges them into rows) ----

        public const int WarpLightning = 4;
        public const int LingeringCharge = 5;
        public const int HeavyThird = 6;
        public const int KineSurge = 7;
        public const int QuickSnap = 8;
        public const int Overload = 9;
        public const int ScorchedStep = 10;
        public const int Backlash = 11;
        public const int SlipTheChains = 12;

        public const float LingeringChargeSeconds = 9f;         // instead of 6s
        public const float HeavyThirdKnockback = 3f;            // instead of 1.8m
        public const float KineSurgeRefund = 1f;                // seconds off Kine Slam per enemy hit...
        public const float KineSurgeMaxRefund = 2f;             // ...up to this much per slam
        public const float QuickSnapWindup = 0.3f;              // instead of 0.5s
        public const float OverloadStun = 2f;                   // Cripple on a Charged enemy, instead of 1.5s
        public const float ScorchedStepRadius = 2.7f;           // instead of 2.2m
        public const float BacklashRadius = 3f;
        public const float BacklashKnockback = 2.5f;
        public const float BacklashSeconds = 0.25f;
        public const float SlipTheChainsSeconds = 2f;           // of Hasted's standard speed

        public static bool Has(GameObject psyker, int bit) => psyker != null && UpgradeState.Has(psyker, bit);

        // How long her attacks leave an enemy Charged (Lingering Charge lengthens it).
        public static float ChargedSeconds(GameObject psyker, float normal) => Has(psyker, LingeringCharge) ? LingeringChargeSeconds : normal;

        public static readonly UpgradeDef[] All =
        {
            new UpgradeDef(ForceStave, UpgradeCategory.Armament, "Force Stave - The Sentinel",
                "Close-range control. Warp Bolt becomes Stave Sweep, a wide melee arc whose third swing hits harder and shoves enemies back; Chain Lightning becomes Kine Slam, a shockwave around you that damages and Charges everything it hits. Unlocks Mind Leech (Shift+RMB) but loses Psychic Scream (Shift+E).")
                .InGroup(WeaponGroup),
            new UpgradeDef(ArcConduit, UpgradeCategory.Ferocity, "Arc Conduit",
                "Chain Lightning also bounces once to every Charged enemy it has not already struck, for 60% damage each (plus the usual 40% for being Charged)."),
            new UpgradeDef(WardedMind, UpgradeCategory.Endurance, "Warded Mind",
                "+50 maximum health.").Health(WardedMindHealth),
            new UpgradeDef(WarpWard, UpgradeCategory.Endurance, "Warp Ward",
                "Warp Step wraps you in a shield that soaks 35 damage for 4s."),

            new UpgradeDef(WarpLightning, UpgradeCategory.Armament, "Warp Lightning",
                "Ranged damage that rewards applying Charged.").InGroup(WeaponGroup),
            new UpgradeDef(LingeringCharge, UpgradeCategory.Ferocity, "Lingering Charge",
                "Charged lasts 9s."),
            new UpgradeDef(HeavyThird, UpgradeCategory.Ferocity, "Heavy Third",
                "Third Stave Sweep knocks back 3m."),
            new UpgradeDef(KineSurge, UpgradeCategory.Ferocity, "Kine Surge",
                "Kine Slam's cooldown reduced by 1s per enemy hit (max 2s)."),
            new UpgradeDef(QuickSnap, UpgradeCategory.Ferocity, "Quick Snap",
                "Discharge's wind-up reduced to 0.3s."),
            new UpgradeDef(Overload, UpgradeCategory.Ferocity, "Overload",
                "Cripple stuns Charged enemies for 2s."),
            new UpgradeDef(ScorchedStep, UpgradeCategory.Ferocity, "Scorched Step",
                "Warp Step's fire radius increased to 2.7m."),
            new UpgradeDef(Backlash, UpgradeCategory.Endurance, "Backlash",
                "Psychic Barrier knocks enemies within 3m back 2.5m when destroyed."),
            new UpgradeDef(SlipTheChains, UpgradeCategory.Endurance, "Slip the Chains",
                "Warp Step removes slows and grants 15% movement speed for 2s."),
        };
    }
}
