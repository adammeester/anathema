using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Anathema.Combat;
using Anathema.Net;
using Anathema.Player;
using Anathema.Siege;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Anathema.Tests
{
    // Whole waves of a real run, from the first pack to the last enemy, against a stand-in for the heroes that kills at the pace a
    // bot was measured at. Seeded and stepped, so the same code gives the same numbers. What is asked is what a player sees:
    // how many come, how many stand on the field at once, and how long it takes.
    public class SiegeHordeWaveTests : SiegeEventRun
    {
        const float Frame = 1f / 30f;
        const float Every = 0.45f, Range = 16f, Cleave = 2f; // seconds between two blows; metres
        const int Targets = 3;                              // for one blow

        // On one target, for one hero without upgrades: what the bot dealt on wave 7 and what each wave added to it.
        static float DamagePerSecond(int wave) => Mathf.Max(15f, 40f + 5f * (wave - 7));

        class Fought
        {
            public int Wave, Enemies, Peak;
            public float Typical, Seconds, Rate, Shrine, Hero, Paid;
        }

        readonly List<Fought> fought = new List<Fought>();

        IEnumerator Prepare(int lanes)
        {
            fought.Clear();
            yield return StartRun();
            SiegeRules.Set(lanes, false); // begun again as RETRY does it, since rules hold from the start of a run
            SiegeGame.Begin(true);
            yield return null;
            Assert.AreEqual(lanes, SiegeMap.Lanes);
            Me.GetComponent<MouseAim>().enabled = false;
            Me.GetComponent<PlayerMovement>().enabled = false;
            Time.captureDeltaTime = Frame;
        }

        [TearDown]
        public void RealTime() => Time.captureDeltaTime = 0f;

        // Three players are three of the stand-ins and a wave for three; there is only one hero for enemies to go after.
        IEnumerator Fight(int wave, int players, float arrival = 1f, int seed = 0)
        {
            SetSiege("StageEnds", float.MaxValue);
            SetSiege("Stage", SiegeStage.Warmup);
            SetSiege("Wave", wave);
            SetSiege("BreachMask", SiegeTuning.OpenGates(wave));
            Random.InitState(wave + 100 * seed);
            typeof(SiegeGame).GetField("random", Any).SetValue(Run, new System.Random(wave + 100 * seed));
            typeof(SiegeGame).GetField("nextBreach", Any).SetValue(Run, 0);
            CallSiege("StartWave");
            var queue = Siege<List<SiegeSpawn>>("queue");
            queue.Clear();
            queue.AddRange(SiegeTuning.Plan(wave, players, 1f, new System.Random(wave + 100 * seed)));
            typeof(SiegeGame).GetField("spawnGap", Any).SetValue(Run, SiegeTuning.SpawnInterval(wave, queue.Count) * arrival);

            var result = new Fought { Wave = wave, Enemies = queue.Count(s => !SiegeTuning.IsBoss(s.Kind)) };
            var alive = new List<int>();
            var stands = Enumerable.Range(0, players).Select(i => Quaternion.Euler(0f, 60f + i * 120f, 0f) * Vector3.forward * 4f).ToArray();
            var next = Enumerable.Range(0, players).Select(i => Time.time + Every * i / players).ToArray();
            float began = Time.time, arrived = 0f;
            int gold = Hero.Gold;
            Me.Health.SetRunMaxHealth(1000000f);
            Me.Health.ResetHealth();
            while (true)
            {
                Me.transform.position = stands[0];
                yield return null;
                result.Shrine += Run.Shrine.Max - Run.Shrine.Current;
                Run.Shrine.Set(Run.Shrine.Max);
                result.Hero += Me.Health.Max - Me.Health.Current;
                Me.Health.ResetHealth();

                List<SiegeEnemy> field = SiegeEnemy.All.Where(e => !e.Health.IsDead).ToList();
                alive.Add(field.Count);
                result.Peak = Mathf.Max(result.Peak, field.Count);
                if (queue.Count > 0) arrived = Time.time - began;
                if (queue.Count == 0 && field.Count <= 1) break; // the last one would end the wave, and events and votes follow
                Assert.Less(Time.time - began, 240f, $"wave {wave} never ends: {queue.Count} to come, {field.Count} there");
                for (int i = 0; i < players; i++)
                {
                    if (Time.time < next[i]) continue;
                    SiegeEnemy first = field.Where(e => !e.Health.IsDead && Flat(e, stands[i]) < Range).OrderBy(e => Flat(e, stands[i])).ThenBy(e => e.Id).FirstOrDefault();
                    if (first == null) continue;
                    next[i] = Time.time + Every;
                    Vector3 at = first.transform.position;
                    foreach (SiegeEnemy e in field.Where(e => !e.Health.IsDead && Flat(e, at) < Cleave).OrderBy(e => Flat(e, at)).ThenBy(e => e.Id).Take(Targets).ToArray())
                        if (!(queue.Count == 0 && SiegeEnemy.All.Count(x => !x.Health.IsDead) == 1)) e.Health.TakeDamage(DamagePerSecond(wave) * Every, null, true);
                }
            }
            result.Paid = Hero.Gold - gold + SiegeEnemy.All.Where(e => !e.Health.IsDead).Sum(e => SiegeRewards.Gold(e.Kind, e.Elite, wave, 1));
            SetSiege("Stage", SiegeStage.Warmup);
            foreach (SiegeEnemy e in SiegeEnemy.All.ToArray()) Object.DestroyImmediate(e.gameObject);
            SiegeHazard.ClearAll();
            result.Seconds = Time.time - began;
            result.Rate = result.Enemies / Mathf.Max(1f, arrived);
            // The crowd there usually is, without the moments before the first and after the last have arrived.
            List<int> middle = alive.Skip(alive.Count / 5).Take(alive.Count * 3 / 5).OrderBy(n => n).ToList();
            result.Typical = middle[middle.Count / 2];
            fought.Add(result);
            Debug.Log($"[report] {SiegeMap.Lanes} lanes, {players} players, wave {wave,2}: {result.Enemies,3} enemies, {result.Rate:0.0} a second, at once {result.Typical:0} and at most {result.Peak}, {result.Seconds:0} s, the shrine lost {result.Shrine:0}, the hero {result.Hero:0}");
            yield return null;
        }

        static float Flat(SiegeEnemy e, Vector3 at)
        {
            Vector3 off = e.transform.position - at;
            off.y = 0f;
            return off.magnitude;
        }

        // For somebody alone, the average of three seeds: how the last packs meet the ones before is partly chance.
        [UnityTest, Timeout(600000)]
        public IEnumerator TheField_FillsUp_FromWaveToWave([Values(1, 2, 3)] int lanes)
        {
            yield return Prepare(lanes);
            float peak = 0f, typical = 0f, firstPeak = 0f, firstTypical = 0f;
            foreach (int wave in new[] { 1, 4, 8, 11, 14 })
            {
                fought.Clear();
                for (int seed = 0; seed < 3; seed++) yield return Fight(wave, 1, 1f, seed);
                float was = peak;
                peak = (float)fought.Average(f => f.Peak);
                typical = fought.Average(f => f.Typical);
                Assert.Greater(peak, was + 2f, $"at once on wave {wave}, after {was} before");
                if (wave == 1) (firstPeak, firstTypical) = (peak, typical);
                foreach (Fought f in fought)
                {
                    // The stand-in never walks or waits: against people a wave takes longer, so its short waves may be a little below 50.
                    Assert.That(f.Seconds, Is.InRange(35f, 80f), "wave " + wave);
                    Assert.LessOrEqual(f.Peak, SiegeTuning.MaxAlive(f.Wave, 1));
                    // Every fraction of a small award arrives in the end.
                    Assert.AreEqual(SiegeHordeRuleTests.PaidBefore(wave), f.Paid, 2f, "gold for wave " + wave);
                }
            }
            Assert.GreaterOrEqual(peak / firstPeak, 3.8f, "the most at once, wave 14 against wave 1");
            Assert.GreaterOrEqual(typical / firstTypical, 2.8f, "the usual crowd, wave 14 against wave 1");
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator Parties_AndDenseWaves_FitThroughTheGates([Values(1, 2, 3)] int lanes)
        {
            yield return Prepare(lanes);
            foreach (int players in new[] { 2, 3 })
            {
                yield return Fight(1, players);
                yield return Fight(14, players);
                Assert.GreaterOrEqual(fought[fought.Count - 1].Peak, 3 * fought[fought.Count - 2].Peak);
            }
            yield return Fight(14, 3, SiegeDifficulty.DenseArrival);
            foreach (Fought f in fought)
            {
                Assert.That(f.Seconds, Is.InRange(30f, 80f), $"{f.Enemies} enemies");
                Assert.LessOrEqual(f.Peak, SiegeTuning.MaxAlive(f.Wave, 1));
            }
        }
    }
}
