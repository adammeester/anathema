using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Anathema.Abilities;
using Anathema.Abilities.Psyker;
using Anathema.Combat;
using Anathema.Net;
using Anathema.Player;
using Anathema.Siege;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Anathema.Tests
{
    // The Siege upgrade cards that belong to one champion (SiegeBoonCatalog.Champions): that each names a real number of the
    // ability on its card, changes it by what it says with every stack, and leaves nothing behind. Champions stand on their
    // own here, outside any session. How a run hands the cards out is in SiegeRunTests.
    public class SiegeAugmentTests
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;

        readonly List<GameObject> spawned = new List<GameObject>();
        int nextEnemy;

        static string KeyOf(CharacterSelectView.CharacterInfo info) => info.prefabPath.Substring(info.prefabPath.LastIndexOf('_') + 1);
        static string[] Champions => Array.ConvertAll(CharacterSelectView.Roster, KeyOf);

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in spawned) if (go != null) Object.DestroyImmediate(go);
            spawned.Clear();
            SiegeEnemy.All.Clear();
        }

        GameObject Champion(string name)
        {
            GameObject go = Object.Instantiate(Resources.Load<GameObject>(CharacterSelectView.Roster[Array.IndexOf(Champions, name)].prefabPath));
            spawned.Add(go);
            return go;
        }

        // With its abilities' own numbers in place and every rank at 1, which leaves them as they are.
        IEnumerator Hero(string name, Action<SiegeHero, SiegeBoons> ready)
        {
            GameObject go = Champion(name);
            yield return null;
            var boons = go.AddComponent<SiegeBoons>();
            var hero = go.AddComponent<SiegeHero>();
            hero.GrantRanks(1);
            ready(hero, boons);
        }

        static IEnumerable<SiegeBoon> CardsOf(string champion) => SiegeBoonCatalog.All.Where(b => b.Champion == champion);
        static Ability On(GameObject go, string type) => go.GetComponents<Ability>().FirstOrDefault(a => a.GetType().Name == type);
        static float Read(Ability on, string field) => Convert.ToSingle(SiegeRankTable.FindField(on.GetType(), field).GetValue(on));

        // Every number the abilities have, to see that nothing else moved.
        static Dictionary<string, float> Numbers(GameObject go)
        {
            var all = new Dictionary<string, float>();
            foreach (Ability a in go.GetComponents<Ability>())
                for (Type t = a.GetType(); t != typeof(MonoBehaviour); t = t.BaseType)
                    foreach (FieldInfo f in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                        if (f.IsDefined(typeof(SerializeField)) && (f.FieldType == typeof(float) || f.FieldType == typeof(int)))
                            all[a.GetType().Name + "." + f.Name] = Convert.ToSingle(f.GetValue(a));
            return all;
        }

        // --- The cards ----------------------------------------------------------------------------------------------------

        [Test]
        public void EveryChampion_HasCardsForEveryKey_RareOnes_AndOnesThatRepeat([ValueSource(nameof(Champions))] string champion)
        {
            GameObject go = Champion(champion);
            Assert.AreEqual(champion, CharacterStats.Identify(go));
            SiegeBoon[] cards = CardsOf(champion).ToArray();
            foreach (string slot in go.GetComponents<Ability>().Select(SiegeBoons.SlotOf).Where(s => s == "LMB" || SiegeRanks.IndexOf(s) >= 0).Distinct())
                Assert.IsTrue(cards.Any(c => c.Slot == slot && c.Rarity == SiegeRarity.Common), "nothing common for " + slot);
            Assert.GreaterOrEqual(cards.Count(c => c.Rarity == SiegeRarity.Rare), 3);
            Assert.GreaterOrEqual(cards.Count(c => c.MaxStacks > 1), 7);
        }

        [Test]
        public void EveryCard_NamesANumberOfTheAbilityOnItsKey([ValueSource(nameof(Champions))] string champion)
        {
            GameObject go = Champion(champion);
            foreach (SiegeBoon card in CardsOf(champion))
            {
                Assert.Greater(card.Changes.Count, 0, card.Name);
                for (int i = 0; i < card.Changes.Count; i++)
                {
                    SiegeChange change = card.Changes[i];
                    string what = $"{card.Name}: {change.Ability}.{change.Field}";
                    Ability ability = On(go, change.Ability);
                    Assert.IsNotNull(ability, what + ": no such ability");
                    Assert.IsNotNull(SiegeRankTable.FindField(ability.GetType(), change.Field), what + ": no such field");
                    // The others may belong to what sets the ability off, such as the counter that empowers it.
                    if (i == 0) Assert.AreEqual(card.Slot, SiegeBoons.SlotOf(ability), what);
                    Assert.AreNotEqual(0f, change.Amount, what);
                    if (change.Share) Assert.AreNotEqual(0f, Read(ability, change.Field), what + ": a share of nothing");
                    if (change.IsCooldown) Assert.IsTrue(change.Share && change.Amount < 0f, what + ": a cooldown only ever shrinks by a share");
                }
                Assert.IsFalse(card.Description.Contains("{"), card.Description);
                StringAssert.Contains(card.Changes[0].Share ? "%" : "", card.Description);
            }
        }

        // --- What they do -------------------------------------------------------------------------------------------------

        [UnityTest]
        public IEnumerator EveryCard_ChangesItsNumbers_WithEveryStack_AndNothingElse([ValueSource(nameof(Champions))] string champion)
        {
            foreach (SiegeBoon card in CardsOf(champion))
            {
                SiegeBoons boons = null;
                SiegeHero hero = null;
                yield return Hero(champion, (h, b) => (hero, boons) = (h, b));
                GameObject go = hero.gameObject;
                Dictionary<string, float> own = Numbers(go);
                Dictionary<Ability, float> cooldowns = go.GetComponents<Ability>().ToDictionary(a => a, a => a.RunCooldownScale);
                for (int stack = 1; stack <= card.MaxStacks; stack++)
                {
                    string shown = hero.DescribeCard(card);
                    Assert.IsNotEmpty(shown, card.Name);
                    foreach (string part in shown.Split('\n'))
                    {
                        string[] sides = part.Split('>');
                        Assert.AreEqual(2, sides.Length, part);
                        Assert.IsFalse(sides[0].Trim().EndsWith(" " + sides[1].Trim()), $"{card.Name}, stack {stack}: \"{part}\" shows no change");
                    }
                    boons.Take(card.Id);

                    Dictionary<string, float> now = Numbers(go);
                    foreach (var pair in own)
                    {
                        float expected = pair.Value;
                        foreach (SiegeChange c in card.Changes)
                            if (!c.IsCooldown && c.Ability + "." + c.Field == pair.Key) expected = c.Share ? expected * Mathf.Pow(1f + c.Amount, stack) : expected + c.Amount * stack;
                        Assert.AreEqual(expected, now[pair.Key], 0.0001f + Mathf.Abs(expected) * 0.0005f, $"{card.Name}, stack {stack}: {pair.Key}");
                    }
                    foreach (var pair in cooldowns)
                    {
                        float expected = pair.Value;
                        foreach (SiegeChange c in card.Changes)
                            if (c.IsCooldown && c.Ability == pair.Key.GetType().Name) expected *= Mathf.Pow(1f + c.Amount, stack);
                        Assert.AreEqual(expected, pair.Key.RunCooldownScale, 0.0005f, $"{card.Name}, stack {stack}: cooldown of {pair.Key.GetType().Name}");
                    }
                }

                // The run is over: the champion goes back to what it was.
                Object.DestroyImmediate(hero);
                foreach (var pair in Numbers(go)) Assert.AreEqual(own[pair.Key], pair.Value, 0.0001f + Mathf.Abs(pair.Value) * 0.0005f, $"{card.Name} left {pair.Key} changed");
                foreach (Ability a in go.GetComponents<Ability>()) Assert.AreEqual(1f, a.RunCooldownScale, 0.0005f, $"{card.Name} left the cooldown of {a.GetType().Name} changed");
                Object.DestroyImmediate(go);
            }
        }

        // Ranks and cards improve the same numbers: they multiply, whichever comes first.
        [UnityTest]
        public IEnumerator CardsAndRanks_Combine_InEitherOrder([Values] bool rankFirst)
        {
            SiegeBoon card = CardsOf("GreyKnight").First(c => c.Slot == "RMB" && c.Changes[0].Field == "damage");
            SiegeBoons boons = null;
            SiegeHero hero = null;
            yield return Hero("GreyKnight", (h, b) => (hero, boons) = (h, b));
            Ability smite = On(hero.gameObject, "Smite");
            float own = Read(smite, "damage"), share = SiegeRankTable.For(hero.gameObject).Abilities["Smite"].First(g => g.Field == "damage").Share;

            if (rankFirst) hero.GrantRanks(3);
            boons.Take(card.Id);
            boons.Take(card.Id);
            if (!rankFirst) hero.GrantRanks(3);
            float expected = own * (1f + 2f * share) * Mathf.Pow(1f + card.Changes[0].Amount, 2);
            Assert.AreEqual(expected, Read(smite, "damage"), 0.01f);

            // Applying it all again changes nothing, and what the next rank is said to give is what it gives.
            hero.Refresh();
            Assert.AreEqual(expected, Read(smite, "damage"), 0.01f);
            string next = hero.DescribeNext(SiegeRanks.IndexOf("RMB"));
            hero.GrantRanks(4);
            StringAssert.Contains("> " + SiegeRanks.Value("damage", Read(smite, "damage")), next);
        }

        // The example the whole idea came from: every Forked Lightning is one more enemy struck.
        [UnityTest]
        public IEnumerator ForkedLightning_StrikesOneMoreEnemy_PerStack()
        {
            SiegeBoon card = CardsOf("Psyker").Single(c => c.Changes[0].Field == "maxJumps");
            Assert.Greater(card.MaxStacks, 2);
            SiegeBoons boons = null;
            SiegeHero hero = null;
            yield return Hero("Psyker", (h, b) => (hero, boons) = (h, b));
            var lightning = hero.GetComponent<ChainLightning>();
            int jumps = (int)Read(lightning, "maxJumps");

            var enemies = new List<SiegeEnemy>();
            for (int i = 0; i < jumps + card.MaxStacks + 4; i++)
            {
                SiegeEnemy enemy = SiegeEnemy.Create(++nextEnemy, SiegeEnemyKind.Swarmer, false, hero.transform.position + Vector3.forward * (3f + 2f * i), 100000f, true);
                enemy.enabled = false;
                spawned.Add(enemy.gameObject);
                enemies.Add(enemy);
            }
            MethodInfo strike = typeof(ChainLightning).GetMethod("Strike", Any, null, new[] { typeof(Vector3), typeof(Health) }, null);
            for (int stack = 0; stack <= card.MaxStacks; stack++)
            {
                if (stack > 0) boons.Take(card.Id);
                foreach (SiegeEnemy e in enemies) e.Health.ResetHealth();
                strike.Invoke(lightning, new object[] { hero.transform.position, enemies[0].Health });
                Assert.AreEqual(1 + jumps + stack, enemies.Count(e => e.Health.Current < e.Health.Max), $"struck with {stack} stacks");
            }
        }

        // --- How they are drawn -------------------------------------------------------------------------------------------

        [UnityTest]
        public IEnumerator AnOffer_HoldsTheChampionsOwnCards_AndRepeatsOnesAlreadyTaken([ValueSource(nameof(Champions))] string champion)
        {
            SiegeBoons boons = null;
            yield return Hero(champion, (h, b) => boons = b);
            SiegeBoon taken = CardsOf(champion).First(c => c.MaxStacks >= 3);
            var random = new System.Random(11);
            int Offered()
            {
                int times = 0;
                for (int i = 0; i < 400; i++)
                {
                    int[] cards = SiegeBoonCatalog.Roll(boons, SiegeTuning.BoonChoices, uint.MaxValue, i % 2 == 0, random);
                    Assert.AreEqual(SiegeTuning.BoonChoices, cards.Distinct().Count());
                    foreach (int id in cards) Assert.IsTrue(SiegeBoonCatalog.Get(id).Champion == null || SiegeBoonCatalog.Get(id).Champion == champion, "someone else's card");
                    Assert.GreaterOrEqual(cards.Count(id => SiegeBoonCatalog.Get(id).Champion == champion), SiegeBoonCatalog.OwnCards);
                    if (cards.Contains(taken.Id)) times++;
                }
                return times;
            }

            int before = Offered();
            boons.Take(taken.Id);
            int after = Offered();
            Assert.Greater(before, 10);
            Assert.Greater(after, before * 1.2f, "a card already taken should come up more often");
            while (boons.Count(taken.Id) < taken.MaxStacks) boons.Take(taken.Id);
            Assert.AreEqual(0, Offered(), "offered beyond its limit");
        }
    }
}
