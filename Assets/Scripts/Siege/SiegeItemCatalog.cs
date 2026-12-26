using System.Collections.Generic;
using UnityEngine;

namespace Anathema.Siege
{
    public enum SiegeItemSlot : byte { Weapon, Helmet, Armour, Gloves, Necklace, Ring, Trinket }

    // One thing the shop sells.
    public sealed class SiegeItem
    {
        public int Id;            // its place in SiegeItemCatalog.All; travels between machines
        public string Name;
        public SiegeItemSlot Slot;
        public int Tier;          // 1 to 3
        public int Price;
        public SiegeStats Stats;
        public string Description; // written from the numbers

        // Items of one line are the same thing at different tiers: a worn one is upgraded for the difference in price. Also
        // the name of their picture in Resources/SiegeItems. A trinket is a line of its own.
        public string Line;

        // What selling it, or replacing it with something else, gives back.
        public int SellValue => Mathf.FloorToInt(Price * SiegeItemCatalog.SellShare);
    }

    // Everything the shop sells, prices and numbers included. Ids are the index: add new items at the end and never renumber
    // them.
    //
    // For scale: a hero has earned about 1,200 gold by the end of wave 5, 3,000 by wave 10 and 5,500 by wave 15, and starts
    // with about 200 health. A whole run pays for five tier 3 items, two of tier 2 and two trinkets. Chosen for one kind of
    // hero they come to about +70% of its main kind of damage, +25% attack speed or 20% cooldown reduction, +150 health and
    // 20% damage reduction.
    public static class SiegeItemCatalog
    {
        public const int None = -1;
        public const float SellShare = 0.5f;

        // Trinkets do something instead of adding numbers (SiegeTrinkets), so each has an id to be asked for by.
        public const int StormChime = 39, FencersToken = 40, SandGlass = 41, BoneCharm = 42, EmberFeather = 43,
                         KeepersCandle = 44, LuckyCoin = 45, SwiftAnklet = 46;

        static readonly List<SiegeItem> all = Build();

        public static IReadOnlyList<SiegeItem> All => all;

        public static SiegeItem Get(int id) => id >= 0 && id < all.Count ? all[id] : null;

        static List<SiegeItem> Build()
        {
            var list = new List<SiegeItem>();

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
                list.Add(new SiegeItem
                {
                    Id = id, Name = name, Slot = SiegeItemSlot.Trinket, Line = line, Tier = 1, Price = price,
                    Description = SiegeTrinketTuning.Describe(id),
                });
            }
        }
    }
}
