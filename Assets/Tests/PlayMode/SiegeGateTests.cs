using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Anathema.Combat;
using Anathema.Net;
using Anathema.Siege;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Anathema.Tests
{
    // When gates can be broken, what the finale is made of, and what all of it pays. No session needed.
    public class SiegeGateRuleTests
    {
        const int Last = SiegeTuning.WaveCount;

        [Test]
        public void Gates_AreToughAsBossesAreForTheParty_AndEachMakesEnemiesStronger()
        {
            Assert.AreEqual(1f, SiegeGateTuning.EnemyScale(0));
            Assert.AreEqual(1.15f, SiegeGateTuning.EnemyScale(1), 0.001f);
            Assert.AreEqual(1.45f, SiegeGateTuning.EnemyScale(SiegeMap.Lanes), 0.001f);
            Assert.AreEqual(2000f, SiegeGateTuning.HealthFor(1));
            Assert.AreEqual(3600f, SiegeGateTuning.HealthFor(2), 0.5f);
            Assert.AreEqual(5200f, SiegeGateTuning.HealthFor(3), 0.5f);
        }

        // No boss is skipped and none comes twice, whenever the last gate falls.
        [Test]
        public void TheFinale_HasEveryBossTheRunHasNotMet_InOrder_ThenTheGatemaster()
        {
            var all = new[] { SiegeEnemyKind.BossBreaker, SiegeEnemyKind.BossHerald, SiegeEnemyKind.BossTyrant, SiegeEnemyKind.BossGatemaster };
            for (int broken = 1; broken <= Last * 3; broken++)
            {
                int from = broken + 1, length = SiegeGateTuning.FinaleLength(from);
                var met = new List<SiegeEnemyKind>();
                for (int wave = 1; wave <= Mathf.Min(broken, Last); wave++) if (SiegeTuning.IsBossWave(wave)) met.Add(SiegeTuning.BossOf(wave));
                for (int wave = from; wave < from + length; wave++)
                {
                    SiegeEnemyKind kind = SiegeGateTuning.FinaleBoss(from, wave);
                    bool second = met.Count > 0; // the first boss of all has none before it
                    if (second) Assert.AreEqual(met[met.Count - 1], SiegeGateTuning.FinaleSecond(from, wave), "the one before it returns");
                    met.Add(kind);

                    List<SiegeSpawn> plan = SiegeGateTuning.FinalePlan(from, wave, 0), hardest = SiegeGateTuning.FinalePlan(from, wave, SiegeDifficulty.Highest);
                    CollectionAssert.AreEqual(new[] { new SiegeSpawn { Kind = kind } }, plan);
                    Assert.AreEqual(second ? 2 : 1, hardest.Count);
                    Assert.AreEqual(second, SiegeGateTuning.HasSecond(from, wave, SiegeDifficulty.Highest));
                    Assert.AreEqual(kind, hardest[0].Kind);
                    if (second) Assert.IsTrue(hardest[1].Returning);
                }
                CollectionAssert.AreEqual(all, met, "gates broken on wave " + broken);
            }
        }

        // Breaking the gates early must not make the finale any easier: that is what the players have to judge.
        [Test]
        public void TheFinalBosses_AreAsStrong_WheneverTheyCome()
        {
            Assert.AreEqual(Last, SiegeGateTuning.FinaleStrength);
            foreach (int players in new[] { 1, 2, 3 })
            {
                float tyrant = SiegeTuning.HealthOf(SiegeEnemyKind.BossTyrant, Last, players), last = SiegeGateTuning.FinaleHealthOf(SiegeEnemyKind.BossGatemaster, players);
                foreach (SiegeEnemyKind kind in new[] { SiegeEnemyKind.BossBreaker, SiegeEnemyKind.BossHerald, SiegeEnemyKind.BossTyrant })
                    Assert.AreEqual(tyrant * 1.5f, SiegeGateTuning.FinaleHealthOf(kind, players), 0.5f, "tougher than the last wave's, who comes with others");
                Assert.AreEqual(tyrant * 2.5f, last, 0.5f, "and the last one the toughest");
                for (int wave = 1; wave <= Last + 1; wave++) Assert.AreEqual(last, SiegeTuning.HealthOf(SiegeEnemyKind.BossGatemaster, wave, players), 0.01f);
            }
        }

        [Test]
        public void TheWarden_IsABossThatLeadsNothing_AsStrongAsTheGatesThatFell()
        {
            Assert.AreEqual(8, SiegeGateTuning.WardenStrength(1, 1));
            Assert.AreEqual(11, SiegeGateTuning.WardenStrength(2, 1));
            Assert.AreEqual(14, SiegeGateTuning.WardenStrength(3, 1));
            Assert.AreEqual(12, SiegeGateTuning.WardenStrength(1, 12), "never weaker than the wave it comes out on");
            Assert.IsTrue(SiegeTuning.IsBoss(SiegeEnemyKind.GateWarden));
            Assert.IsFalse(SiegeTuning.LeadsWave(SiegeEnemyKind.GateWarden));
            Assert.IsTrue(SiegeTuning.LeadsWave(SiegeEnemyKind.BossGatemaster));
            foreach (SiegeEnemyKind grunt in new[] { SiegeEnemyKind.Swarmer, SiegeEnemyKind.Marksman, SiegeEnemyKind.Brute }) Assert.IsFalse(SiegeTuning.IsBoss(grunt));
            foreach (int wave in new[] { 6, 14 })
            {
                Assert.AreEqual(SiegeRewards.Gold(SiegeEnemyKind.BossBreaker, false, wave, 1) * SiegeGateTuning.WardenReward, SiegeRewards.Gold(SiegeEnemyKind.GateWarden, false, wave, 1), 0.01f);
                Assert.AreEqual(SiegeRewards.Gold(SiegeEnemyKind.GateWarden, false, wave, 1), SiegeRewards.Gold(SiegeEnemyKind.GateWarden, false, wave, 3), 0.01f, "shared by nobody");
                Assert.Less(SiegeTuning.HealthOf(SiegeEnemyKind.GateWarden, wave, 1), SiegeTuning.HealthOf(SiegeTuning.BossOf(wave), wave, 1));
            }
        }

        static int Pay(SiegeRunResult run) => SiegeAccountRewards.Total(SiegeAccountRewards.Itemise(run, false));

        // Breaking gates must never make a run worth less to the account than the same waves with the gates standing, however the
        // finale ends.
        [Test]
        public void BreakingGates_NeverPaysTheAccountLess()
        {
            int won = Pay(new SiegeRunResult { Won = true, WavesCleared = Last, BossesKilled = 3 });
            for (int broken = 1; broken <= Last * 2; broken++)
            {
                int length = SiegeGateTuning.FinaleLength(broken + 1), before = SiegeTuning.BossesBy(broken);
                for (int beaten = 0; beaten <= length; beaten++)
                {
                    var run = new SiegeRunResult { Won = beaten == length, WavesCleared = broken + beaten, BossesKilled = before + beaten, GatesDown = SiegeMap.Lanes };
                    var without = new SiegeRunResult { WavesCleared = run.WavesCleared, BossesKilled = SiegeTuning.BossesBy(run.WavesCleared) };
                    Assert.Greater(Pay(run), Pay(without), $"gates down on wave {broken}, {beaten} beaten");
                    // Sooner than that nobody wins; even then it is more than its waves pay by themselves.
                    if (run.Won && broken >= SiegeTuning.BossEvery) Assert.GreaterOrEqual(Pay(run), won, "won after wave " + broken);
                }
            }
            for (int gates = 0; gates < SiegeMap.Lanes; gates++)
                Assert.AreEqual(38 + gates * SiegeAccountRewards.Gate, Pay(new SiegeRunResult { WavesCleared = 7, BossesKilled = 1, GatesDown = gates }));
            CollectionAssert.AreEqual(new[] { "7 waves cleared", "1 boss defeated", "2 gates destroyed" },
                SiegeAccountRewards.Itemise(new SiegeRunResult { WavesCleared = 7, BossesKilled = 1, GatesDown = 2 }, false).Select(l => l.Label));
        }
    }

    // Breakable gates in a run played alone: breaking them, the wardens they let out, the finale and what follows it.
    public class SiegeGateTests
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        const int Full = SiegeTuning.BossEvery, Lanes = SiegeMap.MaxLanes, Last = SiegeTuning.WaveCount; // Full: from here on every lane is in use

        NetGame game;
        NetworkManager manager;

        object Field(string name) => typeof(NetGame).GetField(name, Any).GetValue(game);
        void SetField(string name, object value) => typeof(NetGame).GetField(name, Any).SetValue(game, value);
        void Call(string name, params object[] args) => typeof(NetGame).GetMethod(name, Any).Invoke(game, args);
        string Phase => Field("phase").ToString();
        static void SetSiege(string property, object value) => typeof(SiegeGame).GetProperty(property, Any).SetValue(SiegeGame.Current, value);
        static SiegeGame Run => SiegeGame.Current;
        static SiegeHero Hero => SiegeHero.Of(NetPlayer.Local.gameObject);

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
            SiegeProfile.Clear();
            SiegeProfile.Prefix = SiegeProfile.RealPrefix;
            if (manager != null) manager.Shutdown();
            yield return null;
            yield return null;
            if (game != null) Object.Destroy(game.gameObject);
            Scene last = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("After gates " + Time.frameCount));
            yield return SceneManager.UnloadSceneAsync(last);
        }

        // From the menu into the first break of a run on this tier, opened by a victory on the one below it.
        IEnumerator StartRun(int tier = 0)
        {
            if (tier > 0) SiegeProfile.RecordRun(new SiegeRunResult { Tier = tier - 1, Won = true, WavesCleared = SiegeTuning.WaveCount, Players = 1, Champion = "A" });
            Call("StartSolo");
            Assert.AreEqual("Lobby", Phase, (string)Field("notice"));
            Call("SetTier", tier);
            Call("SetMyCharacter", System.Array.FindIndex(CharacterSelectView.Roster, c => c.prefabPath.EndsWith("_Psyker")));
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
            NetPlayer.Local.Health.Invulnerable = true;
        }

        // The start of `wave`, whatever came before it, with its enemies still to come.
        IEnumerator IntoWave(int wave)
        {
            foreach (SiegeEnemy e in SiegeEnemy.All.ToArray()) if (!e.Health.IsDead) Kill(e);
            SetSiege("Wave", wave);
            SetSiege("BreachMask", SiegeTuning.OpenGates(wave) & ~Run.FallenMask);
            SetSiege("Stage", SiegeStage.Warmup);
            SetSiege("StageEnds", 0f);
            for (int i = 0; i < 5 && Run.Stage != SiegeStage.Wave; i++) yield return null;
            yield return null;
            Assert.AreEqual(SiegeStage.Wave, Run.Stage);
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

        static void Kill(SiegeEnemy e) => e.Health.Strike(Hit.Direct(1000000f), NetPlayer.Local.gameObject, null, true);
        static void Break(int lane) => Run.Gates[lane].Health.Strike(Hit.Direct(1000000f), NetPlayer.Local.gameObject, null, true);
        static List<SiegeSpawn> Queue => (List<SiegeSpawn>)typeof(SiegeGame).GetField("queue", Any).GetValue(Run);
        static void ClearTheField() { foreach (SiegeEnemy e in SiegeEnemy.All.ToArray()) if (e != null && !e.Health.IsDead) Kill(e); }
        static float Gold(SiegeEnemyKind kind) => SiegeRewards.Gold(kind, false, Run.Wave, 1);

        static int LaneOf(Vector3 at)
        {
            int nearest = 0;
            for (int i = 1; i < Lanes; i++)
                if (Vector3.Distance(at, SiegeMap.Gate(i)) < Vector3.Distance(at, SiegeMap.Gate(nearest))) nearest = i;
            return nearest;
        }

        static List<SiegeEnemyKind> Kinds => SiegeEnemy.All.Where(e => !e.Health.IsDead).Select(e => e.Kind).ToList();

        // Every gate down on the first wave that uses them all.
        [UnityTest, Timeout(300000)]
        public IEnumerator BreakingEveryGate_BringsTheFinalBosses_AndBeatingThemWinsTheRun()
        {
            yield return StartRun();
            yield return IntoWave(Full);
            for (int lane = 0; lane < Lanes; lane++) Break(lane);
            Assert.AreEqual(Lanes, Run.GatesDown);
            Assert.AreEqual(Full + 1, Run.FinaleFrom);
            Assert.AreEqual(Lanes, Kinds.Count(k => k == SiegeEnemyKind.GateWarden));
            Assert.AreEqual(0, Run.BreachMask);
            Assert.AreEqual(0, Queue.Count);
            // Something still waiting to come out of a gate, with none left: it waits, and the game goes on.
            Queue.Add(new SiegeSpawn { Kind = SiegeEnemyKind.Swarmer });
            for (int i = 0; i < 3; i++) yield return null;
            Assert.AreEqual(1, Queue.Count);
            Queue.Clear();

            var met = new List<SiegeEnemyKind>();
            int paid = 0;
            void Check(SiegeStage stage)
            {
                if (stage == SiegeStage.Wave) met.Add(Run.FinaleBossOf(Run.Wave));
                Assert.GreaterOrEqual(SiegeAccountRewards.Total(SiegeAccountRewards.Itemise(Run.Result, false)), paid, stage.ToString());
                paid = SiegeAccountRewards.Total(SiegeAccountRewards.Itemise(Run.Result, false));
            }
            SiegeGame.StageChanged += Check;
            try { yield return Until(SiegeStage.GoOn, 100f); }
            finally { SiegeGame.StageChanged -= Check; }
            CollectionAssert.AreEqual(new[] { SiegeEnemyKind.BossHerald, SiegeEnemyKind.BossTyrant, SiegeEnemyKind.BossGatemaster }, met);
            Assert.IsTrue(Run.Victory);
            Assert.AreEqual(Full + 3, Run.Result.WavesCleared);
            Assert.AreEqual(4, Run.Result.BossesKilled);
            Assert.AreEqual(100, paid);

            Run.CastGoOn(SiegeGame.GoOn);
            yield return Until(SiegeStage.Vote);
            Assert.AreEqual(Full + 4, Run.Wave);
            Assert.IsTrue(Run.Endless);
            Assert.AreEqual(1, Run.EndlessWave);
            Assert.AreEqual(0, Run.FallenMask);
            Assert.AreEqual((1 << Lanes) - 1, Run.BreachMask);
            Assert.IsTrue(Enumerable.Range(0, Lanes).All(i => Run.GateState(i) == SiegeGateState.Sealed));
        }

        // Whoever goes for the final bosses early misses the events that were still to come, and gets none after them.
        [UnityTest, Timeout(300000)]
        public IEnumerator OnceTheLastGateIsDown_NoEventIsHeld_AndNoDuelOffered()
        {
            yield return StartRun();
            typeof(SiegeGame).GetField("duelChance", Any).SetValue(Run, 1f);
            yield return IntoWave(SiegeEventTuning.SurvivalAfter);
            Assert.IsFalse(Run.EventsOver);
            var seen = new List<SiegeStage>();
            void Note(SiegeStage stage)
            {
                seen.Add(stage);
                if (stage == SiegeStage.Vote) CollectionAssert.DoesNotContain(Run.VoteOptions, SiegeRisk.Duel);
            }
            SiegeGame.StageChanged += Note;
            try
            {
                foreach (int lane in Enumerable.Range(0, Lanes)) Run.Gates[lane].Health.Invulnerable = false;
                for (int lane = 0; lane < Lanes; lane++) Break(lane);
                Assert.IsTrue(Run.EventsOver);
                yield return Until(SiegeStage.GoOn, 100f); // the waves pass 6 and 9 meanwhile, or the like
                Run.CastGoOn(SiegeGame.GoOn);
                yield return Until(SiegeStage.Vote);
            }
            finally { SiegeGame.StageChanged -= Note; }
            CollectionAssert.DoesNotContain(seen, SiegeStage.Event);
        }

        // With a gate down, a pack comes out of the ones that still stand, all of it.
        [UnityTest, Timeout(120000)]
        public IEnumerator APack_NeverComesOutOfADestroyedGate()
        {
            yield return StartRun();
            yield return IntoWave(Full + 1);
            Break(0);
            ClearTheField();
            int waiting = Queue.Count;
            for (int packs = 0; packs < 4; packs++)
            {
                typeof(SiegeGame).GetField("nextSpawn", Any).SetValue(Run, 0f);
                yield return null;
                Assert.Greater(SiegeEnemy.All.Count, 1);
                foreach (SiegeEnemy e in SiegeEnemy.All) Assert.AreNotEqual(0, LaneOf(e.transform.position));
                waiting -= SiegeEnemy.All.Count;
                Assert.AreEqual(waiting, Queue.Count);
                ClearTheField();
            }
        }

        // --- When a gate can be damaged -----------------------------------------------------------------------------------------

        [UnityTest, Timeout(120000)]
        public IEnumerator AGate_CanOnlyBeDamaged_WhileEnemiesAreStillToCome_ThroughThatGate()
        {
            yield return StartRun();
            yield return IntoWave(Full - 1); // uses two lanes
            for (int lane = 0; lane < Lanes; lane++)
            {
                bool used = (Run.BreachMask & 1 << lane) != 0;
                Assert.AreEqual(used ? SiegeGateState.Open : SiegeGateState.Closed, Run.GateState(lane));
                if (used) continue;
                Break(lane);
                Assert.AreEqual(1f, Run.Gates[lane].Health.Normalized, "nobody comes through this one");
            }

            yield return IntoWave(Full + 1);
            Assert.IsTrue(Enumerable.Range(0, Lanes).All(i => Run.GateState(i) == SiegeGateState.Open));
            Run.Gates[1].Health.Strike(Hit.Direct(100f), NetPlayer.Local.gameObject, null, true);
            float left = Run.Gates[1].Health.Current;
            Assert.Less(left, Run.Gates[1].Health.Max);
            // One enemy left alive doesn't keep them open.
            Queue.Clear();
            Run.SpawnEnemy(SiegeEnemyKind.Brute, false, new Vector3(8f, 0f, 8f)).Health.Invulnerable = true;
            yield return null;
            Assert.AreEqual(SiegeGateState.Closed, Run.GateState(1));
            Break(1);
            Assert.AreEqual(left, Run.Gates[1].Health.Current);
            foreach (SiegeEnemy e in SiegeEnemy.All) e.Health.Invulnerable = false;
            ClearTheField();
            yield return Until(SiegeStage.Vote);
            Assert.AreEqual(SiegeGateState.Closed, Run.GateState(1));
            Break(1);
            yield return Until(SiegeStage.Wave);
            yield return null;
            Assert.AreEqual(SiegeGateState.Open, Run.GateState(1));
            Assert.AreEqual(left, Run.Gates[1].Health.Current, "damage stays from one wave to the next");
            Assert.AreEqual(0, Run.GatesDown);
        }

        // --- One gate down ------------------------------------------------------------------------------------------------------

        [UnityTest, Timeout(120000)]
        public IEnumerator ADestroyedGate_ShutsItsLane_AndTheWaveIsAsLarge_AndPaysTheSame([Values(0, 1, 2)] int lane)
        {
            yield return StartRun();
            yield return IntoWave(Full + 1);
            foreach (SiegeEnemy e in SiegeEnemy.All.ToArray()) Kill(e);
            int before = Run.GoldEarned(Hero), toCome = Queue.Count;
            float worth = Queue.Sum(s => Gold(s.Kind));
            Break(lane);
            Assert.AreEqual(SiegeGateState.Fallen, Run.GateState(lane));
            Assert.AreEqual(1 << lane, Run.FallenMask);
            Assert.AreEqual(toCome, Queue.Count);
            CollectionAssert.AreEqual(new[] { SiegeEnemyKind.GateWarden }, Kinds);
            Assert.AreEqual(lane, LaneOf(SiegeEnemy.All[0].transform.position));
            Assert.IsNull(Run.Boss, "a warden leads nothing");
            Kill(SiegeEnemy.All[0]);
            worth += Gold(SiegeEnemyKind.GateWarden);

            int came = 0;
            var lanes = new HashSet<int>();
            Time.timeScale = 20f;
            for (float end = Time.realtimeSinceStartup + 40f; Run.Stage == SiegeStage.Wave && Time.realtimeSinceStartup < end;)
            {
                foreach (SiegeEnemy e in SiegeEnemy.All.ToArray())
                {
                    came++;
                    lanes.Add(LaneOf(e.transform.position));
                    Kill(e);
                }
                yield return null;
            }
            Time.timeScale = 1f;
            Assert.AreEqual(toCome, came);
            CollectionAssert.AreEquivalent(Enumerable.Range(0, Lanes).Where(i => i != lane), lanes);
            Assert.AreEqual(worth, Run.GoldEarned(Hero) - before, 1.01f, "the wave paid something else");

            // For the rest of the run.
            Assert.AreEqual(SiegeStage.Boons, Run.Stage, "the warden earned an upgrade");
            Assert.AreEqual(SiegeGateTuning.WardenPicks, Run.MyPicksTotal);
            Assert.AreEqual(1, Run.BossesDown, "a warden doesn't count as a boss");
            yield return Until(SiegeStage.Vote);
            Assert.AreEqual(((1 << Lanes) - 1) & ~(1 << lane), Run.BreachMask);
            for (int i = 0; i < 40; i++)
                Assert.AreNotEqual(lane, LaneOf(SiegeMap.HoldPoint(new System.Random(i), Run.BreachMask)), "ground to hold where nobody comes");
        }

        // Nobody can hold ground where no enemy comes any more, and nobody loses what they have held.
        [UnityTest, Timeout(120000)]
        public IEnumerator GroundToHold_MovesOutOfALaneThatIsShut()
        {
            yield return StartRun();
            yield return IntoWave(Full + 1);
            SetSiege("Risk", SiegeRisk.HoldGround);
            SetSiege("HoldPoint", SiegeMap.HoldPoint(new System.Random(1), 1 << 1));
            SetSiege("HoldProgress", 0.4f);
            Assert.IsTrue(Run.HoldActive);
            Vector3 marked = Run.HoldPoint;
            Break(0);
            Assert.AreEqual(marked, Run.HoldPoint, "another lane's gate");
            Break(1);
            Assert.AreEqual(2, LaneOf(Run.HoldPoint));
            Assert.AreEqual(0.4f, Run.HoldProgress, 0.001f);
            Break(2); // no lane is left to move it to
            Assert.AreEqual(2, LaneOf(Run.HoldPoint));
        }

        // An upgrade that raises all damage does so against a gate; one for slowed or elite enemies has nothing to do there.
        [UnityTest, Timeout(120000)]
        public IEnumerator UpgradesThatRaiseAllDamage_CountAgainstAGate()
        {
            yield return StartRun();
            yield return IntoWave(Full + 1);
            GameObject hero = NetPlayer.Local.gameObject;
            float plain = Lost();
            hero.GetComponent<SiegeBoons>().Take(SiegeBoonCatalog.BreakersEye);
            Assert.AreEqual(plain, Lost(), 0.01f);
            hero.GetComponent<SiegeBoons>().Take(SiegeBoonCatalog.GlassOath);
            Assert.AreEqual(plain * (1f + SiegeBoonTuning.OathDealt), Lost(), 0.01f);

            float Lost()
            {
                Health gate = Run.Gates[0].Health;
                float before = gate.Current;
                gate.Strike(Hit.Direct(50f), hero, null, true);
                return before - gate.Current;
            }
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator TheWave_GoesOnUntilTheWardenHasFallen_AndItsBossDoesntTakeItAlong()
        {
            yield return StartRun();
            yield return IntoWave(Full);
            Assert.AreEqual(SiegeEnemyKind.BossBreaker, Run.Boss.Kind);
            Break(2);
            SiegeEnemy warden = SiegeEnemy.All.Single(e => e.Kind == SiegeEnemyKind.GateWarden);
            Kill(Run.Boss);
            Assert.IsEmpty(Queue, "the attack breaks with its leader");
            Assert.IsFalse(warden.Health.IsDead);
            CollectionAssert.AreEqual(new[] { SiegeEnemyKind.GateWarden }, Kinds);
            for (int i = 0; i < 10; i++) yield return null;
            Assert.AreEqual(SiegeStage.Wave, Run.Stage);
            Assert.AreEqual(1, Run.EnemiesLeft);
            Kill(warden);
            yield return null;
            yield return null;
            Assert.AreEqual(SiegeStage.Boons, Run.Stage);
            Assert.AreEqual(SiegeTuning.BoonPicks + SiegeGateTuning.WardenPicks, Run.MyPicksTotal);
        }

        // The other way round: a warden that falls leaves the wave as it is.
        [UnityTest, Timeout(120000)]
        public IEnumerator AWardensFall_LeavesTheWaveAsItIs()
        {
            yield return StartRun();
            yield return IntoWave(Full);
            Break(0);
            int toCome = Queue.Count;
            Kill(SiegeEnemy.All.Single(e => e.Kind == SiegeEnemyKind.GateWarden));
            Assert.AreEqual(toCome, Queue.Count);
            Assert.AreEqual(SiegeEnemyKind.BossBreaker, Run.Boss.Kind);
        }

        // --- The last gate ------------------------------------------------------------------------------------------------------

        [UnityTest, Timeout(120000)]
        public IEnumerator TheLastGate_CallsTheRestOff_AndPaysForIt_ButLetsNoEliteOff()
        {
            yield return StartRun();
            yield return IntoWave(Full + 1);
            Break(0);
            Break(1);
            ClearTheField();
            Queue.Add(new SiegeSpawn { Kind = SiegeEnemyKind.Brute, Elite = true });
            float worth = Queue.Where(s => !s.Elite).Sum(s => Gold(s.Kind)), xp = Hero.Xp;
            int before = Run.GoldEarned(Hero);
            Break(2);
            Assert.IsEmpty(Queue);
            Assert.AreEqual(0, Run.BreachMask);
            Assert.AreEqual(worth, Run.GoldEarned(Hero) - before, 1.01f);
            Assert.Greater(Hero.Xp, xp);
            CollectionAssert.AreEquivalent(new[] { SiegeEnemyKind.GateWarden, SiegeEnemyKind.Brute }, Kinds);
            Assert.IsTrue(SiegeEnemy.All.All(e => LaneOf(e.transform.position) == 2));
            Assert.AreEqual(Run.Wave + 1, Run.FinaleFrom);
            Assert.IsFalse(Run.InFinale, "this wave still has to be won");
            yield return null;
            Assert.AreEqual(SiegeStage.Wave, Run.Stage);
        }

        // As early as it can be done: possible, but the bosses are what they would be at the end of the run.
        [UnityTest, Timeout(180000)]
        public IEnumerator BrokenOnTheFirstWave_TheGatesBringEveryBoss_AtFullStrength()
        {
            yield return StartRun();
            yield return IntoWave(1);
            float early = Run.EnemyDamageScale;
            for (int down = 0; down < Lanes; down++)
            {
                int[] open = Enumerable.Range(0, Lanes).Where(i => Run.GateState(i) == SiegeGateState.Open).ToArray();
                Assert.AreEqual(1, open.Length, "the first wave uses one lane, and another one once that is shut");
                Assert.AreEqual(1 << open[0], Run.BreachMask);
                Break(open[0]);
                Assert.AreEqual(down + 1, Run.GatesDown);
            }
            Assert.AreEqual(2, Run.FinaleFrom);
            Assert.AreEqual(4, Run.FinaleBosses);
            Assert.AreEqual(5, Run.WonAt);
            Assert.AreEqual(early * SiegeGateTuning.EnemyScale(Lanes), Run.EnemyDamageScale, 0.001f, "this wave's enemies, for the rest of it");
            CollectionAssert.AreEqual(new[] { 1, 2, 3 }.Select(down => Mathf.Round(SiegeTuning.HealthOf(SiegeEnemyKind.GateWarden, SiegeGateTuning.WardenStrength(down, 1), 1) * SiegeGateTuning.EnemyScale(down))),
                SiegeEnemy.All.Where(e => e.Kind == SiegeEnemyKind.GateWarden).Select(e => Mathf.Round(e.Health.Max)));

            CollectionAssert.AreEqual(new[] { 8, 11, 14 }.Select(wave => SiegeTuning.DamageGrowth(wave) * SiegeGateTuning.EnemyScale(Lanes)),
                SiegeEnemy.All.Where(e => e.Kind == SiegeEnemyKind.GateWarden).Select(e => Run.DamageScaleOf(e)));

            foreach (SiegeEnemyKind kind in new[] { SiegeEnemyKind.BossBreaker, SiegeEnemyKind.BossHerald, SiegeEnemyKind.BossTyrant, SiegeEnemyKind.BossGatemaster })
            {
                yield return Until(SiegeStage.Warmup);
                yield return Until(SiegeStage.Wave);
                yield return null;
                CollectionAssert.AreEqual(new[] { kind }, Kinds);
                Assert.AreEqual(SiegeGateTuning.FinaleHealthOf(kind, 1), Run.Boss.Health.Max, 0.5f);
                Assert.AreEqual(SiegeTuning.DamageGrowth(Last), Run.EnemyDamageScale, 0.001f);
                Assert.AreEqual(Run.EnemyDamageScale * (kind == SiegeEnemyKind.BossGatemaster ? 1.25f : 1f), Run.DamageScaleOf(Run.Boss), 0.001f);
                float before = Run.Shrine.Current;
                Run.DamageShrine(10f, true);
                Assert.AreEqual(10f * SiegeTuning.ShrineDamageScale(Last, true) * SiegeGateTuning.FinaleShrine, before - Run.Shrine.Current, 0.01f);
                Assert.AreEqual(SiegeTuning.HealthOf(SiegeEnemyKind.Swarmer, Last, 1, SiegeTheme.Court), Run.SpawnEnemy(SiegeEnemyKind.Swarmer, false, new Vector3(8f, 0f, 8f)).Health.Max, 0.01f, "whoever it calls");
            }
            yield return Until(SiegeStage.GoOn);
            Assert.AreEqual(5, Run.Wave);
            Assert.AreEqual(4, Run.Result.BossesKilled);

            // The waves after it are ordinary ones again.
            Run.CastGoOn(SiegeGame.GoOn);
            yield return Until(SiegeStage.Wave);
            Assert.AreEqual(6, Run.Wave);
            Assert.AreEqual(SiegeTuning.DamageGrowth(6) * SiegeGateTuning.EnemyScale(Lanes), Run.EnemyDamageScale, 0.001f);
        }

        // The finale's own pace: no votes, a full break before it and short ones inside it, a boss alone on the field.
        [UnityTest, Timeout(180000)]
        public IEnumerator TheFinalBosses_ComeOneByOne_WithUpgradesAndAShortBreakBetween()
        {
            yield return StartRun();
            yield return IntoWave(12);
            for (int lane = 0; lane < Lanes; lane++) Break(lane);
            Assert.AreEqual(13, Run.NextUpgradeWave(12));
            var stages = new List<SiegeStage>();
            var breaks = new List<float>();
            void Note(SiegeStage stage)
            {
                stages.Add(stage);
                if (stage == SiegeStage.Warmup) breaks.Add(Run.StageRemaining);
            }
            SiegeGame.StageChanged += Note;
            try
            {
                yield return Until(SiegeStage.Wave);
                Assert.AreEqual(12, Run.Wave);
                ClearTheField();
                yield return null;
                yield return null;
                yield return Until(SiegeStage.Warmup);
                Assert.IsTrue(Run.InFinale);
                Assert.AreEqual(1, Run.FinaleNumber);
                Assert.AreEqual(2, Run.FinaleBosses);
                yield return Until(SiegeStage.Wave);
                yield return null;
                CollectionAssert.AreEqual(new[] { SiegeEnemyKind.BossTyrant }, Kinds, "nobody comes with them");
                Assert.AreEqual(SiegeGateTuning.FinaleHealthOf(SiegeEnemyKind.BossTyrant, 1), Run.Boss.Health.Max, 0.5f);
                Assert.IsTrue(Enumerable.Range(0, Lanes).All(i => Run.GateState(i) == SiegeGateState.Fallen));
                Kill(Run.Boss);
                yield return null;
                yield return null;
                Assert.AreEqual(SiegeTuning.BoonPicks, Run.MyPicksTotal);
                Assert.AreEqual(3, Run.BossesDown);
                Assert.AreEqual(0, Run.NextUpgradeWave(14), "the last one ends the run");
                yield return Until(SiegeStage.GoOn);
            }
            finally { SiegeGame.StageChanged -= Note; }
            CollectionAssert.DoesNotContain(stages, SiegeStage.Vote);
            Assert.AreEqual(2, breaks.Count);
            Assert.AreEqual(SiegeTuning.BreakSeconds, breaks[0], 0.1f);
            Assert.AreEqual(SiegeGateTuning.FinalePause, breaks[1], 0.1f);
            Assert.AreEqual(14, Run.Result.WavesCleared);
            Assert.AreEqual(4, Run.Result.BossesKilled);
        }

        // The Tyrant comes when he always does, as the first of two.
        [UnityTest, Timeout(180000)]
        public IEnumerator LosingToTheLastBoss_IsADefeat_ThatPaysNoLessThanTheWavesAlone()
        {
            yield return StartRun();
            yield return IntoWave(Last - 1);
            for (int lane = 0; lane < Lanes; lane++) Break(lane);
            Assert.AreEqual(Last, Run.FinaleFrom);
            Assert.AreEqual(Last + 1, Run.WonAt);
            ClearTheField();
            yield return null;
            yield return null;
            yield return Until(SiegeStage.Warmup);
            yield return Until(SiegeStage.Wave);
            Assert.AreEqual(Last, Run.Wave);
            Assert.AreEqual(SiegeEnemyKind.BossTyrant, Run.FinaleBossOf(Run.Wave));
            ClearTheField();
            yield return null;
            yield return null;
            yield return Until(SiegeStage.Warmup);
            Assert.IsFalse(Run.Victory);
            yield return Until(SiegeStage.Wave);
            Assert.AreEqual(Last + 1, Run.Wave);
            Assert.IsFalse(Run.Endless);
            Assert.AreEqual(0, SiegeProfile.Victories);
            Run.DamageShrine(Run.Shrine.Max * 100f);
            yield return null;
            Assert.AreEqual(SiegeStage.Lost, Run.Stage);
            Assert.IsFalse(Run.Result.Won);
            Assert.AreEqual(0, SiegeProfile.Victories);
            Assert.IsFalse(PlayerAccount.HasWon("Vael"));
            Assert.AreEqual(Last * SiegeAccountRewards.Wave + 3 * SiegeAccountRewards.Boss + Lanes * SiegeAccountRewards.Gate, Run.Account.Sigils);
        }

        // An early victory: the ordinary waves that were left come after it, without a second victory on the way.
        [UnityTest, Timeout(300000)]
        public IEnumerator EndlessWaves_AfterAnEarlyFinale_PassTheLastWaveWithoutWinningAgain()
        {
            yield return StartRun();
            yield return IntoWave(9);
            for (int lane = 0; lane < Lanes; lane++) Break(lane);
            yield return Until(SiegeStage.GoOn, 60f);
            Assert.AreEqual(12, Run.Wave);
            Assert.AreEqual(1, SiegeProfile.Victories);
            int bosses = Run.BossesDown, victories = 0;
            Assert.AreEqual(4, bosses);
            void Heard(string title, string line) { if (title == "VICTORY") victories++; }
            SiegeGame.Announced += Heard;
            try
            {
                Run.CastGoOn(SiegeGame.GoOn);
                yield return Until(SiegeStage.Wave);
                Assert.AreEqual(13, Run.Wave);
                Assert.IsTrue(Run.Endless);
                Break(0);
                Assert.AreEqual(1f, Run.Gates[0].Health.Normalized, "a rebuilt gate can't be broken again");
                yield return IntoWave(Last);
                Assert.AreEqual(SiegeEnemyKind.BossTyrant, Run.Boss.Kind);
                Assert.AreEqual(SiegeTuning.HealthOf(SiegeEnemyKind.BossTyrant, Last, 1) * SiegeGateTuning.EnemyScale(Lanes), Run.Boss.Health.Max, 0.5f);
                ClearTheField();
                yield return null;
                yield return null;
                Assert.AreEqual(SiegeStage.Boons, Run.Stage);
                Assert.AreEqual(bosses + 1, Run.BossesDown);
                yield return Until(SiegeStage.Wave);
                Assert.AreEqual(Last + 1, Run.Wave);
                Assert.AreEqual(4, Run.EndlessWave);
            }
            finally { SiegeGame.Announced -= Heard; }
            Assert.AreEqual(0, victories);
            Assert.AreEqual(1, SiegeProfile.Victories);
            Assert.AreEqual(Lanes, Run.Result.GatesDown);
        }

        // Nobody wins by waiting: the waves go on past the last boss, stronger each time, until the last gate is down as well.
        [UnityTest, Timeout(240000)]
        public IEnumerator WithAGateStanding_NoWaveWinsTheRun_AndEnemiesKeepGrowing()
        {
            yield return StartRun();
            yield return IntoWave(Last - 1);
            Break(0);
            Break(1);
            yield return IntoWave(Last);
            Assert.AreEqual(SiegeGateState.Open, Run.GateState(2));
            Assert.AreEqual(1 << 2, Run.BreachMask);
            Assert.AreEqual(SiegeTuning.HealthOf(SiegeEnemyKind.BossTyrant, Last, 1) * SiegeGateTuning.EnemyScale(2), Run.Boss.Health.Max, 0.5f);
            ClearTheField();
            yield return null;
            yield return null;
            Assert.AreEqual(SiegeStage.Boons, Run.Stage, "the last boss earns upgrades like any other");
            Assert.IsFalse(Run.Victory);
            yield return Until(SiegeStage.Wave);
            Assert.AreEqual(Last + 1, Run.Wave);
            Assert.IsFalse(Run.Endless);
            Assert.AreEqual(0, SiegeProfile.Victories);
            Assert.IsFalse(PlayerAccount.HasWon("Vael"));
            Assert.AreEqual(SiegeTuning.DamageGrowth(Last) * (1f + SiegeTuning.EndlessPerWave) * SiegeGateTuning.EnemyScale(2), Run.EnemyDamageScale, 0.001f);
            Assert.AreEqual(20, Run.NextUpgradeWave(Run.Wave));

            // Every other boss has been met by now, so only the Gatemaster is left.
            yield return IntoWave(Last + 7);
            Break(2);
            Assert.AreEqual(1, Run.FinaleBosses);
            Assert.AreEqual(SiegeEnemyKind.BossGatemaster, Run.FinaleBossOf(Last + 8));
            yield return Until(SiegeStage.GoOn);
            Assert.AreEqual(Last + 8, Run.Result.WavesCleared);
            Assert.AreEqual(5, Run.Result.BossesKilled);
            Assert.AreEqual(1, SiegeProfile.Victories);
            Assert.AreEqual((1 << Lanes) - 1, Run.FallenMask, "not while they are being asked");
            Run.CastGoOn(SiegeGame.GoOn);
            yield return Until(SiegeStage.Vote);
            Assert.AreEqual(0, Run.FallenMask);
            Assert.AreEqual((1 << Lanes) - 1, Run.BreachMask);
            Assert.AreEqual(Lanes, Run.Result.GatesDown);
            Assert.IsTrue(Run.Gates.All(g => g.Health.Normalized == 1f));
        }

        // The hardest tier brings the boss before it back beside each of them, and each earns its own upgrades.
        [UnityTest, Timeout(180000)]
        public IEnumerator OnTheHardestTier_TheFinalBosses_AreTwoAtATime()
        {
            yield return StartRun(SiegeDifficulty.Highest);
            yield return IntoWave(11);
            for (int lane = 0; lane < Lanes; lane++) Break(lane);
            ClearTheField();
            yield return null;
            yield return null;
            yield return Until(SiegeStage.Warmup);
            yield return Until(SiegeStage.Wave);
            Time.timeScale = 4f;
            for (float end = Time.realtimeSinceStartup + 15f; SiegeEnemy.All.Count < 2 && Time.realtimeSinceStartup < end;)
            {
                Run.Shrine.Set(Run.Shrine.Max);
                yield return null;
            }
            Time.timeScale = 1f;
            CollectionAssert.AreEquivalent(new[] { SiegeEnemyKind.BossTyrant, SiegeEnemyKind.BossHerald }, Kinds);
            SiegeEnemy leader = SiegeEnemy.All.Single(e => e.Kind == SiegeEnemyKind.BossTyrant), second = SiegeEnemy.All.Single(e => e.Kind == SiegeEnemyKind.BossHerald);
            Assert.AreEqual(SiegeDifficulty.SecondBossHealth, second.Health.Max / leader.Health.Max, 0.001f);
            Kill(leader);
            Assert.IsFalse(second.Health.IsDead);
            for (int i = 0; i < 5; i++) yield return null;
            Assert.AreEqual(SiegeStage.Wave, Run.Stage);
            Kill(second);
            yield return null;
            yield return null;
            Assert.AreEqual(SiegeStage.Boons, Run.Stage);
            Assert.AreEqual(SiegeTuning.BoonPicks * 2, Run.MyPicksTotal);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator UniqueItems_OpenWithTheSecondBoss_AlsoInAnEarlyFinale()
        {
            yield return StartRun();
            yield return IntoWave(6);
            for (int lane = 0; lane < Lanes; lane++) Break(lane);
            SiegeItem unique = SiegeItemCatalog.All.First(i => i.Unique);
            Assert.IsTrue(SiegeShop.Locked(unique));
            var heard = new List<string>();
            void Heard(string title, string line) => heard.Add(line);
            SiegeGame.Announced += Heard;
            try
            {
                yield return Until(SiegeStage.Warmup);
                Assert.IsTrue(SiegeShop.Locked(unique));
                yield return Until(SiegeStage.Wave);
                yield return Until(SiegeStage.Boons);
            }
            finally { SiegeGame.Announced -= Heard; }
            Assert.IsFalse(SiegeShop.Locked(unique));
            CollectionAssert.Contains(heard, "The merchant now sells the recipes for unique items");
        }

        // --- Other machines, other players, another run -------------------------------------------------------------------------

        [UnityTest, Timeout(120000)]
        public IEnumerator TheStateMessage_CarriesTheGates_BeforeTheAccountIsPaidFromIt()
        {
            yield return StartRun();
            var go = new GameObject("Other machine");
            var copy = go.AddComponent<SiegeGame>();
            typeof(SiegeGame).GetProperty("Shrine", Any).SetValue(copy, SiegeShrine.Build(Vector3.up * 50f, SiegeTuning.ShrineHealth));
            typeof(SiegeGame).GetProperty("Account", Any).SetValue(copy, new SiegeAccountRun());
            typeof(SiegeGame).GetMethod("BuildGates", Any).Invoke(copy, null);
            typeof(SiegeGame).GetProperty("Account", Any).SetValue(Run, null); // only what is sent here counts
            yield return IntoWave(Full + 1);
            Run.Gates[1].Health.Strike(Hit.Direct(500f), NetPlayer.Local.gameObject, null, true);
            Break(0);
            Send();
            Assert.AreEqual(1, copy.FallenMask);
            Assert.AreEqual(1, copy.GatesDown);
            Assert.AreEqual(SiegeGateState.Fallen, copy.GateState(0));
            Assert.AreEqual(SiegeGateState.Open, copy.GateState(1));
            Assert.AreEqual(Run.Gates[1].Health.Current, copy.Gates[1].Health.Current, 0.01f);
            Assert.AreEqual(Run.Gates[1].Health.Max, copy.Gates[1].Health.Max, 0.01f);
            Break(1);
            Break(2);
            Send();
            Assert.AreEqual(Run.FinaleFrom, copy.FinaleFrom);
            Assert.AreEqual(Run.WonAt, copy.WonAt);
            yield return Until(SiegeStage.GoOn, 60f);
            Send();
            Assert.IsTrue(copy.Result.Won);
            Assert.AreEqual(Run.Result.BossesKilled, copy.Result.BossesKilled);
            Assert.AreEqual(Lanes, copy.Result.GatesDown);
            Assert.AreEqual(SiegeAccountRewards.Total(SiegeAccountRewards.Itemise(Run.Result, true)), copy.Account.Sigils);
            Object.DestroyImmediate(copy.Shrine.gameObject);
            Object.DestroyImmediate(go);

            void Send()
            {
                var writer = new FastBufferWriter(1024, Unity.Collections.Allocator.Temp);
                Run.WriteState(ref writer);
                using (var reader = new FastBufferReader(writer, Unity.Collections.Allocator.Temp))
                {
                    copy.ReceiveState(reader);
                    Assert.AreEqual(writer.Length, reader.Position, "something was left unread");
                }
                writer.Dispose();
            }
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator ARetry_StartsWithEveryGateWhole()
        {
            yield return StartRun();
            yield return IntoWave(Full + 1);
            for (int lane = 0; lane < Lanes; lane++) Break(lane);
            Run.DamageShrine(Run.Shrine.Max * 100f);
            yield return null;
            Assert.AreEqual(SiegeStage.Lost, Run.Stage);
            Break(0); // nothing more happens to a run that is over
            Assert.AreEqual(Lanes, Run.GatesDown);
            Call("ChooseRematch");
            for (float end = Time.realtimeSinceStartup + 20f; (Phase != "Playing" || Run == null) && Time.realtimeSinceStartup < end;)
            {
                if (Phase == "Prep")
                {
                    SetField("countdownEnd", 0f);
                    if ((bool)Field("prepLocked")) SetField("prepGoTime", 0f);
                }
                yield return null;
            }
            Assert.AreEqual(1, Run.Wave);
            Assert.AreEqual(0, Run.FallenMask);
            Assert.AreEqual(0, Run.GatesDown);
            Assert.AreEqual(0, Run.FinaleFrom);
            Assert.AreEqual(Lanes, Run.Gates.Count);
            Assert.AreEqual(Lanes, Object.FindObjectsByType<SiegeGate>().Length);
            Assert.IsTrue(Run.Gates.All(g => g.Health.Normalized == 1f && g.State == SiegeGateState.Closed));
        }

        // The gates fit the party at the start of each wave, with the damage already done to them.
        [UnityTest, Timeout(120000)]
        public IEnumerator WhenAPlayerLeaves_TheGatesGetWeaker_WithTheSameShareLeft()
        {
            yield return StartRun();
            GameObject go = Object.Instantiate(Resources.Load<GameObject>("Net/Player_OrkNob"), new Vector3(4f, 0f, 0f), Quaternion.identity);
            go.SetActive(false);
            NetPlayer friend = go.GetComponent<NetPlayer>();
            NetPlayer.All.Add(friend);
            try
            {
                yield return IntoWave(Full + 1);
                Assert.AreEqual(SiegeGateTuning.HealthFor(2), Run.Gates[0].Health.Max, 0.1f);
                Run.Gates[0].Health.Strike(Hit.Direct(900f), NetPlayer.Local.gameObject, null, true);
                float share = Run.Gates[0].Health.Normalized;
                Assert.Less(share, 0.9f);
                NetPlayer.All.Remove(friend);
                yield return IntoWave(Full + 2);
                Assert.AreEqual(SiegeGateTuning.HealthFor(1), Run.Gates[0].Health.Max, 0.1f);
                Assert.AreEqual(share, Run.Gates[0].Health.Normalized, 0.001f);
            }
            finally
            {
                NetPlayer.All.Remove(friend);
                Object.Destroy(go);
            }
        }
    }
}
