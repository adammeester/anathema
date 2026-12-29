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
    // Breakable gates in a run played alone: breaking them, the wardens they let out, the finale and what follows it.
    public class SiegeGateTests
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        const int First = SiegeGateTuning.FirstWave, Lanes = SiegeMap.Lanes;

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
        static List<SiegeEnemyKind> Kinds => SiegeEnemy.All.Where(e => !e.Health.IsDead).Select(e => e.Kind).ToList();

        // Every gate down on the first wave that allows it: the shortest run there is.
        [UnityTest, Timeout(300000)]
        public IEnumerator BreakingEveryGate_BringsTheFinalBosses_AndBeatingThemWinsTheRun()
        {
            yield return StartRun();
            yield return IntoWave(First);
            for (int lane = 0; lane < Lanes; lane++) Break(lane);
            Assert.AreEqual(Lanes, Run.GatesDown);
            Assert.AreEqual(First + 1, Run.FinaleFrom);
            Assert.AreEqual(Lanes, Kinds.Count(k => k == SiegeEnemyKind.GateWarden));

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
            Assert.AreEqual(First + 3, Run.Result.WavesCleared);
            Assert.AreEqual(4, Run.Result.BossesKilled);
            Assert.AreEqual(100, paid);

            Run.CastGoOn(SiegeGame.GoOn);
            yield return Until(SiegeStage.Vote);
            Assert.AreEqual(First + 4, Run.Wave);
            Assert.IsTrue(Run.Endless);
            Assert.AreEqual(1, Run.EndlessWave);
            Assert.AreEqual(0, Run.FallenMask);
            Assert.AreEqual((1 << Lanes) - 1, Run.BreachMask);
            Assert.IsTrue(Enumerable.Range(0, Lanes).All(i => Run.GateState(i) == SiegeGateState.Sealed));
        }
    }
}
