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
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Anathema.Tests
{
    // A gate that falls closes its lane for the rest of the run, whatever still comes: whole runs on one, two and three lanes,
    // with chance seeded and time stepped evenly.
    public class SiegeClosedLaneTests : SiegeEventRun
    {
        static List<SiegeSpawn> Queue => Siege<List<SiegeSpawn>>("queue");
        static bool Fallen(int lane) => (Run.FallenMask & 1 << lane) != 0;

        // The lane whose gate this is at; -1 for anywhere else.
        static int GateAt(Vector3 at)
        {
            for (int i = 0; i < SiegeMap.MaxLanes; i++)
                if (Vector3.Distance(at, SiegeMap.Gate(i)) < 9f) return i;
            return -1;
        }

        static int LaneOfHold => Array.FindIndex(new[] { 0, 1, 2 }, l => Vector3.Angle(Run.HoldPoint, SiegeMap.Path(l)[1]) < 1f);

        static void Break(int lane) => Run.Gates[lane].Health.Strike(Hit.Direct(1000000f), Me.gameObject, null, true);

        // When each gate falls: "wave.lane", and "wave.x" for whichever is open. On the first waves a gate may only open once
        // another has fallen, so one that isn't open yet is waited for.
        static readonly object[] Runs =
        {
            new object[] { 1, "1.x", 0 },
            new object[] { 1, "6.0", 0 },
            new object[] { 1, "10.0", 5 },
            new object[] { 2, "1.x 1.x", 0 },
            new object[] { 2, "3.1 8.0", 0 },
            new object[] { 2, "5.0 10.1", 5 },
            new object[] { 3, "1.x 2.x 4.x", 0 },
            new object[] { 3, "3.0 6.2 11.1", 0 },
            new object[] { 3, "5.2 7.1 7.0", 0 },
            new object[] { 3, "7.1 10.0 12.2", 5 },
        };

        [UnityTest, Timeout(600000)]
        public IEnumerator NothingComesOutOfALane_OnceItsGateIsDown([ValueSource(nameof(Runs))] object[] plan)
        {
            int lanes = (int)plan[0], tier = (int)plan[2];
            var breaks = new Queue<string>(((string)plan[1]).Split(' '));
            SiegeProfile.Lanes = lanes;
            yield return StartRun();
            Assert.AreEqual(lanes, SiegeMap.Lanes);
            typeof(SiegeGame).GetField("random", Any).SetValue(Run, new System.Random(lanes * 100 + tier));
            UnityEngine.Random.InitState(7);
            SetSiege("Tier", tier);
            Me.Health.Invulnerable = true;
            Time.captureDeltaTime = 0.02f;
            Time.timeScale = 8f; // 0.16 s a step

            var seen = new HashSet<SiegeEnemy>();
            var born = new Dictionary<SiegeEnemy, float>();
            var comeFrom = new int[SiegeMap.MaxLanes]; // since the last fall
            var from = new HashSet<string>();
            int wave = 0, planned = 0, came = 0, calledOff = 0, before = 0, paid = 0, finaleWaves = 0, called = 0, checkedWaves = 0;
            float worth = 0f;

            void Started(SiegeStage stage)
            {
                if (stage != SiegeStage.Wave) return;
                Settle();
                wave = Run.Wave;
                planned = Queue.Count;
                came = calledOff = 0;
                before = Run.GoldEarned(Hero);
                worth = Queue.Sum(s => SiegeRewards.Gold(s.Kind, s.Elite, wave, 1)) * Run.RewardScale + (Run.Risk == SiegeRisk.EliteHunt ? Run.Bounty : 0);
                Assert.AreEqual(Run.GatesDown == lanes, Run.InFinale, "the finale begins when every lane is closed, and only then");
                if (Run.InFinale) finaleWaves++;
            }
            // The wave that has ended was as large as planned, and paid what that is worth.
            void Settle()
            {
                if (wave == 0) return;
                Assert.AreEqual(planned, came + calledOff, "the size of wave " + wave);
                Assert.AreEqual(worth, paid - before, 1.01f, "what wave " + wave + " paid");
                checkedWaves++;
                wave = 0;
            }
            // Whoever is new on the field. `fall`: the lane whose gate has just been destroyed.
            void Look(int fall = -1)
            {
                foreach (SiegeEnemy e in SiegeEnemy.All)
                {
                    if (e == null || !seen.Add(e)) continue;
                    born[e] = Time.time;
                    if (Run.Stage != SiegeStage.Wave) continue; // an event's, in its arena
                    int gate = GateAt(e.transform.position);
                    bool warden = e.Kind == SiegeEnemyKind.GateWarden;
                    if (fall >= 0) Assert.IsTrue(warden || Run.GatesDown == lanes && (e.Elite || e.IsBoss), $"{e.Kind} came out as the gate fell");
                    else if (gate >= 0)
                    {
                        Assert.IsFalse(Fallen(gate), $"wave {Run.Wave}: {e.Kind} came out of the closed {SiegeMap.LaneName(gate)}");
                        Assert.Less(gate, lanes);
                        comeFrom[gate]++;
                    }
                    if (!Run.InFinale && gate < 0) called++;
                    if (warden || gate < 0 && !Run.InFinale || Run.InFinale && !e.IsBoss) worth += SiegeRewards.Gold(e.Kind, e.Elite, Run.Wave, 1) * Run.RewardScale;
                    else came++;
                    if (Run.InFinale) from.Add(e.Kind.ToString());
                }
            }

            SiegeGame.StageChanged += Started;
            try
            {
                for (float end = Time.realtimeSinceStartup + 400f; Run.Stage != SiegeStage.GoOn && Time.realtimeSinceStartup < end;)
                {
                    Look();
                    Run.Shrine.Set(Run.Shrine.Max);
                    if (Run.Stage == SiegeStage.Wave)
                    {
                        Assert.AreEqual(0, Run.BreachMask & Run.FallenMask, "a closed lane is still in use");
                        for (int i = 0; i < lanes; i++) if (Fallen(i)) Assert.IsFalse(Siege<List<Renderer>>("gates")[i].enabled, "a closed lane still glows");
                        if (Run.HoldActive && Run.BreachMask != 0) Assert.IsFalse(Fallen(LaneOfHold), "ground to hold in a closed lane");
                        Assert.AreEqual(Run.GatesDown == lanes, Run.FinaleFrom > 0);
                        if (breaks.Count > 0)
                        {
                            string[] next = breaks.Peek().Split('.');
                            int lane = next[1] == "x" ? Enumerable.Range(0, lanes).FirstOrDefault(i => Run.GateState(i) == SiegeGateState.Open) : int.Parse(next[1]);
                            // With a part of the wave come and the rest still waiting.
                            if (Run.Wave >= int.Parse(next[0]) && Run.GateState(lane) == SiegeGateState.Open && came > planned / 4)
                            {
                                breaks.Dequeue();
                                int waiting = Queue.Count, let = Queue.Count(s => s.Elite || SiegeTuning.IsBoss(s.Kind));
                                Break(lane);
                                Assert.IsTrue(Fallen(lane));
                                if (Run.GatesDown == lanes)
                                {
                                    Assert.AreEqual(0, Queue.Count);
                                    Assert.AreEqual(Run.Wave + 1, Run.FinaleFrom);
                                    calledOff = waiting - let;
                                }
                                else
                                {
                                    Assert.AreEqual(waiting, Queue.Count, "those still to come take the other lanes");
                                    Assert.AreNotEqual(0, Run.BreachMask);
                                }
                                Look(lane);
                            }
                        }
                    }
                    // Bosses stand until all who came with them are on the field, the last ones for as long as it takes them to call for more.
                    foreach (SiegeEnemy e in SiegeEnemy.All.ToArray())
                    {
                        if (e == null || e.Health.IsDead) continue;
                        if (SiegeTuning.LeadsWave(e.Kind) && Run.Stage == SiegeStage.Wave && (Queue.Count > 0 || Time.time - born[e] < 45f)) continue;
                        Kill(e);
                    }
                    if (Run.Stage == SiegeStage.Wave) paid = Run.GoldEarned(Hero); // what an event pays is not the wave's
                    if (Run.ChoosingPrize) Run.ChoosePrize(0);
                    if (Run.Stage == SiegeStage.Vote && Run.MyVote < 0) Run.CastVote(Run.Wave % Run.VoteOptions.Count);
                    if (Run.Stage == SiegeStage.Boons && Run.Choosing) Run.ChooseBoon(0);
                    if (Run.Stage == SiegeStage.Warmup && !Run.MyReady) Run.ToggleReady();
                    yield return null;
                }
                Settle();
            }
            finally
            {
                SiegeGame.StageChanged -= Started;
                Time.captureDeltaTime = 0f;
            }
            Assert.AreEqual(SiegeStage.GoOn, Run.Stage, "still on wave " + Run.Wave);
            Assert.AreEqual(Run.FinaleBosses, finaleWaves);
            Assert.AreEqual(Run.WonAt, checkedWaves);
            Debug.Log($"[report] {lanes} lanes, gates {plan[1]}, tier {tier}: {seen.Count} enemies over {checkedWaves} waves, {called} called by bosses, by gate {string.Join("/", comeFrom)}, in the finale {string.Join(", ", from)}");
        }
    
        // --- What a player sees ----------------------------------------------------------------------------------------------

        static string Say(string method) => (string)typeof(NetGame).GetMethod(method, Any | BindingFlags.Static).Invoke(null, new object[] { Run });

        // The start of this wave, with all of it still to come.
        IEnumerator IntoWave(int wave)
        {
            KillEverything();
            SetSiege("Wave", wave);
            SetSiege("BreachMask", CallSiege("GatesFor", wave));
            SetSiege("Stage", SiegeStage.Warmup);
            SetSiege("StageEnds", 0f);
            for (int i = 0; i < 5 && Run.Stage != SiegeStage.Wave; i++) yield return null;
            Assert.AreEqual(SiegeStage.Wave, Run.Stage);
            yield return null;
        }

        static GameObject LaneOfScene(int lane) => Object.FindAnyObjectByType<SiegeLanes>().transform.Find(SiegeMap.LaneName(lane)).gameObject;
        static bool Lit(int lane) => LaneOfScene(lane).GetComponentsInChildren<Light>().Any(l => l.enabled);
        static bool Burning(int lane) => LaneOfScene(lane).GetComponentsInChildren<Renderer>().Any(r => r.enabled && r.sharedMaterial.name.StartsWith("SiegeFlame"));
        static bool Barred(int lane) => Run.transform.Find("Closed Lane " + lane).gameObject.activeInHierarchy;

        void AssertLooksClosed(int lane, bool closed)
        {
            string name = SiegeMap.LaneName(lane) + " on wave " + Run.Wave;
            Assert.AreEqual(closed, Barred(lane), name);
            Assert.AreEqual(!closed, Lit(lane), name);
            Assert.AreEqual(!closed, Burning(lane), name);
            string row = (string)typeof(NetGame).GetMethod("GateRowText", Any | BindingFlags.Static).Invoke(null, new object[] { Run, Run.Gates[lane] });
            Assert.AreEqual(closed, row == "CLOSED", name + ": " + row);
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator AClosedLane_IsSaidAndSeen_FromTheFallToTheVictory([Values(1, 2, 3)] int lanes)
        {
            SiegeProfile.Lanes = lanes;
            yield return StartRun();
            Me.Health.Invulnerable = true;
            var heard = new List<KeyValuePair<string, string>>();
            void Heard(string title, string line) => heard.Add(new KeyValuePair<string, string>(title, line));
            SiegeGame.Announced += Heard;
            try
            {
                // Before: what breaking a gate does, in the first break already.
                StringAssert.Contains(lanes == 1 ? "Destroying the gate closes the lane" : "Destroying a gate closes its lane for the rest of the run", Say("GateRulesText"));
                yield return Picture($"{lanes}-before");
                yield return IntoWave(SiegeTuning.BossEvery + 1);
                for (int lane = 0; lane < lanes; lane++)
                {
                    bool last = lane == lanes - 1;
                    StringAssert.Contains(lanes == 1 ? "Destroy the gate to close the lane" : last ? "Destroy the last gate to close its lane" : "Destroy a gate to close its lane for the rest of the run", Say("GateAimText"));
                    AssertLooksClosed(lane, false);
                    heard.Clear();
                    typeof(NetGame).GetField("siegeBanners", Any | BindingFlags.Static).GetValue(null).GetType().GetMethod("Clear").Invoke(
                        typeof(NetGame).GetField("siegeBanners", Any | BindingFlags.Static).GetValue(null), null); // so that this one is in the picture
                    Break(lane);
                    Assert.AreEqual(1, heard.Count);
                    Assert.AreEqual((last && lanes > 1 ? "ALL LANES CLOSED: " : SiegeMap.LaneName(lane) + " CLOSED: ") + SiegeThemes.Name(SiegeThemes.After(lane + 1)).ToUpperInvariant() + " ATTACKS", heard[0].Key);
                    said = heard[0];
                    StringAssert.StartsWith(last ? "The final bosses follow" : "No more enemies come out of it", heard[0].Value);
                    for (int i = 0; i < lanes; i++) AssertLooksClosed(i, i <= lane);
                    yield return Picture($"{lanes}-closed-{lane + 1}", lane);
                }
                StringAssert.StartsWith(lanes == 1 ? "THE LANE IS CLOSED" : "ALL LANES CLOSED", Say("FinaleRiskLine"));
                bool all = true;
                yield return PlayUntil(() =>
                {
                    for (int i = 0; i < lanes; i++) all &= Barred(i) && !Lit(i);
                    return Run.Stage == SiegeStage.Warmup && Run.InFinale;
                });
                yield return Picture($"{lanes}-finale");
                yield return PlayUntil(() =>
                {
                    for (int i = 0; i < lanes; i++) all &= Barred(i) && !Lit(i);
                    return Run.Stage == SiegeStage.GoOn;
                });
                Assert.IsTrue(all, "a closed lane looked open again on the way");

                // Playing on is the one thing that opens them again, and it is announced.
                heard.Clear();
                Run.CastGoOn(SiegeGame.GoOn);
                yield return PlayUntil(() => Run.Stage == SiegeStage.Wave);
                Assert.IsTrue(heard.Exists(h => h.Key == (lanes == 1 ? "THE LANE OPENS AGAIN" : "ALL LANES OPEN AGAIN")));
                Assert.AreEqual((1 << lanes) - 1, Run.BreachMask);
                for (int i = 0; i < lanes; i++)
                {
                    AssertLooksClosed(i, false);
                    Assert.AreEqual(SiegeGateState.Sealed, Run.GateState(i));
                    Break(i);
                    Assert.AreEqual(1f, Run.Gates[i].Health.Normalized, "sealed for good");
                }
            }
            finally { SiegeGame.Announced -= Heard; }
        }

        // The run after one that ended with closed lanes is fought in the same scene.
        [UnityTest, Timeout(120000)]
        public IEnumerator ANewRun_HasEveryLaneOpenAgain()
        {
            yield return StartRun();
            yield return IntoWave(SiegeTuning.BossEvery + 1);
            Break(1);
            AssertLooksClosed(1, true);
            SiegeGame.Begin(true);
            yield return null;
            for (int i = 0; i < SiegeMap.Lanes; i++) AssertLooksClosed(i, false);
        }

        // Clear ground for the largest of them, away from every lane, on each map.
        [UnityTest, Timeout(120000)]
        public IEnumerator FinalBosses_AppearOnClearGround_OutsideEveryLane([Values(1, 2, 3)] int lanes)
        {
            SiegeProfile.Lanes = lanes;
            yield return StartRun();
            Physics.SyncTransforms();
            for (int i = 0; i < SiegeMap.FinalePlaces; i++)
            {
                Vector3 at = SiegeMap.FinalePlace(i);
                Assert.IsTrue(SiegeMap.Inside(at, 2f), at.ToString());
                Assert.Less(at.magnitude, SiegeMap.PlazaRadius);
                Assert.IsEmpty(Physics.OverlapSphere(at + Vector3.up * 1.6f, 1.45f, ~0, QueryTriggerInteraction.Ignore).Select(c => c.name + " " + c.bounds), "something stands at " + at);
                Assert.Greater(Vector3.Distance(at, SiegeMap.Shop), 6f);
                for (int lane = 0; lane < SiegeMap.MaxLanes; lane++) Assert.Greater(Vector3.Distance(at, SiegeLaneClosure.Mouth(lane)), 10f);
            }
        }

        // The keys of the test build, on every map.
        [UnityTest, Timeout(180000)]
        public IEnumerator TheTestStart_LeadsToTheFinale_OnEveryMap([Values(1, 2, 3)] int lanes, [Values(SiegeGame.UsualSkip, SiegeGame.EarlySkip)] int cleared)
        {
            SiegeProfile.Lanes = lanes;
            yield return StartRun();
            Me.Health.Invulnerable = true;
            Run.SkipToFinale(cleared);
            Assert.AreEqual(lanes, Run.GatesDown);
            Assert.AreEqual((1 << lanes) - 1, Run.FallenMask);
            Assert.AreEqual(SiegeTuning.BossesBy(cleared) * SiegeTuning.BoonPicks + lanes * SiegeGateTuning.WardenPicks, Run.MyPicksLeft);
            yield return PlayUntil(() =>
            {
                if (Run.Stage == SiegeStage.Warmup && !Run.MyReady) Run.ToggleReady();
                return Run.Stage == SiegeStage.GoOn;
            });
            Assert.AreEqual(cleared + (cleared == SiegeGame.EarlySkip ? 4 : 2), Run.Wave);
        }

        // --- Pictures: the arena with the HUD over it, for people to look at (Logs/pictures) ---------------------------------

        object controls;
        KeyValuePair<string, string> said; // the last announcement of a closed lane

        // The narrowest screen is 1440 wide at a height of 1080, and the levels panel begins at y 604.
        void AssertItFits()
        {
            if (said.Key != null)
            {
                Assert.Less((float)Call("SiegeWidth", said.Key, 46, true), 1400f, said.Key);
                Assert.Less((float)Call("SiegeWidth", said.Value, 22, false), 1400f, said.Value);
            }
            if (Run.FinaleFrom > 0) return;
            string text = Say("GateRulesText") + (string)typeof(NetGame).GetMethod("FinaleStrengthText", Any | BindingFlags.Static).Invoke(null, new object[] { Run });
            var style = (GUIStyle)Call("SiegeStyle", 16, TextAnchor.UpperLeft, false, true);
            Assert.Less(88f + 28f + 30f * SiegeMap.Lanes + 24f + 2f + 14f + style.CalcHeight(new GUIContent(text), 306f - 26f - 20f), 600f, text);
        }

        // `near`: the lane whose mouth the player stands in front of; -1 to stay where they are.
        IEnumerator Picture(string name, int near = -1)
        {
            Screen.SetResolution(1920, 1080, false);
            if (near >= 0) MovementSim.Place(Me.GetComponent<CharacterController>(), Me.transform, SiegeLaneClosure.Mouth(near) * 0.75f + Vector3.up * 0.1f);
            for (int i = 0; i < 40; i++) yield return null; // the camera follows
            Camera cam = Camera.main;
            var picture = new RenderTexture(Screen.width, Screen.height, 24);
            cam.targetTexture = picture;
            cam.Render();
            RenderTexture before = RenderTexture.active;
            RenderTexture.active = picture;
            GL.PushMatrix();
            GL.LoadPixelMatrix(0, Screen.width, Screen.height, 0);
            Hud(EventType.Layout);
            Hud(EventType.Repaint);
            GL.PopMatrix();
            var copy = new Texture2D(picture.width, picture.height, TextureFormat.RGB24, false);
            copy.ReadPixels(new Rect(0, 0, picture.width, picture.height), 0, 0);
            RenderTexture.active = before;
            cam.targetTexture = null;
            System.IO.Directory.CreateDirectory("Logs/pictures");
            System.IO.File.WriteAllBytes($"Logs/pictures/{name}.png", copy.EncodeToPNG());
            Object.Destroy(copy);
            Object.Destroy(picture);
        }

        // As MenuPageTests does it: one event through what OnGUI draws of a run.
        void Hud(EventType type)
        {
            controls ??= Activator.CreateInstance(typeof(GUIUtility).Assembly.GetType("UnityEngine.ObjectGUIState"), true);
            Event before = Event.current;
            Event.current = new Event { type = type };
            Type utility = typeof(GUIUtility);
            utility.GetMethod("BeginContainer", Any | BindingFlags.Static).Invoke(null, new[] { controls });
            utility.GetMethod("BeginGUI", Any | BindingFlags.Static).Invoke(null, new object[] { 0, typeof(Object).GetMethod("GetEntityId").Invoke(game, null), 1 });
            try
            {
                Call("BuildStyles");
                float scale = Screen.height / 1080f;
                SetField("uiScale", scale);
                GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
                Call("DrawSiege", Screen.width / scale, 1080f);
                if (type == EventType.Repaint) AssertItFits();
            }
            finally
            {
                GUI.matrix = Matrix4x4.identity;
                utility.GetMethod("EndGUI", Any | BindingFlags.Static).Invoke(null, new object[] { 0 });
                utility.GetMethod("EndContainer", Any | BindingFlags.Static).Invoke(null, null);
                Event.current = before;
            }
        }
    }
}
