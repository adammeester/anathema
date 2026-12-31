using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Anathema.Combat;
using Anathema.Net;
using Anathema.Siege;
using NUnit.Framework;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Anathema.Tests
{
    // The difficulty tiers and the growth past the last wave as numbers, and what is remembered of them.
    public class SiegeDifficultyRuleTests
    {
        const int Last = SiegeTuning.WaveCount, Every = SiegeTuning.BossEvery;

        // Saved progress is shared by every editor on the machine, and these tests may run in several at once.
        public static readonly string TestPrefix = "Anathema.Test.Siege." + System.Diagnostics.Process.GetCurrentProcess().Id + ".";

        [SetUp]
        public void SetUp()
        {
            SiegeProfile.Prefix = TestPrefix;
            SiegeProfile.Clear();
        }

        [TearDown]
        public void TearDown()
        {
            SiegeProfile.Clear();
            SiegeProfile.Prefix = SiegeProfile.RealPrefix;
        }

        // The run as it was before there were tiers or waves past the last, written out again. Not to be kept in step with
        // SiegeTuning: whoever retunes the ordinary run on purpose changes this with it, and nothing else may.
        static class Before
        {
            public const int Waves = 15, Every = 5;
            static readonly float[] health = { 11f, 44f, 180f, 2200f, 3300f, 5400f, 5400f, 5400f, 5400f, 5400f }; // whichever final boss a run has

            // Rounded on their own, as they were: a float's last digit depends on it.
            static readonly float[] bossHealth = { 1f, 1.8f, 2.9f, 4.3f, 6f }, count = { 1f, 1.6f, 2.4f, 3.4f, 4.6f }; // for one to five players
            static float Growth(int wave) => 1f + 0.14f * (wave - 1);

            public static float Health(SiegeEnemyKind kind, int wave, int players) =>
                SiegeTuning.IsBoss(kind) ? health[(int)kind] * bossHealth[players - 1] : health[(int)kind] * Growth(wave) * (kind == SiegeEnemyKind.Swarmer ? Mathf.Max(0.62f - 0.015f * (wave - 1), 1f - 0.1f * (wave - 1)) : 1f);

            public static float Damage(int wave) => 1f + 0.2f * (wave - 1);
            public static float Shrine(int wave, bool boss) => (1f + 0.02f * (wave - 1)) * (boss ? 1f : 0.16f);
            public static float Interval(int wave, int enemies) => (wave % Every == 0 ? 60f : 35f + 1f * (wave - 1)) / enemies;
            public static SiegeEnemyKind Boss(int wave) => wave <= Every ? SiegeEnemyKind.BossBreaker : wave <= Every * 2 ? SiegeEnemyKind.BossHerald : SiegeEnemyKind.BossTyrant;

            static int Bought(float budget, float share, int from, int cost, int wave) =>
                wave < from ? 0 : Mathf.Max(1, Mathf.RoundToInt(budget * share * Mathf.Min(1f, (wave - from + 1f) / 3) / cost));

            public static List<SiegeSpawn> Plan(int wave, int players, float countScale, System.Random random)
            {
                bool boss = wave % Every == 0;
                float scale = count[players - 1] * countScale * (boss ? 0.6f : 1f), budget = (14f + 3.2f * (wave - 1)) * scale;
                int brutes = Bought(budget, 0.32f, 3, 5, wave), marksmen = Bought(budget, 0.22f, 2, 2, wave);
                int swarmers = Mathf.RoundToInt((42f + 8f * (wave - 1) + 0.91f * (wave - 1) * (wave - 1)) * scale) - brutes - marksmen;
                var plan = new List<SiegeSpawn>();
                for (int i = 0; i < brutes; i++) plan.Add(new SiegeSpawn { Kind = SiegeEnemyKind.Brute });
                for (int i = 0; i < marksmen; i++) plan.Add(new SiegeSpawn { Kind = SiegeEnemyKind.Marksman });
                for (int i = 0; i < swarmers; i++) plan.Add(new SiegeSpawn { Kind = SiegeEnemyKind.Swarmer });
                for (int i = plan.Count - 1; i > 0; i--)
                {
                    int j = random.Next(i + 1);
                    (plan[i], plan[j]) = (plan[j], plan[i]);
                }
                if (boss) plan.Insert(0, new SiegeSpawn { Kind = Boss(wave) });
                return plan;
            }
        }

        // What waves bring. The enemies of special events (SiegeEventEnemies) and those that only come once players break a gate
        // (SiegeGateTuning) follow numbers of their own.
        static readonly SiegeEnemyKind[] Kinds = ((SiegeEnemyKind[])System.Enum.GetValues(typeof(SiegeEnemyKind))).Where(k => !SiegeEventEnemies.Is(k) && !SiegeGateTuning.Adds(k)).ToArray();

        [Test]
        public void TierZero_IsTheRunAsItWas_NumberForNumber()
        {
            Assert.AreEqual(Before.Waves, Last);
            Assert.AreEqual(Before.Every, Every);
            for (int wave = 1; wave <= Before.Waves; wave++)
            {
                Assert.AreEqual(Before.Damage(wave), SiegeTuning.DamageGrowth(wave), "damage on wave " + wave);
                foreach (bool boss in new[] { false, true }) Assert.AreEqual(Before.Shrine(wave, boss), SiegeTuning.ShrineDamageScale(wave, boss));
                foreach (int enemies in new[] { 1, 14, 40 }) Assert.AreEqual(Before.Interval(wave, enemies), SiegeTuning.SpawnInterval(wave, enemies));
                Assert.AreEqual(Before.Boss(wave), SiegeTuning.BossOf(wave));
                Assert.AreEqual(wave % Before.Every == 0, SiegeTuning.NextUpgradeWave(wave) == wave);
                for (int players = 1; players <= SiegeTuning.MaxPlayers; players++)
                {
                    foreach (SiegeEnemyKind kind in Kinds) Assert.AreEqual(Before.Health(kind, wave, players), SiegeTuning.HealthOf(kind, wave, players), 0.01f, $"{kind} on wave {wave}");
                    foreach (float curse in new[] { 1f, 1.3f, 0.65f })
                    {
                        // The same dice give the same enemies in the same order.
                        List<SiegeSpawn> now = SiegeTuning.Plan(wave, players, curse, new System.Random(wave * 31 + players));
                        SiegeDifficulty.Apply(0, wave, now);
                        CollectionAssert.AreEqual(Before.Plan(wave, players, curse, new System.Random(wave * 31 + players)), now, $"wave {wave} for {players}");
                    }
                }
            }
            Assert.AreEqual(0, SiegeDifficulty.StartingCurses(0));
            Assert.AreEqual(12f, SiegeDifficulty.BreakSeconds(0));
            Assert.AreEqual(1f, SiegeDifficulty.ArrivalTime(0));
            Assert.AreEqual(1f, SiegeDifficulty.BossTime(0));
            Assert.AreEqual(1f, SiegeDifficulty.AccountScale(0));
        }

        // What a tier does, each rule as one entry.
        static object[] Effects(int tier)
        {
            List<SiegeSpawn> ordinary = SiegeTuning.Plan(Every * 2 - 2, 1, 1f, new System.Random(1)), boss = SiegeTuning.Plan(Every * 2, 1, 1f, new System.Random(1));
            SiegeDifficulty.Apply(tier, Every * 2 - 2, ordinary);
            SiegeDifficulty.Apply(tier, Every * 2, boss);
            return new object[]
            {
                ordinary.Count(s => s.Elite), SiegeDifficulty.StartingCurses(tier), SiegeDifficulty.BreakSeconds(tier) + "/" + SiegeDifficulty.ArrivalTime(tier),
                SiegeDifficulty.BossTime(tier), boss.Count(s => SiegeTuning.IsBoss(s.Kind)),
            };
        }

        [Test]
        public void EachTier_AddsOneRule_ToAllOfThoseBelow_AndPaysMore()
        {
            object[] none = Effects(0);
            Assert.AreEqual(none.Length, SiegeDifficulty.Highest);
            var texts = new HashSet<string>();
            for (int tier = 1; tier <= SiegeDifficulty.Highest; tier++)
            {
                object[] effects = Effects(tier);
                for (int rule = 0; rule < none.Length; rule++)
                    Assert.AreEqual(rule < tier, !Equals(none[rule], effects[rule]), $"tier {tier}, rule {rule + 1}");
                Assert.Greater(SiegeDifficulty.AccountScale(tier), SiegeDifficulty.AccountScale(tier - 1));
                Assert.IsNotEmpty(SiegeDifficulty.RuleName(tier));
                Assert.IsTrue(texts.Add(SiegeDifficulty.Rule(tier)));
                Assert.IsTrue(texts.Add(SiegeDifficulty.Name(tier)));
            }
            Assert.AreEqual(2.5f, SiegeDifficulty.AccountScale(SiegeDifficulty.Highest));
            // Out of range is the nearest there is, never an error: tiers arrive in messages.
            Assert.AreEqual(1f, SiegeDifficulty.AccountScale(-3));
            Assert.AreEqual(2.5f, SiegeDifficulty.AccountScale(99));
        }

        [Test]
        public void TheRules_SayWhatTheyDo_InNumbers()
        {
            StringAssert.Contains($"From wave {SiegeTuning.BruteFrom},", SiegeDifficulty.Rule(1));
            StringAssert.Contains($"{SiegeTuning.EliteHealth:0.#} times the health and {Mathf.RoundToInt((SiegeTuning.EliteDamage - 1f) * 100f)}% more damage", SiegeDifficulty.Rule(1));
            StringAssert.Contains($"{SiegeDifficulty.ShortBreakSeconds:0} seconds instead of {SiegeTuning.BreakSeconds:0}", SiegeDifficulty.Rule(3));
            StringAssert.Contains($"{Mathf.RoundToInt((1f - SiegeDifficulty.DenseArrival) * 100f)}% less time", SiegeDifficulty.Rule(3));
            StringAssert.Contains($"{Mathf.RoundToInt((1f - SiegeDifficulty.FastBossTime) * 100f)}% less time", SiegeDifficulty.Rule(4));
            StringAssert.Contains($"From wave {Every * 2}, the boss before it returns beside every boss, and beside every final boss but the Breaker, with {Mathf.RoundToInt(SiegeDifficulty.SecondBossHealth * 100f)}% of its health", SiegeDifficulty.Rule(5));
        }

        [Test]
        public void OneBruteOfEveryOrdinaryWave_IsAnElite_AndTheWaveIsWorthTheSame()
        {
            for (int wave = 1; wave <= Last * 2; wave++)
                foreach (float count in new[] { 1f, 0.65f })
                {
                    List<SiegeSpawn> plan = SiegeTuning.Plan(wave, 1, count, new System.Random(wave)), was = plan.ToList();
                    SiegeDifficulty.Apply(1, wave, plan);
                    CollectionAssert.AreEqual(was.Select(s => s.Kind), plan.Select(s => s.Kind));
                    Assert.AreEqual(wave >= SiegeTuning.BruteFrom && !SiegeTuning.IsBossWave(wave) ? 1 : 0, plan.Count(s => s.Elite), "wave " + wave);
                    Assert.IsTrue(plan.All(s => s.Vanguard == s.Elite && (!s.Elite || s.Kind == SiegeEnemyKind.Brute)));
                }
        }

        [Test]
        public void TheBossBefore_ReturnsBesideEveryBoss_FromTheSecondOn()
        {
            int top = SiegeDifficulty.Highest;
            for (int wave = 1; wave <= Last * 3; wave++)
            {
                List<SiegeSpawn> plan = SiegeTuning.Plan(wave, 1, 1f, new System.Random(wave));
                int before = plan.Count;
                SiegeDifficulty.Apply(top, wave, plan);
                List<SiegeSpawn> bosses = plan.Where(s => SiegeTuning.IsBoss(s.Kind)).ToList();
                bool two = wave % Every == 0 && wave > Every;
                Assert.AreEqual(two ? 2 : wave == Every ? 1 : 0, bosses.Count, "wave " + wave);
                Assert.AreEqual(before + (two ? 1 : 0), plan.Count);
                if (!two) continue;
                Assert.AreEqual(SiegeTuning.BossOf(wave), plan[0].Kind);
                Assert.IsFalse(plan[0].Returning);
                Assert.AreEqual(SiegeTuning.BossOf(wave - Every), plan[1].Kind);
                Assert.IsTrue(plan[1].Returning);
            }
        }

        [Test]
        public void PastTheLastWave_StrengthCompounds_AndNumbersStay()
        {
            float step = 1f + SiegeTuning.EndlessPerWave;
            Assert.AreEqual(1f, SiegeTuning.EndlessGrowth(SiegeTuning.WaveCount));
            Assert.AreEqual(2f, SiegeTuning.EndlessGrowth(SiegeTuning.WaveCount + 9), 0.01f, "doubles every nine waves");
            for (int wave = Last + 1; wave <= Last * 4; wave++)
            {
                foreach (SiegeEnemyKind kind in Kinds)
                {
                    float was = wave == Last + 1 && SiegeTuning.IsBoss(kind) ? SiegeTuning.HealthOf(SiegeEnemyKind.BossTyrant, Last, 1) : SiegeTuning.HealthOf(kind, wave - 1, 1);
                    Assert.AreEqual(step, SiegeTuning.HealthOf(kind, wave, 1) / was, 0.001f, $"{kind} on wave {wave}");
                }
                Assert.AreEqual(step, SiegeTuning.DamageGrowth(wave) / SiegeTuning.DamageGrowth(wave - 1), 0.001f);
                Assert.AreEqual(step, SiegeTuning.ShrineDamageScale(wave, true) / SiegeTuning.ShrineDamageScale(wave - 1, true), 0.001f);
                Assert.AreEqual((1 << SiegeMap.Lanes) - 1, SiegeTuning.OpenGates(wave), "every gate is open");
                Assert.AreEqual(wave % Every == 0, SiegeTuning.NextUpgradeWave(wave) == wave);

                // More of them than ever (SiegeHordeGrowthTests), but in the same time.
                int enemies = SiegeTuning.Plan(wave, 1, 1f, new System.Random(1)).Count, like = wave % Every == 0 ? Last : Last + 1;
                Assert.AreEqual(SiegeTuning.SpawnInterval(like, enemies), SiegeTuning.SpawnInterval(wave, enemies));
                Assert.Greater(SiegeRewards.Gold(SiegeEnemyKind.Swarmer, false, wave, 1), 0f);
            }
            // The bosses keep taking turns.
            for (int wave = Every; wave <= Last * 3; wave += Every)
            {
                Assert.AreEqual(SiegeTuning.BossOf(wave), SiegeTuning.BossOf(wave + Every * SiegeTuning.BossKinds));
                Assert.AreNotEqual(SiegeTuning.BossOf(wave), SiegeTuning.BossOf(wave + Every));
            }
            Assert.AreEqual(Last, SiegeTuning.NextUpgradeWave(Last));
            Assert.AreEqual(Last + Every, SiegeTuning.NextUpgradeWave(Last + 1));
        }

        // --- What is remembered ----------------------------------------------------------------------------------------------

        static SiegeRunResult Run(int tier, bool won, int cleared) => new SiegeRunResult { Tier = tier, Won = won, WavesCleared = cleared, Players = 1, Champion = "A" };

        [Test]
        public void ATier_OpensByWinningOnTheOneBelow()
        {
            Assert.AreEqual(0, SiegeProfile.OpenTier);
            SiegeProfile.RecordRun(Run(0, false, Last - 1));
            Assert.AreEqual(0, SiegeProfile.OpenTier, "opened by a defeat");
            Assert.AreEqual(Last, SiegeProfile.BestWaveOn(0));
            Assert.IsFalse(SiegeProfile.WonOn(0));
            for (int tier = 0; tier <= SiegeDifficulty.Highest; tier++)
            {
                Assert.IsFalse(SiegeProfile.WonOn(tier));
                SiegeProfile.RecordRun(Run(tier, true, Last));
                Assert.IsTrue(SiegeProfile.WonOn(tier));
                Assert.AreEqual(Mathf.Min(tier + 1, SiegeDifficulty.Highest), SiegeProfile.OpenTier);
            }
            // A win on a low tier takes nothing back.
            SiegeProfile.RecordRun(Run(0, true, Last));
            Assert.AreEqual(SiegeDifficulty.Highest, SiegeProfile.OpenTier);
            Assert.AreEqual(SiegeDifficulty.Highest + 2, SiegeProfile.Victories);
        }

        [Test]
        public void ARecord_IsKeptForEachTier_WavesPastTheVictoryIncluded()
        {
            // With a friend who had tier 3 open: the tiers in between open too, but aren't recorded as won or played.
            SiegeProfile.RecordRun(Run(3, true, Last));
            Assert.AreEqual(4, SiegeProfile.OpenTier);
            Assert.IsFalse(SiegeProfile.WonOn(0));
            Assert.IsFalse(SiegeProfile.WonOn(2));
            Assert.AreEqual(0, SiegeProfile.BestWaveOn(0));

            SiegeProfile.RecordWave(3, Last + 12);
            SiegeProfile.RecordWave(3, Last + 6);
            Assert.AreEqual(Last + 12, SiegeProfile.BestWaveOn(3));
            Assert.AreEqual(0, SiegeProfile.BestWaveOn(2));
            SiegeProfile.RecordRun(Run(3, false, 4));
            Assert.AreEqual(Last + 12, SiegeProfile.BestWaveOn(3));
            Assert.AreEqual(SiegeTuning.WaveCount, SiegeProfile.BestWave, "the older record is of the way to a victory");
            Assert.AreEqual(1, SiegeProfile.Victories);
            // Waves go on for as long as a gate stands, so a lost run may have come further than one that was won.
            SiegeProfile.RecordRun(Run(3, false, Last + 14));
            Assert.AreEqual(Last + 15, SiegeProfile.BestWaveOn(3));
            Assert.AreEqual(Last + 15, SiegeProfile.BestWave);
            Assert.AreEqual(1, SiegeProfile.Victories);

            SiegeProfile.Clear();
            Assert.AreEqual(0, SiegeProfile.OpenTier);
            for (int tier = 0; tier <= SiegeDifficulty.Highest; tier++)
            {
                Assert.AreEqual(0, SiegeProfile.BestWaveOn(tier));
                Assert.IsFalse(SiegeProfile.WonOn(tier));
            }
        }

        [Test]
        public void ProgressFromBeforeTheTiers_CountsForTierZero_AndOnlyThat()
        {
            PlayerPrefs.SetInt(SiegeProfile.Prefix + "BestWave", 9);
            Assert.AreEqual(9, SiegeProfile.BestWaveOn(0));
            Assert.AreEqual(0, SiegeProfile.OpenTier);
            PlayerPrefs.SetInt(SiegeProfile.Prefix + "BestWave", Last);
            PlayerPrefs.SetInt(SiegeProfile.Prefix + "Victories", 4);
            Assert.IsTrue(SiegeProfile.WonOn(0));
            Assert.AreEqual(1, SiegeProfile.OpenTier);

            SiegeProfile.RecordRun(Run(1, false, 6));
            Assert.AreEqual(1, SiegeProfile.OpenTier);
            Assert.AreEqual(7, SiegeProfile.BestWaveOn(1));
            Assert.AreEqual(Last, SiegeProfile.BestWaveOn(0));
            Assert.AreEqual(4, SiegeProfile.Victories);
        }

        // "Win a run with 2 or more curses" counts the one a tier starts with, though only those from relics pay.
        [Test]
        public void TheCursedVictory_CountsTheStartingCurse([Values(0, 1)] int relics)
        {
            SiegeRunResult win = Run(2, true, Last);
            win.Curses = relics;
            SiegeProfile.RecordRun(win);
            Assert.AreEqual(relics == 1, (SiegeProfile.Unlocks & SiegeProfile.CursedVictory) != 0);
        }

        [Test]
        public void RubbishInTheSave_CountsAsNotThere()
        {
            PlayerPrefs.SetString(SiegeProfile.Prefix + "TierWins", "all of them");
            PlayerPrefs.SetInt(SiegeProfile.Prefix + "TierWave1", -5);
            PlayerPrefs.SetInt(SiegeProfile.Prefix + "TierWave2", 123456);
            Assert.AreEqual(0, SiegeProfile.OpenTier);
            Assert.AreEqual(0, SiegeProfile.BestWaveOn(1));
            Assert.AreEqual(999, SiegeProfile.BestWaveOn(2), "a number no label has room for");
            PlayerPrefs.SetInt(SiegeProfile.Prefix + "TierWins", unchecked((int)0xFFFFFFC0)); // bits no tier uses
            Assert.AreEqual(0, SiegeProfile.OpenTier);
            Assert.IsFalse(SiegeProfile.WonOn(6));
            Assert.IsFalse(SiegeProfile.WonOn(-1));
        }
    }

    // The tiers and the waves past the last in a real solo run (set up as in SiegeRunTests). A solo run is a hosted session,
    // so this covers the server's side of co-op; that the others see the chosen tier needs a joined client.
    public class SiegeDifficultyTests
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        const int Last = SiegeTuning.WaveCount, Every = SiegeTuning.BossEvery;

        NetGame game;
        NetworkManager manager;

        object Field(string name) => typeof(NetGame).GetField(name, Any).GetValue(game);
        void SetField(string name, object value) => typeof(NetGame).GetField(name, Any).SetValue(game, value);
        void Call(string name, params object[] args) => typeof(NetGame).GetMethod(name, Any).Invoke(game, args);
        string Phase => Field("phase").ToString();
        int Chosen => (int)Field("siegeTier");
        static void SetSiege(string property, object value) => typeof(SiegeGame).GetProperty(property, Any).SetValue(SiegeGame.Current, value);
        static T Siege<T>(string field) => (T)typeof(SiegeGame).GetField(field, Any).GetValue(SiegeGame.Current);
        static SiegeGame Run => SiegeGame.Current;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            SiegeProfile.Prefix = SiegeDifficultyRuleTests.TestPrefix; // the player's own progress is never touched
            SiegeProfile.Clear();
            SceneManager.LoadScene(NetGame.MenuScene);
            yield return null;
            yield return null;
            game = NetGame.Instance;
            manager = game.GetComponent<NetworkManager>();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            stopChecking?.Invoke();
            stopChecking = null;
            foreach (NetPlayer friend in friends)
            {
                NetPlayer.All.Remove(friend);
                if (friend != null) Object.Destroy(friend.gameObject);
            }
            friends.Clear();
            SiegeProfile.Clear();
            SiegeProfile.Prefix = SiegeProfile.RealPrefix;
            if (manager != null) manager.Shutdown();
            yield return null;
            yield return null;
            if (game != null) Object.Destroy(game.gameObject);
            Scene last = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("After difficulty " + Time.frameCount));
            yield return SceneManager.UnloadSceneAsync(last);
        }

        static SiegeRunResult WonOn(int tier) => new SiegeRunResult { Tier = tier, Won = true, WavesCleared = Last, Players = 1, Champion = "A" };

        // From the menu into the first break of a run on this tier, opened by a victory on the one below it.
        IEnumerator StartRun(int tier)
        {
            if (tier > 0) SiegeProfile.RecordRun(WonOn(tier - 1));
            Call("StartSolo");
            Assert.AreEqual("Lobby", Phase, (string)Field("notice"));
            Call("SetTier", tier);
            Assert.AreEqual(tier, Chosen);
            Call("SetMyCharacter", System.Array.FindIndex(CharacterSelectView.Roster, c => c.prefabPath.EndsWith("_Vael")));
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
            Assert.IsNotNull(Run);
            Assert.AreEqual(tier, Run.Tier);
            NetPlayer.Local.Health.Invulnerable = true;
        }

        // The start of `wave`, whatever came before it.
        IEnumerator IntoWave(int wave)
        {
            foreach (SiegeEnemy e in SiegeEnemy.All.ToArray()) if (!e.Health.IsDead) Kill(e);
            SetSiege("Wave", wave);
            SetSiege("Stage", SiegeStage.Warmup);
            SetSiege("StageEnds", 0f);
            yield return Until(SiegeStage.Wave);
            Assert.AreEqual(wave, Run.Wave);
        }

        // Plays on, killing everything that comes, until the stage is reached.
        IEnumerator Until(SiegeStage stage, float realSeconds = 40f)
        {
            Time.timeScale = 20f;
            for (float end = Time.realtimeSinceStartup + realSeconds; Run.Stage != stage && Time.realtimeSinceStartup < end;)
            {
                Run.Shrine.Set(Run.Shrine.Max);
                foreach (SiegeEnemy e in SiegeEnemy.All.ToArray()) if (e != null && !e.Health.IsDead) Kill(e);
                if (Run.Stage == SiegeStage.Vote && Run.MyVote < 0) Run.CastVote(0);
                if (Run.Stage == SiegeStage.Boons && Run.Choosing) Run.ChooseBoon(0);
                yield return null;
            }
            Time.timeScale = 1f;
            Assert.AreEqual(stage, Run.Stage);
        }

        // Lets the wave send its enemies, untouched, until there is one like this.
        IEnumerator UntilOneIs(System.Predicate<SiegeEnemy> wanted)
        {
            Time.timeScale = 8f;
            for (float end = Time.realtimeSinceStartup + 20f; !SiegeEnemy.All.Exists(wanted) && Time.realtimeSinceStartup < end;)
            {
                Run.Shrine.Set(Run.Shrine.Max);
                yield return null;
            }
            Time.timeScale = 1f;
            Assert.IsTrue(SiegeEnemy.All.Exists(wanted), "it never came");
        }

        static void Kill(SiegeEnemy e) => e.Health.Strike(Hit.Direct(1000000f), NetPlayer.Local.gameObject, null, true);

        readonly List<NetPlayer> friends = new List<NetPlayer>();
        System.Action stopChecking;

        // Another player who isn't really there: the server only looks at who is in the list.
        void AddFriend(ulong id)
        {
            GameObject go = Object.Instantiate(Resources.Load<GameObject>("Net/Player_Varkesh"), new Vector3(4f, 0f, 0f), Quaternion.identity);
            go.SetActive(false);
            NetPlayer friend = go.GetComponent<NetPlayer>();
            typeof(NetworkBehaviour).GetProperty("OwnerClientId").SetValue(friend, id);
            NetPlayer.All.Add(friend);
            friends.Add(friend);
        }

        // --- Choosing it ------------------------------------------------------------------------------------------------------

        void Send(ulong sender, int tier, int open)
        {
            using var writer = new FastBufferWriter(8, Allocator.Temp);
            writer.WriteValueSafe(tier);
            writer.WriteValueSafe(open);
            using var reader = new FastBufferReader(writer, Allocator.Temp);
            Call("OnTierMessage", sender, reader);
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator TheServer_TakesOnlyATierThatIsOpen_AndOnlyFromTheLeader()
        {
            Call("StartSolo");
            yield return null;
            ulong host = manager.LocalClientId;
            Assert.AreEqual(0, Chosen);
            Call("SetTier", 1);
            Assert.AreEqual(0, Chosen, "locked");

            SiegeProfile.RecordRun(WonOn(1));
            Call("SetTier", 3);
            Assert.AreEqual(0, Chosen, "locked");
            Call("SetTier", 2);
            Assert.AreEqual(2, Chosen);
            Call("SetTier", -1);
            Assert.AreEqual(2, Chosen);

            // As a message: from somebody who doesn't lead it changes nothing, and nobody can claim a tier there isn't.
            Send(host + 9, 1, SiegeDifficulty.Highest);
            Assert.AreEqual(2, Chosen);
            Send(host, 4, 3);
            Assert.AreEqual(2, Chosen);
            Send(host, SiegeDifficulty.Highest + 1, 99);
            Assert.AreEqual(2, Chosen);
            Send(host, 4, SiegeDifficulty.Highest);
            Assert.AreEqual(4, Chosen);

            // Whoever leads next may not have opened it.
            SetField("tierChosenBy", host + 9);
            Call("BroadcastLobby");
            Assert.AreEqual(0, Chosen);

            // The arena modes have none of this.
            Call("SetTier", 1);
            Assert.AreEqual(1, Chosen);
            object siege = Field("mode");
            SetField("mode", System.Enum.ToObject(siege.GetType(), 0));
            Call("SetTier", 2);
            Assert.AreEqual(1, Chosen);
            SetField("mode", siege);
        }

        // --- What it does -----------------------------------------------------------------------------------------------------

        [UnityTest, Timeout(120000)]
        public IEnumerator AnOrdinaryRun_HasNoneOfTheRules()
        {
            yield return StartRun(0);
            Assert.AreEqual(0u, Run.Curses);
            Assert.AreEqual(1f, Run.RewardScale);
            Assert.AreEqual(1f, Run.BossTime);
            yield return Until(SiegeStage.Wave);
            yield return Until(SiegeStage.Vote);
            yield return Until(SiegeStage.Warmup);
            Assert.That(Run.StageRemaining, Is.InRange(SiegeTuning.BreakSeconds - 2f, SiegeTuning.BreakSeconds + 0.01f));
            SiegeEnemy brute = Run.SpawnEnemy(SiegeEnemyKind.Brute, true, new Vector3(0f, 0f, 14f));
            Assert.AreEqual(SiegeTuning.HealthOf(SiegeEnemyKind.Brute, Run.Wave, 1) * SiegeTuning.EliteHealth, brute.Health.Max, 0.01f);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator TierOne_SendsAnElite_ThatNoHuntIsAfter()
        {
            yield return StartRun(1);
            Assert.AreEqual(0u, Run.Curses, "that is tier 2");
            SetSiege("Wave", Every - 1);
            SetSiege("Risk", SiegeRisk.EliteHunt);
            SetSiege("StageEnds", 0f);
            for (int i = 0; i < 5 && Run.Stage != SiegeStage.Wave; i++) yield return null;
            Assert.AreEqual(SiegeStage.Wave, Run.Stage);
            yield return UntilOneIs(e => e.Elite && e.Id == Siege<int>("vanguard"));
            yield return UntilOneIs(e => e.Elite && e.Id != Siege<int>("vanguard"));
            Assert.AreEqual(2, SiegeEnemy.All.Count(e => e.Elite));
            Assert.IsTrue(Run.HuntActive);
            Kill(SiegeEnemy.All.Find(e => e.Elite && e.Id == Siege<int>("vanguard")));
            Assert.IsTrue(Run.HuntActive, "the wrong elite claimed the bounty");
            Kill(SiegeEnemy.All.Find(e => e.Elite && !e.Health.IsDead));
            Assert.IsFalse(Run.HuntActive);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator TierTwo_StartsUnderACurse_ThatPaysNothingByItself()
        {
            yield return StartRun(2);
            Assert.AreEqual(1, Enumerable.Range(0, SiegeCurses.Count).Count(i => (Run.Curses & 1u << i) != 0));
            Assert.AreEqual(1f, Run.RewardScale);
            Assert.AreEqual(0, Run.Result.Curses, "the account pays for every curse counted here");
            // Its line, under the first wave's number.
            string line = (string)typeof(SiegeGame).GetMethod("WaveLine", Any).Invoke(Run, null);
            Assert.IsTrue(Enumerable.Range(0, SiegeCurses.Count).Any(i => (Run.Curses & 1u << i) != 0 && line == $"{SiegeCurses.Name(i)}: {SiegeCurses.Description(i)}"), line);
            // A relic's own curse pays as it always has.
            uint curse = 1u;
            while ((Run.Curses & curse) != 0) curse <<= 1;
            typeof(SiegeGame).GetMethod("SetCurses", Any).Invoke(Run, new object[] { Run.Curses | curse });
            Assert.AreEqual(1f + SiegeTuning.RelicBonus, Run.RewardScale, 0.001f);
            Assert.AreEqual(1, Run.Result.Curses);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator TierThree_ShortensTheBreak_AndTheWavesArrival()
        {
            yield return StartRun(3);
            yield return Until(SiegeStage.Wave);
            int enemies = SiegeTuning.Plan(1, 1, Run.Modifiers.EnemyCount, new System.Random(1)).Count;
            Assert.AreEqual(SiegeTuning.SpawnInterval(1, enemies) * SiegeDifficulty.DenseArrival, Siege<float>("spawnGap"), 0.001f);
            yield return Until(SiegeStage.Vote);
            yield return Until(SiegeStage.Warmup);
            Assert.That(Run.StageRemaining, Is.InRange(SiegeDifficulty.ShortBreakSeconds - 2f, SiegeDifficulty.ShortBreakSeconds + 0.01f));
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator TierFour_QuickensABossesBlows([Values(3, 4)] int tier)
        {
            yield return StartRun(tier);
            SetSiege("Wave", Every);
            SetSiege("Stage", SiegeStage.Wave);
            Run.SpawnEnemy(SiegeEnemyKind.BossBreaker, false, NetPlayer.Local.transform.position + new Vector3(0f, 0f, 2.5f));
            // Its cone is laid down with 0.8 seconds of warning below this tier.
            float warning = 0f;
            for (float end = Time.realtimeSinceStartup + 20f; warning <= 0f && Time.realtimeSinceStartup < end;)
            {
                SiegeHazard cone = Object.FindObjectsByType<SiegeHazard>().FirstOrDefault(h => h.Spec.Shape == HazardShape.Cone);
                if (cone != null) warning = cone.Spec.Windup;
                yield return null;
            }
            Assert.AreEqual(0.8f * (tier < 4 ? 1f : SiegeDifficulty.FastBossTime), warning, 0.001f);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator TierFive_BringsTwoBosses_AndTheWaveLastsUntilBothFell([Values(false, true)] bool returningFirst)
        {
            yield return StartRun(5);
            const int wave = Every * 2;
            yield return IntoWave(wave);
            SiegeEnemyKind leads = SiegeTuning.BossOf(wave), returns = SiegeTuning.BossOf(wave - Every);
            yield return UntilOneIs(e => e.Kind == returns);
            SiegeEnemy leader = SiegeEnemy.All.Find(e => e.Kind == leads), returning = SiegeEnemy.All.Find(e => e.Kind == returns);
            Assert.IsNotNull(leader);
            float curse = Run.Modifiers.EnemyHealth;
            Assert.AreEqual(SiegeTuning.HealthOf(returns, wave, 1) * SiegeDifficulty.SecondBossHealth * curse, returning.Health.Max, 0.5f);
            Assert.AreEqual(SiegeTuning.HealthOf(leads, wave, 1) * curse, leader.Health.Max, 0.5f);

            var queue = Siege<List<SiegeSpawn>>("queue");
            Assert.IsNotEmpty(queue, "the test needs enemies still to come");
            Kill(returningFirst ? returning : leader);
            Assert.IsNotEmpty(queue, "the wave broke with a boss standing");
            Assert.AreEqual(returningFirst ? leader : returning, Run.Boss);
            Kill(returningFirst ? leader : returning);
            Assert.IsEmpty(queue);
            yield return Until(SiegeStage.Boons);
            Assert.AreEqual(2 * SiegeTuning.BoonPicks, Run.MyPicksTotal, "each of them earns its own");
        }

        // As SiegeBossTests has it for an ordinary run: on the highest tier too, one fall of a lone player just when a boss wave
        // is at its fullest must not be the end, not even under the curse that keeps them away the longest.
        [UnityTest, Timeout(120000)]
        public IEnumerator WithTwoBosses_TheShrineOutlastsARespawn([Values(Every * 2, Last)] int wave)
        {
            yield return StartRun(SiegeDifficulty.Highest);
            uint worst = Enumerable.Range(0, SiegeCurses.Count).Select(i => 1u << i).OrderByDescending(c => SiegeCurses.Modifiers(c).RespawnDelay).First();
            typeof(SiegeGame).GetMethod("SetCurses", Any).Invoke(Run, new object[] { worst });
            yield return IntoWave(wave);
            Health me = NetPlayer.Local.Health;
            Time.timeScale = 6f;
            float until = Time.time + 30f;
            for (float end = Time.realtimeSinceStartup + 15f; Time.time < until && Time.realtimeSinceStartup < end;)
            {
                me.ResetHealth();
                Run.Shrine.Set(Run.Shrine.Max);
                yield return null;
            }
            Assert.AreEqual(2, SiegeEnemy.All.Count(e => e.IsBoss));
            me.Invulnerable = false;
            me.TakeDamage(1000000f, null, true);
            Assert.IsTrue(me.IsDead);
            for (float end = Time.realtimeSinceStartup + 20f; me.IsDead && !Run.Finished && Time.realtimeSinceStartup < end;) yield return null;
            Debug.Log($"[report] wave {wave}, curses {Run.Curses}: shrine at {Run.Shrine.Normalized:P0} after a respawn with {SiegeEnemy.All.Count} enemies about");
            Assert.IsFalse(Run.Finished, "one fall ended the run");
            Assert.IsFalse(me.IsDead);
        }

        // --- After the victory --------------------------------------------------------------------------------------------------

        // Every gate down two waves before `Last`: the finale is the Tyrant and the Gatemaster, and the run is won on `Last`.
        IEnumerator WinTheRun(int tier = 0)
        {
            yield return StartRun(tier);
            yield return IntoWave(Last - 2);
            SetSiege("BreachMask", (1 << SiegeMap.Lanes) - 1);
            yield return null;
            foreach (SiegeGate gate in Run.Gates) gate.Health.Strike(Hit.Direct(1000000f), NetPlayer.Local.gameObject, null, true);
            Assert.AreEqual(Last, Run.WonAt);
            yield return Until(SiegeStage.GoOn);
        }

        // The bosses of a run won that way: the ordinary ones and the Gatemaster.
        static int BossesWith(int waves) => SiegeTuning.BossesBy(waves) + 1;

        [UnityTest, Timeout(120000)]
        public IEnumerator TheVictory_IsRecordedBeforeTheChoice_AndEndingThereIsTheRunAsItWas([Values(false, true)] bool silent)
        {
            yield return WinTheRun();
            Assert.IsFalse(Run.Finished);
            Assert.IsTrue(Run.Victory);
            Assert.IsFalse(Run.Endless);
            Assert.IsTrue(Run.Choosing);
            Assert.AreEqual(1, SiegeProfile.Victories);
            Assert.IsTrue(SiegeProfile.WonOn(0));
            Assert.AreEqual(1, SiegeProfile.OpenTier);
            CollectionAssert.Contains(Run.NewUnlocks, "Difficulty: Tier 1");
            Check();
            Assert.AreEqual("Playing", Phase);
            Assert.That(Run.StageRemaining, Is.InRange(SiegeTuning.GoOnSeconds - 5f, SiegeTuning.GoOnSeconds + 0.01f));

            if (silent) SetSiege("StageEnds", 0f);
            else Run.CastGoOn(SiegeGame.EndRun);
            yield return null;
            yield return null;
            Assert.AreEqual(SiegeStage.Won, Run.Stage);
            Check();
            Assert.AreEqual(1, SiegeProfile.Victories, "counted twice");
            Assert.AreNotEqual("Playing", Phase);

            void Check()
            {
                Assert.IsTrue(Run.Result.Won);
                Assert.AreEqual(Last, Run.Result.WavesCleared);
                Assert.AreEqual(BossesWith(Last), Run.Result.BossesKilled);
            }
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator GoingOn_BringsStrongerWaves_ThatPay_UntilTheShrineFalls_AndTheRunStaysWon()
        {
            yield return WinTheRun(1);
            // The account is paid from the result at every stage, so nothing in it may ever go down.
            SiegeRunResult before = Run.Result;
            int stages = 0;
            void Check(SiegeStage stage)
            {
                SiegeRunResult now = Run.Result;
                Assert.IsTrue(now.Won, stage.ToString());
                Assert.GreaterOrEqual(now.WavesCleared, before.WavesCleared, stage.ToString());
                Assert.GreaterOrEqual(now.BossesKilled, before.BossesKilled, stage.ToString());
                Assert.GreaterOrEqual(now.Curses, before.Curses, stage.ToString());
                Assert.AreEqual(before.Tier, now.Tier);
                before = now;
                stages++;
            }
            SiegeGame.StageChanged += Check;
            stopChecking = () => SiegeGame.StageChanged -= Check;
            Run.CastGoOn(SiegeGame.GoOn);
            yield return null;
            yield return null;
            Assert.AreEqual(SiegeStage.Boons, Run.Stage, "the last boss's cards come after all");
            Assert.AreEqual(SiegeTuning.BoonPicks, Run.MyPicksTotal);
            Assert.AreEqual(Last, Run.Result.WavesCleared);
            yield return Until(SiegeStage.Vote);
            Assert.AreEqual(Last + 1, Run.Wave);
            Assert.AreEqual(Last, SiegeProfile.BestWaveOn(1), "not reached before it starts");
            yield return Until(SiegeStage.Wave);
            Assert.AreEqual(Last + 1, SiegeProfile.BestWaveOn(1));
            Assert.IsTrue(Run.Endless);
            Assert.AreEqual(1, Run.EndlessWave);
            Assert.AreEqual(Last, Run.Result.WavesCleared);

            yield return UntilOneIs(e => e.Kind == SiegeEnemyKind.Swarmer);
            SiegeEnemy swarmer = SiegeEnemy.All.Find(e => e.Kind == SiegeEnemyKind.Swarmer);
            float gates = SiegeGateTuning.EnemyScale(SiegeMap.Lanes); // what they gave enemies lasts for the rest of the run
            Assert.AreEqual(SiegeTuning.HealthOf(SiegeEnemyKind.Swarmer, Last, 1, SiegeTheme.Court) * (1f + SiegeTuning.EndlessPerWave) * gates, swarmer.Health.Max, 0.01f);
            SiegeHero hero = SiegeHero.Of(NetPlayer.Local.gameObject);
            int gold = hero.Gold;
            Kill(swarmer);
            // One of so many is worth less than a coin: what is left over is paid with the next ones.
            for (int more = 0; more < 4; more++)
            {
                yield return UntilOneIs(e => e.Kind == SiegeEnemyKind.Swarmer && !e.Health.IsDead);
                Kill(SiegeEnemy.All.Find(e => e.Kind == SiegeEnemyKind.Swarmer && !e.Health.IsDead));
            }
            Assert.Greater(hero.Gold, gold);
            yield return Until(SiegeStage.Vote);
            Assert.AreEqual(Last + 1, Run.Result.WavesCleared);

            // Further on: a boss, cards after it, and the tier's rule still there.
            const int far = Last + Every;
            yield return IntoWave(far);
            yield return UntilOneIs(e => e.IsBoss);
            Assert.AreEqual(SiegeTuning.BossOf(far), Run.Boss.Kind);
            Assert.AreEqual(SiegeTuning.HealthOf(SiegeEnemyKind.BossTyrant, Last, 1) * SiegeTuning.EndlessGrowth(far) * gates, Run.Boss.Health.Max, 1f);
            yield return Until(SiegeStage.Boons);
            yield return Until(SiegeStage.Vote);
            yield return Until(SiegeStage.Wave);
            Assert.AreEqual(far + 1, Run.Wave);
            yield return UntilOneIs(e => e.Elite);
            Assert.AreEqual(far + 1, SiegeProfile.BestWaveOn(1));

            Run.DamageShrine(Run.Shrine.Max * 100f);
            yield return null;
            Assert.AreEqual(SiegeStage.Won, Run.Stage);
            SiegeRunResult result = Run.Result;
            Assert.IsTrue(result.Won);
            Assert.AreEqual(far, result.WavesCleared);
            Assert.AreEqual(BossesWith(far), result.BossesKilled);
            Assert.AreEqual(1, result.Tier);
            Assert.GreaterOrEqual(stages, 9, "a wave went by without a stage");
            Assert.AreNotEqual("Playing", Phase);
            Assert.AreEqual(2, SiegeProfile.Victories, "one opened the tier, the other is this run");
            Assert.AreEqual(2, SiegeProfile.OpenTier);
            Assert.AreEqual(far + 1, SiegeProfile.BestWaveOn(1));
            Assert.AreEqual(Last, SiegeProfile.BestWave);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator WhenTheUpgradesRunOut_TheRunGoesOnWithoutThem()
        {
            yield return WinTheRun();
            Assert.IsTrue(NetPlayer.Local.TryGetComponent(out SiegeBoons boons));
            int[] Cards(int seed) => SiegeBoonCatalog.Roll(boons, SiegeTuning.BoonChoices, uint.MaxValue, false, new System.Random(seed));
            for (int guard = 0; guard < 500 && Cards(guard).Length > 0; guard++) boons.Take(Cards(guard)[0]);
            Assert.IsEmpty(Cards(1), "cards never run out");
            Run.CastGoOn(SiegeGame.GoOn);
            for (float end = Time.realtimeSinceStartup + 10f; Run.Stage != SiegeStage.Vote && Time.realtimeSinceStartup < end;) yield return null;
            Assert.AreEqual(SiegeStage.Vote, Run.Stage);
            Assert.AreEqual(Last + 1, Run.Wave);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator GoingOn_TakesMoreThanHalfOfThePlayers()
        {
            yield return WinTheRun();
            SetSiege("StageEnds", float.MaxValue);
            AddFriend(7);
            AddFriend(8);
            AddFriend(9);

            Run.ServerGoOn(42, SiegeGame.GoOn);
            Run.ServerGoOn(7, 2);
            Run.ServerGoOn(7, -1);
            Assert.IsEmpty(Run.Votes, "a stranger, or no such choice");
            Run.CastGoOn(SiegeGame.GoOn);
            Run.ServerGoOn(7, SiegeGame.EndRun);
            Run.ServerGoOn(7, SiegeGame.GoOn); // may change their mind
            Run.ServerGoOn(8, SiegeGame.EndRun);
            for (int i = 0; i < 5; i++) yield return null;
            Assert.AreEqual(SiegeStage.GoOn, Run.Stage, "didn't wait for the last vote");
            Assert.IsFalse(Run.Choosing);

            // The fourth leaves without voting: two of three are left, and that is enough.
            NetPlayer.All.Remove(friends[2]);
            Run.PlayerLeft(9);
            yield return null;
            yield return null;
            Assert.AreEqual(SiegeStage.Boons, Run.Stage);
            Assert.IsEmpty(Run.Votes);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator ATie_EndsTheRun_AsAVictory()
        {
            yield return WinTheRun();
            AddFriend(7);
            Run.CastGoOn(SiegeGame.GoOn);
            yield return null;
            Assert.AreEqual(SiegeStage.GoOn, Run.Stage);
            SetSiege("StageEnds", 0f); // the other never answers
            yield return null;
            yield return null;
            Assert.AreEqual(SiegeStage.Won, Run.Stage);
            Assert.AreEqual(Last, Run.Result.WavesCleared);
        }

        // What another machine makes of the state it is sent: the victory is recorded there too, before the choice.
        [UnityTest, Timeout(120000)]
        public IEnumerator TheStateMessage_CarriesTheVictory()
        {
            yield return WinTheRun();
            SiegeProfile.Clear();
            var go = new GameObject("Other machine");
            var copy = go.AddComponent<SiegeGame>();
            typeof(SiegeGame).GetProperty("Shrine", Any).SetValue(copy, SiegeShrine.Build(Vector3.up * 50f, SiegeTuning.ShrineHealth));
            Assert.IsFalse(copy.Victory);
            var writer = new FastBufferWriter(1024, Allocator.Temp);
            Run.WriteState(ref writer);
            using (var reader = new FastBufferReader(writer, Allocator.Temp)) copy.ReceiveState(reader);
            writer.Dispose();
            Assert.IsTrue(copy.Victory);
            Assert.AreEqual(SiegeStage.GoOn, copy.Stage);
            Assert.IsTrue(copy.Result.Won);
            Assert.AreEqual(Last, copy.Result.WavesCleared);
            Assert.AreEqual(1, SiegeProfile.Victories);
            Assert.IsTrue(SiegeProfile.WonOn(0));
            Object.DestroyImmediate(copy.Shrine.gameObject);
            Object.DestroyImmediate(go);
        }
    }
}
