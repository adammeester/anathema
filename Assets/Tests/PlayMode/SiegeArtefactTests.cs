using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Anathema.Combat;
using Anathema.Net;
using Anathema.Player;
using Anathema.Siege;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using A = Anathema.Siege.SiegeArtefactTuning;
using C = Anathema.Siege.SiegeItemCatalog;

namespace Anathema.Tests
{
    // The prizes of Siege's duels: six items of the catalogue that no gold buys. A solo run is a hosted session, so what they do
    // is covered as the server does it; what a joined player's machine shows of it needs a joined client.
    public class SiegeArtefactTests : SiegeEventRun
    {
        static readonly SiegeEventKind[] Duels = { SiegeEventKind.Duel, SiegeEventKind.Mirror };
        static SiegeItem Item(int id) => C.Get(id);
        static SiegeTrinkets Effects => Me.GetComponent<SiegeTrinkets>();
        static float Lost(SiegeEnemy enemy) => enemy.Health.Max - enemy.Health.Current;
        int nextEnemy = 9000;

        // Stands where it is put and does nothing.
        SiegeEnemy Enemy(Vector3 offset, float health = 2000f)
        {
            SiegeEnemy enemy = SiegeEnemy.Create(++nextEnemy, SiegeEnemyKind.Swarmer, false, Me.transform.position + offset, health, true);
            enemy.enabled = false;
            return enemy;
        }

        static void MoveTo(Vector3 at)
        {
            var controller = Me.GetComponent<CharacterController>();
            controller.enabled = false;
            at.y = 0.1f;
            Me.transform.position = at;
            controller.enabled = true;
            Physics.SyncTransforms();
        }

        // Held in the first countdown on open ground, wearing these artefacts and nothing else.
        IEnumerator StartWith(params int[] artefacts)
        {
            yield return StartRun();
            SetSiege("StageEnds", float.MaxValue);
            MoveTo(new Vector3(0f, 0f, -9f));
            Me.Health.Invulnerable = false;
            Wear(artefacts);
        }

        static void Wear(params int[] artefacts)
        {
            Hero.Items.Set(null);
            foreach (int id in artefacts) SiegeArtefacts.Give(Hero, id);
            Hero.Changed();
        }

        static IEnumerator Wait(float seconds, float speed = 1f)
        {
            Time.timeScale = speed;
            for (float end = Time.time + seconds; Time.time < end;) yield return null;
            Time.timeScale = 1f;
        }

        static IEnumerator Frames(int count = 3)
        {
            for (int i = 0; i < count; i++) yield return null;
        }

        static void Strike(SiegeEnemy enemy, float damage, bool basic) =>
            enemy.Health.Strike(basic ? Hit.Direct(damage).AsBasic() : Hit.Direct(damage), Me.gameObject);

        // --- The catalogue and the shop ---------------------------------------------------------------------------------------

        // Runs send these numbers and nothing else, so an item's number is its name for good.
        // An item's number is what travels, so whatever is still sold kept the one it had when the artefacts were added.
        [Test]
        public void TheOldNumbers_AreWhatTheyWere_AndArtefactsKeepTheirs()
        {
            foreach (string item in Before.Split(new[] { "; " }, StringSplitOptions.None))
            {
                int space = item.IndexOf(' ');
                Assert.AreEqual(item.Substring(space + 1), C.Get(int.Parse(item.Substring(0, space))).Name);
            }
            CollectionAssert.AreEqual(Enumerable.Range(81, 6), C.All.Where(i => i.Artefact).Select(i => i.Id));
            CollectionAssert.AreEqual(new[] { 81, 82, 83, 84, 85, 86 }, new[] { C.Skybreaker, C.RingOfCommand, C.AnsweringShield, C.HornOfEchoes, C.UndyingMask, C.WellspringOrb });
        }

        const string Before =
            "0 Militia Sword; 3 Ashwood Staff; 6 Iron Helm; 9 Woollen Hood; 12 Iron Plate; 15 Hide Jerkin; 18 Leather Gloves; " +
            "21 Linen Wraps; 24 Garnet Amulet; 27 Silver Pendant; 30 Copper Band; 33 Quartz Ring; 36 Stone Ring; 39 Storm Chime; " +
            "40 Fencer's Token; 41 Sand Glass; 42 Bone Charm; 43 Ember Feather; 44 Keeper's Candle; 45 Lucky Coin; " +
            "46 Swift Anklet; 47 Tempered Sabre; 48 Bound Staff; 49 Lined Helm; 50 Studded Coat; 51 Corded Grips; 52 Twin Locket; " +
            "53 Braided Ring; 54 Thunder Falchion; 55 Sundial Staff; 56 Boneset Helm; 57 Votive Cowl; 58 Votive Mail; " +
            "59 Courier's Coat; 60 Duelling Gauntlets; 61 Ember Locket; 62 Gilded Ring; 63 Thunderstep Anklet; 64 Tempest Blade; " +
            "65 Staff of Hours; 66 Crown of Bone; 67 Vigil Hood; 68 Shrinewarden's Plate; 69 Windrunner's Leathers; " +
            "70 Riposte Gauntlets; 71 Starweaver's Wraps; 72 Phoenix Heart; 73 Ring of Two Paths; 74 Miser's Signet; " +
            "75 Worldsplitter; 76 Endless Hour; 77 Bone King's Crown; 78 Sanctuary Plate; 79 Sunheart; 80 Cometfall Wraps";

        [Test]
        public void EachDuel_HasThreePrizesOfItsOwn()
        {
            Assert.AreEqual(3, SiegeArtefacts.Prizes(SiegeEventKind.Duel).Distinct().Count());
            Assert.AreEqual(3, SiegeArtefacts.Prizes(SiegeEventKind.Mirror).Distinct().Count());
            int[] all = Duels.SelectMany(SiegeArtefacts.Prizes).ToArray();
            CollectionAssert.AreEquivalent(C.All.Where(i => i.Artefact).Select(i => i.Id), all, "one can be won in both duels, or in neither");
            Assert.IsEmpty(SiegeArtefacts.Prizes(SiegeEventKind.Survival));
            Assert.IsEmpty(SiegeArtefacts.Prizes(SiegeEventKind.Farming));
            Assert.AreEqual(Duels.Length, SiegeInventory.Places.Count(p => p == SiegeItemSlot.Artefact), "a place for each");
            foreach (SiegeEventKind duel in Duels)
                foreach (int id in SiegeArtefacts.Prizes(duel))
                {
                    SiegeItem item = Item(id);
                    Assert.AreEqual(Array.IndexOf(Duels, duel) + 1, item.Tier, item.Name);
                    Assert.IsTrue(!item.Built && !item.Basic && !item.Unique && item.Into.Count == 0, item.Name);
                    Assert.IsNotEmpty(item.Effect, item.Name);
                    Assert.IsTrue(SiegeStatKind.All.Any(kind => kind.Of(item.Stats) > 0f), item.Name + " has no numbers");
                    Assert.IsNotNull(Resources.Load<Texture2D>("SiegeItems/" + item.Line), "no picture of " + item.Name);
                    Assert.IsFalse(C.All.Any(i => i != item && i.Line == item.Line), item.Name + " borrows another item's picture");
                }
            foreach (string picture in new[] { "back_artefact", "frame_artefact", "slot_artefact" }) Assert.IsNotNull(Resources.Load<Texture2D>("SiegeItems/" + picture), picture);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator TheShop_HasNothingToDoWithThem()
        {
            yield return StartWith();
            SiegeShop shop = Run.Shop;
            MoveTo(shop.transform.position + shop.transform.forward * 2.4f);
            Hero.TrySpend(Hero.Gold);
            Assert.AreEqual(SiegeRefusal.TooPoor, shop.Check(Hero, 0, out _), "the hero isn't at the counter");
            foreach (SiegeItem item in C.All.Where(i => i.Artefact))
            {
                Assert.AreEqual(SiegeRefusal.NotSold, shop.Check(Hero, item.Id, out _), item.Name);
                game.SiegeSendBuy(item.Id);
                Assert.IsFalse(Hero.Items.Wears(item.Id), item.Name + " was bought for nothing");
            }
            Assert.IsNull(SiegeShop.Advice(Hero), "the merchant recommends something that isn't for sale");
            Hero.Refund(5000);

            // Worn, they are in the way of nothing, count towards nothing, and can't be sold.
            Wear(C.Skybreaker, C.HornOfEchoes);
            int[] worn = Hero.Items.ToArray();
            for (int place = 0; place < SiegeInventory.Size; place++) game.SiegeSendSell(place);
            for (int place = 0; place < SiegeInventory.Size; place++) { game.SiegeSendMove(9, place); game.SiegeSendMove(place, 10); }
            CollectionAssert.AreEqual(worn, Hero.Items.ToArray());
            Assert.AreEqual(5000, Hero.Gold);
            var bare = new SiegeInventory();
            foreach (SiegeItem item in C.All)
            {
                SiegeDeal with = Hero.Items.DealFor(item), without = bare.DealFor(item);
                Assert.AreEqual((without.Refusal, without.Place, without.Cost), (with.Refusal, with.Place, with.Cost), item.Name);
            }
            game.SiegeSendBuy(0);
            Assert.IsTrue(Hero.Items.Wears(0) && Hero.Items.Wears(C.Skybreaker) && Hero.Items.Wears(C.HornOfEchoes));

            // No tab of the shop lists one, whatever number it is opened by.
            var shelf = (List<SiegeItem>)Field("shelf");
            for (int tab = 0; tab <= (int)SiegeItemSlot.Artefact; tab++)
            {
                Call("OpenShopTab", tab);
                Assert.IsNotEmpty(shelf);
                Assert.IsFalse(shelf.Any(i => i.Artefact), "tab " + tab);
            }
        }

        // The tables the panels draw from are written by hand beside the list of places.
        [Test]
        public void ThePanels_HaveACellForEveryPlace()
        {
            object Table(string name) => typeof(NetGame).GetField(name, Any | System.Reflection.BindingFlags.Static).GetValue(null);
            CollectionAssert.AreEquivalent(Enumerable.Range(0, SiegeInventory.Places.Length), (int[])Table("GridPlaces"));
            var cells = (Vector2Int[])Table("SheetCells");
            Assert.AreEqual(SiegeInventory.Places.Length, cells.Length);
            CollectionAssert.AllItemsAreUnique(cells);
            Assert.AreEqual(Enum.GetValues(typeof(SiegeItemSlot)).Length, ((string[])Table("SlotNames")).Length);
        }

        // --- Winning one --------------------------------------------------------------------------------------------------------

        [UnityTest, Timeout(120000)]
        public IEnumerator OneThatIsGiven_TakesAPlaceOfItsOwn()
        {
            yield return StartWith();
            for (int place = 0; place < 9; place++) Hero.Items.Put(place, C.All.First(i => i.Slot == SiegeInventory.Places[place] && i.Basic).Id);
            Hero.Items.Put(4, C.Sunheart); // the unique one
            Hero.Changed();
            float health = Me.Health.Max;
            int[] before = Hero.Items.ToArray();
            SiegeArtefacts.Give(Hero, C.AnsweringShield);
            SiegeArtefacts.Give(Hero, C.AnsweringShield); // once is enough
            Assert.AreEqual(C.AnsweringShield, Hero.Items.At(9).Id);
            Assert.IsNull(Hero.Items.At(10));
            Assert.AreEqual(health + Item(C.AnsweringShield).Stats.Health, Me.Health.Max, 0.01f, "its numbers count at once");
            SiegeArtefacts.Give(Hero, C.UndyingMask);
            Assert.AreEqual(C.UndyingMask, Hero.Items.At(10).Id);
            CollectionAssert.AreEqual(before.Take(9), Hero.Items.ToArray().Take(9), "something came off for them");
            Assert.IsTrue(Hero.Items.At(4).Unique);
            SiegeArtefacts.Give(Hero, C.Skybreaker); // no room: nothing comes off
            SiegeArtefacts.Give(Hero, 0);            // not one of them
            SiegeArtefacts.Give(null, C.Skybreaker);
            CollectionAssert.AreEqual(new[] { C.AnsweringShield, C.UndyingMask }, Hero.Items.ToArray().Skip(9));

            // As another machine is told of it.
            var copy = new SiegeInventory();
            copy.Set(Hero.Items.ToArray());
            Assert.IsTrue(copy.Wears(C.AnsweringShield) && copy.Wears(C.UndyingMask) && copy.Wears(C.Sunheart));
            Assert.AreEqual(Hero.Items.Total.Health, copy.Total.Health);
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator WinningADuel_GivesTheChosenPrize_AndLosingOneGivesAndTakesNothing()
        {
            yield return StartRun();
            yield return IntoEvent(SiegeEventKind.Duel, 7, 1);
            Assert.IsFalse(Hero.Items.ToArray().Any(id => id >= 81), "before the duel is won");
            KillEverything();
            Assert.AreEqual(SiegeEventState.Won, Run.Mine.State);
            Assert.AreEqual(SiegeArtefacts.Prizes(SiegeEventKind.Duel)[1], Hero.Items.At(9)?.Id);
            Assert.IsNull(Hero.Items.At(10));
            yield return WaitFor(() => Run.Stage != SiegeStage.Event, 20f, 8f);

            int[] worn = Hero.Items.ToArray();
            yield return IntoEvent(SiegeEventKind.Mirror, 13, 2);
            Fall(Me);
            yield return WaitFor(() => Run.Stage != SiegeStage.Event, 20f, 8f);
            CollectionAssert.AreEqual(worn, Hero.Items.ToArray(), "a fall changed what is worn");
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator BothDuels_CanBeWon()
        {
            yield return StartRun();
            yield return IntoEvent(SiegeEventKind.Duel, 7, 0);
            KillEverything();
            yield return WaitFor(() => Run.Stage != SiegeStage.Event, 20f, 8f);
            yield return IntoEvent(SiegeEventKind.Mirror, 13, 2);
            KillEverything();
            CollectionAssert.AreEqual(new[] { SiegeArtefacts.Prizes(SiegeEventKind.Duel)[0], SiegeArtefacts.Prizes(SiegeEventKind.Mirror)[2] }, Hero.Items.ToArray().Skip(9));
        }

        // --- What they do -------------------------------------------------------------------------------------------------------

        [UnityTest, Timeout(120000)]
        public IEnumerator Skybreaker_LeapsFromEnemyToEnemy()
        {
            yield return StartWith(C.Skybreaker);
            SiegeStats stats = Item(C.Skybreaker).Stats;
            float strike = A.SkyDamage * (1f + stats.AbilityDamage), leaps = A.SkyStep * 8f + 0.1f;
            // All eight within SiegeReach.Strikes, so only the count ends it (SiegeReachTests has the range).
            var line = Enumerable.Range(0, 8).Select(i => Enemy(Vector3.forward * (1.5f + i * 1.8f))).ToList();
            SiegeEnemy far = Enemy(Vector3.back * 9f);

            Strike(line[0], 10f, basic: false);
            yield return Wait(leaps);
            Assert.AreEqual(0f, line.Skip(1).Sum(Lost), 0.001f, "an ability called it");
            line[0].Health.ResetHealth();

            Strike(line[0], 10f, basic: true);
            yield return Wait(leaps);
            Assert.AreEqual(10f * (1f + stats.AttackDamage) + strike, Lost(line[0]), 0.02f);
            for (int i = 1; i < line.Count; i++) Assert.AreEqual(i < A.SkyStrikes ? strike : 0f, Lost(line[i]), 0.02f, "enemy " + i);
            Assert.AreEqual(0f, Lost(far));
            Assert.AreNotEqual("", Effects.Readout(C.Skybreaker));

            float before = line.Skip(1).Sum(Lost);
            Strike(line[0], 10f, basic: true);
            yield return Wait(leaps);
            Assert.AreEqual(before, line.Skip(1).Sum(Lost), 0.001f, "within the gap");

            // Whoever it kills doesn't count towards the five.
            yield return Wait(A.SkyGap, 4f);
            Assert.AreEqual("", Effects.Readout(C.Skybreaker));
            foreach (SiegeEnemy e in line) e.Health.ResetHealth();
            line[1].Health.TakeDamage(line[1].Health.Current - 1f, null, true);
            line[2].Health.TakeDamage(line[2].Health.Current - 1f, null, true);
            Strike(line[0], 10f, basic: true);
            yield return Wait(leaps);
            Assert.IsTrue(line[1] == null || line[1].Health.IsDead);
            Assert.IsTrue(line[2] == null || line[2].Health.IsDead);
            foreach (int i in new[] { 3, 4, 5, 6 }) Assert.AreEqual(strike, Lost(line[i]), 0.02f, "enemy " + i);
            Assert.AreEqual(0f, Lost(line[7]), 0.001f);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator RingOfCommand_ReachesAllies_AndTwoDoNotAddUp()
        {
            yield return StartWith(C.RingOfCommand);
            SiegeStats stats = Item(C.RingOfCommand).Stats;
            SiegeEnemy enemy = Enemy(Vector3.forward * 3f);
            void Mine(bool reached, string when)
            {
                Assert.AreEqual(reached ? 1f - A.CommandGuard : 1f, Hero.TakenScale(null), 0.001f, when);
                Assert.AreEqual(reached ? 1f + A.CommandSpeed : 1f, Effects.MoveSpeedMultiplier, 0.001f, when);
            }
            Mine(true, "alone");
            Assert.AreEqual(1f + A.CommandSpeed, MovementSim.Gather(Me.gameObject, 1f, 0f).Speed, 0.001f, "the movement step doesn't see it");
            Strike(enemy, 100f, basic: true);
            Strike(enemy, 100f, basic: false);
            Assert.AreEqual((200f + 100f * (stats.AttackDamage + stats.AbilityDamage)) * (1f + A.CommandDamage), Lost(enemy), 0.05f);

            // Another player beside this one, who isn't awake: what the run would have put on them is put there by hand.
            NetPlayer friend = AddFriend(77);
            var theirs = friend.gameObject.AddComponent<SiegeHero>();
            var worn = friend.gameObject.AddComponent<SiegeTrinkets>();
            typeof(SiegeTrinkets).GetField("hero", Any).SetValue(worn, theirs);
            typeof(SiegeTrinkets).GetField("health", Any).SetValue(worn, friend.Health);
            friend.transform.position = Me.transform.position + Vector3.left * (A.CommandRadius - 1f);
            Assert.AreEqual((1f + A.CommandSpeed, 1f + A.CommandDamage), (worn.MoveSpeedMultiplier, worn.DealtScale), "an ally within reach");
            theirs.Items.Put(9, C.RingOfCommand);
            Mine(true, "two rings");
            Assert.AreEqual((1f + A.CommandSpeed, 1f + A.CommandDamage), (worn.MoveSpeedMultiplier, worn.DealtScale), "two rings");
            Wear();
            Mine(true, "an ally's ring");
            friend.transform.position = Me.transform.position + Vector3.left * (A.CommandRadius + 1f);
            Mine(false, "out of reach");
            friend.transform.position = Me.transform.position;
            Fall(friend);
            Mine(false, "its wearer has fallen");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator AnsweringShield_SendsAHitBack()
        {
            yield return StartWith(C.AnsweringShield);
            SiegeEnemy enemy = Enemy(Vector3.forward * 4f);
            float would = 40f * (1f - Item(C.AnsweringShield).Stats.Armour), full = Me.Health.Current;
            Me.Health.TakeDamage(40f, enemy.gameObject, true);
            yield return Frames();
            Assert.AreEqual(full, Me.Health.Current, 0.001f);
            Assert.AreEqual(would * A.AnswerTimes, Lost(enemy), 0.02f);
            Assert.AreNotEqual("", Effects.Readout(C.AnsweringShield));

            Me.Health.TakeDamage(40f, enemy.gameObject, true);
            yield return Frames();
            Assert.AreEqual(full - would, Me.Health.Current, 0.02f, "within the gap");
            Assert.AreEqual(would * A.AnswerTimes, Lost(enemy), 0.02f);

            yield return Wait(A.AnswerGap, 8f);
            float now = Me.Health.Current;
            Me.Health.TakeDamage(20f, null, true); // from nobody it can strike
            Me.Health.TakeDamage(20f, enemy.gameObject, true);
            yield return Frames();
            Assert.AreEqual(now - would * 0.5f, Me.Health.Current, 0.02f, "one hit each time");
            Assert.AreEqual(would * A.AnswerTimes, Lost(enemy), 0.02f);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator HornOfEchoes_RepeatsAbilitiesAndHealing()
        {
            yield return StartWith(C.HornOfEchoes);
            float raised = 1f + Item(C.HornOfEchoes).Stats.AbilityDamage, after = A.EchoSeconds + 0.15f;
            SiegeEnemy struck = Enemy(Vector3.forward * 3f), beside = Enemy(Vector3.forward * 5.5f), away = Enemy(Vector3.forward * 12f);
            Strike(struck, 100f, basic: true);
            yield return Wait(after);
            Assert.AreEqual(100f, Lost(struck), 0.02f, "LMB isn't repeated");
            Assert.AreEqual(0f, Lost(beside));
            struck.Health.ResetHealth();

            // All of the second counts, and it comes down around whoever had the most of it.
            Strike(struck, 60f, basic: false);
            Strike(away, 50f, basic: false);
            yield return Wait(A.EchoSeconds * 0.5f);
            Strike(struck, 40f, basic: false);
            Assert.AreEqual(100f * raised, Lost(struck), 0.02f, "too early");
            Assert.AreEqual(0f, Lost(beside), "too early");
            yield return Wait(after - A.EchoSeconds * 0.5f);
            Assert.AreEqual(100f * raised * (1f + A.EchoShare), Lost(struck), 0.05f);
            Assert.AreEqual(100f * raised * A.EchoShare, Lost(beside), 0.05f);
            Assert.AreEqual(50f * raised, Lost(away), 0.02f);
            yield return Wait(after * 2f);
            Assert.AreEqual(100f * raised * A.EchoShare, Lost(beside), 0.05f, "an echo of the echo");

            // And healing.
            Me.Health.TakeDamage(50f, null, true);
            float hurt = Me.Health.Current;
            Healing.Apply(Me.Health, 10f, Me.gameObject);
            float healed = Me.Health.Current - hurt;
            Assert.Greater(healed, 9.9f);
            yield return Wait(after);
            Assert.AreEqual(hurt + healed * (1f + A.EchoShare), Me.Health.Current, 0.05f);
            yield return Wait(after);
            Assert.AreEqual(hurt + healed * (1f + A.EchoShare), Me.Health.Current, 0.05f, "an echo of the echo");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator UndyingMask_SavesItsWearer_OncePerWave()
        {
            yield return StartWith(C.UndyingMask);
            SiegeEnemy near = Enemy(Vector3.forward * 3f), away = Enemy(Vector3.forward * (A.MaskRadius + 5f));
            float from = Vector3.Distance(near.transform.position, Me.transform.position);
            yield return Frames(); // it is made ready by the hero's next step
            Me.Health.TakeDamage(5000f, near.gameObject, true);
            yield return Frames();
            Assert.IsFalse(Me.Health.IsDead);
            Assert.AreEqual(A.MaskHealth, Me.Health.Normalized, 0.01f);
            Assert.AreEqual(A.MaskDamage, Lost(near), 0.02f);
            Assert.AreEqual(0f, Lost(away));
            Assert.AreEqual("USED", Effects.Readout(C.UndyingMask));
            Me.Health.TakeDamage(5000f, near.gameObject, true);
            Assert.AreEqual(A.MaskHealth, Me.Health.Normalized, 0.01f, "it isn't immune after it");
            yield return Wait(0.6f);
            Assert.Greater(Vector3.Distance(near.transform.position, Me.transform.position), from + A.MaskThrow * 0.6f, "it wasn't thrown back");

            // Every wave makes it ready again, and only a wave.
            SetSiege("StageEnds", 0f);
            yield return WaitFor(() => Run.Stage == SiegeStage.Wave);
            SetSiege("StageEnds", float.MaxValue);
            Assert.AreEqual("", Effects.Readout(C.UndyingMask));
            yield return Wait(Health.LastStandSeconds, 2f);
            Me.Health.TakeDamage(5000f, null, true);
            yield return Frames();
            Assert.AreEqual(A.MaskHealth, Me.Health.Normalized, 0.01f, "the second wave");
            Wear();
            Wear(C.UndyingMask); // taking it off and putting it back changes nothing
            yield return Wait(Health.LastStandSeconds + 0.1f, 2f);
            Me.Health.TakeDamage(5000f, null, true);
            Assert.IsTrue(Me.Health.IsDead, "twice in one wave");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator WellspringOrb_ThrowsSparks_ForEnergySpent()
        {
            yield return StartWith(C.WellspringOrb);
            float raised = 1f + Item(C.WellspringOrb).Stats.AbilityDamage, spark = A.SparkDamage * raised;
            SiegeEnemy near = Enemy(Vector3.forward * 3f), next = Enemy(Vector3.forward * 5f), away = Enemy(Vector3.forward * (A.SparkRadius + 4f));
            Me.Health.TakeDamage(60f, null, true);
            float hurt = Me.Health.Current;
            var energy = Me.GetComponent<Energy>();
            energy.Restore(100f);
            yield return Frames();
            Assert.AreEqual(0f, Lost(near), "gaining it isn't spending it");
            Assert.IsTrue(energy.TrySpend(35f));
            yield return Wait(A.SparkStep * 3f + 0.1f);
            Assert.AreEqual(spark * 2f, Lost(near), 0.05f);
            Assert.AreEqual(spark, Lost(next), 0.05f);
            Assert.AreEqual(0f, Lost(away));
            Assert.AreEqual(hurt + A.SparkHeal * raised * 3f, Me.Health.Current, 0.05f);

            // What was left over counts towards the next.
            Assert.IsTrue(energy.TrySpend(5f));
            yield return Wait(A.SparkStep + 0.1f);
            Assert.AreEqual(spark * 4f, Lost(near) + Lost(next), 0.05f);

            // An event puts energy aside and gives it back in the same moment (SiegeGame.Refit): nothing was spent.
            float had = energy.Current;
            energy.Clear();
            energy.Restore(had);
            yield return Wait(A.SparkStep * 6f + 0.1f);
            Assert.AreEqual(spark * 4f, Lost(near) + Lost(next), 0.05f);
        }
    }
}
