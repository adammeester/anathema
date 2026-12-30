using System.Collections;
using System.Reflection;
using Anathema.Abilities.OrkNob;
using Anathema.Combat;
using Anathema.Net;
using Anathema.Upgrades;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Anathema.Tests
{
    // The talent choice through the real match flow, with a host on this machine only: prep, lock-in, the reveal at the
    // round start, and the one-row rule between rounds. What another player's machine is told needs a real second client.
    public class TalentMatchFlowTests
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        const string SavedKey = "Anathema.Talents.OrkNob";

        NetGame game;
        NetworkManager manager;
        NetPlayer nob, psyker;
        int savedBuild;

        object Field(string name) => typeof(NetGame).GetField(name, Any).GetValue(game);
        void SetField(string name, object value) => typeof(NetGame).GetField(name, Any).SetValue(game, value);
        void Call(string name, params object[] args) => typeof(NetGame).GetMethod(name, Any).Invoke(game, args);
        void SetPhase(string name) => SetField("phase", System.Enum.Parse(typeof(NetGame).GetField("phase", Any).FieldType, name));
        string Phase => Field("phase").ToString();

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            savedBuild = PlayerPrefs.GetInt(SavedKey, 0); // locking in remembers the build: put the player's own back after
            SceneManager.LoadScene(NetGame.MenuScene);
            yield return null;
            yield return null;
            game = NetGame.Instance;
            manager = game.GetComponent<NetworkManager>();
            manager.NetworkConfig.ConnectionApproval = false;
            game.GetComponent<UnityTransport>().SetConnectionData("127.0.0.1", 17777, "127.0.0.1");
            Assert.IsTrue(manager.StartHost());
            psyker = Spawn("Psyker", Vector3.right * 6f, 1);
            nob = Spawn("OrkNob", Vector3.zero, 0); // last, so he is the local player
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (savedBuild != 0) PlayerPrefs.SetInt(SavedKey, savedBuild);
            else PlayerPrefs.DeleteKey(SavedKey);
            if (manager != null) manager.Shutdown();
            yield return null;
            yield return null;
            if (game != null) Object.Destroy(game.gameObject);
            Scene menu = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("After talents " + Time.frameCount));
            yield return SceneManager.UnloadSceneAsync(menu);
        }

        NetPlayer Spawn(string champion, Vector3 at, int slot)
        {
            GameObject go = Object.Instantiate(Resources.Load<GameObject>("Net/Player_" + champion), at, Quaternion.identity);
            go.GetComponent<NetworkObject>().SpawnWithOwnership(manager.LocalClientId, true);
            var player = go.GetComponent<NetPlayer>();
            player.ServerSetSlot(slot, slot + 1);
            return player;
        }

        // Skips the waits, not the steps.
        IEnumerator UntilPlaying()
        {
            for (int i = 0; i < 300 && Phase != "Playing"; i++)
            {
                SetField("earliestNextRound", 0f);
                if ((bool)Field("prepLocked")) SetField("prepGoTime", 0f);
                yield return null;
            }
            Assert.AreEqual("Playing", Phase);
            yield return null;
        }

        IEnumerator NextPrep()
        {
            SetField("nextRoundTime", 0f);
            SetPhase("RoundEnd");
            yield return null;
            yield return null;
            Assert.AreEqual("Prep", Phase);
        }

        [UnityTest]
        public IEnumerator BuildsLockIn_StayHiddenUntilTheRound_AndChangeOneRowAtATime()
        {
            TalentTree tree = TalentTrees.For("OrkNob"), hers = TalentTrees.For("Psyker");
            int first = tree.ToMask(new TalentBuild(1, 1, 1, 0));

            Call("StartPrep", true);
            yield return null;
            yield return null;
            var screen = (TalentScreen)Field("talents");
            Assert.IsTrue(screen.IsOpen);
            Assert.AreEqual(0, nob.UpgradeMask);
            nob.SubmitTalents(first);
            yield return null;
            Assert.IsTrue(nob.TalentsLocked);
            Assert.AreEqual(0, nob.UpgradeMask, "published before the round began");
            Assert.AreEqual("Prep", Phase, "went on without the other player");
            nob.SubmitTalents(tree.DefaultMask); // locked: too late
            psyker.SubmitTalents(1 << 30);       // not a build at all
            yield return UntilPlaying();
            Assert.AreEqual(first, nob.UpgradeMask);
            Assert.AreEqual(first, nob.Upgrades.Mask);
            Assert.AreEqual(hers.DefaultMask, psyker.UpgradeMask);
            Assert.AreEqual("Burna", nob.GetComponent<KustomShoota>().DisplayName);
            Assert.IsFalse(screen.IsOpen);
            Assert.AreEqual(nob.Health.Max, nob.Health.Current, 0.01f);

            // Two rows at once is refused: he keeps what he had. She changes one.
            yield return NextPrep();
            Assert.IsFalse(nob.TalentsLocked);
            Assert.AreEqual(first, nob.UpgradeMask, "the last round's build stays public");
            Assert.AreEqual(first, screen.DraftMask, "the screen starts from the build being played");
            nob.SubmitTalents(tree.ToMask(new TalentBuild(1, 1, 2, 2)));
            TalentBuild d = hers.Default;
            int changed = hers.ToMask(new TalentBuild(d.Root, d.Talent, (d.Row3 + 1) % hers.Row3.Length, d.Row4));
            psyker.SubmitTalents(changed);
            yield return UntilPlaying();
            Assert.AreEqual(first, nob.UpgradeMask);
            Assert.AreEqual(changed, psyker.UpgradeMask);
            Assert.AreEqual(1, hers.NewCards(psyker.PreviousMask, psyker.UpgradeMask).Count);

            // Nobody answers: the clock runs out, and everyone keeps their build.
            yield return NextPrep();
            SetField("countdownEnd", 0f);
            yield return UntilPlaying();
            Assert.AreEqual(first, nob.UpgradeMask);
            Assert.AreEqual(changed, psyker.UpgradeMask);
        }

        // Siege is played with the base kit: its run goes straight to the countdown, and no build is taken.
        [UnityTest]
        public IEnumerator Siege_OffersNoTalents()
        {
            SetField("mode", NetGame.GameMode.Siege);
            Call("StartPrep", true);
            yield return null;
            yield return null;
            Assert.AreEqual("Prep", Phase);
            Assert.IsTrue((bool)Field("prepLocked"));
            Assert.IsFalse(((TalentScreen)Field("talents")).IsOpen);
            Assert.IsFalse(NetGame.TalentsInPlay);
            nob.SubmitTalents(TalentTrees.For("OrkNob").DefaultMask);
            yield return null;
            Assert.IsFalse(nob.TalentsLocked);
            Assert.AreEqual(0, nob.UpgradeMask);
        }

        [UnityTest]
        public IEnumerator Rematch_StartsFromAWholeBuildAgain()
        {
            TalentTree tree = TalentTrees.For("OrkNob");
            int first = tree.ToMask(new TalentBuild(0, 0, 0, 0)), second = tree.ToMask(new TalentBuild(2, 1, 2, 2));
            Call("StartPrep", true);
            yield return null;
            nob.SubmitTalents(first);
            psyker.SubmitTalents(0);
            yield return UntilPlaying();
            Assert.AreEqual(first, nob.UpgradeMask);

            Call("StartRematch");
            yield return null;
            yield return null;
            Assert.AreEqual("Prep", Phase);
            Assert.AreEqual(0, nob.UpgradeMask);
            nob.SubmitTalents(second);
            psyker.SubmitTalents(0);
            yield return UntilPlaying();
            Assert.AreEqual(second, nob.UpgradeMask);
        }
    }
}
