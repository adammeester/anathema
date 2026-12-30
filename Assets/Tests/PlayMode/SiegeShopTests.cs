using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Anathema.Abilities;
using Anathema.Combat;
using Anathema.Net;
using Anathema.Player;
using Anathema.Siege;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;
using M = Anathema.Siege.SiegeForgeTuning;
using T = Anathema.Siege.SiegeTrinketTuning;

namespace Anathema.Tests
{
    // Siege's equipment: what the shop sells, the rules of buying, forging and selling, what trinkets and forged items do, and
    // the stall itself. All but the catalog runs in a real solo run, which is a hosted session: the same path a purchase takes
    // online, minus the wire.
    public class SiegeShopTests
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;

        NetGame game;
        SiegeGame run;
        SiegeHero hero;
        Health me;
        int nextEnemy = 9000;

        // What a basic hit's roll for a critical one comes to. Never one, unless a test asks for it.
        static readonly FieldInfo LuckField = typeof(SiegeHero).GetField("luck", Any);
        static readonly object RealLuck = LuckField.GetValue(null);
        static void Luck(Func<float> roll) => LuckField.SetValue(null, roll);

        object Field(string name) => typeof(NetGame).GetField(name, Any).GetValue(game);
        void SetField(string name, object value) => typeof(NetGame).GetField(name, Any).SetValue(game, value);
        void Call(string name, params object[] args) => typeof(NetGame).GetMethod(name, Any).Invoke(game, args);
        string Phase => Field("phase").ToString();
        static void SetSiege(string property, object value) => typeof(SiegeGame).GetProperty(property, Any).SetValue(SiegeGame.Current, value);

        [SetUp]
        public void SetUp()
        {
            SiegeProfile.Prefix = SiegeDifficultyRuleTests.TestPrefix; // the player's own progress is never touched
            SiegeProfile.Clear();
            Luck(() => 1f);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            LuckField.SetValue(null, RealLuck);
            SiegeProfile.Clear();
            SiegeProfile.Prefix = SiegeProfile.RealPrefix;
            if (game == null) yield break;
            game.GetComponent<NetworkManager>().Shutdown();
            yield return null;
            yield return null;
            if (game != null) Object.Destroy(game.gameObject);
            game = null;
            Scene last = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("After siege shop " + Time.frameCount));
            yield return SceneManager.UnloadSceneAsync(last);
        }

        // A solo run held in its first countdown, the hero standing at the counter with this much gold.
        IEnumerator StartRun(int gold = 0, string champion = "OrkNob")
        {
            SceneManager.LoadScene(NetGame.MenuScene);
            yield return null;
            yield return null;
            game = NetGame.Instance;
            Call("StartSolo");
            Call("SetMyCharacter", Array.FindIndex(CharacterSelectView.Roster, c => c.prefabPath.EndsWith("_" + champion)));
            yield return null;
            Call("SetMyReady", true);
            for (float end = Time.realtimeSinceStartup + 20f; Phase != "Playing" && Time.realtimeSinceStartup < end;)
            {
                if (Phase == "Prep")
                {
                    SetField("countdownEnd", 0f);
                    if ((bool)Field("prepLocked")) SetField("prepGoTime", 0f);
                }
                yield return null;
            }
            Assert.AreEqual("Playing", Phase);
            run = SiegeGame.Current;
            SetSiege("StageEnds", float.MaxValue);
            me = NetPlayer.Local.Health;
            hero = SiegeHero.Of(me.gameObject);
            MoveTo(Counter);
            if (gold > 0) hero.Award(gold, 0);
        }

        Vector3 Counter => run.Shop.transform.position + run.Shop.transform.forward * 2.4f;
        // The corner of the room by the door, out of the server's reach too.
        Vector3 TooFar => new Vector3(SiegeMap.ShopRoom.xMax - 0.8f, 0f, SiegeMap.ShopRoom.yMin + 0.8f);

        void MoveTo(Vector3 at)
        {
            var controller = me.GetComponent<CharacterController>();
            controller.enabled = false;
            at.y = 0.1f;
            me.transform.position = at;
            controller.enabled = true;
            Physics.SyncTransforms();
        }

        static SiegeItem Item(string line, int tier = 1) => SiegeItemCatalog.All.Single(i => i.Line == line && i.Tier == tier);
        static SiegeItem Item(int id) => SiegeItemCatalog.Get(id);
        // What its numbers come to, without the LMB damage a hero with its attribute as the primary one gets besides.
        static SiegeStats Given(SiegeItem item) => SiegeAttributes.Effects(item.Stats, SiegeAttribute.None);
        void Buy(SiegeItem item) => game.SiegeSendBuy(item.Id);
        string Worn => string.Join(",", hero.Items.ToArray());

        void SetLevel(int level) => hero.Award(0, Enumerable.Range(1, level - 1).Sum(SiegeLevels.Cost) - hero.Xp);

        // Straight onto the hero, for tests that aren't about paying.
        void Wear(params int[] items)
        {
            hero.Items.Set(null);
            foreach (int id in items) hero.Items.Put(hero.Items.DealFor(Item(id)).Place, id);
            hero.Changed();
        }

        // --- The catalog --------------------------------------------------------------------------------------------------

        [Test]
        public void EveryItem_IsWellFormed_AndEverySlotHasAChoice()
        {
            var names = new HashSet<string>();
            for (int i = 0; i < SiegeItemCatalog.All.Count; i++)
            {
                SiegeItem item = SiegeItemCatalog.All[i];
                Assert.AreEqual(i, item.Id);
                Assert.IsTrue(names.Add(item.Name), "two items are called " + item.Name);
                CollectionAssert.Contains(SiegeInventory.Places, item.Slot);
                if (item.Artefact) Assert.AreEqual(0, item.Price, item.Name + " can't be bought"); // SiegeArtefactTests has the rest
                else Assert.Greater(item.Price, 0);
                Assert.IsNotEmpty(item.Description, item.Name);
                Assert.IsNotNull(Resources.Load<Texture2D>("SiegeItems/" + item.Line), "no picture of " + item.Name);
            }
            Assert.IsNull(SiegeItemCatalog.Get(SiegeItemCatalog.None));
            Assert.IsNull(SiegeItemCatalog.Get(SiegeItemCatalog.All.Count));
            foreach (SiegeItemSlot slot in Enum.GetValues(typeof(SiegeItemSlot)))
                Assert.GreaterOrEqual(SiegeItemCatalog.All.Where(i => i.Slot == slot).Select(i => i.Line).Distinct().Count(), 2, slot.ToString());
            Assert.IsNotNull(Resources.Load<Texture2D>("SiegeItems/forge"));
            foreach (string picture in new[] { "1", "2", "3", "trinket", "forged1", "forged2", "forged3", "forged4", "artefact", "empty" })
            {
                Assert.IsNotNull(Resources.Load<Texture2D>("SiegeItems/back_" + picture));
                Assert.IsNotNull(Resources.Load<Texture2D>("SiegeItems/frame_" + picture));
            }
        }

        [Test]
        public void EveryLine_RisesInPriceAndInEveryStat_WithItsTier()
        {
            foreach (IGrouping<string, SiegeItem> line in SiegeItemCatalog.All.Where(i => i.Slot != SiegeItemSlot.Trinket && !i.Forged && !i.Artefact).GroupBy(i => i.Line))
            {
                SiegeItem[] tiers = line.OrderBy(i => i.Tier).ToArray();
                CollectionAssert.AreEqual(new[] { 1, 2, 3 }, tiers.Select(i => i.Tier), line.Key);
                for (int i = 1; i < tiers.Length; i++)
                {
                    Assert.AreEqual(tiers[i - 1].Id + 1, tiers[i].Id, line.Key);
                    Assert.Greater(tiers[i].Price, tiers[i - 1].Price, line.Key);
                    foreach (SiegeStatKind kind in SiegeStatKind.All)
                        if (kind.Of(tiers[0].Stats) > 0f) Assert.Greater(kind.Of(tiers[i].Stats), kind.Of(tiers[i - 1].Stats), line.Key + " " + kind.Name);
                        else Assert.AreEqual(0f, kind.Of(tiers[i].Stats), line.Key + " " + kind.Name);
                }
            }
            foreach (SiegeItem trinket in SiegeItemCatalog.All.Where(i => i.Slot == SiegeItemSlot.Trinket))
                foreach (SiegeStatKind kind in SiegeStatKind.All) Assert.AreEqual(0f, kind.Of(trinket.Stats), trinket.Name);
        }

        // Forging is never a step back: what is made gives its parts' numbers and more, does what they did and better, and costs
        // what they cost plus the work. Each tier is made of the one before, and nothing the shop sells is a dead end.
        [Test]
        public void EveryRecipe_IsMoreThanItsParts_AndEveryTierLeadsToTheNext()
        {
            SiegeItem[] forged = SiegeItemCatalog.All.Where(i => i.Forged).ToArray();
            CollectionAssert.AreEqual(new[] { 7, 10, 11, 6 }, Enumerable.Range(1, SiegeItemCatalog.UniqueTier).Select(tier => forged.Count(i => i.Tier == tier)));
            foreach (SiegeItem item in forged)
            {
                SiegeItem[] parts = item.Parts.Select(SiegeItemCatalog.Get).ToArray();
                Assert.AreEqual(2, parts.Length, item.Name);
                Assert.AreNotEqual(parts[0].Line, parts[1].Line, item.Name);
                Assert.AreEqual(item.Slot, parts[0].Slot, item.Name + " isn't made from something in its own place");
                Assert.Greater(item.Forging, 0);
                Assert.AreEqual(parts.Sum(p => p.Price) + item.Forging, item.Price, item.Name);
                Assert.AreEqual(item.Tier == 1, item.Effect == "", item.Name + ": tier 1 is numbers only, and nothing else is");
                StringAssert.EndsWith(item.Effect, item.Description);
                Assert.AreEqual(item.Tier == SiegeItemCatalog.UniqueTier, item.Unique);
                foreach (SiegeItem part in parts)
                {
                    if (part.Forged) Assert.Less(part.Tier, item.Tier, item.Name);
                    CollectionAssert.Contains(part.Into, item);
                    Assert.IsTrue(item.Includes(part) && !part.Includes(item));
                }
                // From the second tier on the first part is a forged item, except where two places meet for the first time.
                if (item.Tier == 2 || item.Unique) Assert.IsTrue(parts[0].Forged || item.Slot == SiegeItemSlot.Trinket, item.Name);

                // Two parts for one place were never worn together: there the better of each number is what has to be beaten.
                bool together = parts[0].Slot != parts[1].Slot, more = item.Slot == SiegeItemSlot.Trinket;
                foreach (SiegeStatKind kind in SiegeStatKind.All)
                {
                    float of = kind.Of(item.Stats), from = together ? parts.Sum(p => kind.Of(p.Stats)) : parts.Max(p => kind.Of(p.Stats));
                    Assert.GreaterOrEqual(of, from - 0.0001f, item.Name + " " + kind.Name);
                    more |= of > from + 0.0001f;
                }
                Assert.IsTrue(more, item.Name);
            }

            foreach (SiegeItem item in SiegeItemCatalog.All.Where(i => !i.Forged && !i.Artefact))
                Assert.IsTrue(item.Into.Count > 0 || SiegeItemCatalog.All.Any(i => i.Line == item.Line && i.Tier == item.Tier + 1), item.Name + " leads nowhere");
            foreach (SiegeItem item in forged.Where(i => i.Tier < 3)) Assert.IsNotEmpty(item.Into, item.Name);
            foreach (SiegeItem item in SiegeItemCatalog.All)
                foreach (SiegeItem into in item.Into) Assert.IsTrue(into.Has(item.Line) && into.Price > item.Price, $"{item.Name} into {into.Name}");
            foreach (SiegeItemSlot slot in Enum.GetValues(typeof(SiegeItemSlot)))
                Assert.AreEqual(slot != SiegeItemSlot.Artefact, forged.Any(i => i.Slot == slot), slot.ToString());

            // Every card in the shop has a key.
            int keys = ((KeyCode[])typeof(NetGame).GetField("WareKeys", Any).GetValue(null)).Length;
            Assert.AreEqual(keys, ((string)typeof(NetGame).GetField("WareKeyNames", Any).GetValue(null)).Length);
            foreach (IGrouping<int, SiegeItem> tier in forged.GroupBy(i => i.Tier)) Assert.GreaterOrEqual(keys, tier.Count());
            foreach (IGrouping<SiegeItemSlot, SiegeItem> tab in SiegeItemCatalog.All.Where(i => !i.Forged && !i.Artefact).GroupBy(i => i.Slot)) Assert.GreaterOrEqual(keys, tab.Count());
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
                foreach (SiegeItem item in SiegeItemCatalog.All.Where(i => i.Forged && ladder.Any(e => i.Id != e.Item && i.Includes(Item(e.Item)))))
                    CollectionAssert.Contains(ladder.Select(e => e.Item), item.Id, $"{item.Name} lost one of the {field.Name}");
            }
            Assert.AreEqual(9, ladders);
            Assert.Greater(steps, 20);
        }

        // What a hero can add up to stays inside the caps, and a full set of the best costs more than a run pays.
        [Test]
        public void TheBestSets_StayWithinTheirMeans()
        {
            // What the shop can fill, and the best prize of each duel.
            SiegeItemSlot[] sold = SiegeInventory.Places.Where(slot => slot != SiegeItemSlot.Artefact).ToArray();
            float Won(SiegeEventKind duel, Func<SiegeStats, float> stat) => SiegeArtefacts.Prizes(duel).Max(id => stat(Given(Item(id))));
            float Most(Func<SiegeStats, float> stat) => sold.Sum(slot => SiegeItemCatalog.All.Where(i => i.Slot == slot).Max(i => stat(Given(i))))
                + Won(SiegeEventKind.Duel, stat) + Won(SiegeEventKind.Mirror, stat);
            Assert.LessOrEqual(Most(s => s.Armour), SiegeHero.MaxArmour + 0.0001f);
            Assert.LessOrEqual(Most(s => s.CooldownReduction), SiegeHero.MaxCooldownReduction + 0.0001f);
            Assert.Less(Most(s => s.CriticalChance), 0.75f, "a critical hit should stay a matter of luck");
            // The fastest set one hero can wear, on the hero whose own Agility is highest when the last wave comes.
            float Fastest(SiegeItemSlot slot) => SiegeItemCatalog.All.Where(i => i.Slot == slot && !i.Unique).Max(i => Given(i).AttackSpeed);
            float fastest = sold.Sum(Fastest) + SiegeItemCatalog.All.Where(i => i.Unique).Max(i => Given(i).AttackSpeed - Fastest(i.Slot))
                + Won(SiegeEventKind.Duel, s => s.AttackSpeed) + Won(SiegeEventKind.Mirror, s => s.AttackSpeed);
            Assert.LessOrEqual(fastest + SiegeLevels.Stats(15, SiegeAttribute.Agility).AttackSpeed, SiegeHero.MaxAttackSpeed, "Agility would be wasted within the fifteen waves");
            int cheapestFull = sold.Sum(slot => SiegeItemCatalog.All.Where(i => i.Slot == slot && (i.Tier >= 3 || slot == SiegeItemSlot.Trinket)).Min(i => i.Price));
            Assert.Greater(cheapestFull, 5500);
            // Each tier of recipes asks for more than the one before, and there is time to make each.
            int Cheapest(int tier) => SiegeItemCatalog.All.Where(i => i.Forged && i.Tier == tier).Min(i => i.Price);
            int Dearest(int tier) => SiegeItemCatalog.All.Where(i => i.Forged && i.Tier == tier).Max(i => i.Price);
            for (int tier = 2; tier <= SiegeItemCatalog.UniqueTier; tier++) Assert.Greater(Cheapest(tier), Dearest(tier - 1), "tier " + tier);
            Debug.Log($"[report] recipes {string.Join(", ", Enumerable.Range(1, 4).Select(tier => $"{Cheapest(tier)}-{Dearest(tier)}"))}; full tier 3 set from {cheapestFull} gold; most armour {Most(s => s.Armour):P0}, cooldown {Most(s => s.CooldownReduction):P0}, LMB {Most(s => s.AttackDamage):P0}, ability {Most(s => s.AbilityDamage):P0}, attack speed {Most(s => s.AttackSpeed):P0}, critical {Most(s => s.CriticalChance):P0}, health {Most(s => s.Health)}");
        }

        // --- Where an item goes and what it costs ---------------------------------------------------------------------------

        [Test]
        public void Deals_UpgradeFirst_ThenFillAFreePlace_ThenReplaceTheCheapest()
        {
            var items = new SiegeInventory();
            SiegeItem band = Item("ring_blade"), band2 = Item("ring_blade", 2), sage2 = Item("ring_sage", 2), stone = Item("ring_stone");
            SiegeDeal deal = items.DealFor(band);
            Assert.AreEqual((SiegeRefusal.None, 5, band.Price), (deal.Refusal, deal.Place, deal.Cost));
            items.Put(deal.Place, band.Id);

            deal = items.DealFor(band);
            Assert.AreEqual((SiegeRefusal.None, 6, band.Price), (deal.Refusal, deal.Place, deal.Cost), "a second ring of a kind fits");

            deal = items.DealFor(band2);
            Assert.IsTrue(deal.Upgrade);
            Assert.AreEqual((5, band2.Price - band.Price), (deal.Place, deal.Cost), "the free place came before the upgrade");
            items.Put(5, band2.Id);

            Assert.AreEqual(6, items.DealFor(sage2).Place);
            items.Put(6, sage2.Id);
            Assert.AreEqual(SiegeRefusal.None, items.DealFor(band2).Refusal, "a second one may take the other ring's place");
            deal = items.DealFor(stone);
            Assert.AreEqual((5, band2.SellValue, stone.Price - band2.SellValue), (deal.Place, deal.Back, deal.Cost), "equally dear: the first goes");
            items.Put(6, Item("ring_sage").Id);
            Assert.AreEqual(6, items.DealFor(stone).Place, "the cheaper one goes");

            items.Put(6, band2.Id);
            Assert.AreEqual(SiegeRefusal.AlreadyWorn, items.DealFor(band2).Refusal);
            Assert.AreEqual(SiegeRefusal.BetterWorn, items.DealFor(band).Refusal);

            SiegeItem coin = Item(SiegeItemCatalog.LuckyCoin);
            items.Put(7, coin.Id);
            Assert.AreEqual(SiegeRefusal.AlreadyWorn, items.DealFor(coin).Refusal, "two of the same trinket");
            Assert.AreEqual(SiegeRefusal.NotSold, items.DealFor(null).Refusal);
        }

        [Test]
        public void Forging_UsesUpWhatIsWornOfTheRecipe_HoweverDeep()
        {
            var items = new SiegeInventory();
            SiegeItem sword = Item("sword"), band = Item("ring_blade"), band3 = Item("ring_blade", 3), chime = Item(SiegeItemCatalog.StormChime);
            SiegeItem sabre = Item(SiegeItemCatalog.TemperedSabre), falchion = Item(SiegeItemCatalog.ThunderFalchion), blade = Item(SiegeItemCatalog.TempestBlade);
            SiegeItem step = Item(SiegeItemCatalog.ThunderstepAnklet), anklet = Item(SiegeItemCatalog.SwiftAnklet), staff2 = Item("staff", 2);

            SiegeDeal deal = items.DealFor(blade);
            Assert.AreEqual((SiegeRefusal.None, 0, blade.Price, false), (deal.Refusal, deal.Place, deal.Cost, deal.Upgrade), "outright, at its full price");

            // Two tier 1 items become one, in the first one's place.
            items.Put(0, sword.Id);
            items.Put(5, band.Id);
            deal = items.DealFor(sabre);
            Assert.AreEqual((0, sabre.Forging, true), (deal.Place, deal.Cost, deal.Upgrade));
            Assert.IsTrue(deal.Uses(0) && deal.Uses(5) && !deal.Uses(6));
            Assert.AreEqual(sword.Stats.AttackDamage + band.Stats.AttackDamage, items.Loses(deal).AttackDamage, 0.0001f);

            // The same two count for a recipe three steps on. Its other part takes the ring first: what is worn is used once.
            items.Put(8, chime.Id);
            deal = items.DealFor(falchion);
            Assert.AreEqual((0, falchion.Price - sword.Price - band.Price - chime.Price, true), (deal.Place, deal.Cost, deal.Upgrade));
            deal = items.DealFor(blade);
            Assert.AreEqual((0, blade.Price - sword.Price - band.Price - chime.Price, true), (deal.Place, deal.Cost, deal.Upgrade));
            Assert.AreEqual(sword.Price + band.Price + chime.Price, deal.Credit);
            items.Put(6, band3.Id);
            Assert.AreEqual(blade.Price - sword.Price - band.Price - chime.Price - band3.Price, items.DealFor(blade).Cost);

            // Something else in its place is traded in for half, as anywhere; the rest still counts in full.
            items.Set(null);
            items.Put(0, staff2.Id);
            items.Put(8, chime.Id);
            deal = items.DealFor(blade);
            Assert.AreEqual((0, blade.Price - chime.Price - staff2.SellValue, false, chime.Price), (deal.Place, deal.Cost, deal.Upgrade, deal.Credit));
            Assert.AreSame(staff2, deal.Replaces);

            // Two trinkets become one.
            items.Put(7, anklet.Id);
            deal = items.DealFor(step);
            Assert.AreEqual((7, step.Forging, true), (deal.Place, deal.Cost, deal.Upgrade));
            Assert.IsTrue(deal.Uses(7) && deal.Uses(8));

            // Worn, it can't be bought again, and neither can what went into it at any depth.
            items.Set(null);
            items.Put(0, blade.Id);
            Assert.AreEqual(SiegeRefusal.AlreadyWorn, items.DealFor(blade).Refusal);
            foreach (SiegeItem part in new[] { sword, sabre, falchion, chime })
                Assert.AreEqual((SiegeRefusal.Included, 0), (items.DealFor(part).Refusal, items.DealFor(part).Place), part.Name);
            Assert.AreEqual(SiegeRefusal.None, items.DealFor(step).Refusal, "another recipe with the chime does more than that");
            Assert.AreSame(blade, items.DealFor(staff2).Replaces);

            // Rings: a second of its parts may be worn beside it, but never takes its place.
            SiegeItem paths = Item(SiegeItemCatalog.RingOfTwoPaths);
            items.Put(5, paths.Id);
            Assert.AreEqual((SiegeRefusal.None, 6), (items.DealFor(band).Refusal, items.DealFor(band).Place));
            items.Put(6, Item("ring_stone", 3).Id);
            Assert.AreEqual(6, items.DealFor(band).Place);
            Assert.AreEqual(SiegeRefusal.AlreadyWorn, items.DealFor(paths).Refusal);
            items.Put(6, band3.Id);
            Assert.AreEqual((SiegeRefusal.AlreadyWorn, 5), (items.DealFor(paths).Refusal, items.DealFor(paths).Place), "a part on the other hand doesn't make a second");
        }

        // Somebody who bought a line's higher tiers before looking at the recipes hasn't wasted anything.
        [Test]
        public void HigherTiers_CountInFull_ExceptTowardsSomethingCheaper()
        {
            var items = new SiegeInventory();
            SiegeItem sword3 = Item("sword", 3), sabre = Item(SiegeItemCatalog.TemperedSabre), blade = Item(SiegeItemCatalog.TempestBlade);
            items.Put(0, sword3.Id);
            SiegeDeal deal = items.DealFor(blade);
            Assert.AreEqual((0, blade.Price - sword3.Price, true), (deal.Place, deal.Cost, deal.Upgrade));

            deal = items.DealFor(sabre);
            Assert.AreEqual((0, sabre.Price - sword3.SellValue, false), (deal.Place, deal.Cost, deal.Upgrade), "that is a step down: a trade-in");
            Assert.AreSame(sword3, deal.Replaces);

            // Better things worn elsewhere stay where they are.
            items.Set(null);
            items.Put(5, Item("ring_blade", 3).Id);
            deal = items.DealFor(sabre);
            Assert.AreEqual((sabre.Price, false), (deal.Cost, deal.Uses(5)));

            // What is worn can't be worth more than what is made of it, whatever the recipe.
            foreach (SiegeItem item in SiegeItemCatalog.All.Where(i => i.Forged))
                foreach (SiegeItem worn in SiegeItemCatalog.All.Where(i => !i.Artefact))
                {
                    items.Set(null);
                    items.Put(items.DealFor(worn).Place, worn.Id);
                    deal = items.DealFor(item);
                    if (deal.Refusal != SiegeRefusal.None) continue;
                    Assert.GreaterOrEqual(deal.Cost, item.Price - worn.Price, $"{worn.Name} towards {item.Name}");
                    if (worn.Into.Contains(item)) Assert.AreEqual(item.Price - worn.Price, deal.Cost, $"{worn.Name} goes into {item.Name}, but doesn't count in full");
                }
        }

        [Test]
        public void OneUniqueItem_IsAllAHeroWears()
        {
            var items = new SiegeInventory();
            SiegeItem crown = Item(SiegeItemCatalog.BoneKingsCrown), splitter = Item(SiegeItemCatalog.Worldsplitter);
            items.Put(1, crown.Id);
            Assert.AreEqual((SiegeRefusal.UniqueWorn, 1), (items.DealFor(splitter).Refusal, items.DealFor(splitter).Place));
            Assert.AreEqual(SiegeRefusal.AlreadyWorn, items.DealFor(crown).Refusal);
            Assert.AreEqual(SiegeRefusal.Included, items.DealFor(Item(SiegeItemCatalog.CrownOfBone)).Refusal);
            Assert.AreEqual(SiegeRefusal.None, items.DealFor(Item(SiegeItemCatalog.TempestBlade)).Refusal, "tier 3 isn't unique");
            Assert.AreSame(crown, items.DealFor(Item("hood", 2)).Replaces);
            items.Put(1, SiegeItemCatalog.None);
            Assert.AreEqual(SiegeRefusal.None, items.DealFor(splitter).Refusal);
        }

        // --- Buying and selling -----------------------------------------------------------------------------------------------

        [UnityTest, Timeout(120000)]
        public IEnumerator Buying_Upgrading_Replacing_AndSelling()
        {
            yield return StartRun(2000);
            float health = me.Max;
            SiegeItem plate = Item("plate"), plate3 = Item("plate", 3), leather = Item("leather");

            Buy(plate);
            Assert.AreEqual(2000 - plate.Price, hero.Gold);
            Assert.AreSame(plate, hero.Items.At(2));
            Assert.AreEqual(health + Given(plate).Health, me.Max, 0.01f);
            Assert.AreEqual(plate.Stats.Armour, hero.Stats.Armour, 0.0001f);

            Buy(plate3); // skipping a tier: still only the difference
            Assert.AreEqual(2000 - plate3.Price, hero.Gold);
            Assert.AreEqual(health + Given(plate3).Health, me.Max, 0.01f);

            Buy(plate); // never back down its own line
            Assert.AreSame(plate3, hero.Items.At(2));
            Assert.AreEqual(2000 - plate3.Price, hero.Gold);

            Buy(leather); // worth less than half of what comes off: gold comes back
            Assert.AreSame(leather, hero.Items.At(2));
            Assert.AreEqual(2000 - plate3.Price + plate3.SellValue - leather.Price, hero.Gold);
            Assert.AreEqual(1f + leather.Stats.MoveSpeed, hero.MoveSpeedMultiplier, 0.0001f);

            int before = hero.Gold;
            game.SiegeSendSell(2);
            Assert.IsNull(hero.Items.At(2));
            Assert.AreEqual(before + leather.SellValue, hero.Gold);
            Assert.AreEqual(health, me.Max, 0.01f);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Forging_ClimbsEveryTier_ForTheSameGoldAsBuyingOutright()
        {
            yield return StartRun(4000);
            SetSiege("Wave", 11);
            SiegeItem unique = Item(SiegeItemCatalog.CometfallWraps), star = Item(SiegeItemCatalog.StarweaversWraps), grips = Item(SiegeItemCatalog.CordedGrips);
            Buy(Item("gloves"));
            Buy(grips);
            Assert.AreSame(grips, hero.Items.At(3));
            Assert.AreEqual(4000 - grips.Price, hero.Gold);
            Buy(Item("pendant", 2)); // a lower tier of the part
            Buy(star);
            Assert.AreEqual(4000 - star.Price, hero.Gold, "the parts and the rest come to the full price, however it is paid");
            Assert.AreSame(star, hero.Items.At(3));
            Assert.IsNull(hero.Items.At(4), "the pendant is still worn");
            Assert.AreEqual(star.Stats.CooldownReduction, hero.Stats.CooldownReduction, 0.0001f);
            Buy(Item("amulet", 3));
            Buy(unique);
            Assert.AreSame(unique, hero.Items.At(3));
            Assert.IsNull(hero.Items.At(4));
            Assert.AreEqual(4000 - unique.Price, hero.Gold);
            Assert.AreEqual(Given(unique).AbilityDamage, hero.Stats.AbilityDamage, 0.0001f);

            hero.Award(5000, 0);
            Buy(Item("pendant", 2)); // the place it left is free for a necklace, this one included
            Assert.AreSame(Item("pendant", 2), hero.Items.At(4));
            int before = hero.Gold;
            Buy(unique);
            Buy(star);
            Buy(grips);
            Buy(Item(SiegeItemCatalog.Sunheart));
            Assert.AreEqual(before, hero.Gold, "bought again, or a part of it over it, or a second unique item");
            SiegeItem blade = Item(SiegeItemCatalog.TempestBlade);
            Buy(blade);
            Assert.AreSame(blade, hero.Items.At(0));
            Assert.AreEqual(before - blade.Price, hero.Gold);
            game.SiegeSendSell(0);
            Assert.AreEqual(before - blade.Price + blade.SellValue, hero.Gold);

            hero.TrySpend(hero.Gold);
            string worn = Worn;
            Buy(Item(SiegeItemCatalog.PhoenixHeart));
            Assert.AreEqual((worn, 0), (Worn, hero.Gold), "too poor");
        }

        // The last tier waits for the second boss, on the server as well as on the card.
        [UnityTest, Timeout(120000)]
        public IEnumerator UniqueItems_WaitForTheSecondBoss()
        {
            yield return StartRun(9000);
            SiegeItem unique = Item(SiegeItemCatalog.SanctuaryPlate);
            void Locked(int wave, SiegeStage stage, bool locked)
            {
                SetSiege("Wave", wave);
                SetSiege("Stage", stage);
                Assert.AreEqual(locked ? SiegeRefusal.Locked : SiegeRefusal.None, run.Shop.Check(hero, unique.Id, out SiegeDeal deal), $"{stage} {wave}");
                Assert.AreEqual((SiegeRefusal.None, unique.Price), (deal.Refusal, deal.Cost), "what it would cost is still told");
                SetSiege("Stage", SiegeStage.Warmup);
            }
            Locked(1, SiegeStage.Warmup, true);
            Locked(6, SiegeStage.Warmup, true);
            Locked(10, SiegeStage.Wave, true);
            Buy(unique);
            Assert.IsNull(hero.Items.At(2), "sold before its boss fell");
            Assert.AreEqual(9000, hero.Gold);
            Assert.AreEqual(SiegeRefusal.None, run.Shop.Check(hero, SiegeItemCatalog.ShrinewardensPlate, out _), "the tier before isn't locked");
            Locked(10, SiegeStage.Boons, false);
            Locked(SiegeTuning.WaveCount, SiegeStage.GoOn, false);
            Locked(11, SiegeStage.Warmup, false);
            Buy(unique);
            Assert.AreSame(unique, hero.Items.At(2));
            Assert.AreEqual(9000 - unique.Price, hero.Gold);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator TheServer_RefusesWhatIsNotAllowed()
        {
            yield return StartRun(200);
            string worn = Worn;
            void Unchanged(string why)
            {
                Assert.AreEqual(200, hero.Gold, why);
                Assert.AreEqual(worn, Worn, why);
            }

            Buy(Item("sword", 2));
            Unchanged("too poor");
            game.SiegeSendBuy(-1);
            game.SiegeSendBuy(9999);
            game.SiegeSendSell(-1);
            game.SiegeSendSell(99);
            game.SiegeSendSell(0);
            Unchanged("no such item, no such place, nothing there");
            Assert.AreEqual(SiegeRefusal.TooPoor, run.Shop.Check(hero, Item("sword", 2).Id, out _));
            Assert.AreEqual(SiegeRefusal.NotSold, run.Shop.Check(hero, 9999, out _));

            MoveTo(TooFar);
            Assert.AreEqual(SiegeRefusal.TooFar, run.Shop.Check(hero, Item("sword").Id, out _));
            Buy(Item("sword"));
            Unchanged("too far");

            MoveTo(Counter);
            Buy(Item("sword"));
            Assert.AreEqual(50, hero.Gold);
            MoveTo(TooFar);
            game.SiegeSendSell(0);
            Assert.AreEqual(50, hero.Gold, "sold from afar");

            MoveTo(Counter);
            me.Invulnerable = false;
            me.TakeDamage(99999f, null, true);
            Assert.IsTrue(me.IsDead);
            Assert.AreEqual(SiegeRefusal.Dead, run.Shop.Check(hero, Item("ring_blade").Id, out _));
            game.SiegeSendSell(0);
            Buy(Item("sword"));
            Assert.AreEqual(50, hero.Gold, "traded while down");
            Assert.AreSame(Item("sword"), hero.Items.At(0));
        }

        // Whatever is bought and sold in whatever order, gold and what the worn items would fetch never add up to more.
        [UnityTest, Timeout(120000)]
        public IEnumerator Trading_NeverMakesGold()
        {
            yield return StartRun(5000);
            var random = new System.Random(7);
            SetSiege("Wave", 11); // unique items included
            int Worth() => hero.Gold + Enumerable.Range(0, SiegeInventory.Places.Length).Sum(i => hero.Items.At(i)?.SellValue ?? 0);
            int worth = Worth(), trades = 0;
            for (int i = 0; i < 4000; i++)
            {
                string before = Worn;
                if (i % 40 == 0) game.SiegeSendSell(Enumerable.Range(0, SiegeInventory.Places.Length).FirstOrDefault(p => hero.Items.At(p)?.Unique ?? false));
                if (random.Next(4) == 0) game.SiegeSendSell(random.Next(SiegeInventory.Places.Length));
                else game.SiegeSendBuy(random.Next(SiegeItemCatalog.All.Count));
                if (Worn != before) trades++;
                Assert.GreaterOrEqual(hero.Gold, 0);
                Assert.LessOrEqual(Worth(), worth, "trade " + i);
                worth = Worth();
                for (int place = 0; place < SiegeInventory.Places.Length; place++)
                    if (hero.Items.At(place) != null) Assert.AreEqual(SiegeInventory.Places[place], hero.Items.At(place).Slot);
                if (worth < 600)
                {
                    hero.Award(5000, 0);
                    worth = Worth();
                }
            }
            Assert.Greater(trades, 500);
        }

        // --- Trinkets -----------------------------------------------------------------------------------------------------------

        // Stands where it is put and does nothing.
        SiegeEnemy Enemy(Vector3 offset, float health = 500f)
        {
            SiegeEnemy enemy = SiegeEnemy.Create(++nextEnemy, SiegeEnemyKind.Swarmer, false, me.transform.position + offset, health, true);
            enemy.enabled = false;
            return enemy;
        }

        float Shield => (float)typeof(Barrier).GetField("remaining", Any).GetValue(me.GetComponent<Barrier>());
        static float Lost(SiegeEnemy enemy) => enemy.Health.Max - enemy.Health.Current;

        // As if the ability on `slot` had just taken effect, aimed straight ahead (+Z).
        void Use(string slot)
        {
            var aim = me.GetComponent<MouseAim>();
            aim.enabled = false;
            typeof(MouseAim).GetProperty("AimPoint").SetValue(aim, me.transform.position + Vector3.forward * 4f);
            Ability ability = me.GetComponents<Ability>().First(a => SiegeBoons.SlotOf(a) == slot);
            ((Action<Ability, bool>)typeof(Ability).GetField("Used", Any).GetValue(null)).Invoke(ability, false);
        }

        static IEnumerator Wait(float seconds)
        {
            for (float end = Time.time + seconds; Time.time < end;) yield return null;
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Trinkets_ThatAnswerAttacks()
        {
            yield return StartRun();
            MoveTo(new Vector3(0f, 0f, -9f));
            Wear(SiegeItemCatalog.StormChime);
            var crowd = Enumerable.Range(0, 5).Select(i => Enemy(Vector3.forward * (2f + i))).ToList();
            SiegeEnemy far = Enemy(Vector3.back * 12f);
            for (int i = 0; i < T.ChimeEvery - 1; i++) Use("LMB");
            Assert.AreEqual(0f, crowd.Sum(Lost), 0.001f, "too early");
            Use("LMB");
            Assert.AreEqual(T.ChimeDamage * T.ChimeTargets, crowd.Sum(Lost), 0.01f);
            Assert.AreEqual(T.ChimeTargets, crowd.Count(e => Lost(e) > 0f));
            Assert.AreEqual(0f, Lost(far));

            // One prepared hit, basic only, and none while it rests.
            Wear(SiegeItemCatalog.FencersToken);
            SiegeEnemy target = Enemy(Vector3.right * 2f);
            void Slash() => target.Health.Strike(Hit.Direct(10f).AsBasic(), me.gameObject);
            Slash();
            yield return null;
            yield return null;
            Assert.AreEqual(10f, Lost(target), 0.01f, "without an ability first");
            Use("Q");
            target.Health.Strike(Hit.Direct(10f), me.gameObject);
            yield return null;
            yield return null;
            Assert.AreEqual(20f, Lost(target), 0.01f, "an ability's own hit used it up");
            Slash();
            yield return null;
            yield return null;
            Assert.AreEqual(30f + T.TokenDamage, Lost(target), 0.01f);
            Use("E");
            Slash();
            yield return null;
            yield return null;
            Assert.AreEqual(40f + T.TokenDamage, Lost(target), 0.01f, "within the gap");
            yield return Wait(T.TokenGap + 0.1f);
            Use("E");
            yield return Wait(T.TokenSeconds + 0.1f);
            Slash();
            yield return null;
            yield return null;
            Assert.AreEqual(50f + T.TokenDamage, Lost(target), 0.01f, "it should have lapsed");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Trinkets_ThatAnswerAbilities()
        {
            yield return StartRun();
            Wear(SiegeItemCatalog.SandGlass, SiegeItemCatalog.SwiftAnklet);
            Ability[] abilities = me.GetComponents<Ability>().Where(a => new[] { "RMB", "Q", "E", "R", "SPACE" }.Contains(SiegeBoons.SlotOf(a))).ToArray();
            FieldInfo next = typeof(Ability).GetField("nextUseTime", Any);
            Use("Q");
            Use("Q"); // the same moment: a recast isn't a second use
            for (int i = 0; i < T.GlassEvery - 2; i++)
            {
                yield return Wait(T.GlassUseGap + 0.05f);
                Use("E");
            }
            foreach (Ability a in abilities) next.SetValue(a, Time.time + 10f);
            yield return null;
            Assert.Greater(abilities.Min(a => a.CooldownRemaining), 9.5f, "too early");
            Assert.AreEqual(1f, me.GetComponent<SiegeTrinkets>().MoveSpeedMultiplier);
            yield return Wait(T.GlassUseGap + 0.05f);
            foreach (Ability a in abilities) next.SetValue(a, Time.time + 10f);
            Use("SPACE");
            yield return null;
            yield return null;
            foreach (Ability a in abilities) Assert.AreEqual(10f - T.GlassSeconds, a.CooldownRemaining, 0.2f, a.GetType().Name);

            Assert.AreEqual(1f + T.AnkletBonus, me.GetComponent<SiegeTrinkets>().MoveSpeedMultiplier, 0.001f);
            Assert.AreEqual(1f + T.AnkletBonus, MovementSim.Gather(me.gameObject, 1f, 0f).Speed, 0.001f, "the movement step doesn't see it");
            yield return Wait(T.AnkletSeconds + 0.1f);
            Assert.AreEqual(1f, me.GetComponent<SiegeTrinkets>().MoveSpeedMultiplier);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Trinkets_ThatAnswerKillsAndGold()
        {
            yield return StartRun();
            Wear(SiegeItemCatalog.BoneCharm, SiegeItemCatalog.LuckyCoin);
            var boons = me.GetComponent<SiegeBoons>();
            boons.Killed(me.transform.position);
            Assert.AreEqual(T.CharmBarrier, Shield, 0.01f);
            for (int i = 0; i < 20; i++) boons.Killed(me.transform.position);
            Assert.AreEqual(T.CharmCap, Shield, 0.01f);

            hero.Award(100, 1);
            Assert.AreEqual(112, hero.Gold);
            hero.Award(100, 0); // a refund, not a kill
            Assert.AreEqual(212, hero.Gold);
            for (int i = 0; i < 25; i++) hero.Award(4, 1); // 0.48 of a coin each time
            Assert.AreEqual(212 + 100 + 12, hero.Gold);
        }

        void CutTo(float share) => me.TakeDamage(me.Current - me.Max * share, null, true);

        [UnityTest, Timeout(120000)]
        public IEnumerator Trinkets_ThatRestore()
        {
            yield return StartRun(champion: "Psyker"); // the Ork Nob takes part of every hit later
            Wear(SiegeItemCatalog.EmberFeather);
            me.Invulnerable = false;
            CutTo(0.5f);
            yield return null;
            yield return null;
            Assert.AreEqual(0.5f, me.Normalized, 0.01f, "above the line");
            CutTo(0.28f);
            yield return null;
            yield return null;
            Assert.AreEqual(0.28f + T.FeatherHeal, me.Normalized, 0.01f);
            // Taking it off and putting it back doesn't make it ready.
            Wear();
            Wear(SiegeItemCatalog.EmberFeather);
            CutTo(0.2f);
            yield return null;
            yield return null;
            Assert.AreEqual(0.2f, me.Normalized, 0.01f, "twice within its rest");

            // The candle heals only healable health near the shrine, and mends the shrine only during a wave.
            Wear(SiegeItemCatalog.KeepersCandle);
            me.ResetHealth();
            me.TakeDamage(40f, null, true);
            float hurt = me.Current;
            Assert.Greater(me.Recoverable, 10f);
            run.Shrine.Set(run.Shrine.Max * 0.5f);
            float shrine = run.Shrine.Current;
            MoveTo(new Vector3(0f, 0f, -15f));
            yield return Wait(T.CandleGap + 0.2f);
            Assert.AreEqual(hurt, me.Current, 0.01f, "out of its reach");
            MoveTo(new Vector3(0f, 0f, -4f));
            yield return Wait(0.2f);
            Assert.AreEqual(hurt + T.CandleHeal, me.Current, 0.05f);
            Assert.AreEqual(shrine, run.Shrine.Current, 0.01f, "between waves");
            SetSiege("StageEnds", 0f); // the wave begins; its enemies are still far off
            yield return Wait(T.CandleGap + 0.3f);
            Assert.AreEqual(SiegeStage.Wave, run.Stage);
            Assert.GreaterOrEqual(run.Shrine.Current, shrine + T.CandleMend - 0.01f);
        }

        // --- Attributes -------------------------------------------------------------------------------------------------------------

        [Test]
        public void EveryAttribute_IsOnItemsFromTheFirstTierToTheLast_AndSaysWhatItGives()
        {
            foreach (SiegeStatKind kind in SiegeStatKind.All.Where(k => k.Attribute >= 0))
            {
                Assert.IsTrue(SiegeItemCatalog.All.Any(i => i.Tier == 1 && !i.Forged && kind.Of(i.Stats) > 0f), kind.Name);
                Assert.IsTrue(SiegeItemCatalog.All.Any(i => i.Unique && kind.Of(i.Stats) > 0f), kind.Name);
                foreach (SiegeItem item in SiegeItemCatalog.All)
                {
                    Assert.AreEqual(Mathf.Round(kind.Of(item.Stats)), kind.Of(item.Stats), item.Name + ": points are whole");
                    Assert.AreEqual(0f, kind.Of(Given(item)), item.Name + ": points left over would count twice");
                }
            }
            Assert.AreEqual(SiegeAttributes.Count, SiegeStatKind.All.Count - SiegeStatKind.Bonuses.Count);
            Assert.AreEqual("+7 Agility (+10.5% attack speed), +4% LMB critical chance (x1.5 damage).", Item("gloves", 2).Description);
            Assert.AreEqual("+16 Strength (+64 maximum health), +6% attack speed.", Item("helm", 3).Description);
            Assert.AreEqual("+16 strength, +6% attack speed", SiegeStatKind.Describe(Item("helm", 3).Stats, true));
        }

        // Points from equipment count from the first wave on, cost no ability points, and go with the item.
        [UnityTest, Timeout(120000)]
        public IEnumerator AttributesOfItems_AddToTheHerosOwn()
        {
            yield return StartRun();
            const int strength = (int)SiegeAttribute.Strength, agility = (int)SiegeAttribute.Agility, intelligence = (int)SiegeAttribute.Intelligence;
            float health = me.Max;
            int points = hero.Points;
            for (int i = 0; i < SiegeAttributes.Count; i++) Assert.AreEqual(0, hero.PointsOf(i));

            Wear(Item("helm", 3).Id, Item("gloves", 2).Id, Item("staff", 2).Id);
            Assert.AreEqual((16, 7, 11), (hero.PointsOf(strength), hero.PointsOf(agility), hero.PointsOf(intelligence)));
            Assert.AreEqual(health + 64f, me.Max, 0.01f);
            Assert.AreEqual(1f + 0.06f + 0.105f, hero.AttackSpeedMultiplier, 0.0001f, "Agility beside the helmet's own attack speed");
            Assert.AreEqual(1.165f, SiegeHero.HealingScale(me.gameObject), 0.0001f);
            Assert.AreEqual(0.04f, hero.Stats.CriticalChance, 0.0001f);
            Assert.AreEqual(points, hero.Points);
            for (int i = 0; i < SiegeAttributes.Count; i++)
            {
                Assert.AreEqual(0, hero.RankOf(SiegeAttributes.SlotOf(i)));
                Assert.IsFalse(hero.CanLearn(SiegeAttributes.SlotOf(i)), "ranks still wait for the abilities");
            }

            SetLevel(5);
            Assert.AreEqual((8 + 16, 4 + 7, 4 + 11), (hero.PointsOf(strength), hero.PointsOf(agility), hero.PointsOf(intelligence)));
            Assert.AreEqual((16, 7, 11), (hero.ItemPoints(strength), hero.ItemPoints(agility), hero.ItemPoints(intelligence)));

            float levels = SiegeLevels.Stats(5, hero.Primary).Health;
            Wear();
            Assert.AreEqual((8, 4, 4), (hero.PointsOf(strength), hero.PointsOf(agility), hero.PointsOf(intelligence)));
            Assert.AreEqual(health + levels, me.Max, 0.01f);
        }

        // --- Critical hits ------------------------------------------------------------------------------------------------------------

        [Test]
        public void CriticalChance_ComesFromEquipmentAlone()
        {
            foreach (SiegeAttribute primary in new[] { SiegeAttribute.Strength, SiegeAttribute.Agility, SiegeAttribute.Intelligence })
            {
                Assert.AreEqual(0f, SiegeLevels.Stats(SiegeLevels.MaxLevel, primary).CriticalChance, primary.ToString());
                for (int i = 0; i < SiegeAttributes.Count; i++) Assert.AreEqual(0f, SiegeAttributes.Worth(i, 100, primary).CriticalChance);
            }
            foreach (SiegeItemSlot slot in new[] { SiegeItemSlot.Ring, SiegeItemSlot.Gloves })
                Assert.IsTrue(SiegeItemCatalog.All.Any(i => i.Slot == slot && i.Tier == 1 && !i.Forged && i.Stats.CriticalChance > 0f), "none to begin with among the " + slot);
            StringAssert.Contains("+3% LMB critical chance (x1.5 damage)", Item("ring_blade").Description);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator CriticalHits_AreForLmbAlone_AndRolledForEachEnemy()
        {
            yield return StartRun();
            MoveTo(new Vector3(0f, 0f, -9f));
            SiegeEnemy a = Enemy(Vector3.left * 3f), b = Enemy(Vector3.right * 6f);
            int rolls = 0;
            float roll = 0f;
            Luck(() => { rolls++; return roll; });
            float Dealt(SiegeEnemy e, Hit hit)
            {
                e.Health.ResetHealth();
                e.Health.Strike(hit, me.gameObject);
                return Lost(e);
            }
            int Stars() => SiegeFx.PlayingOf(SiegeFxKind.Critical);

            // Without such equipment nothing is rolled, however lucky.
            Assert.AreEqual(0f, hero.Stats.CriticalChance);
            Assert.AreEqual(10f, Dealt(a, Hit.Direct(10f).AsBasic()), 0.001f);
            Assert.AreEqual((0, 0), (rolls, Stars()));

            // It adds up over everything worn, and multiplies with the rest.
            Wear(Item("ring_blade", 3).Id, Item("ring_blade").Id, Item("gloves", 2).Id);
            SiegeStats stats = hero.Stats;
            Assert.AreEqual(Item("ring_blade", 3).Stats.CriticalChance + Item("ring_blade").Stats.CriticalChance + Item("gloves", 2).Stats.CriticalChance, stats.CriticalChance, 0.0001f);
            float plain = 10f * (1f + stats.AttackDamage);
            roll = stats.CriticalChance + 0.001f;
            Assert.AreEqual(plain, Dealt(a, Hit.Direct(10f).AsBasic()), 0.001f, "just missed");
            Assert.AreEqual((1, 0), (rolls, Stars()));
            roll = stats.CriticalChance - 0.001f;
            Assert.AreEqual(plain * SiegeHero.CriticalDamage, Dealt(a, Hit.Direct(10f).AsBasic()), 0.001f);
            Assert.AreEqual((2, 1), (rolls, Stars()));
            Dealt(b, Hit.Direct(10f).AsBasic().AsAoe());
            Assert.AreEqual((3, 2), (rolls, Stars()), "every enemy a swing strikes has a roll of its own");

            // Abilities, damage over time and what others deal are never critical.
            Assert.AreEqual(10f * (1f + stats.AbilityDamage), Dealt(a, Hit.Direct(10f)), 0.001f);
            Dealt(a, Hit.Direct(10f).AsBasic().AsDot());
            a.Health.TakeDamage(10f, me.gameObject, dot: true);
            a.Health.TakeDamage(10f, null);
            Assert.AreEqual((3, 2), (rolls, Stars()));

            // Nor is what a trinket adds to a critical hit.
            Wear(SiegeItemCatalog.RiposteGauntlets);
            stats = hero.Stats;
            roll = 0f;
            a.Health.ResetHealth();
            Use("Q");
            a.Health.Strike(Hit.Direct(10f).AsBasic(), me.gameObject);
            yield return null;
            yield return null;
            Assert.AreEqual(10f * (1f + stats.AttackDamage) * SiegeHero.CriticalDamage + M.Of(M.Ripostes, SiegeItemCatalog.RiposteGauntlets).Damage * (1f + stats.AbilityDamage), Lost(a), 0.01f);
            Assert.AreEqual(4, rolls);

            yield return Wait(0.5f);
            Assert.AreEqual(0, Stars(), "the effect should be gone");

            // The real thing comes up as often as it says.
            LuckField.SetValue(null, RealLuck);
            Wear(SiegeItemCatalog.Worldsplitter, Item("ring_blade", 3).Id);
            plain = 10f * (1f + hero.Stats.AttackDamage);
            const int hits = 2000;
            int critical = Enumerable.Range(0, hits).Count(_ => Dealt(a, Hit.Direct(10f).AsBasic()) > plain * 1.1f);
            Debug.Log($"[report] {critical} of {hits} critical, at a chance of {hero.Stats.CriticalChance:P0}");
            Assert.AreEqual(hero.Stats.CriticalChance, critical / (float)hits, 0.05f);
        }

        // --- Forged items ------------------------------------------------------------------------------------------------------------

        [UnityTest, Timeout(120000)]
        public IEnumerator ForgedItems_ThatAnswerAttacks()
        {
            yield return StartRun();
            MoveTo(new Vector3(0f, 0f, -9f));
            var crowd = Enumerable.Range(0, 12).Select(i => Enemy(Vector3.forward * (2f + i % 6) + Vector3.right * (i / 6))).ToList();
            float Struck()
            {
                float lost = crowd.Sum(Lost);
                foreach (SiegeEnemy e in crowd) e.Health.ResetHealth();
                return lost;
            }

            // The lightning, at every tier it comes in.
            foreach (int id in new[] { SiegeItemCatalog.ThunderFalchion, SiegeItemCatalog.TempestBlade, SiegeItemCatalog.Worldsplitter })
            {
                StormEffect storm = M.Of(M.Storms, id);
                Wear();
                Wear(id);
                while (me.GetComponent<SiegeTrinkets>().Readout(id) != $"0/{storm.Every}") Use("LMB"); // uses are counted on through a change of weapon
                Struck();
                for (int i = 0; i < storm.Every - 1; i++) Use("LMB");
                Assert.AreEqual(0f, Struck(), 0.001f, Item(id).Name + ": too early");
                Use("LMB");
                Assert.AreEqual(storm.Damage * storm.Targets, Struck(), 0.01f, Item(id).Name);
            }
            Use("SPACE");
            StormEffect split = M.Of(M.Storms, SiegeItemCatalog.Worldsplitter), step = M.Of(M.Storms, SiegeItemCatalog.ThunderstepAnklet), tempest = M.Of(M.Storms, SiegeItemCatalog.TempestBlade);
            Assert.AreEqual(split.Damage * split.Targets, Struck(), 0.01f, "Space calls it as well");
            Assert.AreEqual(1f + M.Of(M.Swifts, SiegeItemCatalog.Worldsplitter).Bonus, me.GetComponent<SiegeTrinkets>().MoveSpeedMultiplier, 0.001f);

            // Two items with the chime's effect: the stronger one counts, once.
            Wear(SiegeItemCatalog.TempestBlade, SiegeItemCatalog.ThunderstepAnklet);
            while (me.GetComponent<SiegeTrinkets>().Readout(SiegeItemCatalog.TempestBlade) != $"0/{tempest.Every}") Use("LMB");
            Struck();
            for (int i = 0; i < tempest.Every; i++) Use("LMB");
            Assert.AreEqual(tempest.Damage * tempest.Targets, Struck(), 0.01f);
            Assert.AreEqual("", me.GetComponent<SiegeTrinkets>().Readout(SiegeItemCatalog.ThunderstepAnklet));
            Use("SPACE");
            Assert.AreEqual(step.Damage * step.Targets, Struck(), 0.01f, "Space calls the anklet's");

            RiposteEffect riposte = M.Of(M.Ripostes, SiegeItemCatalog.RiposteGauntlets), duel = M.Of(M.Ripostes, SiegeItemCatalog.DuellingGauntlets);
            Wear(SiegeItemCatalog.RiposteGauntlets);
            SiegeEnemy target = Enemy(Vector3.left * 9f), beside = Enemy(Vector3.left * 10.5f), away = Enemy(Vector3.left * 16f);
            void Slash() => target.Health.Strike(Hit.Direct(10f).AsBasic(), me.gameObject);
            Use("Q");
            Slash();
            yield return null;
            yield return null;
            // The gauntlets raise both: the hit is an LMB hit, what they add is ability damage.
            SiegeStats raised = Given(Item(SiegeItemCatalog.RiposteGauntlets));
            Assert.AreEqual(10f * (1f + raised.AttackDamage) + riposte.Damage * (1f + raised.AbilityDamage), Lost(target), 0.01f);
            Assert.AreEqual(riposte.Splash * (1f + raised.AbilityDamage), Lost(beside), 0.01f);
            Assert.AreEqual(0f, Lost(away));

            // A tier earlier it strikes only whoever was hit.
            yield return Wait(T.TokenGap + 0.1f);
            Wear(SiegeItemCatalog.DuellingGauntlets);
            target.Health.ResetHealth();
            beside.Health.ResetHealth();
            Use("Q");
            Slash();
            yield return null;
            yield return null;
            Assert.AreEqual(10f + duel.Damage * (1f + Given(Item(SiegeItemCatalog.DuellingGauntlets)).AbilityDamage), Lost(target), 0.01f);
            Assert.AreEqual(0f, Lost(beside));

            // Abilities raise LMB, and only for a while.
            Wear(SiegeItemCatalog.RingOfTwoPaths);
            float bonus = Item(SiegeItemCatalog.RingOfTwoPaths).Stats.AttackDamage;
            target.Health.ResetHealth();
            Slash();
            Assert.AreEqual(10f * (1f + bonus), Lost(target), 0.01f, "without an ability first");
            Use("RMB");
            target.Health.ResetHealth();
            Slash();
            Assert.AreEqual(10f * (1f + bonus + M.PathsBonus), Lost(target), 0.01f);
            yield return Wait(M.PathsSeconds + 0.1f);
            target.Health.ResetHealth();
            Slash();
            Assert.AreEqual(10f * (1f + bonus), Lost(target), 0.01f, "it should have lapsed");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator ForgedItems_ThatAnswerAbilities()
        {
            yield return StartRun();
            MoveTo(new Vector3(0f, 0f, -9f));
            Wear(SiegeItemCatalog.StaffOfHours);
            Ability[] abilities = me.GetComponents<Ability>().Where(a => new[] { "RMB", "Q", "E", "R", "SPACE" }.Contains(SiegeBoons.SlotOf(a))).ToArray();
            FieldInfo next = typeof(Ability).GetField("nextUseTime", Any);
            HasteEffect hours = M.Of(M.Hastes, SiegeItemCatalog.StaffOfHours);
            for (int i = 0; i < hours.Every - 1; i++)
            {
                Use("Q");
                yield return Wait(T.GlassUseGap + 0.05f);
            }
            foreach (Ability a in abilities) next.SetValue(a, Time.time + 10f);
            yield return null;
            Assert.Greater(abilities.Min(a => a.CooldownRemaining), 9.5f, "too early");
            Use("E");
            yield return null;
            yield return null;
            foreach (Ability a in abilities) Assert.AreEqual(10f - hours.Seconds, a.CooldownRemaining, 0.2f, a.GetType().Name);

            // The unique one's F makes the rest ready, and leaves F itself alone.
            Ability ultimate = me.GetComponents<Ability>().First(a => SiegeBoons.SlotOf(a) == "F");
            next.SetValue(ultimate, Time.time + 10f);
            Use("F");
            yield return null;
            yield return null;
            Assert.Greater(abilities.Min(a => a.CooldownRemaining), 5f, "the staff before it can't do that");
            Wear(SiegeItemCatalog.EndlessHour);
            Use("F");
            yield return null;
            yield return null;
            foreach (Ability a in abilities) Assert.AreEqual(0f, a.CooldownRemaining, 0.001f, a.GetType().Name);
            Assert.Greater(ultimate.CooldownRemaining, 9f);
            next.SetValue(ultimate, 0f);

            // The star waits for somebody to fall on, then rests.
            Wear(SiegeItemCatalog.StarweaversWraps);
            float star = M.Of(M.Stars, SiegeItemCatalog.StarweaversWraps).Damage * (1f + Given(Item(SiegeItemCatalog.StarweaversWraps)).AbilityDamage);
            Use("Q");
            SiegeEnemy near = Enemy(Vector3.forward * 4f), beside = Enemy(Vector3.forward * 6f), away = Enemy(Vector3.forward * 12f);
            Use("E");
            Assert.AreEqual(star, Lost(near), 0.01f);
            Assert.AreEqual(star, Lost(beside), 0.01f);
            Assert.AreEqual(0f, Lost(away));
            Use("R");
            Assert.AreEqual(star, Lost(near), 0.01f, "within the gap");
            yield return Wait(M.StarGap + 0.1f);
            Use("RMB");
            Assert.AreEqual(star, Lost(near), 0.01f, "RMB doesn't call it");
            Use("R");
            Assert.AreEqual(star * 2f, Lost(near), 0.01f);

            // Three stars, but nobody is struck by two of them.
            yield return Wait(M.StarGap + 0.1f);
            Wear(SiegeItemCatalog.CometfallWraps);
            foreach (SiegeEnemy e in new[] { near, beside, away }) e.Health.ResetHealth();
            SiegeEnemy third = Enemy(Vector3.forward * 4f + Vector3.right * 5f), fourth = Enemy(Vector3.forward * 4f + Vector3.left * 6.5f);
            Use("Q");
            star = M.Of(M.Stars, SiegeItemCatalog.CometfallWraps).Damage * (1f + Given(Item(SiegeItemCatalog.CometfallWraps)).AbilityDamage);
            foreach (SiegeEnemy e in new[] { near, beside, third }) Assert.AreEqual(star, Lost(e), 0.01f);
            Assert.AreEqual(0f, Lost(fourth), "a fourth star");
            Assert.AreEqual(0f, Lost(away));

            SwiftEffect wind = M.Of(M.Swifts, SiegeItemCatalog.WindrunnersLeathers);
            Wear(SiegeItemCatalog.WindrunnersLeathers);
            float armour = Item(SiegeItemCatalog.WindrunnersLeathers).Stats.Armour;
            Assert.AreEqual(1f - armour, hero.TakenScale(null), 0.001f);
            Use("SPACE");
            Assert.AreEqual(1f - armour - wind.Guard, hero.TakenScale(null), 0.001f);
            Assert.AreEqual(1f + wind.Bonus, me.GetComponent<SiegeTrinkets>().MoveSpeedMultiplier, 0.001f);
            yield return Wait(wind.Seconds + 0.1f);
            Assert.AreEqual(1f - armour, hero.TakenScale(null), 0.001f);
            Assert.AreEqual(1f, me.GetComponent<SiegeTrinkets>().MoveSpeedMultiplier);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator ForgedItems_ThatAnswerKillsAndGold()
        {
            yield return StartRun(champion: "Psyker");
            me.Invulnerable = false;
            BonesEffect crown = M.Of(M.Bones, SiegeItemCatalog.CrownOfBone), king = M.Of(M.Bones, SiegeItemCatalog.BoneKingsCrown);
            Wear(SiegeItemCatalog.CrownOfBone);
            me.TakeDamage(30f, null, true);
            float hurt = me.Current;
            var boons = me.GetComponent<SiegeBoons>();
            boons.Killed(me.transform.position);
            Assert.AreEqual(crown.Barrier, Shield, 0.01f);
            Assert.AreEqual(hurt + crown.Heal, me.Current, 0.05f);
            for (float up = crown.Barrier; up < T.CharmCap; up += crown.Barrier) boons.Killed(me.transform.position);
            Assert.AreEqual(T.CharmCap, Shield, 0.01f);

            // The unique one counts kills towards a wave of its own.
            Wear(SiegeItemCatalog.BoneKingsCrown);
            SiegeEnemy near = Enemy(Vector3.forward * 4f), away = Enemy(Vector3.forward * (M.BoneRadius + 3f));
            for (int i = 0; i < M.BoneKills - 1; i++) boons.Killed(me.transform.position);
            yield return null;
            yield return null;
            Assert.AreEqual(0f, Lost(near), "too early");
            Assert.AreEqual($"{M.BoneKills - 1}/{M.BoneKills}", me.GetComponent<SiegeTrinkets>().Readout(SiegeItemCatalog.BoneKingsCrown));
            boons.Killed(me.transform.position);
            yield return null;
            yield return null;
            Assert.AreEqual(M.BoneDamage, Lost(near), 0.01f);
            Assert.AreEqual(0f, Lost(away));
            Assert.Greater(king.Barrier, crown.Barrier);

            int gold = hero.Gold;
            Wear(SiegeItemCatalog.GildedRing);
            hero.Award(100, 1);
            Assert.AreEqual(gold + 115, hero.Gold);
            hero.TrySpend(hero.Gold);

            Wear(SiegeItemCatalog.MisersSignet);
            float armour = Item(SiegeItemCatalog.MisersSignet).Stats.Armour;
            Assert.AreEqual(1f - armour, hero.TakenScale(null), 0.001f);
            hero.Award(250, 1);
            Assert.AreEqual(300, hero.Gold);
            Assert.AreEqual(1f - armour - 3f * M.SignetStep, hero.TakenScale(null), 0.001f);
            hero.Award(5000, 0);
            Assert.AreEqual(5300, hero.Gold, "a refund, not a kill");
            Assert.AreEqual(1f - armour - M.SignetMost, hero.TakenScale(null), 0.001f);

            // However much comes together, the cap on damage reduction holds.
            Wear(SiegeItemCatalog.MisersSignet, SiegeItemCatalog.WindrunnersLeathers, Item("ring_stone", 3).Id);
            Use("SPACE");
            Assert.GreaterOrEqual(hero.TakenScale(null), 1f - SiegeHero.MaxArmour - 0.001f);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator ForgedItems_ThatRestore()
        {
            yield return StartRun(champion: "Psyker");
            me.Invulnerable = false;
            MoveTo(new Vector3(0f, 0f, -15f));
            Wear(SiegeItemCatalog.PhoenixHeart);
            SiegeEnemy near = Enemy(Vector3.forward * 3f), away = Enemy(Vector3.forward * 9f);
            CutTo(0.28f);
            yield return null;
            yield return null;
            RebirthEffect heart = M.Of(M.Rebirths, SiegeItemCatalog.PhoenixHeart), sun = M.Of(M.Rebirths, SiegeItemCatalog.Sunheart);
            Assert.AreEqual(0.28f + heart.Heal, me.Normalized, 0.01f);
            Assert.AreEqual(heart.Damage * (1f + Given(Item(SiegeItemCatalog.PhoenixHeart)).AbilityDamage), Lost(near), 0.01f);
            Assert.AreEqual(0f, Lost(away));

            FieldInfo rest = typeof(SiegeTrinkets).GetField("featherReadyAt", Any);
            rest.SetValue(me.GetComponent<SiegeTrinkets>(), 0f);
            Wear(SiegeItemCatalog.Sunheart);
            me.ResetHealth();
            near.Health.ResetHealth();
            CutTo(0.2f);
            yield return null;
            yield return null;
            Assert.AreEqual(0.2f + sun.Heal, me.Normalized, 0.01f);
            Assert.AreEqual(sun.Damage * (1f + Given(Item(SiegeItemCatalog.Sunheart)).AbilityDamage), Lost(near), 0.01f);
            Assert.AreEqual(sun.Gap, (float)rest.GetValue(me.GetComponent<SiegeTrinkets>()) - Time.time, 0.5f);

            Wear(SiegeItemCatalog.VigilHood);
            me.ResetHealth();
            me.TakeDamage(40f, null, true);
            float hurt = me.Current, healed = hurt + M.HoodHeal * (1f + Given(Item(SiegeItemCatalog.VigilHood)).AbilityDamage);
            Use("Q");
            Assert.AreEqual(healed, me.Current, 0.05f);
            Use("E");
            Assert.AreEqual(healed, me.Current, 0.05f, "within the gap");

            // Further from the shrine than a candle reaches.
            VigilEffect warden = M.Of(M.Vigils, SiegeItemCatalog.ShrinewardensPlate), sanctuary = M.Of(M.Vigils, SiegeItemCatalog.SanctuaryPlate);
            Wear(SiegeItemCatalog.ShrinewardensPlate);
            me.ResetHealth();
            MoveTo(new Vector3(0f, 0f, -(M.Of(M.Vigils, SiegeItemCatalog.VotiveMail).Radius + warden.Radius) * 0.5f));
            run.Shrine.Set(run.Shrine.Max * 0.5f);
            float shrine = run.Shrine.Current;
            SetSiege("StageEnds", 0f); // the wave begins; its enemies are still far off
            yield return Wait(T.CandleGap + 0.1f);
            Assert.AreEqual(SiegeStage.Wave, run.Stage);
            me.TakeDamage(60f, null, true);
            hurt = me.Current;
            float mended = run.Shrine.Current;
            Assert.GreaterOrEqual(mended, shrine + warden.Mend - 0.01f);
            yield return Wait(T.CandleGap + 0.1f);
            Assert.AreEqual(hurt + warden.Heal, me.Current, 0.05f);
            Assert.AreEqual(mended + warden.Mend, run.Shrine.Current, 0.01f);

            // The unique one reaches further, and keeps part of every blow off the shrine for as long as its wearer stands by it.
            float Blow()
            {
                float before = run.Shrine.Current;
                run.DamageShrine(20f, false);
                return before - run.Shrine.Current;
            }
            float full = Blow();
            Assert.Greater(full, 0f);
            Wear(SiegeItemCatalog.SanctuaryPlate);
            MoveTo(new Vector3(0f, 0f, -(warden.Radius + sanctuary.Radius) * 0.5f));
            Assert.AreEqual(full * (1f - M.SanctuaryGuard), Blow(), 0.01f);
            MoveTo(new Vector3(0f, 0f, -(sanctuary.Radius + 2f)));
            Assert.AreEqual(full, Blow(), 0.01f, "from too far away");
            MoveTo(new Vector3(0f, 0f, -(warden.Radius + sanctuary.Radius) * 0.5f));
            me.TakeDamage(99999f, null, true);
            Assert.IsTrue(me.IsDead);
            Assert.AreEqual(full, Blow(), 0.01f, "by somebody who is down");
        }

        // --- The stall ------------------------------------------------------------------------------------------------------------

        [UnityTest, Timeout(240000)]
        public IEnumerator TheCounter_KeepsCustomersOnTheirSide_AndTrapsNobody()
        {
            yield return StartRun();
            Assert.IsNull(run.Shop.GetComponentInChildren<Health>(), "the merchant can be attacked");
            Assert.IsNull(run.Shop.GetComponentInChildren<Collider>(), "something in the shop's own objects is solid");
            me.GetComponent<PlayerMovement>().enabled = false;
            var controller = me.GetComponent<CharacterController>();
            float counter = SiegeMap.ShopRoom.yMax;
            for (float x = SiegeMap.ShopRoom.xMin + 0.8f; x < SiegeMap.ShopRoom.xMax - 0.5f; x += 1.4f)
                foreach (float slant in new[] { -40f, 0f, 40f })
                {
                    if (slant > 0f && x > SiegeMap.ShopRoom.xMax - 4f) continue; // that way lies the door
                    Vector3 way = Quaternion.Euler(0f, slant, 0f) * Vector3.forward;
                    MoveTo(new Vector3(x, 0f, counter - 3f));
                    Walk(way, 1.5f);
                    Vector3 pressed = me.transform.position;
                    Assert.Less(pressed.y, 0.6f, "climbed the counter at " + x);
                    Assert.Less(pressed.z, counter, "went behind the counter at " + x);
                    Walk(-way, 0.7f);
                    Assert.Greater(Vector3.Distance(pressed, me.transform.position), 2f, "couldn't walk away again from " + pressed);
                }

            void Walk(Vector3 way, float seconds)
            {
                float fall = 0f;
                for (float t = 0f; t < seconds; t += MovementSim.Dt)
                    MovementSim.Step(controller, ref fall, new Vector2(way.x, way.z), new MoveContext { CanSteer = true, Speed = 6f, Gravity = -20f });
            }
        }

        // The merchant's bones move when he sells something, and he looks at whoever is there.
        [UnityTest]
        public IEnumerator TheMerchant_WatchesHisCustomer_AndTossesACoinForASale()
        {
            yield return StartRun(1000);
            var stall = run.Shop.GetComponent<SiegeStall>();
            Assert.IsNotNull(stall);
            Transform Bone(string name) => Array.Find(stall.GetComponentsInChildren<Transform>(), t => t.name == name && t.parent.name != stall.name);
            Transform head = Bone("Head"), coin = Array.Find(stall.GetComponentsInChildren<Transform>(), t => t.name == "Coin" && t.parent.name == "Hand_R");
            Assert.IsNotNull(head);
            Assert.IsNotNull(coin);

            void Stand(float x) => MoveTo(new Vector3(SiegeMap.Shop.x + x, 0f, SiegeMap.ShopRoom.yMax - 1f));
            IEnumerator Settle()
            {
                for (float until = Time.time + 1.2f; Time.time < until;) yield return null;
            }
            Stand(-3f);
            yield return Settle();
            Quaternion left = head.rotation;
            Stand(3f);
            yield return Settle();
            Assert.Greater(Quaternion.Angle(left, head.rotation), 45f, "his head doesn't follow a customer");

            float rest = coin.position.y, top = rest;
            Buy(Item("sword"));
            for (float until = Time.time + 1.2f; Time.time < until;)
            {
                yield return null;
                top = Mathf.Max(top, coin.position.y);
            }
            Assert.Greater(top - rest, 0.5f, "he didn't notice the sale");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator ThePanel_Closes_WhenTheHeroLeavesFallsOrHasToChoose()
        {
            yield return StartRun(500);
            Type panel = typeof(NetGame).GetNestedType("SiegePanel", Any);
            bool Open() => (bool)typeof(NetGame).GetProperty("SiegePanelOpen", Any).GetValue(null);
            void Toggle(string which) => Call("ToggleSiegePanel", Enum.Parse(panel, which));

            Assert.IsFalse(Open());
            Toggle("Shop");
            yield return null;
            yield return null;
            Assert.IsTrue(Open());
            Assert.IsTrue(NetGame.WantsCursor);
            Assert.IsTrue(NetGame.BlocksInput);

            // Bought from the panel: the first press on something that replaces another item only asks.
            Call("OpenShopTab", (int)SiegeItemSlot.Weapon);
            Call("AskToBuy", 0);
            yield return null;
            Assert.AreSame(Item("sword"), hero.Items.At(0));
            Call("AskToBuy", 3);
            yield return null;
            Assert.AreSame(Item("sword"), hero.Items.At(0));
            Call("AskToBuy", 3);
            yield return null;
            Assert.AreSame(Item("staff"), hero.Items.At(0));

            // A recipe is shown first. What it would trade in is asked about, its own parts aren't.
            hero.Award(5000, 0);
            Call("OpenForge", 1);
            const int sabre = 0, bound = 1;
            Call("AskToBuy", bound);
            yield return null;
            Assert.AreSame(Item("staff"), hero.Items.At(0), "forged at the first press");
            Call("AskToBuy", bound);
            yield return null;
            Assert.AreSame(Item(SiegeItemCatalog.BoundStaff), hero.Items.At(0));
            Call("AskToBuy", sabre);
            Call("AskToBuy", sabre);
            yield return null;
            Assert.AreSame(Item(SiegeItemCatalog.BoundStaff), hero.Items.At(0), "traded in without asking");
            Call("AskToBuy", sabre);
            yield return null;
            Assert.AreSame(Item(SiegeItemCatalog.TemperedSabre), hero.Items.At(0));

            // The keys that change tabs go through the tiers one by one, and out at either end.
            int Tab() => Convert.ToInt32(Field("shopTab"));
            int Tier() => (int)Field("forgeTier");
            var seen = new List<(int, int)>();
            for (int i = 0; i < 5; i++)
            {
                seen.Add((Tab(), Tier()));
                yield return null; // each is drawn
                Call("StepShopTab", 1);
            }
            CollectionAssert.AreEqual(new[] { (7, 1), (7, 2), (7, 3), (7, 4), (0, 1) }, seen);
            Call("OpenForge", 1);
            Call("StepShopTab", -1);
            Assert.AreEqual(6, Tab());
            Call("StepShopTab", 1);
            Assert.AreEqual((7, 1), (Tab(), Tier()));

            // A locked one can be looked at, not made.
            Call("OpenForge", 4);
            Call("AskToBuy", 0);
            Call("AskToBuy", 0);
            Call("AskToBuy", 0);
            yield return null;
            Assert.AreSame(Item(SiegeItemCatalog.TemperedSabre), hero.Items.At(0));

            MoveTo(TooFar);
            yield return null;
            yield return null;
            Assert.IsFalse(Open(), "still open after walking away");
            Assert.IsFalse(NetGame.BlocksInput);

            // The inventory opens anywhere.
            Toggle("Inventory");
            yield return null;
            yield return null;
            Assert.IsTrue(Open());
            me.Invulnerable = false;
            me.TakeDamage(99999f, null, true);
            yield return null;
            yield return null;
            Assert.IsFalse(Open(), "still open after falling");
        }
    }
}
