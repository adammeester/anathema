using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Anathema.Abilities;
using Anathema.Abilities.Varkesh;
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
using T = Anathema.Siege.SiegeBoonTuning;

namespace Anathema.Tests
{
    // A Siege run's upgrades, curses and unlocks. The rules need no scene; the effects run on a real champion standing
    // offline among enemies that don't act, and one test goes through a real solo run. Not covered: that a second
    // machine's copy keeps in step, which needs a host and a joined client.
    public class SiegeBoonTests
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
        const uint Everything = uint.MaxValue;

        static readonly string[] Slots = { "LMB", "RMB", "Q", "E", "R", "SPACE", "F", "EX", SiegeBoon.Abilities };
        static readonly string[] PrefNames = { "Unlocks", "BestWave", "Victories", "Champions" };

        readonly List<GameObject> spawned = new List<GameObject>();
        Health me;
        SiegeBoons boons;
        int nextEnemy;
        NetGame game; // only while a test is in a real session

        [SetUp]
        public void SetUp()
        {
            SiegeProfile.Prefix = SiegeDifficultyRuleTests.TestPrefix; // the player's own progress is never touched
            SiegeProfile.Clear();
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            foreach (GameObject go in spawned) if (go != null) Object.DestroyImmediate(go);
            spawned.Clear();
            SiegeProfile.Clear();
            SiegeProfile.Prefix = SiegeProfile.RealPrefix;
        }

        // Leaves a solo run the way SiegeRunTests does, however the test ended.
        [UnityTearDown]
        public IEnumerator LeaveSession()
        {
            if (game == null) yield break;
            game.GetComponent<NetworkManager>().Shutdown();
            yield return null;
            yield return null;
            if (game != null) Object.Destroy(game.gameObject);
            game = null;
            Scene last = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("After siege upgrades " + Time.frameCount));
            yield return SceneManager.UnloadSceneAsync(last);
        }

        // --- The cards ------------------------------------------------------------------------------------------------

        [Test]
        public void EveryCard_IsWellFormed()
        {
            var names = new HashSet<string>();
            for (int i = 0; i < SiegeBoonCatalog.All.Count; i++)
            {
                SiegeBoon boon = SiegeBoonCatalog.All[i];
                Assert.AreEqual(i, boon.Id);
                Assert.AreSame(boon, SiegeBoonCatalog.Get(i));
                Assert.IsTrue(names.Add(boon.Name), "two upgrades are called " + boon.Name);
                CollectionAssert.Contains(Slots, boon.Slot);
                Assert.GreaterOrEqual(boon.MaxStacks, 1);
                Assert.IsNotEmpty(boon.Description);
                Assert.LessOrEqual(boon.Description.Length, 120, boon.Name + ": " + boon.Description);
            }
            Assert.IsNull(SiegeBoonCatalog.Get(-1));
            Assert.IsNull(SiegeBoonCatalog.Get(SiegeBoonCatalog.All.Count));
        }

        [Test]
        public void Roll_GivesDifferentCards_AndKeepsLockedOnesBack()
        {
            var random = new System.Random(1);
            for (int i = 0; i < 500; i++)
            {
                int[] cards = SiegeBoonCatalog.Roll(null, 3, 0u, i % 2 == 0, random);
                Assert.AreEqual(3, cards.Distinct().Count());
                foreach (int id in cards) Assert.AreEqual(0u, SiegeBoonCatalog.Get(id).Unlock, SiegeBoonCatalog.Get(id).Name + " is locked");
            }
            SiegeBoon[] anyone = SiegeBoonCatalog.All.Where(b => b.Champion == null).ToArray();
            int open = anyone.Count(b => b.Unlock == 0);
            Assert.Less(open, anyone.Length);
            Assert.AreEqual(open, SiegeBoonCatalog.Roll(null, 1000, 0u, false, random).Length);
            Assert.AreEqual(anyone.Length, SiegeBoonCatalog.Roll(null, 1000, Everything, false, random).Length);
        }

        [Test]
        public void Roll_ForARare_AlwaysHoldsOne()
        {
            var random = new System.Random(2);
            int without = 0;
            for (int i = 0; i < 300; i++)
            {
                Assert.IsTrue(HoldsRare(SiegeBoonCatalog.Roll(null, 3, 0u, true, random)));
                if (!HoldsRare(SiegeBoonCatalog.Roll(null, 3, 0u, false, random))) without++;
            }
            Assert.Greater(without, 50, "a rare is nothing special if it always comes");

            static bool HoldsRare(int[] cards) => cards.Any(id => SiegeBoonCatalog.Get(id).Rarity == SiegeRarity.Rare);
        }

        [Test]
        public void Roll_FavoursCommons()
        {
            var random = new System.Random(3);
            int rares = 0, total = 0;
            for (int i = 0; i < 2000; i++)
                foreach (int id in SiegeBoonCatalog.Roll(null, 3, Everything, false, random))
                {
                    total++;
                    if (SiegeBoonCatalog.Get(id).Rarity == SiegeRarity.Rare) rares++;
                }
            Assert.That(rares / (float)total, Is.InRange(0.04f, 0.25f));
        }

        [Test]
        public void Stacks_StopAtTheirLimit_AndLeaveTheRoll()
        {
            var go = new GameObject("Upgrades only");
            spawned.Add(go);
            go.AddComponent<Health>();
            SiegeBoons owned = go.AddComponent<SiegeBoons>();
            foreach (SiegeBoon boon in SiegeBoonCatalog.All)
            {
                for (int i = 0; i < boon.MaxStacks + 2; i++) owned.Take(boon.Id);
                Assert.AreEqual(boon.MaxStacks, owned.Count(boon.Id), boon.Name);
                if (boon.Id == 0) CollectionAssert.DoesNotContain(SiegeBoonCatalog.Roll(owned, 1000, Everything, false, new System.Random(4)), 0);
            }
            owned.Take(-1);
            owned.Take(999);
            Assert.AreEqual(SiegeBoonCatalog.All.Sum(b => b.MaxStacks), owned.Taken.Count);
            Assert.IsEmpty(SiegeBoonCatalog.Roll(owned, 3, Everything, false, new System.Random(4)));
        }

        // An upgrade is tied to a key: a champion with nothing on that key must not be offered a dead card, and must still be
        // offered all the others.
        [Test]
        public void EveryChampion_IsOfferedExactlyWhatTheirKeysCanUse()
        {
            foreach (CharacterSelectView.CharacterInfo info in CharacterSelectView.Roster)
            {
                GameObject go = Object.Instantiate(Resources.Load<GameObject>(info.prefabPath));
                try
                {
                    int[] cards = SiegeBoonCatalog.Roll(go.AddComponent<SiegeBoons>(), 1000, Everything, false, new System.Random(5));
                    string champion = CharacterStats.Identify(go);
                    var keys = new HashSet<string>(go.GetComponents<Ability>().Select(SiegeBoons.SlotOf));
                    IEnumerable<int> usable = SiegeBoonCatalog.All.Where(b => b.Champion == null ? b.Slot == SiegeBoon.Abilities || b.Slot == "EX" || keys.Contains(b.Slot) : b.Champion == champion).Select(b => b.Id);
                    CollectionAssert.AreEquivalent(usable, cards, info.prefabPath);
                    foreach (string key in new[] { "LMB", "RMB", "Q", "E", "SPACE" }) CollectionAssert.Contains(keys, key, info.prefabPath);
                }
                finally { Object.DestroyImmediate(go); }
            }
        }

        // --- Curses ------------------------------------------------------------------------------------------------------

        [Test]
        public void Curses_AreDrawnOnceEach_AndLockedOnesStayOut()
        {
            var random = new System.Random(6);
            foreach (uint unlocks in new[] { 0u, Everything })
            {
                uint active = 0;
                int drawn = 0;
                for (int curse; (curse = SiegeCurses.Roll(active, unlocks, random)) >= 0; drawn++)
                {
                    Assert.Less(curse, SiegeCurses.Count);
                    Assert.AreEqual(0u, active & 1u << curse, "drawn twice");
                    Assert.IsNotEmpty(SiegeCurses.Name(curse));
                    Assert.IsNotEmpty(SiegeCurses.Description(curse));
                    active |= 1u << curse;
                }
                if (unlocks == 0) Assert.Less(drawn, SiegeCurses.Count);
                else Assert.AreEqual(SiegeCurses.Count, drawn);
            }
            Assert.AreEqual("", SiegeCurses.Name(-1));
            Assert.AreEqual("", SiegeCurses.Description(SiegeCurses.Count));
        }

        static float[] Values(SiegeModifiers m) =>
            new[] { m.EnemyHealth, m.EnemyDamage, m.EnemySpeed, m.EnemyCount, m.WaveHeal, m.RespawnDelay, m.ShrineDamage };

        [Test]
        public void Curses_Multiply_AndEachHasTwoSides()
        {
            CollectionAssert.AreEqual(Values(SiegeModifiers.None), Values(SiegeCurses.Modifiers(0u)));
            float[] product = Values(SiegeModifiers.None);
            uint all = 0;
            for (int i = 0; i < SiegeCurses.Count; i++)
            {
                all |= 1u << i;
                float[] one = Values(SiegeCurses.Modifiers(1u << i));
                for (int k = 0; k < one.Length; k++) product[k] *= one[k];
                one[4] = 1f / one[4]; // less healing after a wave is the harder side
                Assert.IsTrue(one.Any(v => v > 1.001f), SiegeCurses.Name(i) + " has no drawback");
                Assert.IsTrue(one.Any(v => v < 0.999f), SiegeCurses.Name(i) + " has nothing in return");
            }
            float[] combined = Values(SiegeCurses.Modifiers(all));
            for (int k = 0; k < product.Length; k++) Assert.AreEqual(product[k], combined[k], 0.001f);
            CollectionAssert.AreEqual(combined, Values(SiegeCurses.Modifiers(Everything)), "bits of no curse changed something");
        }

        // --- Unlocks -----------------------------------------------------------------------------------------------------

        [Test]
        public void Profile_RemembersRuns_AndUnlocksEachThingOnce()
        {
            string[] before = PrefNames.Select(n => PlayerPrefs.GetInt(SiegeProfile.RealPrefix + n, -7) + "/" + PlayerPrefs.GetString(SiegeProfile.RealPrefix + n, "-")).ToArray();
            Assert.AreEqual(0u, SiegeProfile.Unlocks);
            Assert.AreEqual(0, SiegeProfile.BestWave);
            Assert.IsTrue(SiegeProfile.Milestones.All(m => !m.Unlocked && m.Name.Length > 0 && m.Requirement.Length > 0));

            Assert.IsEmpty(SiegeProfile.RecordRun(new SiegeRunResult { WavesCleared = 2, Players = 1, Champion = "A" }));
            Assert.AreEqual(3, SiegeProfile.BestWave);

            // Fell on wave 6, past the first boss.
            Assert.AreEqual(2, SiegeProfile.RecordRun(new SiegeRunResult { WavesCleared = 5, BossesKilled = 1, Players = 1, Champion = "B" }).Count);
            Assert.AreEqual(SiegeProfile.FirstBoss | SiegeProfile.WaveSix, SiegeProfile.Unlocks);

            // A worse run afterwards takes nothing away.
            Assert.IsEmpty(SiegeProfile.RecordRun(new SiegeRunResult { WavesCleared = 0, Players = 2, Champion = "B" }));
            Assert.AreEqual(6, SiegeProfile.BestWave);
            Assert.AreEqual(0, SiegeProfile.Victories);

            // A won co-op run without curses, on a third champion, with the shrine nearly gone.
            var win = new SiegeRunResult { Won = true, WavesCleared = SiegeTuning.WaveCount, BossesKilled = 3, Players = 3, Champion = "C", ShrineShare = 0.1f };
            SiegeProfile.RecordRun(win);
            Assert.AreEqual(1, SiegeProfile.Victories);
            Assert.AreEqual(SiegeTuning.WaveCount, SiegeProfile.BestWave);
            Assert.AreEqual(0u, SiegeProfile.Unlocks & (SiegeProfile.SoloVictory | SiegeProfile.CursedVictory | SiegeProfile.StrongShrine));
            Assert.AreEqual(SiegeProfile.Victory | SiegeProfile.Champions | SiegeProfile.WaveEight,
                SiegeProfile.Unlocks & (SiegeProfile.Victory | SiegeProfile.Champions | SiegeProfile.WaveEight));

            win.Players = 1;
            win.Curses = 2;
            win.ShrineShare = 0.8f;
            Assert.AreEqual(3, SiegeProfile.RecordRun(win).Count);
            Assert.IsTrue(SiegeProfile.Milestones.All(m => m.Unlocked));
            Assert.IsEmpty(SiegeProfile.RecordRun(win));

            string[] after = PrefNames.Select(n => PlayerPrefs.GetInt(SiegeProfile.RealPrefix + n, -7) + "/" + PlayerPrefs.GetString(SiegeProfile.RealPrefix + n, "-")).ToArray();
            CollectionAssert.AreEqual(before, after, "a test wrote to the player's own progress");
        }

        [Test]
        public void Profile_ToleratesRubbish()
        {
            PlayerPrefs.SetString(SiegeProfile.Prefix + "Unlocks", "not a number");
            PlayerPrefs.SetInt(SiegeProfile.Prefix + "BestWave", -40);
            PlayerPrefs.SetInt(SiegeProfile.Prefix + "Victories", -3);
            PlayerPrefs.SetString(SiegeProfile.Prefix + "Champions", ",, ,");
            Assert.AreEqual(0u, SiegeProfile.Unlocks);
            Assert.AreEqual(0, SiegeProfile.BestWave);
            Assert.AreEqual(0, SiegeProfile.Victories);
            Assert.IsEmpty(SiegeProfile.RecordRun(new SiegeRunResult { Champion = null }));
            Assert.AreEqual(1, SiegeProfile.BestWave);

            PlayerPrefs.SetInt(SiegeProfile.Prefix + "Unlocks", unchecked((int)0xFFFFFF00));
            PlayerPrefs.SetInt(SiegeProfile.Prefix + "BestWave", 9999);
            Assert.AreEqual(0u, SiegeProfile.Unlocks, "bits nothing uses");
            Assert.AreEqual(999, SiegeProfile.BestWave);
        }

        // --- Effects, offline ----------------------------------------------------------------------------------------------

        IEnumerator Stand(params int[] owned)
        {
            GameObject go = Object.Instantiate(Resources.Load<GameObject>("Net/Player_Varkesh"));
            spawned.Add(go);
            me = go.GetComponent<Health>();
            yield return null;
            boons = go.AddComponent<SiegeBoons>();
            go.AddComponent<SiegeHero>(); // applies what the upgrades do to cooldowns
            foreach (int id in owned) boons.Take(id);
        }

        // Stands where it is put and does nothing, so only the upgrades act on it.
        SiegeEnemy Enemy(Vector3 offset, float health = 500f, SiegeEnemyKind kind = SiegeEnemyKind.Swarmer, bool elite = false)
        {
            SiegeEnemy enemy = SiegeEnemy.Create(++nextEnemy, kind, elite, me.transform.position + offset, health, true);
            enemy.enabled = false;
            spawned.Add(enemy.gameObject);
            return enemy;
        }

        static float Lost(SiegeEnemy enemy) => enemy.Health.Max - enemy.Health.Current;

        // As if the ability on `slot` had just taken effect, aimed straight ahead (+Z).
        void Use(string slot, bool ex = false)
        {
            typeof(MouseAim).GetProperty("AimPoint").SetValue(me.GetComponent<MouseAim>(), me.transform.position + Vector3.forward * 6f);
            Ability ability = me.GetComponents<Ability>().First(a => SiegeBoons.SlotOf(a) == slot);
            ((Action<Ability, bool>)typeof(Ability).GetField("Used", Any).GetValue(null))?.Invoke(ability, ex); // null once nobody listens
        }

        static void SetReadyIn(Ability ability, float seconds) =>
            typeof(Ability).GetField("nextUseTime", Any).SetValue(ability, Time.time + seconds);

        [UnityTest]
        public IEnumerator ShardRing_StrikesThoseInReach_OncePerUse()
        {
            yield return Stand(SiegeBoonCatalog.ShardRing, SiegeBoonCatalog.ShardRing);
            SiegeEnemy near = Enemy(Vector3.back * 2f), far = Enemy(Vector3.back * 9f);
            Use("Q");
            Assert.AreEqual(0f, Lost(near), "the wrong key set it off");
            Use("RMB");
            Assert.AreEqual(T.ShardDamage + T.ShardStack, Lost(near), 0.01f);
            Assert.AreEqual(0f, Lost(far));
            Use("RMB"); // within the gap: a recast, or an ability firing in quick succession
            Assert.AreEqual(T.ShardDamage + T.ShardStack, Lost(near), 0.01f);
        }

        [UnityTest]
        public IEnumerator VigilBolts_ReachTheirStepsByCount()
        {
            yield return Stand(SiegeBoonCatalog.RendingWave, SiegeBoonCatalog.ReapersCircle, SiegeBoonCatalog.KineticFlow);
            SiegeEnemy ahead = Enemy(Vector3.forward * 6.5f), behind = Enemy(Vector3.back * 3f);
            Ability grab = me.GetComponent<TendrilSnare>();
            SetReadyIn(grab, 8f);
            Use("LMB");
            Use("LMB");
            Assert.AreEqual(0f, Lost(ahead) + Lost(behind));
            Use("LMB");
            Assert.AreEqual(T.WaveDamage, Lost(ahead), 0.01f);
            Assert.AreEqual(0f, Lost(behind), "the wave went backwards");
            Assert.AreEqual(8f - T.FlowSeconds, grab.CooldownRemaining, 0.1f);

            me.ApplyDamageLocal(20f, null);
            float hurt = me.Current;
            Use("LMB");
            Use("LMB");
            Assert.AreEqual(T.ReapDamage, Lost(behind), 0.01f);
            Assert.AreEqual(hurt + T.ReapHeal, me.Current, 0.01f);
        }

        [UnityTest]
        public IEnumerator ArcLightning_JumpsOnce_AndUpgradeDamageNeverSetsItOff()
        {
            yield return Stand(SiegeBoonCatalog.ShardRing, SiegeBoonCatalog.ArcLightning);
            SiegeEnemy a = Enemy(Vector3.forward * 2f), b = Enemy(new Vector3(1.5f, 0f, 2f));
            Use("RMB");
            yield return null;
            yield return null;
            Assert.AreEqual(T.ShardDamage, Lost(a), 0.01f);
            Assert.AreEqual(T.ShardDamage, Lost(b), 0.01f);

            for (int i = 0; i < 2; i++)
            {
                a.Health.Strike(Hit.Direct(10f), me.gameObject);
                yield return null;
                yield return null;
            }
            Assert.AreEqual(T.ShardDamage, Lost(b), 0.01f, "it answers the basic attack only");
            for (int i = 0; i < 2; i++)
            {
                a.Health.Strike(Hit.Direct(10f).AsBasic(), me.gameObject);
                yield return null;
                yield return null;
            }
            Assert.AreEqual(T.ShardDamage + 40f, Lost(a), 0.01f);
            Assert.AreEqual(T.ShardDamage + T.ArcDamage, Lost(b), 0.01f, "it should jump once, then recharge");
        }

        // The killing blow itself sets the arc off, and the arc kills in turn: each may only die once.
        [UnityTest]
        public IEnumerator ArcFromAKillingBlow_KillsNobodyTwice()
        {
            yield return Stand(SiegeBoonCatalog.ArcLightning, SiegeBoonCatalog.BloodRite, SiegeBoonCatalog.ThornBurst);
            SiegeEnemy a = Enemy(Vector3.forward * 2f, 5f), b = Enemy(new Vector3(1.5f, 0f, 2f), 5f);
            int deaths = 0;
            a.Health.Died += (_, __) => deaths++;
            b.Health.Died += (_, __) => deaths++;
            a.Health.Strike(Hit.Direct(10f).AsBasic(), me.gameObject);
            yield return null;
            yield return null;
            Assert.AreEqual(2, deaths);
        }

        [UnityTest]
        public IEnumerator ThornBurst_AnswersSpace()
        {
            yield return Stand(SiegeBoonCatalog.ThornBurst);
            SiegeEnemy enemy = Enemy(Vector3.forward * 2f);
            Use("E");
            Assert.AreEqual(0f, Lost(enemy));
            Use("SPACE");
            Assert.AreEqual(T.ThornDamage, Lost(enemy), 0.01f);
            Assert.AreEqual(1f - T.ThornSlow, Slowed.Multiplier(enemy.gameObject), 0.001f);
        }

        [UnityTest]
        public IEnumerator BurningGround_AndEchoingBlast_LandOverTime()
        {
            yield return Stand(SiegeBoonCatalog.BurningGround, SiegeBoonCatalog.EchoingBlast);
            SiegeEnemy here = Enemy(Vector3.right * 1.5f), aimedAt = Enemy(Vector3.forward * 6f);
            Time.timeScale = 4f;
            Use("Q");
            Use("RMB");
            Assert.AreEqual(0f, Lost(here) + Lost(aimedAt), "nothing lands at once");
            yield return new WaitForSeconds(T.BurnSeconds + 0.5f);
            Assert.AreEqual(T.BurnDamage * T.BurnSeconds / T.BurnTick, Lost(here), 0.01f);
            Assert.AreEqual(T.EchoDamage, Lost(aimedAt), 0.01f);
        }

        [UnityTest]
        public IEnumerator ControlUpgrades_LayTheirEffects()
        {
            yield return Stand(SiegeBoonCatalog.FrostWave, SiegeBoonCatalog.WintersGrasp, SiegeBoonCatalog.Skyfall, SiegeBoonCatalog.Repulse);
            SiegeEnemy close = Enemy(Vector3.back * 2f), aimedAt = Enemy(Vector3.forward * 7f);
            Use("E");
            Assert.AreEqual(1f - T.FrostSlow, Slowed.Multiplier(close.gameObject), 0.001f);
            Assert.IsTrue(Rooted.IsRooted(close.gameObject));
            Assert.IsFalse(Rooted.IsRooted(aimedAt.gameObject));
            Use("SPACE");
            Assert.IsNotNull(close.GetComponent<Knockback>());
            Use("R");
            Assert.IsTrue(Stunned.HasStun(aimedAt.gameObject));
            Assert.AreEqual(T.SkyDamage, Lost(aimedAt), 0.01f);
        }

        [UnityTest]
        public IEnumerator DamageScales_FollowTheirConditions()
        {
            yield return Stand();
            SiegeEnemy enemy = Enemy(Vector3.forward * 4f), elite = Enemy(Vector3.back * 4f, 500f, SiegeEnemyKind.Swarmer, true);
            GameObject self = me.gameObject;
            Assert.AreEqual(1f, SiegeBoons.DealtScale(null, enemy));
            Assert.AreEqual(1f, SiegeBoons.DealtScale(self, enemy));
            Assert.AreEqual(1f, boons.TakenScale(null));

            // What the hits themselves lose the enemy, since the basic attack and abilities are scaled apart.
            float Dealt(SiegeEnemy victim, Hit hit)
            {
                float before = Lost(victim);
                victim.Health.Strike(hit, self);
                return Lost(victim) - before;
            }

            boons.Take(SiegeBoonCatalog.Opportunist);
            Assert.AreEqual(10f, Dealt(enemy, Hit.Direct(10f).AsBasic()), 0.01f);
            Slowed.Apply(enemy.gameObject, 5f, 0.3f);
            Assert.AreEqual(10f * (1f + T.OpportunistBonus), Dealt(enemy, Hit.Direct(10f).AsBasic()), 0.01f);
            Assert.AreEqual(10f, Dealt(enemy, Hit.Direct(10f)), 0.01f, "an ability gained from it");

            boons.Take(SiegeBoonCatalog.BreakersEye);
            Assert.AreEqual(10f * (1f + T.BreakerElite), Dealt(elite, Hit.Direct(10f)), 0.01f);
            Assert.AreEqual(10f, Dealt(elite, Hit.Direct(10f).AsBasic()), 0.01f, "the basic attack gained from it");

            boons.Take(SiegeBoonCatalog.LastBastion);
            Assert.AreEqual(1f, boons.TakenScale(null), 0.001f);
            Use("SPACE");
            Assert.AreEqual(1f - T.BastionTaken, boons.TakenScale(null), 0.001f);

            boons.Take(SiegeBoonCatalog.BattleTrance);
            Use("F");
            Assert.AreEqual((1f - T.BastionTaken) * (1f - T.TranceTaken), boons.TakenScale(null), 0.001f);
            Assert.AreEqual((1f + T.BreakerElite) * (1f + T.TranceDealt), SiegeBoons.DealtScale(self, elite), 0.001f);
        }

        [UnityTest]
        public IEnumerator Cooldowns_AreCut_Reset_AndGivenBackWhenTheRunEnds()
        {
            yield return Stand(SiegeBoonCatalog.PractisedHands, SiegeBoonCatalog.PractisedHands, SiegeBoonCatalog.Overflow, SiegeBoonCatalog.Quickstep);
            Ability grab = me.GetComponent<TendrilSnare>(), volley = me.GetComponent<CinderVolley>(), ultimate = me.GetComponent<DevouringRoar>();
            Assert.AreEqual(1f - T.HandsCut - T.HandsStack, grab.RunCooldownScale, 0.001f);
            Assert.AreEqual(1f, volley.RunCooldownScale);

            foreach (Ability a in new[] { grab, volley, ultimate }) SetReadyIn(a, 9f);
            Use("F");
            Assert.AreEqual(0f, grab.CooldownRemaining);
            Assert.AreEqual(0f, volley.CooldownRemaining);
            Assert.Greater(ultimate.CooldownRemaining, 5f);

            Assert.AreEqual(1f, boons.MoveSpeedMultiplier);
            Use("R");
            Assert.AreEqual(1f + T.StepBonus, boons.MoveSpeedMultiplier, 0.001f);

            Object.DestroyImmediate(me.GetComponent<SiegeHero>());
            Object.DestroyImmediate(boons);
            Assert.AreEqual(1f, grab.RunCooldownScale);
            Use("Q"); // no longer listening: nothing throws
        }

        // Abilities with charges keep a timer per charge: the cooldown upgrades have to reach those as well.
        [UnityTest]
        public IEnumerator Cooldowns_OfSpentCharges_AreCutAndReset()
        {
            GameObject go = Object.Instantiate(Resources.Load<GameObject>("Net/Player_Ilyra"));
            spawned.Add(go);
            me = go.GetComponent<Health>();
            yield return null;
            boons = go.AddComponent<SiegeBoons>();
            go.AddComponent<SiegeHero>();
            Ability charged = me.GetComponents<Ability>().First(a => SiegeBoons.SlotOf(a) == "E");
            Assert.Greater(charged.ChargeCapacity, 1, "this test needs an ability with charges on E");
            PropertyInfo recharge = charged.GetType().GetProperty("Recharge", Any);
            float full = (float)recharge.GetValue(charged);
            boons.Take(SiegeBoonCatalog.PractisedHands);
            boons.Take(SiegeBoonCatalog.Overflow);
            Assert.AreEqual(full * (1f - T.HandsCut), (float)recharge.GetValue(charged), 0.001f);

            var timers = (float[])charged.GetType().GetField("chargeReady", Any).GetValue(charged);
            for (int i = 0; i < timers.Length; i++) timers[i] = Time.time + 9f;
            Assert.AreEqual(0, charged.ChargesReady);
            Use("F");
            Assert.AreEqual(charged.ChargeCapacity, charged.ChargesReady);
        }

        // Part of every hit on the Varkesh lands later. A modifier on damage taken belongs to the hit, not to both halves.
        [UnityTest]
        public IEnumerator DamageTaken_IsScaledOnce_WhenPartOfItLandsLater()
        {
            yield return Stand(SiegeBoonCatalog.GlassOath);
            me.DamageScale = boons.TakenScale;
            float before = me.Current;
            me.ApplyDamageLocal(40f, null);
            Assert.Less(before - me.Current, 40f * (1f + T.OathTaken) - 1f, "nothing was held back for later");
            for (float end = Time.realtimeSinceStartup + 15f; Time.realtimeSinceStartup < end && before - me.Current < 40f * (1f + T.OathTaken) - 0.01f;) yield return null;
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(40f * (1f + T.OathTaken), before - me.Current, 0.1f);
        }

        // The Varkesh's charged swing borrows the EX flag to show itself; it costs no energy and isn't an EX.
        [UnityTest]
        public IEnumerator SpellWard_AnswersOnlyARealEx()
        {
            yield return Stand(SiegeBoonCatalog.SpellWard);
            Use("LMB", true);
            Use("Q", false);
            Assert.IsFalse(Barrier.IsForReal(me.gameObject));
            Use("Q", true);
            Assert.IsTrue(Barrier.IsForReal(me.gameObject));
            float before = me.Current;
            me.ApplyDamageLocal(5f, null);
            Assert.AreEqual(before, me.Current, 0.01f);
        }

        // --- Effects of a kill, offline ------------------------------------------------------------------------------------------

        // A weak enemy, killed by the player's own hit.
        SiegeEnemy Kill(Vector3 offset, bool basic = false)
        {
            SiegeEnemy enemy = Enemy(offset, 5f);
            enemy.Health.Strike(basic ? Hit.Direct(10f).AsBasic() : Hit.Direct(10f), me.gameObject);
            Assert.IsTrue(enemy.Health.IsDead);
            return enemy;
        }

        [UnityTest]
        public IEnumerator GrimHarvest_HealsPerKill_AndOnlyForYourOwnKills()
        {
            yield return Stand(SiegeBoonCatalog.GrimHarvest);
            me.Sacrifice(30f); // all of it healable, and none held back for later by the Varkesh's passive
            float hurt = me.Current;
            Assert.Less(hurt, me.Max);

            SiegeEnemy survivor = Enemy(Vector3.forward * 2f), stranger = Enemy(Vector3.back * 2f, 5f);
            survivor.Health.Strike(Hit.Direct(10f).AsBasic(), me.gameObject);
            Kill(Vector3.left * 3f); // by an ability
            stranger.Health.TakeDamage(10f, null, true);
            Assert.IsTrue(stranger.Health.IsDead);
            yield return null;
            yield return null;
            Assert.AreEqual(hurt, me.Current, 0.01f, "healed without a kill of their basic attack");

            Kill(Vector3.forward * 3f, true);
            yield return null;
            yield return null;
            Assert.AreEqual(hurt + T.HarvestHeal, me.Current, 0.01f);

            boons.Take(SiegeBoonCatalog.GrimHarvest);
            Kill(Vector3.forward * 4f, true);
            yield return null;
            yield return null;
            Assert.AreEqual(hurt + T.HarvestHeal * 2f + T.HarvestStack, me.Current, 0.01f);
        }

        [UnityTest]
        public IEnumerator KillingSpree_BuildsPerKill_ToItsLimit_ThenLapses()
        {
            yield return Stand(SiegeBoonCatalog.KillingSpree);
            SiegeEnemy target = Enemy(Vector3.forward * 6f);
            Assert.AreEqual(0, boons.Spree);
            Assert.AreEqual(1f, SiegeBoons.DealtScale(me.gameObject, target), 0.001f);
            for (int kills = 1; kills <= T.SpreeMost + 2; kills++)
            {
                Kill(Vector3.back * 3f);
                yield return null;
                Assert.AreEqual(Mathf.Min(kills, T.SpreeMost), boons.Spree);
            }
            target.Health.Strike(Hit.Direct(10f).AsBasic(), me.gameObject);
            Assert.AreEqual(10f * (1f + T.SpreeMost * T.SpreeBonus), Lost(target), 0.01f, "the hit itself isn't scaled");
            Assert.AreEqual(1f, SiegeBoons.DealtScale(me.gameObject, target), 0.001f, "it is for the basic attack only");

            Time.timeScale = 4f;
            yield return new WaitForSeconds(T.SpreeSeconds + 0.2f);
            Assert.AreEqual(0, boons.Spree);
            Assert.AreEqual(1f, SiegeBoons.DealtScale(me.gameObject, target), 0.001f);
            Kill(Vector3.back * 3f);
            yield return null;
            Assert.AreEqual(1, boons.Spree, "a new spree starts over");
        }

        [UnityTest]
        public IEnumerator Dread_ScaresThoseNearby_WhenTheUltimateIsUsed()
        {
            yield return Stand(SiegeBoonCatalog.Dread);
            SiegeEnemy near = Enemy(Vector3.right * (T.DreadRadius - 1f)), outside = Enemy(Vector3.left * (T.DreadRadius + 2f)),
                       boss = Enemy(Vector3.forward * (T.DreadRadius - 2f), 500f, SiegeEnemyKind.BossBreaker);
            Use("R");
            yield return null;
            yield return null;
            Assert.IsFalse(Panicked.IsPanicked(near.gameObject), "the wrong key set it off");
            Use("F");
            yield return null;
            yield return null;
            Assert.IsTrue(Panicked.IsPanicked(near.gameObject));
            Assert.IsFalse(Panicked.IsPanicked(outside.gameObject), "out of reach");
            Assert.IsFalse(Panicked.IsPanicked(boss.gameObject), "bosses don't run");
        }

        [UnityTest]
        public IEnumerator VolatileRemains_GoOffAfterAMoment()
        {
            yield return Stand(SiegeBoonCatalog.VolatileRemains);
            Vector3 body = Vector3.forward * 6f;
            SiegeEnemy near = Enemy(body + Vector3.right * 2f), outside = Enemy(body + Vector3.left * (T.RemainsRadius + 2f));
            Kill(body, true);
            yield return new WaitForSeconds(T.RemainsDelay + 0.1f);
            yield return null;
            Assert.AreEqual(0f, Lost(near), "killed by the basic attack");
            Kill(body);
            Assert.AreEqual(0f, Lost(near), "inside the killing hit");
            yield return new WaitForSeconds(T.RemainsDelay + 0.1f);
            yield return null;
            Assert.AreEqual(T.RemainsDamage, Lost(near), 0.01f);
            Assert.AreEqual(0f, Lost(outside));
            Assert.AreEqual(me.Max, me.Current, 0.01f);
        }

        // Each body reaches only the ones next to it, so the last enemy is hurt only if every one in between went off.
        [UnityTest]
        public IEnumerator VolatileRemains_SetEachOtherOff_AndNobodyDiesTwice()
        {
            yield return Stand(SiegeBoonCatalog.VolatileRemains);
            const int Weak = 5;
            float step = T.RemainsRadius - 0.5f;
            var deaths = new int[Weak];
            var row = new List<SiegeEnemy>();
            for (int i = 0; i < Weak; i++)
            {
                int index = i;
                SiegeEnemy enemy = Enemy(Vector3.forward * 6f + Vector3.right * step * i, T.RemainsDamage - 1f);
                enemy.Health.Died += (_, __) => deaths[index]++;
                row.Add(enemy);
            }
            SiegeEnemy last = Enemy(Vector3.forward * 6f + Vector3.right * step * Weak);

            row[0].Health.Strike(Hit.Direct(T.RemainsDamage), me.gameObject);
            Assert.AreEqual(1, deaths.Sum(), "the chain ran inside the killing hit");
            for (float end = Time.time + 10f; Lost(last) == 0f && Time.time < end;) yield return null;
            yield return new WaitForSeconds(T.RemainsDelay * 2f + 0.1f);
            foreach (int count in deaths) Assert.AreEqual(1, count);
            Assert.AreEqual(T.RemainsDamage, Lost(last), 0.01f, "only the body next to it reaches it, and only once");
        }

        // Shoulder to shoulder, as they stand round a hero. Three fresh ones killed at once must not take the other thirty-seven
        // with them; when everybody is nearly down, one is enough.
        [UnityTest]
        public IEnumerator VolatileRemains_InACrowd_NeedItWornDown([Values(false, true)] bool wornDown)
        {
            yield return Stand(SiegeBoonCatalog.VolatileRemains);
            var crowd = new List<SiegeEnemy>();
            for (int i = 0; i < 40; i++)
                crowd.Add(Enemy(new Vector3(i % 8 - 3.5f, 0f, 6f + i / 8), wornDown ? T.RemainsDamage - 0.5f : SiegeTuning.HealthOf(SiegeEnemyKind.Swarmer, 1, 1)));
            foreach (int i in wornDown ? new[] { 19 } : new[] { 18, 19, 20 }) crowd[i].Health.Strike(Hit.Direct(SiegeTuning.HealthOf(SiegeEnemyKind.Swarmer, 1, 1)), me.gameObject);
            yield return new WaitForSeconds(T.RemainsDelay * 10f + 0.3f);
            yield return null;
            Assert.AreEqual(wornDown ? 0 : 37, crowd.Count(e => e != null && !e.Health.IsDead));
        }

        [UnityTest]
        public IEnumerator Momentum_CutsTheCooldownsOfQEAndR()
        {
            yield return Stand(SiegeBoonCatalog.Momentum);
            Ability On(string slot) => me.GetComponents<Ability>().First(a => SiegeBoons.SlotOf(a) == slot);
            foreach (string slot in new[] { "RMB", "Q", "E", "R", "F" }) SetReadyIn(On(slot), 9f);
            Enemy(Vector3.back * 3f, 5f).Health.TakeDamage(10f, null, true); // nobody's kill
            // Measured against F, which waits just as long and isn't cut, so the time that passes doesn't matter.
            for (int kills = 0; kills <= 2; kills++)
            {
                if (kills > 0) Kill(Vector3.forward * 3f);
                yield return null;
                yield return null;
                float uncut = On("F").CooldownRemaining;
                Assert.Greater(uncut, 5f);
                Assert.AreEqual(uncut, On("RMB").CooldownRemaining, 0.01f);
                foreach (string slot in new[] { "Q", "E", "R" })
                    Assert.AreEqual(uncut - kills * T.MomentumSeconds, On(slot).CooldownRemaining, 0.01f, slot + " after " + kills + " kills");
            }
        }

        // The killing blow counts whatever dealt it.
        [UnityTest]
        public IEnumerator AKill_CountsByBleedingAndByUpgrades()
        {
            yield return Stand(SiegeBoonCatalog.KillingSpree, SiegeBoonCatalog.ShardRing);
            SiegeEnemy bled = Enemy(Vector3.back * 12f, 5f);
            Bleeding.Apply(bled.gameObject, me.gameObject, 10f, 3f);
            for (float end = Time.time + 5f; !bled.Health.IsDead && Time.time < end;) yield return null;
            Assert.IsTrue(bled.Health.IsDead);
            Assert.AreEqual(1, boons.Spree, "bled to death");

            SiegeEnemy a = Enemy(Vector3.left * 2f, 5f), b = Enemy(Vector3.right * 2f, 5f);
            Use("RMB");
            Assert.IsTrue(a.Health.IsDead && b.Health.IsDead);
            Assert.AreEqual(3, boons.Spree, "killed by an upgrade");
        }

        // --- In a real solo run -----------------------------------------------------------------------------------------------

        // From the menu into a run of one's own as the Varkesh, held in the countdown before the first wave.
        IEnumerator StartSoloRun()
        {
            SceneManager.LoadScene(NetGame.MenuScene);
            yield return null;
            yield return null;
            game = NetGame.Instance;
            object Field(string name) => typeof(NetGame).GetField(name, Any).GetValue(game);
            void SetField(string name, object value) => typeof(NetGame).GetField(name, Any).SetValue(game, value);
            void Call(string name, params object[] args) => typeof(NetGame).GetMethod(name, Any).Invoke(game, args);
            Call("StartSolo");
            Call("SetMyCharacter", Array.FindIndex(CharacterSelectView.Roster, c => c.prefabPath.EndsWith("_Varkesh")));
            yield return null;
            Call("SetMyReady", true);
            for (float end = Time.realtimeSinceStartup + 20f; Field("phase").ToString() != "Playing" && Time.realtimeSinceStartup < end;)
            {
                if (Field("phase").ToString() == "Prep")
                {
                    SetField("countdownEnd", 0f);
                    if ((bool)Field("prepLocked")) SetField("prepGoTime", 0f);
                }
                yield return null;
            }
            Assert.IsNotNull(SiegeGame.Current);
            SetStageEnds(float.MaxValue);
            me = NetPlayer.Local.Health;
            boons = me.GetComponent<SiegeBoons>();
            Assert.IsNotNull(boons);
        }

        static void SetStageEnds(float at) => typeof(SiegeGame).GetProperty("StageEnds", Any).SetValue(SiegeGame.Current, at);

        // The whole way round: an upgrade taken through the run, set off by an ability's own use on a spawned champion.
        [UnityTest, Timeout(120000)]
        public IEnumerator InASoloRun_UpgradesAnswerTheRealAbilities()
        {
            yield return StartSoloRun();
            SiegeGame run = SiegeGame.Current;
            run.TakeBoon(game.LocalClientId, SiegeBoonCatalog.ShardRing);
            run.TakeBoon(game.LocalClientId, SiegeBoonCatalog.GlassOath);
            Assert.AreEqual(2, boons.Taken.Count);
            Assert.AreEqual(1f + T.OathTaken, me.DamageScale(null), 0.001f, "the run doesn't ask the upgrades about incoming damage");

            var ring = new List<SiegeEnemy>();
            for (int i = 0; i < 4; i++)
            {
                SiegeEnemy e = run.SpawnEnemy(SiegeEnemyKind.Brute, false, me.transform.position + Quaternion.Euler(0f, i * 90f, 0f) * Vector3.forward * 3f);
                e.enabled = false;
                ring.Add(e);
            }
            me.GetComponent<SiegeHero>().GrantRanks(1); // or the ability isn't known yet
            me.GetComponent<CinderVolley>().ReplayActivate();
            foreach (SiegeEnemy e in ring) Assert.GreaterOrEqual(Lost(e), T.ShardDamage * (1f + T.OathDealt) - 0.01f);
        }

        // Kills reach the upgrades through the run's own deaths, with what kind of hit it was, and the shrine is only mended
        // while it is under attack.
        [UnityTest, Timeout(120000)]
        public IEnumerator InASoloRun_KillsReachTheUpgrades_AndTheShrineIsMendedOnlyDuringAWave()
        {
            yield return StartSoloRun();
            SiegeGame run = SiegeGame.Current;
            me.ApplyDamageLocal(me.Max * 0.5f, null);
            Object.DestroyImmediate(me.GetComponent<SiegeHero>()); // the kills would raise a level, and with it what is healed
            foreach (int card in new[] { SiegeBoonCatalog.KillingSpree, SiegeBoonCatalog.GrimHarvest, SiegeBoonCatalog.KeepersCovenant }) run.TakeBoon(game.LocalClientId, card);
            float hurt = me.Current;
            KillSpawned(Hit.Direct(1000f));
            yield return null;
            Assert.AreEqual(1, boons.Spree);
            Assert.AreEqual(hurt, me.Current, 0.01f, "healed by an ability's kill");
            KillSpawned(Hit.Direct(1000f).AsBasic());
            yield return null;
            Assert.AreEqual(2, boons.Spree);
            Assert.AreEqual(hurt + T.HarvestHeal, me.Current, 0.01f);

            float shrine = run.Shrine.Max * 0.5f;
            run.Shrine.Set(shrine);
            Assert.AreEqual(SiegeStage.Warmup, run.Stage);
            Use("Q", true);
            yield return null;
            Assert.AreEqual(shrine, run.Shrine.Current, 0.01f, "mended before the wave");

            SetStageEnds(0f);
            for (float end = Time.realtimeSinceStartup + 10f; run.Stage != SiegeStage.Wave && Time.realtimeSinceStartup < end;) yield return null;
            Assert.AreEqual(SiegeStage.Wave, run.Stage);
            for (float until = Time.time + T.CovenantGap + 0.1f; Time.time < until;) yield return null;
            Use("Q", true);
            yield return null;
            Assert.AreEqual(shrine + T.CovenantMend, run.Shrine.Current, 0.01f);

            void KillSpawned(Hit hit)
            {
                SiegeEnemy enemy = run.SpawnEnemy(SiegeEnemyKind.Swarmer, false, new Vector3(9f, 0f, 9f));
                enemy.Health.Strike(hit, me.gameObject);
                Assert.IsTrue(enemy.Health.IsDead);
            }
        }
    }
}
