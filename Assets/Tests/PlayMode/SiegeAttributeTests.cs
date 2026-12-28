using System;
using System.Collections.Generic;
using Anathema.Combat;
using Anathema.Net;
using Anathema.Siege;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Anathema.Tests
{
    // Strength, Agility and Intelligence during a Siege run: what levels give each kind of hero. On champions outside any
    // session.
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
    }
}
