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

namespace Anathema.Tests
{
    // The account: what runs pay it, its levels, and what it keeps. No session needed.
    public class SiegeAccountTests
    {
        static readonly string TestPrefix = SiegeDifficultyRuleTests.TestPrefix;

        string real; // the player's own account, before the test

        static string RealAccount => PlayerPrefs.GetString(SiegeProfile.RealPrefix + "Account", "none");
        static SiegeRunResult Lost(int wave, int tier = 0) =>
            new SiegeRunResult { WavesCleared = wave - 1, BossesKilled = SiegeTuning.BossesBy(wave - 1), Players = 1, Champion = "Psyker", Tier = tier };
        static SiegeRunResult Won(string champion = "Psyker", int tier = 0) =>
            new SiegeRunResult { Won = true, WavesCleared = SiegeTuning.WaveCount, BossesKilled = 3, Players = 1, Champion = champion, Tier = tier };
        static int Pay(SiegeRunResult run, bool firstWin = false) => SiegeAccountRewards.Total(SiegeAccountRewards.Itemise(run, firstWin));

        // Makes the account be read from the save again, as when the game starts.
        static void Reload()
        {
            SiegeProfile.Prefix = TestPrefix + "Other.";
            Assert.AreEqual(0, PlayerAccount.Xp);
            SiegeProfile.Prefix = TestPrefix;
        }

        static void Damage(string save)
        {
            PlayerPrefs.SetString(TestPrefix + "Account", save);
            Reload();
        }

        [SetUp]
        public void SetUp()
        {
            real = RealAccount;
            SiegeProfile.Prefix = TestPrefix; // the player's own progress is never touched
            SiegeProfile.Clear();
        }

        [TearDown]
        public void TearDown()
        {
            SiegeProfile.Clear();
            SiegeProfile.Prefix = SiegeProfile.RealPrefix;
            Assert.AreEqual(real, RealAccount, "a test wrote to the player's own account");
        }

        // --- What a run pays ------------------------------------------------------------------------------------------------

        // The amounts the passives are priced against.
        [Test]
        public void Pay_IsWhatPassivesArePricedFor()
        {
            Assert.AreEqual(100, Pay(Won()));
            Assert.AreEqual(38, Pay(Lost(8)));
            Assert.AreEqual(8, Pay(Lost(3)));
            Assert.AreEqual(0, Pay(Lost(1)));
        }

        [Test]
        public void Pay_RisesWithEveryWave_AlsoPastTheLast()
        {
            for (int wave = 1; wave < 60; wave++) Assert.Greater(Pay(Lost(wave + 1)), Pay(Lost(wave)), "wave " + wave);

            // Staying in the run is worth more than leaving it for a new one, before the last wave and after it.
            float full = Pay(Won()) / (float)SiegeTuning.WaveCount;
            for (int wave = 1; wave < SiegeTuning.BossEvery; wave++) Assert.Less(Pay(Lost(wave + 1)) / (float)wave, full);
            int five = SiegeTuning.WaveCount + SiegeTuning.BossEvery;
            Assert.GreaterOrEqual((Pay(Lost(five + 1)) - Pay(Lost(SiegeTuning.WaveCount + 1))) / (float)SiegeTuning.BossEvery, full);
        }

        // However many waves were cleared: only the final bosses' fall wins a run. Going on after that doesn't take it back.
        [Test]
        public void Victory_IsPaid_OnlyForARunThatWasWon()
        {
            SiegeRunResult run = Lost(SiegeTuning.WaveCount + 3);
            Assert.AreEqual(Pay(Won()) - SiegeAccountRewards.Victory + 2 * SiegeAccountRewards.WaveBeyond, Pay(run));
            run.Won = true;
            Assert.AreEqual(Pay(Won()) + 2 * SiegeAccountRewards.WaveBeyond, Pay(run));
        }

        [Test]
        public void Pay_CountsCursesAndDifficulty_ButNotPlayers()
        {
            SiegeRunResult run = Won();
            run.Curses = 2;
            Assert.AreEqual(Mathf.RoundToInt(100 * (1f + 2f * SiegeAccountRewards.CurseShare)), Pay(run));
            run.Players = 3;
            Assert.AreEqual(120, Pay(run));
            for (int tier = 0; tier <= 3; tier++)
            {
                run.Tier = tier;
                Assert.AreEqual(120f * SiegeDifficulty.AccountScale(tier), Pay(run), 0.51f, "tier " + tier);
                Assert.AreEqual(Pay(run) + SiegeAccountRewards.FirstWin, Pay(run, true), "the first win is the same on every tier");
            }
        }

        [Test]
        public void Lines_NameOnlyWhatWasDone()
        {
            Assert.IsEmpty(SiegeAccountRewards.Itemise(Lost(1), false));
            CollectionAssert.AreEqual(new[] { "1 wave cleared" }, SiegeAccountRewards.Itemise(Lost(2), false).Select(l => l.Label));
            CollectionAssert.AreEqual(new[] { "7 waves cleared", "1 boss defeated" }, SiegeAccountRewards.Itemise(Lost(8), false).Select(l => l.Label));
            SiegeRunResult run = Lost(SiegeTuning.WaveCount + 3);
            run.Won = true;
            run.Curses = 1;
            CollectionAssert.AreEqual(new[] { "15 waves cleared", "2 waves past 15", "3 bosses defeated", "Victory", "1 curse (+10%)", "First win with this champion" },
                SiegeAccountRewards.Itemise(run, true).Select(l => l.Label));
        }

        // --- Paying it ------------------------------------------------------------------------------------------------------

        [Test]
        public void ARun_PaysWaveByWave_WhatItWouldPayAtOnce_AndNothingTwice()
        {
            var run = new SiegeAccountRun();
            run.Settle(Lost(1));
            Assert.AreEqual(0, PlayerAccount.Xp);
            for (int wave = 2; wave <= SiegeTuning.WaveCount; wave++)
                for (int again = 0; again < 3; again++)
                {
                    run.Settle(Lost(wave));
                    Assert.AreEqual(Pay(Lost(wave)), run.Sigils);
                    Assert.AreEqual(run.Sigils * SiegeAccountRewards.XpPerSigil, PlayerAccount.Xp);
                }
            for (int again = 0; again < 3; again++) run.Settle(Won());
            Assert.AreEqual(Pay(Won(), true), run.Sigils);
            Assert.AreEqual(run.Sigils, SiegeAccountRewards.Total(run.Lines.ToList()));
            Assert.AreEqual(run.Xp, PlayerAccount.Xp);
            Assert.AreEqual(0, run.XpBefore);

            int levels = SiegeAccountLevels.LevelOf(PlayerAccount.Xp) - 1;
            Assert.Greater(levels, 0);
            Assert.AreEqual(levels, run.LevelsGained);
            Assert.AreEqual(run.Sigils + levels * SiegeAccountLevels.Sigils, PlayerAccount.Balance);
        }

        [Test]
        public void TheFirstWin_PaysOnceForEachChampion()
        {
            Assert.AreEqual(150, Paid(Won("Psyker")));
            Assert.AreEqual(100, Paid(Won("Psyker")));
            Assert.AreEqual(38, Paid(Lost(8)));
            Assert.AreEqual(150, Paid(Won("OrkNob")));
            Assert.AreEqual(100, Paid(Won("")), "nobody to note it for");
            Assert.IsTrue(PlayerAccount.HasWon("Psyker"));
            Assert.IsFalse(PlayerAccount.HasWon("GreyKnight"));

            static int Paid(SiegeRunResult result)
            {
                var run = new SiegeAccountRun();
                run.Settle(result);
                return run.Sigils;
            }
        }

        // What keeps a run that is still going when a test ends away from the player's own account.
        [Test]
        public void ARun_PaysOnlyTheAccountItBeganWith()
        {
            var run = new SiegeAccountRun();
            run.Settle(Lost(3));
            SiegeProfile.Prefix = TestPrefix + "Other.";
            run.Settle(Won());
            Assert.AreEqual(0, PlayerAccount.Xp);
            Assert.IsFalse(PlayerAccount.HasWon("Psyker"));
            SiegeProfile.Prefix = TestPrefix;
            Assert.AreEqual(Pay(Lost(3)), PlayerAccount.Balance);
        }

        // --- Levels ---------------------------------------------------------------------------------------------------------

        [Test]
        public void Levels_ComeQuicklyAtFirst_ThenSettle_AndNeverEnd()
        {
            int win = Pay(Won()) * SiegeAccountRewards.XpPerSigil;
            Assert.AreEqual(1, SiegeAccountLevels.LevelOf(0));
            Assert.GreaterOrEqual(SiegeAccountLevels.LevelOf(Pay(Lost(8)) * SiegeAccountRewards.XpPerSigil), 2, "a first run that gets past a boss gives a level");
            Assert.That(SiegeAccountLevels.LevelOf(7 * win), Is.InRange(9, 12));
            Assert.That(SiegeAccountLevels.LevelOf(100 * win), Is.InRange(50, 70));
            Assert.AreEqual(2 * win, SiegeAccountLevels.Cost(200));

            int total = 0;
            for (int level = 1; level < 60; level++)
            {
                Assert.AreEqual(level, SiegeAccountLevels.LevelOf(total));
                Assert.AreEqual(0, SiegeAccountLevels.Into(total));
                int cost = SiegeAccountLevels.Cost(level);
                Assert.GreaterOrEqual(SiegeAccountLevels.Cost(level + 1), cost);
                Assert.AreEqual(level, SiegeAccountLevels.LevelOf(total + cost - 1));
                Assert.AreEqual(cost - 1, SiegeAccountLevels.Into(total + cost - 1));
                total += cost;
            }
            int most = SiegeAccountLevels.LevelOf(int.MaxValue);
            Assert.Greater(most, 1000);
            Assert.Less(SiegeAccountLevels.Into(int.MaxValue), SiegeAccountLevels.Cost(most));
        }

        // --- The save -------------------------------------------------------------------------------------------------------

        [Test]
        public void TheAccount_IsKept()
        {
            PlayerAccount.Earn(1234, 200);
            Assert.IsTrue(PlayerAccount.TryUnlock("Psyker", 3, 60));
            PlayerAccount.SetEquipped("Psyker", new[] { 3 });
            Assert.IsTrue(PlayerAccount.RecordWin("OrkNob"));
            Assert.IsFalse(PlayerAccount.RecordWin("OrkNob"));
            Reload();
            Assert.AreEqual(1234, PlayerAccount.Xp);
            Assert.AreEqual(140, PlayerAccount.Balance);
            Assert.IsTrue(PlayerAccount.Owns("Psyker", 3));
            CollectionAssert.AreEqual(new[] { 3 }, PlayerAccount.Equipped("Psyker"));
            Assert.IsTrue(PlayerAccount.HasWon("OrkNob"));
            Assert.IsFalse(PlayerAccount.HasWon("Psyker"));
            SiegeProfile.Clear();
            Assert.AreEqual(0, PlayerAccount.Xp);
            Assert.IsFalse(PlayerAccount.HasWon("OrkNob"));
        }

        [Test]
        public void Unlocking_CostsItsPriceOnce_AndCountsForOneChampion()
        {
            Assert.IsFalse(PlayerAccount.TryUnlock("Psyker", 1, 60), "nothing to pay with");
            PlayerAccount.Earn(0, 100);
            Assert.IsFalse(PlayerAccount.TryUnlock("Psyker", 1, 101));
            Assert.IsFalse(PlayerAccount.TryUnlock("Psyker", 1, -1));
            Assert.IsFalse(PlayerAccount.TryUnlock("", 1, 10));
            Assert.IsFalse(PlayerAccount.TryUnlock(null, 1, 10));
            Assert.AreEqual(100, PlayerAccount.Balance);
            Assert.IsTrue(PlayerAccount.TryUnlock("Psyker", 1, 60));
            Assert.IsFalse(PlayerAccount.TryUnlock("Psyker", 1, 10), "bought twice");
            Assert.AreEqual(40, PlayerAccount.Balance);
            Assert.IsTrue(PlayerAccount.Owns("Psyker", 1));
            Assert.IsFalse(PlayerAccount.Owns("OrkNob", 1));
            Assert.IsEmpty(PlayerAccount.Owned("OrkNob"));
        }

        [Test]
        public void Equipping_TakesOnlyWhatThatChampionOwns_EachOnce()
        {
            PlayerAccount.Earn(0, 100);
            PlayerAccount.TryUnlock("Psyker", 1, 10);
            PlayerAccount.TryUnlock("Psyker", 2, 10);
            PlayerAccount.TryUnlock("OrkNob", 5, 10);
            PlayerAccount.SetEquipped("Psyker", new[] { 2, 5, 2, 1, 99 });
            CollectionAssert.AreEqual(new[] { 2, 1 }, PlayerAccount.Equipped("Psyker"));
            Assert.IsEmpty(PlayerAccount.Equipped("OrkNob"));
            PlayerAccount.SetEquipped("Psyker", new int[0]);
            Assert.IsEmpty(PlayerAccount.Equipped("Psyker"));
            CollectionAssert.AreEqual(new[] { 1, 2 }, PlayerAccount.Owned("Psyker"));
        }

        [Test]
        public void ADamagedSave_CountsAsNotThere()
        {
            foreach (string save in new[] { "", "not a save", "{\"xp\":", "[]", "{\"champions\":7}" })
            {
                Damage(save);
                LogAssert.ignoreFailingMessages = true;
                Assert.AreEqual(0, PlayerAccount.Xp, save);
                Assert.AreEqual(0, PlayerAccount.Balance, save);
                Assert.IsFalse(PlayerAccount.HasWon("Psyker"), save);
            }

            Damage("{\"xp\":-50,\"balance\":-7,\"champions\":[{\"owned\":[1]},{\"key\":\"Psyker\",\"owned\":[1],\"equipped\":[1,2]},{\"key\":\"OrkNob\"}]}");
            Assert.AreEqual(0, PlayerAccount.Xp);
            Assert.AreEqual(0, PlayerAccount.Balance);
            CollectionAssert.AreEqual(new[] { 1 }, PlayerAccount.Equipped("Psyker"), "equipped without owning it");
            Assert.IsEmpty(PlayerAccount.Owned("OrkNob"));

            // It can be used again, and a total at its limit stays there.
            Damage("{\"xp\":2147483000,\"balance\":2147483000}");
            PlayerAccount.Earn(1000, 1000);
            Assert.AreEqual(int.MaxValue, PlayerAccount.Xp);
            Assert.AreEqual(int.MaxValue, PlayerAccount.Balance);
        }
    }

    // The account over real solo runs: defeat, victory, a retry and leaving. What another machine is paid is covered up to
    // the state message it gets; the way there needs a real client.
    public class SiegeAccountRunTests
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;

        NetGame game;
        string real;

        object Field(string name) => typeof(NetGame).GetField(name, Any).GetValue(game);
        void SetField(string name, object value) => typeof(NetGame).GetField(name, Any).SetValue(game, value);
        void Call(string name, params object[] args) => typeof(NetGame).GetMethod(name, Any).Invoke(game, args);
        string Phase => Field("phase").ToString();
        static string RealAccount => PlayerPrefs.GetString(SiegeProfile.RealPrefix + "Account", "none");
        static SiegeGame Run => SiegeGame.Current;
        static void SetSiege(string property, object value) => typeof(SiegeGame).GetProperty(property, Any).SetValue(Run, value);
        static void Finish(bool won) => typeof(SiegeGame).GetMethod("Finish", Any).Invoke(Run, new object[] { won });

        // What an account that was empty holds after runs that paid this much together.
        static int WithLevels(int sigils) =>
            sigils + (SiegeAccountLevels.LevelOf(sigils * SiegeAccountRewards.XpPerSigil) - 1) * SiegeAccountLevels.Sigils;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            real = RealAccount;
            SiegeProfile.Prefix = SiegeDifficultyRuleTests.TestPrefix; // the player's own progress is never touched
            SiegeProfile.Clear();
            SceneManager.LoadScene(NetGame.MenuScene);
            yield return null;
            yield return null;
            game = NetGame.Instance;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            SiegeProfile.Clear();
            SiegeProfile.Prefix = SiegeProfile.RealPrefix;
            if (game != null) game.GetComponent<NetworkManager>().Shutdown();
            yield return null;
            yield return null;
            if (game != null) Object.Destroy(game.gameObject);
            Scene last = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("After siege account " + Time.frameCount));
            yield return SceneManager.UnloadSceneAsync(last);
            Assert.AreEqual(real, RealAccount, "a test wrote to the player's own account");
        }

        IEnumerator StartRun()
        {
            Call("StartSolo");
            Assert.AreEqual("Lobby", Phase, (string)Field("notice"));
            Call("SetMyCharacter", System.Array.FindIndex(CharacterSelectView.Roster, c => c.prefabPath.EndsWith("_Psyker")));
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
            Assert.IsNotNull(Run);
        }

        // Fights the wave of this number, and no further than the end of it.
        IEnumerator ClearWave(int wave)
        {
            SetSiege("Wave", wave);
            SetSiege("StageEnds", 0f);
            Time.timeScale = 20f;
            for (float end = Time.realtimeSinceStartup + 60f; (Run.Stage == SiegeStage.Warmup || Run.Stage == SiegeStage.Wave) && Run.Wave == wave && Time.realtimeSinceStartup < end;)
            {
                NetPlayer.Local.Health.Invulnerable = true;
                Run.Shrine.Set(Run.Shrine.Max);
                foreach (SiegeEnemy e in SiegeEnemy.All.ToArray())
                    if (e != null && !e.Health.IsDead) e.Health.Strike(Hit.Direct(100000f), NetPlayer.Local.gameObject, null, true);
                yield return null;
            }
            Time.timeScale = 1f;
            Assert.That(Run.Stage, Is.EqualTo(SiegeStage.Vote).Or.EqualTo(SiegeStage.Boons));
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Leaving_KeepsWhatTheClearedWavesPaid_AndTheNextRunIsPaidForItself()
        {
            yield return StartRun();
            Assert.AreEqual(0, PlayerAccount.Xp);
            yield return ClearWave(1);
            Assert.AreEqual(SiegeAccountRewards.Wave, PlayerAccount.Balance);

            // Out in the middle of the next wave, which is not cleared.
            Run.CastVote(0);
            for (float end = Time.realtimeSinceStartup + 10f; Run.Stage != SiegeStage.Wave && Time.realtimeSinceStartup < end;)
            {
                SetSiege("StageEnds", 0f);
                yield return null;
            }
            Assert.AreEqual(SiegeStage.Wave, Run.Stage);
            Call("LeaveToMenu", "");
            for (int i = 0; i < 5; i++) yield return null;
            Assert.IsTrue(Run == null);
            Assert.AreEqual(SiegeAccountRewards.Wave, PlayerAccount.Balance);

            game = NetGame.Instance;
            Assert.AreEqual("Menu", Phase);
            StringAssert.Contains("paid 4 Sigils and 40 XP", (string)Field("accountLeft"));
            yield return StartRun();
            Assert.AreEqual(SiegeAccountRewards.Wave, PlayerAccount.Balance, "paid for starting");
            Assert.AreEqual(0, Run.Account.Sigils);
            yield return ClearWave(1);
            Assert.AreEqual(2 * SiegeAccountRewards.Wave, PlayerAccount.Balance);
        }

        // The upgrades after a boss are chosen before the wave number moves on.
        [UnityTest, Timeout(120000)]
        public IEnumerator Leaving_WhileChoosingUpgrades_KeepsTheBossesPay()
        {
            yield return StartRun();
            yield return ClearWave(SiegeTuning.BossEvery);
            Assert.AreEqual(SiegeStage.Boons, Run.Stage);
            int pay = SiegeTuning.BossEvery * SiegeAccountRewards.Wave + SiegeAccountRewards.Boss;
            Assert.AreEqual(pay, Run.Account.Sigils);
            Call("LeaveToMenu", "");
            for (int i = 0; i < 5; i++) yield return null;
            game = NetGame.Instance;
            Assert.AreEqual(WithLevels(pay), PlayerAccount.Balance);
            Assert.AreEqual(pay * SiegeAccountRewards.XpPerSigil, PlayerAccount.Xp);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator ADefeat_PaysOnce_AndSoDoesTheRetry()
        {
            yield return StartRun();
            SetSiege("Wave", 8);
            Finish(false);
            Assert.AreEqual("Over", Phase);
            Assert.AreEqual(38, Run.Account.Sigils);
            Assert.AreEqual(WithLevels(38), PlayerAccount.Balance);
            Finish(false);
            for (int i = 0; i < 5; i++) yield return null;
            Assert.AreEqual(WithLevels(38), PlayerAccount.Balance);

            Call("ChooseRematch");
            yield return UntilPlaying();
            Assert.AreEqual(WithLevels(38), PlayerAccount.Balance);
            Assert.AreEqual(0, Run.Account.Sigils);
            SetSiege("Wave", 3);
            Finish(false);
            Assert.AreEqual(8, Run.Account.Sigils);
            Assert.AreEqual(380, Run.Account.XpBefore);
            Assert.AreEqual(WithLevels(46), PlayerAccount.Balance);

            // The result screen has said it all: leaving from there adds nothing, to the account or to the menu.
            Call("LeaveToMenu", "");
            for (int i = 0; i < 5; i++) yield return null;
            game = NetGame.Instance;
            Assert.IsEmpty((string)Field("accountLeft"));
            Assert.AreEqual(WithLevels(46), PlayerAccount.Balance);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator AVictory_PaysTheFirstWinOfThatChampion()
        {
            yield return StartRun();
            SetSiege("Wave", SiegeTuning.WaveCount);
            Finish(true);
            Assert.AreEqual(100 + SiegeAccountRewards.FirstWin, Run.Account.Sigils);
            Assert.IsTrue(PlayerAccount.HasWon("Psyker"));
            Assert.AreEqual(1, SiegeProfile.Victories);

            Call("ChooseRematch");
            yield return UntilPlaying();
            SetSiege("Wave", SiegeTuning.WaveCount);
            Finish(true);
            Assert.AreEqual(100, Run.Account.Sigils);
            Assert.AreEqual(WithLevels(250), PlayerAccount.Balance);
        }

        // A client learns of the run from the server's state, and pays its own player from that.
        [UnityTest, Timeout(120000)]
        public IEnumerator AnotherMachine_PaysItsOwnPlayer_FromTheStateItIsSent()
        {
            yield return StartRun();
            var go = new GameObject("Other machine");
            var copy = go.AddComponent<SiegeGame>();
            typeof(SiegeGame).GetProperty("Shrine", Any).SetValue(copy, SiegeShrine.Build(Vector3.up * 50f, SiegeTuning.ShrineHealth));
            typeof(SiegeGame).GetProperty("Account", Any).SetValue(copy, new SiegeAccountRun());
            Send(3, SiegeStage.Vote);
            Send(3, SiegeStage.Vote);
            Assert.AreEqual(8, copy.Account.Sigils);
            Send(3, SiegeStage.Wave);
            Send(7, SiegeStage.Warmup); // as if the messages between had been one
            Assert.AreEqual(34, copy.Account.Sigils);
            Send(7, SiegeStage.Wave);
            Send(7, SiegeStage.Lost);
            Send(7, SiegeStage.Lost);
            Assert.AreEqual(34, copy.Account.Sigils);
            Assert.AreEqual(340, PlayerAccount.Xp);
            Object.DestroyImmediate(copy.Shrine.gameObject);
            Object.DestroyImmediate(go);

            void Send(int wave, SiegeStage stage)
            {
                // The server's own copy only says what is sent here: it isn't let near its account.
                typeof(SiegeGame).GetProperty("Account", Any).SetValue(Run, null);
                SetSiege("Wave", wave);
                SetSiege("Stage", stage);
                var writer = new FastBufferWriter(1024, Unity.Collections.Allocator.Temp);
                Run.WriteState(ref writer);
                using (var reader = new FastBufferReader(writer, Unity.Collections.Allocator.Temp)) copy.ReceiveState(reader);
                writer.Dispose();
            }
        }

        [UnityTest]
        public IEnumerator ADedicatedServer_HasNoAccountToPay()
        {
            SetField("dedicated", true);
            SiegeGame.Begin(true);
            SetSiege("Wave", 9);
            typeof(SiegeGame).GetMethod("EnterStage", Any).Invoke(Run, new object[] { SiegeStage.Lost, 0f });
            Assert.IsNull(Run.Account);
            Assert.AreEqual(0, PlayerAccount.Xp);
            SiegeGame.End();
            SetField("dedicated", false);
            yield return null;
        }
    }
}
