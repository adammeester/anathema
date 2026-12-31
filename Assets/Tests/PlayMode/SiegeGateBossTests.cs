using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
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
    // What the gate warden and the Gatemaster choose, how their marked ground is laid out, and their bodies: no session needed.
    public class SiegeGateBossRuleTests
    {
        const float SlowestChampion = 4.8f, Reaction = 0.3f;

        static readonly SiegeEnemyKind[] Everyone =
        {
            SiegeEnemyKind.BossBreaker, SiegeEnemyKind.BossHerald, SiegeEnemyKind.BossTyrant, SiegeEnemyKind.GateWarden, SiegeEnemyKind.BossGatemaster,
        };

        static Bounds Standing(Renderer r) =>
            r.name == "Model" ? GeometryUtility.CalculateBounds(r.GetComponent<MeshFilter>().sharedMesh.vertices, r.transform.localToWorldMatrix) : r.bounds;

        [Test]
        public void Bodies_AreBossSized_NamedApart_AndHaveNoColliders()
        {
            var names = new HashSet<string>();
            var titles = new HashSet<string>();
            var widths = new Dictionary<SiegeEnemyKind, float>();
            foreach (SiegeEnemyKind kind in Everyone)
            {
                var root = new GameObject("Body");
                try
                {
                    float height = SiegeBosses.Build(kind, root.transform, out float radius, out string displayName);
                    Assert.That(height, Is.InRange(3f, 4f), kind.ToString());
                    Assert.That(radius, Is.InRange(0.6f, 1.4f), kind.ToString());
                    // Standing: the bounds of an animated model are those of everything it reaches in its clips.
                    Bounds all = Standing(root.GetComponentInChildren<Renderer>());
                    foreach (Renderer r in root.GetComponentsInChildren<Renderer>()) all.Encapsulate(Standing(r));
                    widths[kind] = all.size.x * all.size.y;
                    Assert.LessOrEqual(all.max.y, height + 0.5f, kind + " is taller than it says");
                    Assert.GreaterOrEqual(all.min.y, -0.2f, kind + " reaches through the floor");
                    foreach (Collider c in root.GetComponentsInChildren<Collider>()) Assert.IsFalse(c.enabled, "a body part would block shots");
                    Assert.IsTrue(names.Add(displayName));
                    Assert.IsTrue(titles.Add(SiegeBosses.Title(kind)));
                }
                finally { Object.DestroyImmediate(root); }
            }
            Assert.AreEqual(SiegeEnemyKind.BossGatemaster, widths.OrderByDescending(w => w.Value).First().Key, "the last boss should be the largest");
        }

        [Test]
        public void Both_HaveTheirOwnBrain()
        {
            Assert.IsInstanceOf<GateWardenBrain>(SiegeBosses.Brain(SiegeEnemyKind.GateWarden));
            Assert.IsInstanceOf<GatemasterBrain>(SiegeBosses.Brain(SiegeEnemyKind.BossGatemaster));
        }

        // Other machines know nothing but where it was created.
        [Test]
        public void Warden_BelongsToTheLaneItIsCreatedIn()
        {
            var specials = new HashSet<GateWardenBrain.Special>();
            for (int lane = 0; lane < SiegeMap.Lanes; lane++)
            {
                Vector3 gate = SiegeMap.Gate(lane), across = Vector3.Cross(Vector3.up, SiegeMap.GateFacing(lane));
                foreach (float off in new[] { -1.5f, 0f, 1.5f }) Assert.AreEqual(lane, SiegeGateBosses.LaneOf(gate + across * off));
                Assert.IsTrue(specials.Add(GateWardenBrain.SpecialOf(lane)), "two lanes share an attack");

                var root = new GameObject("Body");
                try
                {
                    root.transform.position = gate;
                    SiegeBosses.Build(SiegeEnemyKind.GateWarden, root.transform, out _, out _);
                    List<Color> colors = root.GetComponentsInChildren<Renderer>().Select(r => r.sharedMaterial.color).ToList();
                    for (int other = 0; other < SiegeMap.Lanes; other++)
                        Assert.AreEqual(other == lane, colors.Contains(SiegeMap.LaneColor(other)), $"lane {lane}, colour of lane {other}");
                }
                finally { Object.DestroyImmediate(root); }
            }
            Assert.AreEqual(GateWardenBrain.Special.Charge, GateWardenBrain.SpecialOf(0));
            Assert.AreEqual(GateWardenBrain.Special.Volley, GateWardenBrain.SpecialOf(1));
            Assert.AreEqual(GateWardenBrain.Special.Blasts, GateWardenBrain.SpecialOf(2));
        }

        [Test]
        public void Warden_FightsOnlyWhoeverIsInItsWay()
        {
            Assert.AreEqual(GateWardenBrain.Move.Blow, GateWardenBrain.Choose(2f, 180f, true), "right behind it");
            Assert.AreEqual(GateWardenBrain.Move.Blow, GateWardenBrain.Choose(4f, 10f, true), "right in front of it");
            Assert.AreEqual(GateWardenBrain.Move.Walk, GateWardenBrain.Choose(4f, 90f, true), "a step to the side");
            Assert.AreEqual(GateWardenBrain.Move.Special, GateWardenBrain.Choose(9f, 10f, true), "further down its way");
            Assert.AreEqual(GateWardenBrain.Move.Walk, GateWardenBrain.Choose(9f, 10f, false));
            Assert.AreEqual(GateWardenBrain.Move.Walk, GateWardenBrain.Choose(9f, 120f, true), "shooting it from behind");
            Assert.AreEqual(GateWardenBrain.Move.Walk, GateWardenBrain.Choose(20f, 0f, true), "too far away");
        }

        [Test]
        public void Gatemaster_ChoosesByDistance()
        {
            Assert.AreEqual(GatemasterBrain.Move.Blows, GatemasterBrain.Choose(2f, false, false, false, false, false, false));
            Assert.AreEqual(GatemasterBrain.Move.Approach, GatemasterBrain.Choose(9f, false, false, false, false, false, false));
            Assert.AreEqual(GatemasterBrain.Move.Hook, GatemasterBrain.Choose(9f, false, false, false, false, true, true));
            Assert.AreEqual(GatemasterBrain.Move.Blasts, GatemasterBrain.Choose(9f, false, false, false, false, false, true));
            Assert.AreEqual(GatemasterBrain.Move.Rings, GatemasterBrain.Choose(4f, false, false, false, true, true, true));
            Assert.AreNotEqual(GatemasterBrain.Move.Rings, GatemasterBrain.Choose(12f, false, false, false, true, true, true));
            Assert.AreEqual(GatemasterBrain.Move.Call, GatemasterBrain.Choose(4f, false, false, true, true, true, true));
            Assert.AreEqual(GatemasterBrain.Move.Lanes, GatemasterBrain.Choose(4f, false, true, true, true, true, true));
            Assert.AreEqual(GatemasterBrain.Move.Channel, GatemasterBrain.Choose(4f, true, true, true, true, true, true));
        }

        // Wherever somebody stands as the marks appear, the slowest champion can walk to a spot none of them covers: first out of
        // the middles, then, from any spot that was safe from those, out of the sides. On the fastest tier too.
        [Test]
        public void Lanes_CanAlwaysBeWalkedOutOf()
        {
            float pace = SiegeDifficulty.FastBossTime, walk = (GatemasterBrain.LaneWarning * pace - Reaction) * SlowestChampion;
            List<HazardSpec> middles = AllLanes(GatemasterBrain.Middle), sides = AllLanes(GatemasterBrain.Sides);
            var floor = new List<Vector3>();
            for (float x = -50f; x <= 50f; x += 0.4f)
                for (float z = -50f; z <= 50f; z += 0.4f)
                {
                    var p = new Vector3(x, 0f, z);
                    if (SiegeMap.Inside(p, 0.5f) && p.magnitude > SiegeShrine.Radius + 0.5f) floor.Add(p);
                }
            List<Vector3> firstSafe = floor.Where(p => !middles.Exists(l => l.Contains(p))).ToList(), thenSafe = floor.Where(p => !sides.Exists(l => l.Contains(p))).ToList();
            Assert.Less(firstSafe.Count(p => p.magnitude < SiegeMap.PlazaRadius), floor.Count(p => p.magnitude < SiegeMap.PlazaRadius) * 0.75f, "nothing to get out of the way of");

            float Furthest(List<Vector3> from, List<Vector3> to)
            {
                float worst = 0f;
                foreach (Vector3 p in from)
                {
                    float least = float.MaxValue;
                    foreach (Vector3 q in to)
                        if ((q - p).sqrMagnitude < least && !PastTheShrine(p, q)) least = (q - p).sqrMagnitude;
                    worst = Mathf.Max(worst, Mathf.Sqrt(least));
                }
                return worst;
            }
            float out1 = Furthest(floor, firstSafe), out2 = Furthest(firstSafe, thenSafe);
            Debug.Log($"[report] lanes: at most {out1:0.0} m out of the middles, then {out2:0.0} m out of the sides, {walk:0.0} m can be walked on the fastest tier");
            Assert.LessOrEqual(out1, walk);
            Assert.LessOrEqual(out2, walk);
        }

        // The straight way leads through the shrine.
        static bool PastTheShrine(Vector3 from, Vector3 to)
        {
            Vector3 way = to - from;
            float along = Mathf.Clamp01(-Vector3.Dot(from, way) / Mathf.Max(way.sqrMagnitude, 0.0001f));
            return (from + way * along).magnitude < SiegeShrine.Radius + 0.4f;
        }

        static List<HazardSpec> AllLanes(Func<int, float, List<HazardSpec>> part) =>
            Enumerable.Range(0, SiegeMap.Lanes).SelectMany(lane => part(lane, GatemasterBrain.LaneWarning)).ToList();

        [Test]
        public void Lanes_RunFromTheRuins_AndNoPartOfOneStrikesTwice()
        {
            for (int lane = 0; lane < SiegeMap.Lanes; lane++)
            {
                List<HazardSpec> middle = GatemasterBrain.Middle(lane, 1f), sides = GatemasterBrain.Sides(lane, 1f);
                Assert.IsTrue(middle.Exists(l => l.Contains(SiegeMap.Gate(lane))), "doesn't reach the ruin");
                Assert.IsTrue(middle.Exists(l => l.Contains(SiegeMap.Shrine)), "doesn't reach the plaza");
                for (float x = -50f; x <= 50f; x += 0.5f)
                    for (float z = -50f; z <= 50f; z += 0.5f)
                    {
                        var p = new Vector3(x, 0f, z);
                        Assert.LessOrEqual(middle.Count(l => l.Contains(p)) + sides.Count(l => l.Contains(p, 0f)), 1, "struck twice at " + p);
                    }
            }
        }
    }

    // Both of them in a real solo run. What another machine is shown needs a client.
    public class SiegeGateBossTests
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
            Time.captureDeltaTime = 0f;
            SiegeProfile.Clear();
            SiegeProfile.Prefix = SiegeProfile.RealPrefix;
            if (manager != null) manager.Shutdown();
            yield return null;
            yield return null;
            if (game != null) Object.Destroy(game.gameObject);
            Scene last = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("After gate bosses " + Time.frameCount));
            yield return SceneManager.UnloadSceneAsync(last);
        }

        IEnumerator StartRun()
        {
            Call("StartSolo");
            Assert.AreEqual("Lobby", Phase, (string)Field("notice"));
            Call("SetMyCharacter", Array.FindIndex(CharacterSelectView.Roster, c => c.prefabPath.EndsWith("_Psyker")));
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
            Time.captureDeltaTime = 0.02f; // every frame is worth the same game time, however fast it is drawn
        }

        // One of them alone, in a wave that lasts for as long as it lives.
        SiegeEnemy Face(SiegeEnemyKind kind, int wave, Vector3 at)
        {
            SetSiege("Wave", wave);
            SiegeEnemy boss = run.SpawnEnemy(kind, false, at);
            SetSiege("Stage", SiegeStage.Wave);
            return boss;
        }

        static SiegeHazard[] Hazards => Object.FindObjectsByType<SiegeHazard>();
        static float Flat(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));

        // Until a game time or a real one, never for a number of frames.
        static Func<bool> Within(float gameSeconds, float realSeconds)
        {
            float gameEnd = Time.time + gameSeconds, realEnd = Time.realtimeSinceStartup + realSeconds;
            return () => Time.time < gameEnd && Time.realtimeSinceStartup < realEnd;
        }

        void Stand(Vector3 at)
        {
            at = SiegeMap.Keep(at, 0.5f);
            at.y = me.transform.position.y;
            MovementSim.Place(me.GetComponent<CharacterController>(), me.transform, at);
        }

        IEnumerator Fall()
        {
            for (Func<bool> on = Within(5f, 5f); !me.IsDead && on();)
            {
                me.Invulnerable = false;
                me.Strike(Hit.Direct(1000000f), run.gameObject, null, true);
                yield return null;
            }
            Assert.IsTrue(me.IsDead);
        }

        void StayDown() => ((Dictionary<ulong, float>)typeof(SiegeGame).GetField("returnsAt", Any).GetValue(run))[manager.LocalClientId] = Time.time + 100000f;

        static Vector3 WayOf(SiegeEnemy enemy)
        {
            Vector3 way = SiegeMap.Next(enemy.transform.position, SiegeMap.Shrine) - enemy.transform.position;
            way.y = 0f;
            return way.normalized;
        }

        public enum Company { Nobody, Beside, TurningEveryBlowAside }

        // It gets there from every gate, and somebody next to it costs it time but can't keep it: not even one who staggers it with
        // every blow it strikes.
        [UnityTest, Timeout(120000)]
        public IEnumerator Warden_GetsToTheShrine([Values(0, 1, 2)] int lane, [Values] Company company)
        {
            yield return StartRun();
            me.SetRunMaxHealth(100000f);
            SiegeEnemy warden = Face(SiegeEnemyKind.GateWarden, 6, SiegeMap.Gate(lane));
            float began = Time.time, hit = 0f;
            me.DamageTaken += (dealt, _) => hit += dealt;
            me.Invulnerable = company == Company.TurningEveryBlowAside;
            if (company == Company.Nobody) Stand(-SiegeMap.Path(lane)[1].normalized * 15f);
            for (Func<bool> on = Within(80f, 40f); run.Shrine.Normalized >= 1f && on();)
            {
                Assert.IsNotNull(warden);
                me.ResetHealth();
                if (company != Company.Nobody) Stand(warden.transform.position + Vector3.Cross(Vector3.up, WayOf(warden)) * 1.8f);
                yield return null;
            }
            float took = Time.time - began;
            Debug.Log($"[report] warden of lane {lane}, {company}: first blow on the shrine after {took:0.0} s, {hit:0} damage to the player");
            Assert.Less(run.Shrine.Normalized, 1f, "it never got to the shrine; now at " + warden.transform.position);
            Assert.That(took, company == Company.Nobody ? Is.InRange(17f, 26f) : Is.InRange(26f, 62f));
            if (company == Company.Beside) Assert.Greater(hit, 0f, "standing next to it costs nothing");
            Assert.GreaterOrEqual(Flat(warden.transform.position, SiegeMap.Shrine), SiegeShrine.Radius, "it walked into the shrine");
        }

        // Somebody who keeps ahead of it draws its charge, but never away from the shrine: neither past it nor back out.
        [UnityTest, Timeout(120000)]
        public IEnumerator Warden_CantBeDrawnPastTheShrine([Values(0, 1, 2)] int lane, [Values(-37f, 0f, 37f)] float aside)
        {
            yield return StartRun();
            me.SetRunMaxHealth(100000f);
            SiegeEnemy warden = Face(SiegeEnemyKind.GateWarden, 6, SiegeMap.Path(lane)[1]);
            float nearest = float.MaxValue, back = 0f, began = Time.time;
            for (Func<bool> on = Within(60f, 30f); run.Shrine.Normalized >= 1f && on();)
            {
                me.ResetHealth();
                float now = Flat(warden.transform.position, SiegeMap.Shrine);
                nearest = Mathf.Min(nearest, now);
                back = Mathf.Max(back, now - nearest);
                if (Hazards.Length == 0) Stand(warden.transform.position + Quaternion.Euler(0f, aside, 0f) * WayOf(warden) * 11f);
                yield return null;
            }
            Debug.Log($"[report] warden of lane {lane} with somebody {aside} degrees off its way: {back:0.0} m back at most, first blow on the shrine after {Time.time - began:0.0} s");
            Assert.Less(run.Shrine.Normalized, 1f, "it never got to the shrine; now at " + warden.transform.position);
            Assert.Less(back, 1f);
        }

        // Each lane's has its own attack for somebody further down its way, and it keeps going all the while.
        [UnityTest, Timeout(120000)]
        public IEnumerator Warden_UsesTheAttackOfItsLane([Values(0, 1, 2)] int lane)
        {
            yield return StartRun();
            me.SetRunMaxHealth(100000f);
            SiegeEnemy warden = Face(SiegeEnemyKind.GateWarden, 6, SiegeMap.Gate(lane));
            var seen = new HashSet<string>();
            int most = 0;
            for (Func<bool> on = Within(14f, 30f); on();)
            {
                me.ResetHealth();
                if (Hazards.Length == 0 && !warden.Recovering) Stand(warden.transform.position + WayOf(warden) * 8f);
                foreach (SiegeHazard h in Hazards.Where(h => !h.Spec.OfBasic)) seen.Add(h.Spec.Shape + (h.Spec.Tint == HazardSpec.Heavy ? " heavy" : ""));
                most = Mathf.Max(most, Hazards.Length);
                yield return null;
            }
            string report = $"lane {lane}: {string.Join(", ", seen)}, {most} at once";
            Debug.Log("[report] " + report);
            GateWardenBrain.Special special = GateWardenBrain.SpecialOf(lane);
            CollectionAssert.Contains(seen, special == GateWardenBrain.Special.Charge ? "Line heavy" : special == GateWardenBrain.Special.Volley ? "Line" : "Circle", report);
            if (special != GateWardenBrain.Special.Charge) Assert.GreaterOrEqual(most, 2, report);
            Assert.Less(Flat(warden.transform.position, SiegeMap.Shrine), Flat(SiegeMap.Gate(lane), SiegeMap.Shrine) - 10f, "it was held up");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Warden_LeftAlone_NeedsAboutAMinuteForTheShrine([Values(1, 6, 14)] int wave)
        {
            yield return StartRun();
            yield return Fall();
            StayDown();
            Face(SiegeEnemyKind.GateWarden, wave, SiegeMap.Path(0)[1].normalized * 8f);
            for (Func<bool> on = Within(20f, 20f); Hazards.Length == 0 && on();) yield return null;
            float began = Time.time, afterRespawn = -1f;
            for (Func<bool> on = Within(200f, 60f); !run.Finished && on();)
            {
                if (afterRespawn < 0f && Time.time - began >= SiegeTuning.RespawnSeconds) afterRespawn = run.Shrine.Normalized;
                yield return null;
            }
            float took = Time.time - began;
            Debug.Log($"[report] warden alone at the shrine on wave {wave}: {took:0.0} s, {afterRespawn:P0} left after {SiegeTuning.RespawnSeconds} s");
            Assert.IsTrue(run.Finished);
            Assert.That(took, wave == 14 ? Is.InRange(45f, 75f) : Is.InRange(60f, 85f));
        }

        // Fighting it at the shrine is worth something from any distance, and never keeps it off the shrine.
        [UnityTest, Timeout(120000)]
        public IEnumerator Warden_AtTheShrine_IsKeptBusyByWhoeverIsThere([Values(0, 1, 2)] int lane, [Values(2.5f, 9f)] float distance)
        {
            yield return StartRun();
            me.SetRunMaxHealth(100000f);
            Vector3 way = SiegeMap.Path(lane)[1].normalized;
            SiegeEnemy warden = Face(SiegeEnemyKind.GateWarden, 6, SiegeMap.Gate(lane));
            yield return null; // it has seen which gate it came out of
            warden.transform.position = way * 4f;
            for (Func<bool> on = Within(20f, 20f); run.Shrine.Normalized >= 1f && on();)
            {
                Stand(-way * 15f);
                yield return null;
            }
            float before = run.Shrine.Normalized, longest = 0f, struck = Time.time, last = before;
            for (Func<bool> on = Within(40f, 40f); on();)
            {
                me.ResetHealth();
                if (Hazards.Length == 0) Stand(warden.transform.position + Quaternion.Euler(0f, 30f, 0f) * way * distance);
                if (run.Shrine.Normalized < last) struck = Time.time;
                last = run.Shrine.Normalized;
                longest = Mathf.Max(longest, Time.time - struck);
                yield return null;
            }
            float lost = (before - run.Shrine.Normalized) / 40f, alone = 1f / 71.5f; // what it takes from the shrine a second on this wave
            Debug.Log($"[report] warden of lane {lane} at the shrine with somebody {distance} m away: {lost / alone:P0} of what it does alone, at most {longest:0.0} s between two blows");
            Assert.That(lost / alone, Is.InRange(0.35f, 0.75f));
            Assert.Less(longest, 16f, "it was kept off the shrine");
        }

        // A real wave at its fullest with a warden just arrived at the shrine: the worst moment for a lone player to fall.
        [UnityTest, Timeout(180000)]
        public IEnumerator Warden_WithTheRestOfAWave_LeavesTimeForARespawn([Values(1, 6, 14)] int wave)
        {
            yield return StartRun();
            SetSiege("Wave", wave);
            SetSiege("BreachMask", SiegeTuning.OpenGates(wave));
            SetSiege("Stage", SiegeStage.Warmup);
            SetSiege("StageEnds", 0f);
            me.SetRunMaxHealth(100000f);
            SiegeEnemy warden = null;
            float near = -1f, struck = -1f;
            float opened = Time.time;
            for (Func<bool> on = Within(90f, 60f); struck < 0f && on();)
            {
                me.ResetHealth();
                run.Shrine.Set(run.Shrine.Max);
                Stand(SiegeMap.Path(1)[1].normalized * 9f); // the wave's enemies come for the player; the warden's way is clear
                if (warden == null && Time.time - opened > 12f) warden = run.SpawnEnemy(SiegeEnemyKind.GateWarden, false, SiegeMap.Gate(0));
                if (near < 0f && warden != null && Flat(warden.transform.position, SiegeMap.Shrine) < 5f) near = Time.time;
                if (near > 0f && warden.Attacking && Hazards.Any(h => h.Spec.Tint == HazardSpec.Heavy && h.Spec.Contains(SiegeMap.Shrine, SiegeShrine.Radius))) struck = Time.time;
                yield return null;
            }
            Assert.Greater(struck, 0f, "it never got to strike the shrine; now at " + (warden != null ? warden.transform.position.ToString() : "nowhere"));
            int about = SiegeEnemy.All.Count;
            yield return Fall();
            for (Func<bool> on = Within(SiegeTuning.RespawnSeconds + 2f, 30f); me.IsDead && !run.Finished && on();) yield return null;
            Debug.Log($"[report] wave {wave}: first blow {struck - near:0.0} s after it came near; shrine at {run.Shrine.Normalized:P0} after a respawn with {about} to {SiegeEnemy.All.Count} enemies about");
            Assert.IsFalse(run.Finished, "one fall ended the run");
            Assert.IsFalse(me.IsDead);
            Assert.GreaterOrEqual(run.Shrine.Normalized, 0.15f);
        }

        // With nobody in its way it comes straight for the shrine, from every ruin.
        [UnityTest, Timeout(120000)]
        public IEnumerator Gatemaster_ComesInFromEveryGate([Values(0, 1, 2)] int lane)
        {
            yield return StartRun();
            yield return Fall();
            StayDown();
            SiegeEnemy boss = Face(SiegeEnemyKind.BossGatemaster, 15, SiegeMap.Gate(lane) + Vector3.Cross(Vector3.up, SiegeMap.GateFacing(lane)) * 1.5f);
            float began = Time.time;
            for (Func<bool> on = Within(40f, 30f); run.Shrine.Normalized >= 1f && on();) yield return null;
            Debug.Log($"[report] Gatemaster from gate {lane}: first blow on the shrine after {Time.time - began:0.0} s");
            Assert.Less(run.Shrine.Normalized, 1f, "it never got to the shrine; now at " + boss.transform.position);
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator Gatemaster_UsesItsAttacks_WithinTheDamageLimit([Values(15, 18)] int wave)
        {
            yield return StartRun();
            float growth = SiegeTuning.DamageGrowth(wave);
            me.SetRunMaxHealth(me.Max * (growth - 1f));
            SiegeEnemy boss = Face(SiegeEnemyKind.BossGatemaster, wave, SiegeMap.Path(0)[1].normalized * 12f);
            float worst = 0f, began = Time.time;
            int swarmers = 0;
            me.DamageTaken += (dealt, source) =>
            {
                if (boss != null && source == boss.gameObject) worst = Mathf.Max(worst, dealt);
            };
            // How often each was seen by the time it had lost half its health, and since.
            var seen = new[] { new HashSet<string>(), new HashSet<string>() };
            bool second = false;
            for (Func<bool> on = Within(110f, 90f); on();)
            {
                Assert.IsNotNull(boss);
                if (me.Current < me.Max * 0.5f && !me.IsDead) me.ResetHealth();
                run.Shrine.Set(run.Shrine.Max);
                // By turns next to it and at a distance, on the plaza.
                Vector3 to = SiegeMap.Shrine - boss.transform.position;
                to.y = 0f;
                float distance = (Time.time - began) % 16f < 8f ? 3f : 9.5f;
                if (Hazards.Length == 0) Stand(Vector3.ClampMagnitude(boss.transform.position + Quaternion.Euler(0f, 60f, 0f) * to.normalized * distance, 15f));
                foreach (SiegeHazard h in Hazards) seen[second ? 1 : 0].Add(NameOf(h.Spec));
                foreach (SiegeEnemy e in SiegeEnemy.All.ToArray())
                {
                    if (e == null || e.IsBoss || e.Health.IsDead) continue;
                    swarmers++;
                    e.Health.Strike(Hit.Direct(100000f), me.gameObject, null, true);
                }
                if (!second && Time.time - began > 50f)
                {
                    second = true;
                    boss.Health.Strike(Hit.Direct(boss.Health.Max * 0.55f), me.gameObject, null, true);
                }
                yield return null;
            }
            string report = $"wave {wave}: worst blow {worst:0.0} of {me.Max:0}, {swarmers} swarmers; first {string.Join(", ", seen[0])}; then {string.Join(", ", seen[1])}";
            Debug.Log("[report] " + report);
            foreach (string attack in new[] { "sweep", "slam", "ring", "hook", "lane", "blast", "call", "channel" }) CollectionAssert.Contains(seen[0], attack, report);
            CollectionAssert.DoesNotContain(seen[0], "side", report);
            foreach (string attack in new[] { "sweep", "slam", "lane", "side" }) CollectionAssert.Contains(seen[1], attack, report);
            Assert.Greater(swarmers, 0, report);
            Assert.LessOrEqual(worst, 34f * SiegeGateTuning.LastBossDamage * growth, report);
        }

        static readonly SiegeEnemyKind[] FinalBosses = { SiegeEnemyKind.BossBreaker, SiegeEnemyKind.BossHerald, SiegeEnemyKind.BossTyrant, SiegeEnemyKind.BossGatemaster };

        // An early win has to be possible: no blow takes even the frailest champion from full health at once, and the shrine is
        // only struck for blows that landed.
        [UnityTest, Timeout(180000)]
        public IEnumerator FinalBosses_KillNobodyAtOnce_AndTurnOnTheShrineOnlyForABlowThatLanded([ValueSource(nameof(FinalBosses))] SiegeEnemyKind kind)
        {
            yield return StartRun();
            float frailest = 175f; // the Vael's, at level 1
            Assert.AreEqual(frailest, me.Max, 0.1f);
            me.SetRunMaxHealth(100000f);
            SetSiege("FinaleFrom", 2);
            SiegeEnemy boss = Face(kind, 2, SiegeMap.Path(0)[1].normalized * 9f);
            Assert.IsTrue(run.InFinale);
            float worst = 0f, began = Time.time;
            me.DamageTaken += (dealt, source) => { if (source == boss.gameObject) worst = Mathf.Max(worst, dealt); };
            // Next to it for 60 s without a scratch, 3 m to the side away from the shrine; half its health goes on the way.
            me.Invulnerable = true;
            for (Func<bool> on = Within(60f, 45f); on();)
            {
                Beside();
                if (Time.time - began > 30f && boss.Health.Normalized > 0.6f) boss.Health.Strike(Hit.Direct(boss.Health.Max * 0.55f), me.gameObject, null, true);
                yield return null;
            }
            // Its blows at the player may graze the shrine if they fight right at it; it never goes there by itself.
            float clean = 1f - run.Shrine.Normalized;
            run.Shrine.Set(run.Shrine.Max);
            me.Invulnerable = false;
            for (Func<bool> on = Within(60f, 45f); on();)
            {
                me.ResetHealth();
                Beside();
                yield return null;
            }
            string report = $"{kind}: worst blow {worst:0}, shrine lost {clean:P0} while nothing landed and {1f - run.Shrine.Normalized:P0} when everything did";
            Debug.Log("[report] " + report);
            Assert.Greater(worst, frailest * 0.5f, report);
            Assert.Less(worst, frailest * 0.95f, report);
            Assert.LessOrEqual(worst, SiegeGateTuning.HeaviestBlow * run.DamageScaleOf(boss) + 0.5f, report); // what the limit under curses counts on
            Assert.Less(clean, 0.05f, report);
            Assert.Greater(1f - run.Shrine.Normalized, 0.1f, report);

            void Beside()
            {
                foreach (SiegeEnemy e in SiegeEnemy.All.ToArray()) if (e != null && !e.IsBoss && !e.Health.IsDead) e.Health.Strike(Hit.Direct(100000f), me.gameObject, null, true);
                Vector3 out_ = boss.transform.position;
                out_.y = 0f;
                if (Hazards.Length == 0) Stand(out_ + (out_.sqrMagnitude > 1f ? out_.normalized : Vector3.forward) * 3f);
            }
        }

        // Nor under the two curses that raise damage the most, and an ordinary enemy still gets all of what they add.
        [UnityTest, Timeout(120000)]
        public IEnumerator FinalBosses_KillNobodyAtOnce_UnderCursesEither([ValueSource(nameof(FinalBosses))] SiegeEnemyKind kind)
        {
            yield return StartRun();
            SetSiege("FinaleFrom", 2);
            SiegeEnemy boss = Face(kind, 2, SiegeMap.Path(0)[1].normalized * 9f);
            SiegeModifiers cursed = SiegeModifiers.None;
            cursed.EnemyDamage = 1.35f * 1.4f;
            SetSiege("Modifiers", cursed);
            Assert.Less(SiegeGateTuning.HeaviestBlow * run.DamageScaleOf(boss), 175f * 0.95f);
            SiegeEnemy brute = run.SpawnEnemy(SiegeEnemyKind.Brute, false, SiegeMap.Path(1)[1].normalized * 9f);
            Assert.AreEqual(run.EnemyDamageScale, run.DamageScaleOf(brute), 0.001f);
        }

        // Two of them on the hardest tier. Their free circles could lie too far apart, so they never channel at once; a player far
        // away isn't hit by one; and the red ring leaves time to come in from its edge.
        [UnityTest, Timeout(180000)]
        public IEnumerator TwoFinalBosses_LeaveAWayOutOfEveryChannelAndRing_OnTheHardestTier()
        {
            yield return StartRun();
            SetSiege("Tier", 5);
            me.SetRunMaxHealth(100000f);
            me.Invulnerable = true;
            SetSiege("FinaleFrom", 2);
            Vector3 way = SiegeMap.Path(0)[1].normalized;
            SiegeEnemy last = Face(SiegeEnemyKind.BossGatemaster, 2, way * 12f), other = run.SpawnEnemy(SiegeEnemyKind.BossTyrant, false, -way * 12f);
            foreach (SiegeEnemy boss in new[] { last, other }) boss.Health.Strike(Hit.Direct(boss.Health.Max * 0.55f), me.gameObject, null, true); // second phase: everything they have
            var seen = new HashSet<SiegeHazard>();
            int channels = 0, rings = 0;
            for (Func<bool> on = Within(110f, 100f); on();)
            {
                foreach (SiegeEnemy e in SiegeEnemy.All.ToArray()) if (e != null && !e.IsBoss && !e.Health.IsDead) e.Health.Strike(Hit.Direct(100000f), me.gameObject, null, true);
                SiegeHazard[] now = Hazards;
                Assert.LessOrEqual(now.Count(h => h.Spec.Tint == HazardSpec.Channel), 1, "both channel");
                foreach (SiegeHazard h in now)
                {
                    if (h.Spec.Shape != HazardShape.Ring || !seen.Add(h)) continue;
                    float steps = (h.Spec.Length - h.Spec.Width) / 4.8f; // the slowest champion, from its edge to the free ground
                    Assert.Greater(h.Spec.Windup, steps + 0.3f, h.Spec.Tint == HazardSpec.Channel ? "channel" : "ring");
                    if (h.Spec.Tint == HazardSpec.Channel) channels++; else rings++;
                }
                if (now.Length == 0) Stand((last.transform.position + other.transform.position) * 0.5f + Vector3.forward * 3f);
                yield return null;
            }
            Debug.Log($"[report] two final bosses: {channels} channels, {rings} rings");
            Assert.Greater(channels, 1);
            Assert.Greater(rings, 1);
        }

        // Nobody needs a stun for a final boss's channel: the ground around it is free.
        [UnityTest, Timeout(120000)]
        public IEnumerator FinalBoss_LeavesTheGroundAroundItFree_WhileItChannels([Values(4f, 9f)] float distance)
        {
            yield return StartRun();
            me.SetRunMaxHealth(100000f);
            SetSiege("FinaleFrom", 2);
            SiegeEnemy boss = Face(SiegeEnemyKind.BossHerald, 2, SiegeMap.Path(0)[1].normalized * 9f);
            SiegeHazard channel = null;
            // What the Herald calls is no part of the channel, and would go on marking ground until it is over.
            void ClearTheCalled()
            {
                foreach (SiegeEnemy e in SiegeEnemy.All.ToArray()) if (e != null && !e.IsBoss && !e.Health.IsDead) e.Health.Strike(Hit.Direct(100000f), me.gameObject, null, true);
            }
            for (Func<bool> on = Within(60f, 45f); channel == null && on();)
            {
                ClearTheCalled();
                me.Invulnerable = true;
                if (Hazards.Length == 0) Stand(boss.transform.position + Vector3.forward * 9f);
                channel = Hazards.FirstOrDefault(h => h.Spec.Tint == HazardSpec.Channel);
                yield return null;
            }
            Assert.IsNotNull(channel, "it never channelled");
            Assert.AreEqual(HazardShape.Ring, channel.Spec.Shape);
            while (Hazards.Any(h => h != channel && !h.Spec.Contains(new Vector3(500f, 0f, 500f)) && h.Spec.Tint != HazardSpec.Channel)) // what came before it
            {
                ClearTheCalled();
                yield return null;
            }
            Assert.IsTrue(channel != null, "it was over before the rest was");
            me.Invulnerable = false;
            me.ResetHealth();
            float shrine = run.Shrine.Current;
            string hurt = "";
            me.DamageTaken += (dealt, source) => hurt += $"{dealt:0} by {(source != null ? source.name : "nobody")}, ";
            while (channel != null)
            {
                ClearTheCalled();
                Stand(channel.Spec.Origin - channel.Spec.Origin.normalized * distance);
                yield return null;
            }
            Assert.AreEqual(distance < SiegeBossBrain.ChannelSafe, me.Current >= me.Max - 0.5f, hurt);
            Assert.AreEqual(shrine, run.Shrine.Current, 0.5f);
        }

        static string NameOf(HazardSpec s) =>
            s.OfBasic ? "basic"
            : s.Tint == HazardSpec.Channel ? "channel"
            : s.Tint.g > 0.8f ? "call"
            : s.Shape == HazardShape.Cone ? "sweep"
            : s.Shape == HazardShape.Ring ? "ring"
            : s.Shape == HazardShape.Line ? s.Tint == HazardSpec.Heavy ? "hook" : Mathf.Approximately(s.Width, GatemasterBrain.SideWidth) ? "side" : "lane"
            : s.Tint == HazardSpec.Heavy ? "slam" : "blast";

        // Nobody there at all, in the finale, where it hits hardest: the shrine outlasts a respawn, and still falls in one to two minutes.
        [UnityTest, Timeout(180000)]
        public IEnumerator Gatemaster_LeftAlone_EndsTheRunInOneToTwoMinutes([Values(15, 18)] int wave)
        {
            yield return StartRun();
            yield return Fall();
            StayDown();
            SetSiege("FinaleFrom", wave);
            Face(SiegeEnemyKind.BossGatemaster, wave, SiegeMap.Path(2)[1].normalized * 14f);
            for (Func<bool> on = Within(40f, 20f); run.Shrine.Normalized >= 1f && on();) yield return null;
            float began = Time.time, afterRespawn = -1f;
            for (Func<bool> on = Within(300f, 90f); !run.Finished && on();)
            {
                if (afterRespawn < 0f && Time.time - began >= SiegeTuning.RespawnSeconds) afterRespawn = run.Shrine.Normalized;
                yield return null;
            }
            float took = Time.time - began;
            Debug.Log($"[report] Gatemaster alone at the shrine on wave {wave}: {took:0} s, {afterRespawn:P0} left after {SiegeTuning.RespawnSeconds} s");
            Assert.IsTrue(run.Finished);
            Assert.That(took, Is.InRange(70f, 120f));
            Assert.That(afterRespawn, Is.InRange(0.35f, 0.95f));
        }

        // Waits until it has marked this much at once, with the player 9 m away from it.
        IEnumerator Marks(SiegeEnemy boss, int count, Func<HazardSpec, bool> kind)
        {
            for (Func<bool> on = Within(60f, 40f); Hazards.Count(h => kind(h.Spec)) < count && on();)
            {
                me.ResetHealth();
                run.Shrine.Set(run.Shrine.Max);
                if (Hazards.Length == 0) Stand(boss.transform.position + WayOf(boss) * 9f);
                yield return null;
            }
            Assert.GreaterOrEqual(Hazards.Count(h => kind(h.Spec)), count, "it never marked that much at once");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Staggered_BothDropWhatTheyHadPlanned([Values(SiegeEnemyKind.GateWarden, SiegeEnemyKind.BossGatemaster)] SiegeEnemyKind kind)
        {
            yield return StartRun();
            me.SetRunMaxHealth(100000f);
            bool warden = kind == SiegeEnemyKind.GateWarden;
            SiegeEnemy boss = Face(kind, 10, warden ? SiegeMap.Gate(2) : SiegeMap.Path(2)[1].normalized * 15f);
            if (!warden) boss.Health.Strike(Hit.Direct(boss.Health.Max * 0.55f), me.gameObject, null, true); // the lanes' sides are still to come
            yield return Marks(boss, warden ? 2 : 4, s => s.Tint == HazardSpec.Danger);
            boss.Stagger();
            for (Func<bool> on = Within(SiegeTuning.StaggerSeconds - 0.2f, 20f); on();)
            {
                yield return null;
                Assert.IsEmpty(Hazards);
            }
        }

        // The middles cross near the shrine: whoever stays there pays once, not three times.
        [UnityTest, Timeout(120000)]
        public IEnumerator TheLanes_StrikeNobodyTwiceInOneGo()
        {
            yield return StartRun();
            me.SetRunMaxHealth(100000f);
            SiegeEnemy boss = Face(SiegeEnemyKind.BossGatemaster, 15, Vector3.right * 6f);
            Vector3 cross = Vector3.zero;
            for (float x = -4f; x <= 4f; x += 0.25f)
                for (float z = -4f; z <= 4f; z += 0.25f)
                {
                    var at = new Vector3(x, 0f, z);
                    if (at.magnitude > SiegeShrine.Radius + 0.6f && Enumerable.Range(0, SiegeMap.Lanes).All(l => GatemasterBrain.Middle(l, 1f).Any(s => s.Contains(at)))) cross = at;
                }
            Assert.AreNotEqual(Vector3.zero, cross, "the middles cross nowhere: this test and the rule behind it can go");
            int blows = 0;
            Action<Health, float, GameObject> count = (victim, _, source) => { if (victim == me && source == boss.gameObject && LanesNow) blows++; };
            Health.DamageResolved += count;
            try
            {
                int patterns = 0;
                bool was = false;
                for (Func<bool> on = Within(60f, 30f); patterns < 2 && on();)
                {
                    me.ResetHealth();
                    Stand(cross);
                    lanesUntil = Hazards.Any(IsLane) ? Time.time + 0.1f : lanesUntil;
                    if (was && !LanesNow)
                    {
                        patterns++;
                        Assert.AreEqual(1, blows, $"pattern {patterns}, at {cross}");
                        blows = 0;
                    }
                    was = LanesNow;
                    yield return null;
                }
                Assert.AreEqual(2, patterns, "it never struck down the lanes");
            }
            finally { Health.DamageResolved -= count; }
        }

        float lanesUntil;
        bool LanesNow => Time.time < lanesUntil;
        static bool IsLane(SiegeHazard h) => h.Spec.Shape == HazardShape.Line && h.Spec.Tint != HazardSpec.Heavy;

        // Red ground: a stun stops the attacker, and with it every lane that is left.
        [UnityTest, Timeout(120000)]
        public IEnumerator Stunned_TheGatemasterCallsOffTheLanes()
        {
            yield return StartRun();
            me.SetRunMaxHealth(100000f);
            SiegeEnemy boss = Face(SiegeEnemyKind.BossGatemaster, 15, SiegeMap.Path(1)[1].normalized * 15f);
            yield return Marks(boss, 4, s => s.Shape == HazardShape.Line && s.Tint == HazardSpec.Danger);
            Stunned.Apply(boss.gameObject, 2f);
            for (Func<bool> on = Within(0.1f, 5f); on();) yield return null;
            Assert.IsEmpty(Hazards);
        }
    }
}
