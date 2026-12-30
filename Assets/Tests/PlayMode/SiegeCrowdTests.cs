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
    // How sixty enemies move and stand, that a hero gets out from among them, and what is drawn of them.
    public class SiegeCrowdTests
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
        const float Frame = 1f / 30f; // game time per frame, however fast the machine is
        static readonly Vector3 OpenFloor = new Vector3(0f, 0f, -9f), Shop = new Vector3(-26.5f, 0f, 1f);

        NetGame game;
        SiegeGame run;
        Health me;

        object Field(string name) => typeof(NetGame).GetField(name, Any).GetValue(game);
        void SetField(string name, object value) => typeof(NetGame).GetField(name, Any).SetValue(game, value);
        void Call(string name, params object[] args) => typeof(NetGame).GetMethod(name, Any).Invoke(game, args);
        void SetSiege(string property, object value) => typeof(SiegeGame).GetProperty(property, Any).SetValue(run, value);
        static void Put(Health who, Vector3 at) => MovementSim.Place(who.GetComponent<CharacterController>(), who.transform, at + Vector3.up * 0.1f);

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            SiegeProfile.Prefix = "Anathema.Test.Crowd.";
            SiegeProfile.Clear();
            crowd.Clear(); // the same object runs every test
            was.Clear();
            fought.Clear();
            SceneManager.LoadScene(NetGame.MenuScene);
            yield return null;
            yield return null;
            game = NetGame.Instance;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.captureDeltaTime = 0f;
            SiegeProfile.Clear();
            SiegeProfile.Prefix = SiegeProfile.RealPrefix;
            if (game == null) yield break;
            game.GetComponent<NetworkManager>().Shutdown();
            yield return null;
            yield return null;
            Object.Destroy(game.gameObject);
            Scene last = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("After the crowd " + Time.frameCount));
            yield return SceneManager.UnloadSceneAsync(last);
        }

        // A run whose only enemies are the ones a test brings, with a hero nothing can hurt.
        IEnumerator StartRun(string champion = "Psyker")
        {
            Call("StartSolo");
            Call("SetMyCharacter", Array.FindIndex(CharacterSelectView.Roster, c => c.prefabPath.EndsWith("_" + champion)));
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
            me = NetPlayer.Local.Health;
            me.Invulnerable = true;
            me.GetComponent<MouseAim>().enabled = false;
            SetSiege("StageEnds", float.MaxValue);
            Time.captureDeltaTime = Frame;
        }

        // A wave's mix: a pack of six holds a brute or a marksman at most every other time.
        static SiegeEnemyKind KindAt(int i) => i % 15 == 3 ? SiegeEnemyKind.Brute : i % 10 == 6 ? SiegeEnemyKind.Marksman : SiegeEnemyKind.Swarmer;

        readonly List<SiegeEnemy> crowd = new List<SiegeEnemy>();
        readonly Dictionary<SiegeEnemy, Vector3> was = new Dictionary<SiegeEnemy, Vector3>();
        readonly HashSet<SiegeEnemy> fought = new HashSet<SiegeEnemy>();
        float walked;     // by everybody together, since it was last set to 0
        int inEachOther;  // pairs on this frame that stand well inside each other

        void Bring(SiegeEnemyKind kind, Vector3 at)
        {
            SiegeEnemy e = run.SpawnEnemy(kind, false, at);
            crowd.Add(e);
            was[e] = e.transform.position;
        }

        // One frame. Nobody may ever be somewhere else than a step away: that is how one stuck for ten seconds is put back on its
        // way (SiegeEnemy.FreeIfStuck), and in a mere crowd that must not happen.
        IEnumerator Next()
        {
            run.Shrine.Set(run.Shrine.Max);
            yield return null;
            inEachOther = 0;
            for (int i = 0; i < crowd.Count; i++)
            {
                SiegeEnemy e = crowd[i];
                Vector3 at = e.transform.position;
                float step = Vector3.Distance(at, was[e]);
                Assert.Less(step, SiegeTuning.SpeedOf(e.Kind) * Frame * 1.5f + 0.05f, $"a {e.Kind} was put from {was[e]} to {at}");
                Assert.IsTrue(SiegeMap.Inside(at, e.Radius - 0.05f), $"a {e.Kind} left the floor at {at}");
                walked += step;
                was[e] = at;
                if (e.Attacking) fought.Add(e);
                for (int j = 0; j < i; j++)
                    if (Vector3.Distance(at, crowd[j].transform.position) < 0.7f * (e.Radius + crowd[j].Radius)) inEachOther++;
            }
        }

        IEnumerator For(float seconds)
        {
            for (float end = Time.time + seconds; Time.time < end;) yield return Next();
        }

        int Fighting(SiegeEnemyKind kind) => fought.Count(e => e.Kind == kind);

        // --- Moving -----------------------------------------------------------------------------------------------------------

        // Ten packs, as fast as a wave ever sends them, through scenery and round the bends, then all of them at the shrine.
        [UnityTest, Timeout(180000)]
        public IEnumerator Sixty_FromAllGates_ReachThePlaza_AndStandRoundTheShrine()
        {
            yield return StartRun();
            Put(me, Shop); // out of sight
            SetSiege("Stage", SiegeStage.Wave);
            var due = new Dictionary<SiegeEnemy, float>();
            var late = new List<string>();
            float slowest = 0f;
            for (int i = 0; i < 60;)
            {
                int lane = i / SiegeTuning.PackSize % SiegeMap.Lanes;
                Vector3 across = Vector3.Cross(Vector3.up, SiegeMap.GateFacing(lane));
                float length = SiegeMap.Path(lane)[1].magnitude + Vector3.Distance(SiegeMap.Path(lane)[1], SiegeMap.Gate(lane)) - SiegeMap.PlazaRadius;
                for (int k = 0; k < SiegeTuning.PackSize; k++, i++)
                {
                    Bring(KindAt(i), SiegeMap.Gate(lane) + across * ((k - (SiegeTuning.PackSize - 1) * 0.5f) * SiegeTuning.PackSpacing));
                    due[crowd[i]] = Time.time + length / SiegeTuning.SpeedOf(KindAt(i)) * 1.35f; // against walking there alone and straight
                }
                yield return Watch(1f);
            }
            for (float end = Time.time + 30f; due.Count > 0 && Time.time < end;) yield return Watch(0f);
            Assert.IsEmpty(due, "never got to the plaza");
            Assert.IsEmpty(late, "held up on the way");

            IEnumerator Watch(float seconds)
            {
                float end = Time.time + seconds;
                do
                {
                    yield return Next();
                    foreach (SiegeEnemy e in due.Keys.ToArray())
                    {
                        if (e.transform.position.magnitude > SiegeMap.PlazaRadius) continue;
                        slowest = Mathf.Max(slowest, Time.time - due[e]);
                        if (Time.time > due[e]) late.Add($"{e.Kind} by {Time.time - due[e]:0.0} s");
                        due.Remove(e);
                    }
                }
                while (Time.time < end);
            }

            yield return For(12f);
            Assert.AreEqual(crowd.Count(e => e.Kind == SiegeEnemyKind.Brute), Fighting(SiegeEnemyKind.Brute), "a brute never got through the swarmers");
            Assert.AreEqual(crowd.Count(e => e.Kind == SiegeEnemyKind.Marksman), Fighting(SiegeEnemyKind.Marksman), "a marksman never got a shot");
            Assert.GreaterOrEqual(Fighting(SiegeEnemyKind.Swarmer), 12, "the ring is not full");
            Assert.Less(crowd.Where(e => e.Kind != SiegeEnemyKind.Marksman).Max(e => e.transform.position.magnitude), 12f, "somebody stands about elsewhere");

            // Whoever has no place waits: nobody trembles, and nobody is pushed into anybody.
            walked = 0f;
            int most = 0;
            for (float end = Time.time + 5f; Time.time < end;)
            {
                yield return Next();
                most = Mathf.Max(most, inEachOther);
            }
            Debug.Log($"[report] shrine: {Fighting(SiegeEnemyKind.Swarmer)} swarmers fought, {walked / 5f / crowd.Count:0.000} m/s each, {most} pairs in each other, last arrival {slowest:0.0} s against the limit");
            Assert.Less(walked / 5f / crowd.Count, 0.1f, "metres a second each, though there is nowhere to go");
            Assert.LessOrEqual(most, 6);
        }

        // All from one side, the brutes behind: they surround the hero, and the brutes come through.
        [UnityTest, Timeout(120000)]
        public IEnumerator RoundAHero_AllSidesFillUp_AndTheBrutesGetToTheFront()
        {
            yield return StartRun();
            Put(me, OpenFloor);
            for (int i = 0; i < 24; i++) Bring(i < 21 ? SiegeEnemyKind.Swarmer : SiegeEnemyKind.Brute, OpenFloor + new Vector3(3f + i / 6 * 1.1f, 0f, (i % 6 - 2.5f) * 1.3f));
            SetSiege("Stage", SiegeStage.Wave);
            yield return For(8f);
            Assert.AreEqual(3, Fighting(SiegeEnemyKind.Brute), "a brute never got through the swarmers");

            float[] around = crowd.Where(e => Vector3.Distance(e.transform.position, me.transform.position) < 2.6f)
                .Select(e => Vector3.SignedAngle(Vector3.right, e.transform.position - me.transform.position, Vector3.up)).OrderBy(a => a).ToArray();
            Assert.GreaterOrEqual(around.Length, 7);
            float widest = around[0] + 360f - around[around.Length - 1];
            for (int i = 1; i < around.Length; i++) widest = Mathf.Max(widest, around[i] - around[i - 1]);
            Assert.Less(widest, 100f, "degrees left open, though others wait");

            walked = 0f;
            yield return For(4f);
            Assert.Less(walked / 4f / crowd.Count, 0.15f, "metres a second each, though there is nowhere to go");
            Assert.LessOrEqual(inEachOther, 3);
        }

        // Waiting in a crowd, just as far away as it notices somebody, and nudged about there.
        [UnityTest, Timeout(60000)]
        public IEnumerator AtTheEdgeOfItsSight_ASwarmerMakesUpItsMind()
        {
            yield return StartRun();
            Put(me, OpenFloor);
            Vector3 home = Quaternion.Euler(0f, 30f, 0f) * (run.Shrine.transform.position - OpenFloor).normalized; // well short of the shrine
            Bring(SiegeEnemyKind.Swarmer, OpenFloor + home * 4.9f);
            SetSiege("Stage", SiegeStage.Wave);
            yield return null;
            for (int i = 0; i < 20; i++)
            {
                Vector3 from = crowd[0].transform.position = OpenFloor + home * (i % 2 == 0 ? 4.95f : 5.05f);
                yield return null;
                Assert.Less(Vector3.Dot(crowd[0].transform.position - from, home), 0f, "it turned away from the hero");
            }
            for (int i = 0; i < 5; i++)
            {
                Vector3 from = crowd[0].transform.position = OpenFloor + home * 6f;
                yield return null;
                if (i > 0) Assert.Greater(Vector3.Dot(crowd[0].transform.position - from, home), 0f, "it never lets go");
            }
        }

        // Two rings side by side, round a hero and round the shrine: who waits for one doesn't keep the other from filling up.
        [UnityTest, Timeout(60000)]
        public IEnumerator APlace_IsLeftOnlyToWhoeverWaitsForThatRing()
        {
            yield return StartRun();
            Vector3 goal = run.Shrine.transform.position;
            Bring(SiegeEnemyKind.Swarmer, goal + Vector3.back * 7f);
            Bring(SiegeEnemyKind.Swarmer, goal + Vector3.back * 4.5f);
            foreach (SiegeEnemy e in crowd) e.enabled = false;
            void Waits(Vector3 forWhom)
            {
                typeof(SiegeEnemy).GetProperty("Waiting").SetValue(crowd[1], true);
                typeof(SiegeEnemy).GetField("walkingTo", Any).SetValue(crowd[1], forWhom);
                SiegeCrowd.Moved(crowd[1]);
            }
            Waits(goal);
            Assert.IsTrue(SiegeCrowd.FindPlace(crowd[0], goal, 3f, _ => true, out float turn));
            Assert.Greater(Mathf.Abs(turn), 20f, "the other one is nearer");
            Waits(goal + Vector3.back * 9f);
            Assert.IsTrue(SiegeCrowd.FindPlace(crowd[0], goal, 3f, _ => true, out turn));
            Assert.Less(Mathf.Abs(turn), 20f, "kept free for somebody who is after a hero");
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator AMarksmanWhoShoots_HoldsNoPlace()
        {
            yield return StartRun();
            Put(me, OpenFloor);
            Bring(SiegeEnemyKind.Marksman, OpenFloor + Vector3.forward * 12.5f + Vector3.right * 4f);
            SetSiege("Stage", SiegeStage.Wave);
            bool came = false;
            for (float end = Time.time + 6f; Time.time < end && !crowd[0].Attacking;)
            {
                yield return Next();
                came |= crowd[0].HasPlace;
            }
            Assert.IsTrue(crowd[0].Attacking, "never got a shot");
            yield return Next();
            Assert.IsFalse(crowd[0].HasPlace || crowd[0].Waiting, "it isn't going anywhere");
            Debug.Log("[report] marksman had a place on the way: " + came);
        }

        // --- Getting out ------------------------------------------------------------------------------------------------------

        // A ring closed as tightly as it gets, with brutes in it. They are not in the way of a hero at all.
        IEnumerator Surround()
        {
            foreach (SiegeEnemy e in SiegeEnemy.All.ToArray()) Object.DestroyImmediate(e.gameObject);
            crowd.Clear();
            for (int i = 0; i < 24; i++)
            {
                bool inner = i < 10;
                float a = (inner ? i * 36f : (i - 10) * 360f / 14f) * Mathf.Deg2Rad;
                Bring(!inner && i % 3 == 0 ? SiegeEnemyKind.Brute : SiegeEnemyKind.Swarmer, OpenFloor + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (inner ? 1.3f : 2.6f));
            }
            Physics.SyncTransforms();
            yield return null;
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator AHero_WalksOutOfAFullRing_AsIfNobodyWereThere()
        {
            yield return StartRun("Bullgryn"); // the widest of them
            me.GetComponent<PlayerMovement>().enabled = false; // stepped by hand
            var body = me.GetComponent<CharacterController>();
            float Walk(Vector3 way)
            {
                Put(me, OpenFloor);
                float falling = 0f;
                for (int tick = 0; tick < 60; tick++) MovementSim.Step(body, ref falling, new Vector2(way.x, way.z), MovementSim.Gather(me.gameObject, 5f, -20f));
                Vector3 went = me.transform.position - OpenFloor;
                went.y = 0f;
                return went.magnitude;
            }

            var ways = Enumerable.Range(0, 8).Select(i => Quaternion.Euler(0f, i * 45f + 10f, 0f) * Vector3.forward).ToArray();
            float[] alone = ways.Select(Walk).ToArray();
            yield return Surround();
            for (int i = 0; i < ways.Length; i++) Assert.AreEqual(alone[i], Walk(ways[i]), 0.05f, "walking " + ways[i]);
            Assert.Greater(alone.Min(), 4f);
        }

        // Every ability that carries its champion, used in the middle of the ring. The Crimson Rush is meant to end at the first
        // enemy it meets, so there it only has to get that far.
        [UnityTest, Timeout(120000)]
        public IEnumerator AHero_DashesAndLeapsOutOfAFullRing([Values("Psyker", "SanguinaryGuard", "SkitariiRanger", "Mandrake", "PlagueSurgeon",
            "Sorcerer", "KhorneBerserker", "GreyKnight", "Bullgryn")] string champion)
        {
            yield return StartRun(champion);
            me.GetComponent<SiegeHero>().GrantRanks(); // everything learned
            var aim = me.GetComponent<MouseAim>();
            int used = 0;
            foreach (Ability ability in me.GetComponents<Ability>())
            {
                if (ability.MovementRange <= 0f) continue;
                yield return Surround();
                Put(me, OpenFloor);
                me.transform.rotation = Quaternion.LookRotation(Vector3.left);
                typeof(MouseAim).GetProperty("AimDirection").SetValue(aim, Vector3.left);
                typeof(MouseAim).GetProperty("AimPoint").SetValue(aim, OpenFloor + Vector3.left * ability.MovementRange);
                if (me.TryGetComponent(out Energy energy)) energy.Gain(1000f); // an ultimate needs a full bar
                ability.ReplayActivate();
                float furthest = 0f;
                for (float end = Time.time + 1.6f; Time.time < end;)
                {
                    yield return null;
                    furthest = Mathf.Max(furthest, Vector3.Distance(me.transform.position, OpenFloor));
                }
                ability.ReplayCancel();
                used++;
                Debug.Log($"[report] {champion} {ability.GetType().Name}: {furthest:0.0} of {ability.MovementRange:0.0} m");
                bool stopsAtTheFirst = ability is Abilities.SanguinaryGuard.CrimsonRush;
                Assert.Greater(furthest, stopsAtTheFirst ? 0.3f : Mathf.Min(3.5f, ability.MovementRange * 0.8f), ability.GetType().Name + " was held up by the ring");
            }
            Assert.Greater(used, 0);
        }

        // --- What is drawn ------------------------------------------------------------------------------------------------------

        static MeshRenderer Sheet(string name) => GameObject.Find("Siege Canvas").transform.Find(name).GetComponent<MeshRenderer>();

        [UnityTest, Timeout(60000)]
        public IEnumerator ABar_ShowsTheHealthThatIsLeft_AndAnUnhurtSwarmerHasNone()
        {
            yield return StartRun();
            Put(me, Shop);
            SiegeEnemy swarmer = run.SpawnEnemy(SiegeEnemyKind.Swarmer, false, OpenFloor), hunted = run.SpawnEnemy(SiegeEnemyKind.Swarmer, true, OpenFloor + Vector3.right * 2f),
                brute = run.SpawnEnemy(SiegeEnemyKind.Brute, false, OpenFloor + Vector3.right * 4f), boss = run.SpawnEnemy(SiegeEnemyKind.BossBreaker, false, OpenFloor + Vector3.back * 4f);
            // As another player's machine sees one: it only knows what the snapshots say.
            SiegeEnemy copy = SiegeEnemy.Create(9999, SiegeEnemyKind.Swarmer, false, OpenFloor + Vector3.left * 3f, 40f, false);
            yield return null;
            Assert.AreEqual(-1f, SiegeBars.Share(swarmer));
            Assert.AreEqual(-1f, SiegeBars.Share(copy));
            Assert.AreEqual(-1f, SiegeBars.Share(boss), "its bar is at the top of the screen");
            Assert.AreEqual(1f, SiegeBars.Share(hunted));
            Assert.AreEqual(1f, SiegeBars.Share(brute));
            Assert.AreEqual(2, SiegeBars.Count);
            Assert.IsTrue(Sheet("Health Bars").enabled);

            foreach (SiegeEnemy e in new[] { swarmer, hunted, brute })
                foreach (float left in new[] { 0.75f, 0.2f })
                {
                    e.Health.TakeDamage(e.Health.Current - e.Health.Max * left, null, true);
                    Assert.AreEqual(left, SiegeBars.Share(e), 0.01f, e.DisplayName);
                }
            copy.ReceiveSnapshot(copy.transform.position, 0f, 10f, 0);
            Assert.AreEqual(0.25f, SiegeBars.Share(copy), 0.01f);
            yield return null;
            Assert.AreEqual(4, SiegeBars.Count);

            swarmer.Health.TakeDamage(1000f, null, true);
            Assert.AreEqual(-1f, SiegeBars.Share(swarmer));
        }

        // A crowd's small blows are drawn below the ones worth dodging, on every machine: from whose they are, not from what is sent.
        [UnityTest, Timeout(60000)]
        public IEnumerator OnlyACrowdsMarks_AreFaint()
        {
            yield return StartRun();
            Put(me, Shop);
            int id = 100000;
            foreach ((SiegeEnemyKind kind, bool elite, bool faint) in new[] { (SiegeEnemyKind.Swarmer, false, true), (SiegeEnemyKind.Swarmer, true, false),
                (SiegeEnemyKind.Marksman, false, false), (SiegeEnemyKind.Brute, false, false), (SiegeEnemyKind.BossTyrant, false, false) })
            {
                SiegeEnemy copy = SiegeEnemy.Create(id, kind, elite, OpenFloor, 40f, false);
                SiegeHazard mark = SiegeHazard.Show(id++, copy, HazardSpec.Cone(OpenFloor, Vector3.forward, 2f, 80f, 0.5f), null);
                Assert.AreEqual(faint, mark.Faint, kind + (elite ? ", hunted" : ""));
                yield return null;
                Assert.AreEqual(faint, Sheet("Crowd Marks").enabled);
                Assert.AreEqual(faint, Sheet("Crowd Marks Filling").enabled);
                Assert.AreEqual(!faint, Sheet("Marks").enabled);
                SiegeHazard.ClearAll();
                yield return null;
            }
            Assert.Less(Sheet("Crowd Marks Filling").sharedMaterial.renderQueue, Sheet("Marks").sharedMaterial.renderQueue);
            Assert.AreEqual("Anathema/SiegeMark", Sheet("Crowd Marks").sharedMaterial.shader.name, "without it their marks add up");
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator WhenTheLastHasFallen_NothingIsLeftOfThem()
        {
            yield return StartRun();
            Put(me, OpenFloor);
            for (int i = 0; i < 30; i++) Bring(KindAt(i), OpenFloor + Quaternion.Euler(0f, i * 137.5f, 0f) * Vector3.forward * (2f + i * 0.12f));
            SetSiege("Stage", SiegeStage.Wave);
            yield return For(3f);
            Assert.IsNotEmpty(Object.FindObjectsByType<SiegeHazard>(FindObjectsSortMode.None));
            foreach (SiegeEnemy e in crowd) e.Health.TakeDamage(100000f, null, true);
            crowd.Clear();
            Assert.Greater(SiegeFx.Playing, 0);
            for (float end = Time.time + 1f; Time.time < end;) yield return null;
            Assert.IsEmpty(SiegeEnemy.All);
            Assert.IsEmpty(Object.FindObjectsByType<SiegeHazard>(FindObjectsSortMode.None));
            Assert.AreEqual(0, SiegeFx.Playing);
            Assert.AreEqual(0, SiegeBars.Count);
            foreach (string sheet in new[] { "Crowd Marks", "Crowd Marks Filling", "Marks", "Effects", "Health Bars" }) Assert.IsFalse(Sheet(sheet).enabled, sheet);
        }
    }
}
