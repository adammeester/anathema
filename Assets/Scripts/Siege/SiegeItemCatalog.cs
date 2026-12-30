using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Anathema.Siege
{
    public enum SiegeItemSlot : byte { Weapon, Helmet, Armour, Gloves, Necklace, Ring, Trinket, Artefact }

    // One thing a hero can wear. The shop sells all of them but artefacts.
    public sealed class SiegeItem
    {
        public int Id;            // its place in SiegeItemCatalog.All; travels between machines
        public string Name;
        public SiegeItemSlot Slot;
        public int Tier;          // 1 to 3; a forged item's is its recipe's, 1 to 4; an artefact's is the duel it is won in
        public int Price;         // a forged item's parts and the forging together; an artefact has none
        public SiegeStats Stats;
        public string Effect = ""; // what it does beside its numbers: trinkets, artefacts and most forged items. Written from the numbers
        public string Description; // its numbers and its effect

        // Items of one line are the same thing at different tiers: a worn one is upgraded for the difference in price. Also
        // the name of their picture in Resources/SiegeItems. A trinket is a line of its own, and so are forged items and artefacts.
        public string Line;

        // What a forged item is made of (item ids, forged ones included), and what the merchant asks for the work. Nothing else
        // has parts.
        public int[] Parts = System.Array.Empty<int>();
        public int Forging;
        public bool Forged => Parts.Length > 0;

        // The last tier of recipes: one of them is all a hero can wear, and none is made before enough bosses have fallen.
        public bool Unique => Forged && Tier == SiegeItemCatalog.UniqueTier;
        public int Bosses => Unique ? SiegeItemCatalog.UniqueBosses : 0;

        // Won in a duel (SiegeArtefacts) and nowhere else. Never for sale, never sold, and no part of anything.
        public bool Artefact => Slot == SiegeItemSlot.Artefact;

        // Where this goes next: the recipes that ask for it, and for a line's higher tiers also the ones of its own place that
        // are worth more and count it in full (SiegeInventory.Counts).
        public readonly List<SiegeItem> Into = new List<SiegeItem>();

        // Is `other` this very item, or something that went into it: a lower tier, or a part, or something in one?
        public bool Includes(SiegeItem other)
        {
            if (Line == other.Line) return Tier >= other.Tier;
            foreach (int part in Parts) if (SiegeItemCatalog.Get(part).Includes(other)) return true;
            return false;
        }

        // Did any tier of this line go into it?
        public bool Has(string line)
        {
            if (Line == line) return true;
            foreach (int part in Parts) if (SiegeItemCatalog.Get(part).Has(line)) return true;
            return false;
        }

        // What selling it, or replacing it with something else, gives back.
        public int SellValue => Mathf.FloorToInt(Price * SiegeItemCatalog.SellShare);
    }

    // Everything a hero can wear, prices and numbers included. Ids are the index: add new items at the end and never renumber
    // them.
    //
    // For scale: a hero has earned about 1,200 gold by the end of wave 5, 3,000 by wave 10 and 5,500 by wave 15, and starts
    // with about 200 health. A whole run pays for five tier 3 items, two of tier 2 and two trinkets. Chosen for one kind of
    // hero they come to about +70% of its main kind of damage, +25% attack speed or 20% cooldown reduction, +150 health and
    // 20% damage reduction.
    //
    // Forged items are made of two others. Their recipes come in four tiers, and what one tier makes goes into the next:
    //   1. Two items of tier 1 become one: a little more than both, in one place. For the first two or three waves' gold.
    //   2. That and a trinket: the trinket's effect as well, a little stronger. Up to wave 6 or so.
    //   3. That and something a hero wears elsewhere: a stronger effect that does more. About wave 10.
    //   4. Unique: the strongest effect and one nothing else has. The recipe opens when the second boss falls, and takes most of
    //      what the last five waves pay.
    // Whatever is worn counts in full towards every one of them, so no way there is dearer than another.
    public static class SiegeItemCatalog
    {
        public const int None = -1;
        public const float SellShare = 0.5f;

        // Trinkets do something instead of adding numbers (SiegeTrinkets), so each has an id to be asked for by.
        public const int StormChime = 39, FencersToken = 40, SandGlass = 41, BoneCharm = 42, EmberFeather = 43,
                         KeepersCandle = 44, LuckyCoin = 45, SwiftAnklet = 46;

        // Forged items, by the tier of their recipe. What they do is in SiegeForgeTuning.
        public const int UniqueTier = 4, UniqueBosses = 2;
        public const int TemperedSabre = 47, BoundStaff = 48, LinedHelm = 49, StuddedCoat = 50, CordedGrips = 51, TwinLocket = 52,
                         BraidedRing = 53;
        public const int ThunderFalchion = 54, SundialStaff = 55, BonesetHelm = 56, VotiveCowl = 57, VotiveMail = 58, CouriersCoat = 59,
                         DuellingGauntlets = 60, EmberLocket = 61, GildedRing = 62, ThunderstepAnklet = 63;
        public const int TempestBlade = 64, StaffOfHours = 65, CrownOfBone = 66, VigilHood = 67, ShrinewardensPlate = 68,
                         WindrunnersLeathers = 69, RiposteGauntlets = 70, StarweaversWraps = 71, PhoenixHeart = 72,
                         RingOfTwoPaths = 73, MisersSignet = 74;
        public const int Worldsplitter = 75, EndlessHour = 76, BoneKingsCrown = 77, SanctuaryPlate = 78, Sunheart = 79,
                         CometfallWraps = 80;

        // Artefacts, by the duel they are won in. What they do is in SiegeArtefactTuning.
        public const int Skybreaker = 81, RingOfCommand = 82, AnsweringShield = 83;
        public const int HornOfEchoes = 84, UndyingMask = 85, WellspringOrb = 86;

        static readonly List<SiegeItem> all;

        static SiegeItemCatalog()
        {
            all = Build();
            foreach (SiegeItem item in all) if (item.Tier > 1 && !item.Forged && SiegeInventory.Single(item.Slot)) LeadOn(item);
        }

        // A higher tier of a line isn't named in a recipe for its own place, but counts towards one: the first ones up that are
        // worth more.
        static void LeadOn(SiegeItem item)
        {
            int next = 0;
            foreach (SiegeItem forged in all)
            {
                if (!forged.Forged || forged.Slot != item.Slot || forged.Price <= item.Price || !forged.Has(item.Line)) continue;
                if (next == 0) next = forged.Tier;
                if (forged.Tier == next && !item.Into.Contains(forged)) item.Into.Add(forged);
            }
        }

        public static IReadOnlyList<SiegeItem> All => all;

        public static SiegeItem Get(int id) => id >= 0 && id < all.Count ? all[id] : null;

        static List<SiegeItem> Build()
        {
            var list = new List<SiegeItem>();
            int tier = 0; // of the recipes being added

            // Weapons: damage and nothing else.
            Line(SiegeItemSlot.Weapon, "sword",
                ("Militia Sword", 150, new SiegeStats { AttackDamage = 0.12f }),
                ("Knight's Sword", 400, new SiegeStats { AttackDamage = 0.24f }),
                ("Champion's Sword", 900, new SiegeStats { AttackDamage = 0.4f }));
            Line(SiegeItemSlot.Weapon, "staff",
                ("Ashwood Staff", 150, new SiegeStats { AbilityDamage = 0.09f }),
                ("Runed Staff", 400, new SiegeStats { AbilityDamage = 0.17f }),
                ("Archmage's Staff", 900, new SiegeStats { AbilityDamage = 0.28f }));

            // Helmets: health and a second stat.
            Line(SiegeItemSlot.Helmet, "helm",
                ("Iron Helm", 120, new SiegeStats { Health = 20f, AttackDamage = 0.03f }),
                ("Knight's Helm", 330, new SiegeStats { Health = 40f, AttackDamage = 0.06f }),
                ("Champion's Helm", 760, new SiegeStats { Health = 65f, AttackDamage = 0.1f }));
            Line(SiegeItemSlot.Helmet, "hood",
                ("Woollen Hood", 120, new SiegeStats { Health = 15f, CooldownReduction = 0.02f }),
                ("Scholar's Hood", 330, new SiegeStats { Health = 30f, CooldownReduction = 0.04f }),
                ("Archmage's Hood", 760, new SiegeStats { Health = 50f, CooldownReduction = 0.07f }));

            // Armour: health and damage reduction, all of it or some of it with a lighter step.
            Line(SiegeItemSlot.Armour, "plate",
                ("Iron Plate", 130, new SiegeStats { Health = 25f, Armour = 0.06f }),
                ("Knight's Plate", 360, new SiegeStats { Health = 50f, Armour = 0.12f }),
                ("Champion's Plate", 820, new SiegeStats { Health = 85f, Armour = 0.2f }));
            Line(SiegeItemSlot.Armour, "leather",
                ("Hide Jerkin", 130, new SiegeStats { Health = 20f, Armour = 0.03f, MoveSpeed = 0.03f }),
                ("Scout's Leathers", 360, new SiegeStats { Health = 40f, Armour = 0.06f, MoveSpeed = 0.06f }),
                ("Ranger's Leathers", 820, new SiegeStats { Health = 70f, Armour = 0.1f, MoveSpeed = 0.1f }));

            // Gloves: attack speed.
            Line(SiegeItemSlot.Gloves, "gloves",
                ("Leather Gloves", 120, new SiegeStats { AttackSpeed = 0.06f }),
                ("Fencer's Gloves", 330, new SiegeStats { AttackSpeed = 0.12f }),
                ("Champion's Gloves", 760, new SiegeStats { AttackSpeed = 0.19f }));
            Line(SiegeItemSlot.Gloves, "wraps",
                ("Linen Wraps", 120, new SiegeStats { AttackSpeed = 0.03f, AbilityDamage = 0.03f }),
                ("Runed Wraps", 330, new SiegeStats { AttackSpeed = 0.06f, AbilityDamage = 0.05f }),
                ("Archmage's Wraps", 760, new SiegeStats { AttackSpeed = 0.1f, AbilityDamage = 0.08f }));

            // Necklaces: harder abilities, or more of them.
            Line(SiegeItemSlot.Necklace, "amulet",
                ("Garnet Amulet", 120, new SiegeStats { AbilityDamage = 0.05f }),
                ("Ruby Amulet", 330, new SiegeStats { AbilityDamage = 0.1f }),
                ("Heartfire Amulet", 760, new SiegeStats { AbilityDamage = 0.16f }));
            Line(SiegeItemSlot.Necklace, "pendant",
                ("Silver Pendant", 120, new SiegeStats { CooldownReduction = 0.04f }),
                ("Moon Pendant", 330, new SiegeStats { CooldownReduction = 0.08f }),
                ("Starlit Pendant", 760, new SiegeStats { CooldownReduction = 0.13f }));

            // Rings: a little of two things. Two are worn.
            Line(SiegeItemSlot.Ring, "ring_blade",
                ("Copper Band", 100, new SiegeStats { AttackDamage = 0.04f, AttackSpeed = 0.02f }),
                ("Duelist's Band", 300, new SiegeStats { AttackDamage = 0.07f, AttackSpeed = 0.03f }),
                ("Champion's Band", 700, new SiegeStats { AttackDamage = 0.11f, AttackSpeed = 0.05f }));
            Line(SiegeItemSlot.Ring, "ring_sage",
                ("Quartz Ring", 100, new SiegeStats { AbilityDamage = 0.04f, CooldownReduction = 0.01f }),
                ("Amethyst Ring", 300, new SiegeStats { AbilityDamage = 0.07f, CooldownReduction = 0.02f }),
                ("Archmage's Ring", 700, new SiegeStats { AbilityDamage = 0.11f, CooldownReduction = 0.03f }));
            Line(SiegeItemSlot.Ring, "ring_stone",
                ("Stone Ring", 100, new SiegeStats { Health = 12f, Armour = 0.02f }),
                ("Guard's Ring", 300, new SiegeStats { Health = 24f, Armour = 0.03f }),
                ("Warden's Ring", 700, new SiegeStats { Health = 40f, Armour = 0.05f }));

            Trinket(StormChime, "chime", "Storm Chime", 400);
            Trinket(FencersToken, "token", "Fencer's Token", 380);
            Trinket(SandGlass, "glass", "Sand Glass", 420);
            Trinket(BoneCharm, "charm", "Bone Charm", 360);
            Trinket(EmberFeather, "feather", "Ember Feather", 450);
            Trinket(KeepersCandle, "candle", "Keeper's Candle", 380);
            Trinket(LuckyCoin, "coin", "Lucky Coin", 300);
            Trinket(SwiftAnklet, "anklet", "Swift Anklet", 320);

            // Tier 1: numbers only.
            tier = 1;
            Forge(TemperedSabre, SiegeItemSlot.Weapon, "tempered_sabre", "Tempered Sabre", 50, Of("sword", 1), Of("ring_blade", 1),
                new SiegeStats { AttackDamage = 0.18f, AttackSpeed = 0.03f });
            Forge(BoundStaff, SiegeItemSlot.Weapon, "bound_staff", "Bound Staff", 50, Of("staff", 1), Of("ring_sage", 1),
                new SiegeStats { AbilityDamage = 0.15f, CooldownReduction = 0.01f });
            Forge(LinedHelm, SiegeItemSlot.Helmet, "lined_helm", "Lined Helm", 50, Of("helm", 1), Of("hood", 1),
                new SiegeStats { Health = 35f, AttackDamage = 0.04f, CooldownReduction = 0.02f });
            Forge(StuddedCoat, SiegeItemSlot.Armour, "studded_coat", "Studded Coat", 50, Of("plate", 1), Of("leather", 1),
                new SiegeStats { Health = 42f, Armour = 0.08f, MoveSpeed = 0.03f });
            Forge(CordedGrips, SiegeItemSlot.Gloves, "corded_grips", "Corded Grips", 50, Of("gloves", 1), Of("wraps", 1),
                new SiegeStats { AttackSpeed = 0.09f, AbilityDamage = 0.04f });
            Forge(TwinLocket, SiegeItemSlot.Necklace, "twin_locket", "Twin Locket", 50, Of("amulet", 1), Of("pendant", 1),
                new SiegeStats { AbilityDamage = 0.06f, CooldownReduction = 0.04f });
            Forge(BraidedRing, SiegeItemSlot.Ring, "braided_ring", "Braided Ring", 50, Of("ring_stone", 1), Of("ring_blade", 1),
                new SiegeStats { Health = 15f, Armour = 0.03f, AttackDamage = 0.05f, AttackSpeed = 0.02f });

            // Tier 2: a trinket's effect joins them. Every trinket is in at least one.
            tier = 2;
            Forge(ThunderFalchion, SiegeItemSlot.Weapon, "thunder_falchion", "Thunder Falchion", 80, TemperedSabre, StormChime,
                new SiegeStats { AttackDamage = 0.24f, AttackSpeed = 0.04f });
            Forge(SundialStaff, SiegeItemSlot.Weapon, "sundial_staff", "Sundial Staff", 80, BoundStaff, SandGlass,
                new SiegeStats { AbilityDamage = 0.19f, CooldownReduction = 0.01f });
            Forge(BonesetHelm, SiegeItemSlot.Helmet, "boneset_helm", "Boneset Helm", 80, LinedHelm, BoneCharm,
                new SiegeStats { Health = 50f, AttackDamage = 0.06f, CooldownReduction = 0.02f });
            Forge(VotiveCowl, SiegeItemSlot.Helmet, "votive_cowl", "Votive Cowl", 80, LinedHelm, KeepersCandle,
                new SiegeStats { Health = 45f, AttackDamage = 0.05f, CooldownReduction = 0.04f });
            Forge(VotiveMail, SiegeItemSlot.Armour, "votive_mail", "Votive Mail", 80, StuddedCoat, KeepersCandle,
                new SiegeStats { Health = 60f, Armour = 0.12f, MoveSpeed = 0.03f });
            Forge(CouriersCoat, SiegeItemSlot.Armour, "courier_coat", "Courier's Coat", 80, StuddedCoat, SwiftAnklet,
                new SiegeStats { Health = 52f, Armour = 0.09f, MoveSpeed = 0.07f });
            Forge(DuellingGauntlets, SiegeItemSlot.Gloves, "duelling_gauntlets", "Duelling Gauntlets", 80, CordedGrips, FencersToken,
                new SiegeStats { AttackSpeed = 0.13f, AbilityDamage = 0.05f });
            Forge(EmberLocket, SiegeItemSlot.Necklace, "ember_locket", "Ember Locket", 80, TwinLocket, EmberFeather,
                new SiegeStats { AbilityDamage = 0.1f, CooldownReduction = 0.05f });
            Forge(GildedRing, SiegeItemSlot.Ring, "gilded_ring", "Gilded Ring", 80, BraidedRing, LuckyCoin,
                new SiegeStats { Health = 22f, Armour = 0.03f, AttackDamage = 0.06f, AttackSpeed = 0.03f });
            Forge(ThunderstepAnklet, SiegeItemSlot.Trinket, "thunderstep", "Thunderstep Anklet", 180, StormChime, SwiftAnklet,
                new SiegeStats());

            // Tier 3.
            tier = 3;
            Forge(TempestBlade, SiegeItemSlot.Weapon, "tempest_blade", "Tempest Blade", 270, ThunderFalchion, Of("ring_blade", 3),
                new SiegeStats { AttackDamage = 0.48f, AttackSpeed = 0.1f });
            Forge(StaffOfHours, SiegeItemSlot.Weapon, "staff_hours", "Staff of Hours", 200, SundialStaff, Of("amulet", 3),
                new SiegeStats { AbilityDamage = 0.38f, CooldownReduction = 0.01f });
            Forge(CrownOfBone, SiegeItemSlot.Helmet, "crown_bone", "Crown of Bone", 170, BonesetHelm, Of("ring_stone", 3),
                new SiegeStats { Health = 105f, AttackDamage = 0.11f, Armour = 0.06f, CooldownReduction = 0.02f });
            Forge(VigilHood, SiegeItemSlot.Helmet, "vigil_hood", "Vigil Hood", 400, VotiveCowl, Of("amulet", 2),
                new SiegeStats { Health = 70f, AttackDamage = 0.05f, AbilityDamage = 0.12f, CooldownReduction = 0.05f });
            Forge(ShrinewardensPlate, SiegeItemSlot.Armour, "shrine_plate", "Shrinewarden's Plate", 430, VotiveMail, Of("ring_stone", 2),
                new SiegeStats { Health = 110f, Armour = 0.22f, MoveSpeed = 0.03f });
            Forge(WindrunnersLeathers, SiegeItemSlot.Armour, "wind_leather", "Windrunner's Leathers", 440, CouriersCoat, Of("gloves", 2),
                new SiegeStats { Health = 85f, AttackSpeed = 0.13f, Armour = 0.13f, MoveSpeed = 0.13f });
            Forge(RiposteGauntlets, SiegeItemSlot.Gloves, "riposte", "Riposte Gauntlets", 450, DuellingGauntlets, Of("ring_blade", 2),
                new SiegeStats { AttackDamage = 0.09f, AbilityDamage = 0.05f, AttackSpeed = 0.21f });
            Forge(StarweaversWraps, SiegeItemSlot.Gloves, "star_wraps", "Starweaver's Wraps", 500, CordedGrips, Of("pendant", 3),
                new SiegeStats { AbilityDamage = 0.1f, AttackSpeed = 0.12f, CooldownReduction = 0.13f });
            Forge(PhoenixHeart, SiegeItemSlot.Necklace, "phoenix_heart", "Phoenix Heart", 480, EmberLocket, Of("ring_sage", 2),
                new SiegeStats { AbilityDamage = 0.21f, CooldownReduction = 0.07f });
            Forge(RingOfTwoPaths, SiegeItemSlot.Ring, "ring_paths", "Ring of Two Paths", 300, Of("ring_blade", 3), Of("ring_sage", 3),
                new SiegeStats { AttackDamage = 0.15f, AbilityDamage = 0.15f, AttackSpeed = 0.06f, CooldownReduction = 0.03f });
            Forge(MisersSignet, SiegeItemSlot.Ring, "ring_miser", "Miser's Signet", 170, GildedRing, Of("ring_stone", 3),
                new SiegeStats { Health = 68f, AttackDamage = 0.06f, AttackSpeed = 0.03f, Armour = 0.09f });

            // Tier 4: unique, one for each way to play.
            tier = UniqueTier;
            Forge(Worldsplitter, SiegeItemSlot.Weapon, "worldsplitter", "Worldsplitter", 250, TempestBlade, ThunderstepAnklet,
                new SiegeStats { AttackDamage = 0.62f, AttackSpeed = 0.13f });
            Forge(EndlessHour, SiegeItemSlot.Weapon, "endless_hour", "Endless Hour", 330, StaffOfHours, Of("wraps", 3),
                new SiegeStats { AbilityDamage = 0.5f, AttackSpeed = 0.11f, CooldownReduction = 0.01f });
            Forge(BoneKingsCrown, SiegeItemSlot.Helmet, "bone_king", "Bone King's Crown", 340, CrownOfBone, Of("gloves", 3),
                new SiegeStats { Health = 145f, AttackDamage = 0.17f, AttackSpeed = 0.21f, Armour = 0.08f, CooldownReduction = 0.02f });
            Forge(SanctuaryPlate, SiegeItemSlot.Armour, "sanctuary_plate", "Sanctuary Plate", 440, ShrinewardensPlate, Of("helm", 3),
                new SiegeStats { Health = 210f, AttackDamage = 0.11f, Armour = 0.3f, MoveSpeed = 0.03f });
            Forge(Sunheart, SiegeItemSlot.Necklace, "sunheart", "Sunheart", 400, PhoenixHeart, Of("ring_sage", 3),
                new SiegeStats { AbilityDamage = 0.38f, CooldownReduction = 0.1f });
            Forge(CometfallWraps, SiegeItemSlot.Gloves, "cometfall", "Cometfall Wraps", 390, StarweaversWraps, Of("amulet", 3),
                new SiegeStats { AbilityDamage = 0.32f, AttackSpeed = 0.14f, CooldownReduction = 0.13f });

            // Artefacts come on top of everything that can be bought, so their numbers are small beside their effects: a tier 2
            // ring's for the first duel, a tier 3 ring's for the second. With the best of everything else on, damage reduction
            // just reaches its cap, and cooldown reduction is there already, so none of them adds to that.
            Artefact(Skybreaker, 1, "skybreaker", "Skybreaker", new SiegeStats { AttackDamage = 0.1f, AbilityDamage = 0.06f });
            Artefact(RingOfCommand, 1, "ring_command", "Ring of Command", new SiegeStats { Health = 25f, AttackDamage = 0.05f, AbilityDamage = 0.05f });
            Artefact(AnsweringShield, 1, "answering_shield", "Answering Shield", new SiegeStats { Health = 40f, Armour = 0.04f });
            Artefact(HornOfEchoes, 2, "horn_echoes", "Horn of Echoes", new SiegeStats { AbilityDamage = 0.16f });
            Artefact(UndyingMask, 2, "undying_mask", "Undying Mask", new SiegeStats { Health = 100f });
            Artefact(WellspringOrb, 2, "wellspring_orb", "Wellspring Orb", new SiegeStats { AbilityDamage = 0.08f, AttackSpeed = 0.08f });

            return list;

            void Line(SiegeItemSlot slot, string line, params (string name, int price, SiegeStats stats)[] tiers)
            {
                for (int i = 0; i < tiers.Length; i++)
                    list.Add(new SiegeItem
                    {
                        Id = list.Count, Name = tiers[i].name, Slot = slot, Line = line, Tier = i + 1, Price = tiers[i].price,
                        Stats = tiers[i].stats, Description = SiegeStatKind.Describe(tiers[i].stats) + ".",
                    });
            }

            void Trinket(int id, string line, string name, int price)
            {
                Debug.Assert(id == list.Count, "Item ids must match their order: " + name);
                string effect = Whole(SiegeTrinketTuning.Describe(id));
                list.Add(new SiegeItem
                {
                    Id = id, Name = name, Slot = SiegeItemSlot.Trinket, Line = line, Tier = 1, Price = price,
                    Effect = effect, Description = effect,
                });
            }

            void Artefact(int id, int duel, string line, string name, SiegeStats stats)
            {
                Debug.Assert(id == list.Count, "Item ids must match their order: " + name);
                string effect = Whole(SiegeArtefactTuning.Describe(id));
                list.Add(new SiegeItem
                {
                    Id = id, Name = name, Slot = SiegeItemSlot.Artefact, Line = line, Tier = duel, Stats = stats,
                    Effect = effect, Description = SiegeStatKind.Describe(stats) + ". " + effect,
                });
            }

            // A line may not end between a number and its unit.
            static string Whole(string text) => Regex.Replace(text, @"(?<=\d) (?=[sm]\b)", "\u00A0");

            int Of(string line, int at) => list.Find(i => i.Line == line && i.Tier == at).Id;

            void Forge(int id, SiegeItemSlot slot, string line, string name, int forging, int first, int second, SiegeStats stats)
            {
                Debug.Assert(id == list.Count, "Item ids must match their order: " + name);
                string numbers = SiegeStatKind.Describe(stats), effect = Whole(SiegeForgeTuning.Describe(id));
                var item = new SiegeItem
                {
                    Id = id, Name = name, Slot = slot, Line = line, Tier = tier, Parts = new[] { first, second }, Forging = forging,
                    Price = list[first].Price + list[second].Price + forging, Stats = stats,
                    Effect = effect, Description = numbers == "" ? effect : effect == "" ? numbers + "." : numbers + ". " + effect,
                };
                list[first].Into.Add(item);
                list[second].Into.Add(item);
                list.Add(item);
            }
        }
    }
}
