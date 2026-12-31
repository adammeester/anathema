using System;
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
using Object = UnityEngine.Object;

namespace Anathema.Tests
{
    // What the bosses choose and how their marked ground is laid out: plain functions, no session needed.
    public class SiegeBossRuleTests
    {
        static readonly SiegeEnemyKind[] Bosses = { SiegeEnemyKind.BossBreaker, SiegeEnemyKind.BossHerald, SiegeEnemyKind.BossTyrant };

        const float SlowestChampion = 4.8f;

        [Test]
        public void Bodies_AreBossSized_NamedApart_AndHaveNoColliders()
        {
            var names = new HashSet<string>();
            var titles = new HashSet<string>();
            foreach (SiegeEnemyKind kind in Bosses)
            {
                var root = new GameObject("Body");
                try
                {
                    float height = SiegeBosses.Build(kind, root.transform, out float radius, out string displayName);
                    Assert.That(height, Is.InRange(3f, 4f), kind.ToString());
                    Assert.That(radius, Is.InRange(0.6f, 1.4f), kind.ToString());
                    Assert.IsTrue(SiegeBosses.TryLook(kind, out SiegeThemes.Look look, out _));
                    Assert.AreEqual(height, SiegeModels.Height(look.Model) * look.Size, 0.35f, "its model is as tall as what attacks hit");
                    Assert.AreEqual(1, root.GetComponentsInChildren<MeshRenderer>().Length);
                    foreach (Collider c in root.GetComponentsInChildren<Collider>()) Assert.IsFalse(c.enabled, "a body part would block shots");
                    Assert.IsTrue(names.Add(displayName));
                    Assert.IsTrue(titles.Add(SiegeBosses.Title(kind)));
                }
                finally { Object.DestroyImmediate(root); }
            }
        }

        [Test]
        public void EveryBoss_HasItsOwnBrain()
        {
            Assert.IsInstanceOf<BreakerBrain>(SiegeBosses.Brain(SiegeEnemyKind.BossBreaker));
            Assert.IsInstanceOf<HeraldBrain>(SiegeBosses.Brain(SiegeEnemyKind.BossHerald));
            Assert.IsInstanceOf<TyrantBrain>(SiegeBosses.Brain(SiegeEnemyKind.BossTyrant));
        }

        [Test]
        public void Breaker_CleavesTwiceThenSlams_AndChargesWhoeverKeepsAway()
        {
            Assert.AreEqual(BreakerBrain.Move.Cleave, BreakerBrain.Choose(2f, true, 0));
            Assert.AreEqual(BreakerBrain.Move.Cleave, BreakerBrain.Choose(2f, true, 1));
            Assert.AreEqual(BreakerBrain.Move.Slam, BreakerBrain.Choose(2f, true, 2));
            Assert.AreEqual(BreakerBrain.Move.Charge, BreakerBrain.Choose(9f, true, 2));
            Assert.AreEqual(BreakerBrain.Move.Approach, BreakerBrain.Choose(9f, false, 2));
        }

        [Test]
        public void Herald_NeverFiresTheVolleyPointBlank()
        {
            Assert.AreEqual(HeraldBrain.Move.Volley, HeraldBrain.Choose(9f, false, false, false, false));
            foreach (bool shockwave in new[] { false, true })
                foreach (bool bombard in new[] { false, true })
                    Assert.AreNotEqual(HeraldBrain.Move.Volley, HeraldBrain.Choose(2f, false, false, shockwave, bombard));
            Assert.AreEqual(HeraldBrain.Move.Channel, HeraldBrain.Choose(2f, true, true, true, true));
        }

        [Test]
        public void Herald_BacksAway_ButNotIntoTheWall()
        {
            Vector3 open = HeraldBrain.Retreat(new Vector3(8f, 0f, 0f), new Vector3(5f, 0f, 0f));
            Assert.Greater(open.x, 0.9f);

            var nearWall = new Vector3(23f, 0f, 0f);
            foreach (Vector3 from in new[] { new Vector3(20f, 0f, 0f), new Vector3(22f, 0f, 3f), new Vector3(23f, 0f, -2f), nearWall })
            {
                Vector3 way = HeraldBrain.Retreat(nearWall, from);
                Assert.AreEqual(1f, way.magnitude, 0.01f);
                Assert.Less(way.x, 0.3f, "walks into the wall");
            }
        }

        [Test]
        public void Tyrant_ChoosesByDistance()
        {
            Assert.AreEqual(TyrantBrain.Move.Cleave, TyrantBrain.Choose(2f, true, true, false, false, 0));
            Assert.AreEqual(TyrantBrain.Move.Slam, TyrantBrain.Choose(2f, true, true, false, false, 2));
            Assert.AreEqual(TyrantBrain.Move.Rings, TyrantBrain.Choose(2f, true, true, true, false, 2));
            Assert.AreEqual(TyrantBrain.Move.Charge, TyrantBrain.Choose(10f, true, true, true, false, 0));
            Assert.AreEqual(TyrantBrain.Move.Storm, TyrantBrain.Choose(10f, false, true, true, false, 0));
            Assert.AreEqual(TyrantBrain.Move.Approach, TyrantBrain.Choose(10f, false, false, true, false, 0));
            Assert.AreEqual(TyrantBrain.Move.Channel, TyrantBrain.Choose(10f, true, true, true, true, 0));
        }

        [Test]
        public void Rings_AreSteppedIntoAndThenOutOf()
        {
            var at = new Vector3(3f, 0f, -7f);
            TyrantBrain.RingPair(at, 1.6f, out HazardSpec ring, out HazardSpec circle);
            for (float r = 0f; r < TyrantBrain.RingOuter; r += 0.25f)
            {
                Vector3 p = at + Quaternion.Euler(0f, r * 100f, 0f) * Vector3.forward * r;
                Assert.IsTrue(ring.Contains(p) || circle.Contains(p), "standing still at " + r + " m is safe");
            }
            Assert.IsFalse(ring.Contains(at + Vector3.right * 3.5f), "nowhere to step in to");
            Assert.IsFalse(circle.Contains(at + Vector3.right * 4.5f), "nowhere to step out to");
            Assert.Greater((circle.Windup - ring.Windup) * SlowestChampion, circle.Length + 0.3f, "can't get out from the middle in time");
        }

        [Test]
        public void SecondVolley_FallsIntoTheGapsOfTheFirst()
        {
            Vector3[] first = SiegeBossBrain.Lanes(Vector3.forward, 5), second = SiegeBossBrain.Lanes(Vector3.forward, 4);
            Assert.AreEqual(0f, Vector3.Angle(first[2], Vector3.forward), 0.1f);
            for (int i = 0; i < second.Length; i++)
            {
                Assert.AreEqual(9f, Vector3.Angle(second[i], first[i]), 0.1f);
                Assert.AreEqual(9f, Vector3.Angle(second[i], first[i + 1]), 0.1f);
            }
        }

        [Test]
        public void Blasts_FindEveryPlayer_AndNeverOverlap()
        {
            var random = new System.Random(4);
            var players = new List<Vector3> { new Vector3(0f, 0f, -5f), new Vector3(1f, 0f, -5f), new Vector3(24f, 0f, 0f) };
            for (int run = 0; run < 50; run++)
            {
                List<Vector3> points = SiegeBossBrain.BlastPoints(players, 3, random);
                foreach (Vector3 p in players)
                    Assert.IsTrue(points.Exists(at => HazardSpec.Circle(at, SiegeBossBrain.BlastRadius, 1f).Contains(p)), "a player was left out");
                for (int i = 0; i < points.Count; i++)
                    for (int j = i + 1; j < points.Count; j++)
                        Assert.GreaterOrEqual(Vector3.Distance(points[i], points[j]), SiegeBossBrain.BlastSpacing - 0.001f);
            }
            Assert.IsEmpty(SiegeBossBrain.BlastPoints(new List<Vector3>(), 3, random), "nobody standing: nothing to aim at");
        }

        [Test]
        public void Charge_StopsShortOfTheShrineAndTheWall()
        {
            // Straight at it, past it, and away from it.
            Assert.AreEqual(7f, SiegeBossBrain.RunBefore(new Vector3(0f, 0f, -10f), Vector3.forward, 13f, Vector3.zero, 3f), 0.01f);
            Assert.AreEqual(13f, SiegeBossBrain.RunBefore(new Vector3(4f, 0f, -10f), Vector3.forward, 13f, Vector3.zero, 3f), 0.01f);
            Assert.AreEqual(13f, SiegeBossBrain.RunBefore(new Vector3(0f, 0f, -10f), Vector3.back, 13f, Vector3.zero, 3f), 0.01f);
            var nearWall = new Vector3(SiegeMap.PlazaRadius - 3f, 0f, 0f);
            Assert.AreEqual(3f, SiegeMap.Run(nearWall, Vector3.right, 13f), 0.01f);
            Assert.AreEqual(2f, SiegeMap.Run(nearWall, Vector3.right, 13f, 1f), 0.01f);
            Assert.AreEqual(13f, SiegeMap.Run(nearWall, Vector3.left, 13f), 0.01f);
        }
    }

    // The bosses fighting in a real solo run (set up as in SiegeRunTests). What another machine is shown needs a client.
    public class SiegeBossTests
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        NetGame game;
        NetworkManager manager;
        SiegeGame run;
        Health me;

        object Field(string name) => typeof(NetGame).GetField(name, Any).GetValue(game);
        void SetField(string name, object value) => typeof(NetGame).GetField(name, Any).SetValue(game, value);
        void Call(string name, params object[] args) => typeof(NetGame).GetMethod(name, Any).Invoke(game, args);
        string Phase => Field("phase").ToString();
        void SetSiege(string property, object value) => typeof(SiegeGame).GetProperty(property, Any).SetValue(run, value);

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            SiegeProfile.Prefix = "Anathema.Test.Siege."; // the player's own progress is never touched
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
            SceneManager.SetActiveScene(SceneManager.CreateScene("After bosses " + Time.frameCount));
            yield return SceneManager.UnloadSceneAsync(last);
        }

        IEnumerator StartRun()
        {
            Call("StartSolo");
            Assert.AreEqual("Lobby", Phase, (string)Field("notice"));
            int index = Array.FindIndex(CharacterSelectView.Roster, c => c.prefabPath.EndsWith("_Psyker"));
            Assert.GreaterOrEqual(index, 0);
            Call("SetMyCharacter", index);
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
            run = SiegeGame.Current;
            Assert.IsNotNull(run);
            me = NetPlayer.Local.Health;
        }

        // The boss of `wave` alone, in a wave that lasts for as long as it lives.
        SiegeEnemy Face(int wave)
        {
            SetSiege("Wave", wave);
            SiegeEnemy boss = run.SpawnEnemy(SiegeTuning.BossOf(wave), false, Quaternion.Euler(0f, 67.5f, 0f) * Vector3.forward * 14f);
            SetSiege("Stage", SiegeStage.Wave);
            return boss;
        }

        static SiegeHazard[] Hazards => Object.FindObjectsByType<SiegeHazard>();
        static bool Channelling => Array.Exists(Hazards, h => h.Spec.Tint == HazardSpec.Channel);

        // Loops run until a game time or a real one, never for a number of frames: headless frames are far shorter.
        static Func<bool> Within(float gameSeconds, float realSeconds)
        {
            float gameEnd = Time.time + gameSeconds, realEnd = Time.realtimeSinceStartup + realSeconds;
            return () => Time.time < gameEnd && Time.realtimeSinceStartup < realEnd;
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Boss_UsesItsAttacks_WithinTheDamageLimit([Values(5, 10, 15)] int wave)
        {
            yield return StartRun();
            // Sturdy enough to live through a few of its blows however far enemies' damage has grown.
            float growth = SiegeTuning.DamageGrowth(wave);
            me.SetRunMaxHealth(me.Max * (growth - 1f));
            SiegeEnemy boss = Face(wave);
            // The last boss starts just above its second phase, so both are seen.
            if (wave == 15) boss.Health.Strike(Hit.Direct(boss.Health.Max * 0.45f), me.gameObject, null, true);

            float worst = 0f, nearest = float.MaxValue;
            int blows = 0;
            bool shrineHurt = false;
            me.DamageTaken += (dealt, source) =>
            {
                if (boss == null || source != boss.gameObject) return;
                worst = Mathf.Max(worst, dealt);
                blows++;
            };
            var seen = new HashSet<string>();
            Time.timeScale = 6f;
            float began = Time.time;
            for (Func<bool> on = Within(80f, 25f); on();)
            {
                Assert.IsNotNull(boss);
                foreach (SiegeHazard h in Hazards)
                    seen.Add(h.Spec.Shape + (h.Spec.Tint == HazardSpec.Heavy ? " heavy" : h.Spec.Tint == HazardSpec.Channel ? " channel" : ""));
                if (me.Current < me.Max * 0.5f && !me.IsDead) me.ResetHealth();
                if (run.Shrine.Current < run.Shrine.Max) shrineHurt = true;
                run.Shrine.Set(run.Shrine.Max);
                nearest = Mathf.Min(nearest, new Vector2(boss.transform.position.x, boss.transform.position.z).magnitude);
                if (wave == 15 && Time.time - began > 25f && boss.Health.Normalized > 0.5f)
                    boss.Health.Strike(Hit.Direct(boss.Health.Max * 0.1f), me.gameObject, null, true);
                yield return null;
            }

            string report = $"wave {wave}: {blows} blows, worst {worst:0.0} of {me.Max:0}, marked: {string.Join(", ", seen)}";
            Debug.Log(report);
            string[] expected = wave == 5 ? new[] { "Cone", "Circle heavy" }
                : wave == 10 ? new[] { "Line", "Circle", "Circle channel" }
                : new[] { "Cone", "Ring", "Circle heavy", "Circle channel" };
            foreach (string attack in expected) Assert.IsTrue(seen.Contains(attack), "never used: " + attack + " (" + report + ")");
            Assert.Greater(blows, 0, report);
            Assert.LessOrEqual(worst, 36f * growth, report);
            Assert.IsTrue(shrineHurt, "the shrine was never threatened; " + report);
            Assert.GreaterOrEqual(nearest, SiegeShrine.Radius, "it walked into the shrine");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator WithEveryoneDown_TheShrineOutlastsARespawn([Values(5, 10, 15)] int wave)
        {
            yield return StartRun();
            SiegeEnemy boss = Face(wave);
            Time.timeScale = 6f;
            for (Func<bool> on = Within(10f, 5f); !me.IsDead && on();)
            {
                me.Strike(Hit.Direct(100000f), boss.gameObject, null, true);
                yield return null;
            }
            Assert.IsTrue(me.IsDead);
            var returns = (Dictionary<ulong, float>)typeof(SiegeGame).GetField("returnsAt", Any).GetValue(run);
            returns[manager.LocalClientId] = Time.time + 100000f;

            for (Func<bool> on = Within(40f, 12f); run.Shrine.Normalized >= 1f && on();) yield return null;
            Assert.Less(run.Shrine.Normalized, 1f, "a boss with nobody to fight left the shrine alone");
            for (Func<bool> on = Within(SiegeTuning.RespawnSeconds, 12f); on();) yield return null;
            Debug.Log($"[report] wave {wave}: shrine at {run.Shrine.Normalized:P0} after {SiegeTuning.RespawnSeconds} s with the boss alone");
            Assert.That(run.Shrine.Normalized, Is.InRange(0.5f, 0.95f));
        }

        // The real wave, escort and all, left alone just when it is at its fullest: the worst moment for a lone player to fall.
        [UnityTest, Timeout(120000)]
        public IEnumerator WithEveryoneDown_MidWave_TheShrineOutlastsARespawn([Values(5, 10, 15)] int wave)
        {
            yield return StartRun();
            SetSiege("Wave", wave);
            SetSiege("StageEnds", 0f);
            Time.timeScale = 6f;
            for (Func<bool> on = Within(30f, 15f); on();)
            {
                me.ResetHealth();
                run.Shrine.Set(run.Shrine.Max);
                yield return null;
            }
            Assert.AreEqual(SiegeStage.Wave, run.Stage);
            for (Func<bool> on = Within(5f, 5f); !me.IsDead && on();)
            {
                me.Strike(Hit.Direct(100000f), run.Boss.gameObject, null, true);
                yield return null;
            }
            Assert.IsTrue(me.IsDead);
            int near = SiegeEnemy.All.Count;
            for (Func<bool> on = Within(SiegeTuning.RespawnSeconds + 2f, 15f); me.IsDead && !run.Finished && on();) yield return null;
            Debug.Log($"[report] wave {wave}: shrine at {run.Shrine.Normalized:P0} after a respawn with {near} to {SiegeEnemy.All.Count} enemies about");
            Assert.IsFalse(run.Finished, "one fall ended the run");
            Assert.IsFalse(me.IsDead);
            Assert.GreaterOrEqual(run.Shrine.Normalized, 0.15f);
        }

        // There is nearly always a crowd about by now, and he calls all the same, as many as are worth calling.
        [UnityTest, Timeout(120000)]
        public IEnumerator TheHerald_CallsSwarmers_BesideAnEscort()
        {
            yield return StartRun();
            SiegeEnemy boss = Face(10);
            me.Invulnerable = true;
            for (int i = 0; i < 2 * SiegeTuning.PackSize; i++) run.SpawnEnemy(SiegeEnemyKind.Swarmer, false, SiegeMap.Gate(i % 3));
            yield return null;
            foreach (string other in new[] { "channelAt", "shockwaveAt", "bombardAt" }) typeof(HeraldBrain).GetField(other, Any).SetValue(boss.Brain, float.MaxValue);
            typeof(HeraldBrain).GetField("callAt", Any).SetValue(boss.Brain, 0f);
            int before = SiegeEnemy.All.Count, called = (2 + NetPlayer.All.Count) * SiegeTuning.SwarmersPerPoint;
            Time.timeScale = 4f;
            for (Func<bool> on = Within(20f, 10f); SiegeEnemy.All.Count == before && on();) yield return null;
            for (Func<bool> on = Within(1f, 5f); on();) yield return null;
            Assert.AreEqual(before + called, SiegeEnemy.All.Count);
            foreach (SiegeEnemy e in SiegeEnemy.All.Skip(before))
                Assert.IsTrue(SiegeMap.Inside(e.transform.position, 0.3f), "called into a wall at " + e.transform.position);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator StunningTheChannel_StopsIt_AndLeavesTheBossOpen()
        {
            yield return StartRun();
            SiegeEnemy boss = Face(10);
            Time.timeScale = 6f;
            for (Func<bool> on = Within(60f, 20f); !Channelling && on();)
            {
                if (me.Current < me.Max * 0.5f && !me.IsDead) me.ResetHealth();
                yield return null;
            }
            Assert.IsTrue(Channelling, "it never channelled");
            Time.timeScale = 1f;
            Stunned.Apply(boss.gameObject, 2f);
            yield return new WaitForSeconds(0.1f);
            Assert.IsTrue(boss.Staggered);
            Assert.IsFalse(Channelling, "the channel went on");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator PassingThroughAHeavyBlow_StaggersTheBoss()
        {
            yield return StartRun();
            SiegeEnemy boss = Face(5);
            me.Invulnerable = true;
            Time.timeScale = 6f;
            for (Func<bool> on = Within(60f, 20f); !boss.Staggered && on();) yield return null;
            Assert.IsTrue(boss.Staggered);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Staggered_EverythingItHadMarkedIsCalledOff()
        {
            yield return StartRun();
            SiegeEnemy boss = Face(10);
            Time.timeScale = 4f;
            for (Func<bool> on = Within(40f, 15f); Hazards.Length < 3 && on();) yield return null;
            Assert.GreaterOrEqual(Hazards.Length, 3, "it never marked several places at once");
            Time.timeScale = 1f;
            boss.Stagger();
            yield return new WaitForSeconds(0.2f);
            Assert.IsEmpty(Hazards);
        }
    }
}
