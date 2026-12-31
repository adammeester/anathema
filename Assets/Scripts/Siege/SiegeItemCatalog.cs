using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Anathema.Siege
{
    public enum SiegeItemSlot : byte { Weapon, Helmet, Armour, Gloves, Necklace, Ring, Trinket, Artefact }

    // One thing a hero can own. The shop sells all of them but artefacts.
    public sealed class SiegeItem
    {
        public int Id;            // its place in SiegeItemCatalog.All, or a recipe's (SiegeItemCatalog.RecipeBase); travels between machines
        public string Name;
        public SiegeItemSlot Slot; // a recipe's is that of what it makes
        public int Tier;          // 0 for a basic item, 1 to 4 for a finished one, and an artefact's is the duel it is won in
        public int Price;         // a finished item's parts and its recipe together; an artefact has none
        public SiegeStats Stats;
        public string Effect = ""; // what it does beside its numbers. Written from the numbers in SiegeEffectTuning and its like
        public string Description; // its numbers and its effect
        public string Line;       // the name of its picture in Resources/SiegeItems

        // Which heroes it is meant for, one bit for each attribute: what the shop's filter shows and the merchant recommends.
        public int For;
        public bool Suits(SiegeAttribute attribute) => attribute == SiegeAttribute.None || (For & 1 << (int)attribute) != 0;

        // What a finished item is made of (item ids, finished ones included), beside its recipe.
        public int[] Parts = System.Array.Empty<int>();
        public SiegeItem Recipe;  // the recipe for it, which is bought like an item; null for whatever isn't made
        public SiegeItem Makes;   // of a recipe: what it is for
        public bool IsRecipe => Makes != null;
        public bool Built => Parts.Length > 0;
        public bool Basic => !Built && !Artefact && !IsRecipe;

        // The last tier: one of them is all a hero can wear, and the recipe isn't sold before enough bosses have fallen.
        public bool Unique => Built && Tier == SiegeItemCatalog.UniqueTier;
        public int Bosses => (Makes ?? this).Unique ? SiegeItemCatalog.UniqueBosses : 0;

        // Won in a duel (SiegeArtefacts) and nowhere else. Never for sale, never sold, and no part of anything.
        public bool Artefact => Slot == SiegeItemSlot.Artefact;

        // The finished items it is a part of.
        public readonly List<SiegeItem> Into = new List<SiegeItem>();

        // Is `other` this item, or something that went into it?
        public bool Includes(SiegeItem other)
        {
            if (other == null) return false;
            if (this == other) return true;
            foreach (int part in Parts) if (SiegeItemCatalog.Get(part).Includes(other)) return true;
            return false;
        }

        // What selling it gives back. Every price is an even number, so an item is worth what its parts and recipe are.
        public int SellValue => Mathf.FloorToInt(Price * SiegeItemCatalog.SellShare);
    }

    // Everything a hero can own, prices and numbers included. An item's id is its index, so new ones go at the end and none is
    // ever renumbered. Ids only travel between the machines of one run: nothing keeps them.
    //
    // The shop sells basic items and recipes. A finished item is its parts and its recipe, bought in any order and combined by
    // themselves when the last one is there (SiegeInventory). It costs exactly what they do.
    //
    // For scale: a hero has earned about 1,200 gold by the end of wave 5, 3,000 by wave 10 and 5,500 by wave 15, and starts
    // with about 200 health. That is a finished item of tier 1 in wave 2 or 3, one of tier 2 by wave 5, and one of tier 3 by wave
    // 8 or 9. A whole run pays for a unique item and two of tier 2, or two of tier 3 and one of tier 2, and something basic for
    // the other places.
    //
    // Attribute points count for what SiegeAttributes says: 4 health, 1.5% attack speed, 1.5% ability damage. So a point of
    // Agility is worth about two of the others, and items have fewer of them. All attack speed there is to wear stays about
    // what a hero with every rank still has room for.
    //
    // Every place has something for each kind of hero, basic and finished (the `SAI` letters). Finished items come in four tiers:
    //   1. Two basic items become one: more than both, in one place.
    //   2. That and a trinket or a third item: an effect as well.
    //   3. That and another part: a stronger effect, or a second one.
    //   4. Unique: the strongest effect and one that nothing else has. The recipe is sold when the second boss has fallen.
    // An item never has less of anything than one of its parts.
    public static class SiegeItemCatalog
    {
        public const int None = -1;
        public const float SellShare = 0.5f;
        public const int UniqueTier = 4, UniqueBosses = 2;

        // A recipe's id is this and the id of what it makes.
        public const int RecipeBase = 1024;

        // Basic items.
        public const int MilitiaSword = 0, HuntingDagger = 1, IronMace = 2, AshwoodStaff = 3, WillowWand = 4;
        public const int IronHelm = 6, ArchersCap = 7, BronzeCirclet = 8, WoollenHood = 9, ChainCoif = 10;
        public const int IronPlate = 12, ApprenticesRobe = 13, QuiltedVest = 14, HideJerkin = 15, TravellingCloak = 16;
        public const int LeatherGloves = 18, IronGauntlets = 19, SilkGloves = 20, LinenWraps = 21;
        public const int GarnetAmulet = 24, FangNecklace = 25, IronTorc = 26, SilverPendant = 27, PrayerBeads = 28;
        public const int CopperBand = 30, SwiftRing = 31, JadeRing = 32, QuartzRing = 33, StoneRing = 36;

        // Trinkets do something instead of adding numbers (SiegeTrinkets).
        public const int WardStone = 5, Sparkstone = 11, CinderVial = 34, Whetstone = 35, WarDrum = 37, ThornIdol = 38;
        public const int StormChime = 39, FencersToken = 40, SandGlass = 41, BoneCharm = 42, EmberFeather = 43,
                         KeepersCandle = 44, LuckyCoin = 45, SwiftAnklet = 46;

        // Finished items, by tier. What they do is in SiegeEffectTuning.
        public const int TemperedSabre = 47, BoundStaff = 48, LinedHelm = 49, StuddedCoat = 50, CordedGrips = 51, TwinLocket = 52,
                         BraidedRing = 53, FootmansHammer = 17, TwinDaggers = 22, ScholarsHood = 23, HawkCap = 29, BandedPlate = 87,
                         RunedRobe = 88, KnuckledGauntlets = 89, RunedWraps = 90, HuntersTalisman = 91, SoldiersGorget = 92,
                         DuelistsBand = 93, AmethystRing = 94;
        public const int ThunderFalchion = 54, SundialStaff = 55, BonesetHelm = 56, VotiveCowl = 57, VotiveMail = 58, CouriersCoat = 59,
                         DuellingGauntlets = 60, EmberLocket = 61, GildedRing = 62, ThunderstepAnklet = 63, CinderRod = 95,
                         QuakeMaul = 96, SerpentFangs = 97, HuntersMask = 98, SeersCirclet = 99, BramblePlate = 100, WardedRobe = 101,
                         FrostweaveRobe = 102, ButchersGrips = 103, EmberweaveGloves = 104, PilgrimsChain = 105, RavenTalisman = 106,
                         LionheartGorget = 107, ConduitRing = 108, HawkeyeRing = 109, FumingCenser = 110, BarbedDrum = 111,
                         GravediggersPurse = 112, Stormglass = 113, PilgrimsLantern = 114, AssassinsKit = 115;
        public const int TempestBlade = 64, StaffOfHours = 65, CrownOfBone = 66, VigilHood = 67, ShrinewardensPlate = 68,
                         WindrunnersLeathers = 69, RiposteGauntlets = 70, StarweaversWraps = 71, PhoenixHeart = 72,
                         RingOfTwoPaths = 73, MisersSignet = 74, PyreStaff = 116, Mountainbreaker = 117, NightstalkersMask = 118,
                         MantleOfNineWards = 119, BriarheartPlate = 120, BloodletterClaws = 121, RosaryOfMercy = 122,
                         TalonOfThePack = 123, DeepwellRing = 124, EverburningLamp = 125, ColossusHeart = 126, WindcutterCharm = 127;
        public const int Worldsplitter = 75, EndlessHour = 76, BoneKingsCrown = 77, SanctuaryPlate = 78, Sunheart = 79,
                         CometfallWraps = 80, AstralVestments = 128, ThousandCuts = 129;

        // Artefacts, by the duel they are won in. What they do is in SiegeArtefactTuning.
        public const int Skybreaker = 81, RingOfCommand = 82, AnsweringShield = 83;
        public const int HornOfEchoes = 84, UndyingMask = 85, WellspringOrb = 86;

        static readonly SiegeItem[] all = Build();

        // Recipes aren't in here: they come with what they make (SiegeItem.Recipe).
        public static IReadOnlyList<SiegeItem> All => all;

        public static SiegeItem Get(int id)
        {
            // Another machine can ask for any number there is.
            bool recipe = id >= RecipeBase;
            if (recipe) id -= RecipeBase;
            SiegeItem item = id >= 0 && id < all.Length ? all[id] : null;
            return recipe ? item?.Recipe : item;
        }

        static SiegeItem[] Build()
        {
            const string S = "S", A = "A", I = "I", SA = "SA", SI = "SI", AI = "AI", SAI = "SAI";
            var made = new SortedDictionary<int, SiegeItem>();
            SiegeItemSlot slot;

            // Weapons: damage and nothing else at first, a staff's as Intelligence.
            slot = SiegeItemSlot.Weapon;
            Basic(MilitiaSword, "sword", "Militia Sword", 150, SA, Stats(lmb: 0.12f));
            Basic(HuntingDagger, "dagger", "Hunting Dagger", 140, A, Stats(agi: 2, crit: 0.03f));
            Basic(IronMace, "mace", "Iron Mace", 140, S, Stats(str: 5, lmb: 0.05f));
            Basic(AshwoodStaff, "staff", "Ashwood Staff", 150, I, Stats(intel: 5));
            Basic(WillowWand, "wand", "Willow Wand", 140, I, Stats(ability: 0.05f, cdr: 0.01f));
            Finished(1, TemperedSabre, "tempered_sabre", "Tempered Sabre", 200, SA, Stats(agi: 3, lmb: 0.16f, crit: 0.04f), MilitiaSword, HuntingDagger);
            Finished(1, TwinDaggers, "twin_daggers", "Twin Daggers", 200, A, Stats(agi: 4, lmb: 0.06f, crit: 0.08f), HuntingDagger, HuntingDagger);
            Finished(1, FootmansHammer, "footman_hammer", "Footman's Hammer", 200, S, Stats(str: 8, lmb: 0.19f), IronMace, MilitiaSword);
            Finished(1, BoundStaff, "bound_staff", "Bound Staff", 200, I, Stats(intel: 6, ability: 0.06f, cdr: 0.01f), AshwoodStaff, WillowWand);
            Finished(2, ThunderFalchion, "thunder_falchion", "Thunder Falchion", 390, SA, Stats(agi: 4, lmb: 0.19f, crit: 0.06f), TemperedSabre, StormChime);
            Finished(2, SerpentFangs, "serpent_fangs", "Serpent Fangs", 370, A, Stats(agi: 6, lmb: 0.1f, crit: 0.13f), TwinDaggers, Whetstone);
            Finished(2, QuakeMaul, "quake_maul", "Quake Maul", 380, S, Stats(str: 12, lmb: 0.24f), FootmansHammer, WarDrum);
            Finished(2, SundialStaff, "sundial_staff", "Sundial Staff", 390, I, Stats(intel: 8, ability: 0.08f, cdr: 0.01f), BoundStaff, SandGlass);
            Finished(2, CinderRod, "cinder_rod", "Cinder Rod", 380, I, Stats(intel: 9, ability: 0.09f, cdr: 0.01f), BoundStaff, CinderVial);
            Finished(3, TempestBlade, "tempest_blade", "Tempest Blade", 640, SA, Stats(agi: 7, lmb: 0.29f, crit: 0.14f), ThunderFalchion, CopperBand);
            Finished(3, Mountainbreaker, "mountainbreaker", "Mountainbreaker", 640, S, Stats(str: 24, lmb: 0.38f), QuakeMaul, IronTorc);
            Finished(3, StaffOfHours, "staff_hours", "Staff of Hours", 640, I, Stats(intel: 16, ability: 0.11f, cdr: 0.01f), SundialStaff, GarnetAmulet);
            Finished(3, PyreStaff, "pyre_staff", "Pyre Staff", 640, I, Stats(intel: 16, ability: 0.11f, cdr: 0.01f), CinderRod, GarnetAmulet);
            Finished(4, Worldsplitter, "worldsplitter", "Worldsplitter", 900, SA, Stats(agi: 10, lmb: 0.39f, crit: 0.19f), TempestBlade, ThunderstepAnklet);
            Finished(4, EndlessHour, "endless_hour", "Endless Hour", 950, I, Stats(intel: 24, ability: 0.18f, cdr: 0.01f), StaffOfHours, AmethystRing);

            // Helmets: an attribute and a second stat.
            slot = SiegeItemSlot.Helmet;
            Basic(IronHelm, "helm", "Iron Helm", 120, S, Stats(str: 5, speed: 0.02f));
            Basic(ChainCoif, "coif", "Chain Coif", 120, S, Stats(str: 4, armour: 0.03f));
            Basic(ArchersCap, "cap", "Archer's Cap", 120, A, Stats(agi: 2, lmb: 0.03f));
            Basic(BronzeCirclet, "circlet", "Bronze Circlet", 120, I, Stats(intel: 3, ability: 0.01f));
            Basic(WoollenHood, "hood", "Woollen Hood", 120, SI, Stats(str: 3, intel: 2, cdr: 0.02f));
            Finished(1, LinedHelm, "lined_helm", "Lined Helm", 200, S, Stats(str: 11, speed: 0.03f, armour: 0.04f), IronHelm, ChainCoif);
            Finished(1, HawkCap, "hawk_cap", "Hawk Cap", 200, SA, Stats(str: 6, agi: 3, lmb: 0.04f, speed: 0.02f), ArchersCap, IronHelm);
            Finished(1, ScholarsHood, "scholar_hood", "Scholar's Hood", 200, I, Stats(str: 4, intel: 6, ability: 0.02f, cdr: 0.03f), WoollenHood, BronzeCirclet);
            Finished(2, BonesetHelm, "boneset_helm", "Boneset Helm", 370, S, Stats(str: 17, speed: 0.04f, armour: 0.05f), LinedHelm, BoneCharm);
            Finished(2, HuntersMask, "hunter_mask", "Hunter's Mask", 380, SA, Stats(str: 7, agi: 4, lmb: 0.1f, speed: 0.03f), HawkCap, FangNecklace);
            Finished(2, VotiveCowl, "votive_cowl", "Votive Cowl", 370, I, Stats(str: 7, intel: 9, ability: 0.02f, cdr: 0.04f), ScholarsHood, KeepersCandle);
            Finished(2, SeersCirclet, "seer_circlet", "Seer's Circlet", 370, I, Stats(str: 4, intel: 10, ability: 0.04f, cdr: 0.04f), ScholarsHood, Sparkstone);
            Finished(3, CrownOfBone, "crown_bone", "Crown of Bone", 640, S, Stats(str: 29, speed: 0.07f, armour: 0.08f), BonesetHelm, StoneRing);
            Finished(3, NightstalkersMask, "night_mask", "Nightstalker's Mask", 640, A, Stats(str: 8, agi: 6, lmb: 0.15f, speed: 0.04f, crit: 0.07f), HuntersMask, Whetstone);
            Finished(3, VigilHood, "vigil_hood", "Vigil Hood", 640, I, Stats(str: 12, intel: 15, ability: 0.07f, cdr: 0.06f), VotiveCowl, PrayerBeads);
            Finished(4, BoneKingsCrown, "bone_king", "Bone King's Crown", 950, SA, Stats(str: 42, agi: 8, lmb: 0.08f, speed: 0.09f, armour: 0.1f), CrownOfBone, HawkCap);

            // Armour: damage reduction, and with it Strength, a lighter step or, in cloth, Intelligence.
            slot = SiegeItemSlot.Armour;
            Basic(IronPlate, "plate", "Iron Plate", 130, S, Stats(str: 5, armour: 0.06f));
            Basic(QuiltedVest, "vest", "Quilted Vest", 100, S, Stats(str: 5, armour: 0.02f));
            Basic(HideJerkin, "leather", "Hide Jerkin", 130, A, Stats(str: 2, agi: 2, armour: 0.03f, move: 0.03f));
            Basic(ApprenticesRobe, "robe", "Apprentice's Robe", 130, I, Stats(intel: 3, armour: 0.03f, cdr: 0.01f));
            Basic(TravellingCloak, "cloak", "Travelling Cloak", 120, I, Stats(intel: 2, cdr: 0.02f, move: 0.03f));
            Finished(1, BandedPlate, "banded_plate", "Banded Plate", 210, S, Stats(str: 12, armour: 0.1f), IronPlate, QuiltedVest);
            Finished(1, StuddedCoat, "studded_coat", "Studded Coat", 210, SA, Stats(str: 8, agi: 3, armour: 0.06f, move: 0.04f), HideJerkin, QuiltedVest);
            Finished(1, RunedRobe, "runed_robe", "Runed Robe", 210, I, Stats(intel: 6, armour: 0.04f, cdr: 0.04f, move: 0.03f), ApprenticesRobe, TravellingCloak);
            Finished(2, VotiveMail, "votive_mail", "Votive Mail", 370, S, Stats(str: 17, armour: 0.13f), BandedPlate, KeepersCandle);
            Finished(2, BramblePlate, "bramble_plate", "Bramble Plate", 370, S, Stats(str: 18, armour: 0.13f), BandedPlate, ThornIdol);
            Finished(2, CouriersCoat, "courier_coat", "Courier's Coat", 370, A, Stats(str: 11, agi: 5, armour: 0.09f, move: 0.07f), StuddedCoat, SwiftAnklet);
            Finished(2, WardedRobe, "warded_robe", "Warded Robe", 370, I, Stats(intel: 10, armour: 0.07f, cdr: 0.05f, move: 0.03f), RunedRobe, WardStone);
            Finished(2, FrostweaveRobe, "frost_robe", "Frostweave Robe", 390, I, Stats(intel: 11, armour: 0.05f, cdr: 0.07f, move: 0.06f), RunedRobe, TravellingCloak);
            Finished(3, ShrinewardensPlate, "shrine_plate", "Shrinewarden's Plate", 650, S, Stats(str: 31, armour: 0.21f), VotiveMail, StoneRing);
            Finished(3, BriarheartPlate, "briarheart", "Briarheart Plate", 650, S, Stats(str: 34, lmb: 0.05f, armour: 0.2f), BramblePlate, IronTorc);
            Finished(3, WindrunnersLeathers, "wind_leather", "Windrunner's Leathers", 650, A, Stats(str: 15, agi: 7, lmb: 0.08f, crit: 0.04f, armour: 0.13f, move: 0.12f), CouriersCoat, LeatherGloves);
            Finished(3, MantleOfNineWards, "nine_wards", "Mantle of Nine Wards", 650, I, Stats(intel: 17, ability: 0.02f, armour: 0.12f, cdr: 0.08f, move: 0.03f), WardedRobe, BronzeCirclet);
            Finished(4, SanctuaryPlate, "sanctuary_plate", "Sanctuary Plate", 950, S, Stats(str: 54, speed: 0.04f, armour: 0.28f), ShrinewardensPlate, LinedHelm);
            Finished(4, AstralVestments, "astral_robe", "Astral Vestments", 950, I, Stats(intel: 29, ability: 0.04f, armour: 0.17f, cdr: 0.1f, move: 0.08f), MantleOfNineWards, FrostweaveRobe);

            // Gloves: for LMB or for abilities.
            slot = SiegeItemSlot.Gloves;
            Basic(LeatherGloves, "gloves", "Leather Gloves", 120, A, Stats(agi: 2, crit: 0.02f));
            Basic(IronGauntlets, "gauntlets", "Iron Gauntlets", 120, S, Stats(str: 4, lmb: 0.04f));
            Basic(LinenWraps, "wraps", "Linen Wraps", 120, I, Stats(agi: 1, intel: 3));
            Basic(SilkGloves, "silk", "Silk Gloves", 120, I, Stats(ability: 0.03f, cdr: 0.02f));
            Finished(1, KnuckledGauntlets, "knuckled", "Knuckled Gauntlets", 200, SA, Stats(str: 7, agi: 2, lmb: 0.06f, crit: 0.03f), IronGauntlets, LeatherGloves);
            Finished(1, CordedGrips, "corded_grips", "Corded Grips", 200, A, Stats(agi: 4, lmb: 0.05f, crit: 0.06f), LeatherGloves, HuntingDagger);
            Finished(1, RunedWraps, "runed_wraps", "Runed Wraps", 200, I, Stats(agi: 1, intel: 5, ability: 0.04f, cdr: 0.03f), LinenWraps, SilkGloves);
            Finished(2, ButchersGrips, "butcher_grips", "Butcher's Grips", 370, S, Stats(str: 14, agi: 2, lmb: 0.14f, crit: 0.04f), KnuckledGauntlets, IronGauntlets);
            Finished(2, DuellingGauntlets, "duelling_gauntlets", "Duelling Gauntlets", 370, A, Stats(agi: 6, lmb: 0.07f, crit: 0.08f), CordedGrips, FencersToken);
            Finished(2, EmberweaveGloves, "ember_gloves", "Emberweave Gloves", 370, I, Stats(agi: 1, intel: 8, ability: 0.05f, cdr: 0.04f), RunedWraps, CinderVial);
            Finished(3, BloodletterClaws, "blood_claws", "Bloodletter Claws", 640, SA, Stats(str: 20, agi: 4, lmb: 0.16f, crit: 0.1f), ButchersGrips, Whetstone);
            Finished(3, RiposteGauntlets, "riposte", "Riposte Gauntlets", 640, A, Stats(agi: 8, lmb: 0.14f, crit: 0.13f), DuellingGauntlets, CopperBand);
            Finished(3, StarweaversWraps, "star_wraps", "Starweaver's Wraps", 690, I, Stats(agi: 1, intel: 13, ability: 0.04f, cdr: 0.08f), RunedWraps, TwinLocket);
            Finished(4, CometfallWraps, "cometfall", "Cometfall Wraps", 950, I, Stats(agi: 2, intel: 23, ability: 0.11f, cdr: 0.08f), StarweaversWraps, EmberweaveGloves);
            Finished(4, ThousandCuts, "thousand_cuts", "Thousand Cuts", 1000, A, Stats(agi: 12, lmb: 0.27f, crit: 0.16f), RiposteGauntlets, Whetstone);

            // Necklaces: shorter cooldowns, or more of what the hero does.
            slot = SiegeItemSlot.Necklace;
            Basic(GarnetAmulet, "amulet", "Garnet Amulet", 120, I, Stats(intel: 4));
            Basic(SilverPendant, "pendant", "Silver Pendant", 120, SAI, Stats(cdr: 0.04f));
            Basic(PrayerBeads, "beads", "Prayer Beads", 120, SI, Stats(str: 3, ability: 0.03f));
            Basic(FangNecklace, "fang", "Fang Necklace", 120, A, Stats(agi: 1, lmb: 0.05f));
            Basic(IronTorc, "torc", "Iron Torc", 120, S, Stats(str: 5, lmb: 0.03f));
            Finished(1, TwinLocket, "twin_locket", "Twin Locket", 200, I, Stats(intel: 6, ability: 0.02f, cdr: 0.05f), GarnetAmulet, SilverPendant);
            Finished(1, HuntersTalisman, "hunter_talisman", "Hunter's Talisman", 210, A, Stats(agi: 4, lmb: 0.06f, move: 0.03f), FangNecklace, SwiftRing);
            Finished(1, SoldiersGorget, "soldier_gorget", "Soldier's Gorget", 210, S, Stats(str: 11, lmb: 0.05f, armour: 0.02f), IronTorc, StoneRing);
            Finished(2, EmberLocket, "ember_locket", "Ember Locket", 370, I, Stats(intel: 8, ability: 0.03f, cdr: 0.06f), TwinLocket, EmberFeather);
            Finished(2, PilgrimsChain, "pilgrim_chain", "Pilgrim's Chain", 380, SI, Stats(str: 6, intel: 7, ability: 0.07f, cdr: 0.06f), TwinLocket, PrayerBeads);
            Finished(2, RavenTalisman, "raven_talisman", "Raven Talisman", 390, A, Stats(agi: 5, lmb: 0.11f, cdr: 0.05f, move: 0.03f), HuntersTalisman, SilverPendant);
            Finished(2, LionheartGorget, "lionheart", "Lionheart Gorget", 370, S, Stats(str: 18, lmb: 0.07f, armour: 0.03f), SoldiersGorget, EmberFeather);
            Finished(3, PhoenixHeart, "phoenix_heart", "Phoenix Heart", 640, I, Stats(intel: 13, ability: 0.09f, cdr: 0.08f), EmberLocket, QuartzRing);
            Finished(3, RosaryOfMercy, "mercy_rosary", "Rosary of Mercy", 640, SI, Stats(str: 12, intel: 10, ability: 0.11f, cdr: 0.07f), PilgrimsChain, KeepersCandle);
            Finished(3, TalonOfThePack, "pack_talon", "Talon of the Pack", 640, A, Stats(agi: 7, lmb: 0.19f, cdr: 0.06f, move: 0.06f), RavenTalisman, SwiftAnklet);
            Finished(4, Sunheart, "sunheart", "Sunheart", 950, I, Stats(intel: 20, ability: 0.19f, cdr: 0.11f), PhoenixHeart, AmethystRing);

            // Rings: a little of two things. Two are worn.
            slot = SiegeItemSlot.Ring;
            Basic(CopperBand, "ring_blade", "Copper Band", 100, SA, Stats(lmb: 0.04f, crit: 0.03f));
            Basic(SwiftRing, "ring_swift", "Swift Ring", 100, A, Stats(agi: 2, move: 0.02f));
            Basic(StoneRing, "ring_stone", "Stone Ring", 100, S, Stats(str: 3, armour: 0.02f));
            Basic(QuartzRing, "ring_sage", "Quartz Ring", 100, I, Stats(ability: 0.04f, cdr: 0.01f));
            Basic(JadeRing, "ring_jade", "Jade Ring", 100, I, Stats(intel: 3));
            Finished(1, BraidedRing, "braided_ring", "Braided Ring", 200, S, Stats(str: 6, lmb: 0.06f, crit: 0.04f, armour: 0.03f), StoneRing, CopperBand);
            Finished(1, DuelistsBand, "duelist_band", "Duelist's Band", 200, A, Stats(agi: 2, lmb: 0.07f, crit: 0.05f, move: 0.02f), CopperBand, SwiftRing);
            Finished(1, AmethystRing, "amethyst_ring", "Amethyst Ring", 200, I, Stats(intel: 5, ability: 0.05f, cdr: 0.01f), QuartzRing, JadeRing);
            Finished(2, GildedRing, "gilded_ring", "Gilded Ring", 350, S, Stats(str: 9, lmb: 0.08f, crit: 0.05f, armour: 0.04f), BraidedRing, LuckyCoin);
            Finished(2, HawkeyeRing, "hawkeye_ring", "Hawkeye Ring", 360, A, Stats(agi: 3, lmb: 0.13f, crit: 0.07f, move: 0.02f), DuelistsBand, ArchersCap);
            Finished(2, ConduitRing, "conduit_ring", "Conduit Ring", 360, I, Stats(intel: 7, ability: 0.08f, cdr: 0.02f), AmethystRing, Sparkstone);
            Finished(3, MisersSignet, "ring_miser", "Miser's Signet", 610, S, Stats(str: 20, lmb: 0.12f, crit: 0.05f, armour: 0.08f), GildedRing, StoneRing);
            Finished(3, RingOfTwoPaths, "ring_paths", "Ring of Two Paths", 610, AI, Stats(agi: 3, intel: 7, lmb: 0.13f, ability: 0.1f, crit: 0.07f, cdr: 0.02f, move: 0.02f), DuelistsBand, AmethystRing);
            Finished(3, DeepwellRing, "deepwell_ring", "Deepwell Ring", 610, I, Stats(intel: 13, ability: 0.13f, cdr: 0.02f), ConduitRing, JadeRing);

            // Trinkets: an effect, and hardly any numbers. Two are worn.
            slot = SiegeItemSlot.Trinket;
            Basic(StormChime, "chime", "Storm Chime", 280, SA);
            Basic(FencersToken, "token", "Fencer's Token", 260, SA);
            Basic(Whetstone, "whetstone", "Whetstone", 260, A, Stats(crit: 0.05f));
            Basic(SwiftAnklet, "anklet", "Swift Anklet", 240, A);
            Basic(WarDrum, "drum", "War Drum", 270, S);
            Basic(ThornIdol, "idol", "Thorn Idol", 250, S);
            Basic(BoneCharm, "charm", "Bone Charm", 260, SA);
            Basic(EmberFeather, "feather", "Ember Feather", 300, SAI);
            Basic(LuckyCoin, "coin", "Lucky Coin", 220, SAI);
            Basic(KeepersCandle, "candle", "Keeper's Candle", 260, SI);
            Basic(SandGlass, "glass", "Sand Glass", 290, I);
            Basic(CinderVial, "vial", "Cinder Vial", 270, I);
            Basic(WardStone, "wardstone", "Ward Stone", 260, I);
            Basic(Sparkstone, "sparkstone", "Sparkstone", 270, I);
            Finished(2, ThunderstepAnklet, "thunderstep", "Thunderstep Anklet", 350, SA, default, StormChime, SwiftAnklet);
            Finished(2, AssassinsKit, "assassin_kit", "Assassin's Kit", 350, A, Stats(crit: 0.06f), Whetstone, FencersToken);
            Finished(2, BarbedDrum, "barbed_drum", "Barbed Drum", 350, S, default, WarDrum, ThornIdol);
            Finished(2, GravediggersPurse, "grave_purse", "Gravedigger's Purse", 350, SA, default, BoneCharm, LuckyCoin);
            Finished(2, PilgrimsLantern, "pilgrim_lantern", "Pilgrim's Lantern", 350, SI, default, KeepersCandle, EmberFeather);
            Finished(2, FumingCenser, "fuming_censer", "Fuming Censer", 360, I, default, CinderVial, SandGlass);
            Finished(2, Stormglass, "stormglass", "Stormglass", 360, I, default, Sparkstone, SandGlass);
            Finished(3, ColossusHeart, "colossus_heart", "Colossus Heart", 610, S, Stats(str: 10), BarbedDrum, BoneCharm);
            Finished(3, WindcutterCharm, "windcutter", "Windcutter Charm", 610, A, Stats(lmb: 0.06f, crit: 0.07f), AssassinsKit, SwiftAnklet);
            Finished(3, EverburningLamp, "everburning_lamp", "Everburning Lamp", 610, I, Stats(intel: 6), FumingCenser, WardStone);

            // Artefacts come on top of everything that can be bought, so their numbers are small beside their effects. With the
            // best of everything else on, cooldown reduction is at its cap already, so none of them adds to that.
            slot = SiegeItemSlot.Artefact;
            Artefact(Skybreaker, 1, "skybreaker", "Skybreaker", Stats(lmb: 0.1f, ability: 0.06f));
            Artefact(RingOfCommand, 1, "ring_command", "Ring of Command", new SiegeStats { Health = 25f, AttackDamage = 0.05f, AbilityDamage = 0.05f });
            Artefact(AnsweringShield, 1, "answering_shield", "Answering Shield", new SiegeStats { Health = 40f, Armour = 0.04f });
            Artefact(HornOfEchoes, 2, "horn_echoes", "Horn of Echoes", Stats(ability: 0.16f));
            Artefact(UndyingMask, 2, "undying_mask", "Undying Mask", new SiegeStats { Health = 100f });
            Artefact(WellspringOrb, 2, "wellspring_orb", "Wellspring Orb", Stats(ability: 0.08f, speed: 0.08f));

            SiegeItem[] list = made.Values.ToArray();
            // From the lowest tier up, so that what goes into an item has its price already.
            foreach (SiegeItem item in list.OrderBy(i => i.Tier))
                foreach (int part in item.Parts)
                {
                    item.Price += made[part].Price;
                    if (!made[part].Into.Contains(item)) made[part].Into.Add(item);
                }
            for (int i = 0; i < list.Length; i++) Debug.Assert(list[i].Id == i, "Item ids must have no gaps: " + list[i].Name);
            return list;

            static SiegeStats Stats(float str = 0f, float agi = 0f, float intel = 0f, float lmb = 0f, float ability = 0f, float speed = 0f, float crit = 0f, float armour = 0f, float cdr = 0f, float move = 0f) =>
                new SiegeStats
                {
                    Strength = str, Agility = agi, Intelligence = intel, AttackDamage = lmb, AbilityDamage = ability, AttackSpeed = speed,
                    CriticalChance = crit, Armour = armour, CooldownReduction = cdr, MoveSpeed = move,
                };

            // A line may not end between a number and its unit.
            static string Whole(string text) => Regex.Replace(text, @"(?<=\d) (?=[sm]\b)", "\u00A0");

            SiegeItem Add(int id, string line, string name, int tier, int price, string suits, SiegeStats stats, string effect)
            {
                string numbers = SiegeStatKind.Describe(stats);
                effect = Whole(effect);
                var item = new SiegeItem
                {
                    Id = id, Name = name, Slot = slot, Line = line, Tier = tier, Price = price, Stats = stats, Effect = effect,
                    Description = numbers == "" ? effect : effect == "" ? numbers + "." : numbers + ". " + effect,
                };
                foreach (char c in suits) item.For |= 1 << SAI.IndexOf(c);
                made.Add(id, item);
                return item;
            }

            void Basic(int id, string line, string name, int price, string suits, SiegeStats stats = default) =>
                Add(id, line, name, 0, price, suits, stats, SiegeTrinketTuning.Describe(id));

            void Artefact(int id, int duel, string line, string name, SiegeStats stats) =>
                Add(id, line, name, duel, 0, SAI, stats, SiegeArtefactTuning.Describe(id));

            void Finished(int tier, int id, string line, string name, int recipe, string suits, SiegeStats stats, params int[] parts)
            {
                SiegeItem item = Add(id, line, name, tier, recipe, suits, stats, SiegeEffectTuning.Describe(id));
                item.Parts = parts;
                item.Recipe = new SiegeItem
                {
                    Id = RecipeBase + id, Name = "Recipe: " + name, Slot = slot, Line = "recipe", Tier = tier, Price = recipe, For = item.For,
                    Makes = item, Description = "Makes " + name + ".",
                };
                item.Recipe.Into.Add(item);
            }
        }
    }
}
