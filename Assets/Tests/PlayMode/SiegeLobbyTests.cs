using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using Anathema.Net;
using Anathema.Siege;
using NUnit.Framework;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Mode = Anathema.Net.NetGame.GameMode;
using Object = UnityEngine.Object;

namespace Anathema.Tests
{
    // How many players a Siege run is for: the server's rules about it, asked of a real dedicated server in this process. The
    // players are made up: they come through the same calls Netcode makes, but no machine stands behind them.
    public class SiegeLobbyTests
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
        const ulong Ada = 101, Bram = 102, Cato = 103, Dora = 104, Ezra = 105, Finn = 106;

        NetGame game;
        NetworkManager manager;
        int frameRate, vSync;
        readonly List<string> errors = new List<string>();

        object Field(string name) => typeof(NetGame).GetField(name, Any).GetValue(game);
        void SetField(string name, object value)
        {
            FieldInfo f = typeof(NetGame).GetField(name, Any);
            f.SetValue(game, f.FieldType.IsEnum && value is string s ? Enum.Parse(f.FieldType, s) : value);
        }
        object Call(string name, params object[] args) => typeof(NetGame).GetMethod(name, Any).Invoke(game, args);

        string Phase => Field("phase").ToString();
        Mode CurrentMode => (Mode)Field("mode");
        int Size => (int)Field("partySize");
        int Players => (int)Call("UsedSeats");
        bool CanStart => (bool)Call("CanStart");
        int WaitingForASeat => ((ICollection)Field("pendingNames")).Count;

        object SeatOf(ulong client) => ((Array)Field("seats")).GetValue((int)Call("SeatOfClient", client));
        bool IsReady(ulong client) => (bool)SeatOf(client).GetType().GetField("ready").GetValue(SeatOf(client));
        string NameOfSeat(ulong client) => (string)SeatOf(client).GetType().GetField("name").GetValue(SeatOf(client));

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            SiegeProfile.Prefix = SiegeDifficultyRuleTests.TestPrefix; // the player's own progress is never touched
            SiegeProfile.Clear();
            frameRate = Application.targetFrameRate;
            vSync = QualitySettings.vSyncCount;
            errors.Clear();
            Application.logMessageReceived += Heard;
            yield return OpenMenu();
        }

        // Netcode complains whenever the lobby is sent out, since nobody is really connected. Anything else is a failure.
        void Heard(string message, string trace, LogType type)
        {
            if (type != LogType.Log && type != LogType.Warning && !message.Contains("No clients to send the named message")) errors.Add(message);
        }

        IEnumerator OpenMenu()
        {
            SceneManager.LoadScene(NetGame.MenuScene);
            yield return null;
            yield return null;
            game = NetGame.Instance;
            manager = game.GetComponent<NetworkManager>();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Application.logMessageReceived -= Heard;
            SiegeRules.Reset(); // static, so the next test would be played by them
            SiegeProfile.Clear();
            SiegeProfile.Prefix = SiegeProfile.RealPrefix;
            Application.targetFrameRate = frameRate;
            QualitySettings.vSyncCount = vSync;
            if (manager != null) manager.Shutdown();
            yield return null;
            yield return null;
            if (game != null) Object.Destroy(game.gameObject);
            Scene last = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("After lobby " + Time.frameCount));
            yield return SceneManager.UnloadSceneAsync(last);
            CollectionAssert.IsEmpty(errors);
        }

        // --- Made-up players ------------------------------------------------------------------------------------------------

        void StartServer()
        {
            LogAssert.ignoreFailingMessages = true; // see Heard
            Call("StartDedicated", (ushort)0); // whichever port is free
            Assert.IsTrue(manager.IsServer && !manager.IsHost);
            Assert.AreEqual("Lobby", Phase);
        }

        // Why the server turns this connection away, or null when it lets it in.
        string Knock(ulong client, byte[] payload)
        {
            var response = new NetworkManager.ConnectionApprovalResponse();
            Call("Approve", new NetworkManager.ConnectionApprovalRequest { Payload = payload, ClientNetworkId = client }, response);
            Assert.AreEqual(response.Approved, string.IsNullOrEmpty(response.Reason), "turned away without a reason, or let in with one");
            return response.Approved ? null : response.Reason;
        }

        byte[] Payload(bool host, string name, Mode mode = Mode.FreeForAll, int size = 1, int lanes = SiegeRules.DefaultLanes, bool duels = SiegeRules.DefaultDuels) =>
            (byte[])Call("ConnectionPayload", host, name, mode, size, lanes, duels);

        void Sit(ulong client) => Call("OnClientConnected", client);

        void Host(ulong client, Mode mode, int size)
        {
            Assert.IsNull(Knock(client, Payload(true, "Host", mode, size)));
            Sit(client);
        }

        void Join(ulong client)
        {
            Assert.IsNull(Knock(client, Payload(false, "Player " + client)));
            Sit(client);
        }

        void Leave(ulong client) => Call("OnClientDisconnected", client);

        // As the message arrives from that player's machine.
        void Tell(string handler, ulong sender, int value)
        {
            using var writer = new FastBufferWriter(8, Allocator.Temp);
            writer.WriteValueSafe(value);
            using var reader = new FastBufferReader(writer, Allocator.Temp);
            Call(handler, sender, reader);
        }

        void SetSize(ulong sender, int size) => Tell("OnPartyMessage", sender, size);
        void SetLanes(ulong sender, int lanes) => Tell("OnSiegeLanesMessage", sender, lanes);
        void SetDuels(ulong sender, bool duels) => Tell("OnSiegeDuelsMessage", sender, duels ? 1 : 0);
        void SetMode(ulong sender, Mode mode) => Tell("OnModeMessage", sender, (int)mode);

        void Ready(ulong client, bool ready = true)
        {
            using var writer = new FastBufferWriter(8, Allocator.Temp);
            writer.WriteValueSafe(ready);
            using var reader = new FastBufferReader(writer, Allocator.Temp);
            Call("OnReadyMessage", client, reader);
        }

        // --- Opening a lobby ------------------------------------------------------------------------------------------------

        [Test]
        public void Hosting_OpensTheLobbyOnWhatTheHostChose_BeforeAnyoneIsSeated([Values(1, 2, 3, 4, 5)] int size)
        {
            StartServer();
            Assert.IsNull(Knock(Ada, Payload(true, "Ada", Mode.Siege, size)));
            Assert.AreEqual(0, Players);
            Assert.AreEqual(Mode.Siege, CurrentMode);
            Assert.AreEqual(size, Size);
            Sit(Ada);
            Assert.AreEqual("Ada", NameOfSeat(Ada));
            Assert.AreEqual(Mode.Siege, CurrentMode);
            Assert.AreEqual(size, Size);
        }

        [Test]
        public void HostingAnArenaGame_IsNotBoundByTheLastLobby()
        {
            StartServer();
            Host(Ada, Mode.Siege, 2);
            Leave(Ada);
            Assert.AreEqual(0, Players);

            Assert.IsNull(Knock(Bram, Payload(true, "Bram", Mode.Teams)));
            Assert.AreEqual(Mode.Teams, CurrentMode);
            // Nobody is seated yet, and more than a Siege party may already come in.
            Assert.IsNull(Knock(Cato, Payload(false, "Cato")));
            Assert.IsNull(Knock(Dora, Payload(false, "Dora")));
            Assert.IsNull(Knock(105, Payload(false, "Ezra")));
            Sit(Bram);
            Sit(Cato);
            Sit(Dora);
            Sit(105);
            Assert.AreEqual(4, Players);
        }

        [Test]
        public void ANameAndRules_SurviveTheTrip_InAnyAlphabet()
        {
            StartServer();
            Assert.IsNull(Knock(Ada, Payload(true, "Æsir Ødegård 騎", Mode.Siege, 3)));
            Sit(Ada);
            Assert.AreEqual("Æsir Ødegård 騎", NameOfSeat(Ada));
            Assert.AreEqual(3, Size);
        }

        // The last form is what the game sent before a lobby had a party size.
        static IEnumerable<TestCaseData> OddPayloads()
        {
            yield return new TestCaseData(new byte[] { 1 }, "").SetName("Odd payload: intent only");
            yield return new TestCaseData(new byte[] { 1, 0 }, "").SetName("Odd payload: nothing after the name");
            yield return new TestCaseData(new byte[] { 1, 0, 0 }, "").SetName("Odd payload: no size");
            yield return new TestCaseData(new byte[] { 1, (byte)'A', 0, 7, 3 }, "A").SetName("Odd payload: a mode that isn't there");
            yield return new TestCaseData(new byte[] { 1, 0xFF, 0xFE, 0xC0 }, "").SetName("Odd payload: not UTF-8");
            yield return new TestCaseData(new byte[] { 1 }.Concat(Encoding.UTF8.GetBytes("Ada")).ToArray(), "Ada").SetName("Odd payload: from before the party size");
        }

        [TestCaseSource(nameof(OddPayloads))]
        public void AnOddPayload_OpensAnOrdinaryLobby(byte[] payload, string name)
        {
            StartServer();
            SetField("mode", Mode.Siege); // left by the last lobby
            SetField("partySize", 3);
            Assert.IsNull(Knock(Ada, payload));
            Sit(Ada);
            Assert.AreEqual(name, NameOfSeat(Ada));
            Assert.AreEqual(Mode.FreeForAll, CurrentMode);
            Assert.That(Size, Is.InRange(1, SiegeTuning.MaxPlayers));
        }

        [Test]
        public void APayloadWithAnImpossibleSizeOrLength_IsClamped()
        {
            StartServer();
            Assert.IsNull(Knock(Ada, Payload(true, "Ada", Mode.Siege, 200)));
            Assert.AreEqual(SiegeTuning.MaxPlayers, Size);
            Sit(Ada);
            Leave(Ada);
            Assert.IsNull(Knock(Bram, Payload(true, "Bram", Mode.Siege, 0)));
            Assert.AreEqual(1, Size);
            Sit(Bram);
            Leave(Bram);
            Assert.IsNull(Knock(Cato, new byte[] { 1 }.Concat(Enumerable.Repeat((byte)'x', 5000)).ToArray()));
            Sit(Cato);
            Assert.AreEqual(NetGame.MaxNameLength, NameOfSeat(Cato).Length);
        }

        [Test]
        public void JoiningWithNoPayloadAtAll_IsTurnedAwayOrLetInLikeAnyJoiner()
        {
            StartServer();
            Assert.IsNotNull(Knock(Ada, null));
            Assert.IsNotNull(Knock(Ada, new byte[0]));
            Host(Ada, Mode.Siege, 2);
            Assert.IsNull(Knock(Bram, new byte[0]));
        }

        // --- Changing the size ----------------------------------------------------------------------------------------------

        [Test]
        public void TheLeaderChangesTheSize_AndOnlyTheLeader()
        {
            StartServer();
            Host(Ada, Mode.Siege, 2);
            Join(Bram);
            SetSize(Bram, 3);
            Assert.AreEqual(2, Size, "someone else changed it");
            SetSize(Dora, 3);
            Assert.AreEqual(2, Size, "someone who isn't here changed it");
            SetSize(Ada, 3);
            Assert.AreEqual(3, Size);
        }

        [Test]
        public void TheSize_IsClampedToTheRunAndToThePlayersPresent()
        {
            StartServer();
            Host(Ada, Mode.Siege, 2);
            SetSize(Ada, 99);
            Assert.AreEqual(SiegeTuning.MaxPlayers, Size);
            SetSize(Ada, -5);
            Assert.AreEqual(1, Size);
            SetSize(Ada, 2);
            Join(Bram);
            SetSize(Ada, 1);
            Assert.AreEqual(2, Size, "a player who is here was put out");
        }

        [Test]
        public void ChangingTheSize_UnreadiesEveryone_AndChoosingTheSameDoesNot()
        {
            StartServer();
            Host(Ada, Mode.Siege, 3);
            Join(Bram);
            Ready(Ada);
            Ready(Bram);
            SetSize(Ada, 3);
            Assert.IsTrue(IsReady(Ada) && IsReady(Bram));
            SetSize(Ada, 2);
            Assert.IsFalse(IsReady(Ada) || IsReady(Bram));
            Assert.IsFalse(CanStart);
        }

        [Test]
        public void TheSize_CannotBeChangedDuringARunOrInAnArenaMode()
        {
            StartServer();
            Host(Ada, Mode.Siege, 2);
            SetField("phase", "Playing");
            SetSize(Ada, 3);
            Assert.AreEqual(2, Size);
            SetField("phase", "Lobby");
            SetMode(Ada, Mode.Teams);
            SetSize(Ada, 3);
            Assert.AreEqual(2, Size);
        }

        // --- Starting -------------------------------------------------------------------------------------------------------

        [Test]
        public void ARunStarts_WhenExactlyItsPlayersAreHereAndReady([Values(1, 2, 3, 4, 5)] int size)
        {
            StartServer();
            ulong[] players = { Ada, Bram, Cato, Dora, Ezra };
            Host(Ada, Mode.Siege, size);
            for (int i = 0; i < size; i++)
            {
                if (i > 0) Join(players[i]);
                Assert.IsFalse(CanStart, "someone isn't ready");
                Ready(players[i]);
                Assert.AreEqual(i == size - 1, CanStart, $"{i + 1} of {size} here and ready");
            }
            Ready(Ada, false);
            Assert.IsFalse(CanStart);
        }

        [Test]
        public void IfSomeoneDoesNotTurnUp_TheLeaderLowersTheNumberAndStarts()
        {
            StartServer();
            Host(Ada, Mode.Siege, 3);
            Join(Bram);
            Ready(Ada);
            Ready(Bram);
            Assert.IsFalse(CanStart);
            SetSize(Ada, 2);
            Ready(Ada);
            Ready(Bram);
            Assert.IsTrue(CanStart);
        }

        [Test]
        public void ArenaModes_StartAsTheyAlwaysDid()
        {
            StartServer();
            Host(Ada, Mode.FreeForAll, 1);
            Ready(Ada);
            Assert.IsFalse(CanStart, "alone in an arena");
            foreach (ulong client in new[] { Bram, Cato, Dora })
            {
                Join(client);
                Assert.IsFalse(CanStart);
                Ready(client);
                Assert.IsTrue(CanStart);
            }
        }

        // --- Joining --------------------------------------------------------------------------------------------------------

        [Test]
        public void AFullParty_TurnsPlayersAway_AndSaysWhy()
        {
            StartServer();
            Host(Ada, Mode.Siege, 2);
            Join(Bram);
            string reason = Knock(Cato, Payload(false, "Cato"));
            StringAssert.Contains("full", reason);
            StringAssert.Contains("2 players", reason);
            SetSize(Ada, 3);
            Join(Cato);
            Assert.AreEqual(3, Players);
            StringAssert.Contains("3 players", Knock(Dora, Payload(false, "Dora")));
            SetSize(Ada, SiegeTuning.MaxPlayers);
            Join(Dora);
            Join(Ezra);
            Assert.AreEqual(SiegeTuning.MaxPlayers, Players);
            StringAssert.Contains($"up to {SiegeTuning.MaxPlayers}", Knock(Finn, Payload(false, "Finn")));
        }

        [Test]
        public void PlayersOnTheirWayToASeat_CountForTheParty()
        {
            StartServer();
            Assert.IsNull(Knock(Ada, Payload(true, "Ada", Mode.Siege, 2)));
            Assert.IsNull(Knock(Bram, Payload(false, "Bram")));
            Assert.IsNotNull(Knock(Cato, Payload(false, "Cato")), "a third got into a run for two before anyone was seated");
            Sit(Ada);
            Assert.IsNotNull(Knock(Cato, Payload(false, "Cato")));
            Leave(Bram); // gave up while still connecting
            Assert.AreEqual(0, WaitingForASeat);
            Join(Cato);
            Assert.AreEqual(2, Players);
        }

        [Test]
        public void WhoeverArrivesAfterTheSizeWasLowered_GetsNoSeat()
        {
            StartServer();
            Host(Ada, Mode.Siege, 2);
            Assert.IsNull(Knock(Bram, Payload(false, "Bram")));
            SetSize(Ada, 1);
            Sit(Bram);
            Assert.AreEqual(1, Players);
            Assert.AreEqual(0, WaitingForASeat);
        }

        // --- Switching modes ------------------------------------------------------------------------------------------------

        [Test]
        public void SwitchingToSiege_SetsTheSizeToThePlayersPresent([Values(1, 2, 3, 4, 5, 6)] int present)
        {
            StartServer();
            ulong[] players = { Ada, Bram, Cato, Dora, Ezra, Finn };
            Host(Ada, Mode.FreeForAll, 1);
            for (int i = 1; i < present; i++) Join(players[i]);
            SetMode(Ada, Mode.Siege);
            Assert.AreEqual(Mathf.Min(present, SiegeTuning.MaxPlayers), Size);
            for (int i = 0; i < present; i++)
            {
                Assert.IsFalse(IsReady(players[i]));
                Ready(players[i]);
            }
            Assert.AreEqual(present <= SiegeTuning.MaxPlayers, CanStart);

            // One too many: as soon as someone goes, the others can play.
            if (present <= SiegeTuning.MaxPlayers) return;
            Assert.IsNotNull(Knock(107, Payload(false, "Gale")));
            Leave(Bram);
            Assert.IsTrue(CanStart);
        }

        // --- Leaving, and after a run ---------------------------------------------------------------------------------------

        [Test]
        public void LeavingTheLobby_OpensThePlaceAgain_AndPassesTheChoiceOn()
        {
            StartServer();
            Host(Ada, Mode.Siege, 2);
            Join(Bram);
            Ready(Bram);
            Leave(Ada);
            Assert.AreEqual(2, Size);
            Assert.IsFalse(CanStart, "the one left behind set out alone");
            SetSize(Bram, 1);
            Ready(Bram);
            Assert.IsTrue(CanStart);
            SetSize(Bram, 2);
            Join(Cato);
            Assert.AreEqual(2, Players);
        }

        // Whoever dropped out finds their place open, and the leader can go on without them.
        [Test]
        public void AfterARunSomeoneLeft_TheLobbyIsStillForTheSameNumber()
        {
            StartServer();
            Host(Ada, Mode.Siege, 3);
            Join(Bram);
            Join(Cato);
            SetField("phase", "Playing");
            Leave(Bram);
            Assert.AreEqual("Playing", Phase, "the run ended because one of three left");
            Assert.AreEqual(2, Players);
            Assert.IsNotNull(Knock(Bram, Payload(false, "Bram")), "joined in the middle of a run");

            SetField("phase", "Loading");
            Call("OnLoadEventCompleted", NetGame.MenuScene, LoadSceneMode.Single, new List<ulong>(), new List<ulong>());
            Assert.AreEqual("Lobby", Phase);
            Assert.AreEqual(3, Size);
            Ready(Ada);
            Ready(Cato);
            Assert.IsFalse(CanStart);
            SetSize(Ada, 2);
            Ready(Ada);
            Ready(Cato);
            Assert.IsTrue(CanStart);
            SetSize(Ada, 3);
            Join(Bram);
            Assert.AreEqual(3, Players);
        }

        [Test]
        public void WhenTheLastPlayerLeavesARun_TheNextLobbyStartsAfresh()
        {
            StartServer();
            Host(Ada, Mode.Siege, 3);
            Assert.IsNull(Knock(Bram, Payload(false, "Bram"))); // still on the way when it happens
            SetField("phase", "Playing");
            Leave(Ada);
            Assert.AreEqual("Lobby", Phase);
            Assert.AreEqual(0, Players);
            Assert.AreEqual(0, WaitingForASeat);
            Assert.AreEqual(1, Size);
            StringAssert.Contains("No game", Knock(Cato, Payload(false, "Cato")));
            Host(Cato, Mode.Siege, 2);
            Assert.AreEqual(2, Size);
        }

        // --- The game settings ----------------------------------------------------------------------------------------------

        static void AssertRules(int lanes, bool duels, string message = "")
        {
            Assert.AreEqual(lanes, SiegeRules.Lanes, "lanes " + message);
            Assert.AreEqual(duels, SiegeRules.Duels, "duels " + message);
        }

        [Test]
        public void Hosting_OpensTheLobbyOnTheHostsGameSettings([Values(1, 2, 3)] int lanes, [Values(false, true)] bool duels)
        {
            StartServer();
            SiegeRules.Set(lanes == 1 ? 3 : 1, !duels); // left by something else
            Assert.IsNull(Knock(Ada, Payload(true, "Æsir 騎", Mode.Siege, 2, lanes, duels)));
            AssertRules(lanes, duels, "before anyone is seated");
            Sit(Ada);
            Join(Bram);
            AssertRules(lanes, duels, "after someone joined");
            Assert.AreEqual(2, Size);
            Assert.AreEqual("Æsir 騎", NameOfSeat(Ada));
        }

        // What a host might send after its name: the mode, the party size, and then the settings.
        static IEnumerable<TestCaseData> OddSettings()
        {
            const byte siege = (byte)Mode.Siege;
            yield return new TestCaseData(new byte[0], 3, true).SetName("Odd settings: nothing after the name");
            yield return new TestCaseData(new byte[] { siege, 2 }, 3, true).SetName("Odd settings: from before there were any");
            yield return new TestCaseData(new byte[] { siege, 2, 1 }, 1, true).SetName("Odd settings: lanes only");
            yield return new TestCaseData(new byte[] { siege, 2, 0, 0 }, 3, false).SetName("Odd settings: no lanes");
            yield return new TestCaseData(new byte[] { siege, 2, 200, 0 }, 3, false).SetName("Odd settings: too many lanes");
            yield return new TestCaseData(new byte[] { siege, 2, 2, 7 }, 2, true).SetName("Odd settings: duels neither on nor off");
        }

        [TestCaseSource(nameof(OddSettings))]
        public void SettingsThatAreMissingOrSenseless_AreTheDefaults(byte[] rules, int lanes, bool duels)
        {
            StartServer();
            SiegeRules.Set(1, false); // left by the last lobby
            Assert.IsNull(Knock(Ada, new byte[] { 1, (byte)'A', 0 }.Concat(rules).ToArray()));
            AssertRules(lanes, duels);
        }

        [Test]
        public void TheLeaderChangesTheSettings_AndOnlyTheLeader()
        {
            StartServer();
            Host(Ada, Mode.Siege, 2);
            Join(Bram);
            foreach (ulong other in new[] { Bram, Dora }) // Dora isn't here
            {
                SetLanes(other, 1);
                SetDuels(other, false);
                AssertRules(3, true, "changed by someone else");
            }
            SetLanes(Ada, 2);
            AssertRules(2, true);
            SetDuels(Ada, false);
            AssertRules(2, false, "one setting undid the other");
            SetLanes(Ada, 99);
            AssertRules(3, false);
            SetLanes(Ada, -5);
            AssertRules(1, false);

            // Whoever takes over finds them as they were, and may change them.
            Leave(Ada);
            AssertRules(1, false);
            SetLanes(Bram, 2);
            SetDuels(Bram, true);
            AssertRules(2, true);
        }

        [Test]
        public void ChangingASetting_UnreadiesEveryone_AndChoosingTheSameDoesNot([Values(false, true)] bool lanes)
        {
            StartServer();
            Host(Ada, Mode.Siege, 3);
            Join(Bram);
            Ready(Ada);
            Ready(Bram);
            SetLanes(Ada, 3);
            SetDuels(Ada, true);
            Assert.IsTrue(IsReady(Ada) && IsReady(Bram));
            if (lanes) SetLanes(Ada, 2);
            else SetDuels(Ada, false);
            Assert.IsFalse(IsReady(Ada) || IsReady(Bram));
        }

        [Test]
        public void TheSettings_CannotBeChangedDuringARunOrInAnArenaMode()
        {
            StartServer();
            Host(Ada, Mode.Siege, 1);
            SetLanes(Ada, 2);
            foreach (string during in new[] { "Loading", "Playing", "Over" })
            {
                SetField("phase", during);
                SetLanes(Ada, 1);
                SetDuels(Ada, false);
                AssertRules(2, true, during);
            }
            SetField("phase", "Lobby");
            SetMode(Ada, Mode.Teams);
            SetLanes(Ada, 1);
            SetDuels(Ada, false);
            AssertRules(2, true, "in Teams");
        }

        [Test]
        public void AfterARun_TheLobbyKeepsItsSettings_AndANewLobbyDoesNot()
        {
            StartServer();
            Host(Ada, Mode.Siege, 1);
            SetLanes(Ada, 1);
            SetDuels(Ada, false);
            BackInTheMenu();
            AssertRules(1, false);

            SetField("phase", "Playing");
            Leave(Ada); // the last one, so the server starts afresh
            Assert.AreEqual("Lobby", Phase);
            AssertRules(3, true);
            SiegeRules.Set(1, false);
            BackInTheMenu(); // as when the run's scene had to be left first
            AssertRules(3, true, "from the abandoned run");

            Host(Bram, Mode.Siege, 1);
            SetLanes(Bram, 1);
            Leave(Bram); // from the lobby
            Host(Cato, Mode.Siege, 1);
            AssertRules(3, true, "from the last lobby");

            void BackInTheMenu()
            {
                SetField("phase", "Loading");
                Call("OnLoadEventCompleted", NetGame.MenuScene, LoadSceneMode.Single, new List<ulong>(), new List<ulong>());
                Assert.AreEqual("Lobby", Phase);
            }
        }

        // On a player's machine: the settings of a lobby someone else leads are neither saved nor there in the next session.
        [UnityTest]
        public IEnumerator SomeoneElsesSettings_AreGoneWithTheSession()
        {
            SiegeProfile.Lanes = 2;
            SiegeRules.Set(1, false);
            Call("SetSiegeLanes", 1); // leads nothing
            Call("SetSiegeDuels", false);
            Assert.AreEqual(2, SiegeProfile.Lanes);
            Assert.IsTrue(SiegeProfile.Duels);
            Object.Destroy(game.gameObject);
            yield return null;
            yield return OpenMenu();
            AssertRules(3, true);
            Call("StartSolo");
            AssertRules(2, true, "their own");
        }

        [Test]
        public void ASoloPlayersSettings_AreRemembered()
        {
            Call("StartSolo");
            Assert.AreEqual("Lobby", Phase, (string)Field("notice"));
            AssertRules(3, true);
            Call("SetSiegeLanes", 1);
            Call("SetSiegeDuels", false);
            AssertRules(1, false);
            Assert.AreEqual(1, SiegeProfile.Lanes);
            Assert.IsFalse(SiegeProfile.Duels);
            foreach (int senseless in new[] { 50, 0, -50 })
            {
                PlayerPrefs.SetInt(SiegeProfile.Prefix + "Lanes", senseless);
                Assert.AreEqual(3, SiegeProfile.Lanes);
            }
            SiegeProfile.Clear();
            Assert.IsFalse(PlayerPrefs.HasKey(SiegeProfile.Prefix + "Lanes") || PlayerPrefs.HasKey(SiegeProfile.Prefix + "Duels"));
            Assert.IsTrue(SiegeProfile.Duels);
        }

        // The button stands beside READY, or for a party on a narrow screen in the corner above the filters, and touches nothing
        // there. Neither does what is on the panel.
        [Test]
        public void TheSettings_HaveRoom([Values(1920f, 1728f, 1440f)] float width, [Values(false, true)] bool alone)
        {
            SetField("solo", alone);
            var button = (Rect)Call("SiegeSettingsButton", width);
            if (alone || width > 1866f)
            {
                Assert.GreaterOrEqual(button.xMin, 240f, "BACK");
                Assert.LessOrEqual(button.xMax, width * 0.5f - 230f, "READY");
                Assert.GreaterOrEqual(button.width, 240f);
                Assert.GreaterOrEqual(button.yMin, 950f, "the champion's panel and the party");
                Assert.LessOrEqual(button.yMax, 1040f, "what the lobby waits for");
            }
            else
            {
                Assert.GreaterOrEqual(button.xMin, width * 0.5f + 300f, "the line under the title");
                Assert.LessOrEqual(button.xMax, width - 30f);
                Assert.Less(button.yMax, 120f, "the filters");
            }

            var panel = (Rect)Call("SiegeSettingsPanel", width);
            Assert.GreaterOrEqual(panel.xMin, 30f);
            var pieces = new List<Rect> { (Rect)Call("SiegeSettingsClose", width) };
            for (int i = 0; i < 3; i++) pieces.Add((Rect)Call("SiegeSettingOption", width, 0, i, 3));
            for (int i = 0; i < 2; i++) pieces.Add((Rect)Call("SiegeSettingOption", width, 1, i, 2));
            for (int i = 0; i < pieces.Count; i++)
            {
                Assert.IsTrue(panel.Contains(pieces[i].min) && panel.Contains(pieces[i].max), pieces[i].ToString());
                for (int j = 0; j < i; j++) Assert.IsFalse(pieces[i].Overlaps(pieces[j]), pieces[i] + " and " + pieces[j]);
            }
        }

        // --- Alone, and the page --------------------------------------------------------------------------------------------

        [Test]
        public void ASoloRun_IsForOne_WhateverWasChosenBefore()
        {
            SiegeProfile.PartySize = 3;
            Call("StartSolo");
            Assert.AreEqual("Lobby", Phase, (string)Field("notice"));
            Assert.AreEqual(1, Size);
            Call("SetPartySize", 3);
            Assert.AreEqual(1, Size);
            Assert.IsFalse(CanStart);
            Call("SetMyReady", true);
            Assert.IsTrue(CanStart);
            Call("SetMyReady", false);
        }

        [UnityTest]
        public IEnumerator TheChosenSize_IsRemembered_AwayFromThePlayersOwn()
        {
            string real = SiegeProfile.RealPrefix + "PartySize";
            int own = PlayerPrefs.GetInt(real, -7);
            Assert.AreEqual(1, SiegeProfile.PartySize, "alone, until something is chosen");
            Call("ChooseSiegeParty", 3);
            Object.Destroy(game.gameObject);
            yield return null;
            yield return OpenMenu();
            Assert.AreEqual(3, SiegeProfile.PartySize);
            PlayerPrefs.SetInt(SiegeProfile.Prefix + "PartySize", 50);
            Assert.AreEqual(SiegeTuning.MaxPlayers, SiegeProfile.PartySize);
            PlayerPrefs.SetInt(SiegeProfile.Prefix + "PartySize", -50);
            Assert.AreEqual(1, SiegeProfile.PartySize);
            SiegeProfile.Clear();
            Assert.IsFalse(PlayerPrefs.HasKey(SiegeProfile.Prefix + "PartySize"));
            Assert.AreEqual(own, PlayerPrefs.GetInt(real, -7));
        }

        [Test]
        public void TheLobby_SaysWhatItWaitsFor()
        {
            StartServer();
            Host(Ada, Mode.Siege, 3);
            string Status(int seat) => (string)Call("SiegeLobbyStatus", seat, Players);
            StringAssert.Contains("2 more players", Status(0));
            Join(Bram);
            StringAssert.Contains("1 more player ", Status(0));
            Join(Cato);
            Ready(Ada);
            StringAssert.Contains($"Player {Bram} and Player {Cato}", Status(0));
            StringAssert.Contains($"you and Player {Cato}", Status(1));
            Ready(Bram);
            StringAssert.StartsWith("Ready up", Status(2));
            Ready(Cato);
            StringAssert.Contains("starting", Status(2));
        }
    }
}
