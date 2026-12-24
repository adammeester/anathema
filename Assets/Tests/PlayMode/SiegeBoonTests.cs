using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Anathema.Abilities;
using Anathema.Abilities.OrkNob;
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

        static readonly string[] Slots = { "LMB", "RMB", "Q", "E", "R", "SPACE", "F", "EX", "PASSIVE" };
        static readonly string[] PrefNames = { "Unlocks", "BestWave", "Victories", "Champions" };

        readonly List<GameObject> spawned = new List<GameObject>();
        Health me;
        SiegeBoons boons;
        int nextEnemy;
        NetGame game; // only while a test is in a real session

        [SetUp]
        public void SetUp()
        {
            SiegeProfile.Prefix = "Anathema.Test.Siege."; // the player's own progress is never touched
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
            int open = SiegeBoonCatalog.All.Count(b => b.Unlock == 0);
            Assert.Less(open, SiegeBoonCatalog.All.Count);
            Assert.AreEqual(open, SiegeBoonCatalog.Roll(null, 100, 0u, false, random).Length);
            Assert.AreEqual(SiegeBoonCatalog.All.Count, SiegeBoonCatalog.Roll(null, 100, Everything, false, random).Length);
        }

        [Test]
        public void Roll_ForRares_GivesOnlyRares_ThenCommonsOnceTheyRunOut()
        {
            var random = new System.Random(2);
            int rares = SiegeBoonCatalog.All.Count(b => b.Rarity == SiegeRarity.Rare && b.Unlock == 0);
            Assert.GreaterOrEqual(rares, 3);
            for (int i = 0; i < 200; i++)
                foreach (int id in SiegeBoonCatalog.Roll(null, 3, 0u, true, random)) Assert.AreEqual(SiegeRarity.Rare, SiegeBoonCatalog.Get(id).Rarity);

            int[] cards = SiegeBoonCatalog.Roll(null, rares + 2, 0u, true, random);
            Assert.AreEqual(rares + 2, cards.Length);
            Assert.AreEqual(rares, cards.Count(id => SiegeBoonCatalog.Get(id).Rarity == SiegeRarity.Rare));
            Assert.AreEqual(SiegeRarity.Common, SiegeBoonCatalog.Get(cards[rares]).Rarity);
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
                if (boon.Id == 0) CollectionAssert.DoesNotContain(SiegeBoonCatalog.Roll(owned, 100, Everything, false, new System.Random(4)), 0);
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
                    int[] cards = SiegeBoonCatalog.Roll(go.AddComponent<SiegeBoons>(), 100, Everything, false, new System.Random(5));
                    var keys = new HashSet<string>(go.GetComponents<Ability>().Select(SiegeBoons.SlotOf));
                    IEnumerable<int> usable = SiegeBoonCatalog.All.Where(b => b.Slot == SiegeBoon.Passive || b.Slot == "EX" || keys.Contains(b.Slot)).Select(b => b.Id);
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
            Assert.AreEqual(SiegeTuning.WaveCount, SiegeProfile.BestWave);
        }

        // --- Effects, offline ----------------------------------------------------------------------------------------------

        IEnumerator Stand(params int[] owned)
        {
            GameObject go = Object.Instantiate(Resources.Load<GameObject>("Net/Player_OrkNob"));
            spawned.Add(go);
            me = go.GetComponent<Health>();
            yield return null;
            boons = go.AddComponent<SiegeBoons>();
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
        public IEnumerator BasicAttacks_ReachTheirStepsByCount()
        {
            yield return Stand(SiegeBoonCatalog.RendingWave, SiegeBoonCatalog.ReapersCircle, SiegeBoonCatalog.KineticFlow);
            SiegeEnemy ahead = Enemy(Vector3.forward * 6.5f), behind = Enemy(Vector3.back * 3f);
            Ability grab = me.GetComponent<KlawGrab>();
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
            Assert.AreEqual(T.ShardDamage + 20f, Lost(a), 0.01f);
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
            a.Health.Strike(Hit.Direct(10f), me.gameObject);
            yield return null;
            yield return null;
            Assert.AreEqual(2, deaths);
        }

        [UnityTest]
        public IEnumerator ThornBurst_AnswersAnEnemyHit_ThenRecharges()
        {
            yield return Stand(SiegeBoonCatalog.ThornBurst);
            SiegeEnemy enemy = Enemy(Vector3.forward * 2f);
            for (int i = 0; i < 2; i++)
            {
                me.Strike(Hit.Direct(5f), enemy.gameObject, null, true);
                yield return null;
                yield return null;
            }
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

            boons.Take(SiegeBoonCatalog.Opportunist);
            Assert.AreEqual(1f, SiegeBoons.DealtScale(self, enemy), 0.001f);
            Slowed.Apply(enemy.gameObject, 5f, 0.3f);
            Assert.AreEqual(1f + T.OpportunistBonus, SiegeBoons.DealtScale(self, enemy), 0.001f);
            enemy.Health.Strike(Hit.Direct(10f), self);
            Assert.AreEqual(10f * (1f + T.OpportunistBonus), Lost(enemy), 0.01f, "the hit itself isn't scaled");

            boons.Take(SiegeBoonCatalog.BreakersEye);
            Assert.AreEqual(1f + T.BreakerElite, SiegeBoons.DealtScale(self, elite), 0.001f);

            boons.Take(SiegeBoonCatalog.LastBastion);
            Assert.AreEqual(1f, boons.TakenScale(null), 0.001f);
            // In steps, since the Nob puts part of every hit off until later.
            while (me.Normalized >= T.BastionBelow) me.ApplyDamageLocal(me.Max * 0.05f, null);
            Assert.IsFalse(me.IsDead);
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
            Ability grab = me.GetComponent<KlawGrab>(), shoota = me.GetComponent<KustomShoota>(), ultimate = me.GetComponent<Waaagh>();
            Assert.AreEqual(1f - T.HandsCut - T.HandsStack, grab.RunCooldownScale, 0.001f);
            Assert.AreEqual(1f, shoota.RunCooldownScale);

            foreach (Ability a in new[] { grab, shoota, ultimate }) SetReadyIn(a, 9f);
            Use("F");
            Assert.AreEqual(0f, grab.CooldownRemaining);
            Assert.AreEqual(0f, shoota.CooldownRemaining);
            Assert.Greater(ultimate.CooldownRemaining, 5f);

            Assert.AreEqual(1f, boons.MoveSpeedMultiplier);
            Use("R");
            Assert.AreEqual(1f + T.StepBonus, boons.MoveSpeedMultiplier, 0.001f);

            Object.DestroyImmediate(boons);
            Assert.AreEqual(1f, grab.RunCooldownScale);
            Use("Q"); // no longer listening: nothing throws
        }

        // Abilities with charges keep a timer per charge: the cooldown upgrades have to reach those as well.
        [UnityTest]
        public IEnumerator Cooldowns_OfSpentCharges_AreCutAndReset()
        {
            GameObject go = Object.Instantiate(Resources.Load<GameObject>("Net/Player_Hospitaller"));
            spawned.Add(go);
            me = go.GetComponent<Health>();
            yield return null;
            boons = go.AddComponent<SiegeBoons>();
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

        // Part of every hit on the Nob lands later. A modifier on damage taken belongs to the hit, not to both halves.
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

        // The Nob's charged swing borrows the EX flag to show itself; it costs no energy and isn't an EX.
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

        // --- In a real solo run -----------------------------------------------------------------------------------------------

        // The whole way round: an upgrade taken through the run, set off by an ability's own use on a spawned champion.
        [UnityTest, Timeout(120000)]
        public IEnumerator InASoloRun_UpgradesAnswerTheRealAbilities()
        {
            SceneManager.LoadScene(NetGame.MenuScene);
            yield return null;
            yield return null;
            game = NetGame.Instance;
            NetworkManager manager = game.GetComponent<NetworkManager>();
            object Field(string name) => typeof(NetGame).GetField(name, Any).GetValue(game);
            void SetField(string name, object value) => typeof(NetGame).GetField(name, Any).SetValue(game, value);
            void Call(string name, params object[] args) => typeof(NetGame).GetMethod(name, Any).Invoke(game, args);
            Call("StartSolo");
            Call("SetMyCharacter", Array.FindIndex(CharacterSelectView.Roster, c => c.prefabPath.EndsWith("_OrkNob")));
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
            SiegeGame run = SiegeGame.Current;
            Assert.IsNotNull(run);
            typeof(SiegeGame).GetProperty("StageEnds", Any).SetValue(run, float.MaxValue); // stay in the first countdown

            GameObject player = NetPlayer.Local.gameObject;
            me = NetPlayer.Local.Health;
            boons = player.GetComponent<SiegeBoons>();
            Assert.IsNotNull(boons);
            run.TakeBoon(manager.LocalClientId, SiegeBoonCatalog.ShardRing);
            run.TakeBoon(manager.LocalClientId, SiegeBoonCatalog.GlassOath);
            Assert.AreEqual(2, boons.Taken.Count);
            Assert.AreEqual(1f + T.OathTaken, me.DamageScale(null), 0.001f, "the run doesn't ask the upgrades about incoming damage");

            var ring = new List<SiegeEnemy>();
            for (int i = 0; i < 4; i++)
            {
                SiegeEnemy e = run.SpawnEnemy(SiegeEnemyKind.Brute, false, me.transform.position + Quaternion.Euler(0f, i * 90f, 0f) * Vector3.forward * 3f);
                e.enabled = false;
                ring.Add(e);
            }
            player.GetComponent<KustomShoota>().ReplayActivate();
            foreach (SiegeEnemy e in ring) Assert.GreaterOrEqual(Lost(e), T.ShardDamage * (1f + T.OathDealt) - 0.01f);
        }
    }
}
