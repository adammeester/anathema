using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Anathema.Net;
using Anathema.Siege;
using NUnit.Framework;
using UnityEngine;
using M = Anathema.Siege.SiegeEffectTuning;

namespace Anathema.Tests
{
    // What the Siege merchant sells and how parts become items, without a run: the catalogue as a whole, and the rules of the
    // inventory. Paying, reach and the server's refusals are in SiegeShopTests.
    public class SiegeBuildTests
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;

        static SiegeItem Item(int id) => SiegeItemCatalog.Get(id);
        static IEnumerable<SiegeItem> All => SiegeItemCatalog.All;
        static IEnumerable<SiegeItem> Finished => All.Where(i => i.Built);
        static IEnumerable<SiegeItem> Basics => All.Where(i => i.Basic);
        static readonly SiegeItemSlot[] Sold = SiegeInventory.Places.Where(s => s != SiegeItemSlot.Artefact).ToArray();
        static readonly SiegeAttribute[] Attributes = { SiegeAttribute.Strength, SiegeAttribute.Agility, SiegeAttribute.Intelligence };
        // What its numbers come to, without the LMB damage a hero with its attribute as the primary one gets besides.
        static SiegeStats Given(SiegeItem item) => SiegeAttributes.Effects(item.Stats, SiegeAttribute.None);

        // --- The catalogue ------------------------------------------------------------------------------------------------

        [Test]
        public void EveryItem_IsWellFormed_WithAPictureAndATextOfItsOwn()
        {
            var names = new HashSet<string>();
            var pictures = new HashSet<string>();
            for (int i = 0; i < SiegeItemCatalog.All.Count; i++)
            {
                SiegeItem item = SiegeItemCatalog.All[i];
                Assert.AreEqual(i, item.Id);
                Assert.IsTrue(names.Add(item.Name), "two items are called " + item.Name);
                Assert.IsTrue(pictures.Add(item.Line), "two items look like " + item.Line);
                CollectionAssert.Contains(SiegeInventory.Places, item.Slot);
                if (item.Artefact) Assert.AreEqual(0, item.Price, item.Name + " can't be bought"); // SiegeArtefactTests has the rest
                else Assert.Greater(item.Price, 0);
                Assert.AreEqual(0, item.Price % 10, item.Name + ": half of it has to be a whole number, and prices are round");
                Assert.IsNotNull(Resources.Load<Texture2D>("SiegeItems/" + item.Line), "no picture of " + item.Name);

                // Written from the numbers: all of them are in it, and nothing else is but what the item does.
                Assert.IsNotEmpty(item.Description, item.Name);
                string numbers = SiegeStatKind.Describe(item.Stats);
                StringAssert.StartsWith(numbers, item.Description);
                StringAssert.EndsWith(item.Effect, item.Description);
                foreach (SiegeStatKind kind in SiegeStatKind.All)
                    if (kind.Of(item.Stats) > 0f) StringAssert.Contains(kind.Name.ToLowerInvariant(), numbers.ToLowerInvariant(), item.Name);
                Assert.IsTrue(numbers != "" || item.Effect != "", item.Name + " does nothing");
            }
            Assert.IsNull(SiegeItemCatalog.Get(SiegeItemCatalog.None));
            Assert.IsNull(SiegeItemCatalog.Get(SiegeItemCatalog.All.Count));
            Assert.IsNull(SiegeItemCatalog.Get(SiegeItemCatalog.RecipeBase + SiegeItemCatalog.MilitiaSword), "a recipe for a basic item");
            Assert.IsNull(SiegeItemCatalog.Get(int.MaxValue));
            Assert.IsNotNull(Resources.Load<Texture2D>("SiegeItems/recipe"));
            foreach (string picture in new[] { "basic", "trinket", "recipe", "built1", "built2", "built3", "built4", "artefact", "empty" })
            {
                Assert.IsNotNull(Resources.Load<Texture2D>("SiegeItems/back_" + picture), picture);
                Assert.IsNotNull(Resources.Load<Texture2D>("SiegeItems/frame_" + picture), picture);
            }
        }

        // The complaint this shop was rebuilt for: armour gave an Intelligence champion nothing.
        [Test]
        public void EverySlot_HasEnoughToChooseFrom_ForEveryAttribute()
        {
            foreach (SiegeItemSlot slot in Sold.Distinct())
            {
                Assert.GreaterOrEqual(Basics.Count(i => i.Slot == slot), 4, slot + ": basic items");
                Assert.GreaterOrEqual(Finished.Count(i => i.Slot == slot), 6, slot + ": finished items");
                foreach (SiegeAttribute attribute in Attributes)
                {
                    Assert.GreaterOrEqual(Basics.Count(i => i.Slot == slot && i.Suits(attribute)), 1, $"{slot}: basic for {attribute}");
                    Assert.GreaterOrEqual(Finished.Count(i => i.Slot == slot && i.Suits(attribute)), 2, $"{slot}: finished for {attribute}");
                }
            }
            // What is said to be for an attribute has something for it: trinkets by what they do, the rest by numbers.
            foreach (SiegeItem item in All.Where(i => !i.Artefact && i.Slot != SiegeItemSlot.Trinket))
            {
                SiegeStats s = item.Stats;
                Assert.AreNotEqual(0, item.For, item.Name);
                if (item.Suits(SiegeAttribute.Intelligence)) Assert.Greater(s.Intelligence + s.AbilityDamage + s.CooldownReduction, 0f, item.Name);
                if (item.Suits(SiegeAttribute.Agility)) Assert.Greater(s.Agility + s.AttackDamage + s.CriticalChance + s.CooldownReduction, 0f, item.Name);
                if (item.Suits(SiegeAttribute.Strength)) Assert.Greater(s.Strength + s.AttackDamage + s.CooldownReduction, 0f, item.Name);
            }
            foreach (SiegeItem robe in Finished.Where(i => i.Slot == SiegeItemSlot.Armour && i.Suits(SiegeAttribute.Intelligence)))
                Assert.Greater(robe.Stats.Intelligence, robe.Stats.Strength, robe.Name);
            Debug.Log($"[report] {Basics.Count()} basic items, {Finished.Count()} finished: " + string.Join("; ", Sold.Distinct().Select(slot =>
                $"{slot} {Basics.Count(i => i.Slot == slot)}+{Finished.Count(i => i.Slot == slot)}")));
        }

        [Test]
        public void EveryRecipe_CostsAtLeast200_AndMoreWithEveryTier()
        {
            int before = 0, dearest = 0;
            for (int tier = 1; tier <= SiegeItemCatalog.UniqueTier; tier++)
            {
                SiegeItem[] items = Finished.Where(i => i.Tier == tier).ToArray();
                Assert.GreaterOrEqual(items.Min(i => i.Recipe.Price), 200);
                Assert.Greater(items.Min(i => i.Recipe.Price), before, "recipes of tier " + tier);
                Assert.Greater(items.Min(i => i.Price), dearest, "items of tier " + tier);
                before = items.Max(i => i.Recipe.Price);
                dearest = items.Max(i => i.Price);
                Debug.Log($"[report] tier {tier}: {items.Length} items, recipes {items.Min(i => i.Recipe.Price)}-{before}, whole {items.Min(i => i.Price)}-{dearest}");
            }

            // Whatever is owned already, what is still paid is never less than the recipe.
            foreach (SiegeItem item in Finished)
            {
                var items = new SiegeInventory();
                for (int i = 0; i < item.Parts.Length; i++) items.Put(SiegeInventory.Bag + i, item.Parts[i]);
                SiegeDeal deal = items.DealFor(item);
                Assert.AreEqual((SiegeRefusal.None, item.Recipe.Price), (deal.Refusal, deal.Cost), item.Name);
                foreach (SiegeItem other in All.Where(i => !i.Artefact && i != item))
                {
                    items.Set(null);
                    items.Put(SiegeInventory.Bag, other.Id);
                    Assert.GreaterOrEqual(items.DealFor(item).Cost, item.Recipe.Price, $"{item.Name} with a {other.Name}");
                }
            }
        }

        [Test]
        public void EveryFinishedItem_IsItsPartsAndItsRecipe_AndMoreThanThem()
        {
            foreach (SiegeItem item in Finished)
            {
                SiegeItem[] parts = item.Parts.Select(Item).ToArray();
                Assert.That(parts.Length, Is.InRange(2, 3), item.Name);
                Assert.AreEqual(parts.Sum(p => p.Price) + item.Recipe.Price, item.Price, item.Name);
                Assert.AreEqual(parts.Sum(p => p.SellValue) + item.Recipe.SellValue, item.SellValue, item.Name + ": built or in pieces, it fetches the same");
                Assert.IsTrue(item.Recipe.IsRecipe && item.Recipe.Makes == item && Item(item.Recipe.Id) == item.Recipe && !item.Recipe.Built, item.Name);
                Assert.AreEqual("", SiegeStatKind.Describe(item.Recipe.Stats), "a recipe has no numbers");
                Assert.AreEqual(item.Slot, parts[0].Slot, item.Name + " isn't built from something in its own place");
                Assert.AreEqual(item.Tier == 1, item.Effect == "", item.Name + ": tier 1 is numbers only, and nothing else is");
                foreach (SiegeItem part in parts)
                {
                    Assert.Less(part.Tier, item.Tier, item.Name); // so nothing is a part of itself, however deep
                    CollectionAssert.Contains(part.Into, item);
                    Assert.IsTrue(item.Includes(part) && !part.Includes(item));
                    foreach (SiegeStatKind kind in SiegeStatKind.All)
                        Assert.GreaterOrEqual(kind.Of(item.Stats), kind.Of(part.Stats) - 0.0001f, $"{item.Name} has less {kind.Name} than its {part.Name}");
                }
            }
            foreach (SiegeItem item in Basics) Assert.IsNotEmpty(item.Into, item.Name + " leads nowhere");
            foreach (SiegeItem item in All)
            {
                CollectionAssert.AllItemsAreUnique(item.Into);
                foreach (SiegeItem into in item.Into) Assert.IsTrue(into.Parts.Contains(item.Id), $"{item.Name} into {into.Name}");
            }

            // Everything can be had: bought by itself from nothing, by the shop's own rules.
            foreach (SiegeItem item in All.Where(i => !i.Artefact))
            {
                var items = new SiegeInventory();
                SiegeDeal deal = items.DealFor(item);
                Assert.AreEqual((SiegeRefusal.None, item.Price), (deal.Refusal, deal.Cost), item.Name);
                items.Accept(deal);
                Assert.IsTrue(items.Wears(item.Id) && items.BagUsed == 0, item.Name);
            }
        }

        // Of the worn items with one effect the first on its ladder counts, so whatever goes into an item has to stand below it.
        [Test]
        public void EveryEffect_GetsStronger_WithWhatItGoesInto()
        {
            int ladders = 0, steps = 0;
            foreach (FieldInfo field in typeof(M).GetFields(Any).Where(f => f.FieldType.IsArray))
            {
                var ladder = ((Array)field.GetValue(null)).Cast<ISiegeEffect>().ToArray();
                ladders++;
                CollectionAssert.AllItemsAreUnique(ladder.Select(e => e.Item), field.Name);
                for (int low = 1; low < ladder.Length; low++)
                    for (int high = 0; high < low; high++)
                    {
                        Assert.IsFalse(Item(ladder[low].Item).Includes(Item(ladder[high].Item)), field.Name + ": " + Item(ladder[low].Item).Name + " counts less than what it is made of");
                        if (Item(ladder[high].Item).Includes(Item(ladder[low].Item))) steps++;
                    }
                // And nothing on the way loses it.
                foreach (SiegeItem item in Finished.Where(i => ladder.Any(e => i.Id != e.Item && i.Includes(Item(e.Item)))))
                    CollectionAssert.Contains(ladder.Select(e => e.Item), item.Id, $"{item.Name} lost one of the {field.Name}");
                // Whatever has an effect says so.
                foreach (ISiegeEffect e in ladder) Assert.IsNotEmpty(Item(e.Item).Effect, field.Name);
            }
            Assert.AreEqual(19, ladders);
            Assert.Greater(steps, 40);
        }

        // What a hero can add up to stays inside the caps, and a full set of the best costs more than a run pays.
        [Test]
        public void TheBestSets_StayWithinTheirMeans()
        {
            float Won(SiegeEventKind duel, Func<SiegeStats, float> stat) => SiegeArtefacts.Prizes(duel).Max(id => stat(Given(Item(id))));
            // A second finished ring or trinket is another one.
            float BestOf(SiegeItemSlot slot, Func<SiegeStats, float> stat, bool unique) =>
                All.Where(i => i.Slot == slot && (unique || !i.Unique)).Select(i => stat(Given(i))).OrderByDescending(v => v).Take(Sold.Count(s => s == slot)).Sum();
            float Most(Func<SiegeStats, float> stat) => Sold.Distinct().Sum(slot => BestOf(slot, stat, true)) + Won(SiegeEventKind.Duel, stat) + Won(SiegeEventKind.Mirror, stat);
            Assert.LessOrEqual(Most(s => s.Armour), SiegeHero.MaxArmour + 0.0001f);
            Assert.LessOrEqual(Most(s => s.CooldownReduction), SiegeHero.MaxCooldownReduction + 0.0001f);
            Assert.Less(Most(s => s.CriticalChance), 0.75f, "a critical hit should stay a matter of luck");
            // The fastest set one hero can wear, on the hero whose own Agility is highest when the last wave comes.
            float Fastest(SiegeItemSlot slot) => BestOf(slot, s => s.AttackSpeed, false);
            float fastest = Sold.Distinct().Sum(Fastest) + All.Where(i => i.Unique).Max(i => Given(i).AttackSpeed - Fastest(i.Slot))
                + Won(SiegeEventKind.Duel, s => s.AttackSpeed) + Won(SiegeEventKind.Mirror, s => s.AttackSpeed);
            Assert.LessOrEqual(fastest + SiegeLevels.Stats(15, SiegeAttribute.Agility).AttackSpeed, SiegeHero.MaxAttackSpeed, "Agility would be wasted within the fifteen waves");
            int cheapestFull = Sold.Sum(slot => All.Where(i => i.Slot == slot && i.Tier >= 3).Min(i => i.Price));
            Assert.Greater(cheapestFull, 5500);
            Debug.Log($"[report] full tier 3 set from {cheapestFull} gold; most armour {Most(s => s.Armour):P0}, cooldown {Most(s => s.CooldownReduction):P0}, LMB {Most(s => s.AttackDamage):P0}, ability {Most(s => s.AbilityDamage):P0}, attack speed {Most(s => s.AttackSpeed):P0}, critical {Most(s => s.CriticalChance):P0}, health {Most(s => s.Health)}");
        }

        // The user's word for it: "the concept of forging" is gone, from what is read and from what the code calls things.
        [Test]
        public void NothingSaysForgeAnyMore()
        {
            var word = new Regex("forg(e(?!t)|i|ed)", RegexOptions.IgnoreCase);
            foreach (SiegeItem item in All.SelectMany(i => i.Built ? new[] { i, i.Recipe } : new[] { i }))
                Assert.IsFalse(word.IsMatch(item.Name + " " + item.Description + " " + item.Line), item.Name);
            string scripts = Path.Combine(Application.dataPath, "Scripts");
            foreach (string file in Directory.GetFiles(Path.Combine(scripts, "Siege"), "*.cs").Concat(Directory.GetFiles(Path.Combine(scripts, "Net"), "NetGame.Siege*.cs")))
            {
                Assert.IsFalse(word.IsMatch(Path.GetFileName(file)), file);
                Assert.IsEmpty(word.Matches(File.ReadAllText(file)).Cast<Match>().Select(m => m.Value), file);
            }
        }

        // --- Buying and combining -----------------------------------------------------------------------------------------

        [Test]
        public void WhatIsBought_GoesOn_ThenIntoTheBag()
        {
            var items = new SiegeInventory();
            SiegeItem band = Item(SiegeItemCatalog.CopperBand), stone = Item(SiegeItemCatalog.StoneRing), sword = Item(SiegeItemCatalog.MilitiaSword), staff = Item(SiegeItemCatalog.AshwoodStaff);
            void Buys(SiegeItem item, int place)
            {
                SiegeDeal deal = items.DealFor(item);
                Assert.AreEqual((SiegeRefusal.None, place, item.Price), (deal.Refusal, deal.Place, deal.Cost), item.Name);
                items.Accept(deal);
                Assert.AreSame(item, items.At(place));
            }
            Buys(band, 5);
            Buys(band, 6);
            Buys(sword, 0);
            SiegeStats worn = items.Total;
            Buys(staff, SiegeInventory.Bag);
            Buys(stone, SiegeInventory.Bag + 1);
            Assert.AreEqual(worn, items.Total, "the bag counts");
            Assert.IsFalse(items.Wears(staff.Id));
            for (int i = 2; i < SiegeInventory.BagSize; i++) Buys(staff, SiegeInventory.Bag + i);
            Assert.AreEqual(SiegeRefusal.BagFull, items.DealFor(staff).Refusal);
            Assert.AreEqual(SiegeRefusal.None, items.DealFor(Item(SiegeItemCatalog.IronHelm)).Refusal, "there is a free place for a helmet");
            Assert.AreEqual(SiegeRefusal.BagFull, items.DealFor(Item(SiegeItemCatalog.LinedHelm).Recipe).Refusal);

            // The last part of something goes through a full bag, because it never stays there.
            items.Put(SiegeInventory.Bag, Item(SiegeItemCatalog.BraidedRing).Recipe.Id);
            items.Put(SiegeInventory.Bag + 1, staff.Id);
            SiegeDeal last = items.DealFor(stone);
            Assert.AreEqual((SiegeRefusal.None, stone.Price), (last.Refusal, last.Cost));
            CollectionAssert.AreEqual(new[] { Item(SiegeItemCatalog.BraidedRing) }, last.Makes);

            // Two of something nothing needs two of are gold thrown away.
            items.Set(null);
            items.Put(0, SiegeItemCatalog.TempestBlade);
            Assert.AreEqual((SiegeRefusal.Owned, 0), (items.DealFor(Item(SiegeItemCatalog.TempestBlade)).Refusal, items.DealFor(Item(SiegeItemCatalog.TempestBlade)).Place));
            Assert.AreEqual(SiegeRefusal.Owned, items.DealFor(Item(SiegeItemCatalog.TempestBlade).Recipe).Refusal);
            items.Put(SiegeInventory.Bag, Item(SiegeItemCatalog.TwinLocket).Recipe.Id);
            Assert.AreEqual(SiegeRefusal.Owned, items.DealFor(Item(SiegeItemCatalog.TwinLocket).Recipe).Refusal);
            Assert.AreEqual(SiegeRefusal.NotSold, items.DealFor(null).Refusal);
            Assert.AreEqual(SiegeRefusal.NotSold, items.DealFor(Item(SiegeItemCatalog.Skybreaker)).Refusal);
        }

        // Every finished item, its parts split between the bag and what is worn in every way there is, and what is missing bought
        // in every order: exactly one of it comes out, exactly the parts are gone, and nothing else is touched.
        [Test]
        public void EveryItem_CombinesFromEverySplit_InEveryOrder()
        {
            int cases = 0;
            foreach (SiegeItem item in Finished)
            {
                SiegeItem[] whole = item.Parts.Select(Item).Append(item.Recipe).ToArray();
                foreach (SiegeItem[] order in Orders(whole))
                    for (int split = 0; split < 1 << order.Length; split++)
                    {
                        var items = new SiegeInventory();
                        // Things that have nothing to do with it: something in the bag, and an artefact.
                        SiegeItem other = All.First(i => i.Basic && !item.Includes(i)); // not a part of a part either
                        items.Put(SiegeInventory.Size - 1, other.Id);
                        items.Put(9, SiegeItemCatalog.Skybreaker);
                        int paid = 0;
                        for (int i = 0; i < order.Length; i++)
                        {
                            SiegeDeal deal = items.DealFor(order[i]);
                            Assert.AreEqual(SiegeRefusal.None, deal.Refusal, $"{order[i].Name} for {item.Name}");
                            // A part made with another of the parts takes the one that is here, which is then missing.
                            bool eats = order.Any(part => part != item.Recipe && Item(part.Id).Built && order.Any(p => p != part && part.Includes(p)));
                            if (!eats) Assert.AreEqual(i == order.Length - 1 ? 1 : 0, deal.Makes.Count, item.Name + " was built too early or not at all");
                            paid += deal.Cost;
                            items.Accept(deal);
                            if (i == order.Length - 1) break;
                            // This one worn or in the bag, as the split says and as far as it can be.
                            int at = Array.FindLastIndex(items.Held(), id => id == order[i].Id);
                            bool bag = (split & 1 << i) != 0;
                            if (SiegeInventory.InBag(at) != bag && items.Swap(at) >= 0) items.Move(at, items.Swap(at));
                        }
                        if (items.Count(item.Id) == 0)
                        {
                            SiegeDeal rest = items.DealFor(item);
                            paid += rest.Cost;
                            items.Accept(rest);
                        }
                        Assert.AreEqual(item.Price, paid, item.Name);
                        CollectionAssert.AreEquivalent(new[] { item.Id, other.Id, SiegeItemCatalog.Skybreaker }, items.Held().Where(id => id >= 0), item.Name);
                        Assert.IsTrue(items.Wears(item.Id), item.Name + " isn't worn, though its place is free");
                        cases++;
                    }
            }
            Debug.Log($"[report] {cases} ways to combine {Finished.Count()} items");

            IEnumerable<SiegeItem[]> Orders(SiegeItem[] of) => of.Length == 1 ? new[] { of }
                : Enumerable.Range(0, of.Length).SelectMany(i => Orders(of.Where((_, j) => j != i).ToArray()).Select(rest => rest.Prepend(of[i]).ToArray()));
        }

        // One button for everything that is missing, however much of it is there and however deep.
        [Test]
        public void BuyingTheRest_UsesWhatIsThere_AtItsWholePrice()
        {
            var random = new System.Random(11);
            foreach (SiegeItem item in Finished)
                for (int round = 0; round < 12; round++)
                {
                    var items = new SiegeInventory();
                    int owned = 0;
                    Scatter(item, true);
                    int[] before = items.Held();
                    SiegeDeal deal = items.DealFor(item);
                    Assert.AreEqual((SiegeRefusal.None, item.Price - owned), (deal.Refusal, deal.Cost), item.Name);
                    Assert.AreEqual(deal.Cost, deal.Buys.Sum(b => b.Price));
                    CollectionAssert.AreEqual(before, items.Held(), "asking changed something");
                    items.Accept(deal);
                    CollectionAssert.AreEqual(new[] { item.Id }, items.Held().Where(id => id >= 0), item.Name);
                    Assert.IsTrue(items.Wears(item.Id));

                    void Scatter(SiegeItem of, bool top)
                    {
                        if (!top && random.Next(3) == 0)
                        {
                            Lay(of);
                            return;
                        }
                        if (!of.Built) return;
                        foreach (int part in of.Parts) Scatter(Item(part), false);
                        // A recipe with all its parts would have been built.
                        if (random.Next(2) == 0 && !of.Parts.All(p => items.Count(p) > 0)) Lay(of.Recipe);
                    }

                    void Lay(SiegeItem thing)
                    {
                        int free = Array.IndexOf(items.Held(), SiegeItemCatalog.None, SiegeInventory.Bag);
                        if (free < 0) return;
                        items.Put(free, thing.Id);
                        owned += thing.Price;
                    }
                }
        }

        [Test]
        public void WhatIsBuilt_TakesItsPartsPlace_AndMayCompleteTheNext()
        {
            var items = new SiegeInventory();
            void Has(int place, int id) => items.Put(place, id);
            SiegeDeal Buy(SiegeItem item)
            {
                SiegeDeal deal = items.DealFor(item);
                Assert.AreEqual(SiegeRefusal.None, deal.Refusal, item.Name);
                items.Accept(deal);
                return deal;
            }
            SiegeItem sabre = Item(SiegeItemCatalog.TemperedSabre), falchion = Item(SiegeItemCatalog.ThunderFalchion), blade = Item(SiegeItemCatalog.TempestBlade);

            // In its own place, though what is worn isn't its first part.
            Has(0, SiegeItemCatalog.HuntingDagger);
            Has(SiegeInventory.Bag + 2, SiegeItemCatalog.MilitiaSword);
            Assert.IsTrue(Buy(sabre.Recipe).Uses(0));
            Assert.AreSame(sabre, items.At(0));
            Assert.AreEqual(0, items.BagUsed);

            // Something else is worn there: into the bag, and that stays on.
            items.Set(null);
            Has(0, SiegeItemCatalog.AshwoodStaff);
            Has(SiegeInventory.Bag, SiegeItemCatalog.HuntingDagger);
            Has(SiegeInventory.Bag + 1, SiegeItemCatalog.MilitiaSword);
            Buy(sabre.Recipe);
            Assert.AreEqual(SiegeItemCatalog.AshwoodStaff, items.At(0).Id);
            Assert.AreSame(sabre, items.At(SiegeInventory.Bag));

            // One dagger completes three things at once, one after the other.
            items.Set(null);
            Has(SiegeInventory.Bag, sabre.Recipe.Id);
            Has(SiegeInventory.Bag + 1, falchion.Recipe.Id);
            Has(SiegeInventory.Bag + 2, blade.Recipe.Id);
            Has(0, SiegeItemCatalog.MilitiaSword);
            Has(7, SiegeItemCatalog.StormChime);
            Has(5, SiegeItemCatalog.CopperBand);
            SiegeDeal chain = Buy(Item(SiegeItemCatalog.HuntingDagger));
            Assert.AreSame(blade, chain.Makes.Last());
            Assert.AreEqual(Item(SiegeItemCatalog.HuntingDagger).Price, chain.Cost);
            CollectionAssert.AreEqual(new[] { blade.Id }, items.Held().Where(id => id >= 0));
            Assert.AreSame(blade, items.At(0));

            // Of two rings the one in the bag goes into a sword, and the worn one stays on.
            items.Set(null);
            Has(5, SiegeItemCatalog.CopperBand);
            Has(SiegeInventory.Bag, SiegeItemCatalog.CopperBand);
            Has(0, falchion.Id);
            Buy(blade.Recipe);
            Assert.AreEqual((SiegeItemCatalog.CopperBand, 0), (items.At(5).Id, items.BagUsed));

            // Two daggers make a pair, one doesn't.
            items.Set(null);
            Has(0, SiegeItemCatalog.HuntingDagger);
            Assert.IsEmpty(Buy(Item(SiegeItemCatalog.TwinDaggers).Recipe).Makes);
            Buy(Item(SiegeItemCatalog.HuntingDagger));
            CollectionAssert.AreEqual(new[] { SiegeItemCatalog.TwinDaggers }, items.Held().Where(id => id >= 0));
        }

        // --- Wearing ------------------------------------------------------------------------------------------------------

        [Test]
        public void MovingThings_KeepsToTheirPlaces()
        {
            var items = new SiegeInventory();
            int bag = SiegeInventory.Bag;
            items.Put(0, SiegeItemCatalog.MilitiaSword);
            items.Put(bag, SiegeItemCatalog.Worldsplitter);
            items.Put(bag + 1, SiegeItemCatalog.BoneKingsCrown);
            items.Put(bag + 2, SiegeItemCatalog.StormChime);
            items.Put(7, SiegeItemCatalog.StormChime);
            items.Put(bag + 3, Item(SiegeItemCatalog.LinedHelm).Recipe.Id);
            items.Put(9, SiegeItemCatalog.Skybreaker);
            Assert.AreEqual(SiegeRefusal.WrongPlace, items.CanMove(bag, 1), "a sword on the head");
            Assert.AreEqual(SiegeRefusal.WrongPlace, items.CanMove(bag + 3, 1), "a recipe on the head");
            Assert.AreEqual(SiegeRefusal.WornTwice, items.CanMove(bag + 2, 8), "the same trinket twice");
            Assert.AreEqual(SiegeRefusal.None, items.CanMove(bag + 2, 7), "in its own stead");
            Assert.AreEqual(SiegeRefusal.NothingThere, items.CanMove(bag + 5, 1));
            Assert.AreEqual(SiegeRefusal.Stays, items.CanMove(9, bag + 5));
            Assert.AreEqual(SiegeRefusal.Stays, items.CanMove(bag, 9));
            foreach ((int from, int to) in new[] { (-1, 0), (0, -1), (0, SiegeInventory.Size), (99, 0), (0, 0) }) Assert.AreEqual(SiegeRefusal.WrongPlace, items.CanMove(from, to));

            // Exchanged, not lost.
            Assert.AreEqual(0, items.Swap(bag));
            items.Move(bag, 0);
            Assert.AreEqual((SiegeItemCatalog.Worldsplitter, SiegeItemCatalog.MilitiaSword), (items.At(0).Id, items.At(bag).Id));
            Assert.AreEqual(SiegeRefusal.UniqueWorn, items.CanMove(bag + 1, 1));
            Assert.AreEqual(-1, items.Swap(bag + 1));
            Assert.AreEqual(bag + 4, items.Swap(0), "off, into the first free place");
            items.Move(0, bag + 4);
            Assert.AreEqual(1, items.Swap(bag + 1), "the other one may go on now");

            // Rings: plain ones twice, finished ones once; the cheaper one makes room.
            items.Set(null);
            items.Put(5, SiegeItemCatalog.GildedRing);
            items.Put(6, SiegeItemCatalog.CopperBand);
            items.Put(bag, SiegeItemCatalog.CopperBand);
            items.Put(bag + 1, SiegeItemCatalog.HawkeyeRing);
            Assert.AreEqual(SiegeRefusal.None, items.CanMove(bag, 5));
            Assert.AreEqual(6, items.Swap(bag + 1));
            items.Put(bag, SiegeItemCatalog.GildedRing);
            Assert.AreEqual((SiegeRefusal.WornTwice, SiegeRefusal.None), (items.CanMove(bag, 6), items.CanMove(bag, 5)));
            Assert.AreEqual(SiegeRefusal.None, items.CanMove(5, 6));

            // Nowhere to put it.
            for (int i = 0; i < SiegeInventory.BagSize; i++) items.Put(bag + i, SiegeItemCatalog.StoneRing);
            Assert.AreEqual(-1, items.Swap(5));
        }

        // --- What it is worth ------------------------------------------------------------------------------------------------

        // A set for the money of a whole run, against what the shop sold before (SiegeItemCatalog, "for scale"): the best 5,500 gold
        // bought there, by the same reckoning.
        [Test]
        public void AWholeRunsGold_BuysAboutAsMuchAsBefore()
        {
            foreach ((SiegeAttribute primary, float before) in new[] { (SiegeAttribute.Strength, 182f), (SiegeAttribute.Agility, 150f), (SiegeAttribute.Intelligence, 139f) })
            {
                (float worth, List<SiegeItem> set) = BestSet(primary, 5500);
                SiegeStats total = SiegeAttributes.Effects(set.Aggregate(default(SiegeStats), (sum, i) => sum + i.Stats), primary);
                Debug.Log($"[report] {primary}, 5500 gold: {worth:0} (was {before:0}): {string.Join(", ", set.Select(i => i.Name))}: {SiegeStatKind.Describe(total)}");
                // Intelligence had no armour of its own, so it may gain the most.
                Assert.That(worth, Is.InRange(before * 0.9f, before * 1.25f), primary.ToString());
            }
        }

        // What each number is worth to a hero of that kind, in rough percent of what they do.
        static float Worth(SiegeItem item, SiegeAttribute primary)
        {
            SiegeStats s = item.Stats;
            float lmb = s.AttackDamage * 100f, ability = s.AbilityDamage * 100f, speed = s.AttackSpeed * 100f, crit = s.CriticalChance * 100f,
                armour = s.Armour * 100f, cooldown = s.CooldownReduction * 100f, move = s.MoveSpeed * 100f;
            return primary == SiegeAttribute.Strength ? s.Strength * 0.9f + s.Agility * 1.5f + lmb + speed + crit * 0.45f + armour * 0.9f + cooldown * 0.15f + move * 0.2f
                : primary == SiegeAttribute.Agility ? s.Strength * 0.2f + s.Agility * 2.25f + lmb + speed + crit * 0.45f + armour * 0.6f + cooldown * 0.15f + move * 0.3f
                : s.Strength * 0.25f + s.Agility * 0.3f + s.Intelligence * 1.8f + lmb * 0.1f + ability + speed * 0.05f + crit * 0.03f + armour * 0.6f + cooldown * 1.1f + move * 0.2f;
        }

        // The best numbers there are for the gold, one unique item at most and trinkets left out.
        static (float worth, List<SiegeItem> set) BestSet(SiegeAttribute primary, int gold)
        {
            int size = gold / 10 + 1;
            var plain = Enumerable.Repeat((worth: 0f, set: new List<SiegeItem>()), size).ToArray();
            var unique = Enumerable.Repeat((worth: -1e9f, set: new List<SiegeItem>()), size).ToArray();
            foreach (SiegeItemSlot slot in Sold.Where(s => s != SiegeItemSlot.Trinket))
            {
                var nextPlain = plain.ToArray();
                var nextUnique = unique.ToArray();
                foreach (SiegeItem item in All.Where(i => i.Slot == slot))
                {
                    int cost = item.Price / 10;
                    float adds = Worth(item, primary);
                    for (int g = cost; g < size; g++)
                    {
                        if (item.Unique) Try(nextUnique, plain[g - cost]);
                        else
                        {
                            Try(nextPlain, plain[g - cost]);
                            Try(nextUnique, unique[g - cost]);
                        }

                        void Try((float worth, List<SiegeItem> set)[] into, (float worth, List<SiegeItem> set) from)
                        {
                            if (from.worth + adds > into[g].worth && !(item.Built && from.set.Contains(item))) into[g] = (from.worth + adds, from.set.Append(item).ToList());
                        }
                    }
                }
                plain = nextPlain;
                unique = nextUnique;
            }
            return plain[size - 1].worth > unique[size - 1].worth ? plain[size - 1] : unique[size - 1];
        }

        // What a hero has earned by each wave, and what that finishes.
        [Test]
        public void ARunsIncome_BuysTheFirstItemEarly_AndASetByTheEnd()
        {
            float Earned(int waves)
            {
                float gold = 0f;
                for (int wave = 1; wave <= waves; wave++)
                    foreach (SiegeSpawn s in SiegeTuning.Plan(wave, 1, 1f, new System.Random(wave))) gold += SiegeRewards.Gold(s.Kind, s.Elite, wave, 1);
                return gold;
            }
            float[] by = Enumerable.Range(0, 16).Select(Earned).ToArray();
            int First(int tier) => Array.FindIndex(by, g => g >= Finished.Where(i => i.Tier == tier).Average(i => i.Price));
            Debug.Log($"[report] gold by wave {string.Join(", ", by.Select((g, i) => $"{i}: {g:0}"))}; first of tier 1 in wave {First(1)}, 2 in {First(2)}, 3 in {First(3)}, unique in {First(4)}");
            Assert.That(First(1), Is.InRange(2, 4));
            Assert.That(First(2), Is.InRange(4, 7));
            Assert.That(First(3), Is.InRange(6, 10));
            Assert.That(First(4), Is.InRange(10, 15));

            // A unique item, one of tier 2 and something basic in the other places: a sensible set for every kind of hero.
            foreach (SiegeAttribute attribute in Attributes)
            {
                SiegeItem best = Finished.Where(i => i.Unique && i.Suits(attribute)).OrderBy(i => i.Price).First();
                SiegeItem second = Finished.Where(i => i.Tier == 2 && i.Slot != best.Slot && i.Suits(attribute)).OrderBy(i => i.Price).First();
                int basics = Sold.Distinct().Where(s => s != best.Slot && s != second.Slot && s != SiegeItemSlot.Trinket).Sum(s => Basics.Where(i => i.Slot == s && i.Suits(attribute)).Min(i => i.Price));
                Assert.LessOrEqual(best.Price + second.Price + basics, by[15], attribute.ToString());
            }
        }

        // --- The panel ----------------------------------------------------------------------------------------------------------

        // Nothing in the shop lies over anything else, at 16:9 and 4:3, with a boss's bar on the screen and without, whatever slot
        // and filter is open.
        [Test]
        public void ThePanel_HasRoomForEverySlot([Values(1920f, 1440f)] float w, [Values(112f, 172f)] float top)
        {
            Type type = typeof(NetGame).GetNestedType("ShopLayout", Any);
            float width = Mathf.Min(1180f, w - 640f);
            var panel = new Rect((w - width) * 0.5f, top, width, 832f - top);
            object layout = type.GetMethod("For", Any).Invoke(null, new object[] { panel });
            Rect Of(string name) => (Rect)type.GetField(name, Any).GetValue(layout);
            Rect[] parts = new[] { "Tabs", "Filter", "Advice", "Shelf", "Detail", "Foot" }.Select(Of).ToArray();
            Apart(parts, panel);
            foreach (Rect part in parts) Assert.IsTrue(part.width > 60f && part.height > 30f, part.ToString());
            foreach (SiegeItemSlot slot in Sold.Distinct())
                foreach (SiegeAttribute attribute in Attributes.Append(SiegeAttribute.None))
                {
                    List<SiegeItem> shelf = All.Where(i => i.Slot == slot && i.Suits(attribute)).OrderBy(i => i.Tier).ToList();
                    var cards = (Rect[])type.GetMethod("Cards", Any).Invoke(layout, new object[] { shelf, null });
                    Apart(cards, Of("Shelf"));
                    foreach (Rect card in cards) Assert.IsTrue(card.width >= 60f && card.height >= 50f, $"{slot} {attribute}: {card}");
                }

            void Apart(Rect[] rects, Rect inside)
            {
                for (int i = 0; i < rects.Length; i++)
                {
                    Assert.IsTrue(rects[i].xMin >= inside.xMin - 0.1f && rects[i].yMin >= inside.yMin - 0.1f && rects[i].xMax <= inside.xMax + 0.1f && rects[i].yMax <= inside.yMax + 0.1f, $"{rects[i]} sticks out of {inside}");
                    for (int j = 0; j < i; j++) Assert.IsFalse(rects[i].Overlaps(rects[j]), $"{rects[i]} lies over {rects[j]}");
                }
            }
        }
    }
}
