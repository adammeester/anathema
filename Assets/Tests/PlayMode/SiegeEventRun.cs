using System.Collections;
using System.Collections.Generic;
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
    // A real solo run (set up as in SiegeRunTests) for the tests of its special events. A solo run is a hosted session, so this
    // covers the server's side of co-op; how it looks to the others needs a joined client.
    public abstract class SiegeEventRun
    {
        protected const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        protected NetGame game;
        protected NetworkManager manager;

        protected object Field(string name) => typeof(NetGame).GetField(name, Any).GetValue(game);
        protected void SetField(string name, object value) => typeof(NetGame).GetField(name, Any).SetValue(game, value);
        protected object Call(string name, params object[] args) => typeof(NetGame).GetMethod(name, Any).Invoke(game, args);
        protected string Phase => Field("phase").ToString();
        protected static void SetSiege(string property, object value) => typeof(SiegeGame).GetProperty(property, Any).SetValue(Run, value);
        protected static T Siege<T>(string field) => (T)typeof(SiegeGame).GetField(field, Any).GetValue(Run);
        protected static object CallSiege(string method, params object[] args) => typeof(SiegeGame).GetMethod(method, Any).Invoke(Run, args);
        protected static SiegeGame Run => SiegeGame.Current;
        protected static NetPlayer Me => NetPlayer.Local;
        protected static SiegeHero Hero => SiegeHero.Of(Me.gameObject);

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            SiegeProfile.Prefix = SiegeDifficultyRuleTests.TestPrefix; // the player's own progress is never touched
            SiegeProfile.Clear();
            SiegeRules.Reset();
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
            Time.maximumDeltaTime = 1f / 3f;
            foreach (NetPlayer friend in friends)
            {
                NetPlayer.All.Remove(friend);
                if (friend != null) Object.Destroy(friend.gameObject);
            }
            friends.Clear();
            SiegeRules.Reset(); // static, so the next test would be played by them
            SiegeProfile.Clear();
            SiegeProfile.Prefix = SiegeProfile.RealPrefix;
            if (manager != null) manager.Shutdown();
            yield return null;
            yield return null;
            if (game != null) Object.Destroy(game.gameObject);
            Scene last = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("After events " + Time.frameCount));
            yield return SceneManager.UnloadSceneAsync(last);
        }

        // From the menu into the first break of a run with this champion.
        protected IEnumerator StartRun(string champion = "Psyker")
        {
            Call("StartSolo");
            Assert.AreEqual("Lobby", Phase, (string)Field("notice"));
            Call("SetMyCharacter", System.Array.FindIndex(CharacterSelectView.Roster, c => c.prefabPath.EndsWith("_" + champion)));
            yield return null;
            Call("SetMyReady", true);
            yield return UntilPlaying();
        }

        // The same with the duels switched off, begun again as RETRY does it, since rules hold from the start of a run.
        protected IEnumerator StartRunWithoutDuels()
        {
            yield return StartRun();
            SiegeRules.Set(SiegeRules.Lanes, false);
            SiegeGame.Begin(true);
            yield return null;
        }

        protected IEnumerator UntilPlaying()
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
            Assert.IsNotNull(Run);
        }

        // Plays on, killing everything that comes, until `done`. Prizes, votes and upgrades are settled with the first card.
        protected IEnumerator PlayUntil(System.Func<bool> done, float realSeconds = 60f, float speed = 20f)
        {
            Time.timeScale = speed;
            for (float end = Time.realtimeSinceStartup + realSeconds; !done() && Time.realtimeSinceStartup < end;)
            {
                Run.Shrine.Set(Run.Shrine.Max);
                KillEverything();
                if (Run.ChoosingPrize) Run.ChoosePrize(0);
                if (Run.Stage == SiegeStage.Vote && Run.MyVote < 0) Run.CastVote(0);
                if (Run.Stage == SiegeStage.Boons && Run.Choosing) Run.ChooseBoon(0);
                yield return null;
            }
            Time.timeScale = 1f;
            Assert.IsTrue(done(), $"still in {Run.Stage} {Run.Event} {Run.EventPhase} on wave {Run.Wave}");
        }

        // Waits without touching anything.
        protected static IEnumerator WaitFor(System.Func<bool> done, float realSeconds = 20f, float speed = 1f)
        {
            Time.timeScale = speed;
            for (float end = Time.realtimeSinceStartup + realSeconds; !done() && Time.realtimeSinceStartup < end;) yield return null;
            Time.timeScale = 1f;
            Assert.IsTrue(done(), $"still in {Run.Stage} {Run.Event} {Run.EventPhase} on wave {Run.Wave}");
        }

        // Clears the field and stands at the end of `wave`, about to go on to the next one.
        protected static void EndOfWave(int wave)
        {
            foreach (SiegeEnemy e in SiegeEnemy.All.ToArray()) if (e != null) Object.DestroyImmediate(e.gameObject);
            Siege<List<SiegeSpawn>>("queue").Clear();
            SetSiege("Wave", wave);
            SetSiege("Stage", SiegeStage.Wave);
        }

        // Holds this event right now, as if the wave before `wave` had just been cleared, up to where its fight begins.
        protected static IEnumerator IntoEvent(SiegeEventKind kind, int wave = 7, int prize = 0)
        {
            EndOfWave(wave);
            CallSiege("HoldEvent", kind);
            Assert.AreEqual(SiegeStage.Event, Run.Stage);
            if (Run.ChoosingPrize) Run.ChoosePrize(prize);
            yield return WaitFor(() => Run.EventFighting, 20f, 8f);
        }

        protected static void KillEverything()
        {
            foreach (SiegeEnemy e in SiegeEnemy.All.ToArray()) if (e != null && !e.Health.IsDead) Kill(e);
        }

        protected static void Kill(SiegeEnemy e) => e.Health.Strike(Hit.Direct(1000000f), Me.gameObject, null, true);

        protected static void Fall(NetPlayer p)
        {
            p.Health.Invulnerable = false;
            p.Health.DamageScale = null;
            p.Health.TakeDamage(100000f, null, true);
        }

        readonly List<NetPlayer> friends = new List<NetPlayer>();

        // Another player who isn't really there: the server only looks at who is in the list.
        protected NetPlayer AddFriend(ulong id)
        {
            GameObject go = Object.Instantiate(Resources.Load<GameObject>("Net/Player_OrkNob"), new Vector3(4f, 0f, 0f), Quaternion.identity);
            go.SetActive(false);
            NetPlayer friend = go.GetComponent<NetPlayer>();
            typeof(NetworkBehaviour).GetProperty("OwnerClientId").SetValue(friend, id);
            NetPlayer.All.Add(friend);
            friends.Add(friend);
            return friend;
        }
    }
}
