using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Anathema.Abilities;
using Anathema.Combat;
using Anathema.Net;
using Anathema.Player;
using Anathema.Siege;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Anathema.Tests
{
    // What the shrine shows of its health. Whether enemies can hurt it is tested with them (SiegeBossTests).
    public class SiegeShrineTests
    {
        SiegeShrine shrine;

        [TearDown]
        public void TearDown()
        {
            if (shrine != null) Object.Destroy(shrine.gameObject);
        }

        int Lit()
        {
            int lit = 0;
            foreach (Renderer r in shrine.GetComponentsInChildren<Renderer>())
                if (r.name.StartsWith("Flame") && r.transform.lossyScale.magnitude > 0.1f) lit++;
            return lit;
        }

        [UnityTest]
        public IEnumerator ItsFiresGoOut_AsItFails_AndLightAgain_WhenItIsMended()
        {
            shrine = SiegeShrine.Build(new Vector3(500f, 0f, 0f), 1200f);
            foreach ((float health, int fires) in new[] { (1200f, 8), (1199f, 8), (1050f, 7), (600f, 4), (1f, 1), (0f, 0), (1200f, 8) })
            {
                shrine.Set(health);
                Assert.AreEqual(fires, shrine.Burning, "at " + health);
                yield return new WaitForSeconds(0.5f);
                Assert.AreEqual(fires, Lit(), "burning at " + health);
            }
        }

        // Bodies stop at its radius, so nothing of it may stand further out; and only its own collider may stop them.
        [UnityTest]
        public IEnumerator ItStandsInsideItsRadius_WithOneCollider()
        {
            shrine = SiegeShrine.Build(new Vector3(500f, 0f, 0f), 1200f);
            yield return null;
            Assert.AreEqual(1, shrine.GetComponentsInChildren<Collider>().Length);
            Renderer[] parts = shrine.GetComponentsInChildren<Renderer>();
            Assert.AreEqual(3 + SiegeShrine.Fires, parts.Length);
            foreach (Renderer r in parts)
            {
                Bounds b = r.bounds;
                Assert.That(b.min.x, Is.GreaterThanOrEqualTo(500f - SiegeShrine.Radius), r.name);
                Assert.That(b.max.x, Is.LessThanOrEqualTo(500f + SiegeShrine.Radius), r.name);
                Assert.That(b.min.z, Is.GreaterThanOrEqualTo(-SiegeShrine.Radius), r.name);
                Assert.That(b.max.z, Is.LessThanOrEqualTo(SiegeShrine.Radius), r.name);
                Assert.That(b.min.y, Is.GreaterThan(-0.05f), r.name);
                Assert.That(b.max.y, Is.LessThan(3.4f), r.name); // higher, and it would hide whoever stands behind it
            }
        }
    }

    // The shape of the map and finding the way through it: plain functions, no scene needed.
    public class SiegeMapRuleTests
    {
        static float FromLane(Vector3 p, int lane)
        {
            IReadOnlyList<Vector3> path = SiegeMap.Path(lane);
            float best = float.MaxValue;
            for (int i = 0; i + 1 < path.Count; i++)
            {
                Vector3 leg = path[i + 1] - path[i];
                best = Mathf.Min(best, Vector3.Distance(p, path[i] + leg * Mathf.Clamp01(Vector3.Dot(p - path[i], leg) / leg.sqrMagnitude)));
            }
            return best;
        }

        [Test]
        public void ThreeLanes_EvenlySpread_AndTheShopOffAllOfThem()
        {
            Assert.AreEqual(3, SiegeMap.MaxLanes);
            Assert.AreEqual(SiegeMap.MaxLanes, SiegeMap.Lanes, "unless the leader of a lobby says otherwise (SiegeLaneTests)");
            Assert.That(SiegeMap.LaneWidth, Is.InRange(9f, 10f));
            var names = new HashSet<string>();
            for (int i = 0; i < SiegeMap.Lanes; i++)
            {
                Assert.IsTrue(names.Add(SiegeMap.LaneName(i)));
                Assert.That(SiegeMap.Gate(i).magnitude, Is.InRange(45f, SiegeMap.Reach));
                Assert.AreEqual(120f, Vector3.Angle(SiegeMap.Path(i)[1], SiegeMap.Path((i + 1) % SiegeMap.Lanes)[1]), 0.1f);
                foreach (Vector3 corner in ShopCorners) Assert.Greater(FromLane(corner, i), SiegeMap.LaneWidth * 0.5f + 1.5f, "the shop stands in " + SiegeMap.LaneName(i));
                Assert.Less(Vector3.Angle(SiegeMap.GateFacing(i), -SiegeMap.Gate(i)), 30f);
            }
        }

        static IEnumerable<Vector3> ShopCorners
        {
            get
            {
                Rect room = SiegeMap.ShopRoom;
                foreach (float x in new[] { room.xMin, room.xMax })
                    foreach (float z in new[] { room.yMin, room.yMax }) yield return new Vector3(x, 0f, z);
            }
        }

        // Anywhere on the shop's side of the plaza's edge.
        static bool InShop(Vector3 p) => p.x < -SiegeMap.PlazaRadius && p.z > SiegeMap.ShopRoom.yMin - 1f && p.z < SiegeMap.ShopRoom.yMax + 1f;

        // Walks as an enemy does, and is kept on the floor as one is. Returns how far it was until it touched
        // whoever stands at the goal, or more than `most` if it got stuck.
        static float Walk(Vector3 from, Vector3 goal, float radius, float most, Action<Vector3> each = null)
        {
            const float Step = 0.25f;
            Vector3 at = from;
            float walked = 0f;
            for (; Vector3.Distance(at, goal) > 0.6f + radius && walked <= most; walked += Step)
            {
                at = SiegeMap.Keep(Vector3.MoveTowards(at, SiegeMap.Next(at, goal), Step), radius);
                each?.Invoke(at);
            }
            return walked;
        }

        [Test]
        public void TheShop_IsARoomOfItsOwn_WithOneWayIn()
        {
            Rect room = SiegeMap.ShopRoom, door = SiegeMap.ShopDoor;
            Assert.That(room.width, Is.InRange(9f, 12f));
            Assert.That(room.height + SiegeMap.ShopBack, Is.InRange(9f, 12f));
            Assert.AreEqual(5f, door.height, 0.5f);
            foreach (Vector3 corner in ShopCorners) Assert.Greater(corner.magnitude, SiegeMap.PlazaRadius + 1f, "it reaches into the plaza");

            // Three heroes at the counter, all in buying range of the middle of it.
            for (int i = -1; i <= 1; i++)
            {
                var hero = new Vector3(SiegeMap.Shop.x + i * 1.6f, 0f, room.yMax - 0.55f);
                Assert.IsTrue(SiegeMap.Inside(hero, 0.5f));
                Assert.Less(Vector3.Distance(hero, SiegeMap.Shop), SiegeShop.Reach);
            }

            // In through the door in a straight line; through a wall from everywhere else round it.
            var threshold = new Vector3(room.xMax - 1f, 0f, door.center.y);
            Assert.IsTrue(SiegeMap.Open(new Vector3(-12f, 0f, door.center.y), threshold));
            Assert.IsTrue(SiegeMap.Inside(new Vector3((room.xMax - SiegeMap.PlazaRadius) * 0.5f, 0f, door.center.y), 1.2f), "a boss doesn't fit through");
            Assert.IsFalse(SiegeMap.Open(new Vector3(-13f, 0f, 9f), SiegeMap.Shop));
            Assert.IsFalse(SiegeMap.Open(new Vector3(-15f, 0f, -5f), SiegeMap.Shop));
            Assert.IsFalse(SiegeMap.Open(SiegeMap.Path(1)[1], SiegeMap.Shop));
            foreach (Vector3 way in new[] { Vector3.left, Vector3.back, Vector3.forward })
                Assert.Less(SiegeMap.Run(SiegeMap.Shop, way, 30f, 0.5f), 7f, "it is open to the " + way);
        }

        [Test]
        public void TheWalkToTheShop_TakesLessThanSixSeconds()
        {
            for (int i = 0; i < 12; i++)
            {
                float walked = Walk(Quaternion.Euler(0f, i * 30f, 0f) * Vector3.forward * SiegeMap.SpawnRing, SiegeMap.Shop, 0.5f, 60f);
                Assert.Less(walked / 5f, 6f);
            }
        }

        // The doorway is where a wide body could catch: every way between the two sides of it, however close to its posts.
        [Test]
        public void Next_LeadsInAndOutOfTheShop([Values(0.4f, 0.8f, 1.2f)] float radius)
        {
            var spots = new List<Vector3>();
            for (float x = -29f; x <= -8f; x += 0.7f)
                for (float z = -11f; z <= 14f; z += 0.7f)
                    if (SiegeMap.Inside(new Vector3(x, 0f, z), 0.4f)) spots.Add(new Vector3(x, 0f, z));
            var middle = new Vector3((SiegeMap.ShopRoom.xMax - SiegeMap.PlazaRadius) * 0.5f, 0f, SiegeMap.ShopDoor.center.y);
            int walks = 0, n = 0;
            foreach (Vector3 from in spots)
                foreach (Vector3 goal in spots)
                {
                    bool insideOut = InShop(from) != InShop(goal), byTheDoor = Vector3.Distance(from, middle) < 5f && Vector3.Distance(goal, middle) < 5f;
                    if (!SiegeMap.Inside(from, radius) || !insideOut && !byTheDoor || !byTheDoor && n++ % 11 != 0) continue;
                    // Hardly a detour from the plaza; the lane next door has to be left by its mouth first.
                    bool byLane = Mathf.Min(from.x, goal.x) < -16f && Mathf.Min(from.z, goal.z) < -2f;
                    float most = byLane ? 42f : Vector3.Distance(from, middle) + Vector3.Distance(middle, goal) + 4f;
                    Assert.LessOrEqual(Walk(from, goal, radius, most), most, $"from {from} to {goal}");
                    walks++;
                }
            Assert.Greater(walks, 2000);
        }

        [Test]
        public void NobodyOnTheWayToTheShrine_GoesThroughTheShop()
        {
            for (float x = -54f; x <= 54f; x += 2f)
                for (float z = -54f; z <= 54f; z += 2f)
                {
                    var from = new Vector3(x, 0f, z);
                    if (SiegeMap.Inside(from, 0.8f) && !InShop(from))
                        Walk(from, SiegeMap.Shrine, 0.8f, 80f, at => Assert.IsFalse(InShop(at), $"from {from} by way of {at}"));
                }
            var random = new System.Random(5);
            for (int i = 0; i < 60; i++) Assert.IsFalse(InShop(SiegeMap.HoldPoint(random)));
        }

        [Test]
        public void Keep_BringsAnyPointBack_ToTheNearestFloor()
        {
            var floor = new List<Vector3>();
            for (float x = -60f; x <= 60f; x += 1.5f)
                for (float z = -60f; z <= 60f; z += 1.5f)
                    if (SiegeMap.Inside(new Vector3(x, 0f, z), 1f)) floor.Add(new Vector3(x, 0f, z));
            Assert.Greater(floor.Count, 500);
            for (float x = -80f; x <= 80f; x += 2.3f)
                for (float z = -80f; z <= 80f; z += 2.3f)
                    foreach (float radius in new[] { 0f, 0.5f, 1f })
                    {
                        var p = new Vector3(x, 3f, z);
                        Vector3 kept = SiegeMap.Keep(p, radius);
                        Assert.AreEqual(0f, kept.y);
                        p.y = 0f;
                        Assert.IsTrue(SiegeMap.Inside(kept, radius), $"{p} was put at {kept}, radius {radius}");
                        if (SiegeMap.Inside(p, radius)) Assert.Less(Vector3.Distance(p, kept), 0.001f, $"{p} was fine where it was");
                        if (radius < 1f) continue;
                        float nearest = float.MaxValue;
                        foreach (Vector3 f in floor) nearest = Mathf.Min(nearest, Vector3.Distance(p, f));
                        Assert.LessOrEqual(Vector3.Distance(p, kept), nearest + 0.05f, $"{p} was put further away than needed");
                    }
        }

        // Every way between a grid of points and the places that matter, walked in steps of half a metre.
        [Test]
        public void Next_LeadsFromAnywhere_ToAnywhere([Values(0.5f, 1.1f)] float radius)
        {
            var goals = new List<Vector3> { new Vector3(0f, 0f, -SiegeMap.SpawnRing), SiegeMap.Shop, new Vector3(-27f, 0f, 0f) };
            for (int i = 0; i < SiegeMap.Lanes; i++)
            {
                Vector3 along = SiegeMap.GateFacing(i), side = Vector3.Cross(Vector3.up, along);
                goals.Add(SiegeMap.Gate(i));
                goals.Add(Vector3.Lerp(SiegeMap.Path(i)[1], SiegeMap.Path(i)[2], 0.5f) + side * 4f);
                goals.Add(SiegeMap.HoldPoint(new System.Random(1), 1 << i));
            }
            for (float x = -54f; x <= 54f; x += 4f)
                for (float z = -54f; z <= 54f; z += 4f)
                {
                    var from = new Vector3(x, 0f, z);
                    if (!SiegeMap.Inside(from, radius)) continue;
                    foreach (Vector3 goal in goals)
                    {
                        Vector3 at = from;
                        float walked = 0f;
                        while (Vector3.Distance(at, goal) > 1f && walked < 130f)
                        {
                            at = SiegeMap.Keep(Vector3.MoveTowards(at, SiegeMap.Next(at, goal), 0.5f), radius); // as an enemy is kept
                            walked += 0.5f;
                        }
                        Assert.Less(walked, 130f, $"from {from} to {goal}: stuck at {at}");
                        Assert.Less(walked, from.magnitude + goal.magnitude + 8f, $"from {from} to {goal}: went a long way round");
                    }
                }
        }

        [Test]
        public void Open_LooksDownALane_ButNotIntoAnother()
        {
            for (int i = 0; i < SiegeMap.Lanes; i++)
            {
                Assert.IsTrue(SiegeMap.Open(SiegeMap.Shrine, SiegeMap.Path(i)[1]));
                Assert.IsTrue(SiegeMap.Open(SiegeMap.Path(i)[1], SiegeMap.Gate(i)));
                int next = (i + 1) % SiegeMap.Lanes;
                Assert.IsFalse(SiegeMap.Open(SiegeMap.Gate(i), SiegeMap.Gate(next)));
                Assert.IsFalse(SiegeMap.Open(SiegeMap.Path(i)[1], SiegeMap.Path(next)[1]));
            }
        }

        [Test]
        public void HoldPoint_IsInOneOfTheGivenLanes()
        {
            var random = new System.Random(3);
            for (int i = 0; i < SiegeMap.Lanes; i++)
                for (int n = 0; n < 10; n++)
                    Assert.Less(FromLane(SiegeMap.HoldPoint(random, 1 << i), i), 0.1f);
        }
    }

    // The built scene against those rules, then enemies and champions in it in a real solo run.
    public class SiegeMapTests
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
            Time.captureDeltaTime = 0f;
            SiegeRules.Reset();
            SiegeProfile.Clear();
            SiegeProfile.Prefix = SiegeProfile.RealPrefix;
            if (manager != null) manager.Shutdown();
            yield return null;
            yield return null;
            if (game != null) Object.Destroy(game.gameObject);
            Scene last = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("After the map " + Time.frameCount));
            yield return SceneManager.UnloadSceneAsync(last);
        }

        // A run held in its first countdown, so the only enemies are the ones a test brings.
        IEnumerator StartRun(string champion = "Vael")
        {
            Call("StartSolo");
            Assert.AreEqual("Lobby", Phase, (string)Field("notice"));
            int index = Array.FindIndex(CharacterSelectView.Roster, c => c.prefabPath.EndsWith("_" + champion));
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
            me = NetPlayer.Local.Health;
            me.Invulnerable = true;
            SetSiege("StageEnds", float.MaxValue);
            // The mouse means nothing in a headless run.
            me.GetComponent<MouseAim>().enabled = false;
        }

        // Out of the fight, and not coming back.
        IEnumerator KillMe()
        {
            me.Invulnerable = false;
            for (float end = Time.realtimeSinceStartup + 5f; !me.IsDead && Time.realtimeSinceStartup < end;)
            {
                me.TakeDamage(100000f, null, true);
                yield return null;
            }
            Assert.IsTrue(me.IsDead);
            var returns = (Dictionary<ulong, float>)typeof(SiegeGame).GetField("returnsAt", Any).GetValue(run);
            returns[manager.LocalClientId] = Time.time + 100000f;
        }

        static void Put(Health who, Vector3 at) => MovementSim.Place(who.GetComponent<CharacterController>(), who.transform, at + Vector3.up * 0.1f);

        // Loops run until a game time or a real one, never for a number of frames: headless frames are far shorter.
        static Func<bool> Within(float gameSeconds, float realSeconds)
        {
            float gameEnd = Time.time + gameSeconds, realEnd = Time.realtimeSinceStartup + realSeconds;
            return () => Time.time < gameEnd && Time.realtimeSinceStartup < realEnd;
        }

        // --- The scene -----------------------------------------------------------------------------------------------------

        [Test]
        public void TheMap_IsNotAnArena()
        {
            Assert.IsTrue(Application.CanStreamedLevelBeLoaded(SiegeMap.Scene), "not in the build settings");
            CollectionAssert.DoesNotContain(NetGame.ArenaScenes, SiegeMap.Scene, "the arena modes would play on it");
        }

        // Its colliders agree with SiegeMap everywhere: open where there is floor, solid for far longer than any leap where
        // there is none. That includes the lanes that are not in use.
        [UnityTest]
        public IEnumerator TheScene_IsOpenOnTheFloor_AndSolidRoundIt([Values(1, 2, 3)] int lanes)
        {
            SiegeRules.Set(lanes, true);
            yield return SceneManager.LoadSceneAsync(SiegeMap.Scene);
            Physics.SyncTransforms();
            var found = new Collider[8];
            var wrong = new List<string>();
            int open = 0, solid = 0, covered = 0;
            for (float x = -75f; x <= 75f; x += 0.7f)
                for (float z = -75f; z <= 75f; z += 0.7f)
                {
                    var p = new Vector3(x, 0f, z);
                    int count = Physics.OverlapSphereNonAlloc(p + Vector3.up, 0.45f, found);
                    if (SiegeMap.Inside(p, 0.55f))
                    {
                        if (!Physics.Raycast(p + Vector3.up * 0.5f, Vector3.down, out RaycastHit floor, 2f) || Mathf.Abs(floor.point.y) > 0.01f) wrong.Add("no floor at " + p);
                        if (count == 0) open++;
                        else if (Array.TrueForAll(found, c => c == null || Array.IndexOf(found, c) >= count || c.name == "Cover")) covered++;
                        else wrong.Add("blocked at " + p);
                    }
                    else if (Vector3.Distance(p, SiegeMap.Keep(p, 0f)) is float away && away > 0.1f && away < 22f)
                    {
                        if (count > 0) solid++;
                        else wrong.Add("open at " + p + ", " + away + " m out");
                    }
                }
            Assert.IsEmpty(wrong, wrong.Count + ": " + string.Join("; ", wrong.GetRange(0, Mathf.Min(12, wrong.Count))));
            Assert.Greater(open, 1500 + 400 * lanes);
            Assert.Greater(solid, 5000);
            Assert.That(covered, Is.InRange(6, 120), "a few small covers, no more");
        }

        [UnityTest]
        public IEnumerator TheShop_TheSpawnRing_AndTheHoldPoints_AreClear()
        {
            yield return SceneManager.LoadSceneAsync(SiegeMap.Scene);
            Physics.SyncTransforms();
            void Clear(string what, Vector3 at, float radius)
            {
                Assert.IsTrue(SiegeMap.Inside(at, radius), what + " reaches over the edge");
                Collider[] there = Physics.OverlapCapsule(at + Vector3.up * (radius + 0.05f), at + Vector3.up * (radius + 3f), radius);
                Assert.IsEmpty(there, what + " is blocked by " + string.Join(", ", Array.ConvertAll(there, c => c.name)));
            }
            Clear("the counter", SiegeMap.Shop, 1.2f);
            Clear("the shop's door", new Vector3((SiegeMap.ShopRoom.xMax - SiegeMap.PlazaRadius) * 0.5f, 0f, SiegeMap.ShopDoor.center.y), 2.3f);
            for (int i = 0; i < 12; i++) Clear("the spawn ring", Quaternion.Euler(0f, i * 30f, 0f) * Vector3.forward * SiegeMap.SpawnRing, 0.6f);
            for (int i = 0; i < SiegeMap.Lanes; i++)
            {
                Clear("a hold point", SiegeMap.HoldPoint(new System.Random(1), 1 << i), SiegeTuning.HoldRadius);
                Clear("a gate", SiegeMap.Gate(i), 1.4f);
            }
        }

        [UnityTest]
        public IEnumerator ARun_IsPlayedOnIt_WithThePlayerOnTheSpawnRing()
        {
            yield return StartRun();
            Assert.AreEqual(SiegeMap.Scene, SceneManager.GetActiveScene().name);
            Vector3 at = me.transform.position;
            Assert.AreEqual(SiegeMap.SpawnRing, new Vector2(at.x, at.z).magnitude, 1f);
        }

        // --- Enemies ---------------------------------------------------------------------------------------------------------

        static float LaneLength(int lane) => SiegeMap.Path(lane)[1].magnitude + Vector3.Distance(SiegeMap.Path(lane)[1], SiegeMap.Gate(lane));

        // With nobody to fight, each walks its own lane to the shrine and starts on it. `slack`: against walking there in a
        // straight line at full speed.
        IEnumerator March(SiegeEnemyKind[] kinds, float slack)
        {
            yield return StartRun();
            yield return KillMe();
            Time.timeScale = 6f;
            foreach (SiegeEnemyKind kind in kinds)
            {
                run.Shrine.Set(run.Shrine.Max);
                float began = Time.time, slowest = 0f;
                var walking = new Dictionary<SiegeEnemy, int>();
                for (int lane = 0; lane < SiegeMap.Lanes; lane++) walking[run.SpawnEnemy(kind, false, SiegeMap.Gate(lane))] = lane;
                SetSiege("Stage", SiegeStage.Wave); // the shrine can't be hurt between waves
                bool shoots = kind == SiegeEnemyKind.Marksman || kind == SiegeEnemyKind.BossHerald || kind == SiegeEnemyKind.BossWeaver;
                float near = shoots ? 13f : kind == SiegeEnemyKind.BossTempest ? 8f : 5f; // the Tempest calls lightning down on it from a few steps away
                while (walking.Count > 0)
                {
                    foreach (SiegeEnemy e in new List<SiegeEnemy>(walking.Keys))
                    {
                        Assert.IsNotNull(e, kind + " vanished");
                        Vector3 at = e.transform.position;
                        int lane = walking[e];
                        Assert.IsTrue(SiegeMap.Inside(at, e.Radius - 0.05f), $"{kind} left the floor at {at}");
                        Assert.IsFalse(SiegeMap.ShopRoom.Contains(new Vector2(at.x, at.z)), $"{kind} went shopping at {at}");
                        if (at.magnitude > SiegeMap.PlazaRadius + 1f)
                            Assert.Less(Vector3.Angle(at, SiegeMap.Path(lane)[1]), 30f, $"{kind} strayed from {SiegeMap.LaneName(lane)} to {at}");
                        float limit = LaneLength(lane) / SiegeTuning.SpeedOf(kind) * slack;
                        Assert.Less(Time.time - began, limit, $"{kind} in {SiegeMap.LaneName(lane)} got no further than {at}");
                        if (at.magnitude > near) continue;
                        slowest = Mathf.Max(slowest, Time.time - began);
                        walking.Remove(e);
                    }
                    yield return null;
                }
                for (Func<bool> on = Within(15f, 6f); run.Shrine.Normalized >= 1f && on();) yield return null;
                Assert.Less(run.Shrine.Normalized, 1f, kind + " did nothing to the shrine");
                Debug.Log($"[report] {kind}: gate to shrine in {slowest:0.0} s");
                SetSiege("Stage", SiegeStage.Warmup); // or the wave would be won, and the player brought back
                foreach (SiegeEnemy e in SiegeEnemy.All.ToArray())
                    if (e != null && !e.Health.IsDead) e.Health.TakeDamage(100000f, null, true);
                yield return null;
            }
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator EveryKind_WalksItsLane_FromEveryGate()
        {
            yield return March(new[] { SiegeEnemyKind.Swarmer, SiegeEnemyKind.Marksman, SiegeEnemyKind.Brute }, 1.3f);
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator EveryBoss_WalksItsLane_FromEveryGate([Values(SiegeEnemyKind.BossBreaker, SiegeEnemyKind.BossHerald, SiegeEnemyKind.BossTyrant, SiegeEnemyKind.BossColossus, SiegeEnemyKind.BossWeaver, SiegeEnemyKind.BossTempest, SiegeEnemyKind.BossMatriarch)] SiegeEnemyKind boss)
        {
            yield return March(new[] { boss }, 2f); // it may stop to attack on the way
        }

        sealed class Follower : SiegeBrain
        {
            public override void Tick() => Me.WalkTo(NetPlayer.Local.transform.position, 2f);
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator FromDeepInOneLane_APlayerDeepInAnotherIsFound()
        {
            yield return StartRun();
            Time.timeScale = 6f;
            for (int lane = 0; lane < SiegeMap.Lanes; lane++)
            {
                Put(me, SiegeMap.Gate(lane));
                var hunting = new List<SiegeEnemy>();
                for (int other = 0; other < SiegeMap.Lanes; other++)
                {
                    if (other == lane) continue;
                    SiegeEnemy e = run.SpawnEnemy(SiegeEnemyKind.Brute, false, SiegeMap.Gate(other));
                    var brain = new Follower();
                    typeof(SiegeEnemy).GetProperty("Brain", Any).SetValue(e, brain);
                    brain.Attach(e);
                    hunting.Add(e);
                }
                float limit = LaneLength(0) * 2f / SiegeTuning.SpeedOf(SiegeEnemyKind.Brute) * 1.25f;
                for (Func<bool> on = Within(limit, 40f); on() && hunting.Exists(e => Vector3.Distance(e.transform.position, me.transform.position) > 4f);) yield return null;
                foreach (SiegeEnemy e in hunting)
                {
                    Assert.Less(Vector3.Distance(e.transform.position, me.transform.position), 4f, $"got stuck at {e.transform.position} on the way to {SiegeMap.LaneName(lane)}");
                    e.Health.TakeDamage(100000f, null, true);
                }
                yield return null;
            }
        }

        // The shop is no refuge: a hero at the counter can be got at, and what followed them in finds its way out again.
        [UnityTest, Timeout(180000)]
        public IEnumerator APlayerInTheShop_IsFound_ByEveryKind()
        {
            yield return StartRun();
            Time.timeScale = 6f;
            var corner = new Vector3(SiegeMap.ShopRoom.xMin + 0.6f, 0f, SiegeMap.ShopRoom.yMax - 0.6f);
            foreach (SiegeEnemyKind kind in Enum.GetValues(typeof(SiegeEnemyKind)))
            {
                if (SiegeEventEnemies.Is(kind)) continue; // they never set foot on the map
                Put(me, corner);
                SiegeEnemy e = run.SpawnEnemy(kind, false, SiegeMap.Path(1)[1]);
                var brain = new Follower();
                typeof(SiegeEnemy).GetProperty("Brain", Any).SetValue(e, brain);
                brain.Attach(e);
                float speed = SiegeTuning.SpeedOf(kind);
                for (Func<bool> on = Within(45f / speed * 1.3f, 40f); on() && Vector3.Distance(e.transform.position, me.transform.position) > 3f;) yield return null;
                Assert.Less(Vector3.Distance(e.transform.position, me.transform.position), 3f, $"{kind} got stuck at {e.transform.position} on the way in");
                Put(me, new Vector3(3f, 0f, -5f));
                for (Func<bool> on = Within(35f / speed * 1.3f, 40f); on() && Vector3.Distance(e.transform.position, me.transform.position) > 3f;) yield return null;
                Assert.Less(Vector3.Distance(e.transform.position, me.transform.position), 3f, $"{kind} got stuck at {e.transform.position} on the way out");
                e.Health.TakeDamage(100000f, null, true);
                yield return null;
            }

            // Left to itself, a marksman with a wall between them comes round to where it can shoot.
            Put(me, corner);
            SiegeEnemy marksman = run.SpawnEnemy(SiegeEnemyKind.Marksman, false, new Vector3(-15.8f, 0f, -1.5f));
            Assert.IsFalse(SiegeMap.Open(marksman.transform.position, me.transform.position));
            for (Func<bool> on = Within(8f, 20f); on() && !SiegeMap.Open(marksman.transform.position, me.transform.position);) yield return null;
            Assert.IsTrue(SiegeMap.Open(marksman.transform.position, me.transform.position), "still behind the wall at " + marksman.transform.position);
        }

        // Places right up against the edge of the floor, and the way out of it there.
        const int EdgesPerLane = 7, EdgesByShop = 7;

        static IEnumerable<(Vector3 at, Vector3 away)> Edges(float radius)
        {
            Rect room = SiegeMap.ShopRoom, door = SiegeMap.ShopDoor;
            foreach (Vector3 p in new[]
                     {
                         new Vector3(room.xMin - 4f, 0f, 1f), new Vector3(room.xMin - 4f, 0f, room.yMax + 4f), // a side wall, a corner
                         new Vector3(SiegeMap.Shop.x, 0f, room.yMax + 4f),                                     // over the counter
                         new Vector3(room.xMax + 0.3f, 0f, room.yMax - 0.3f),                                  // inside, beside the door
                         new Vector3(SiegeMap.Shop.x, 0f, room.yMin - 4f),                                     // the wall towards the camera
                         new Vector3(room.xMax + 0.8f, 0f, door.yMax + 0.5f),                                  // in the doorway
                         new Vector3(-17.3f, 0f, door.yMax + 2f),                                              // outside, beside the door
                     })
            {
                Vector3 at = SiegeMap.Keep(p, radius);
                yield return (at, (p - at).normalized);
            }
            for (int lane = 0; lane < SiegeMap.Lanes; lane++)
            {
                IReadOnlyList<Vector3> path = SiegeMap.Path(lane);
                Vector3 along = -SiegeMap.GateFacing(lane), side = Vector3.Cross(Vector3.up, along);
                foreach (Vector3 p in new[]
                         {
                             path[1] + side * 9f, path[1] - side * 9f,                       // both sides of the bend
                             Vector3.Lerp(path[1], path[2], 0.6f) + side * 9f, path[2] - side * 9f, // halfway, and a corner of the gate
                             path[2] + along * 9f,                                           // the gate itself
                             Quaternion.Euler(0f, 17.5f, 0f) * path[1].normalized * 24f,     // where the lane meets the plaza
                             Quaternion.Euler(0f, 60f, 0f) * path[1].normalized * 24f,       // between two lanes
                         })
                {
                    Vector3 at = SiegeMap.Keep(p, radius);
                    yield return (at, (p - at).normalized);
                }
            }
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator Shoves_NeverPushAnythingOffTheFloor()
        {
            yield return StartRun();
            Time.timeScale = 3f;
            foreach ((Vector3 at, Vector3 away) in Edges(0.6f))
            {
                Put(me, at);
                var shoved = new List<SiegeEnemy>
                {
                    run.SpawnEnemy(SiegeEnemyKind.Swarmer, false, at), run.SpawnEnemy(SiegeEnemyKind.Brute, false, at),
                };
                yield return null;
                foreach (float turn in new[] { 0f, 60f, -60f })
                {
                    Vector3 way = Quaternion.Euler(0f, turn, 0f) * away;
                    Knockback.Force(me.gameObject, way, 14f, 0.4f);
                    foreach (SiegeEnemy e in shoved) Knockback.Force(e.gameObject, way, 14f, 0.4f);
                    for (float until = Time.time + 0.6f; Time.time < until;)
                    {
                        yield return null;
                        Assert.IsTrue(SiegeMap.Inside(me.transform.position, 0.1f), $"the player was shoved from {at} to {me.transform.position}");
                    }
                    foreach (SiegeEnemy e in shoved) Assert.IsTrue(SiegeMap.Inside(e.transform.position, 0.1f), $"{e.Kind} was shoved from {at} to {e.transform.position}");
                }
                foreach (SiegeEnemy e in shoved) e.Health.TakeDamage(100000f, null, true);
            }
        }

        // A shove presses a body closer to scenery than it would walk. It has to find its way out again: one that can't leaves
        // the wave without an end.
        [UnityTest, Timeout(240000)]
        public IEnumerator ShovedAgainstScenery_EveryKindWalksOn()
        {
            yield return StartRun();
            yield return KillMe();
            Time.timeScale = 6f;
            SetSiege("Stage", SiegeStage.Wave);
            var solid = new List<(Vector3 from, Vector3 at)>();
            foreach ((Vector3 at, Vector3 away) in Edges(1.1f)) solid.Add((at, at + away));
            var round = new List<Vector3> { SiegeMap.Shrine };
            foreach (CapsuleCollider c in Object.FindObjectsByType<CapsuleCollider>())
                if (c.name == "Cover") round.Add(c.transform.position);
            Assert.AreEqual(7, round.Count);
            var stuck = new List<string>();
            int shoved = 0;
            foreach ((SiegeEnemyKind kind, bool elite) in new[] { (SiegeEnemyKind.Swarmer, false), (SiegeEnemyKind.Marksman, false), (SiegeEnemyKind.Brute, false), (SiegeEnemyKind.Brute, true) })
                for (int turn = 0; turn < 360; turn += 45)
                {
                    var enemies = new Dictionary<SiegeEnemy, Vector3>();
                    foreach (Vector3 at in round)
                    {
                        Vector3 from = at + Quaternion.Euler(0f, turn, 0f) * Vector3.back * 4f;
                        if (SiegeMap.Open(from, at)) Shove(from, at);
                    }
                    // Walls: straight at them and at a slant, along them into whatever corner comes.
                    if (turn % 90 == 0 && turn != 180)
                        foreach ((Vector3 from, Vector3 at) in solid) Shove(from, from + Quaternion.Euler(0f, turn == 0 ? 0f : turn == 90 ? 60f : -60f, 0f) * (at - from));
                    void Shove(Vector3 from, Vector3 at)
                    {
                        SiegeEnemy e = run.SpawnEnemy(kind, elite, from);
                        Knockback.Force(e.gameObject, at - from, 14f, 0.4f);
                        enemies[e] = at;
                    }
                    for (float until = Time.time + 0.6f; Time.time < until;) yield return null;
                    shoved += enemies.Count;
                    var stopped = new Dictionary<SiegeEnemy, Vector3>();
                    foreach (SiegeEnemy e in enemies.Keys) stopped[e] = e.transform.position;
                    for (Func<bool> on = Within(5f, 5f); stopped.Count > 0 && on();)
                    {
                        run.Shrine.Set(run.Shrine.Max);
                        foreach (SiegeEnemy e in new List<SiegeEnemy>(stopped.Keys))
                            if (e.Attacking || Vector3.Distance(e.transform.position, stopped[e]) > 1f) stopped.Remove(e);
                        yield return null;
                    }
                    foreach (SiegeEnemy e in stopped.Keys) stuck.Add($"{(elite ? "elite " : "")}{kind} at {e.transform.position}, {Vector3.Distance(e.transform.position, enemies[e]):0.00} m from the middle of what it hit");
                    foreach (SiegeEnemy e in enemies.Keys) e.Health.TakeDamage(100000f, null, true);
                    yield return null;
                }
            Assert.Greater(shoved, 100);
            Assert.IsEmpty(stuck, $"{stuck.Count} of {shoved} stay where they are:\n{string.Join("\n", stuck)}");
        }

        // The gaps between the drums and the plaza's wall are narrower than a brute likes: pressed in there, it finds no way that is
        // clear for its whole step ahead.
        [UnityTest, Timeout(180000)]
        public IEnumerator BetweenADrumAndTheWall_ABruteFindsItsWayOut([Values] bool elite)
        {
            yield return StartRun();
            yield return KillMe();
            SetSiege("Stage", SiegeStage.Wave);
            Time.captureDeltaTime = 0.02f;
            List<Vector3> drums = Object.FindObjectsByType<CapsuleCollider>().Where(c => c.name == "Cover").Select(c => c.transform.position).ToList();
            Assert.AreEqual(6, drums.Count);
            var stuck = new List<string>();
            for (int turn = -12; turn <= 12; turn += 4)
                foreach (float off in new[] { 0f, 0.15f, 0.3f })
                {
                    var from = new Dictionary<SiegeEnemy, Vector3>();
                    foreach (Vector3 drum in drums)
                    {
                        SiegeEnemy e = run.SpawnEnemy(SiegeEnemyKind.Brute, elite, drum);
                        Vector3 outward = Quaternion.Euler(0f, turn, 0f) * drum.normalized;
                        e.transform.position = from[e] = SiegeMap.Keep(outward * (SiegeMap.PlazaRadius - e.Radius - off), e.Radius);
                    }
                    var left = new List<SiegeEnemy>(from.Keys);
                    for (Func<bool> on = Within(5f, 20f); left.Count > 0 && on();)
                    {
                        run.Shrine.Set(run.Shrine.Max);
                        left.RemoveAll(e => Vector3.Distance(e.transform.position, from[e]) > 2f);
                        yield return null;
                    }
                    foreach (SiegeEnemy e in left) stuck.Add($"from {from[e]} only to {e.transform.position}");
                    foreach (SiegeEnemy e in from.Keys) e.Health.TakeDamage(100000f, null, true);
                    yield return null;
                }
            Assert.IsEmpty(stuck, $"{stuck.Count} stay there:\n{string.Join("\n", stuck)}");
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator OrbsDroppedBesideScenery_CanBePickedUp()
        {
            yield return StartRun();
            Put(me, new Vector3(0f, 0f, -6f));
            int seen = 0;
            foreach (CapsuleCollider c in Object.FindObjectsByType<CapsuleCollider>())
            {
                if (c.name != "Cover") continue;
                for (int turn = 0; turn < 360; turn += 45)
                {
                    Vector3 at = c.transform.position + Quaternion.Euler(0f, turn, 0f) * Vector3.forward * 1.65f;
                    if (!SiegeMap.Inside(at, 0.8f)) continue;
                    run.SpawnEnemy(SiegeEnemyKind.Brute, true, at).Health.TakeDamage(100000f, null, true);
                    foreach (HealingOrb orb in HealingOrb.All)
                    {
                        // As near as a player's body can come to it.
                        Vector3 off = orb.BasePosition - c.transform.position;
                        off.y = 0f;
                        Assert.Greater(off.magnitude, c.radius + 0.5f - 0.6f, $"an orb lies in the drum at {c.transform.position}");
                        Assert.IsTrue(SiegeMap.Inside(orb.BasePosition, 0.4f), $"an orb lies off the floor at {orb.BasePosition}");
                        seen++;
                    }
                    HealingOrb.ClearAll();
                    yield return null;
                }
            }
            Assert.Greater(seen, 60);
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator AMarksmanWithSceneryInTheWay_WalksUntilItHasAShot()
        {
            yield return StartRun();
            Time.timeScale = 3f;
            CapsuleCollider drum = Array.Find(Object.FindObjectsByType<CapsuleCollider>(), c => c.name == "Cover");
            foreach ((Vector3 at, float radius) in new[] { (SiegeMap.Shrine, SiegeShrine.Radius), (drum.transform.position, drum.radius) })
            {
                // Along the wall for the drum, so both have floor to stand on.
                Vector3 way = at == SiegeMap.Shrine ? Vector3.forward : Vector3.Cross(Vector3.up, at.normalized);
                Put(me, at - way * 3f);
                SiegeEnemy e = run.SpawnEnemy(SiegeEnemyKind.Marksman, false, at + way * 5f);
                Assert.IsTrue(SiegeMap.Inside(at - way * 3f, 0.5f) && SiegeMap.Open(at - way * 3f, at + way * 5f));
                int shots = 0;
                bool was = false;
                for (Func<bool> on = Within(20f, 30f); shots < 2 && on();)
                {
                    yield return null;
                    if (e.Attacking && !was)
                    {
                        Vector3 from = e.transform.position, line = me.transform.position - from;
                        line.y = 0f;
                        float along = Mathf.Clamp(Vector3.Dot(at - from, line.normalized), 0f, line.magnitude);
                        Assert.Greater(Vector3.Distance(from + line.normalized * along, at), radius + 0.2f, $"it shoots into what stands at {at} from {from}");
                        shots++;
                    }
                    was = e.Attacking;
                }
                Assert.AreEqual(2, shots, $"no shot past what stands at {at}, from {e.transform.position}");
                e.Health.TakeDamage(100000f, null, true);
                yield return null;
            }
        }

        // Four walls round a spot, near enough that whatever stands there can hardly turn.
        static GameObject Cage(Vector3 at, float room)
        {
            var cage = new GameObject("Cage");
            for (int i = 0; i < 4; i++)
            {
                Vector3 side = Quaternion.Euler(0f, i * 90f, 0f) * Vector3.forward;
                var wall = new GameObject("Wall").AddComponent<BoxCollider>();
                wall.transform.SetParent(cage.transform);
                wall.transform.SetPositionAndRotation(at + side * (room + 0.1f) + Vector3.up, Quaternion.LookRotation(side));
                wall.size = new Vector3(room * 2f + 0.4f, 4f, 0.2f);
            }
            Physics.SyncTransforms();
            return cage;
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator AnEnemyThatCannotGetOut_IsPutBackOnItsWay()
        {
            yield return StartRun();
            yield return KillMe();
            Time.timeScale = 4f;
            SetSiege("Stage", SiegeStage.Wave);
            var caged = new Dictionary<SiegeEnemy, Vector3>();
            var cages = new List<GameObject>();
            int lane = 0;
            foreach (SiegeEnemyKind kind in new[] { SiegeEnemyKind.Swarmer, SiegeEnemyKind.Marksman, SiegeEnemyKind.Brute, SiegeEnemyKind.BossBreaker })
            {
                Vector3 at = SiegeMap.Path(lane++ % SiegeMap.Lanes)[1] * (kind == SiegeEnemyKind.BossBreaker ? 0.7f : 1f);
                SiegeEnemy e = run.SpawnEnemy(kind, false, at);
                cages.Add(Cage(at, e.Radius + 0.15f));
                caged[e] = at;
            }
            float began = Time.time;
            for (Func<bool> on = Within(9f, 20f); on();)
            {
                run.Shrine.Set(run.Shrine.Max);
                foreach (SiegeEnemy e in caged.Keys) Assert.Less(Vector3.Distance(e.transform.position, caged[e]), 1f, $"{e.Kind} got out after {Time.time - began:0.0} s");
                yield return null;
            }
            for (Func<bool> on = Within(4f, 20f); on();) yield return null;
            foreach (SiegeEnemy e in caged.Keys)
            {
                float moved = Vector3.Distance(e.transform.position, caged[e]);
                if (e.IsBoss) Assert.Less(moved, 1f, "a boss was moved");
                else Assert.Greater(moved, 1.4f, e.Kind + " is still in there");
                Assert.IsTrue(SiegeMap.Inside(e.transform.position, e.Radius - 0.05f), $"{e.Kind} was put at {e.transform.position}");
            }
            var left = new List<SiegeEnemy>(caged.Keys);
            left.RemoveAll(e => e.IsBoss);
            for (Func<bool> on = Within(40f, 40f); left.Count > 0 && on();)
            {
                run.Shrine.Set(run.Shrine.Max);
                left.RemoveAll(e => e.Attacking);
                yield return null;
            }
            Assert.IsEmpty(left.ConvertAll(e => $"{e.Kind} at {e.transform.position}"), "didn't go on to the shrine");
            foreach (GameObject cage in cages) Object.Destroy(cage);
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator AnEnemyThatStandsStillOnPurpose_IsLeftAlone()
        {
            yield return StartRun();
            Time.timeScale = 4f;
            SetSiege("Stage", SiegeStage.Wave);
            Put(me, new Vector3(0f, 0f, -9f));
            // One shoots at the player, one is stunned, one is rooted, and a crowd has more bodies than fit round the shrine.
            var from = new Vector3(6f, 0f, -14f);
            SiegeEnemy marksman = run.SpawnEnemy(SiegeEnemyKind.Marksman, false, from);
            SiegeEnemy stunned = run.SpawnEnemy(SiegeEnemyKind.Brute, false, SiegeMap.Path(0)[1]);
            SiegeEnemy rooted = run.SpawnEnemy(SiegeEnemyKind.Swarmer, false, SiegeMap.Path(1)[1]);
            var all = new List<SiegeEnemy> { marksman, stunned, rooted };
            for (int i = 0; i < 26; i++) all.Add(run.SpawnEnemy(SiegeEnemyKind.Swarmer, false, Quaternion.Euler(0f, i * 13.8f, 0f) * Vector3.forward * 5.5f));
            var was = new Dictionary<SiegeEnemy, Vector3>();
            foreach (SiegeEnemy e in all) was[e] = e.transform.position;
            Vector3 stunnedAt = stunned.transform.position, rootedAt = rooted.transform.position;
            for (Func<bool> on = Within(25f, 40f); on();)
            {
                run.Shrine.Set(run.Shrine.Max);
                Stunned.Apply(stunned.gameObject, 1f);
                Rooted.Apply(rooted.gameObject, 1f);
                yield return null;
                foreach (SiegeEnemy e in all)
                {
                    Assert.Less(Vector3.Distance(e.transform.position, was[e]), 1.2f, $"{e.Kind} {all.IndexOf(e)} jumped from {was[e]} to {e.transform.position}");
                    was[e] = e.transform.position;
                }
            }
            Assert.Less(Vector3.Distance(stunned.transform.position, stunnedAt), 0.5f);
            Assert.Less(Vector3.Distance(rooted.transform.position, rootedAt), 0.5f);
        }

        // The player stands with their back to one wall after another while each boss does what it does.
        [UnityTest, Timeout(180000)]
        public IEnumerator Bosses_NeverChargeOffTheFloor([Values(SiegeEnemyKind.BossBreaker, SiegeEnemyKind.BossHerald, SiegeEnemyKind.BossTyrant, SiegeEnemyKind.BossColossus, SiegeEnemyKind.BossWeaver, SiegeEnemyKind.BossTempest, SiegeEnemyKind.BossMatriarch)] SiegeEnemyKind kind)
        {
            yield return StartRun();
            Time.timeScale = 6f;
            SiegeEnemy boss = run.SpawnEnemy(kind, false, SiegeMap.Gate(0));
            var seen = new HashSet<string>();
            foreach ((Vector3 at, Vector3 away) in Edges(0.6f))
            {
                Put(me, at);
                boss.transform.position = SiegeMap.Keep(at - away * 7f, boss.Radius);
                for (Func<bool> on = Within(7f, 3f); on();)
                {
                    run.Shrine.Set(run.Shrine.Max);
                    Assert.IsTrue(SiegeMap.Inside(boss.transform.position, boss.Radius - 0.05f), $"it left the floor at {boss.transform.position}");
                    foreach (SiegeHazard h in Object.FindObjectsByType<SiegeHazard>()) seen.Add(h.Spec.Shape.ToString());
                    yield return null;
                }
            }
            Assert.Greater(seen.Count, 1, "it hardly fought: " + string.Join(", ", seen));
        }

        // --- Players ---------------------------------------------------------------------------------------------------------

        [UnityTest, Timeout(180000)]
        public IEnumerator WalkingAtTheWalls_ThePlayerStaysInside()
        {
            yield return StartRun("Torvald");
            me.GetComponent<PlayerMovement>().enabled = false; // stepped by hand
            var body = me.GetComponent<CharacterController>();
            foreach ((Vector3 at, Vector3 away) in Edges(1.5f))
                for (int turn = -80; turn <= 80; turn += 40)
                {
                    Put(me, at);
                    Vector3 way = Quaternion.Euler(0f, turn, 0f) * away;
                    float falling = 0f, near = body.radius * 0.7f - 0.1f; // round a doorpost it comes closer to the lines of both walls
                    for (int tick = 0; tick < 150; tick++)
                    {
                        MovementSim.Step(body, ref falling, new Vector2(way.x, way.z), MovementSim.Gather(me.gameObject, 5f, -20f));
                        Vector3 now = me.transform.position;
                        Assert.IsTrue(SiegeMap.Inside(now, near), $"from {at} through the wall to {now}");
                        Assert.Less(Mathf.Abs(now.y), 0.3f, $"no floor at {now}");
                    }
                }
        }

        // Walked for real, against the scene's own walls, from the far side of the shrine.
        [UnityTest]
        public IEnumerator TheWalkToTheCounter_EndsInBuyingRange()
        {
            yield return StartRun("Torvald");
            me.GetComponent<PlayerMovement>().enabled = false;
            var body = me.GetComponent<CharacterController>();
            Put(me, new Vector3(0f, 0f, -SiegeMap.SpawnRing));
            float falling = 0f, seconds = 0f;
            while (!run.Shop.InReach(me.transform.position) && seconds < 20f)
            {
                Vector3 way = SiegeMap.Next(me.transform.position, SiegeMap.Shop) - me.transform.position;
                MovementSim.Step(body, ref falling, new Vector2(way.x, way.z).normalized, MovementSim.Gather(me.gameObject, 5f, -20f));
                seconds += MovementSim.Dt;
            }
            Assert.Less(seconds, 6f, "got no further than " + me.transform.position);
            Debug.Log($"[report] shrine to counter in {seconds:0.0} s at 5 m/s");
        }

        // Whatever slips through all the same is put back by the movement step.
        [UnityTest]
        public IEnumerator OutsideTheMap_OneStepBringsThePlayerBack()
        {
            yield return StartRun();
            me.GetComponent<PlayerMovement>().enabled = false;
            var body = me.GetComponent<CharacterController>();
            foreach ((Vector3 at, Vector3 away) in Edges(0.6f))
            {
                Vector3 outside = at + away * 6f;
                Put(me, outside);
                float falling = 0f;
                MovementSim.Step(body, ref falling, Vector2.zero, MovementSim.Gather(me.gameObject, 5f, -20f));
                Assert.IsTrue(SiegeMap.Inside(me.transform.position, 0.2f), $"left at {me.transform.position}");
                Assert.Less(Vector3.Distance(me.transform.position, outside), 7f, "not the nearest way back");
            }
            yield return null;
        }

        // A flight moves by the length of each frame, so a long one (a stall, a slow machine) carries the hero past the landing it
        // picked, here out over the drop. It must still come down on the floor, and in that very frame: the slam strikes from
        // where it lands, and once a run is over nothing moves any more, so no later step would put the hero back.
        [UnityTest, Timeout(120000)]
        public IEnumerator ALeapThroughLongFrames_ComesDownOnTheFloor([Values("Caelith", "Morcant")] string champion)
        {
            yield return StartRun(champion);
            me.GetComponent<SiegeHero>().GrantRanks(); // everything learned
            var aim = me.GetComponent<MouseAim>();
            foreach (Ability ability in me.GetComponents<Ability>())
            {
                if (ability.MovementRange <= 0f || ability.GetType().Name == "Wingstrike") continue; // that one is a dash
                int tooFar = 0;
                foreach ((Vector3 at, Vector3 away) in Edges(0.7f))
                    foreach (float facing in new[] { 1f, -1f })
                    {
                        Time.captureDeltaTime = MovementSim.Dt;
                        Put(me, at);
                        typeof(MouseAim).GetProperty("AimDirection").SetValue(aim, away * facing);
                        typeof(MouseAim).GetProperty("AimPoint").SetValue(aim, at + away * (facing * ability.MovementRange));
                        ability.ReplayActivate();
                        Vector3 before = me.transform.position, step = Vector3.zero;
                        bool flew = false;
                        for (float until = Time.time + 5f; Time.time < until;)
                        {
                            Time.captureDeltaTime = 0.3f;
                            yield return null;
                            if (ability.CarriesCharacter)
                            {
                                flew = true;
                                step = me.transform.position - before;
                                before = me.transform.position;
                            }
                            else if (flew) break;
                        }
                        Assert.IsTrue(flew, ability.GetType().Name + " never took off");
                        if (!SiegeMap.Inside(before + step)) tooFar++; // every frame is as long, so this is where it would have ended
                        Assert.IsTrue(SiegeMap.Inside(me.transform.position), $"{ability.GetType().Name} from {at} came down at {me.transform.position}");
                    }
                Assert.Greater(tooFar, 0, ability.GetType().Name + " never went too far, so this shows nothing");
            }
        }

        // Every ability that moves its champion, used right at the edge, out over it and back from it.
        [UnityTest, Timeout(300000)]
        public IEnumerator LeapingAtTheWalls_ThePlayerStaysInside([Values("Vael", "Caelith", "Rook", "Neth", "Morcant",
            "Sahar", "Haldren", "Vesper", "Torvald")] string champion)
        {
            yield return StartRun(champion);
            me.GetComponent<SiegeHero>().GrantRanks(); // everything learned, at the longest reach ranks give it
            var aim = me.GetComponent<MouseAim>();
            var body = me.GetComponent<CharacterController>();
            Time.timeScale = 5f;
            int used = 0, caught = 0;
            float furthest = 0f;
            foreach (Ability ability in me.GetComponents<Ability>())
            {
                if (ability.MovementRange <= 0f) continue;
                int n = 0;
                foreach ((Vector3 at, Vector3 away) in Edges(0.7f))
                {
                    if (n++ >= EdgesByShop + EdgesPerLane) break; // one lane has every kind of edge
                    foreach (bool ex in new[] { false, true })
                        foreach (float facing in new[] { 1f, -1f })
                        {
                            Put(me, at);
                            typeof(MouseAim).GetProperty("AimDirection").SetValue(aim, away * facing);
                            typeof(MouseAim).GetProperty("AimPoint").SetValue(aim, at + away * (facing * ability.MovementRange));
                            me.transform.rotation = Quaternion.LookRotation(away * facing);
                            ability.ReplayActivate(ex);
                            used++;
                            bool outside = false;
                            for (float until = Time.time + 1.6f; Time.time < until;)
                            {
                                yield return null;
                                furthest = Mathf.Max(furthest, Vector3.Distance(me.transform.position, at));
                                if (!ability.CarriesCharacter && !SiegeMap.Inside(me.transform.position)) outside = true;
                            }
                            ability.ReplayCancel();
                            if (outside) caught++;
                            // Whatever has only just landed may still be pressed into a wall. A movement step pushes it out, and
                            // a single frame can be too short to have one.
                            for (float until = Time.time + 2f * MovementSim.Dt; Time.time < until;) yield return null;
                            Assert.IsTrue(SiegeMap.Inside(me.transform.position, body.radius - 0.2f),
                                $"{ability.GetType().Name}{(ex ? " EX" : "")} from {at} ended at {me.transform.position}");
                        }
                }
            }
            Assert.Greater(used, 0, champion + " has nothing to leap with");
            Assert.Greater(furthest, 2f, "it never moved");
            Debug.Log($"[report] {champion}: {used} leaps, furthest {furthest:0.0} m, caught outside {caught} times");
        }
    }
}
