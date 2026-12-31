using Anathema.Upgrades;

namespace Anathema.Abilities.Haldren
{
    // Haldren's upgrade list. The bit numbers are the saved/synced identity of each upgrade, so only ever
    // append new ones; never renumber.
    //
    //   Armament  - weapon transformations. They replace the chop (LMB), the secondary (RMB) and the passive.
    //               A weapon's own passive replaces Hunting Fury (Hunting Fury is the twin axes' passive).
    //   Endurance - defensive upgrades.
    //   Ferocity  - enhancements to the abilities the weapon swap leaves alone (Rush, Tendon Cut, Counter, ultimate, Hunting Fury).
    public static class HaldrenUpgrade
    {
        public const int Greataxe = 0;
        public const int Claymore = 1;

        public const int ArmouredHide = 2;
        public const int GorehoundVigour = 3;
        public const int CrimsonCommunion = 4;
        public const int DefiantRoar = 5;

        public const int CrimsonMomentum = 6;
        public const int GoreRush = 7;
        public const int Hamstring = 8;
        public const int TwinAxes = 9;             // the Twin Axes themselves (row 1); gives Hunting Axe its second charge
        public const int VengefulBlood = 10;
        public const int SkullthroneFavour = 11;

        // Weapon-specific talents: each only works with that weapon.
        public const int HeadsmansMark = 17;       // Claymore
        public const int WhettedEdge = 18;         // Claymore
        public const int RendingGouges = 19;       // Greataxe
        public const int Earthshaker = 20;         // Greataxe
        public const int ChainFrenzy = 21;         // twin axes
        public const int RevertToDual = 22;        // retired: weapons are now for good (kept so the bit is never reused)

        public const int FeelNoPain = 12;
        public const int Unstoppable = 13;
        public const int HaldrensFury = 14;
        public const int RelentlessPursuit = 15;
        public const int Skulltaker = 16;

        public const string WeaponGroup = "weapon";

        // Tunables shared with the code that applies them.
        public const float AblativeArmour = 0.15f;
        public const float GorehoundHealth = 50f;
        public const float CommunionHealFraction = 0.15f;      // of damage dealt, as recoverable health
        public const float DefiantThreshold = 0.3f;            // of max health
        public const float DefiantHealFraction = 0.15f;        // of max health
        public const float DefiantEnrageSeconds = 4f;
        public const int MomentumExtraStacks = 2;
        public const float MomentumWindow = 3.5f;
        public const float GoreRushCooldownScale = 0.65f;
        public const float HamstringSlowFraction = 0.45f;
        public const float VengefulCooldownScale = 0.65f;
        public const float VengefulRetaliationScale = 1.5f;
        public const float SkullthroneCostScale = 0.75f;
        public const float FeelNoPainHit = 20f;                // a "large hit" is at least this much damage taken
        public const float FeelNoPainReduction = 0.35f;
        public const float FeelNoPainSeconds = 3f;
        public const float UnstoppableScale = 0.6f;            // crowd control lasts 60% as long
        public const float FuryHealthThreshold = 0.4f;
        public const float FuryAttackSpeed = 0.3f;
        public const float PursuitMovePerStack = 0.03f;
        public const float SkulltakerThreshold = 0.4f;         // target health fraction
        public const float SkulltakerBonus = 0.3f;
        public const float UpgradeBleedPerSecond = 3.5f;         // Hamstring and Gore Rush bleed
        public const float UpgradeBleedSeconds = 4f;
        public const float HeadsmanCooldownScale = 0.7f;
        public const float HeadsmanThresholdScale = 1.4f;      // Descent's bonus starts at 70% instead of 50% health
        public const float WhettedPierce = 0.7f;               // armour ignored; replaces the Claymore's base value
        public const float WhettedShieldBreak = 2f;            // replaces the Claymore's base 1.5x against shields
        public const float RendingBleedScale = 1.6f;
        public const float RendingExtraSeconds = 2f;
        public const float EarthshakerRangeScale = 1.25f;
        public const float EarthshakerKnockbackScale = 1.5f;
        public const float FrenzyTossCooldownScale = 0.7f;

        // ---- Talents (appended with the talent trees; TalentTrees arranges them into rows) ----

        public const int SwiftExecution = 23;
        public const int ButchersStride = 24;

        public const float SwiftExecutionWindupScale = 0.8f;    // the Claymore's strikes and Descent
        public const float ButchersStrideSeconds = 2f;          // of Hasted's standard speed, once per Ridge Cleaver that lands

        public static readonly UpgradeDef[] All =
        {
            new UpgradeDef(HeadsmansMark, UpgradeCategory.Armament, "Headsman's Mark",
                "Claymore only. Winter's End recharges 30% faster and its bonus damage begins at 70% target health instead of 50%."),
            new UpgradeDef(WhettedEdge, UpgradeCategory.Armament, "Whetted Edge",
                "Claymore only. Strikes ignore 70% of armour (up from 40%) and deal double damage to shields (up from 1.5x)."),
            new UpgradeDef(RendingGouges, UpgradeCategory.Armament, "Rending Gouges",
                "Greataxe only. Heavy hits and Ridge Cleaver bleed 60% harder and 2s longer."),
            new UpgradeDef(Earthshaker, UpgradeCategory.Armament, "Earthshaker",
                "Greataxe only. Ridge Cleaver reaches 25% further and throws enemies 50% harder."),
            new UpgradeDef(ChainFrenzy, UpgradeCategory.Armament, "Hunting Frenzy",
                "Twin axes only. Hunting Axe recharges 30% faster and every axe that lands adds a Hunting Fury stack."),

            new UpgradeDef(RevertToDual, UpgradeCategory.Armament, "Return to the Twin Axes",
                "Return to Twin Fangs, Hunting Axe and Hunting Fury.")
                .InGroup(WeaponGroup),

            new UpgradeDef(Greataxe, UpgradeCategory.Armament, "Greataxe - The Reaver",
                "Timber Sweep replaces Twin Fangs with a wider, longer cut. Ridge Cleaver replaces Hunting Axe and knocks enemies back. Both attacks inflict bleeding.")
                .InGroup(WeaponGroup),
            new UpgradeDef(Claymore, UpgradeCategory.Armament, "Claymore - The Executioner",
                "Fell Strike replaces Twin Fangs with a slower attack. Winter's End replaces Hunting Axe with an overhead blow that deals extra damage to wounded foes. Attacks pierce armour and deal 1.5x damage to shields.")
                .InGroup(WeaponGroup),

            new UpgradeDef(ArmouredHide, UpgradeCategory.Endurance, "Ablative Plating",
                "Take 15% less damage from every source.").Armour(AblativeArmour),
            new UpgradeDef(GorehoundVigour, UpgradeCategory.Endurance, "Gorehound's Vigour",
                "+50 maximum health.").Health(GorehoundHealth),
            new UpgradeDef(CrimsonCommunion, UpgradeCategory.Endurance, "Blood-Fuelled Regeneration",
                "Heal 15% of the damage you deal with melee attacks (recoverable health only)."),
            new UpgradeDef(FeelNoPain, UpgradeCategory.Endurance, "Iron Hide",
                "Taking a large hit (20+ damage) grants 35% damage reduction for 3s."),
            new UpgradeDef(Unstoppable, UpgradeCategory.Endurance, "Unstoppable",
                "Stuns, silences, roots, slows and panic last 40% shorter.").CrowdControl(UnstoppableScale),
            new UpgradeDef(DefiantRoar, UpgradeCategory.Endurance, "Defiant Roar",
                "Once per round, dropping below 30% health heals you for 15% and sends you into a 4s Enraged state."),

            new UpgradeDef(CrimsonMomentum, UpgradeCategory.Ferocity, "Crimson Momentum",
                "Twin axes only. Hunting Fury holds 2 more stacks and lasts 3.5s between hits."),
            new UpgradeDef(GoreRush, UpgradeCategory.Ferocity, "Gore Rush",
                "Wolf Rush recharges 35% faster and its sweep leaves targets bleeding."),
            new UpgradeDef(HaldrensFury, UpgradeCategory.Ferocity, "Haldren's Fury",
                "+30% attack speed while below 40% health."),
            new UpgradeDef(RelentlessPursuit, UpgradeCategory.Ferocity, "Relentless Pursuit",
                "Twin axes only. Each Hunting Fury stack from consecutive hits also adds 3% movement speed."),
            new UpgradeDef(Skulltaker, UpgradeCategory.Ferocity, "Winter Cull",
                "Your melee attacks deal 30% more damage to enemies below 40% health."),
            new UpgradeDef(Hamstring, UpgradeCategory.Ferocity, "Hamstring",
                "Tendon Cut slows by 45% and also makes the target bleed."),
            new UpgradeDef(TwinAxes, UpgradeCategory.Armament, "Twin Axes",
                "Hunting Fury builds with consecutive hits and increases attack speed. Hunting Axe holds two charges, each recharging independently.")
                .InGroup(WeaponGroup),
            new UpgradeDef(VengefulBlood, UpgradeCategory.Ferocity, "Vengeful Blood",
                "Savage Reversal recharges 35% faster and its retaliation hits 50% harder."),
            new UpgradeDef(SkullthroneFavour, UpgradeCategory.Ferocity, "Hearthfire",
                "Cinder Charge costs 25% less energy."),

            new UpgradeDef(SwiftExecution, UpgradeCategory.Ferocity, "Swift Execution",
                "Fell Strike winds up 20% faster."),
            new UpgradeDef(ButchersStride, UpgradeCategory.Ferocity, "Butcher's Stride",
                "Ridge Cleaver hits grant 15% movement speed for 2s."),
        };
    }
}
