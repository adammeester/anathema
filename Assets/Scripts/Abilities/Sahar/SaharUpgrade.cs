using Anathema.Upgrades;
using UnityEngine;

namespace Anathema.Abilities.Sahar
{
    // The bit numbers are shared by saved builds and multiplayer. Keep their original order.
    public static class SaharUpgrade
    {
        // Remedy (Dawn)
        public const int Rejuvenate = 0;
        public const int ShiftingDunes = 1;

        // Endurance (Noon)
        public const int Sandshell = 2;
        public const int KineticWard = 3;

        // Ferocity (Dusk)
        public const int HastenedRuin = 4;
        public const int EchoingHourglass = 5;

        // Ferocity (Midnight)
        public const int MidnightPyre = 6;

        // Tunables shared with the code that applies them.
        public const int ShiftingDunesMaxBonus = 2;        // bonus Dawnfall charges on top of the usual 3 (5 in all)
        public const float SandshellAmount = 14f;          // barrier on Sahar and each ally Driftwind passes through
        public const float SandshellSeconds = 3f;
        public static readonly float[] KineticWardSteps = { 16f, 8f, 4f }; // barrier per negated attack, falling off
        public const float KineticWardSeconds = 3.5f;
        public const float HastenedRuinBonus = 4f;         // extra damage when a curse is set off early
        public const float EchoDelay = 0.5f;               // the lesser hourglass is ready this long after the first throw...
        public const float EchoWindow = 2f;                // ...and stays ready this long
        public const float EchoDamage = 10f;
        public const float EchoRadius = 1.6f;
        public const float VioletFlameRadius = 2.5f;          // Midnight Pyre: the pool where Stolen Hour lands
        public const float VioletFlameSeconds = 4f;
        public const float VioletFlameDamagePerSecond = 10f;

        public const string Dawn = "DAWN";
        public const string Noon = "NOON";
        public const string Dusk = "DUSK";
        public const string Midnight = "MIDNIGHT";
        static readonly Color DawnColor = new Color(0.45f, 0.85f, 0.45f);
        static readonly Color NoonColor = new Color(0.35f, 0.7f, 1f);
        static readonly Color DuskColor = new Color(0.72f, 0.52f, 1f);
        static readonly Color MidnightColor = new Color(1f, 0.45f, 0.75f);

        public static bool Has(GameObject sahar, int bit) => sahar != null && UpgradeState.Has(sahar, bit);

        // ---- Talents (appended with the talent trees; TalentTrees arranges them into rows) ----

        public const int PathOfDawn = 7;
        public const int PathOfNoon = 8;
        public const int PathOfDusk = 9;
        public const int SharedFate = 10;
        public const int CursedReturn = 11;
        public const int BrittleGlass = 12;
        public const int LongPour = 13;
        public const int BorrowedTime = 14;

        public const string WeaponGroup = "path";   // one path at a time (the F1 test panel)

        public const float CurseDamage = 10f;                   // a talent that lays the Curse lays the normal one
        public const float CurseSeconds = 3.5f;
        public const float DawnDustHeal = 18f;                // Driftwind on allies, instead of 12
        public const float NoonShieldSeconds = 1.5f;         // Stillglass, instead of 1.2s
        public const float DuskRefund = 1f;                 // seconds off Hourglass Fall per curse it sets off...
        public const float DuskMaxRefund = 2f;              // ...up to this much per throw
        public const float SharedFateRadius = 4f;
        public const float LongPourRange = 10f;                 // instead of 8m
        public const float BorrowedTimeFraction = 0.15f;        // of his own cooldowns, when Stolen Hour is cast on an ally

        public static readonly UpgradeDef[] All =
        {
            new UpgradeDef(Rejuvenate, UpgradeCategory.Remedy, "Rejuvenate",
                "Dawnfall leaves Mending on everyone it heals: they heal another 6 after 3.5s. Driftwind makes it heal at once.").Themed(Dawn, DawnColor),
            new UpgradeDef(ShiftingDunes, UpgradeCategory.Remedy, "Shifting Dunes",
                "Every enemy hit by Hourglass Fall gives you an extra Dawnfall charge, up to 5 in all. Extra charges don't recharge.").Themed(Dawn, DawnColor),

            new UpgradeDef(Sandshell, UpgradeCategory.Endurance, "Sandshell",
                "Pouring through an ally with Driftwind wraps you both in a 14-point barrier for 3s.").Themed(Noon, NoonColor),
            new UpgradeDef(KineticWard, UpgradeCategory.Endurance, "Kinetic Ward",
                "Each attack Stillglass negates gives you a barrier for 3.5s: 16 for the first, then 8, then 4.").Themed(Noon, NoonColor),

            new UpgradeDef(HastenedRuin, UpgradeCategory.Ferocity, "Hastened Ruin",
                "An Hourglass Curse set off early (Sunset Lance, Hourglass Fall, Driftwind) deals 4 extra damage.").Themed(Dusk, DuskColor),
            new UpgradeDef(EchoingHourglass, UpgradeCategory.Ferocity, "Recurring Sands",
                "Hourglass Fall gains a second throw: shortly after the first, press E again (within 2s) to lob a lesser hourglass. It covers a smaller area " +
                "and deals 10 damage, still stops enemies dead, and lays the Hourglass Curse instead of setting it off.").Themed(Dusk, DuskColor),

            new UpgradeDef(MidnightPyre, UpgradeCategory.Ferocity, "Midnight Pyre",
                "Where Stolen Hour brings someone back, a pool of violet flame erupts, burning enemies inside for " +
                "10 damage a second for 4s.").Themed(Midnight, MidnightColor),

            new UpgradeDef(PathOfDawn, UpgradeCategory.Armament, "Path of Dawn",
                "Enhances healing. Driftwind's ally heal increased to 18, up from 12.").InGroup(WeaponGroup),
            new UpgradeDef(PathOfNoon, UpgradeCategory.Armament, "Path of Noon",
                "Enhances defence. Stillglass duration increased to 1.5s, up from 1.2s.").InGroup(WeaponGroup),
            new UpgradeDef(PathOfDusk, UpgradeCategory.Armament, "Path of Dusk",
                "Hourglass Fall recharges 1s faster per curse it triggers (max 2s).").InGroup(WeaponGroup),
            new UpgradeDef(SharedFate, UpgradeCategory.Ferocity, "Shared Fate",
                "Curses triggered by Hourglass Fall spread to one enemy within 4m."),
            new UpgradeDef(CursedReturn, UpgradeCategory.Ferocity, "Cursed Return",
                "Projectiles returned by Stillglass apply the Hourglass Curse."),
            new UpgradeDef(BrittleGlass, UpgradeCategory.Ferocity, "Brittle Glass",
                "Breaking Crystal Sweep applies the Hourglass Curse."),
            new UpgradeDef(LongPour, UpgradeCategory.Endurance, "Long Pour",
                "Driftwind's range increased to 10m."),
            new UpgradeDef(BorrowedTime, UpgradeCategory.Endurance, "Borrowed Time",
                "Stolen Hour on an ally also reduces your cooldowns by 15%."),
        };
    }
}
