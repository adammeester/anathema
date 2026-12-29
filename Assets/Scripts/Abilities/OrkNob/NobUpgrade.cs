using Anathema.Upgrades;
using UnityEngine;

namespace Anathema.Abilities.OrkNob
{
    public enum NobGun { Shoota, Burna, Rokkit }

    // The Ork Nob's talents. The bit numbers are the saved/synced identity of each one, so only ever append new ones;
    // never renumber. The gun bolted to his klaw (RMB) is his row 1 choice; the choppa, the klaw and the rest of his
    // kit are the same in every build. How they are arranged into rows is in TalentTrees.
    public static class NobUpgrade
    {
        public const int KustomShoota = 0;
        public const int MoreDakka = 1;
        public const int RunninDakka = 2;
        public const int GetPinned = 3;
        public const int Burna = 4;
        public const int HotterBurna = 5;
        public const int BurnyBombz = 6;
        public const int ExtraCrispy = 7;
        public const int RokkitLauncha = 8;
        public const int FastaRokkits = 9;
        public const int TankBusta = 10;
        public const int DangerClose = 11;
        public const int ItchinToKrump = 12;
        public const int KeepRunnin = 13;
        public const int BiggerBoomz = 14;
        public const int EavyArmour = 15;
        public const int ShrugItOff = 16;
        public const int ComeOnThen = 17;

        public const string WeaponGroup = "gun";

        // Kustom Shoota.
        public const float MoreDakkaSpread = 14f;               // degrees, instead of 20
        public const float RunninDakkaMove = 0.85f;             // movement speed while firing, instead of 60%
        public const int GetPinnedHits = 8;                     // of the 12 bullets, on one enemy
        public const float GetPinnedSlow = 0.3f;
        public const float GetPinnedSeconds = 1.5f;

        // Burna.
        public const float HotterBurnaSeconds = 4.5f;           // instead of 3s
        public const float BurnyBombzRadius = 2f;
        public const float BurnyBombzSeconds = 3f;
        public const float BurnyBombzDamagePerSecond = 6f;
        public const float ExtraCrispyHealCut = 0.3f;

        // Rokkit Launcha.
        public const float FastaRokkitsScale = 1.3f;
        public const float TankBustaShieldScale = 2.5f;         // instead of 2x
        public const float TankBustaPierce = 0.5f;
        public const float DangerCloseRange = 4f;
        public const float DangerCloseDamage = 6f;

        // Shared.
        public const float ItchinChargeTime = 6f;               // the choppa's charge, instead of 8s
        public const float KeepRunninDamage = 12f;              // 'Ere We Go!'s second enemy
        public const float BiggerBoomzRadius = 3f;              // instead of 2.4m
        public const float EavyArmourShare = 0.3f;              // of damage deferred to the Pain pool, instead of 20%
        public const float ShrugItOffSeconds = 4.5f;            // the Pain pool's length, instead of 3s
        public const float ComeOnThenGuard = 1.5f;              // 'It Me!'s guard, instead of 1.2s

        public static bool Has(GameObject nob, int bit) => UpgradeState.Has(nob, bit);

        public static NobGun GunOf(GameObject nob)
        {
            if (Has(nob, Burna)) return NobGun.Burna;
            if (Has(nob, RokkitLauncha)) return NobGun.Rokkit;
            return NobGun.Shoota;
        }

        public static readonly UpgradeDef[] All =
        {
            new UpgradeDef(KustomShoota, UpgradeCategory.Armament, "Kustom Shoota",
                "Sustained fire that rewards close range. Up to 36 damage, 5s cooldown.").InGroup(WeaponGroup),
            new UpgradeDef(MoreDakka, UpgradeCategory.Ferocity, "More Dakka",
                "Spread reduced to 14 degrees."),
            new UpgradeDef(RunninDakka, UpgradeCategory.Ferocity, "Runnin' Dakka",
                "Movement speed while firing increased to 85%."),
            new UpgradeDef(GetPinned, UpgradeCategory.Ferocity, "Get Pinned!",
                "8+ hits on one enemy slow by 30% for 1.5s."),
            new UpgradeDef(Burna, UpgradeCategory.Armament, "Burna",
                "Close-range cone. 24 damage over 1.5s and burning, 6s cooldown.").InGroup(WeaponGroup),
            new UpgradeDef(HotterBurna, UpgradeCategory.Ferocity, "Hotter Burna",
                "Burning lasts 4.5s."),
            new UpgradeDef(BurnyBombz, UpgradeCategory.Ferocity, "Burny Bombz",
                "Stikkbomb burns a 2m area for 3s, 6 damage per second."),
            new UpgradeDef(ExtraCrispy, UpgradeCategory.Ferocity, "Extra Crispy",
                "Burning reduces healing by 30%."),
            new UpgradeDef(RokkitLauncha, UpgradeCategory.Armament, "Rokkit Launcha",
                "Slow area projectile. 28 damage, 7s cooldown, double damage to shields.").InGroup(WeaponGroup),
            new UpgradeDef(FastaRokkits, UpgradeCategory.Ferocity, "Fasta Rokkits",
                "Projectile speed increased by 30%."),
            new UpgradeDef(TankBusta, UpgradeCategory.Ferocity, "Tank Busta",
                "2.5x shield damage, 50% armour penetration."),
            new UpgradeDef(DangerClose, UpgradeCategory.Ferocity, "Danger Close",
                "6 additional damage within 4m."),
            new UpgradeDef(ItchinToKrump, UpgradeCategory.Ferocity, "Itchin' to Krump",
                "The choppa charges in 6s."),
            new UpgradeDef(KeepRunnin, UpgradeCategory.Ferocity, "Keep Runnin'",
                "'Ere We Go! can hit a second enemy, for 12 damage."),
            new UpgradeDef(BiggerBoomz, UpgradeCategory.Ferocity, "Bigger Boomz",
                "Stikkbomb's radius increased to 3m."),
            new UpgradeDef(EavyArmour, UpgradeCategory.Endurance, "'Eavy Armour",
                "30% of damage taken is deferred to the Pain pool."),
            new UpgradeDef(ShrugItOff, UpgradeCategory.Endurance, "Shrug It Off",
                "The Pain pool lasts 4.5s."),
            new UpgradeDef(ComeOnThen, UpgradeCategory.Endurance, "Come On Then!",
                "'It Me!'s guard lasts 1.5s."),
        };
    }
}
