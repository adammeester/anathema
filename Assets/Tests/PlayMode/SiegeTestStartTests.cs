using System.Collections;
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
    // The shortcut to the final bosses that playtests use.
    public class SiegeTestStartTests
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        NetGame game;
        NetworkManager manager;

        object Field(string name) => typeof(NetGame).GetField(name, Any).GetValue(game);
        void SetField(string name, object value) => typeof(NetGame).GetField(name, Any).SetValue(game, value);
        void Call(string name, params object[] args) => typeof(NetGame).GetMethod(name, Any).Invoke(game, args);
        string Phase => Field("phase").ToString();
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
            SceneManager.SetActiveScene(SceneManager.CreateScene("After test start " + Time.frameCount));
            yield return SceneManager.UnloadSceneAsync(last);
        }

        IEnumerator StartRun()
        {
            Call("StartSolo");
            Assert.AreEqual("Lobby", Phase, (string)Field("notice"));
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
            NetPlayer.Local.Health.Invulnerable = true;
        }

        // Kills everything that comes and takes any card until the stage is reached.
        IEnumerator Until(SiegeStage stage)
        {
            Time.timeScale = 20f;
            for (float end = Time.realtimeSinceStartup + 60f; Run.Stage != stage && Time.realtimeSinceStartup < end;)
            {
                Run.Shrine.Set(Run.Shrine.Max);
                foreach (SiegeEnemy e in SiegeEnemy.All.ToArray())
                    if (e != null && !e.Health.IsDead) e.Health.Strike(Hit.Direct(1000000f), NetPlayer.Local.gameObject, null, true);
                if (Run.Stage == SiegeStage.Boons && Run.Choosing) Run.ChooseBoon(0);
                if (Run.Stage == SiegeStage.Warmup && !Run.MyReady) Run.ToggleReady();
                yield return null;
            }
            Time.timeScale = 1f;
            Assert.AreEqual(stage, Run.Stage);
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator TheUsualFinale_ComesWithAHeroToMatch_AndSavesNothing()
        {
            yield return StartRun();
            Assert.IsTrue(Run.CanSkip);
            Run.SkipToFinale(SiegeGame.UsualSkip);
            Assert.IsFalse(Run.CanSkip);
            Assert.That(Hero.Level, Is.InRange(14, 17));
            Assert.That(Hero.Gold, Is.InRange(5000, 8500));
            Assert.AreEqual(SiegeStage.Boons, Run.Stage);
            Assert.AreEqual(2 * SiegeTuning.BoonPicks + SiegeMap.Lanes * SiegeGateTuning.WardenPicks, Run.MyPicksLeft);
            Assert.Greater(Run.StageEnds - Time.time, 120f, "time to read the cards");
            Assert.IsTrue(Enumerable.Range(0, SiegeMap.Lanes).All(i => Run.GateState(i) == SiegeGateState.Fallen));

            for (float end = Time.realtimeSinceStartup + 20f; Run.Stage == SiegeStage.Boons && Time.realtimeSinceStartup < end;)
            {
                if (Run.Choosing) Run.ChooseBoon(0);
                yield return null;
            }
            yield return null;
            Assert.AreEqual(SiegeStage.Warmup, Run.Stage);
            Assert.AreEqual(SiegeTuning.WaveCount, Run.Wave);
            Assert.IsTrue(Run.InFinale);
            Assert.AreEqual(2, Run.FinaleBosses);
            Assert.Greater(Run.StageEnds - Time.time, 120f, "time to spend all that gold");

            yield return Until(SiegeStage.GoOn);
            Assert.IsTrue(Run.Victory);
            Run.CastGoOn(SiegeGame.EndRun);
            yield return Until(SiegeStage.Won);
            Assert.AreEqual(0, PlayerAccount.Xp);
            Assert.AreEqual(0, SiegeProfile.BestWave);
            Assert.AreEqual(0, SiegeProfile.Victories);
            Assert.AreEqual(0, SiegeProfile.OpenTier);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator TheEarlyFinale_HasEveryBoss_AgainstAHeroOfTheFirstWaves()
        {
            yield return StartRun();
            Run.SkipToFinale(SiegeGame.EarlySkip);
            Assert.That(Hero.Level, Is.InRange(4, 8));
            Assert.AreEqual(SiegeMap.Lanes * SiegeGateTuning.WardenPicks, Run.MyPicksLeft);
            Assert.AreEqual(SiegeGame.EarlySkip + 1, Run.FinaleFrom);
            Assert.AreEqual(4, Run.FinaleBosses);
            int gold = Hero.Gold;
            Run.SkipToFinale(SiegeGame.UsualSkip);
            Assert.AreEqual(gold, Hero.Gold, "only once in a run");
        }
    }
}
