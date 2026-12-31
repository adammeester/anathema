using Anathema.Upgrades;
using UnityEngine;

namespace Anathema.Abilities.Rook
{
    // Rook's upgrade list. The bit numbers are the saved/synced identity of each upgrade, so only ever
    // append new ones; never renumber.
    //
    // She keeps her rifle, so there are no weapon transformations. Instead:
    //   Endurance - staying alive and at range (Raven Vault upgrades, holding her ground while planted).
    //   Ferocity  - Hexpiercer (the patient sniper), and Ghostfire Burst / Thornstorm (pressure and zoning).
    // Each upgrade is applied by the ability it changes, which reads the mask through Has().
    public static class RangerUpgrade
    {
        // Endurance
        public const int RavensFlight = 0;
        public const int RefractorField = 1;
        public const int ThornTrail = 2;
        public const int HuntersResolve = 3;

        // Ferocity: Hexpiercer
        public const int QuickenedCapacitors = 4;
        public const int ExecutionersRound = 5;
        public const int Overpenetration = 6;
        public const int Witchmark = 7;

        // Ferocity: Ghostfire Burst and Thornstorm
        public const int ForkedFlame = 8;
        public const int GhostfireOverload = 9;
        public const int LingeringShrapnel = 10;
        public const int PointBlankDoctrine = 11;

        // Tunables shared with the code that applies them.
        public const float RavensFlightChargeCooldown = 7f;        // each of the two charges recharges on its own
        public const float RefractorBarrier = 20f;
        public const float RefractorSeconds = 2f;
        public const float QuickenedChargeScale = 0.7f;         // Hexpiercer charge time x0.7 (1.6s -> 1.12s)
        public const float ExecutionerBonus = 0.25f;            // full-charge shot vs. targets below...
        public const float ExecutionerThreshold = 0.5f;         // ...this share of max health
        public const float OverpenetrationPerTarget = 0.15f;    // each enemy already pierced adds this much damage
        public const float WitchmarkBonus = 0.15f;          // the marked target takes this much more damage...
        public const float WitchmarkSeconds = 4f;           // ...from every source, for this long
        public const float GhostfireOverloadEnergy = 4f;         // bonus energy for a burst that lands every round
        public const float LingeringDurationScale = 1.5f;
        public const float LingeringRadiusScale = 1.25f;
        public const float PointBlankExCost = 25f;              // Iron Hail's cost instead of Thornstorm.exEnergyCost (35)
        public const float PointBlankKnockbackScale = 1.5f;

        // A charge counts as "full" from here (floating point never quite reaches 1 on the frame it is released).
        public const float FullCharge = 0.999f;

        public static bool Has(GameObject ranger, int bit) => UpgradeState.Has(ranger, bit);

        // ---- Talents (appended with the talent trees; TalentTrees arranges them into rows) ----

        public const int Marksman = 12;
        public const int Skirmisher = 13;
        public const int Trapper = 14;
        public const int FastArming = 15;

        public const string WeaponGroup = "path";   // one path at a time (the F1 test panel)

        public const float MarksmanRefund = 1f;                 // seconds off Raven Vault, once per fully charged shot that hits
        public const int SkirmisherExtraRounds = 1;             // on the first Ghostfire Burst after Raven Vault
        public const float TrapperRange = 8f;                   // Briar Trap, instead of 6m
        public const float FastArmingTime = 0.5f;               // instead of 1s

        public static readonly UpgradeDef[] All =
        {
            new UpgradeDef(RavensFlight, UpgradeCategory.Endurance, "Raven's Flight",
                "Raven Vault holds 2 charges, each recharging on its own (7s)."),
            new UpgradeDef(RefractorField, UpgradeCategory.Endurance, "Ember Ward",
                "Landing from Raven Vault wraps you in a barrier that soaks 20 damage for 2s."),
            new UpgradeDef(ThornTrail, UpgradeCategory.Endurance, "Thorn Trail",
                "Raven Vault gains an EX (Shift, 30 energy): the spot you leap from is strewn with caltrops that cut and slow pursuers."),
            new UpgradeDef(HuntersResolve, UpgradeCategory.Endurance, "Hunter's Resolve",
                "While charging Hexpiercer or firing Four Knells you can't be knocked back, so knockback no longer breaks them."),

            new UpgradeDef(QuickenedCapacitors, UpgradeCategory.Ferocity, "Hair Trigger",
                "Hexpiercer charges 30% faster."),
            new UpgradeDef(ExecutionersRound, UpgradeCategory.Ferocity, "Executioner's Round",
                "A fully charged Hexpiercer deals 25% more damage to enemies below half health."),
            new UpgradeDef(Overpenetration, UpgradeCategory.Ferocity, "Overpenetration",
                "Hexpiercer gains 15% damage for every enemy it has already pierced."),
            new UpgradeDef(Witchmark, UpgradeCategory.Ferocity, "Witchmark",
                "A fully charged Hexpiercer marks what it hits: they take 15% more damage from every source for 4s."),

            new UpgradeDef(ForkedFlame, UpgradeCategory.Ferocity, "Forked Flame",
                "Ghostfire Burst gains an EX (Shift, 20 energy): each round that hits arcs to the nearest other enemy for 75% damage."),
            new UpgradeDef(GhostfireOverload, UpgradeCategory.Ferocity, "Kindled Powder",
                "A Ghostfire Burst that lands all its rounds gives 4 bonus energy."),
            new UpgradeDef(LingeringShrapnel, UpgradeCategory.Ferocity, "Iron Thicket",
                "Thornstorm lasts 50% longer and covers a 25% wider area."),
            new UpgradeDef(PointBlankDoctrine, UpgradeCategory.Ferocity, "Tight Choke",
                "Iron Hail costs 25 energy instead of 35 and knocks enemies back 50% farther."),

            new UpgradeDef(Marksman, UpgradeCategory.Armament, "Marksman",
                "Enhances Hexpiercer. Fully charged hits reduce Raven Vault's cooldown by 1s.").InGroup(WeaponGroup),
            new UpgradeDef(Skirmisher, UpgradeCategory.Armament, "Skirmisher",
                "Enhances Ghostfire Burst. The first burst after Raven Vault fires 4 rounds, up from 3.").InGroup(WeaponGroup),
            new UpgradeDef(Trapper, UpgradeCategory.Armament, "Trapper",
                "Enhances area control. Briar Trap range increased to 8m, up from 6m.").InGroup(WeaponGroup),
            new UpgradeDef(FastArming, UpgradeCategory.Ferocity, "Fast Arming",
                "Briar Trap arms in 0.5s."),
        };
    }
}
