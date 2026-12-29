using Anathema.Upgrades;
using UnityEngine;

namespace Anathema.Abilities.Bullgryn
{
    // The Bullgryn's upgrade list. The bit numbers are the saved/synced identity of each upgrade, so only ever append
    // new ones; never renumber or reuse a retired bit.
    //
    // Row 1 is the weapon fork: the Slab Maul, or the Grenadier Gauntlet that makes him a ranged character.
    public static class BullgrynUpgrade
    {
        public const string WeaponGroup = "BullgrynWeapon";

        // Armament
        public const int GrenadierGauntlet = 0;

        // Endurance
        public const int ThickSkull = 1;
        public const int ReinforcedSlab = 2;

        // Ferocity
        public const int Bonebreaker = 3;
        public const int Headlong = 4;

        // Maul only (appended). Bits 5 (Bodyguard) and 8 (Bone Rattler) are retired: too strong.
        public const int BigSwings = 6;         // Armament
        public const int GroundPounder = 7;     // Ferocity
        public const int Haymaker = 9;          // Armament: a Slab Maul talent

        // Tunables shared with the code that applies them.
        public const float ThickSkullHealth = 25f;
        public const float ReinforcedSlabStaminaScale = 1.4f;   // Brace stamina
        public const float BonebreakerSlow = 0.45f;             // Shield Bash slow, instead of 30%...
        public const float BonebreakerSlowSeconds = 2.5f;       // ...for 2.5s instead of 2s
        public const float HeadlongCooldownScale = 0.75f;       // Bull Charge

        public const float BigSwingsArc = 150f;                 // instead of 110
        public const float BigSwingsRangeBonus = 0.5f;          // 2.6m -> 3.1m

        public const float GroundPounderRadius = 3.6f;          // Slab Slam hits all around him
        public const float GroundPounderStun = 1f;              // instead of 0.75s

        public const float HaymakerCooldown = 10f;              // the passive charge; the maul glows while it is ready
        public const float HaymakerDamageScale = 1.5f;
        public const float HaymakerShove = 3f;                  // instead of 1.5m
        public const float HaymakerPinStun = 0.75f;             // knocked into terrain

        public static bool HasGauntlet(GameObject bullgryn) => UpgradeState.Has(bullgryn, GrenadierGauntlet);
        public static bool Has(GameObject bullgryn, int bit) => UpgradeState.Has(bullgryn, bit);

        // ---- Talents (appended with the talent trees; TalentTrees arranges them into rows) ----

        public const int SlabMaul = 10;
        public const int ShortFuse = 11;
        public const int ClusterShell = 12;
        public const int Suppression = 13;
        public const int GoodCatch = 14;
        public const int GetBehindMe = 15;
        public const int Stubborn = 16;

        public const float ShortFuseMinRange = 2.5f;            // instead of 4m
        public const float ShortFuseFlightTime = 0.45f;         // instead of 0.6s
        public const float ClusterDamage = 8f;                  // Krak Shell's second explosion...
        public const float ClusterDelay = 0.35f;                // ...this long after the first
        public const float SuppressionSlowSeconds = 2.5f;       // instead of 1.5s
        public const float GoodCatchRefund = 3f;                // seconds off Chain Haul when it lands on an enemy
        public const float GetBehindMeBarrier = 20f;
        public const float GetBehindMeSeconds = 3f;
        public const float StubbornDecayDelay = 6f;             // Grit's decay starts after this, instead of 4s

        public static readonly UpgradeDef[] All =
        {
            new UpgradeDef(GrenadierGauntlet, UpgradeCategory.Armament, "Grenadier Gauntlet",
                "Trade the maul for a grenade launcher. Your basic attack lobs a grenade to the cursor (4-11m) that bursts for " +
                "area damage. A full Grit bar fires a wider Krak Shell that slows.").InGroup(WeaponGroup),

            new UpgradeDef(ThickSkull, UpgradeCategory.Endurance, "Thick Skull",
                "+25 maximum health.").Health(ThickSkullHealth),
            new UpgradeDef(ReinforcedSlab, UpgradeCategory.Endurance, "Reinforced Slab",
                "Brace's stamina is 40% larger, so you can hold the shield longer and soak more before your guard breaks."),

            new UpgradeDef(Bonebreaker, UpgradeCategory.Ferocity, "Bonebreaker",
                "Shield Bash slows by 45% for 2.5s instead of 30% for 2s."),
            new UpgradeDef(Headlong, UpgradeCategory.Ferocity, "Headlong",
                "Bull Charge recharges 25% faster."),

            new UpgradeDef(BigSwings, UpgradeCategory.Armament, "Big Swings",
                "Slab Maul only. The maul sweeps 150 degrees out to 3.1m, and every second connecting swing in a row shoves " +
                "instead of every third."),
            new UpgradeDef(GroundPounder, UpgradeCategory.Ferocity, "Ground Pounder",
                "Slab Maul only. Slab Slam pounds the ground all around you: every enemy within 3.6m is hit, shoved and " +
                "stunned for 1s."),
            new UpgradeDef(Haymaker, UpgradeCategory.Armament, "Haymaker",
                "Slab Maul only. Every 10s your maul charges up and glows: your next maul hit is a " +
                "Haymaker that deals 50% more damage and knocks enemies 3m. Anyone knocked into a wall is stunned for 0.75s."),

            new UpgradeDef(SlabMaul, UpgradeCategory.Armament, "Slab Maul",
                "Melee area damage with periodic knockback; full Grit empowers a stunning slam.").InGroup(WeaponGroup),
            new UpgradeDef(ShortFuse, UpgradeCategory.Ferocity, "Short Fuse",
                "Minimum range 2.5m, detonation time 0.45s."),
            new UpgradeDef(ClusterShell, UpgradeCategory.Ferocity, "Cluster Shell",
                "Krak Shell releases a second explosion for 8 damage."),
            new UpgradeDef(Suppression, UpgradeCategory.Ferocity, "Suppression",
                "Krak Shell's slow lasts 2.5s."),
            new UpgradeDef(GoodCatch, UpgradeCategory.Ferocity, "Good Catch",
                "Chain Haul hits reduce its cooldown by 3s."),
            new UpgradeDef(GetBehindMe, UpgradeCategory.Endurance, "Get Behind Me",
                "Chain Haul grants pulled allies a 20-damage barrier for 3s."),
            new UpgradeDef(Stubborn, UpgradeCategory.Endurance, "Stubborn",
                "Grit begins to decay after 6s."),
        };
    }
}
