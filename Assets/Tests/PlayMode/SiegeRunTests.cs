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
    // How a run is laid out: which waves bring bosses and upgrades, and what each wave is made of. No session needed.
    public class SiegeRunRuleTests
    {
        [Test]
        public void Bosses_ComeEveryFewWaves_EachOnce_AndTheLastWaveIsOne()
        {
            var bosses = new List<SiegeEnemyKind>();
            for (int wave = 1; wave <= SiegeTuning.WaveCount; wave++)
                if (SiegeTuning.IsBossWave(wave)) bosses.Add(SiegeTuning.BossOf(wave));
            CollectionAssert.AreEqual(new[] { SiegeEnemyKind.BossBreaker, SiegeEnemyKind.BossHerald, SiegeEnemyKind.BossTyrant }, bosses);
            Assert.IsTrue(SiegeTuning.IsBossWave(SiegeTuning.WaveCount));
            Assert.AreEqual(0, SiegeTuning.BossesBy(SiegeTuning.BossEvery - 1));
            Assert.AreEqual(1, SiegeTuning.BossesBy(SiegeTuning.BossEvery));
            Assert.AreEqual(3, SiegeTuning.BossesBy(SiegeTuning.WaveCount));
        }

        [Test]
        public void TheNextUpgrades_AreAnnouncedForEveryBossButTheLast()
        {
            Assert.AreEqual(5, SiegeTuning.NextUpgradeWave(1));
            Assert.AreEqual(5, SiegeTuning.NextUpgradeWave(5));
            Assert.AreEqual(10, SiegeTuning.NextUpgradeWave(6));
            Assert.AreEqual(0, SiegeTuning.NextUpgradeWave(11));
        }

        [Test]
        public void EveryBoss_IsWorthARarePick_AndTimeToChoose()
        {
            for (int bosses = 1; bosses <= 3; bosses++)
            {
                int picks = bosses * SiegeTuning.BoonPicks, rare = 0;
                for (int left = picks; left > 0; left--) if (SiegeTuning.RareChoice(left)) rare++;
                Assert.AreEqual(bosses * SiegeTuning.RarePicks, rare);
                Assert.IsTrue(SiegeTuning.RareChoice(picks), "the first of them");
                Assert.AreEqual(bosses * SiegeTuning.BoonSeconds, SiegeTuning.BoonTime(picks), 0.01f);
            }
        }

        // What a wave pays follows from what is in it, so its make-up must not depend on luck, and must never jump.
        [Test]
        public void Waves_AreTheSameEveryTime_AndGrowSmoothly([Values(1, 2, 3, 4, 5)] int players)
        {
            int before = 0;
            for (int wave = 1; wave <= SiegeTuning.WaveCount; wave++)
            {
                List<SiegeSpawn> plan = SiegeTuning.Plan(wave, players, 1f, new System.Random(1)), again = SiegeTuning.Plan(wave, players, 1f, new System.Random(2));
                foreach (SiegeEnemyKind kind in System.Enum.GetValues(typeof(SiegeEnemyKind)))
                    Assert.AreEqual(plan.FindAll(s => s.Kind == kind).Count, again.FindAll(s => s.Kind == kind).Count, $"{kind} on wave {wave}");
                if (SiegeTuning.IsBossWave(wave))
                {
                    Assert.AreEqual(SiegeTuning.BossOf(wave), plan[0].Kind);
                    Assert.AreEqual(1, plan.FindAll(s => SiegeTuning.IsBoss(s.Kind)).Count);
                    continue;
                }
                Assert.IsFalse(plan.Exists(s => SiegeTuning.IsBoss(s.Kind)));
                Assert.GreaterOrEqual(plan.Count, before * 0.85f, "wave " + wave);
                if (before > 0) Assert.LessOrEqual(plan.Count, before * 1.6f + 1f, "wave " + wave);
                before = plan.Count;
            }
            Assert.Greater(before, SiegeTuning.Plan(1, players, 1f, new System.Random(1)).Count * 1.5f);
        }

        [Test]
        public void MoreMayBeAliveAtOnce_EveryWave_AndWithEveryPlayer()
        {
            Assert.AreEqual(26, SiegeTuning.MaxAlive(1, 1));
            Assert.AreEqual(80, SiegeTuning.MaxAlive(SiegeTuning.WaveCount, 5));
            for (int players = 1; players <= SiegeTuning.MaxPlayers; players++)
                for (int wave = 1; wave <= SiegeTuning.WaveCount * 2; wave++)
                {
                    Assert.Greater(SiegeTuning.MaxAlive(wave + 1, players), SiegeTuning.MaxAlive(wave, players), $"wave {wave}, {players} players");
                    Assert.Greater(SiegeTuning.MaxAlive(wave, players + 1), SiegeTuning.MaxAlive(wave, players), $"wave {wave}, {players} players");
                }
        }

        // Every player who joins makes it harder by more than the one before did.
        [Test]
        public void EachFurtherPlayer_AddsMoreEnemies_AndMoreBossAndEliteHealth_ThanTheLast()
        {
            foreach (System.Func<int, float> scale in new System.Func<int, float>[] { SiegeTuning.CountScale, SiegeTuning.BossHealthScale, SiegeTuning.EliteHealthScale })
                for (int players = 2; players <= SiegeTuning.MaxPlayers; players++)
                {
                    float added = scale(players) - scale(players - 1);
                    Assert.Greater(added, 0f);
                    if (players > 2) Assert.Greater(added, scale(players - 1) - scale(players - 2) + 0.05f, players + " players");
                }
            Assert.AreEqual(1f, SiegeTuning.CountScale(1));
            Assert.AreEqual(1f, SiegeTuning.BossHealthScale(1));
            Assert.AreEqual(SiegeTuning.EliteHealth, SiegeTuning.EliteHealthScale(1), "alone, an elite is what it always was");
            for (int wave = 1; wave <= SiegeTuning.WaveCount; wave++)
            {
                int Enemies(int players) => SiegeTuning.Plan(wave, players, 1f, new System.Random(1)).Count;
                Assert.Greater(Enemies(2), Enemies(1), "wave " + wave);
                for (int players = 3; players <= SiegeTuning.MaxPlayers; players++) Assert.Greater(Enemies(players), Enemies(players - 1), "wave " + wave);
                Assert.AreEqual(SiegeTuning.HealthOf(SiegeEnemyKind.Swarmer, wave, 1), SiegeTuning.HealthOf(SiegeEnemyKind.Swarmer, wave, 3), "ordinary enemies stay as they are");
            }
        }

        [Test]
        public void Gates_OpenOneByOne_AndEveryWaveHasOne()
        {
            int all = (1 << SiegeMap.Lanes) - 1;
            for (int wave = 1; wave <= SiegeTuning.WaveCount; wave++)
            {
                int open = SiegeTuning.OpenGates(wave);
                Assert.AreNotEqual(0, open);
                Assert.AreEqual(open, open & all, "a gate that isn't there");
                if (wave >= SiegeTuning.BossEvery) Assert.AreEqual(all, open);
            }
        }
    }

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

        SiegeGame Run => SiegeGame.Current;
        static SiegeHero Hero => SiegeHero.Of(NetPlayer.Local.gameObject);

        // Skips what is left of the break.
        IEnumerator IntoTheWave()
        {
            SetSiege("StageEnds", 0f);
            for (float end = Time.realtimeSinceStartup + 10f; Run.Stage != SiegeStage.Wave && Time.realtimeSinceStartup < end;) yield return null;
            Assert.AreEqual(SiegeStage.Wave, Run.Stage);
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
            Assert.AreEqual(0, NetPlayer.Local.UpgradeMask, "talents are the arena's: a run is played with the base kit");
            Assert.AreEqual(0, NetPlayer.Local.Upgrades.Mask);
            Assert.IsFalse(FogOfWar.Enabled);
            float health = NetPlayer.Local.Health.Max;
            Hero.GrantRanks(1); // a boss's rare cards are mostly for abilities, and those have to be known

            Time.timeScale = 20f;
            var stages = new HashSet<SiegeStage>();
            var bosses = new HashSet<SiegeEnemyKind>();
            var picks = new List<int>(); // the wave each upgrade was chosen after
            for (float end = Time.realtimeSinceStartup + 200f; !run.Finished && Time.realtimeSinceStartup < end;)
            {
                stages.Add(run.Stage);
                NetPlayer.Local.Health.Invulnerable = true;
                if (run.Boss != null) bosses.Add(run.Boss.Kind);
                run.Shrine.Set(run.Shrine.Max); // this test is about the flow, not about holding the line
                KillEverything();
                if (run.Stage == SiegeStage.Boons && run.Choosing)
                {
                    Assert.AreEqual(SiegeTuning.BoonChoices, run.MyOffers.Length);
                    Assert.AreEqual(run.MyOffers.Length, new HashSet<int>(run.MyOffers).Count, "the same card twice");
                    Assert.AreEqual(SiegeTuning.BoonPicks, run.MyPicksTotal);
                    Assert.AreEqual(SiegeTuning.BoonPicks - picks.FindAll(w => w == run.Wave).Count, run.MyPicksLeft);
                    if (SiegeTuning.RareChoice(run.MyPicksLeft))
                        Assert.IsTrue(System.Array.Exists(run.MyOffers, id => SiegeBoonCatalog.Get(id).Rarity == SiegeRarity.Rare));
                    int own = System.Array.FindAll(run.MyOffers, id => SiegeBoonCatalog.Get(id).Champion == "OrkNob").Length;
                    Assert.GreaterOrEqual(own, SiegeBoonCatalog.OwnCards);
                    run.ChooseBoon(picks.Count % run.MyOffers.Length);
                    picks.Add(run.Wave);
                }
                if (run.Stage == SiegeStage.Vote)
                {
                    Assert.IsFalse(SiegeTuning.IsBossWave(run.Wave), "a vote before a boss");
                    if (run.MyVote < 0) run.CastVote(run.Wave % run.VoteOptions.Count);
                }
                if (run.Stage == SiegeStage.Warmup && !run.MyReady) run.ToggleReady();
                yield return null;
            }
            Assert.AreEqual(SiegeStage.Won, run.Stage);
            Assert.AreEqual(SiegeTuning.WaveCount, run.Result.WavesCleared);
            Assert.AreEqual(3, bosses.Count);
            Assert.AreEqual(3, run.Result.BossesKilled);
            CollectionAssert.AreEqual(new[] { 5, 5, 10, 10 }, picks);
            Assert.AreEqual(4, NetPlayer.Local.GetComponent<SiegeBoons>().Taken.Count);
            Assert.IsTrue(stages.Contains(SiegeStage.Vote));
            Assert.AreEqual("Over", Phase);

            // Something to lose with the retry, whatever the run itself paid.
            Hero.Award(700, 3000);
            Hero.Items.Set(new[] { 0 });
            Hero.Changed();
            Assert.Greater(Hero.Level, 1);
            Assert.Greater(NetPlayer.Local.Health.Max, health);

            Time.timeScale = 1f;
            Call("ChooseRematch");
            Assert.IsNull(SiegeGame.Current, "the last run is still standing");
            Assert.IsTrue(FogOfWar.Enabled);
            yield return UntilPlaying();
            Assert.AreEqual(1, SiegeGame.Current.Wave);
            Assert.AreEqual(1f, SiegeGame.Current.Shrine.Normalized, 0.001f);
            Assert.IsFalse(NetPlayer.Local.Health.IsDead);

            // A fresh hero: nothing of the last run is left on them.
            Assert.AreEqual(1, NetPlayer.Local.GetComponents<SiegeHero>().Length);
            Assert.AreEqual(1, Hero.Level);
            Assert.AreEqual(0, Hero.Xp);
            Assert.AreEqual(0, Hero.Gold);
            Assert.IsTrue(System.Array.TrueForAll(Hero.Items.ToArray(), id => id == SiegeItemCatalog.None));
            Assert.AreEqual(0, SiegeGame.Current.GoldEarned(Hero));
            Assert.AreEqual(health, NetPlayer.Local.Health.Max, 0.01f);
            Assert.AreEqual(health, NetPlayer.Local.Health.Current, 0.01f);
            Assert.IsEmpty(NetPlayer.Local.GetComponent<SiegeBoons>().Taken);
        }

        // Upgrades are for the boss, not for the wave: an ordinary wave brings none, an extra boss in it brings its own, and two
        // bosses in one wave bring twice as many.
        [UnityTest, Timeout(120000)]
        public IEnumerator Upgrades_AreEarnedPerBossKilled_WhateverTheWave([Values(0, 1, 2)] int bosses)
        {
            yield return StartRun("Psyker");
            yield return IntoTheWave();
            Assert.IsFalse(SiegeTuning.IsBossWave(Run.Wave));
            for (int i = 0; i < bosses; i++) Run.SpawnEnemy(SiegeEnemyKind.BossBreaker, false, new Vector3(6f + 3f * i, 0f, 6f));
            Time.timeScale = 8f;
            int picks = 0;
            for (float end = Time.realtimeSinceStartup + 60f; Run.Stage != SiegeStage.Vote && Time.realtimeSinceStartup < end;)
            {
                NetPlayer.Local.Health.Invulnerable = true;
                Run.Shrine.Set(Run.Shrine.Max);
                if (Run.Stage == SiegeStage.Wave) KillEverything();
                if (Run.Stage == SiegeStage.Boons && Run.Choosing)
                {
                    Assert.AreEqual(bosses * SiegeTuning.BoonPicks, Run.MyPicksTotal);
                    Run.ChooseBoon(0);
                    picks++;
                }
                yield return null;
            }
            Assert.AreEqual(SiegeStage.Vote, Run.Stage);
            Assert.AreEqual(bosses * SiegeTuning.BoonPicks, picks);
            Assert.AreEqual(picks, NetPlayer.Local.GetComponent<SiegeBoons>().Taken.Count);
        }

        // Falls on the boss wave, which ends at once: the choices that follow are still theirs, and the time isn't cut short.
        // Or on wave 1, which goes on without them.
        [UnityTest, Timeout(120000)]
        public IEnumerator AFallenPlayer_IsBackAtTheShrineAfterTheirTime_WithEverythingTheyOwn([Values(false, true)] bool waveEnds)
        {
            yield return StartRun("Psyker");
            if (waveEnds) SetSiege("Wave", SiegeTuning.BossEvery);
            yield return IntoTheWave();
            NetPlayer me = NetPlayer.Local;
            Hero.Award(321, 900);
            int[] items = Hero.Items.ToArray();
            items[0] = 0;
            Hero.Items.Set(items);
            Hero.Changed();
            int level = Hero.Level, gold = Hero.Gold, xp = Hero.Xp;
            float health = me.Health.Max;
            Assert.Greater(level, 1);

            var controller = me.GetComponent<CharacterController>();
            controller.enabled = false;
            me.transform.position = new Vector3(9f, 0.1f, 9f);
            controller.enabled = true;
            yield return null;
            Assert.IsTrue(me.Health.TakeDamage(100000f, null, true));
            Assert.IsTrue(me.Health.IsDead);
            float fell = Time.time;
            Assert.AreEqual(SiegeTuning.RespawnSeconds, Run.ReturnIn(manager.LocalClientId), 0.01f);

            Time.timeScale = 4f;
            var stages = new List<SiegeStage>();
            int picks = 0;
            while (me.Health.IsDead && Time.time < fell + SiegeTuning.RespawnSeconds + 5f)
            {
                Run.Shrine.Set(Run.Shrine.Max);
                if (!stages.Contains(Run.Stage)) stages.Add(Run.Stage);
                Assert.AreEqual(fell + SiegeTuning.RespawnSeconds - Time.time, Run.ReturnIn(manager.LocalClientId), 0.05f);
                if (waveEnds && Run.Stage == SiegeStage.Wave) KillEverything();
                if (Run.Stage == SiegeStage.Boons && Run.Choosing)
                {
                    Run.ChooseBoon(0);
                    picks++;
                }
                if (Run.Stage == SiegeStage.Vote && Run.MyVote < 0) Run.CastVote(0);
                yield return null;
            }
            Assert.IsFalse(me.Health.IsDead, "never came back");
            Assert.That(Time.time - fell, Is.InRange(SiegeTuning.RespawnSeconds, SiegeTuning.RespawnSeconds + 0.5f));
            CollectionAssert.AreEqual(waveEnds ? new[] { SiegeStage.Wave, SiegeStage.Boons, SiegeStage.Vote, SiegeStage.Warmup } : new[] { SiegeStage.Wave }, stages);
            Assert.AreEqual(waveEnds ? SiegeTuning.BoonPicks : 0, picks);

            Vector3 off = me.transform.position - SiegeMap.Shrine;
            off.y = 0f;
            Assert.AreEqual(SiegeMap.SpawnRing, off.magnitude, 0.5f, "not at the shrine");
            Assert.GreaterOrEqual(me.Health.Max, health);
            Assert.AreEqual(me.Health.Max, me.Health.Current, 0.01f);
            // The wave they cleared still paid them while they were down.
            Assert.GreaterOrEqual(Hero.Level, level);
            Assert.GreaterOrEqual(Hero.Xp, xp);
            Assert.GreaterOrEqual(Hero.Gold, gold);
            Assert.AreEqual(0, Hero.Items.ToArray()[0]);
            Assert.AreEqual(1, Run.MyDeaths);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator ReadyingUp_StartsTheWaveEarly_AndOnlyTheLivingAreAwaited()
        {
            yield return StartRun("Psyker");
            Assert.AreEqual(SiegeStage.Warmup, Run.Stage);
            Assert.That(Run.StageRemaining, Is.InRange(SiegeTuning.FirstBreakSeconds - 1f, SiegeTuning.FirstBreakSeconds));
            SetSiege("StageEnds", float.MaxValue);

            // A second player who isn't really there: the server only looks at who is in the list, standing and ready.
            const ulong Friend = 7;
            GameObject go = Object.Instantiate(Resources.Load<GameObject>("Net/Player_OrkNob"), new Vector3(4f, 0f, 0f), Quaternion.identity);
            go.SetActive(false);
            NetPlayer friend = go.GetComponent<NetPlayer>();
            typeof(NetworkBehaviour).GetProperty("OwnerClientId").SetValue(friend, Friend);
            NetPlayer.All.Add(friend);
            try
            {
                Run.ToggleReady();
                Assert.IsTrue(Run.MyReady);
                for (int i = 0; i < 5; i++) yield return null;
                Assert.AreEqual(SiegeStage.Warmup, Run.Stage, "didn't wait for the other player");

                Run.ToggleReady();
                Assert.IsFalse(Run.MyReady);
                Run.ServerReady(Friend, true);
                for (int i = 0; i < 5; i++) yield return null;
                Assert.AreEqual(SiegeStage.Warmup, Run.Stage, "started without this player");

                // They fall, or change their mind and leave: neither holds up the rest.
                Run.ServerReady(Friend, false);
                friend.Health.TakeDamage(100000f, null, true);
                Assert.IsTrue(friend.Health.IsDead);
                Run.ToggleReady();
                yield return null;
                yield return null;
                Assert.AreEqual(SiegeStage.Wave, Run.Stage, "waited for the fallen");
                Assert.IsEmpty(Run.Ready);
                Run.ServerReady(Friend, true);
                Assert.IsEmpty(Run.Ready, "ready for a wave that is already on");
            }
            finally
            {
                NetPlayer.All.Remove(friend);
                Object.Destroy(go);
            }

            // The next break starts from nothing again, lasts its full time and has nobody in it who is standing.
            Run.PlayerLeft(Friend);
            for (float end = Time.realtimeSinceStartup + 60f; Run.Stage != SiegeStage.Warmup && Time.realtimeSinceStartup < end;)
            {
                Time.timeScale = 20f;
                NetPlayer.Local.Health.Invulnerable = true;
                Run.Shrine.Set(Run.Shrine.Max);
                KillEverything();
                if (Run.Stage == SiegeStage.Vote && Run.MyVote < 0) Run.CastVote(0);
                yield return null;
            }
            Time.timeScale = 1f;
            Assert.AreEqual(2, Run.Wave);
            Assert.IsFalse(Run.MyReady);
            Assert.That(Run.StageRemaining, Is.InRange(SiegeTuning.BreakSeconds - 1.5f, SiegeTuning.BreakSeconds));
            NetPlayer.Local.Health.Invulnerable = false;
            NetPlayer.Local.Health.TakeDamage(100000f, null, true);
            Run.ToggleReady();
            for (int i = 0; i < 5; i++) yield return null;
            Assert.AreEqual(SiegeStage.Warmup, Run.Stage, "started with nobody standing");
        }

        // Netcode refuses an unreliable message that is too long for one packet, so this throws if a part of the crowd is.
        [UnityTest, Timeout(120000)]
        public IEnumerator ACrowdOfAnySize_GoesOutWhole_InMessagesThatFit()
        {
            yield return StartRun("Psyker");
            yield return IntoTheWave();
            while (SiegeEnemy.All.Count < 150) Run.SpawnEnemy(SiegeEnemyKind.Swarmer, false, new Vector3(9f, 0f, 9f));
            MethodInfo write = typeof(NetGame).GetMethod("SiegeSnapshot", BindingFlags.Static | BindingFlags.NonPublic);
            var sent = new List<int>();
            int bytes = 0, messages = 0;
            for (int from = 0; from < SiegeEnemy.All.Count; from += NetGame.SnapshotEnemies)
            {
                var w = (FastBufferWriter)write.Invoke(null, new object[] { from });
                manager.CustomMessagingManager.SendNamedMessageToAll("siegeSnap", w, NetworkDelivery.UnreliableSequenced);
                var r = new FastBufferReader(w, Unity.Collections.Allocator.Temp);
                r.ReadValueSafe(out byte count);
                for (int i = 0; i < count; i++)
                {
                    r.ReadValueSafe(out int id);
                    sent.Add(id);
                    r.Seek(r.Position + 11); // where it is, its health and its statuses
                }
                Assert.AreEqual(w.Length, r.Position);
                bytes += w.Length;
                messages++;
                r.Dispose();
                w.Dispose();
            }
            CollectionAssert.AreEqual(SiegeEnemy.All.ConvertAll(e => e.Id), sent);
            Debug.Log($"[report] {sent.Count} enemies: {messages} messages, {bytes} bytes");
        }

        // The crowd at the gates waits for room, and there is more of it on a later wave.
        [UnityTest, Timeout(120000)]
        public IEnumerator TheGates_HoldBackWhatIsOverTheLimit_WhichRisesWithTheWave()
        {
            yield return StartRun("Psyker");
            yield return IntoTheWave();
            NetPlayer.Local.Health.Invulnerable = true;
            var queue = (List<SiegeSpawn>)typeof(SiegeGame).GetField("queue", Any).GetValue(Run);
            queue.Clear();
            for (int i = 0; i < 60; i++) queue.Add(new SiegeSpawn { Kind = SiegeEnemyKind.Swarmer });
            typeof(SiegeGame).GetField("spawnGap", Any).SetValue(Run, 0f);
            typeof(SiegeGame).GetField("nextSpawn", Any).SetValue(Run, 0f);
            int Alive() => SiegeEnemy.All.FindAll(e => e != null && !e.Health.IsDead).Count;
            for (int i = 0; i < 60; i++) yield return null;
            Assert.AreEqual(SiegeTuning.MaxAlive(1, 1), Alive());
            typeof(SiegeGame).GetProperty("Wave").SetValue(Run, 9);
            for (int i = 0; i < 30; i++) yield return null;
            Assert.AreEqual(SiegeTuning.MaxAlive(9, 1), Alive());
        }

        // Paid through the run's own deaths. The scale and the bounty are measured against what a kill pays without them.
        // Whatever a run was about to send in the frame after its session went, there is nothing left to send it with.
        [UnityTest, Timeout(120000)]
        public IEnumerator ARunThatOutlivesItsSession_StandsStill()
        {
            yield return StartRun("Psyker");
            yield return IntoTheWave();
            Run.SpawnEnemy(SiegeEnemyKind.Brute, false, new Vector3(9f, 0f, 9f));
            manager.Shutdown();
            yield return null;
            Object.Destroy(game.gameObject);
            for (int i = 0; i < 5; i++)
            {
                foreach (string due in new[] { "nextSnapshot", "nextState" }) typeof(SiegeGame).GetField(due, Any).SetValue(Run, 0f);
                yield return null;
            }
            Assert.IsNull(NetGame.Instance);
            Assert.IsNotNull(Run);
            Assert.IsNotEmpty(SiegeEnemy.All);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator ABounty_AndARelic_PayOut()
        {
            yield return StartRun("Psyker");
            yield return IntoTheWave();
            int brute = SiegeRewards.GoldOf(SiegeEnemyKind.Brute, false, 1, 1);
            Assert.AreEqual(brute, Paid(false).gold, 1f); // a point either way: awards needn't be whole
            Assert.AreEqual(1f, Run.RewardScale);

            // Only the elite of a hunt carries one, and only once.
            int elite = SiegeRewards.GoldOf(SiegeEnemyKind.Brute, true, 1, 1);
            Assert.AreEqual(elite, Paid(true).gold, 1f);
            SetSiege("Risk", SiegeRisk.EliteHunt);
            Assert.IsTrue(Run.HuntActive);
            Assert.AreEqual(brute * SiegeTuning.EliteBounty, Run.Bounty, 1f);
            Assert.AreEqual(brute, Paid(false).gold, 1f);
            Assert.AreEqual(elite + Run.Bounty, Paid(true).gold, 1f);
            Assert.IsFalse(Run.HuntActive);
            Assert.AreEqual(elite, Paid(true).gold, 1f);

            // Two relics: two curses, and every kill pays more from now on.
            typeof(SiegeGame).GetMethod("SetCurses", Any).Invoke(Run, new object[] { 5u });
            float scale = 1f + 2f * SiegeTuning.RelicBonus;
            Assert.AreEqual(scale, Run.RewardScale, 0.001f);
            (int gold, int xp) = Paid(false);
            Assert.AreEqual(brute * scale, gold, 1.5f);
            Assert.AreEqual(SiegeRewards.XpOf(SiegeEnemyKind.Brute, false, 1, 1) * scale, xp, 1.5f);

            (int gold, int xp) Paid(bool hunted)
            {
                int goldBefore = Hero.Gold, xpBefore = Hero.Xp;
                SiegeEnemy enemy = Run.SpawnEnemy(SiegeEnemyKind.Brute, hunted, new Vector3(9f, 0f, 9f));
                enemy.Health.Strike(Hit.Direct(100000f), NetPlayer.Local.gameObject, null, true);
                Assert.IsTrue(enemy.Health.IsDead);
                return (Hero.Gold - goldBefore, Hero.Xp - xpBefore);
            }
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator AnElitesOrbs_HealAShareOfTheHerosHealth()
        {
            yield return StartRun("Psyker");
            Hero.Award(0, 5000);
            Health me = NetPlayer.Local.Health;
            Run.SpawnEnemy(SiegeEnemyKind.Brute, true, new Vector3(9f, 0f, 9f)).Health.Strike(Hit.Direct(100000f), me.gameObject, null, true);
            Assert.AreEqual(SiegeTuning.EliteOrbs, HealingOrb.All.Count);
            me.TakeDamage(me.Max * 0.5f, null, true);
            float before = me.Current;
            HealingOrb.Collect(HealingOrb.All[0].Id, true);
            Assert.AreEqual(me.Max * SiegeTuning.OrbHeal, me.Current - before, 0.1f);
        }

        // What another machine makes of the state it is sent. The way there needs a real client.
        [UnityTest, Timeout(120000)]
        public IEnumerator TheStateMessage_CarriesReadinessAndReturnTimes()
        {
            yield return StartRun("Psyker");
            SetSiege("StageEnds", Time.time + 12f);
            Run.Ready.Add(7);
            Run.Ready.Add(9);
            Run.Votes[7] = 2;
            Run.VoteOptions.Add(SiegeRisk.Relic);
            ((Dictionary<ulong, float>)typeof(SiegeGame).GetField("returnsAt", Any).GetValue(Run))[manager.LocalClientId] = Time.time + 14f;

            var go = new GameObject("Other machine");
            var copy = go.AddComponent<SiegeGame>();
            typeof(SiegeGame).GetProperty("Shrine", Any).SetValue(copy, SiegeShrine.Build(Vector3.up * 50f, SiegeTuning.ShrineHealth));
            var writer = new FastBufferWriter(1024, Unity.Collections.Allocator.Temp);
            Run.WriteState(ref writer);
            using (var reader = new FastBufferReader(writer, Unity.Collections.Allocator.Temp))
            {
                copy.ReceiveState(reader);
                Assert.IsTrue(copy.Ready.SetEquals(new ulong[] { 7, 9 }));
                Assert.AreEqual(2, copy.Votes[7]);
                Assert.AreEqual(SiegeRisk.Relic, copy.VoteOptions[0]);
                Assert.AreEqual(12f, copy.StageRemaining, 0.1f);
                Assert.AreEqual(14f, copy.ReturnIn(manager.LocalClientId), 0.1f);
                Assert.AreEqual(1, copy.MyDeaths);
            }
            writer.Dispose();
            Object.DestroyImmediate(copy.Shrine.gameObject);
            Object.DestroyImmediate(go);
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
            go.GetComponent<SiegeHero>().GrantRanks(); // all of them learned, at their highest rank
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
