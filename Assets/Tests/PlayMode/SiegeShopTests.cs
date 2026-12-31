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
using M = Anathema.Siege.SiegeEffectTuning;
using T = Anathema.Siege.SiegeTrinketTuning;

namespace Anathema.Tests
{
    // Siege's equipment: buying, wearing and selling it, what trinkets and finished items do, and the stall itself. All of it runs in
    // a real solo run, which is a hosted session: the same path a purchase takes online, minus the wire. What the shop sells and
    // how parts become items is in SiegeBuildTests.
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
        IEnumerator StartRun(int gold = 0, string champion = "Varkesh")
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

        static SiegeItem Item(string line) => SiegeItemCatalog.All.Single(i => i.Line == line);
        static SiegeItem Item(int id) => SiegeItemCatalog.Get(id);
        // What its numbers come to, without the LMB damage a hero with its attribute as the primary one gets besides.
        static SiegeStats Given(SiegeItem item) => SiegeAttributes.Effects(item.Stats, SiegeAttribute.None);
        void Buy(SiegeItem item) => game.SiegeSendBuy(item.Id);
        string Held => string.Join(",", hero.Items.Held());
        static readonly int Bag = SiegeInventory.Bag; // the first of its places

        void SetLevel(int level) => hero.Award(0, Enumerable.Range(1, level - 1).Sum(SiegeLevels.Cost) - hero.Xp);

        // Straight onto the hero, for tests that aren't about paying.
        void Wear(params int[] items)
        {
            hero.Items.Set(null);
            foreach (int id in items) hero.Items.Put(Enumerable.Range(0, Bag).First(p => SiegeInventory.Places[p] == Item(id).Slot && hero.Items.At(p) == null), id);
            hero.Changed();
        }

        // --- Buying and selling -----------------------------------------------------------------------------------------------

        [UnityTest, Timeout(120000)]
        public IEnumerator Buying_Wearing_AndSelling()
        {
            yield return StartRun(1000);
            float health = me.Max;
            SiegeItem plate = Item("plate"), jerkin = Item("leather");

            Buy(plate);
            Assert.AreEqual(1000 - plate.Price, hero.Gold);
            Assert.AreSame(plate, hero.Items.At(2));
            Assert.AreEqual(health + Given(plate).Health, me.Max, 0.01f);
            Assert.AreEqual(plate.Stats.Armour, hero.Stats.Armour, 0.0001f);

            // A second one for the same place is carried, and only counts once it is on.
            Buy(jerkin);
            Assert.AreEqual(1000 - plate.Price - jerkin.Price, hero.Gold);
            Assert.AreSame(jerkin, hero.Items.At(Bag));
            Assert.AreEqual(1f, hero.MoveSpeedMultiplier, 0.0001f);
            game.SiegeSendMove(Bag, 2);
            Assert.AreSame(jerkin, hero.Items.At(2));
            Assert.AreSame(plate, hero.Items.At(Bag));
            Assert.AreEqual(1f + jerkin.Stats.MoveSpeed, hero.MoveSpeedMultiplier, 0.0001f);
            Assert.AreEqual(health + Given(jerkin).Health, me.Max, 0.01f);

            // Sold from the bag and off the hero, for half of what it cost.
            int before = hero.Gold;
            game.SiegeSendSell(Bag);
            Assert.AreEqual(before + plate.Price / 2, hero.Gold);
            game.SiegeSendSell(2);
            Assert.AreEqual(before + plate.Price / 2 + jerkin.Price / 2, hero.Gold);
            Assert.IsTrue(hero.Items.Held().All(id => id == SiegeItemCatalog.None));
            Assert.AreEqual(health, me.Max, 0.01f);
            Assert.AreEqual(1f, hero.MoveSpeedMultiplier, 0.0001f);
        }

        // "Forging seemed to only cost like 10 gold": what is paid is always the whole recipe, one part after the other or all at
        // once, and what was paid before counts as what it is.
        [UnityTest, Timeout(120000)]
        public IEnumerator Building_CostsTheSame_HoweverItIsPaid()
        {
            yield return StartRun(5000);
            SetSiege("Wave", 11);
            SiegeItem hood = Item(SiegeItemCatalog.VigilHood), cowl = Item(SiegeItemCatalog.VotiveCowl), scholar = Item(SiegeItemCatalog.ScholarsHood);
            Buy(Item("hood"));
            Buy(scholar.Recipe);
            Assert.AreSame(scholar.Recipe, hero.Items.At(Bag));
            Buy(Item("circlet"));
            Assert.AreSame(scholar, hero.Items.At(1), "it didn't combine by itself");
            Assert.AreEqual(0, hero.Items.BagUsed);
            Assert.AreEqual(5000 - scholar.Price, hero.Gold);
            Buy(cowl.Recipe);
            Buy(Item(SiegeItemCatalog.KeepersCandle));
            Assert.AreSame(cowl, hero.Items.At(1));
            Buy(hood);
            Assert.AreSame(hood, hero.Items.At(1));
            Assert.AreEqual(5000 - hood.Price, hero.Gold);
            Assert.AreEqual(1, hero.Items.Held().Count(id => id != SiegeItemCatalog.None));
            Assert.AreEqual(Given(hood).AbilityDamage, hero.Stats.AbilityDamage, 0.0001f);

            // With everything but the recipe on, the recipe is still paid in full. The old shop took 10 gold or less here.
            SiegeItem blade = Item(SiegeItemCatalog.TempestBlade), falchion = Item(SiegeItemCatalog.ThunderFalchion);
            hero.Items.Set(null);
            hero.Items.Put(0, falchion.Id);
            hero.Items.Put(5, SiegeItemCatalog.CopperBand);
            hero.Changed();
            int before = hero.Gold;
            Buy(blade);
            Assert.AreSame(blade, hero.Items.At(0));
            Assert.AreEqual(before - blade.Recipe.Price, hero.Gold);
            Assert.GreaterOrEqual(blade.Recipe.Price, 600);

            before = hero.Gold;
            Buy(blade);
            Assert.AreEqual(before, hero.Gold, "a second one nothing is made from");
            hero.TrySpend(hero.Gold);
            string held = Held;
            Buy(Item(SiegeItemCatalog.PhoenixHeart));
            Assert.AreEqual((held, 0), (Held, hero.Gold), "too poor");
        }

        // The last tier waits for the second boss, on the server as well as on the card, and so does its recipe.
        [UnityTest, Timeout(120000)]
        public IEnumerator UniqueItems_WaitForTheSecondBoss()
        {
            yield return StartRun(9000);
            SiegeItem unique = Item(SiegeItemCatalog.SanctuaryPlate);
            void Locked(int wave, SiegeStage stage, bool locked)
            {
                SetSiege("Wave", wave);
                SetSiege("Stage", stage);
                foreach (SiegeItem item in new[] { unique, unique.Recipe })
                {
                    Assert.AreEqual(locked ? SiegeRefusal.Locked : SiegeRefusal.None, run.Shop.Check(hero, item.Id, out SiegeDeal deal), $"{stage} {wave}");
                    Assert.AreEqual((SiegeRefusal.None, item.Price), (deal.Refusal, deal.Cost), "what it would cost is still told");
                }
                SetSiege("Stage", SiegeStage.Warmup);
            }
            Locked(1, SiegeStage.Warmup, true);
            Locked(6, SiegeStage.Warmup, true);
            Locked(10, SiegeStage.Wave, true);
            Buy(unique);
            Buy(unique.Recipe);
            Assert.IsTrue(hero.Items.Held().All(id => id == SiegeItemCatalog.None), "sold before its boss fell");
            Assert.AreEqual(9000, hero.Gold);
            Assert.AreEqual(SiegeRefusal.None, run.Shop.Check(hero, SiegeItemCatalog.ShrinewardensPlate, out _), "the tier before isn't locked");
            Locked(10, SiegeStage.Boons, false);
            Locked(SiegeTuning.WaveCount, SiegeStage.GoOn, false);
            Locked(11, SiegeStage.Warmup, false);
            Buy(unique);
            Assert.AreSame(unique, hero.Items.At(2));
            Assert.AreEqual(9000 - unique.Price, hero.Gold);

            // A second one may be owned, but not worn.
            Buy(Item(SiegeItemCatalog.Sunheart));
            Assert.AreEqual(SiegeItemCatalog.Sunheart, hero.Items.At(Bag).Id);
            string held = Held;
            game.SiegeSendMove(Bag, 4);
            Assert.AreEqual(held, Held);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator TheServer_RefusesWhatIsNotAllowed()
        {
            yield return StartRun(200);
            string held = Held;
            void Unchanged(string why)
            {
                Assert.AreEqual(200, hero.Gold, why);
                Assert.AreEqual(held, Held, why);
            }

            Buy(Item(SiegeItemCatalog.TemperedSabre));
            Unchanged("too poor");
            foreach (int no in new[] { -1, 9999, SiegeItemCatalog.RecipeBase, SiegeItemCatalog.RecipeBase - 1, int.MaxValue, int.MinValue, SiegeItemCatalog.Skybreaker, SiegeItemCatalog.RecipeBase + SiegeItemCatalog.Skybreaker }) game.SiegeSendBuy(no);
            foreach (int no in new[] { -1, 99, 0, 16, 17, int.MinValue }) game.SiegeSendSell(no);
            foreach (int from in new[] { -1, 0, 9, 11, 16, 17, 255 }) foreach (int to in new[] { -1, 0, 9, 11, 16, 17, 255 }) game.SiegeSendMove(from, to);
            Unchanged("no such item, no such place, nothing there");
            Assert.AreEqual(SiegeRefusal.TooPoor, run.Shop.Check(hero, SiegeItemCatalog.TemperedSabre, out _));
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
            game.SiegeSendMove(0, Bag + 2); // but things can be put away anywhere
            Assert.AreSame(Item("sword"), hero.Items.At(Bag + 2));
            game.SiegeSendMove(Bag + 2, 1);
            Assert.AreSame(Item("sword"), hero.Items.At(Bag + 2), "a sword on the head");
            game.SiegeSendMove(Bag + 2, 0);

            // A full bag, with gold enough.
            MoveTo(Counter);
            hero.Award(1000, 0);
            for (int i = 0; i < SiegeInventory.BagSize; i++) hero.Items.Put(Bag + i, SiegeItemCatalog.StoneRing);
            Assert.AreEqual(SiegeRefusal.BagFull, run.Shop.Check(hero, Item("staff").Id, out _));
            int gold = hero.Gold;
            held = Held;
            Buy(Item("staff"));
            Assert.AreEqual((held, gold), (Held, hero.Gold));

            me.Invulnerable = false;
            me.TakeDamage(99999f, null, true);
            Assert.IsTrue(me.IsDead);
            Assert.AreEqual(SiegeRefusal.Dead, run.Shop.Check(hero, Item("ring_blade").Id, out _));
            game.SiegeSendSell(0);
            Buy(Item("ring_blade"));
            game.SiegeSendMove(Bag, 5);
            Assert.AreEqual((held, gold), (Held, hero.Gold), "traded while down");
        }

        // Whatever is bought, sold, worn and combined in whatever order: gold and what everything would fetch never add up to
        // more, what was paid is what everything costs, and nothing is lost or doubled.
        [UnityTest, Timeout(240000)]
        public IEnumerator Trading_NeverMakesGold()
        {
            yield return StartRun(5000);
            var random = new System.Random(7);
            SetSiege("Wave", 11); // unique items included
            int Worth() => hero.Gold + Enumerable.Range(0, SiegeInventory.Size).Sum(i => hero.Items.At(i)?.SellValue ?? 0);
            int Cost() => Enumerable.Range(0, SiegeInventory.Size).Sum(i => hero.Items.At(i)?.Price ?? 0);
            int trades = 0, built = 0, moves = 0;
            for (int i = 0; i < 6000; i++)
            {
                string before = Held;
                int worth = Worth(), cost = Cost(), gold = hero.Gold, pieces = Pieces(), act = random.Next(10);
                if (act < 2 || (hero.Items.BagUsed == SiegeInventory.BagSize && act < 5))
                {
                    int place = random.Next(SiegeInventory.Size);
                    SiegeItem sold = hero.Items.At(place);
                    game.SiegeSendSell(place);
                    Assert.AreEqual((gold + (sold?.SellValue ?? 0), cost - (sold?.Price ?? 0)), (hero.Gold, Cost()), "sale " + i);
                }
                else if (act < 5)
                {
                    int from = random.Next(SiegeInventory.Size); // half of them the way the panel does it
                    game.SiegeSendMove(from, random.Next(2) == 0 ? hero.Items.Swap(from) : random.Next(SiegeInventory.Size));
                    CollectionAssert.AreEquivalent(before.Split(','), Held.Split(','), "move " + i);
                    Assert.AreEqual(gold, hero.Gold);
                    if (Held != before) moves++;
                }
                else
                {
                    // Mostly something that goes with what is there, or nothing would ever be finished.
                    SiegeItem any = SiegeItemCatalog.All[random.Next(SiegeItemCatalog.All.Count)], near = hero.Items.At(random.Next(SiegeInventory.Size));
                    if (near != null && near.Into.Count > 0 && random.Next(3) > 0) any = near.Into[random.Next(near.Into.Count)];
                    SiegeItem asked = any.Built && random.Next(2) == 0 ? any.Recipe : any;
                    if (asked.Built && random.Next(2) == 0) asked = Item(asked.Parts[random.Next(asked.Parts.Length)]);
                    SiegeDeal deal = hero.Items.DealFor(asked);
                    game.SiegeSendBuy(asked.Id);
                    if (Held != before)
                    {
                        trades++;
                        built += deal.Makes.Count + (asked.Built ? 1 : 0);
                        Assert.AreEqual(pieces + deal.Buys.Sum(PiecesOf), Pieces(), $"buying {asked.Name}, {i}");
                    }
                    // Paid in full, and all of it is there.
                    Assert.AreEqual(gold - hero.Gold, Cost() - cost, $"buying {asked.Name}, {i}");
                }
                Assert.GreaterOrEqual(hero.Gold, 0);
                Assert.LessOrEqual(Worth(), worth, "step " + i);
                CheckWorn();
                if (hero.Gold < 400) hero.Award(4000, 0);
            }
            Debug.Log($"[report] {trades} purchases, {built} items built, {moves} moves");
            Assert.Greater(trades, 1000);
            Assert.Greater(built, 200);
            Assert.Greater(moves, 200);

            // Basic items and recipes in everything there is.
            int Pieces() => Enumerable.Range(0, SiegeInventory.Size).Sum(i => hero.Items.At(i) is SiegeItem item ? PiecesOf(item) : 0);
            int PiecesOf(SiegeItem item) => item.Built ? 1 + item.Parts.Sum(p => PiecesOf(Item(p))) : 1;

            void CheckWorn()
            {
                SiegeItem[] worn = Enumerable.Range(0, Bag).Select(hero.Items.At).ToArray();
                for (int place = 0; place < Bag; place++) if (worn[place] != null) Assert.IsTrue(worn[place].Slot == SiegeInventory.Places[place] && !worn[place].IsRecipe);
                Assert.LessOrEqual(worn.Count(w => w != null && w.Unique), 1);
                Assert.IsFalse(worn.Where(w => w != null && !(w.Basic && w.Slot == SiegeItemSlot.Ring)).GroupBy(w => w).Any(g => g.Count() > 1), "worn twice");
            }
        }

        // New equipment grants the health it adds. Putting it off and on again would be a free potion.
        [UnityTest, Timeout(120000)]
        public IEnumerator TakingArmourOffAndOn_DoesNotHeal()
        {
            yield return StartRun(1000, "Vael");
            me.Invulnerable = false;
            me.TakeDamage(100f, null, true);
            float hurt = me.Current;
            Buy(Item("plate"));
            float gain = Given(Item("plate")).Health;
            Assert.AreEqual(hurt + gain, me.Current, 0.01f, "bought");
            for (int i = 0; i < 5; i++)
            {
                game.SiegeSendMove(2, Bag);
                Assert.IsNull(hero.Items.At(2));
                game.SiegeSendMove(Bag, 2);
            }
            Assert.AreEqual(hurt + gain, me.Current, 0.01f, "for free");

            // Another machine only gets the numbers, and has to come to the same.
            int[] on = hero.Items.Held(), off = (int[])on.Clone();
            (off[2], off[Bag]) = (off[Bag], off[2]);
            hero.Receive(hero.Xp, hero.Gold, off, hero.PackedRanks, hero.PackedAttributes);
            hero.Receive(hero.Xp, hero.Gold, on, hero.PackedRanks, hero.PackedAttributes);
            Assert.AreEqual(hurt + gain, me.Current, 0.01f, "for free on another machine");
        }

        // What travels is everything the hero has, the bag's places and recipes included, and fits the smallest message there is.
        [UnityTest, Timeout(120000)]
        public IEnumerator TheWholeInventory_ReachesTheOtherMachines()
        {
            yield return StartRun(9000);
            Buy(Item(SiegeItemCatalog.TempestBlade));
            Buy(Item("staff"));
            Buy(Item(SiegeItemCatalog.VigilHood).Recipe);
            int[] sent = hero.Items.Held();
            Assert.AreEqual(SiegeInventory.Size, sent.Length);
            Assert.AreEqual(3, sent.Count(id => id != SiegeItemCatalog.None));
            using (var w = new FastBufferWriter(256, Unity.Collections.Allocator.Temp))
            {
                w.WriteValueSafe((byte)11);
                w.WriteValueSafe(0UL);
                w.WriteValueSafe(1);
                w.WriteValueSafe(1);
                w.WriteValueSafe(sent);
                w.WriteValueSafe(1);
                w.WriteValueSafe(1);
                Assert.Less(w.Length, 128);
                using var r = new FastBufferReader(w, Unity.Collections.Allocator.Temp);
                r.Seek(17);
                r.ReadValueSafe(out int[] got);
                CollectionAssert.AreEqual(sent, got);
                // Somebody who joins late or tries again has nothing, and then all of it.
                hero.Items.Set(null);
                hero.Receive(hero.Xp, hero.Gold, got, hero.PackedRanks, hero.PackedAttributes);
            }
            CollectionAssert.AreEqual(sent, hero.Items.Held());
            Assert.AreEqual(Item(SiegeItemCatalog.TempestBlade).Stats.CriticalChance, hero.Stats.CriticalChance, 0.0001f);

            // Two numbers in one, as an ask is sent.
            foreach (int from in Enumerable.Range(0, SiegeInventory.Size))
                foreach (int to in Enumerable.Range(0, SiegeInventory.Size))
                {
                    int value = from | to << 8;
                    Assert.AreEqual((from, to), (value & 0xff, value >> 8 & 0xff));
                }
        }

        // --- What the merchant recommends ---------------------------------------------------------------------------------------

        // Whatever a champion has on them and in their purse, they are only told of things that are for their primary attribute, that
        // they can pay for and that are a step up. Armour is among it for every one of them.
        [UnityTest, Timeout(240000)]
        public IEnumerator TheMerchant_RecommendsWhatIsForTheHero([Values("Vael", "Rook", "Varkesh")] string champion)
        {
            yield return StartRun(0, champion);
            Assert.IsNull(SiegeShop.Advice(hero), "nothing costs nothing");
            var random = new System.Random(3);
            var advised = new HashSet<SiegeItemSlot>();
            for (int round = 0; round < 40; round++)
            {
                hero.Items.Set(null);
                hero.TrySpend(hero.Gold);
                hero.Changed();
                for (int step = 0; step < 25; step++)
                {
                    hero.Award(random.Next(50, 700), 0);
                    SiegeItem next = SiegeShop.Advice(hero);
                    if (next == null) continue;
                    Assert.IsTrue(next.Suits(hero.Primary), $"{next.Name} for {hero.Primary}");
                    Assert.AreEqual(SiegeRefusal.None, run.Shop.Check(hero, next.Id, out _), next.Name);
                    if (hero.Primary == SiegeAttribute.Intelligence && next.Slot != SiegeItemSlot.Trinket)
                        Assert.Greater(next.Stats.Intelligence + next.Stats.AbilityDamage + next.Stats.CooldownReduction, 0f, next.Name);
                    float before = hero.Items.Total.Intelligence + hero.Items.Total.AbilityDamage + hero.Items.Total.CooldownReduction;
                    Buy(next);
                    Assert.Greater(hero.Items.Count(next.Id), 0, next.Name);
                    advised.Add(next.Slot);
                    if (next.Slot == SiegeItemSlot.Armour && hero.Primary == SiegeAttribute.Intelligence && hero.Items.Wears(next.Id))
                        Assert.Greater(hero.Items.Total.Intelligence + hero.Items.Total.AbilityDamage + hero.Items.Total.CooldownReduction, before, next.Name);
                }
            }
            CollectionAssert.IsSupersetOf(advised, SiegeInventory.Places.Where(p => p != SiegeItemSlot.Artefact).Distinct());
        }

        // The user's own words: "Chest armour had no benefit to intelligence heroes it seems. it was all strength."
        [UnityTest, Timeout(240000)]
        public IEnumerator Armour_MakesAnIntelligenceChampionsAbilitiesStronger([Values("Vesper", "Ilyra", "Morcant", "Vael", "Sahar")] string champion)
        {
            yield return StartRun(0, champion);
            Assert.AreEqual(SiegeAttribute.Intelligence, hero.Primary);
            SiegeItem[] robes = SiegeItemCatalog.All.Where(i => i.Slot == SiegeItemSlot.Armour && i.Suits(hero.Primary)).ToArray();
            Assert.GreaterOrEqual(robes.Length, 3);
            MoveTo(new Vector3(0f, 0f, -9f));
            SiegeEnemy target = Enemy(Vector3.forward * 5f, 100000f);
            Ability q = me.GetComponents<Ability>().First(a => SiegeBoons.SlotOf(a) == "Q");
            (float damage, float cooldown) Measure()
            {
                target.Health.ResetHealth();
                target.Health.Strike(Hit.Direct(100f), me.gameObject);
                return (Lost(target), q.RunCooldownScale);
            }
            Wear();
            (float damage, float cooldown) bare = Measure();
            foreach (SiegeItem robe in robes)
            {
                Wear(robe.Id);
                (float damage, float cooldown) with = Measure();
                Assert.Greater(with.damage, bare.damage * 1.02f, robe.Name + ": ability damage");
                Assert.Less(with.cooldown, bare.cooldown, robe.Name + ": cooldowns");
            }
            Wear(SiegeItemCatalog.MantleOfNineWards);
            Debug.Log($"[report] {champion} in a Mantle of Nine Wards: ability damage {Measure().damage / bare.damage:P0}, cooldowns {Measure().cooldown / bare.cooldown:P0}");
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
            for (float up = T.CharmBarrier; up < T.CharmCap; up += T.CharmBarrier) boons.Killed(me.transform.position);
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
            yield return StartRun(champion: "Vael"); // the Varkesh takes part of every hit later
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
        public void EveryAttribute_IsOnBasicAndUniqueItems_AndSaysWhatItGives()
        {
            foreach (SiegeStatKind kind in SiegeStatKind.All.Where(k => k.Attribute >= 0))
            {
                Assert.IsTrue(SiegeItemCatalog.All.Any(i => i.Basic && kind.Of(i.Stats) > 0f), kind.Name);
                Assert.IsTrue(SiegeItemCatalog.All.Any(i => i.Unique && kind.Of(i.Stats) > 0f), kind.Name);
                foreach (SiegeItem item in SiegeItemCatalog.All)
                {
                    Assert.AreEqual(Mathf.Round(kind.Of(item.Stats)), kind.Of(item.Stats), item.Name + ": points are whole");
                    Assert.AreEqual(0f, kind.Of(Given(item)), item.Name + ": points left over would count twice");
                }
            }
            Assert.AreEqual(SiegeAttributes.Count, SiegeStatKind.All.Count - SiegeStatKind.Bonuses.Count);
            Assert.AreEqual("+2 Agility (+3% attack speed), +2% LMB critical chance (x1.5 damage).", Item("gloves").Description);
            Assert.AreEqual("+5 Strength (+20 maximum health), +2% attack speed.", Item("helm").Description);
            Assert.AreEqual("+5 strength, +2% attack speed", SiegeStatKind.Describe(Item("helm").Stats, true));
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

            SiegeItem crown = Item(SiegeItemCatalog.CrownOfBone), grips = Item(SiegeItemCatalog.CordedGrips), staff = Item(SiegeItemCatalog.BoundStaff);
            int str = (int)crown.Stats.Strength, agi = (int)grips.Stats.Agility, intel = (int)staff.Stats.Intelligence;
            Assert.IsTrue(str > 0 && agi > 0 && intel > 0);
            Wear(crown.Id, grips.Id, staff.Id);
            Assert.AreEqual((str, agi, intel), (hero.PointsOf(strength), hero.PointsOf(agility), hero.PointsOf(intelligence)));
            Assert.AreEqual(health + 4f * str, me.Max, 0.01f);
            Assert.AreEqual(1f + crown.Stats.AttackSpeed + 0.015f * agi, hero.AttackSpeedMultiplier, 0.0001f, "Agility beside the helmet's own attack speed");
            Assert.AreEqual(1f + staff.Stats.AbilityDamage + 0.015f * intel, SiegeHero.HealingScale(me.gameObject), 0.0001f);
            Assert.AreEqual(grips.Stats.CriticalChance, hero.Stats.CriticalChance, 0.0001f);
            Assert.AreEqual(points, hero.Points);
            for (int i = 0; i < SiegeAttributes.Count; i++)
            {
                Assert.AreEqual(0, hero.RankOf(SiegeAttributes.SlotOf(i)));
                Assert.IsFalse(hero.CanLearn(SiegeAttributes.SlotOf(i)), "ranks still wait for the abilities");
            }

            SetLevel(5);
            Assert.AreEqual((8 + str, 4 + agi, 4 + intel), (hero.PointsOf(strength), hero.PointsOf(agility), hero.PointsOf(intelligence)));
            Assert.AreEqual((str, agi, intel), (hero.ItemPoints(strength), hero.ItemPoints(agility), hero.ItemPoints(intelligence)));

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
                Assert.IsTrue(SiegeItemCatalog.All.Any(i => i.Slot == slot && i.Basic && i.Stats.CriticalChance > 0f), "none to begin with among the " + slot);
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
            Wear(SiegeItemCatalog.HawkeyeRing, Item("ring_blade").Id, SiegeItemCatalog.CordedGrips);
            SiegeStats stats = hero.Stats;
            Assert.AreEqual(Item(SiegeItemCatalog.HawkeyeRing).Stats.CriticalChance + Item("ring_blade").Stats.CriticalChance + Item(SiegeItemCatalog.CordedGrips).Stats.CriticalChance, stats.CriticalChance, 0.0001f);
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
            Wear(SiegeItemCatalog.Worldsplitter, SiegeItemCatalog.HawkeyeRing);
            plain = 10f * (1f + hero.Stats.AttackDamage);
            const int hits = 2000;
            int critical = Enumerable.Range(0, hits).Count(_ => Dealt(a, Hit.Direct(10f).AsBasic()) > plain * 1.1f);
            Debug.Log($"[report] {critical} of {hits} critical, at a chance of {hero.Stats.CriticalChance:P0}");
            Assert.AreEqual(hero.Stats.CriticalChance, critical / (float)hits, 0.05f);
        }

        // --- Finished items ------------------------------------------------------------------------------------------------------------

        [UnityTest, Timeout(120000)]
        public IEnumerator FinishedItems_ThatAnswerAttacks()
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
            Assert.AreEqual(10f * (1f + Item(SiegeItemCatalog.DuellingGauntlets).Stats.AttackDamage) + duel.Damage * (1f + Given(Item(SiegeItemCatalog.DuellingGauntlets)).AbilityDamage), Lost(target), 0.01f);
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
        public IEnumerator FinishedItems_ThatAnswerAbilities()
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

        // Hordes come in hundreds and a swarmer dies of a scratch, so nothing that answers a kill may bring about the next answer.
        [UnityTest, Timeout(120000)]
        public IEnumerator TheWaveOfBone_CantFeedItself_InAHorde()
        {
            yield return StartRun(champion: "Vael");
            var boons = me.GetComponent<SiegeBoons>();
            var trinkets = me.GetComponent<SiegeTrinkets>();
            Vector3 Around(int i, float radius) => Quaternion.Euler(0f, i * 137.5f, 0f) * Vector3.forward * radius;

            // A pack that could pay for the next wave.
            Wear(SiegeItemCatalog.BoneKingsCrown);
            SiegeEnemy sturdy = Enemy(Vector3.forward * 3f, 2000f);
            var pack = new List<SiegeEnemy>();
            for (int i = 0; i < M.BoneKills + 10; i++) pack.Add(Enemy(Around(i, 2f + i % 4), 10f));
            for (int i = 0; i < M.BoneKills; i++) boons.Killed(me.transform.position);
            yield return Wait(0.5f);
            Assert.IsTrue(pack.All(e => e == null || e.Health.IsDead), "the wave fells the whole pack");
            // The pack's fall can bring a level, which adds a few per cent to the same wave.
            Assert.That(Lost(sturdy), Is.InRange(M.BoneDamage - 0.01f, M.BoneDamage * 1.1f), "one wave and no second");
            Assert.AreEqual($"0/{M.BoneKills}", trinkets.Readout(SiegeItemCatalog.BoneKingsCrown));
            yield return Wait(M.BoneRest);
            boons.Killed(me.transform.position);
            Assert.AreEqual($"1/{M.BoneKills}", trinkets.Readout(SiegeItemCatalog.BoneKingsCrown), "and then it counts again");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator KillsShortenCooldowns_OnceForAWholeCrowd()
        {
            yield return StartRun(champion: "Vael");
            var boons = me.GetComponent<SiegeBoons>();
            foreach (int id in new[] { SiegeItemCatalog.RavenTalisman, SiegeItemCatalog.TalonOfThePack })
            {
                Wear(id);
                ReapEffect reap = M.Of(M.Reaps, id);
                yield return Wait(M.ReapRest + 0.1f);
                Ability q = me.GetComponents<Ability>().First(x => SiegeBoons.SlotOf(x) == "Q");
                typeof(Ability).GetField("nextUseTime", Any).SetValue(q, Time.time + 10f);
                for (int i = 0; i < 108; i++) boons.Killed(me.transform.position);
                yield return null;
                yield return null;
                Assert.AreEqual(10f - reap.Seconds, q.CooldownRemaining, 0.3f, SiegeItemCatalog.Get(id).Name);
                Assert.Less(reap.Seconds / M.ReapRest, 1f, "less time saved than has to pass before the next");
            }
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator CaughtFire_GoesNoFurther()
        {
            yield return StartRun(champion: "Vael");
            Wear(SiegeItemCatalog.PyreStaff);
            var row = new List<SiegeEnemy>();
            for (int i = 0; i < 4; i++) row.Add(Enemy(new Vector3(-4.5f + i * 3.5f, 0f, -5f), 12f));
            row[0].Health.Strike(Hit.Direct(1f), me.gameObject);
            yield return Wait(M.BurnSeconds * 4f);
            Assert.IsTrue(row[0] == null || row[0].Health.IsDead);
            Assert.IsTrue(row[1] == null || row[1].Health.IsDead, "it spreads");
            Assert.AreEqual(0f, Lost(row[2]), "caught fire goes no further");
            Assert.AreEqual(0f, Lost(row[3]));
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator FinishedItems_ThatAnswerKillsAndGold()
        {
            yield return StartRun(champion: "Vael");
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
            Wear(SiegeItemCatalog.MisersSignet, SiegeItemCatalog.WindrunnersLeathers, SiegeItemCatalog.BoneKingsCrown);
            Use("SPACE");
            Assert.GreaterOrEqual(hero.TakenScale(null), 1f - SiegeHero.MaxArmour - 0.001f);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator FinishedItems_ThatRestore()
        {
            yield return StartRun(champion: "Vael");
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
            float hurt = me.Current, healed = hurt + M.Of(M.Graces, SiegeItemCatalog.VigilHood).Heal * (1f + Given(Item(SiegeItemCatalog.VigilHood)).AbilityDamage);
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

        // --- Items that burn, bleed, slam, prick, ward, charge, cull, reap and freeze -------------------------------------------

        [UnityTest, Timeout(120000)]
        public IEnumerator FinishedItems_ThatWound()
        {
            yield return StartRun();
            MoveTo(new Vector3(0f, 0f, -9f));
            SiegeEnemy a = Enemy(Vector3.forward * 3f), b = Enemy(Vector3.forward * 5f), far = Enemy(Vector3.forward * 12f);
            void Fresh() { foreach (SiegeEnemy e in new[] { a, b, far }) e.Health.ResetHealth(); }

            // Fire: from ability damage, once at a time, and never from itself or from LMB.
            foreach (int id in new[] { SiegeItemCatalog.CinderVial, SiegeItemCatalog.PyreStaff })
            {
                Wear(id);
                Fresh();
                float scale = 1f + hero.Stats.AbilityDamage, burn = M.Of(M.Burns, id).Damage;
                a.Health.Strike(Hit.Direct(10f).AsBasic(), me.gameObject);
                yield return Wait(1.2f);
                Assert.AreEqual(10f * (1f + hero.Stats.AttackDamage), Lost(a), 0.01f, "LMB set it on fire");
                a.Health.ResetHealth();
                a.Health.Strike(Hit.Direct(10f), me.gameObject);
                yield return Wait(0.5f);
                a.Health.Strike(Hit.Direct(10f), me.gameObject);
                yield return Wait(M.BurnSeconds + 1.5f);
                Assert.AreEqual((20f + burn) * scale, Lost(a), 0.05f, Item(id).Name);
                Assert.AreEqual(0f, Lost(b));
            }

            // Whoever dies burning hands it on, with the staff.
            Fresh();
            SiegeEnemy dying = Enemy(Vector3.forward * 4f, 30f);
            dying.Health.Strike(Hit.Direct(1f), me.gameObject);
            yield return Wait(0.2f);
            dying.Health.Strike(Hit.Direct(1000f), me.gameObject);
            yield return Wait(M.BurnSeconds + 0.3f);
            float spread = M.Of(M.Burns, SiegeItemCatalog.PyreStaff).Damage * (1f + hero.Stats.AbilityDamage);
            Assert.AreEqual((spread, spread, 0f), (Mathf.Round(Lost(a) * 100f) / 100f, Mathf.Round(Lost(b) * 100f) / 100f, Lost(far)));

            // Bleeding: from critical LMB hits, on others as well with the unique one.
            Wear(SiegeItemCatalog.Whetstone);
            Fresh();
            a.Health.Strike(Hit.Direct(10f).AsBasic(), me.gameObject);
            yield return Wait(M.BleedSeconds + 0.3f);
            Assert.AreEqual(10f, Lost(a), 0.01f, "bled from a plain hit");
            Luck(() => 0f);
            Fresh();
            a.Health.Strike(Hit.Direct(10f).AsBasic(), me.gameObject);
            Luck(() => 1f);
            yield return Wait(M.BleedSeconds + 0.3f);
            Assert.AreEqual(10f * SiegeHero.CriticalDamage + T.WhetstoneDamage, Lost(a), 0.05f);
            Assert.AreEqual(0f, Lost(b));
            Wear(SiegeItemCatalog.ThousandCuts);
            Fresh();
            Luck(() => 0f);
            a.Health.Strike(Hit.Direct(10f).AsBasic(), me.gameObject);
            Luck(() => 1f);
            yield return Wait(M.BleedSeconds + 0.3f);
            Assert.AreEqual(M.Of(M.Bleeds, SiegeItemCatalog.ThousandCuts).Damage * (1f + hero.Stats.AbilityDamage), Lost(b), 0.05f);
            Assert.AreEqual(0f, Lost(far));
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator FinishedItems_ThatUseMaximumHealth()
        {
            yield return StartRun(champion: "Vael");
            MoveTo(new Vector3(0f, 0f, -9f));
            me.Invulnerable = false;
            SiegeEnemy a = Enemy(Vector3.forward * 2f), b = Enemy(Vector3.forward * 4f), far = Enemy(Vector3.forward * 12f);
            void Fresh() { foreach (SiegeEnemy e in new[] { a, b, far }) e.Health.ResetHealth(); }

            SlamEffect slam = M.Of(M.Slams, SiegeItemCatalog.QuakeMaul);
            Wear(SiegeItemCatalog.QuakeMaul);
            float hit = 10f * (1f + hero.Stats.AttackDamage), shock = me.Max * slam.Share;
            a.Health.Strike(Hit.Direct(10f).AsBasic(), me.gameObject);
            yield return null;
            yield return null;
            Assert.AreEqual(hit + shock, Lost(a), 0.05f);
            Assert.AreEqual(shock, Lost(b), 0.05f);
            Assert.AreEqual(0f, Lost(far));
            a.Health.Strike(Hit.Direct(10f).AsBasic(), me.gameObject);
            yield return null;
            yield return null;
            Assert.AreEqual(shock, Lost(b), 0.05f, "within its rest");
            yield return Wait(slam.Gap + 0.1f);
            a.Health.Strike(Hit.Direct(10f), me.gameObject);
            yield return null;
            yield return null;
            Assert.AreEqual(shock, Lost(b), 0.05f, "an ability's hit set it off");

            ThornEffect thorn = M.Of(M.Thorns, SiegeItemCatalog.BriarheartPlate);
            Wear(SiegeItemCatalog.BriarheartPlate);
            Fresh();
            me.TakeDamage(5f, null, true);
            yield return null;
            yield return null;
            Assert.AreEqual(0f, Lost(a), "nobody hit the hero");
            for (int i = 0; i < 3; i++) me.TakeDamage(5f, far.gameObject);
            yield return null;
            yield return null;
            Assert.AreEqual(me.Max * thorn.Share, Lost(a), 0.05f, "once for three hits at once");
            Assert.AreEqual(0f, Lost(far), "whoever hit from afar is out of its reach");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator FinishedItems_ThatHelpTheHero()
        {
            yield return StartRun(champion: "Vael");
            MoveTo(new Vector3(0f, 0f, -9f));
            Wear(SiegeItemCatalog.MantleOfNineWards);
            Use("RMB");
            Assert.IsNull(me.GetComponent<Barrier>(), "RMB raised it");
            Use("Q");
            float ward = M.Of(M.Wards, SiegeItemCatalog.MantleOfNineWards).Barrier;
            Assert.AreEqual(ward, Shield, 0.01f);
            Use("E");
            Assert.AreEqual(ward, Shield, 0.01f, "within the gap");

            // Energy, every so many uses.
            var energy = me.GetComponent<Energy>();
            ChargeEffect charge = M.Of(M.Charges, SiegeItemCatalog.DeepwellRing);
            Wear(SiegeItemCatalog.DeepwellRing);
            var trinkets = me.GetComponent<SiegeTrinkets>();
            for (int guard = 0; trinkets.Readout(SiegeItemCatalog.DeepwellRing) != $"0/{charge.Every}" && guard < 10; guard++)
            {
                yield return Wait(T.GlassUseGap + 0.05f);
                Use("E");
            }
            yield return null;
            yield return null;
            float had = energy.Current;
            for (int i = 0; i < charge.Every; i++)
            {
                Assert.AreEqual(had, energy.Current, 0.01f, "too early");
                yield return Wait(T.GlassUseGap + 0.05f);
                Use("E");
            }
            yield return null;
            yield return null;
            Assert.AreEqual(had + charge.Energy, energy.Current, 0.01f);

            // More on whoever is nearly dead, by either kind of damage.
            Wear(SiegeItemCatalog.HawkeyeRing);
            SiegeEnemy a = Enemy(Vector3.forward * 3f, 1000f), b = Enemy(Vector3.forward * 9f, 1000f);
            float Hits(Hit hit)
            {
                float before = a.Health.Current;
                a.Health.Strike(hit, me.gameObject);
                return before - a.Health.Current;
            }
            float healthy = Hits(Hit.Direct(10f));
            a.Health.TakeDamage(a.Health.Current - a.Health.Max * 0.3f, null, true);
            Assert.AreEqual(healthy * (1f + M.Of(M.Culls, SiegeItemCatalog.HawkeyeRing).Bonus), Hits(Hit.Direct(10f)), 0.01f);

            // Kills make cooldowns shorter.
            ReapEffect reap = M.Of(M.Reaps, SiegeItemCatalog.RavenTalisman);
            Wear(SiegeItemCatalog.RavenTalisman);
            Ability q = me.GetComponents<Ability>().First(x => SiegeBoons.SlotOf(x) == "Q");
            FieldInfo next = typeof(Ability).GetField("nextUseTime", Any);
            next.SetValue(q, Time.time + 10f);
            var boons = me.GetComponent<SiegeBoons>();
            for (int i = 0; i < reap.Every - 1; i++) boons.Killed(me.transform.position);
            yield return null;
            yield return null;
            Assert.Greater(q.CooldownRemaining, 9.5f, "too early");
            boons.Killed(me.transform.position);
            yield return null;
            yield return null;
            Assert.AreEqual(10f - reap.Seconds, q.CooldownRemaining, 0.3f);

            // Space slows whoever is beside the hero.
            FrostEffect frost = M.Of(M.Frosts, SiegeItemCatalog.FrostweaveRobe);
            Wear(SiegeItemCatalog.FrostweaveRobe);
            Use("SPACE");
            Assert.AreEqual(1f - frost.Slow, Slowed.Multiplier(a.gameObject), 0.001f);
            Assert.AreEqual(1f, Slowed.Multiplier(b.gameObject), 0.001f, "out of its reach");
            yield return Wait(frost.Seconds + 0.1f);
            Assert.AreEqual(1f, Slowed.Multiplier(a.gameObject), 0.001f);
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

            // It opens on what is meant for the hero: an Varkesh is strong. A press shows an item, the next one buys it.
            Assert.AreEqual(SiegeAttribute.Strength, Field("shopFilter"));
            List<SiegeItem> Shelf() => (List<SiegeItem>)Field("shelf");
            void Press(int id)
            {
                CollectionAssert.Contains(Shelf(), Item(id), Item(id).Name);
                Call("PressWare", Shelf().IndexOf(Item(id)));
            }
            Assert.IsTrue(Shelf().All(i => i.Suits(SiegeAttribute.Strength)));
            Call("OpenShopTab", (int)SiegeItemSlot.Weapon);
            SetField("shopPick", SiegeItemCatalog.IronMace);
            Press(SiegeItemCatalog.MilitiaSword);
            yield return null;
            Assert.IsNull(hero.Items.At(0), "bought at the first press");
            Press(SiegeItemCatalog.MilitiaSword);
            yield return null;
            Assert.AreSame(Item("sword"), hero.Items.At(0));
            hero.Award(5000, 0);
            Press(SiegeItemCatalog.FootmansHammer);
            yield return null;
            Press(SiegeItemCatalog.FootmansHammer);
            yield return null;
            Assert.AreSame(Item(SiegeItemCatalog.FootmansHammer), hero.Items.At(0), "the rest at one press");

            // The keys go round the slots, and the filter round the attributes; each is drawn.
            var seen = new List<int>();
            for (int i = 0; i < 8; i++)
            {
                seen.Add(Convert.ToInt32(Field("shopTab")));
                foreach (SiegeAttribute filter in new[] { SiegeAttribute.Agility, SiegeAttribute.Intelligence, SiegeAttribute.None, SiegeAttribute.Strength })
                {
                    Call("FilterShop", filter);
                    Assert.IsTrue(Shelf().Count > 0 && Shelf().All(item => item.Suits(filter) && (int)item.Slot == seen[i]));
                    yield return null;
                }
                Call("OpenShopTab", seen[i] + 1);
            }
            CollectionAssert.AreEqual(new[] { 0, 1, 2, 3, 4, 5, 6, 0 }, seen);

            // Every item can be gone to, whatever is open, and a locked one isn't sold.
            foreach (SiegeItem item in SiegeItemCatalog.All.Where(i => !i.Artefact))
            {
                Call("ShowItem", item);
                Assert.IsTrue((int)Field("shopPick") == item.Id && Shelf().Contains(item), item.Name);
                if (item.Id % 7 == 0) yield return null;
            }
            int left = hero.Gold;
            Call("AskToBuy", Item(SiegeItemCatalog.SanctuaryPlate));
            yield return null;
            Assert.AreEqual(left, hero.Gold);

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
