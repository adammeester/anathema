using System.Collections;
using System.Collections.Generic;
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

namespace Anathema.Tests
{
    // Siege played alone through the real flow: menu, champion select, the run and a retry. A solo run is a hosted
    // session, so this covers the server's side of co-op too; what a second machine is shown needs a real client.
    public class SiegeRunTests
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        NetGame game;
        NetworkManager manager;

        object Field(string name) => typeof(NetGame).GetField(name, Any).GetValue(game);
        void SetField(string name, object value) => typeof(NetGame).GetField(name, Any).SetValue(game, value);
        void Call(string name, params object[] args) => typeof(NetGame).GetMethod(name, Any).Invoke(game, args);
        string Phase => Field("phase").ToString();
        static string KeyOf(CharacterSelectView.CharacterInfo info) => info.prefabPath.Substring(info.prefabPath.LastIndexOf('_') + 1);

        static void SetSiege(string property, object value) =>
            typeof(SiegeGame).GetProperty(property, Any).SetValue(SiegeGame.Current, value);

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
            SceneManager.SetActiveScene(SceneManager.CreateScene("After siege " + Time.frameCount));
            yield return SceneManager.UnloadSceneAsync(last);
        }

        // From the menu into the first wave's countdown, skipping the waits but none of the steps.
        IEnumerator StartRun(string champion)
        {
            Call("StartSolo");
            Assert.AreEqual("Lobby", Phase, (string)Field("notice"));
            int index = System.Array.FindIndex(CharacterSelectView.Roster, c => KeyOf(c) == champion);
            Assert.GreaterOrEqual(index, 0);
            Call("SetMyCharacter", index);
            yield return null;
            Call("SetMyReady", true);
            yield return UntilPlaying();
        }

        IEnumerator UntilPlaying()
        {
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
            Assert.IsNotNull(SiegeGame.Current);
        }

        static void KillEverything()
        {
            foreach (SiegeEnemy e in SiegeEnemy.All.ToArray())
                if (e != null && !e.Health.IsDead) e.Health.Strike(Hit.Direct(100000f), NetPlayer.Local.gameObject, null, true);
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator SoloRun_FromTheMenuToVictory_ThenRetry()
        {
            yield return StartRun("OrkNob");
            SiegeGame run = SiegeGame.Current;
            Assert.AreEqual(1, NetPlayer.All.Count);
            Assert.AreEqual(SiegeTuning.PlayerTeam, NetPlayer.Local.Health.Team);
            Assert.IsFalse(FogOfWar.Enabled);

            Time.timeScale = 20f;
            var stages = new HashSet<SiegeStage>();
            var bosses = new HashSet<SiegeEnemyKind>();
            int picks = 0;
            for (float end = Time.realtimeSinceStartup + 200f; !run.Finished && Time.realtimeSinceStartup < end;)
            {
                stages.Add(run.Stage);
                NetPlayer.Local.Health.Invulnerable = true;
                if (run.Boss != null) bosses.Add(run.Boss.Kind);
                run.Shrine.Set(run.Shrine.Max); // this test is about the flow, not about holding the line
                KillEverything();
                if (run.Stage == SiegeStage.Boons && run.Choosing)
                {
                    Assert.AreEqual(run.MyOffers.Length, new HashSet<int>(run.MyOffers).Count, "the same card twice");
                    run.ChooseBoon(picks % run.MyOffers.Length);
                    picks++;
                }
                if (run.Stage == SiegeStage.Vote && run.MyVote < 0) run.CastVote(run.Wave % run.VoteOptions.Count);
                yield return null;
            }
            Assert.AreEqual(SiegeStage.Won, run.Stage);
            Assert.AreEqual(SiegeTuning.WaveCount, run.Result.WavesCleared);
            Assert.AreEqual(3, bosses.Count);
            Assert.GreaterOrEqual(picks, SiegeTuning.WaveCount - 1);
            Assert.IsTrue(stages.Contains(SiegeStage.Vote));
            Assert.AreEqual("Over", Phase);

            Time.timeScale = 1f;
            Call("ChooseRematch");
            Assert.IsNull(SiegeGame.Current, "the last run is still standing");
            Assert.IsTrue(FogOfWar.Enabled);
            yield return UntilPlaying();
            Assert.AreEqual(1, SiegeGame.Current.Wave);
            Assert.AreEqual(1f, SiegeGame.Current.Shrine.Normalized, 0.001f);
            Assert.IsFalse(NetPlayer.Local.Health.IsDead);
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator LeftAlone_ThePlayerFallsAndReturns_AndTheShrineFalls()
        {
            yield return StartRun("Psyker");
            SiegeGame run = SiegeGame.Current;
            Time.timeScale = 8f;
            bool fell = false, returned = false;
            float started = Time.time;
            while (!run.Finished && Time.time - started < 900f)
            {
                if (NetPlayer.Local.Health.IsDead) fell = true;
                else if (fell) returned = true;
                yield return null;
            }
            Debug.Log($"Undefended: wave {run.Wave}, {Time.time - started:0} s, stage {run.Stage}, shrine {run.Shrine.Normalized:P0}, deaths {run.MyDeaths}");
            Assert.AreEqual(SiegeStage.Lost, run.Stage);
            Assert.IsTrue(fell, "nothing ever killed a player standing still");
            Assert.IsTrue(returned, "the fallen player never came back");
        }

        static string[] Champions => System.Array.ConvertAll(CharacterSelectView.Roster, KeyOf);

        // Champions were written to fight each other: siege enemies have no NetPlayer, controller or energy.
        [UnityTest, Timeout(120000)]
        public IEnumerator Champion_CanHurtEnemies_WithoutErrors([ValueSource(nameof(Champions))] string champion)
        {
            yield return StartRun(champion);
            SiegeGame run = SiegeGame.Current;
            SetSiege("StageEnds", float.MaxValue); // stay in the first countdown: only this test's enemies
            Time.timeScale = 4f;

            GameObject go = NetPlayer.Local.gameObject;
            var start = new Vector3(0f, 0.1f, -8f);
            Vector3 ahead = Vector3.back;
            // Aim is the mouse seen through the camera, which means nothing in a headless run: hold it on the first enemy.
            var aim = go.GetComponent<MouseAim>();
            aim.enabled = false;

            // Everything that goes wrong is collected and named, instead of the first error ending the test.
            var problems = new List<string>();
            string doing = "spawning";
            Application.LogCallback log = (message, stack, type) =>
            {
                if (type == LogType.Log || type == LogType.Warning || problems.Count > 20) return;
                string line = doing + ": " + message + " " + stack.Split('\n')[0];
                if (!problems.Contains(line)) problems.Add(line);
            };
            LogAssert.ignoreFailingMessages = true;
            Application.logMessageReceived += log;
            bool hurt = false;
            try
            {
                foreach (Ability ability in go.GetComponents<Ability>())
                    foreach (bool ex in new[] { false, true })
                    {
                        if (ability == null) continue;
                        doing = ability.GetType().Name + (ex ? " EX" : "");
                        go.GetComponent<Health>().ResetHealth();
                        var controller = go.GetComponent<CharacterController>();
                        if (controller != null) controller.enabled = false;
                        go.transform.SetPositionAndRotation(start, Quaternion.LookRotation(ahead));
                        if (controller != null) controller.enabled = true;
                        typeof(MouseAim).GetProperty("AimDirection").SetValue(aim, ahead);
                        typeof(MouseAim).GetProperty("AimPoint").SetValue(aim, start + ahead * 1.8f);
                        Physics.SyncTransforms();
                        // One of each kind in reach, twice over, the first of them dead ahead.
                        var targets = new List<SiegeEnemy>();
                        for (int i = 0; i < 6; i++)
                            targets.Add(run.SpawnEnemy((SiegeEnemyKind)(i % 3), false, start + Quaternion.Euler(0f, i * 60f, 0f) * ahead * 1.8f));
                        ability.ReplayActivate(ex);
                        for (float until = Time.time + 1.5f; Time.time < until;)
                        {
                            foreach (SiegeEnemy e in targets)
                                if (e != null && e.Health.Current < e.Health.Max) hurt = true;
                            yield return null;
                        }
                        ability.ReplayCancel();
                        KillEverything();
                        yield return null;
                        foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
                            if (!(t.position.sqrMagnitude < 1e6f)) problems.Add(doing + ": " + t.name + " ended up at " + t.position);
                    }
            }
            finally
            {
                Application.logMessageReceived -= log;
                LogAssert.ignoreFailingMessages = false;
            }
            Assert.IsEmpty(problems, string.Join("\n", problems));
            Assert.IsTrue(hurt, "never hurt an enemy");
        }

        [UnityTest]
        public IEnumerator StunInterruptsAnAttack_AndAMissedBlowLeavesNoMark()
        {
            yield return StartRun("Psyker"); // the Nob's passive would spread part of the blow over time
            SiegeGame run = SiegeGame.Current;
            SetSiege("StageEnds", float.MaxValue);
            SiegeEnemy brute = run.SpawnEnemy(SiegeEnemyKind.Brute, false, new Vector3(12f, 0f, 12f));
            NetPlayer me = NetPlayer.Local;
            float before = me.Health.Current;
            brute.Begin(new SiegeAttack { Spec = HazardSpec.Circle(me.transform.position, 2f, 0.4f), Damage = 20f });
            Assert.IsTrue(brute.Attacking);
            Stunned.Apply(brute.gameObject, 1f);
            yield return new WaitForSeconds(0.7f);
            Assert.IsFalse(brute.Attacking);
            Assert.AreEqual(before, me.Health.Current, 0.01f, "an interrupted attack still landed");

            yield return new WaitForSeconds(1.2f);
            brute.Begin(new SiegeAttack { Spec = HazardSpec.Circle(me.transform.position, 2f, 0.2f), Damage = 20f });
            yield return new WaitForSeconds(0.4f);
            Assert.AreEqual(before - 20f, me.Health.Current, 0.5f);
        }
    }
}
