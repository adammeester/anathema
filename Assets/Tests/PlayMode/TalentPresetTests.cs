using System.Collections.Generic;
using Anathema.Upgrades;
using NUnit.Framework;
using UnityEngine;

namespace Anathema.Tests
{
    // Saved builds: what is kept, what the talent library asks before losing changes, and what may be loaded mid-match.
    public class TalentPresetTests
    {
        const string Varkesh = "Varkesh", Vael = "Vael";
        static readonly string[] Keys = { "Anathema.Presets.Varkesh", "Anathema.Presets.Vael", "Anathema.Talents.Varkesh",
            "Anathema.Presets.OrkNob", "Anathema.Presets.Psyker", "Anathema.Talents.OrkNob" };
        readonly Dictionary<string, object> before = new Dictionary<string, object>();
        TalentTree tree;
        int a, b, twoRows;

        // The player's own presets are set aside and put back.
        [SetUp]
        public void SetUp()
        {
            before.Clear();
            foreach (string k in Keys)
            {
                if (!PlayerPrefs.HasKey(k)) continue;
                before[k] = k.Contains("Presets") ? (object)PlayerPrefs.GetString(k) : PlayerPrefs.GetInt(k);
                PlayerPrefs.DeleteKey(k);
            }
            TalentPresets.Reload();
            tree = TalentTrees.For(Varkesh);
            a = tree.ToMask(new TalentBuild(0, 0, 0, 0));
            b = tree.ToMask(new TalentBuild(1, 1, 0, 0));       // one change from a: a gun and its talent
            twoRows = tree.ToMask(new TalentBuild(1, 1, 1, 0));
        }

        [TearDown]
        public void TearDown()
        {
            foreach (string k in Keys)
            {
                PlayerPrefs.DeleteKey(k);
                if (!before.TryGetValue(k, out object v)) continue;
                if (v is string s) PlayerPrefs.SetString(k, s);
                else PlayerPrefs.SetInt(k, (int)v);
            }
            PlayerPrefs.Save();
            TalentPresets.Reload();
        }

        [Test]
        public void OriginalBuildsAndPresetsAreReadUntilSuperseded()
        {
            PlayerPrefs.SetInt(Keys[5], a);
            PlayerPrefs.SetString(Keys[3], "{\"presets\":[{\"name\":\"Legacy\",\"mask\":" + a + "}]}");
            Assert.AreEqual(a, SavedBuilds.Load(Varkesh));
            Assert.AreEqual("Legacy", TalentPresets.For(Varkesh)[0].name);
            SavedBuilds.Save(Varkesh, b);
            TalentPresets.Delete(Varkesh, 0);
            TalentPresets.Reload();
            Assert.AreEqual(b, SavedBuilds.Load(Varkesh));
            Assert.IsEmpty(TalentPresets.For(Varkesh));
        }

        [Test]
        public void Presets_SurviveARestart_PerChampion()
        {
            Assert.AreEqual(0, TalentPresets.Add(Varkesh, "  Anti   heal ", a));
            Assert.AreEqual(1, TalentPresets.Add(Varkesh, "", b));
            TalentPresets.Reload();
            Assert.AreEqual(2, TalentPresets.For(Varkesh).Count);
            Assert.AreEqual("Anti heal", TalentPresets.For(Varkesh)[0].name);
            Assert.AreEqual(a, TalentPresets.For(Varkesh)[0].mask);
            Assert.AreEqual(tree.Roots[1].Name, TalentPresets.For(Varkesh)[1].name);
            Assert.IsEmpty(TalentPresets.For(Vael));

            TalentPresets.Delete(Varkesh, 0);
            TalentPresets.Reload();
            Assert.AreEqual(b, TalentPresets.For(Varkesh)[0].mask);
        }

        [Test]
        public void Presets_RefuseWhatIsNotABuild_AndStopAtTheLimit()
        {
            Assert.AreEqual(-1, TalentPresets.Add(Varkesh, "x", 0));
            for (int i = 0; i < TalentPresets.MaxPerChampion; i++) Assert.AreEqual(i, TalentPresets.Add(Varkesh, "", a));
            Assert.AreEqual(-1, TalentPresets.Add(Varkesh, "", a));
            var names = new HashSet<string>();
            foreach (var p in TalentPresets.For(Varkesh))
            {
                Assert.IsTrue(names.Add(p.name), p.name);
                Assert.That(p.name.Length, Is.InRange(1, TalentPresets.MaxNameLength));
            }
        }

        [Test]
        public void UnreadableOrOutdatedPresets_DoNotBreakTheScreen()
        {
            PlayerPrefs.SetString(Keys[1], "{not json");
            PlayerPrefs.SetString(Keys[0], "{\"presets\":[{\"name\":\"Old\",\"mask\":3}]}");
            TalentPresets.Reload();
            Assert.IsEmpty(TalentPresets.For(Vael));
            Assert.AreEqual(1, TalentPresets.For(Varkesh).Count);
            Assert.IsFalse(TalentPresets.IsUsable(Varkesh, TalentPresets.For(Varkesh)[0]));
            var screen = new TalentScreen();
            screen.Open(Varkesh, 0, true);
            Assert.IsFalse(screen.LoadPreset(3));
            var library = new TalentLibrary();
            library.Open(Varkesh);
            library.SelectPreset(0);
            Assert.IsTrue(tree.IsValid(library.DraftMask));
            Assert.IsFalse(library.Dirty, "nothing was changed yet");
            library.Save();
            Assert.IsTrue(TalentPresets.IsUsable(Varkesh, TalentPresets.For(Varkesh)[0]));
        }

        [Test]
        public void Loading_AnyPresetBeforeRoundOne_OneRowBetweenRounds()
        {
            var screen = new TalentScreen();
            screen.Open(Varkesh, 0, true);
            Assert.IsTrue(screen.LoadPreset(twoRows));
            Assert.AreEqual(twoRows, screen.DraftMask);

            screen.Open(Varkesh, a, false);
            Assert.IsFalse(screen.LoadPreset(twoRows));
            Assert.AreEqual(a, screen.DraftMask);
            Assert.IsTrue(screen.LoadPreset(b));
            Assert.AreEqual(b, screen.DraftMask);
            Assert.IsTrue(screen.CanLoad(a), "measured from the build being played, not the one on screen");
        }

        [Test]
        public void SelectedPreset_FollowsTheBuildOnScreen()
        {
            TalentPresets.Add(Varkesh, "One", a);
            TalentPresets.Add(Varkesh, "Two", b);
            var screen = new TalentScreen();
            screen.Open(Varkesh, 0, true);
            screen.LoadPreset(b);
            Assert.AreEqual(1, screen.SelectedPreset);
            screen.LoadPreset(a);
            Assert.AreEqual(0, screen.SelectedPreset);
            screen.LoadPreset(twoRows);
            Assert.AreEqual(-1, screen.SelectedPreset);
            foreach (string icon in new[] { "@load", "@check" }) Assert.IsNotNull(new TalentTreeView().Icon(null, icon), icon);
        }

        [Test]
        public void Library_AsksBeforeLosingChanges()
        {
            TalentPresets.Add(Varkesh, "One", a);
            TalentPresets.Add(Varkesh, "Two", b);
            var library = new TalentLibrary();
            library.Open(Varkesh);
            library.SelectPreset(0);
            Assert.IsFalse(library.Dirty);

            library.DraftName = "Uno";
            library.SelectPreset(1);
            Assert.IsTrue(library.AskingToSave);
            Assert.AreEqual(0, library.Selected);
            library.Answer(false);
            Assert.AreEqual(1, library.Selected);
            Assert.AreEqual("One", TalentPresets.For(Varkesh)[0].name);

            library.DraftName = "Dos";
            library.SelectChampion(Vael);
            Assert.AreEqual(Varkesh, library.Character);
            library.Answer(true);
            Assert.AreEqual(Vael, library.Character);
            Assert.AreEqual("Dos", TalentPresets.For(Varkesh)[1].name);
            Assert.AreEqual(b, TalentPresets.For(Varkesh)[1].mask);

            library.RequestClose(); // nothing selected: nothing to ask
            Assert.IsFalse(library.IsOpen);
        }

        [Test]
        public void Library_SavesNewCopiesAndDeletes()
        {
            var library = new TalentLibrary();
            library.Open(Varkesh);
            library.DraftName = "Mine";
            library.Save();
            Assert.AreEqual(0, library.Selected);
            library.SaveCopy();
            Assert.AreEqual(1, library.Selected);
            Assert.AreEqual(2, TalentPresets.For(Varkesh).Count);
            library.Delete();
            Assert.AreEqual(-1, library.Selected);
            Assert.AreEqual("Mine", TalentPresets.For(Varkesh)[0].name);
        }
    }
}
