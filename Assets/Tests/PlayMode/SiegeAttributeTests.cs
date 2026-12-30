using System;
using System.Collections.Generic;
using System.Linq;
using Anathema.Combat;
using Anathema.Net;
using Anathema.Siege;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Anathema.Tests
{
    // Strength, Agility and Intelligence during a Siege run: what levels give each kind of hero, and the ranks ability points
    // buy. On champions outside any session, but for the last test. Keys, clicks and a second machine aren't covered.
    public class SiegeAttributeTests
    {
        const int Strength = 0, Agility = 1, Intelligence = 2;

        readonly List<GameObject> spawned = new List<GameObject>();

        static string KeyOf(CharacterSelectView.CharacterInfo info) => info.prefabPath.Substring(info.prefabPath.LastIndexOf('_') + 1);
        static string[] Champions => Array.ConvertAll(CharacterSelectView.Roster, KeyOf);

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in spawned) if (go != null) Object.DestroyImmediate(go);
            spawned.Clear();
        }

        GameObject Champion(string name)
        {
            GameObject go = Object.Instantiate(Resources.Load<GameObject>(CharacterSelectView.Roster[Array.IndexOf(Champions, name)].prefabPath));
            spawned.Add(go);
            return go;
        }

        SiegeHero Hero(string champion) => Champion(champion).AddComponent<SiegeHero>();

        static void SetLevel(SiegeHero hero, int level)
        {
            int xp = 0;
            for (int i = 1; i < level; i++) xp += SiegeLevels.Cost(i);
            if (xp > hero.Xp) hero.Award(0f, xp - hero.Xp);
            Assert.AreEqual(level, hero.Level);
        }

        static void AreEqual(SiegeStats expected, SiegeStats actual, string message)
        {
            foreach (SiegeStatKind kind in SiegeStatKind.All) Assert.AreEqual(kind.Of(expected), kind.Of(actual), 0.0001f, $"{message}: {kind.Name}");
        }

        // --- What each is worth ---------------------------------------------------------------------------------------------

        [Test]
        public void EachAttribute_RaisesItsOwnNumberAndNoOther()
        {
            AreEqual(new SiegeStats { Health = 40f }, SiegeAttributes.Worth(Strength, 10), "Strength");
            AreEqual(new SiegeStats { AttackSpeed = 0.15f }, SiegeAttributes.Worth(Agility, 10), "Agility");
            AreEqual(new SiegeStats { AbilityDamage = 0.15f }, SiegeAttributes.Worth(Intelligence, 10), "Intelligence");
        }

        // --- Growth -----------------------------------------------------------------------------------------------------------

        [Test]
        public void EveryChampion_HasAPrimaryAttribute_AndItGrowsTwiceAsFast([ValueSource(nameof(Champions))] string champion)
        {
            SiegeAttribute primary = SiegeRankTable.For(champion).Primary;
            Assert.AreNotEqual(SiegeAttribute.None, primary, $"\"primary\" in SiegeRanks/{champion}.json");
            SiegeHero hero = Hero(champion);
            Assert.AreEqual(primary, hero.Primary, "the player's object and the champion select name the same");

            SetLevel(hero, 11);
            int S(SiegeAttribute a) => a == primary ? 20 : 10;
            var due = new SiegeStats
            {
                Health = 50f + 4f * S(SiegeAttribute.Strength),
                AttackDamage = primary == SiegeAttribute.Agility ? 0.45f : 0.5f,
                AttackSpeed = 0.015f * S(SiegeAttribute.Agility),
                AbilityDamage = 0.015f * S(SiegeAttribute.Intelligence)
            };
            AreEqual(due, hero.Stats, champion);
        }

        [Test]
        public void AtLevelOne_AHeroIsTheArenasChampion([ValueSource(nameof(Champions))] string champion)
        {
            float own = Champion(champion).GetComponent<Health>().Max;
            SiegeHero hero = Hero(champion);
            Assert.AreEqual(1, hero.Level);
            AreEqual(default, hero.Stats, champion);
            Assert.AreEqual(own, hero.GetComponent<Health>().Max, 0.001f);
            Assert.AreEqual(1f, hero.AttackSpeedMultiplier, 0.0001f);
        }

        // --- Ranks ------------------------------------------------------------------------------------------------------------

        static int Slot(int attribute) => SiegeAttributes.SlotOf(attribute);
        static bool Learn(SiegeHero hero, int attribute, int rank) => hero.ServerLearn(SiegeRanks.Request(Slot(attribute), rank));

        // A hero of this level whose abilities have all their ranks, which is when attributes are for sale.
        SiegeHero Maxed(string champion, int level)
        {
            SiegeHero hero = Hero(champion);
            SetLevel(hero, level);
            hero.GrantRanks();
            return hero;
        }

        [Test]
        public void Attributes_OpenOnlyOnceEveryAbilityIsAtItsHighestRank([ValueSource(nameof(Champions))] string champion)
        {
            SiegeHero hero = Hero(champion);
            SetLevel(hero, 33); // more points than the abilities can take, and still below the limit of an Agility hero's own attack speed
            int spent = 0;
            for (int slot = 0; slot < SiegeRanks.Count; slot++)
                while (hero.HasSlot(slot) && hero.RankOf(slot) < hero.MaxRankOf(slot))
                {
                    foreach (int attribute in new[] { Strength, Agility, Intelligence })
                    {
                        Assert.IsFalse(hero.CanLearn(Slot(attribute)), $"open after {spent} points");
                        Assert.IsFalse(Learn(hero, attribute, 1), $"sold after {spent} points");
                    }
                    Assert.IsTrue(hero.ServerLearn(SiegeRanks.Request(slot, hero.RankOf(slot) + 1)));
                    spent++;
                }
            Assert.AreEqual(champion == "Bullgryn" ? 22 : 27, spent, "his F takes no ranks");
            foreach (int attribute in new[] { Strength, Agility, Intelligence }) Assert.IsTrue(hero.CanLearn(Slot(attribute)));
        }

        [Test]
        public void ARank_CostsAPoint_AndNeedsNoHeroLevel()
        {
            SiegeHero hero = Maxed("Psyker", 27);
            Assert.AreEqual(0, hero.Points, "the abilities have taken them all");
            Assert.IsFalse(Learn(hero, Intelligence, 1));
            SetLevel(hero, 32);
            for (int rank = 1; rank <= 5; rank++) // all on the same one
            {
                Assert.AreEqual(6 - rank, hero.Points);
                Assert.IsTrue(Learn(hero, Intelligence, rank), $"rank {rank}");
                Assert.AreEqual(rank, hero.RankOf(Slot(Intelligence)));
            }
            Assert.IsFalse(hero.CanLearn(Slot(Intelligence)));
        }

        [Test]
        public void ARank_AddsItsPointsAndNothingElse()
        {
            SiegeHero hero = Maxed("Psyker", 31);
            SiegeStats before = hero.Stats;
            Assert.AreEqual(30, hero.PointsOf(Strength));
            Assert.AreEqual(60, hero.PointsOf(Intelligence));
            foreach (int attribute in new[] { Strength, Agility, Intelligence }) Assert.IsTrue(Learn(hero, attribute, 1));
            Assert.IsTrue(Learn(hero, Strength, 2));
            AreEqual(before + new SiegeStats { Health = 32f, AttackSpeed = 0.03f, AbilityDamage = 0.06f }, hero.Stats, "after four ranks");
            AreEqual(hero.Stats, hero.Grown, "there is no equipment");
            Assert.AreEqual(38, hero.PointsOf(Strength));
            Assert.AreEqual(32, hero.PointsOf(Agility));
            Assert.AreEqual(64, hero.PointsOf(Intelligence));
        }

        [Test]
        public void ARequest_ThatIsLateRepeatedOrWrong_DoesNothing()
        {
            SiegeHero hero = Maxed("OrkNob", 29);
            Assert.IsTrue(Learn(hero, Agility, 1));
            Assert.IsFalse(Learn(hero, Agility, 1), "the same request twice");
            Assert.IsFalse(Learn(hero, Agility, 3), "a rank skipped");
            Assert.IsFalse(Learn(hero, Agility, 0));
            Assert.IsFalse(Learn(hero, SiegeAttributes.Count, 1), "a fourth attribute");
            Assert.AreEqual(1, hero.RankOf(Slot(Agility)));

            // Without a point left, not even an open rank.
            Assert.IsTrue(Learn(hero, Agility, 2));
            Assert.AreEqual(0, hero.Points);
            Assert.IsFalse(Learn(hero, Strength, 1), "bought without a point");
        }

        static void Wear(SiegeHero hero, params int[] items)
        {
            hero.Items.Set(null);
            foreach (int id in items) hero.Items.Put(hero.Items.DealFor(SiegeItemCatalog.Get(id)).Place, id);
            hero.Refresh();
        }

        // The most attack speed there is to wear: the fastest item in every place, one unique among them.
        static readonly int[] Fastest = { SiegeItemCatalog.TempestBlade, SiegeItemCatalog.BoneKingsCrown, SiegeItemCatalog.WindrunnersLeathers, SiegeItemCatalog.RiposteGauntlets };

        // Every level there is and every point put into Agility stop short of the limit; it takes equipment on top.
        [Test]
        public void AttackSpeedLimit_IsOutOfReach_WithoutEquipment([ValueSource(nameof(Champions))] string champion)
        {
            SiegeHero hero = Maxed(champion, 29);
            bool agile = hero.Primary == SiegeAttribute.Agility;
            float own = SiegeAttributes.MaxGrownAttackSpeed(hero.Primary);
            Assert.IsTrue(hero.CanLearn(Slot(Agility)), "there is still something to buy when ranks open");
            for (int level = 29; level <= SiegeLevels.MaxLevel; level++)
            {
                SetLevel(hero, level);
                while (hero.CanLearn(Slot(Agility))) Assert.IsTrue(Learn(hero, Agility, hero.RankOf(Slot(Agility)) + 1));
            }
            Assert.AreEqual(own, hero.Stats.AttackSpeed, 0.0001f);
            Assert.Less(own, SiegeHero.MaxAttackSpeed - 0.2f);
            if (!agile) Assert.Less(own, SiegeHero.MaxAttackSpeed * 0.5f, "not even close by itself");
            Assert.Greater(hero.Points, 0);
            Assert.IsFalse(Learn(hero, Agility, hero.RankOf(Slot(Agility)) + 1), "sold a rank that would do nothing");
            Assert.IsTrue(hero.CanLearn(Slot(Strength)));
            StringAssert.Contains(agile ? "at most +100%" : "at most +60%", hero.DescribeNext(Slot(Agility)));

            // What a hero wears without looking for attack speed still leaves one of Strength or Intelligence well short of it.
            int Tier3(string line) => SiegeItemCatalog.All.Single(i => i.Line == line && i.Tier == 3).Id;
            if (!agile)
            {
                Wear(hero, Tier3("sword"), Tier3("helm"), Tier3("plate"), Tier3("gloves"), Tier3("ring_blade"), Tier3("ring_blade"));
                Assert.Less(hero.Stats.AttackSpeed, SiegeHero.MaxAttackSpeed * 0.7f);
                foreach (int without in Fastest)
                {
                    Wear(hero, Fastest.Where(i => i != without).ToArray());
                    Assert.IsFalse(hero.AtMaxAttackSpeed, "without " + SiegeItemCatalog.Get(without).Name);
                }
            }
            Wear(hero, Fastest);
            Assert.IsTrue(hero.AtMaxAttackSpeed);
            Assert.AreEqual(1f + SiegeHero.MaxAttackSpeed, hero.AttackSpeedMultiplier, 0.0001f, "and never past it");
            StringAssert.Contains("limit of +125%", hero.DescribeNext(Slot(Agility)));

            // Taking them off opens nothing that levels had closed.
            Wear(hero);
            Assert.AreEqual(own, hero.Stats.AttackSpeed, 0.0001f);
            Assert.IsFalse(hero.CanLearn(Slot(Agility)));
        }

        [Test]
        public void BoughtStrength_RaisesMaximumHealthWithoutHealing()
        {
            SiegeHero hero = Maxed("KhorneBerserker", 29);
            Health health = hero.GetComponent<Health>();
            health.TakeDamage(80f, null);
            float max = health.Max, current = health.Current;
            Assert.IsTrue(Learn(hero, Strength, 1));
            Assert.IsTrue(Learn(hero, Strength, 2));
            Assert.AreEqual(max + 32f, health.Max, 0.01f);
            Assert.AreEqual(current, health.Current, 0.01f);

            // A level still grants what it adds: 5, and 8 for two points of Strength.
            SetLevel(hero, 30);
            Assert.AreEqual(max + 45f, health.Max, 0.01f);
            Assert.AreEqual(current + 13f, health.Current, 0.01f);
        }

        [Test]
        public void AnotherMachinesCopy_EndsUpWithTheSameValues([ValueSource(nameof(Champions))] string champion)
        {
            SiegeHero server = Maxed(champion, 34), copy = Hero(champion);
            foreach (int attribute in new[] { Strength, Agility, Intelligence, Strength, Strength, Intelligence })
                Assert.IsTrue(Learn(server, attribute, server.RankOf(Slot(attribute)) + 1));
            foreach (int id in new[] { SiegeItemCatalog.Worldsplitter, SiegeItemCatalog.CrownOfBone, SiegeItemCatalog.StarweaversWraps })
                server.Items.Put(server.Items.DealFor(SiegeItemCatalog.Get(id)).Place, id);
            server.Refresh();
            for (int i = 0; i < 2; i++) // it is repeated every few seconds
                copy.Receive(server.Xp, server.Gold, server.Items.ToArray(), server.PackedRanks, server.PackedAttributes);
            for (int i = 0; i < SiegeAttributes.Count; i++)
            {
                Assert.Greater(server.ItemPoints(i), 0);
                Assert.AreEqual(server.PointsOf(i), copy.PointsOf(i));
            }
            Assert.AreEqual(server.Points, copy.Points);
            AreEqual(server.Stats, copy.Stats, champion);
            Assert.AreEqual(server.GetComponent<Health>().Max, copy.GetComponent<Health>().Max, 0.01f);
        }

        [Test]
        public void ManyRanks_FitInTheirNumber()
        {
            var ranks = new int[SiegeRanks.Count + SiegeAttributes.Count];
            ranks[Slot(Strength)] = SiegeAttributes.MaxRank;
            ranks[Slot(Intelligence)] = 45;
            int packed = SiegeAttributes.Pack(ranks);
            Assert.AreEqual(SiegeAttributes.MaxRank, SiegeAttributes.Unpack(packed, Strength));
            Assert.AreEqual(0, SiegeAttributes.Unpack(packed, Agility));
            Assert.AreEqual(45, SiegeAttributes.Unpack(packed, Intelligence));
        }

        [Test]
        public void TheNextRank_IsDescribedByItsNumbers()
        {
            SiegeHero hero = Hero("Psyker");
            Assert.AreEqual("Rank 1: +4 Strength (+16 maximum health). Requires every ability at its highest rank.", hero.DescribeNext(Slot(Strength)));
            SetLevel(hero, 29);
            hero.GrantRanks();
            Assert.AreEqual("Rank 1: +2 Agility (+3% attack speed).", hero.DescribeNext(Slot(Agility)));
            Assert.IsTrue(Learn(hero, Intelligence, 1));
            Assert.AreEqual("Rank 2: +4 Intelligence (+6% ability damage and healing).", hero.DescribeNext(Slot(Intelligence)));
        }
    }
}
