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
    // The size of the crowds, and what keeps a larger one from being a harder or a richer one. The numbers "before" are of the run as
    // it was when a point of a wave's budget bought three swarmers, however late the wave.
    public class SiegeHordeRuleTests
    {
        static List<SiegeSpawn> Plan(int wave, int players = 1) => SiegeTuning.Plan(wave, players, 1f, new System.Random(wave));
        static int Count(int wave, SiegeEnemyKind kind, int players = 1) => Plan(wave, players).Count(s => s.Kind == kind);
        static IEnumerable<int> Waves => Enumerable.Range(1, SiegeTuning.WaveCount);
        static int Ordinary(int wave, int players) => Plan(wave, players).Count(s => !SiegeTuning.IsBoss(s.Kind));

        [TearDown]
        public void TearDown() => SiegeRules.Reset();

        // Waves 1 to 15; the fifth, tenth and fifteenth are what comes with the boss.
        static readonly int[][] Table =
        {
            new[] { 42, 52, 62, 72, 49, 92, 102, 112, 122, 79, 142, 152, 162, 172, 109 },
            new[] { 67, 83, 99, 115, 79, 147, 163, 179, 195, 127, 227, 243, 259, 275, 175 },
            new[] { 92, 114, 136, 158, 108, 202, 224, 246, 268, 174, 312, 334, 356, 378, 240 },
        };

        [Test]
        public void EveryWave_IsLargerThanTheOneBefore([Values(1, 2, 3)] int players, [Values(1, 2, 3)] int lanes)
        {
            SiegeRules.Set(lanes, true);
            int ordinary = 0, escort = 0;
            foreach (int wave in Waves)
            {
                int now = Ordinary(wave, players);
                Assert.AreEqual(Table[players - 1][wave - 1], now, "wave " + wave);
                ref int before = ref SiegeTuning.IsBossWave(wave) ? ref escort : ref ordinary;
                Assert.GreaterOrEqual(now, before + (before == 0 ? 0 : 10 * players / 2), "wave " + wave);
                before = now;
                if (wave > 1) Assert.GreaterOrEqual(SiegeTuning.PackSize(wave), SiegeTuning.PackSize(wave - 1));
            }
            Assert.That((float)ordinary / Ordinary(1, players), Is.InRange(3.9f, 4.3f), "wave 14 against wave 1");
            Assert.GreaterOrEqual(SiegeTuning.PackSize(14), 3 * SiegeTuning.PackSize(1));
            // However late, no larger than wave 15 would be without its boss.
            Assert.AreEqual(Ordinary(16, players), Ordinary(29, players));
            Assert.AreEqual(Ordinary(15, players), Ordinary(30, players));
        }

        // The gold each player gets for a wave's ordinary enemies.
        public static float PaidBefore(int wave) => (150f + 28f * (wave - 1)) * (wave % 5 == 0 ? 0.4f : 1f);

        [Test]
        public void AWave_PaysWhatItDid_HoweverManyShareIt([Values(1, 2, 3)] int players)
        {
            float run = 0f;
            foreach (int wave in Waves)
            {
                float gold = 0f, xp = 0f;
                foreach (SiegeSpawn s in Plan(wave, players))
                {
                    float one = SiegeRewards.Gold(s.Kind, false, wave, players);
                    Assert.Greater(one, 0f);
                    run += one;
                    if (SiegeTuning.IsBoss(s.Kind)) continue;
                    gold += one;
                    xp += SiegeRewards.Xp(s.Kind, false, wave, players);
                }
                Assert.AreEqual(PaidBefore(wave), gold, 0.05f, "wave " + wave);
                Assert.AreEqual(PaidBefore(wave) * 0.95f, xp, 0.05f, "wave " + wave);
            }
            Assert.AreEqual(5516.4f, run, 0.5f, "bosses included");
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

        // Against the same wave with three swarmers for a point, each at full strength: health, and what one blow of everybody would do.
        [Test]
        public void AWave_IsOnlyALittleHarderThanBefore([Values(1, 2, 3)] int players)
        {
            foreach (int wave in Waves)
            {
                float budget = (14f + 3.2f * (wave - 1)) * (1f + 0.6f * (players - 1)) * (SiegeTuning.IsBossWave(wave) ? 0.6f : 1f), growth = 1f + 0.14f * (wave - 1);
                int brutes = Count(wave, SiegeEnemyKind.Brute, players), marksmen = Count(wave, SiegeEnemyKind.Marksman, players), swarmers = Count(wave, SiegeEnemyKind.Swarmer, players);
                float then = Mathf.RoundToInt((budget - brutes * 5f - marksmen * 2f) * 3f), others = brutes * 180f + marksmen * 44f;
                float now = Plan(wave, players).Where(s => !SiegeTuning.IsBoss(s.Kind)).Sum(s => SiegeTuning.HealthOf(s.Kind, wave, players));
                Assert.That(now / ((others + then * 11f) * growth), Is.InRange(0.93f, 1.22f), "health on wave " + wave);
                float blows = brutes * 30f + marksmen * 12f;
                Assert.That((blows + swarmers * 4f * SiegeTuning.SwarmerStrength(wave)) / (blows + then * 4f), Is.InRange(0.93f, 1.3f), "blows on wave " + wave);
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
                float hit = 10f * (1f + SiegeLevels.Stats(SiegeLevels.LevelOf(Mathf.FloorToInt(xp)), SiegeAttribute.Intelligence).AttackDamage);
                Assert.LessOrEqual(SiegeTuning.HealthOf(SiegeEnemyKind.Swarmer, wave, 1, theme) * gates, 2f * hit, "wave " + wave);
                xp += Plan(wave).Sum(s => SiegeRewards.Xp(s.Kind, s.Elite, wave, 1));
            }
        }

        [Test]
        public void ABoss_BringsACrowdOfItsOwn([Values(1, 3)] int players)
        {
            for (int wave = SiegeTuning.BossEvery; wave <= SiegeTuning.WaveCount; wave += SiegeTuning.BossEvery)
                Assert.GreaterOrEqual(Plan(wave, players).Count - 1, 3 * SiegeTuning.PackSize(wave) * players, "wave " + wave);
        }

        [Test]
        public void EveryPack_FitsThroughEveryGate_AndNobodyStandsInAnother()
        {
            for (int pack = 2; pack <= SiegeTuning.PackSize(SiegeTuning.WaveCount); pack++)
                for (int lane = 0; lane < SiegeMap.Lanes; lane++)
                {
                    var places = Enumerable.Range(0, pack).Select(i => SiegeGame.InPack(i, pack)).ToArray();
                    foreach (Vector2 p in places)
                        Assert.IsTrue(SiegeMap.Inside(SiegeMap.Gate(lane) + Vector3.Cross(Vector3.up, SiegeMap.GateFacing(lane)) * p.x + SiegeMap.GateFacing(lane) * p.y, 0.8f), $"a brute of {pack} at {p} in lane {lane}");
                    for (int i = 0; i < pack; i++)
                        for (int j = 0; j < i; j++) Assert.GreaterOrEqual(Vector2.Distance(places[i], places[j]), SiegeTuning.PackSpacing - 0.001f, $"{i} and {j} of {pack}");
                    Assert.AreEqual(0f, places.Sum(p => p.x), 0.01f, "off the middle of the lane");
                }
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
            int pack = SiegeTuning.PackSize(14), full = SiegeTuning.MaxAlive / pack * pack;
            int planned = Queue.Count + Alive, before = Alive, packs = 1;
            Assert.AreEqual(pack, before, "the first pack comes at once");
            Assert.Greater(planned, SiegeTuning.MaxAlive, "the test needs more than may be alive");
            for (float end = Time.time + 90f; Time.time < end;)
            {
                KeepAlive();
                yield return null;
                if (Alive == before) continue;
                Assert.AreEqual(pack, Alive - before);
                Vector3[] places = SiegeEnemy.All.Skip(before).Select(e => e.transform.position).ToArray();
                Assert.Less(places.Max(p => Vector3.Distance(p, places[0])), SiegeMap.LaneWidth, "one pack, one gate");
                before = Alive;
                packs++;
            }
            Assert.AreEqual(SiegeTuning.MaxAlive / pack, packs);
            Assert.AreEqual(planned, run.EnemiesLeft);

            // One place is not enough for a pack; as many as it has are.
            for (int i = 0; i < pack - (SiegeTuning.MaxAlive - full); i++)
            {
                SiegeEnemy.All.First(e => !e.Health.IsDead).Health.TakeDamage(100000f, null, true);
                yield return null;
                yield return null;
                Assert.AreEqual(full - 1 - i + (SiegeTuning.MaxAlive - full + i + 1 >= pack ? pack : 0), Alive, "after " + (i + 1));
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
            Assert.GreaterOrEqual(Alive, 1 + 2 * SiegeTuning.PackSize(10));
        }
    }
}
