using Anathema.Upgrades;
using UnityEngine;

namespace Anathema.Abilities.Ilyra
{
    // Ilyra's upgrade list. The bit numbers are the saved/synced identity of each upgrade, so only ever
    // append new ones; never renumber.
    //
    // Each category is one playstyle. Payoffs land during the fight, never on kills.
    //   Endurance - the Martyr: stay on an ally and carry their pain.
    //   Ferocity  - the Inquisitor: mark a target with Ruby Verdict and burn it down with the team.
    //   Remedy    - the Sanctifier: control the ground with Dawnwell and out-heal burst.
    public static class IlyraUpgrade
    {
        // Martyr (Endurance)
        public const int SharedBurden = 0;
        public const int SteadfastFaith = 1;
        public const int BearerOfBurdens = 2;
        public const int Sanctuary = 3;
        public const int ClearSkies = 4;
        public const int LastRites = 5;
        public const int SaintsAegis = 6;

        // Inquisitor (Ferocity)
        public const int ZealousFervour = 7;
        public const int SearingLight = 8;
        public const int WrathfulDoves = 9;
        public const int Judgement = 10;
        public const int Damnation = 11;
        public const int MartyrsDue = 12;
        public const int HolyPyre = 13;

        // Sanctifier (Remedy)
        public const int OverflowingGrace = 14;
        public const int Tithes = 15;
        public const int Communion = 16;
        public const int LingeringBlessing = 17;
        public const int HallowedGround = 18;
        public const int SwiftPrayers = 19;
        public const int Rapture = 20;

        // Tunables shared with the code that applies them.
        public const float SharedBurdenFraction = 0.45f;     // tether share on an ally (base 35%)
        public const int SteadfastMaxStacks = 7;             // Faith cap (base 5)
        public const float BearerLinger = 1.5f;              // her healable health decays this much later and slower
        public const int SanctuaryFaith = 2;
        public const float ClearSkiesFraction = 0.3f;        // of the damage carried on an ally link, healed when it ends
        public const float SaintsAegisFraction = 0.25f;      // of everything Last Light absorbed, healed to each bound ally

        public const float ZealDamagePerStack = 20f;         // tether damage on enemies per Faith stack
        public const float SearingLightScale = 1.5f;
        public const int SearingLightMinStacks = 3;
        public const float WrathfulDamagePerStack = 1.5f;
        public const float WrathfulRechargeRefund = 1f;      // seconds off a tether charge per dove hit on a Ruby Verdict target
        public const float JudgementDuration = 6f;
        public const float JudgementExposed = 0.15f;
        public const float DamnationFraction = 0.25f;        // of the damage taken during Ruby Verdict, dealt when it ends
        public const float DamnationMax = 40f;
        public const float MartyrsDueFraction = 0.1f;        // of an ally's direct damage on a Ruby Verdict target, healed back
        public const float HolyPyreMaxDamage = 90f;
        public const float HolyPyreHealCut = 0.4f;
        public const float HolyPyreHealCutSeconds = 3f;

        public const float OverflowCap = 15f;
        public const float OverflowSeconds = 3f;
        public const float TithesEnergyPerHeal = 0.25f;      // energy per point of healing that lands on an ally
        public const float CommunionShare = 0.7f;            // each ally inside gets this much of the pulse (never less than the split)
        public const float LingeringDelay = 1f;
        public const float LingeringScale = 0.5f;
        public const float HallowedSeconds = 3f;
        public const float HallowedBonus = 10f;              // extra healable health for allies on the blessed ground
        public const float SwiftPrayersScale = 0.75f;        // Sanctus recharge 9s -> 6.75s
        public const float RaptureHeal = 36f;

        public static bool Has(GameObject ilyra, int bit) => UpgradeState.Has(ilyra, bit);

        // ---- Talents (appended with the talent trees; TalentTrees arranges them into rows) ----

        public const int VowOfProtection = 21;
        public const int VowOfJudgement = 22;
        public const int VowOfMercy = 23;

        public const string WeaponGroup = "path";   // one path at a time (the F1 test panel)

        public const float ProtectionBarrier = 10f;             // Vow of Protection: on everyone Sheltering Wings heals
        public const float ProtectionSeconds = 3f;
        public const int JudgementFaithPerEnemy = 1;            // Vow of Judgement: per enemy Sunflare hits
        public const float MercyHeal = 10f;                     // Vow of Mercy: on everyone Clear Skies reaches

        public static readonly UpgradeDef[] All =
        {
            new UpgradeDef(SharedBurden, UpgradeCategory.Endurance, "Shared Burden",
                "Your tether on an ally carries 45% of the damage they take, instead of 35%."),
            new UpgradeDef(SteadfastFaith, UpgradeCategory.Endurance, "Steadfast Faith",
                "Faith holds up to 7 stacks instead of 5."),
            new UpgradeDef(BearerOfBurdens, UpgradeCategory.Endurance, "Bearer of Burdens",
                "Your healable health lasts 50% longer before it fades, so the pain you carry can still be mended."),
            new UpgradeDef(Sanctuary, UpgradeCategory.Endurance, "Sanctuary",
                "When Sheltering Wings catches a hit, you gain 2 Faith."),
            new UpgradeDef(ClearSkies, UpgradeCategory.Endurance, "Mending Thread",
                "When your tether on an ally ends, they are healed for 30% of the damage you carried for them."),
            new UpgradeDef(LastRites, UpgradeCategory.Endurance, "Last Rites",
                "Once per round, a hit that would kill you leaves you at 1 health and a Dawnwell bursts at your feet."),
            new UpgradeDef(SaintsAegis, UpgradeCategory.Endurance, "Feather Ward",
                "When Last Light ends, every ally it bound is healed for 25% of everything you absorbed."),

            new UpgradeDef(ZealousFervour, UpgradeCategory.Ferocity, "Zealous Fervour",
                "Damage your tether deals to enemies also builds Faith: 1 stack per 20 damage."),
            new UpgradeDef(SearingLight, UpgradeCategory.Ferocity, "Searing Light",
                "While you have 3 or more Faith, your tether burns enemies 50% harder."),
            new UpgradeDef(WrathfulDoves, UpgradeCategory.Ferocity, "Wrathful Doves",
                "Vesper Flight deals +1.5 damage per Faith stack, and each dove that hits an enemy under Ruby Verdict takes 1s off a tether charge."),
            new UpgradeDef(Judgement, UpgradeCategory.Ferocity, "Judgement",
                "Ruby Verdict lasts 6s instead of 4, and its target takes 15% more damage instead of 10%."),
            new UpgradeDef(Damnation, UpgradeCategory.Ferocity, "Damnation",
                "When Ruby Verdict ends, its target is burned for 25% of the damage they took during it (up to 40)."),
            new UpgradeDef(MartyrsDue, UpgradeCategory.Ferocity, "Keeper's Due",
                "While Ruby Verdict holds, allies who hit its target are healed for 10% of the damage they deal."),
            new UpgradeDef(HolyPyre, UpgradeCategory.Ferocity, "Ruby Pyre",
                "Last Light's burst can deal up to 90 instead of 60, and cuts the healing of everyone it hits by 40% for 3s."),

            new UpgradeDef(OverflowingGrace, UpgradeCategory.Remedy, "Overflowing Grace",
                "Healing you give beyond what someone can recover becomes a barrier on them (up to 15, for 3s)."),
            new UpgradeDef(Tithes, UpgradeCategory.Remedy, "Tithes",
                "Healing you give to allies builds energy: 1 for every 4 health restored."),
            new UpgradeDef(Communion, UpgradeCategory.Remedy, "Communion",
                "Dawnwell no longer splits its healing: every ally inside receives 70% of it (or their even share, if more)."),
            new UpgradeDef(LingeringBlessing, UpgradeCategory.Remedy, "Lingering Blessing",
                "Each Dawnwell pulses again 1s later at half strength."),
            new UpgradeDef(HallowedGround, UpgradeCategory.Remedy, "Hallowed Ground",
                "Dawnwell leaves blessed ground for 3s: allies standing on it can recover 10 more health than usual."),
            new UpgradeDef(SwiftPrayers, UpgradeCategory.Remedy, "Swift Prayers",
                "Dawnwell charges recharge in 6.75s instead of 9s."),
            new UpgradeDef(Rapture, UpgradeCategory.Remedy, "Rapture",
                "When Last Light ends, all your Dawnwell charges return and every ally it bound is healed for 36."),

            new UpgradeDef(VowOfProtection, UpgradeCategory.Armament, "Vow of Protection",
                "Enhances damage sharing. Sheltering Wings grants healed allies a 10-damage barrier for 3s.").InGroup(WeaponGroup),
            new UpgradeDef(VowOfJudgement, UpgradeCategory.Armament, "Vow of Judgement",
                "Enhances offensive Faith. Sunflare grants 1 Faith per enemy hit.").InGroup(WeaponGroup),
            new UpgradeDef(VowOfMercy, UpgradeCategory.Armament, "Vow of Mercy",
                "Enhances direct healing. Clear Skies also heals for 10.").InGroup(WeaponGroup),
        };
    }
}
