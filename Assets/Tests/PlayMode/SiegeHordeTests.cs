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
    // The size of the crowds, and what keeps a larger one from being a harder one. The numbers "before" are of the run as it was
    // when a point of a wave's budget still bought one swarmer.
    public class SiegeHordeRuleTests
    {
        static List<SiegeSpawn> Plan(int wave, int players = 1) => SiegeTuning.Plan(wave, players, 1f, new System.Random(wave));
        static int Count(int wave, SiegeEnemyKind kind, int players = 1) => Plan(wave, players).Count(s => s.Kind == kind);
        static IEnumerable<int> Waves => Enumerable.Range(1, SiegeTuning.WaveCount);
        static int Ordinary(int players) => Waves.Sum(w => Plan(w, players).Count(s => !SiegeTuning.IsBoss(s.Kind)));

        [TestCase(1, 289)]
        [TestCase(2, 467)]
        [TestCase(3, 643)]
        public void ARun_BringsTwoToThreeTimesTheEnemies(int players, int before)
        {
            int now = Ordinary(players);
            Debug.Log($"[report] {players} players: {now} ordinary enemies, {(float)now / players:0} each; before {before}, {(float)before / players:0} each");
            Assert.That((float)now / before, Is.InRange(2f, 3f));
        }

        [Test]
        public void TheExtraOnes_AreTheCrowd_NotThoseWhoseMarksHaveToBeRead([Values(1, 2, 3)] int players)
        {
            foreach (int wave in Waves)
            {
                int marksmen = Count(wave, SiegeEnemyKind.Marksman, players), brutes = Count(wave, SiegeEnemyKind.Brute, players), all = Plan(wave, players).Count;
                Assert.LessOrEqual(marksmen + brutes, all * 0.2f, "wave " + wave);
                Assert.LessOrEqual(brutes, 3 + players * 2, "wave " + wave);
            }
        }

        // Against the health of the same wave before, enemy by enemy. A boss wave's escort is half as large again on purpose.
        [Test]
        public void AWave_TakesAboutAsMuchKillingAsBefore([Values(1, 3)] int players)
        {
            foreach (int wave in Waves)
            {
                bool boss = SiegeTuning.IsBossWave(wave);
                float budget = (14f + 3.2f * (wave - 1)) * (1f + 0.6f * (players - 1)) * (boss ? 0.4f : 1f), growth = 1f + 0.14f * (wave - 1);
                // The health a point bought, in the mix of the time: 32 for a swarmer, 22 for a marksman, 36 for a brute.
                float was = budget * (wave < 3 ? 32f : 31f) * growth;
                float now = Plan(wave, players).Where(s => !SiegeTuning.IsBoss(s.Kind)).Sum(s => SiegeTuning.HealthOf(s.Kind, wave, players));
                Assert.That(now / was, boss ? Is.InRange(1.2f, 1.8f) : Is.InRange(0.8f, 1.2f), "wave " + wave);
            }
        }

        // The weakest basic hits are worth about 10 at level 1. Levels alone, without a single item, have to keep up.
        // Those of the Hunt are the frail ones, with what two fallen gates add. The Brood's and the Court's are tougher on purpose,
        // and from the middle of the run on they take more.
        [Test]
        public void ASwarmer_FallsToTwoBasicHits_AllRunLong([Values(SiegeTheme.Choir, SiegeTheme.Hunt)] SiegeTheme theme)
        {
            float gates = SiegeGateTuning.EnemyScale((int)theme); // each theme comes with one more gate gone
            float xp = 0f;
            foreach (int wave in Waves)
            {
                float hit = 10f * (1f + SiegeLevels.Stats(SiegeLevels.LevelOf(Mathf.FloorToInt(xp))).AttackDamage);
                Assert.LessOrEqual(SiegeTuning.HealthOf(SiegeEnemyKind.Swarmer, wave, 1, theme) * gates, 2f * hit, "wave " + wave);
                xp += Plan(wave).Sum(s => SiegeRewards.Xp(s.Kind, s.Elite, wave, 1));
            }
        }

        [Test]
        public void ABoss_BringsACrowdOfItsOwn([Values(1, 3)] int players)
        {
            for (int wave = SiegeTuning.BossEvery; wave <= SiegeTuning.WaveCount; wave += SiegeTuning.BossEvery)
                Assert.GreaterOrEqual(Plan(wave, players).Count - 1, 3 * SiegeTuning.PackSize * players, "wave " + wave);
        }

        [Test]
        public void ThePack_FitsThroughTheGate()
        {
            float reach = (SiegeTuning.PackSize - 1) * 0.5f * SiegeTuning.PackSpacing;
            for (int lane = 0; lane < SiegeMap.Lanes; lane++)
                foreach (float side in new[] { -reach, reach })
                    Assert.IsTrue(SiegeMap.Inside(SiegeMap.Gate(lane) + Vector3.Cross(Vector3.up, SiegeMap.GateFacing(lane)) * side, 0.8f), "a brute at the edge of lane " + lane);
        }
    }

    // A wave as it comes through the gates of a real run.
    public class SiegeHordeTests
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        NetGame game;
        SiegeGame run;

        object Field(string name) => typeof(NetGame).GetField(name, Any).GetValue(game);
        void SetField(string name, object value) => typeof(NetGame).GetField(name, Any).SetValue(game, value);
        void Call(string name, params object[] args) => typeof(NetGame).GetMethod(name, Any).Invoke(game, args);
        void SetSiege(string property, object value) => typeof(SiegeGame).GetProperty(property, Any).SetValue(run, value);
        int Alive => SiegeEnemy.All.Count(e => e != null && !e.Health.IsDead);
        List<SiegeSpawn> Queue => (List<SiegeSpawn>)typeof(SiegeGame).GetField("queue", Any).GetValue(run);

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            SiegeProfile.Prefix = SiegeDifficultyRuleTests.TestPrefix;
            SiegeProfile.Clear();
            SceneManager.LoadScene(NetGame.MenuScene);
            yield return null;
            yield return null;
            game = NetGame.Instance;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            Time.captureDeltaTime = 0f;
            SiegeProfile.Clear();
            SiegeProfile.Prefix = SiegeProfile.RealPrefix;
            if (game == null) yield break;
            game.GetComponent<NetworkManager>().Shutdown();
            yield return null;
            yield return null;
            Object.Destroy(game.gameObject);
            Scene last = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("After hordes " + Time.frameCount));
            yield return SceneManager.UnloadSceneAsync(last);
        }

        // Into the given wave, with a hero and a shrine nothing can hurt.
        IEnumerator StartWave(int wave)
        {
            Call("StartSolo");
            Call("SetMyCharacter", System.Array.FindIndex(CharacterSelectView.Roster, c => c.prefabPath.EndsWith("_Psyker")));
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
            run = SiegeGame.Current;
            Assert.IsNotNull(run);
            SetSiege("Wave", wave);
            SetSiege("BreachMask", SiegeTuning.OpenGates(wave));
            SetSiege("StageEnds", 0f);
            Time.captureDeltaTime = 1f / 30f;
            yield return null;
            yield return null;
            Assert.AreEqual(SiegeStage.Wave, run.Stage);
        }

        void KeepAlive()
        {
            NetPlayer.Local.Health.Invulnerable = true;
            run.Shrine.Set(run.Shrine.Max);
        }

        // Nothing is killed: they come in whole packs until the limit, and no further than that.
        [UnityTest, Timeout(120000)]
        public IEnumerator AWave_ComesInPacks_AndStopsAtTheLimit()
        {
            yield return StartWave(14);
            int planned = Queue.Count + Alive, before = Alive, packs = 1;
            Assert.AreEqual(SiegeTuning.PackSize, before, "the first pack comes at once");
            Assert.Greater(planned, SiegeTuning.MaxAlive, "the test needs more than may be alive");
            for (float end = Time.time + 90f; Time.time < end;)
            {
                KeepAlive();
                yield return null;
                if (Alive == before) continue;
                Assert.AreEqual(SiegeTuning.PackSize, Alive - before);
                Vector3[] pack = SiegeEnemy.All.Skip(before).Select(e => e.transform.position).ToArray();
                Assert.Less(pack.Max(p => Vector3.Distance(p, pack[0])), SiegeMap.LaneWidth, "one pack, one gate");
                before = Alive;
                packs++;
            }
            Assert.AreEqual(SiegeTuning.MaxAlive / SiegeTuning.PackSize, packs);
            Assert.AreEqual(planned, run.EnemiesLeft);

            // One place is not enough for a pack; six are.
            for (int i = 0; i < SiegeTuning.PackSize; i++)
            {
                SiegeEnemy.All.First(e => !e.Health.IsDead).Health.TakeDamage(100000f, null, true);
                yield return null;
                yield return null;
                Assert.AreEqual(i < SiegeTuning.PackSize - 1 ? SiegeTuning.MaxAlive - 1 - i : SiegeTuning.MaxAlive, Alive, "after " + (i + 1));
            }
        }

        // The boss first and on its own, then its crowd.
        [UnityTest, Timeout(120000)]
        public IEnumerator ABoss_WalksInAlone_AndTheCrowdFollows()
        {
            yield return StartWave(10);
            Assert.AreEqual(1, Alive);
            Assert.IsNotNull(run.Boss);
            for (float end = Time.time + 30f; Time.time < end;)
            {
                KeepAlive();
                yield return null;
            }
            Assert.GreaterOrEqual(Alive, 1 + 2 * SiegeTuning.PackSize);
        }
    }
}
