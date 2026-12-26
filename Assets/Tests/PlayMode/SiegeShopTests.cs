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
using T = Anathema.Siege.SiegeTrinketTuning;

namespace Anathema.Tests
{
    // Siege's equipment: what the shop sells, the rules of buying and selling, the trinkets and the stall itself. All but the
    // catalog runs in a real solo run, which is a hosted session: the same path a purchase takes online, minus the wire.
    public class SiegeShopTests
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;

        NetGame game;
        SiegeGame run;
        SiegeHero hero;
        Health me;
        int nextEnemy = 9000;

        object Field(string name) => typeof(NetGame).GetField(name, Any).GetValue(game);
        void SetField(string name, object value) => typeof(NetGame).GetField(name, Any).SetValue(game, value);
        void Call(string name, params object[] args) => typeof(NetGame).GetMethod(name, Any).Invoke(game, args);
        string Phase => Field("phase").ToString();
        static void SetSiege(string property, object value) => typeof(SiegeGame).GetProperty(property, Any).SetValue(SiegeGame.Current, value);

        [SetUp]
        public void SetUp()
        {
            SiegeProfile.Prefix = "Anathema.Test.Siege."; // the player's own progress is never touched
            SiegeProfile.Clear();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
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
        void Buy(SiegeItem item) => game.SiegeSendBuy(item.Id);
        string Worn => string.Join(",", hero.Items.ToArray());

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
                Assert.Greater(item.Price, 0);
                Assert.IsNotEmpty(item.Description, item.Name);
                Assert.IsNotNull(Resources.Load<Texture2D>("SiegeItems/" + item.Line), "no picture of " + item.Name);
            }
            Assert.IsNull(SiegeItemCatalog.Get(SiegeItemCatalog.None));
            Assert.IsNull(SiegeItemCatalog.Get(SiegeItemCatalog.All.Count));
            foreach (SiegeItemSlot slot in Enum.GetValues(typeof(SiegeItemSlot)))
                Assert.GreaterOrEqual(SiegeItemCatalog.All.Where(i => i.Slot == slot).Select(i => i.Line).Distinct().Count(), 2, slot.ToString());
            foreach (string picture in new[] { "1", "2", "3", "trinket", "empty" })
            {
                Assert.IsNotNull(Resources.Load<Texture2D>("SiegeItems/back_" + picture));
                Assert.IsNotNull(Resources.Load<Texture2D>("SiegeItems/frame_" + picture));
            }
        }

        [Test]
        public void EveryLine_RisesInPriceAndInEveryStat_WithItsTier()
        {
            foreach (IGrouping<string, SiegeItem> line in SiegeItemCatalog.All.Where(i => i.Slot != SiegeItemSlot.Trinket).GroupBy(i => i.Line))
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

        // What a hero can add up to stays inside the caps, and a full set of the best costs more than a run pays.
        [Test]
        public void TheBestSets_StayWithinTheirMeans()
        {
            float Most(Func<SiegeStats, float> stat) => SiegeInventory.Places.Sum(slot => SiegeItemCatalog.All.Where(i => i.Slot == slot).Max(i => stat(i.Stats)));
            Assert.LessOrEqual(Most(s => s.Armour), SiegeHero.MaxArmour);
            Assert.LessOrEqual(Most(s => s.CooldownReduction), SiegeHero.MaxCooldownReduction);
            int cheapestFull = SiegeInventory.Places.Sum(slot => SiegeItemCatalog.All.Where(i => i.Slot == slot && (i.Tier == 3 || slot == SiegeItemSlot.Trinket)).Min(i => i.Price));
            Assert.Greater(cheapestFull, 5500);
            Debug.Log($"[report] full tier 3 set from {cheapestFull} gold; most armour {Most(s => s.Armour):P0}, cooldown {Most(s => s.CooldownReduction):P0}, LMB {Most(s => s.AttackDamage):P0}, ability {Most(s => s.AbilityDamage):P0}, attack speed {Most(s => s.AttackSpeed):P0}, health {Most(s => s.Health)}");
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
            Assert.AreEqual(health + plate.Stats.Health, me.Max, 0.01f);
            Assert.AreEqual(plate.Stats.Armour, hero.Stats.Armour, 0.0001f);

            Buy(plate3); // skipping a tier: still only the difference
            Assert.AreEqual(2000 - plate3.Price, hero.Gold);
            Assert.AreEqual(health + plate3.Stats.Health, me.Max, 0.01f);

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
            int Worth() => hero.Gold + Enumerable.Range(0, SiegeInventory.Places.Length).Sum(i => hero.Items.At(i)?.SellValue ?? 0);
            int worth = Worth(), trades = 0;
            for (int i = 0; i < 4000; i++)
            {
                string before = Worn;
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
