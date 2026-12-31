using Anathema.Upgrades;
using UnityEngine;

namespace Anathema.Abilities.Caelith
{
    public enum GuardWeapon { Tithe, Tribute, Penance }

    // Caelith's upgrade list. The bit numbers are the saved/synced identity of each upgrade, so only ever
    // append new ones; never renumber. Payoffs land during the fight, never on kills.
    //
    //   Armament  - optional weapon swaps. They replace the Tithe's cuts, the Harvest Arc and Blood
    //               Transfusion; Heartstone and Last Ember stay on every weapon. A weapon is for good: there is no swapping
    //               back, so the weapon's own upgrades are never wasted.
    //   Endurance - surviving the health he spends.
    //   Ferocity  - sharpening the rest of the kit.
    public static class GuardUpgrade
    {
        // Armament
        public const int Tribute = 0;
        public const int Penance = 1;
        public const int HeadsmansDue = 2;        // Axe
        public const int Wellspring = 3;          // Axe
        public const int DancingBlade = 4;        // Glaive
        public const int BloodRicochet = 5;       // Glaive

        // Endurance
        public const int SanctifiedBlood = 6;
        public const int DeepVeins = 7;
        public const int IronHalo = 8;
        public const int BloodWard = 9;

        // Ferocity
        public const int BrimmingChalice = 10;
        public const int OverflowingChalice = 11;
        public const int Unquenched = 12;
        public const int SwiftRecall = 13;
        public const int DeathFromAbove = 14;
        public const int CrimsonMomentum = 15;
        public const int RenewalRite = 16;
        public const int DeathMask = 17;
        public const int SeraphicAscension = 18;
        public const int BladeOfVow = 19;

        public const string WeaponGroup = "weapon";

        // ---- Tunables shared with the code that applies them -------------------------------------------------------

        // Tribute: heavy chops; the Arc becomes Executioner's Cleave; RMB becomes Ruby Spring.
        public const float AxeDamage = 20f;
        public const float AxeRange = 2.8f;
        public const float AxeDegrees = 110f;
        public const float AxeCooldown = 1f;
        public const float CleaveLength = 4.5f;
        public const float CleaveWidth = 1.6f;
        public const float CleaveDamage = 40f;
        public const float HeadsmanSlow = 0.5f;           // Cleave's slow with Headsman's Due (base: the Arc's 30%)
        public const float FontCost = 12f;
        public const float FontRange = 8f;
        public const float FontRadius = 2.5f;
        public const float FontSeconds = 3f;
        public const float FontHealPerSecond = 7f;
        public const float FontCooldown = 7f;
        public const float WellspringSeconds = 5f;
        public const float WellspringLinger = 2f;        // allies who step out keep healing this long

        // RubyVerdict: long narrow thrusts; the Arc becomes Twin Crescent; Transfusion bounces once.
        public const float GlaiveDamage = 13f;
        public const float GlaiveRange = 3.4f;
        public const float GlaiveDegrees = 70f;
        public const float CrescentShare = 0.7f;         // each of the two spins, of the Arc's damage
        public const float CrescentGap = 0.2f;           // seconds between the two spins
        public const float DancingBladeEnergy = 20f;
        public const float GlaiveBoltHeal = 18f;
        public const float BounceHeal = 10f;
        public const float BounceRange = 6f;

        // Endurance
        public const float DeepVeinsHealth = 25f;
        public const float IronHaloThreshold = 0.2f;
        public const float IronHaloShield = 40f;
        public const float IronHaloSeconds = 3f;
        public const float BloodWardShare = 0.5f;        // of the health paid, as a shield
        public const float BloodWardSeconds = 2f;

        // Ferocity
        public const float BrimmingCap = 130f;
        public const float BrimmingArcDamage = 1.2f;
        public const float OverflowShare = 0.5f;         // overhealing counts this much toward Heartstone
        public const float UnquenchedThreshold = 0.3f;
        public const float WrathReturnTime = 0.3f;
        public const float DeathFromAboveStun = 0.5f;
        public const float MomentumCooldownScale = 0.7f;
        public const float RiteRecharge = 9f;       // Blood Gift charge recharge (base 12s)
        public const float DeathMaskPanic = 0.8f;
        public const float SeraphicSeconds = 7f;
        public const int RicochetBounces = 2;
        public const float RicochetRange = 6f;
        public const float RicochetDamageShare = 0.5f;
        public const float RicochetStunShare = 0.5f;

        public static bool Has(GameObject guard, int bit) => UpgradeState.Has(guard, bit);

        public static GuardWeapon WeaponOf(GameObject guard)
        {
            if (Has(guard, Tribute)) return GuardWeapon.Tribute;
            if (Has(guard, Penance)) return GuardWeapon.Penance;
            return GuardWeapon.Tithe;
        }

        // ---- Talents (appended with the talent trees; TalentTrees arranges them into rows) ----

        public const int Tithe = 20;

        public static readonly UpgradeDef[] All =
        {
            new UpgradeDef(Tribute, UpgradeCategory.Armament, "Tribute - The Butcher",
                "Your cuts become slow, heavy chops (20 damage, every 1s). The Harvest Arc becomes Executioner's Cleave: a 4.5m line in front of you for 40. Lifethread becomes Ruby Spring: pay 12 health to pour a pool up to 8m away that heals allies in it 7/s for 3s.")
                .InGroup(WeaponGroup),
            new UpgradeDef(Penance, UpgradeCategory.Armament, "Penance - The Duellist",
                "Your cuts become long, narrow thrusts (13 damage, 3.4m reach). The Harvest Arc becomes Twin Crescent: two spins at 70% damage each, so its lifesteal lands twice. Lifethread heals 18, then bounces to the nearest other ally within 6m for 10.")
                .InGroup(WeaponGroup),
            new UpgradeDef(HeadsmansDue, UpgradeCategory.Armament, "Headsman's Due",
                "Tribute only. Executioner's Cleave slows by 50% instead of 30%."),
            new UpgradeDef(Wellspring, UpgradeCategory.Armament, "Wellspring",
                "Tribute only. Ruby Spring lasts 5s, and allies who leave it keep healing for 2s."),
            new UpgradeDef(DancingBlade, UpgradeCategory.Armament, "Dancing Blade",
                "Penance only. Landing both spins of Twin Crescent on the same enemy gives you 20 energy."),
            new UpgradeDef(BloodRicochet, UpgradeCategory.Armament, "Blood Ricochet",
                "Penance only. Lifethread's bounce heals the full 18."),

            new UpgradeDef(SanctifiedBlood, UpgradeCategory.Endurance, "Enduring Vow",
                "Heartstone no longer drains."),
            new UpgradeDef(DeepVeins, UpgradeCategory.Endurance, "Deep Veins",
                "+25 maximum health, and Last Ember no longer locks Lifethread and Blood Gift: you can keep bleeding for your team even during Last Ember.")
                .Health(DeepVeinsHealth),
            new UpgradeDef(IronHalo, UpgradeCategory.Endurance, "Gilded Ward",
                "Once per round, the first time you drop to 20% health you gain a 40 shield for 3s."),
            new UpgradeDef(BloodWard, UpgradeCategory.Endurance, "Blood Ward",
                "Whenever you pay health for an ability, you gain a shield worth half of it for 2s, topping up any shield you already have (up to 18)."),

            new UpgradeDef(BrimmingChalice, UpgradeCategory.Ferocity, "Brimming Heart",
                "Heartstone holds 130 instead of 100, and the Harvest Arc deals 20% more damage."),
            new UpgradeDef(OverflowingChalice, UpgradeCategory.Ferocity, "Overflowing Heart",
                "Overhealing you give fills Heartstone at half the rate."),
            new UpgradeDef(Unquenched, UpgradeCategory.Ferocity, "Unquenched",
                "Last Ember takes you at 30% health instead of 20%."),
            new UpgradeDef(SwiftRecall, UpgradeCategory.Ferocity, "Swift Recall",
                "Returning Edge's weapon flies back to you in 0.3s instead of 0.6s."),
            new UpgradeDef(DeathFromAbove, UpgradeCategory.Ferocity, "Shattering Descent",
                "Cinderfall's slam also stuns for 0.5s."),
            new UpgradeDef(CrimsonMomentum, UpgradeCategory.Ferocity, "Tailwind",
                "Wingstrike (and Returning Edge) recharge 30% faster: 9s instead of 13s."),
            new UpgradeDef(RenewalRite, UpgradeCategory.Ferocity, "Renewal Rite",
                "Blood Gift charges recharge in 9s instead of 12s."),
            new UpgradeDef(DeathMask, UpgradeCategory.Ferocity, "Votive Terror",
                "Enemies hit by Reclamation also panic for 0.8s."),
            new UpgradeDef(SeraphicAscension, UpgradeCategory.Ferocity, "Everlasting Crown",
                "Votive Crown's ascension lasts 7s instead of 5s."),
            new UpgradeDef(BladeOfVow, UpgradeCategory.Ferocity, "Echoing Edge",
                "Returning Edge ricochets: after its first hit it bounces to the nearest other enemy within 6m, up to 2 times, each bounce dealing half damage and stunning for half as long. It flies home from its last hit."),

            new UpgradeDef(Tithe, UpgradeCategory.Armament, "Tithe",
                "Melee strikes with Harvest Arc for area damage and lifesteal.").InGroup(WeaponGroup),
        };
    }
}
