using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Anathema.Combat;
using Anathema.Net;
using Anathema.Player;
using Anathema.Siege;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Anathema.Tests
{
    // The Fell Court's patterns by their numbers alone: is there room to stand, and time to walk there. No session needed.
    public class SiegeCourtRuleTests
    {
        const float Walk = 4.8f, Body = 0.3f, Widest = 0.6f; // the slowest champion; how far a mark finds a body; the broadest one a bolt does

        [Test]
        public void EveryKind_FightsAsTheCourtDoes()
        {
            Assert.IsInstanceOf<SwarmerBrain>(SiegeBrain.ForGrunt(SiegeTheme.Court, SiegeEnemyKind.Swarmer, false));
            Assert.IsInstanceOf<CourtMarksmanBrain>(SiegeBrain.ForGrunt(SiegeTheme.Court, SiegeEnemyKind.Marksman, false));
            Assert.IsInstanceOf<CourtBruteBrain>(SiegeBrain.ForGrunt(SiegeTheme.Court, SiegeEnemyKind.Brute, false));
            Assert.IsInstanceOf<CourtBruteBrain>(SiegeBrain.ForGrunt(SiegeTheme.Court, SiegeEnemyKind.Brute, true));
        }

        [Test]
        public void TheGapsOfAFan_HoldTheWidestChampion_AndNobodyIsInReachOfTwoBolts()
        {
            const float touch = CourtMarksmanBrain.Bolt + Widest;
            for (float aimed = 1.85f; aimed <= CourtMarksmanBrain.Range; aimed += 0.05f)
            {
                float spread = CourtMarksmanBrain.Spread(aimed), merged = CourtMarksmanBrain.Merged(spread);
                Assert.Less(merged, aimed, "nobody could stand between the lines where the hero is");
                float half = spread * 0.5f * Mathf.Deg2Rad;
                Assert.Greater(aimed * Mathf.Sin(half), touch, "in the middle of the gap");
                Assert.Less(aimed * Mathf.Sin(half) / Walk, 0.9f - 0.4f, "seconds to the middle of it");
                for (float d = merged; d <= CourtMarksmanBrain.Range + 3f; d += 0.1f)
                    for (float at = -90f; at <= 90f; at += 1f)
                    {
                        int near = 0;
                        for (int lane = -1; lane <= 1; lane++)
                        {
                            float off = (at - lane * spread) * Mathf.Deg2Rad;
                            if (Mathf.Cos(off) > 0f && d * Mathf.Abs(Mathf.Sin(off)) <= touch) near++;
                        }
                        Assert.LessOrEqual(near, 1, $"aimed at {aimed}, standing at {d}, {at} degrees");
                    }
            }
        }

        [Test]
        public void EveryStepOfTheBrutesPattern_CanBeWalked_WithTimeToReact()
        {
            const float react = 0.45f;
            float slam = (CourtBruteBrain.Slam + Body) / Walk;
            Assert.Less(slam + react, CourtBruteBrain.SlamTime, "out of the slam from its very middle");
            // Into the middle again, for someone who ran straight on until the slam struck.
            float ran = Walk * CourtBruteBrain.SlamTime;
            Assert.Less((ran - CourtBruteBrain.Slam) / Walk + react, CourtBruteBrain.RingTime, "back in");
            Assert.Less((CourtBruteBrain.SecondSlam + Body) / Walk + react, CourtBruteBrain.RingTime, "out again");
            Assert.GreaterOrEqual(CourtBruteBrain.Open, 1.2f);
            Assert.Greater(CourtBruteBrain.EliteOpen, CourtBruteBrain.Open);

            // The next brute's slam, for somebody who stays in the safe middle until the ring has struck, or an elite's second slam.
            Assert.Greater(CourtBruteBrain.SlamTime - Mathf.Max(CourtBruteBrain.Overlap, react), slam, "out of the next one's");

            HazardSpec ring = HazardSpec.Ring(Vector3.zero, CourtBruteBrain.Slam, CourtBruteBrain.Outer, 1f);
            Assert.IsTrue(ring.Contains(Vector3.forward * (CourtBruteBrain.Slam + Body)), "whoever only just left the slam has to go back");
            Assert.IsFalse(ring.Contains(Vector3.forward * (CourtBruteBrain.Slam - 0.01f)));
        }
    }

    // The same in a run played alone, against a hero who stands, walks or is far away. Game time runs in steps of its own, so a slow
    // machine measures the same.
    public class SiegeCourtFightTests : SiegeEventRun
    {
        const float Frame = 1f / 60f, Walk = 4.8f, React = 0.35f;
        static readonly Vector3 Floor = new Vector3(0f, 0f, -9f), FarAway = SiegeMap.Path(1)[1];

        SiegeEnemy enemy;
        float taken;
        int blows;

        void Count(Health victim, float dealt, GameObject source)
        {
            if (victim != Me.Health) return;
            taken += dealt;
            blows++;
        }

        [TearDown]
        public void Unhook()
        {
            Time.captureDeltaTime = 0f;
            Health.DamageResolved -= Count;
        }

        // A run without waves of its own, and a hero who takes any number of blows.
        IEnumerator Ready()
        {
            yield return StartRun();
            SetSiege("StageEnds", Time.time + 10000f);
            Me.Health.Configure(1000000f, Me.Health.Team);
            Time.captureDeltaTime = Frame;
            Health.DamageResolved += Count;
        }

        static void Put(Vector3 at) => MovementSim.Place(Me.GetComponent<CharacterController>(), Me.transform, at + Vector3.up * 0.1f);

        static IEnumerator For(float seconds)
        {
            for (float end = Time.time + seconds; Time.time < end;) yield return null;
        }

        static float Flat(Vector3 a, Vector3 b) => Vector3.ProjectOnPlane(a - b, Vector3.up).magnitude;

        static SiegeHazard[] Marks => Object.FindObjectsByType<SiegeHazard>();

        // All of the first theme, with the brain in question: only how they fight differs.
        void Bring(SiegeBrain brain, SiegeEnemyKind kind, bool elite, Vector3 at)
        {
            foreach (SiegeEnemy e in SiegeEnemy.All.ToArray()) if (e != null) Object.DestroyImmediate(e.gameObject);
            SiegeHazard.ClearAll();
            taken = 0f;
            blows = 0;
            enemy = Run.SpawnEnemy(kind, elite, at, 10000f);
            typeof(SiegeEnemy).GetProperty("Brain", Any).SetValue(enemy, brain);
            brain.Attach(enemy);
        }

        static SiegeBrain Brain(SiegeTheme theme, SiegeEnemyKind kind, bool elite) => SiegeBrain.ForGrunt(theme, kind, elite);

        // From the start of one attack to the start of the one `cycles` later. `between` runs every frame.
        IEnumerator Cycles(int cycles, Action between, Action<float> seconds)
        {
            bool was = true;
            int begun = 0;
            float first = 0f;
            for (float end = Time.time + 60f; Time.time < end;)
            {
                yield return null;
                bool now = enemy.Attacking && !enemy.Recovering; // an elite's second slam begins while it still stands there
                if (now && !was)
                {
                    if (begun++ == 0)
                    {
                        first = Time.time;
                        taken = 0f;
                        blows = 0;
                    }
                    else if (begun > cycles)
                    {
                        seconds(Time.time - first);
                        yield break;
                    }
                }
                was = now;
                between?.Invoke();
            }
            Assert.Fail("it stopped attacking");
        }

        static float Distance(SiegeEnemyKind kind) => kind == SiegeEnemyKind.Marksman ? 8f : kind == SiegeEnemyKind.Brute ? 2.35f : 1.5f;

        // The marksman does less than the Choir's, whose one bolt does 12, to somebody who only stands there: one of its three bolts of
        // 7 strikes them. Whoever moves about in a fight runs into the other two, and lost more health to it than to the Choir's.
        [UnityTest, Timeout(300000)]
        public IEnumerator StandingStill_CostsAsMuchAsIntended([Values(SiegeEnemyKind.Swarmer, SiegeEnemyKind.Marksman, SiegeEnemyKind.Brute, SiegeEnemyKind.Giant)] SiegeEnemyKind which)
        {
            bool elite = which == SiegeEnemyKind.Giant; // stands for an elite brute here
            SiegeEnemyKind kind = elite ? SiegeEnemyKind.Brute : which;
            yield return Ready();
            var rate = new float[2];
            for (int i = 0; i < 2; i++)
            {
                Vector3 spot = Floor + Vector3.back * Distance(kind);
                Put(spot);
                Bring(Brain(i == 0 ? SiegeTheme.Choir : SiegeTheme.Court, kind, elite), kind, elite, Floor);
                float quiet = 0f, took = 0f;
                // Thrown about, they come back to where they stood before the next attack.
                yield return Cycles(4, () =>
                {
                    quiet = Marks.Length > 0 ? 0f : quiet + Time.deltaTime;
                    if (quiet > 0.4f && Flat(Me.transform.position, spot) > 0.05f) Put(spot);
                }, s => took = s);
                rate[i] = taken / took;
                Debug.Log($"[report] {(elite ? "elite" : kind.ToString())} {(i == 0 ? "Choir" : "Court")}: {taken / 4f:0.00} in {blows / 4f:0.##} blows every {took / 4f:0.00} s = {rate[i]:0.00}/s");
            }
            Assert.Greater(rate[0], 0f);
            Assert.AreEqual(kind == SiegeEnemyKind.Marksman ? 7f / 12f : 1f, rate[1] / rate[0], 0.05f);
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator TheShrine_LosesAsMuchAsToTheChoir([Values(SiegeEnemyKind.Swarmer, SiegeEnemyKind.Marksman, SiegeEnemyKind.Brute, SiegeEnemyKind.Giant)] SiegeEnemyKind which)
        {
            bool elite = which == SiegeEnemyKind.Giant;
            SiegeEnemyKind kind = elite ? SiegeEnemyKind.Brute : which;
            yield return Ready();
            Put(FarAway);
            var rate = new float[2];
            for (int i = 0; i < 2; i++)
            {
                Bring(Brain(i == 0 ? SiegeTheme.Choir : SiegeTheme.Court, kind, elite), kind, elite, Floor + Vector3.back * 3f);
                Siege<List<SiegeSpawn>>("queue").Clear();
                SetSiege("Stage", SiegeStage.Wave);
                float lost = 0f, before = Run.Shrine.Current, took = 0f;
                yield return Cycles(6, () =>
                {
                    lost += before - Run.Shrine.Current;
                    Run.Shrine.Set(Run.Shrine.Max);
                    before = Run.Shrine.Current;
                }, s => took = s);
                rate[i] = lost / took;
                Debug.Log($"[report] shrine, {(elite ? "elite" : kind.ToString())} {(i == 0 ? "Choir" : "Court")}: {rate[i]:0.000}/s, a cycle of {took / 6f:0.00} s");
                Assert.AreEqual(0f, taken);
            }
            Assert.Greater(rate[0], 0f);
            Assert.AreEqual(1f, rate[1] / rate[0], 0.1f);
        }

        // --- The walker ---------------------------------------------------------------------------------------------------------

        // Goes where `goal` says at the slowest champion's pace, having taken a moment to see each new mark.
        IEnumerator Walker(int cycles, Func<HazardSpec, Vector3> goal, Action<float> seconds = null)
        {
            CharacterController body = Me.GetComponent<CharacterController>();
            var seen = new HashSet<SiegeHazard>();
            Vector3 to = Me.transform.position;
            var plans = new List<(float at, Vector3 to)>();
            yield return Cycles(cycles, () =>
            {
                foreach (SiegeHazard mark in Marks)
                    if (seen.Add(mark)) plans.Add((Time.time + React, goal(mark.Spec)));
                for (int i = 0; i < plans.Count; i++)
                    if (Time.time >= plans[i].at)
                    {
                        to = plans[i].to;
                        plans.RemoveAt(i--);
                    }
                Vector3 way = to - Me.transform.position;
                way.y = 0f;
                body.Move(Vector3.ClampMagnitude(way, Walk * Time.deltaTime));
            }, s => seconds?.Invoke(s));
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator OutThenIn_AvoidsAllOfABrutesPattern_FromTheMiddleOfTheSlam([Values] bool elite, [Values(0f, 90f, 180f)] float turn)
        {
            yield return Ready();
            Put(Floor + Vector3.back * 1.8f); // where it will strike
            Bring(Brain(SiegeTheme.Court, SiegeEnemyKind.Brute, elite), SiegeEnemyKind.Brute, elite, Floor);
            Vector3 way = Quaternion.Euler(0f, turn, 0f) * Vector3.forward;
            var shapes = new List<string>();
            yield return Walker(3, spec =>
            {
                shapes.Add(spec.Shape + " " + spec.Length);
                if (spec.Shape == HazardShape.Circle && spec.Length == CourtBruteBrain.Slam) way = -way; // to and fro: straight on ends at the wall or the shrine
                return spec.Origin + way * (spec.Shape == HazardShape.Ring ? spec.Width - 0.4f : spec.Length + 0.5f);
            });
            Assert.AreEqual(0, blows, string.Join(", ", shapes));
            string pattern = elite ? "Circle 2.4, Ring 5.5, Circle 3" : "Circle 2.4, Ring 5.5";
            StringAssert.StartsWith(pattern + ", " + pattern, string.Join(", ", shapes));
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator OnlyOut_IsNotEnoughAgainstABrute()
        {
            yield return Ready();
            Put(Floor + Vector3.back * 1.8f);
            Bring(Brain(SiegeTheme.Court, SiegeEnemyKind.Brute, false), SiegeEnemyKind.Brute, false, Floor);
            Vector3 stop = Floor + Vector3.back * (1.8f + CourtBruteBrain.Slam + 0.5f);
            yield return Walker(1, spec => stop);
            Assert.AreEqual(1, blows, "the ring, and not the slam");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator AFan_StrikesOnce_AndAStepIntoTheGapAvoidsIt([Values(1.2f, 2f, 3f, 5f, 8f, 10.8f)] float distance)
        {
            yield return Ready();
            Me.GetComponent<CharacterController>().radius = 0.6f; // as wide as the widest
            Vector3 middle = new Vector3(-6f, 0f, -9f), spot = middle + Vector3.right * distance;
            Put(spot);
            Bring(Brain(SiegeTheme.Court, SiegeEnemyKind.Marksman, false), SiegeEnemyKind.Marksman, false, middle);
            yield return WaitFor(() => enemy.Attacking);
            Assert.AreEqual(distance < CourtMarksmanBrain.Narrowest ? 1 : 3, Marks.Length);
            yield return For(1.8f);
            Assert.AreEqual(1, blows, "standing still");

            Put(spot);
            Bring(Brain(SiegeTheme.Court, SiegeEnemyKind.Marksman, false), SiegeEnemyKind.Marksman, false, middle);
            yield return Walker(1, spec =>
            {
                Vector3 from = spec.Origin, to = Me.transform.position - from;
                to.y = 0f;
                float turn = Marks.Length > 1 ? CourtMarksmanBrain.Spread(to.magnitude) * 0.5f : 0f;
                return turn > 0f ? from + Quaternion.Euler(0f, turn, 0f) * to : from + to + Vector3.Cross(Vector3.up, to.normalized) * 1.5f;
            });
            Assert.AreEqual(0, blows, "stepped into the gap");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator RunningIntoAFan_CostsOneBoltAtMost([Values(3f, 5f, 6.5f)] float distance, [Values(0f, 0.5f)] float aside)
        {
            yield return Ready();
            Me.GetComponent<CharacterController>().radius = 0.6f;
            Put(Floor + Vector3.back * distance);
            Bring(Brain(SiegeTheme.Court, SiegeEnemyKind.Marksman, false), SiegeEnemyKind.Marksman, false, Floor);
            yield return WaitFor(() => enemy.Attacking);
            CharacterController body = Me.GetComponent<CharacterController>();
            for (float end = Time.time + 1.6f; Time.time < end;)
            {
                Vector3 way = enemy.transform.position + Vector3.right * aside - Me.transform.position;
                way.y = 0f;
                body.Move(Vector3.ClampMagnitude(way, Walk * Time.deltaTime));
                yield return null;
            }
            Assert.LessOrEqual(blows, 1);
        }

        // --- Stopped --------------------------------------------------------------------------------------------------------------

        public enum Cut { Stun, Shove, Death, CalledOff }

        // `after` seconds into the attack: in the slam, in the ring, in the elite's second slam, or with a fan marked.
        static IEnumerable<TestCaseData> Moments()
        {
            foreach (Cut cut in Enum.GetValues(typeof(Cut)))
            {
                yield return new TestCaseData(SiegeEnemyKind.Brute, false, 0.5f, cut).Returns(null);
                yield return new TestCaseData(SiegeEnemyKind.Brute, false, 1.6f, cut).Returns(null);
                yield return new TestCaseData(SiegeEnemyKind.Brute, true, 1.6f, cut).Returns(null);
                yield return new TestCaseData(SiegeEnemyKind.Brute, true, 2.8f, cut).Returns(null);
                yield return new TestCaseData(SiegeEnemyKind.Marksman, false, 0.5f, cut).Returns(null);
            }
        }

        [UnityTest, Timeout(120000), TestCaseSource(nameof(Moments))]
        public IEnumerator WhatStopsIt_EndsThePattern(SiegeEnemyKind kind, bool elite, float after, Cut cut)
        {
            yield return Ready();
            Put(Floor + Vector3.back * Distance(kind));
            Bring(Brain(SiegeTheme.Court, kind, elite), kind, elite, Floor);
            yield return WaitFor(() => enemy.Attacking);
            yield return For(after);
            Assert.Greater(Marks.Length, 0);
            int before = blows;
            switch (cut)
            {
                case Cut.Stun: Stunned.Apply(enemy.gameObject, 1f); break;
                case Cut.Shove: Knockback.Apply(enemy.gameObject, Vector3.forward, 1f, 0.2f); break;
                case Cut.Death: enemy.Health.TakeDamage(1e9f, null, true); break;
                case Cut.CalledOff:
                    enemy.CallOff();
                    enemy.enabled = false; // or it would begin again
                    break;
            }
            yield return null;
            yield return null;
            Assert.AreEqual(0, Marks.Length, "still marked");
            yield return For(0.45f); // nothing new strikes this early
            Assert.AreEqual(before, blows);
        }

        // Turned aside, a slam stuns the brute, and no ring follows it.
        [UnityTest, Timeout(120000)]
        public IEnumerator ASlamThatDoesNotLand_StopsTheBrute()
        {
            yield return Ready();
            Me.Health.Invulnerable = true;
            Put(Floor + Vector3.back * 2.35f);
            Bring(Brain(SiegeTheme.Court, SiegeEnemyKind.Brute, false), SiegeEnemyKind.Brute, false, Floor);
            yield return WaitFor(() => enemy.Attacking);
            yield return For(CourtBruteBrain.SlamTime + 0.1f);
            Assert.IsTrue(Stunned.IsStunned(enemy.gameObject));
            Assert.AreEqual(0, Marks.Length);
        }
    }

    // What the players see of it, through the game's camera (see SiegeModelShots): -testFilter Anathema.Tests.SiegeCourtShots, without
    // -nographics, and -siegeShots <folder>.
    [Explicit]
    public class SiegeCourtShots : SiegeEventRun
    {
        static string Folder
        {
            get
            {
                string[] args = Environment.GetCommandLineArgs();
                int at = Array.IndexOf(args, "-siegeShots");
                return at >= 0 && at + 1 < args.Length ? args[at + 1] : Path.Combine(Application.persistentDataPath, "SiegeShots");
            }
        }

        static void Shoot(string name)
        {
            const int wide = 1920, high = 1080;
            Directory.CreateDirectory(Folder);
            Camera camera = Camera.main;
            RenderTexture target = RenderTexture.GetTemporary(wide, high, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default, 4);
            RenderTexture before = camera.targetTexture, active = RenderTexture.active;
            camera.targetTexture = target;
            camera.Render();
            camera.targetTexture = before;
            RenderTexture.active = target;
            var picture = new Texture2D(wide, high, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0f, 0f, wide, high), 0, 0);
            RenderTexture.active = active;
            RenderTexture.ReleaseTemporary(target);
            File.WriteAllBytes(Path.Combine(Folder, "Court-" + name + ".png"), picture.EncodeToPNG());
            Object.Destroy(picture);
        }

        static void Clear()
        {
            foreach (SiegeEnemy e in SiegeEnemy.All.ToArray()) if (e != null) Object.DestroyImmediate(e.gameObject);
            SiegeHazard.ClearAll();
        }

        static IEnumerator For(float seconds)
        {
            for (float end = Time.time + seconds; Time.time < end;) yield return null;
        }

        static void Stand(Vector3 at) => MovementSim.Place(Me.GetComponent<CharacterController>(), Me.transform, at + Vector3.up * 0.1f);

        [UnityTest, Timeout(300000)]
        public IEnumerator Fight()
        {
            yield return StartRun();
            SetSiege("StageEnds", Time.time + 10000f);
            SetSiege("GatesDown", 3);
            Me.Health.Invulnerable = true;
            Time.captureDeltaTime = 1f / 60f;
            Vector3 hero = new Vector3(0f, 0f, -9f);
            Stand(hero);
            yield return For(1.5f); // the camera comes along

            foreach (int count in new[] { 3, 20 })
            {
                Clear();
                for (int i = 0; i < count; i++)
                    Run.SpawnEnemy(SiegeEnemyKind.Swarmer, false, hero + Quaternion.Euler(0f, i * 137.5f, 0f) * Vector3.forward * (1.5f + i * 0.12f), 1000f);
                if (count > 3)
                {
                    yield return For(2f);
                    for (float end = Time.time + 2f; Object.FindObjectsByType<SiegeHazard>().Length < 7 && Time.time < end;) yield return null;
                    yield return For(0.15f);
                }
                else yield return For(0.3f);
                Shoot(count > 3 ? "swarmers-crowd" : "swarmers");
            }

            foreach (float distance in new[] { 9f, 3f })
            {
                Clear();
                Stand(hero);
                Run.SpawnEnemy(SiegeEnemyKind.Marksman, false, hero + new Vector3(-0.8f, 0f, 0.6f) * distance, 1000f);
                yield return For(0.6f);
                Shoot(distance > 5f ? "marksman" : "marksman-near");
                yield return For(0.45f);
                if (distance > 5f) Shoot("marksman-bolts");
                yield return For(1f); // until its bolts are gone
            }

            foreach (bool elite in new[] { false, true })
            {
                string name = elite ? "elite" : "brute";
                Clear();
                Stand(hero);
                SiegeEnemy e = Run.SpawnEnemy(SiegeEnemyKind.Brute, elite, hero + Vector3.left * 2.35f, 1000f);
                yield return For(0.75f);
                Shoot(name + "-1-slam");
                Stand(hero + Vector3.right * 2.6f);
                yield return For(0.55f);
                Shoot(name + "-2-ring-begins");
                yield return For(0.7f);
                Shoot(name + "-3-ring");
                if (!elite) continue;
                Stand(hero);
                yield return For(1.1f);
                Shoot(name + "-4-slam");
            }
        }

        [TearDown]
        public void Unhook() => Time.captureDeltaTime = 0f;
    }
}
