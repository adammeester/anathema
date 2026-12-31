using Anathema.Upgrades;
using UnityEngine;

namespace Anathema.Abilities.Torvald
{
    // Torvald's upgrade list. The bit numbers are the saved/synced identity of each upgrade, so only ever append
    // new ones; never renumber or reuse a retired bit.
    //
    // Row 1 is the weapon fork: the Forgehammer, or the Furnace Bombard that makes him a ranged character.
    public static class TorvaldUpgrade
    {
        public const string WeaponGroup = "TorvaldWeapon";

        // Armament
        public const int FurnaceBombard = 0;

        // Endurance
        public const int ThickSkull = 1;
        public const int ReinforcedSlab = 2;

        // Ferocity
        public const int Bonebreaker = 3;
        public const int Headlong = 4;

        // Hammer only (appended). Bits 5 (Bodyguard) and 8 (Bone Rattler) are retired: too strong.
        public const int BigSwings = 6;         // Armament
        public const int GroundPounder = 7;     // Ferocity
        public const int Haymaker = 9;          // Armament: a Forgehammer talent

        // Tunables shared with the code that applies them.
        public const float ThickSkullHealth = 25f;
        public const float ReinforcedSlabStaminaScale = 1.4f;   // Ox Guard stamina
        public const float BonebreakerSlow = 0.45f;             // Horn Strike slow, instead of 30%...
        public const float BonebreakerSlowSeconds = 2.5f;       // ...for 2.5s instead of 2s
        public const float HeadlongCooldownScale = 0.75f;       // Stampede

        public const float BigSwingsArc = 150f;                 // instead of 110
        public const float BigSwingsRangeBonus = 0.5f;          // 2.6m -> 3.1m

        public const float GroundPounderRadius = 3.6f;          // Anvil Crash hits all around him
        public const float GroundPounderStun = 1f;              // instead of 0.75s

        public const float HaymakerCooldown = 10f;              // the passive charge; the hammer glows while it is ready
        public const float HaymakerDamageScale = 1.5f;
        public const float HaymakerShove = 3f;                  // instead of 1.5m
        public const float HaymakerPinStun = 0.75f;             // knocked into terrain

        public static bool HasGauntlet(GameObject torvald) => UpgradeState.Has(torvald, FurnaceBombard);
        public static bool Has(GameObject torvald, int bit) => UpgradeState.Has(torvald, bit);

        // ---- Talents (appended with the talent trees; TalentTrees arranges them into rows) ----

        public const int Forgehammer = 10;
        public const int ShortFuse = 11;
        public const int ClusterShell = 12;
        public const int Suppression = 13;
        public const int GoodCatch = 14;
        public const int GetBehindMe = 15;
        public const int Stubborn = 16;

        public const float ShortFuseMinRange = 2.5f;            // instead of 4m
        public const float ShortFuseFlightTime = 0.45f;         // instead of 0.6s
        public const float ClusterDamage = 8f;                  // Cinder Shell's second explosion...
        public const float ClusterDelay = 0.35f;                // ...this long after the first
        public const float SuppressionSlowSeconds = 2.5f;       // instead of 1.5s
        public const float GoodCatchRefund = 3f;                // seconds off Iron Hook when it lands on an enemy
        public const float GetBehindMeBarrier = 20f;
        public const float GetBehindMeSeconds = 3f;
        public const float StubbornDecayDelay = 6f;             // Iron Resolve's decay starts after this, instead of 4s

        public static readonly UpgradeDef[] All =
        {
            new UpgradeDef(FurnaceBombard, UpgradeCategory.Armament, "Furnace Bombard",
                "Trade the hammer for a bombard. Your basic attack lobs a shell to the cursor (4-11m) that bursts for " +
                "area damage. A full Iron Resolve bar fires a wider Cinder Shell that slows.").InGroup(WeaponGroup),

            new UpgradeDef(ThickSkull, UpgradeCategory.Endurance, "Thick Skull",
                "+25 maximum health.").Health(ThickSkullHealth),
            new UpgradeDef(ReinforcedSlab, UpgradeCategory.Endurance, "Tempered Horns",
                "Ox Guard has 40% more stamina, so you can hold the shield longer and soak more before your guard breaks."),

            new UpgradeDef(Bonebreaker, UpgradeCategory.Ferocity, "Bonebreaker",
                "Horn Strike slows by 45% for 2.5s instead of 30% for 2s."),
            new UpgradeDef(Headlong, UpgradeCategory.Ferocity, "Headlong",
                "Stampede recharges 25% faster."),

            new UpgradeDef(BigSwings, UpgradeCategory.Armament, "Big Swings",
                "Forgehammer only. The hammer sweeps 150 degrees out to 3.1m, and every second connecting swing in a row shoves " +
                "instead of every third."),
            new UpgradeDef(GroundPounder, UpgradeCategory.Ferocity, "Ground Pounder",
                "Forgehammer only. Anvil Crash pounds the ground all around you: every enemy within 3.6m is hit, shoved and " +
                "stunned for 1s."),
            new UpgradeDef(Haymaker, UpgradeCategory.Armament, "Haymaker",
                "Forgehammer only. Every 10s your hammer charges up and glows: your next hammer hit is a " +
                "Haymaker that deals 50% more damage and knocks enemies 3m. Anyone knocked into a wall is stunned for 0.75s."),

            new UpgradeDef(Forgehammer, UpgradeCategory.Armament, "Forgehammer",
                "Periodic knockback. Full Iron Resolve unlocks Anvil Crash, a stunning slam.").InGroup(WeaponGroup),
            new UpgradeDef(ShortFuse, UpgradeCategory.Ferocity, "Short Fuse",
                "Minimum range 2.5m, detonation time 0.45s."),
            new UpgradeDef(ClusterShell, UpgradeCategory.Ferocity, "Cluster Shell",
                "Cinder Shell releases a second explosion for 8 damage."),
            new UpgradeDef(Suppression, UpgradeCategory.Ferocity, "Suppression",
                "Cinder Shell's slow lasts 2.5s."),
            new UpgradeDef(GoodCatch, UpgradeCategory.Ferocity, "Good Catch",
                "Hooking an enemy reduces Iron Hook's cooldown by 3s."),
            new UpgradeDef(GetBehindMe, UpgradeCategory.Endurance, "Get Behind Me",
                "Iron Hook grants pulled allies a 20-damage barrier for 3s."),
            new UpgradeDef(Stubborn, UpgradeCategory.Endurance, "Stubborn",
                "Iron Resolve begins to decay after 6s."),
        };
    }
}
