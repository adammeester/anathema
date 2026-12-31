using System.Collections.Generic;
using System.Linq;
using Anathema.Upgrades;
using NUnit.Framework;
using UnityEngine;

namespace Anathema.Tests
{
    // Every champion's tree is well formed, and the server's rules for what a player may lock in.
    public class TalentTreeTests
    {
        static IEnumerable<string> Champions => TalentTrees.Characters;

        [Test]
        public void EveryChampionOnTheRosterHasATree()
        {
            foreach (var c in Anathema.Net.CharacterSelectView.Roster)
            {
                string key = c.prefabPath.Substring(c.prefabPath.LastIndexOf("Player_") + "Player_".Length);
                Assert.IsNotNull(TalentTrees.For(key), key);
            }
            Assert.AreEqual(Anathema.Net.CharacterSelectView.Roster.Length, TalentTrees.Characters.Count());
        }

        [TestCaseSource(nameof(Champions))]
        public void Tree_UsesEachCatalogBitOnce(string champion)
        {
            var known = UpgradeCatalog.For(champion).Select(d => d.Bit).ToList();
            CollectionAssert.AllItemsAreUnique(known, "catalog bits");
            var used = TalentTrees.For(champion).AllTalents().ToList();
            CollectionAssert.AllItemsAreUnique(used.Select(t => t.Bit));
            foreach (Talent t in used)
            {
                Assert.That(t.Bit, Is.InRange(0, 31), t.Name);
                CollectionAssert.Contains(known, t.Bit, t.Name);
                Assert.IsNotEmpty(t.Text, t.Name);
            }
        }

        [TestCaseSource(nameof(Champions))]
        public void Tree_EveryIconLoads(string champion)
        {
            var view = new TalentTreeView();
            foreach (Talent t in TalentTrees.For(champion).AllTalents())
                Assert.IsNotNull(view.Icon(champion, t.Icon), t.Name + ": " + t.Icon);
        }

        [TestCaseSource(nameof(Champions))]
        public void EveryBuild_SurvivesTheTripThroughAMask(string champion)
        {
            TalentTree tree = TalentTrees.For(champion);
            var seen = new HashSet<int>();
            foreach (TalentBuild b in Builds(tree))
            {
                int mask = tree.ToMask(b);
                Assert.IsTrue(seen.Add(mask));
                Assert.IsTrue(tree.TryParse(mask, out TalentBuild back));
                Assert.AreEqual(b, back);
            }
            Assert.IsTrue(tree.IsValid(tree.DefaultMask));
        }

        [TestCaseSource(nameof(Champions))]
        public void ImpossibleBuilds_AreRefused(string champion)
        {
            TalentTree tree = TalentTrees.For(champion);
            int good = tree.DefaultMask;
            TalentRoot root = tree.Roots[tree.Default.Root];
            TalentRoot other = tree.Roots[(tree.Default.Root + 1) % tree.Roots.Length];
            Assert.IsFalse(tree.IsValid(0));
            Assert.IsFalse(tree.IsValid(-1));
            Assert.IsFalse(tree.IsValid(good | other.Mask), "two weapons");
            Assert.IsFalse(tree.IsValid(good & ~root.Mask | other.Mask), "a talent of another weapon");
            Assert.IsFalse(tree.IsValid(good & ~tree.Row3[tree.Default.Row3].Mask), "an empty row");
        }

        [Test]
        public void BetweenRounds_OnlyOneRowMayChange()
        {
            TalentTree tree = TalentTrees.For("Varkesh");
            int now = tree.ToMask(new TalentBuild(0, 0, 0, 0));
            int weapon = tree.ToMask(new TalentBuild(1, 2, 0, 0)); // a weapon and its talent count as one change
            int twoRows = tree.ToMask(new TalentBuild(0, 0, 1, 1));
            Assert.IsTrue(tree.AllowedChange(now, now, false));
            Assert.IsTrue(tree.AllowedChange(now, weapon, false));
            Assert.IsFalse(tree.AllowedChange(now, twoRows, false));
            Assert.IsTrue(tree.AllowedChange(now, twoRows, true));

            Assert.AreEqual(now, tree.Resolve(now, twoRows, false));
            Assert.AreEqual(now, tree.Resolve(now, 0, false));
            Assert.AreEqual(tree.DefaultMask, tree.Resolve(0, 0, true));
        }

        [Test]
        public void ClickingASecondRow_PutsTheFirstBack()
        {
            var start = new TalentBuild(0, 0, 0, 0);
            Assert.AreEqual(new TalentBuild(0, 0, 0, 2), TalentScreen.OneChange(start, new TalentBuild(1, 1, 1, 2), 3));
            Assert.AreEqual(new TalentBuild(1, 1, 0, 0), TalentScreen.OneChange(start, new TalentBuild(1, 1, 1, 2), 0));
        }

        [Test]
        public void Callout_NamesOnlyWhatIsNew()
        {
            TalentTree tree = TalentTrees.For("Varkesh");
            int before = tree.ToMask(new TalentBuild(0, 0, 0, 0)), after = tree.ToMask(new TalentBuild(0, 0, 0, 1));
            Assert.AreEqual(4, tree.NewCards(0, before).Count);
            CollectionAssert.AreEqual(new[] { tree.Row4[1] }, tree.NewCards(before, after));
            Assert.IsEmpty(tree.NewCards(after, after));
        }

        static IEnumerable<TalentBuild> Builds(TalentTree tree)
        {
            for (int r = 0; r < tree.Roots.Length; r++)
            for (int t = 0; t < tree.Roots[r].Talents.Length; t++)
            for (int a = 0; a < tree.Row3.Length; a++)
            for (int b = 0; b < tree.Row4.Length; b++)
                yield return new TalentBuild(r, t, a, b);
        }
    }
}
