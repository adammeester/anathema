using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Anathema.Siege;
using NUnit.Framework;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.TestTools;

namespace Anathema.Tests
{
    // Hordes that never stop growing: how many come and how many may stand on the field, past the last wave too, and what must not
    // grow with them.
    public class SiegeHordeGrowthRuleTests
    {
        static List<SiegeSpawn> Plan(int wave, int players) => SiegeTuning.Plan(wave, players, 1f, new System.Random(wave));
        static int Ordinary(int wave, int players) => Plan(wave, players).Count(s => !SiegeTuning.IsBoss(s.Kind));
        const int Late = SiegeTuning.WaveCount * 2;

        [Test]
        public void Wave14_BringsThreeHundred_AndTheFirstWavesStayAsTheyWere()
        {
            Assert.That(Ordinary(14, 1), Is.InRange(290, 310));
            int[] before = { 42, 52, 62, 72 };
            for (int wave = 1; wave <= before.Length; wave++) Assert.AreEqual(before[wave - 1], Ordinary(wave, 1), 3, "wave " + wave);
        }

        // Like is compared with like: a boss's escort with the one before it.
        [Test]
        public void EveryWave_IsLargerThanTheOneBefore_WithoutAnEnd([Values(1, 2, 3, 4, 5)] int players)
        {
            int ordinary = 0, escort = 0;
            for (int wave = 1; wave <= Late; wave++)
            {
                int now = Ordinary(wave, players);
                ref int before = ref SiegeTuning.IsBossWave(wave) ? ref escort : ref ordinary;
                Assert.Greater(now, before, "wave " + wave);
                before = now;
                if (wave > 1) Assert.GreaterOrEqual(SiegeTuning.PackSize(wave), SiegeTuning.PackSize(wave - 1));
            }
        }

        // A larger wave is a denser one, not a longer one.
        [Test]
        public void ALateWave_ArrivesInTheSameTime_AndInPacksThatOneGateCanBring([Values(1, 5)] int players)
        {
            foreach (int wave in new[] { 14, 16, 19, 24, 29 })
            {
                int enemies = Ordinary(wave, players);
                float arrival = SiegeTuning.SpawnInterval(wave, enemies) * enemies;
                Assert.That(arrival, Is.InRange(45f, 50f), "wave " + wave);
                // One pack comes in a frame at most, so they have to be frames apart.
                Assert.Greater(SiegeTuning.SpawnInterval(wave, enemies) * SiegeTuning.PackSize(wave), 0.3f, "wave " + wave);
            }
            for (int pack = 2; pack <= SiegeTuning.PackSize(100); pack++)
                for (int lane = 0; lane < SiegeMap.Lanes; lane++)
                    foreach (Vector2 p in Enumerable.Range(0, pack).Select(i => SiegeGame.InPack(i, pack)))
                        Assert.IsTrue(SiegeMap.Inside(SiegeMap.Gate(lane) + Vector3.Cross(Vector3.up, SiegeMap.GateFacing(lane)) * p.x + SiegeMap.GateFacing(lane) * p.y, 0.8f), $"a brute of {pack} at {p} in lane {lane}");
        }

        [Test]
        public void MoreMayBeAliveAtOnce_EveryWave_AndWithEveryPlayer()
        {
            for (int players = 1; players <= SiegeTuning.MaxPlayers; players++)
                for (int wave = 1; wave <= SiegeTuning.WaveCount; wave++)
                {
                    Assert.Greater(SiegeTuning.MaxAlive(wave + 1, players), SiegeTuning.MaxAlive(wave, players), $"wave {wave}, {players} players");
                    if (players < SiegeTuning.MaxPlayers) Assert.Greater(SiegeTuning.MaxAlive(wave, players + 1), SiegeTuning.MaxAlive(wave, players), $"wave {wave}, {players} players");
                    Assert.GreaterOrEqual(SiegeTuning.MaxAlive(wave, players), 4 * SiegeTuning.PackSize(wave), "a few packs at once");
                }
            // For somebody alone nothing waits at the gates on the first waves, and a late wave can flood the field.
            for (int wave = 1; wave <= 5; wave++) Assert.GreaterOrEqual(SiegeTuning.MaxAlive(wave, 1), Plan(wave, 1).Count, "wave " + wave);
            Assert.Greater(SiegeTuning.MaxAlive(14, 1), 108, "as many as ever stood there before");
        }

        // Blows at heroes get lighter as more of them come, those at the shrine heavier: a leak has to show on a late wave. Even with
        // every place round the shrine taken, a hero who falls finds it standing when they are back.
        [Test]
        public void SwarmersAtTheShrine_CountForMoreEachWave_ButItOutlastsARespawn()
        {
            Assert.AreEqual(4f / 3f, SiegeTuning.SwarmerShrineDamage(1), 0.001f, "the first wave stays as it was");
            for (int wave = 1; wave <= SiegeTuning.WaveCount; wave++)
            {
                if (wave > 1) Assert.Greater(SiegeTuning.SwarmerShrineDamage(wave), SiegeTuning.SwarmerShrineDamage(wave - 1), "wave " + wave);
                float blows = SiegeTuning.RespawnSeconds / 1.2f, all = 15f * blows * SiegeTuning.SwarmerShrineDamage(wave) * SiegeTuning.ShrineDamageScale(wave, false);
                Assert.Less(all, SiegeTuning.ShrineHealth * 0.25f, "wave " + wave);
            }
        }

        // What a hero earns over a run doesn't depend on how many there are to kill, or on how many players kill them.
        [Test]
        public void ARun_PaysEveryPlayerTheSame_HoweverManyCome([Values(1, 2, 3, 4, 5)] int players)
        {
            float gold = 0f, late = 0f;
            for (int wave = 1; wave <= Late; wave++)
            {
                float paid = Plan(wave, players).Sum(s => SiegeRewards.Gold(s.Kind, false, wave, players));
                if (wave <= SiegeTuning.WaveCount) gold += paid;
                else late += paid;
            }
            Assert.AreEqual(5516.4f, gold, 1f, "up to wave 15");
            float alone = 0f;
            for (int wave = SiegeTuning.WaveCount + 1; wave <= Late; wave++) alone += Plan(wave, 1).Sum(s => SiegeRewards.Gold(s.Kind, false, wave, 1));
            Assert.AreEqual(alone, late, 2f, "past it");
        }

        // Everybody on the largest field there can be reaches the other machines, in as many messages as it takes.
        [Test]
        public void TheLargestField_IsSentWhole_AndSplit()
        {
            int most = SiegeTuning.MaxAlive(Late, SiegeTuning.MaxPlayers);
            var crowd = Enumerable.Range(1, most).Select(i => new SiegeSnapshot.Entry { Id = i, Position = new Vector3(i % 60 - 30f, 0f, i % 50 - 25f), Health = 0.5f }).ToList();
            var arrived = new List<SiegeSnapshot.Entry>();
            int messages = 0, bytes = 0;
            for (int next = 0; next < crowd.Count; messages++)
            {
                using var w = new FastBufferWriter(SiegeSnapshot.MaxBytes, Allocator.Temp);
                next = SiegeSnapshot.Write(w, crowd, next);
                bytes += w.Length;
                using var r = new FastBufferReader(w, Allocator.Temp);
                SiegeSnapshot.Read(r, arrived);
            }
            CollectionAssert.AreEqual(crowd.Select(e => e.Id), arrived.Select(e => e.Id));
            Assert.Greater(messages, 1);
            Debug.Log($"[report] {most} enemies, all hurt: {messages} messages, {bytes} bytes, {bytes * 15 / 1000} kB a second for each player");
        }
    }

    public class SiegeHordeGrowthTests : SiegeEventRun
    {
        static int Alive => SiegeEnemy.All.Count(e => e != null && !e.Health.IsDead);

        // The horde waits for room at the gates, and there is more of it on a later wave.
        [UnityTest, Timeout(120000)]
        public IEnumerator TheGates_HoldBackWhatIsOverTheLimit_WhichRisesWithTheWave()
        {
            yield return StartRun();
            Me.Health.Invulnerable = true;
            foreach (int wave in new[] { 1, 9, 20 })
            {
                EndOfWave(wave);
                SetSiege("Stage", SiegeStage.Warmup);
                CallSiege("StartWave");
                int most = SiegeTuning.MaxAlive(wave, 1), pack = SiegeTuning.PackSize(wave);
                var queue = Siege<List<SiegeSpawn>>("queue");
                queue.Clear();
                for (int i = 0; i < most * 2; i++) queue.Add(new SiegeSpawn { Kind = SiegeEnemyKind.Swarmer });
                typeof(SiegeGame).GetField("spawnGap", Any).SetValue(Run, 0f);
                typeof(SiegeGame).GetField("nextSpawn", Any).SetValue(Run, 0f);
                for (int i = 0; i < most / pack + 20; i++)
                {
                    Run.Shrine.Set(Run.Shrine.Max);
                    yield return null;
                }
                Assert.AreEqual(most / pack * pack, Alive, "whole packs up to the limit of wave " + wave);
                Assert.AreEqual(most * 2, queue.Count + Alive, "the rest still wait");
            }
        }
    }
}
