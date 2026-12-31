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
    // What a hero gains during a Siege run (levels, gold, bonuses) and that every champion gets the good of it. Played
    // alone, which is a hosted session: the server's side is the real one, a second machine's copy isn't covered.
    public class SiegeHeroTests
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
        const float Step = 0.01f; // seconds each frame stands for where a test measures time

        static readonly Vector3 Spot = new Vector3(0f, 0.1f, -8f), Ahead = Vector3.back;

        NetGame game;
        readonly List<GameObject> spawned = new List<GameObject>();

        static string KeyOf(CharacterSelectView.CharacterInfo info) => info.prefabPath.Substring(info.prefabPath.LastIndexOf('_') + 1);
        static string[] Champions => Array.ConvertAll(CharacterSelectView.Roster, KeyOf);

        object Field(string name) => typeof(NetGame).GetField(name, Any).GetValue(game);
        void SetField(string name, object value) => typeof(NetGame).GetField(name, Any).SetValue(game, value);
        void Call(string name, params object[] args) => typeof(NetGame).GetMethod(name, Any).Invoke(game, args);
        string Phase => Field("phase").ToString();

        static GameObject Me => NetPlayer.Local.gameObject;
        static SiegeHero Hero => Me.GetComponent<SiegeHero>();

        [SetUp]
        public void SetUp()
        {
            SiegeProfile.Prefix = SiegeDifficultyRuleTests.TestPrefix; // the player's own progress is never touched
            SiegeProfile.Clear();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            Time.captureDeltaTime = 0f;
            foreach (GameObject go in spawned) if (go != null) Object.DestroyImmediate(go);
            spawned.Clear();
            SiegeProfile.Clear();
            SiegeProfile.Prefix = SiegeProfile.RealPrefix;
            if (game == null) yield break;
            game.GetComponent<NetworkManager>().Shutdown();
            yield return null;
            yield return null;
            if (game != null) Object.Destroy(game.gameObject);
            game = null;
            Scene last = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("After siege heroes " + Time.frameCount));
            yield return SceneManager.UnloadSceneAsync(last);
        }

        // Into the first countdown of a solo run, which then never ends: only the test's own enemies.
        IEnumerator StartRun(string champion)
        {
            SceneManager.LoadScene(NetGame.MenuScene);
            yield return null;
            yield return null;
            game = NetGame.Instance;
            Call("StartSolo");
            Call("SetMyCharacter", Array.IndexOf(Champions, champion));
            yield return null;
            Call("SetMyReady", true);
            yield return UntilPlaying();
            HoldTheWave();
            Hero.GrantRanks(1); // every ability known, and as strong as in the arena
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
        }

        static void HoldTheWave() => typeof(SiegeGame).GetProperty("StageEnds", Any).SetValue(SiegeGame.Current, float.MaxValue);

        static void SetLevel(int level)
        {
            int xp = 0;
            for (int i = 1; i < level; i++) xp += SiegeLevels.Cost(i);
            Hero.Award(0f, xp - Hero.Xp);
            Assert.AreEqual(level, Hero.Level);
        }

        // Aim is the mouse seen through the camera, which means nothing in a headless run: hold it straight ahead.
        static void Stand()
        {
            var aim = Me.GetComponent<MouseAim>();
            aim.enabled = false;
            var controller = Me.GetComponent<CharacterController>();
            if (controller != null) controller.enabled = false;
            Me.transform.SetPositionAndRotation(Spot, Quaternion.LookRotation(Ahead));
            if (controller != null) controller.enabled = true;
            typeof(MouseAim).GetProperty("AimDirection").SetValue(aim, Ahead);
            typeof(MouseAim).GetProperty("AimPoint").SetValue(aim, Spot + Ahead * 1.8f);
            Physics.SyncTransforms();
        }

        // Enemies that stand still and can't be killed, so a stronger hit isn't cut off at what health was left.
        static SiegeEnemy Dummy(Vector3 at)
        {
            SiegeEnemy e = SiegeGame.Current.SpawnEnemy(SiegeEnemyKind.Swarmer, false, at);
            e.enabled = false;
            foreach (MonoBehaviour brain in e.GetComponents<MonoBehaviour>())
                if (brain.GetType().Name.EndsWith("Brain")) brain.enabled = false;
            e.Health.SetRunMaxHealth(1000000f);
            return e;
        }

        static void ClearEnemies()
        {
            foreach (SiegeEnemy e in SiegeEnemy.All.ToArray())
                if (e != null) Object.DestroyImmediate(e.gameObject);
            SiegeEnemy.All.Clear();
        }

        static Ability Basic(GameObject go) => go.GetComponents<Ability>().First(a => a.KeyLabel == "LMB");

        static IEnumerator Wait(float seconds)
        {
            for (float until = Time.time + seconds; Time.time < until;) yield return null;
        }

        // --- Basic attack or ability ------------------------------------------------------------------------------------

        // The first two seconds of one use, with damage told apart the way the server does it.
        sealed class Record
        {
            public float Basic, Other;
            public int BasicHits, OtherHits;
        }

        static IEnumerator Use(Ability ability, bool ex, Record record)
        {
            void Note(Health victim, float dealt, GameObject source)
            {
                if (source != Me || !victim.TryGetComponent(out SiegeEnemy _)) return;
                if (victim.ResolvingBasic) { record.Basic += dealt; record.BasicHits++; }
                else { record.Other += dealt; record.OtherHits++; }
            }

            Me.GetComponent<Health>().ResetHealth();
            Stand();
            for (int i = 0; i < 6; i++) Dummy(Spot + Quaternion.Euler(0f, i * 60f, 0f) * Ahead * 1.8f);
            Physics.SyncTransforms();
            Health.DamageResolved += Note;
            try
            {
                ability.ReplayActivate(ex);
                yield return Wait(2f);
            }
            finally { Health.DamageResolved -= Note; }
            ability.ReplayCancel();
            ClearEnemies();
            yield return Wait(1f);
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator LmbDamage_IsBasic_AndNothingElseIs_AndLevelsRaiseBoth([ValueSource(nameof(Champions))] string champion)
        {
            yield return StartRun(champion);
            Time.captureDeltaTime = 0.02f;
            LogAssert.ignoreFailingMessages = true; // SiegeRunTests watches for errors; this test is about the numbers

            var report = new List<string>();
            var problems = new List<string>();
            int count = Me.GetComponents<Ability>().Length;
            bool struck = false;
            var plain = new Dictionary<string, Record>();
            foreach (int level in new[] { 1, 11 })
            {
                SetLevel(level);
                for (int i = 0; i < count; i++)
                    foreach (bool ex in new[] { false, true })
                    {
                        Ability ability = Me.GetComponents<Ability>()[i];
                        string name = ability.KeyLabel + " " + ability.GetType().Name + (ex ? " EX" : "");
                        var record = new Record();
                        yield return Use(ability, ex, record);
                        bool lmb = ability.KeyLabel == "LMB";
                        if (!lmb && record.BasicHits > 0) problems.Add($"{name}: {record.BasicHits} hits count as basic");
                        if (lmb && record.BasicHits > 0) struck = true;
                        if (level == 1) plain[name] = record;
                        else
                        {
                            Record before = plain[name];
                            report.Add($"{name}: basic {before.Basic:0.#} -> {record.Basic:0.#}, other {before.Other:0.#} -> {record.Other:0.#}");
                        }
                    }
            }
            Debug.Log($"[report] {champion}: " + string.Join("; ", report));
            Assert.IsEmpty(problems, string.Join("\n", problems));
            Assert.IsTrue(struck, "no LMB hit counted as a basic attack");
        }

        // --- Attack speed -----------------------------------------------------------------------------------------------

        // Seconds from pressing LMB until it can be pressed again, over a few attacks in a row (combos differ by step).
        static IEnumerator Rhythm(Ability lmb, int attacks, Action<float> done)
        {
            MethodInfo start = typeof(Ability).GetMethod("StartCooldown", Any);
            FieldInfo next = typeof(Ability).GetField("nextUseTime", Any);
            bool onStrike = (bool)typeof(Ability).GetProperty("CooldownStartsOnStrike", Any).GetValue(lmb);
            float began = Time.time;
            for (int i = 0; i < attacks; i++)
            {
                // As a press does (Ability.Update), without a mouse button to hold.
                if (onStrike) next.SetValue(lmb, float.PositiveInfinity);
                else start.Invoke(lmb, null);
                lmb.ReplayActivate();
                float limit = Time.time + 6f;
                do yield return null;
                while ((lmb.IsWindingUp || lmb.IsCasting || lmb.CooldownRemaining > 0f) && Time.time < limit);
                Assert.Less(Time.time, limit, "the attack never came back");
            }
            done((Time.time - began) / attacks);
            lmb.ReplayCancel();
            yield return Wait(3f);
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator AttackSpeed_ShortensEveryVigilBolt([ValueSource(nameof(Champions))] string champion)
        {
            yield return StartRun(champion);
            Time.captureDeltaTime = Step;
            LogAssert.ignoreFailingMessages = true;
            Ability lmb = Basic(Me);
            Stand();
            float slow = 0f;
            // The Ilyra's is one steady beam: attack speed is how often it strikes.
            IEnumerator Measure(Action<float> done) => champion == "Ilyra" ? Ticks(lmb, n => done(1f / n)) : Rhythm(lmb, 6, done);
            yield return Measure(s => slow = s);
            foreach (int level in new[] { 20, SiegeLevels.MaxLevel }) // where a long run ends, and the limit
            {
                SetLevel(level);
                if (level == SiegeLevels.MaxLevel) // the limit takes equipment as well
                {
                    Assert.AreEqual(1f + SiegeAttributes.MaxGrownAttackSpeed(Hero.Primary), Hero.AttackSpeedMultiplier, 0.0001f);
                    foreach (int id in new[] { SiegeItemCatalog.TempestBlade, SiegeItemCatalog.BoneKingsCrown, SiegeItemCatalog.WindrunnersLeathers, SiegeItemCatalog.RiposteGauntlets, SiegeItemCatalog.TalonOfThePack, SiegeItemCatalog.HawkeyeRing })
                        Hero.Items.Put(Hero.Items.DealFor(SiegeItemCatalog.Get(id)).Place, id);
                    Hero.Changed();
                }
                Stand();
                float fast = 0f;
                yield return Measure(s => fast = s);
                float expected = 1f / Hero.AttackSpeedMultiplier;
                Debug.Log($"[report] {champion}: {slow:0.000} s between attacks -> {fast:0.000} s, a factor of {fast / slow:0.000} where {expected:0.000} is due");
                Assert.AreEqual(expected, fast / slow, 0.04f, "at level " + level);
            }
            Assert.AreEqual(1f + SiegeHero.MaxAttackSpeed, Hero.AttackSpeedMultiplier, 0.0001f);
        }

        static IEnumerator Ticks(Ability tether, Action<int> done)
        {
            int hits = 0;
            void Note(Health victim, float dealt, GameObject source) { if (source == Me && victim.ResolvingBasic) hits++; }
            Dummy(Spot + Ahead * 1.8f);
            Physics.SyncTransforms();
            Health.DamageResolved += Note;
            tether.ReplayActivate();
            yield return Wait(3f);
            Health.DamageResolved -= Note;
            Assert.Greater(hits, 5);
            done(hits);
            tether.ReplayCancel();
            ClearEnemies();
            yield return Wait(8f);
        }

        // --- Armour, cooldowns and movement -----------------------------------------------------------------------------

        // Levels don't give these, only equipment does. The test lets a level give them, so it needs no item. The basic attack
        // comes back faster only by the attack speed a level's Agility gives.
        [UnityTest, Timeout(300000)]
        public IEnumerator CooldownReduction_ReachesEverythingButTheVigilBolt([ValueSource(nameof(Champions))] string champion)
        {
            yield return StartRun(champion);
            Health health = Me.GetComponent<Health>();
            float Taken()
            {
                health.ResetHealth();
                float full = health.Current;
                health.Strike(Hit.Direct(20f), null, null, true);
                return full - health.Current;
            }
            MethodInfo start = typeof(Ability).GetMethod("StartCooldown", Any);
            Dictionary<Ability, float> Lengths()
            {
                var lengths = new Dictionary<Ability, float>();
                foreach (Ability a in Me.GetComponents<Ability>())
                {
                    start.Invoke(a, null);
                    lengths[a] = (float)typeof(Ability).GetField("nextUseTime", Any).GetValue(a) - Time.time;
                    a.ResetCooldown();
                }
                return lengths;
            }

            Dictionary<Ability, float> before = Lengths();
            float taken = Taken();
            FieldInfo perLevel = typeof(SiegeLevels).GetField("PerLevel", Any);
            object real = perLevel.GetValue(null);
            try
            {
                perLevel.SetValue(null, new SiegeStats { CooldownReduction = 0.25f, Armour = 0.2f, MoveSpeed = 0.1f });
                SetLevel(2);
                foreach (KeyValuePair<Ability, float> pair in Lengths())
                    Assert.AreEqual(before[pair.Key] * (pair.Key.KeyLabel == "LMB" ? 1f / Hero.AttackSpeedMultiplier : 0.75f), pair.Value, 0.02f, pair.Key.GetType().Name);
                Assert.AreEqual(taken * 0.8f, Taken(), 0.05f);
                Assert.AreEqual(1.1f, Hero.MoveSpeedMultiplier, 0.001f);

                // Both are capped.
                SetLevel(6);
                Assert.AreEqual(taken * (1f - SiegeHero.MaxArmour), Taken(), 0.05f);
                foreach (KeyValuePair<Ability, float> pair in Lengths())
                    if (pair.Key.KeyLabel != "LMB") Assert.AreEqual(before[pair.Key] * (1f - SiegeHero.MaxCooldownReduction), pair.Value, 0.02f, pair.Key.GetType().Name);
            }
            finally { perLevel.SetValue(null, real); }
        }

        // --- Health, healing, shields -------------------------------------------------------------------------------------

        [UnityTest, Timeout(300000)]
        public IEnumerator ALevel_GivesHealthDamageHealingAndShields_AndTheyEndWithTheRun([ValueSource(nameof(Champions))] string champion)
        {
            yield return StartRun(champion);
            Health health = Me.GetComponent<Health>();
            float own = health.Max;
            Assert.AreEqual(own, health.Current);
            health.TakeDamage(50f, null);
            float hurt = health.Current;
            float white = health.Recoverable;

            SetLevel(11);
            SiegeStats gained = SiegeLevels.Stats(11, Hero.Primary);
            Assert.AreEqual(own + gained.Health, health.Max, 0.01f);
            Assert.AreEqual(hurt + gained.Health, health.Current, 0.6f, "a level grants the health it adds");

            // Damage, by both shares.
            SiegeEnemy e = Dummy(Spot + Ahead * 6f);
            float Dealt(Hit hit)
            {
                float before = e.Health.Current;
                e.Health.Strike(hit, Me, null, true);
                return before - e.Health.Current;
            }
            Assert.AreEqual(10f * (1f + gained.AttackDamage), Dealt(Hit.Direct(10f).AsBasic()), 0.1f);
            Assert.AreEqual(10f * (1f + gained.AbilityDamage), Dealt(Hit.Direct(10f)), 0.1f);

            // Healing, by the healer's ability damage; a share of something isn't raised twice.
            Assume.That(white, Is.GreaterThan(30f));
            float scale = 1f + gained.AbilityDamage;
            Assert.AreEqual(4f * scale, health.Heal(4f, Me), 0.05f);
            Assert.AreEqual(4f * scale, health.Heal(4f), 0.05f, "a heal without a giver is the hero's own");
            Assert.AreEqual(4f, health.Heal(4f, Me, true), 0.05f);

            // A barrier of 20 takes as much more before it breaks.
            health.ResetHealth();
            float full = health.Current;
            Barrier.Grant(Me, 20f, 5f, 60f, Me);
            typeof(SiegeHero).GetProperty("Stats").SetValue(Hero, gained); // unchanged; armour stays out of it
            health.TakeDamage(20f * scale - 1f, null);
            Assert.AreEqual(full, health.Current, 0.05f, "the barrier broke early");

            // Falling and returning keeps it all.
            health.ResetHealth();
            Assert.AreEqual(own + gained.Health, health.Max, 0.01f);
            Assert.AreEqual(health.Max, health.Current, 0.01f);

            // Gone with the run.
            ClearEnemies();
            Object.DestroyImmediate(SiegeGame.Current.gameObject);
            yield return null;
            Assert.IsNull(Me.GetComponent<SiegeHero>());
            Assert.AreEqual(own, health.Max, 0.01f);
            Assert.AreEqual(1f, health.ShieldScale);
            Assert.IsNull(health.HealScale);
            foreach (Ability a in Me.GetComponents<Ability>())
            {
                Assert.AreEqual(1f, a.RunAttackSpeed);
                Assert.AreEqual(1f, a.RunCooldownScale);
            }
        }

        [UnityTest]
        public IEnumerator ANewRun_StartsFromNothing()
        {
            yield return StartRun("Torvald");
            float own = Me.GetComponent<Health>().Max;
            SetLevel(8);
            Hero.Award(400f, 0f);
            Assert.Greater(Me.GetComponent<Health>().Max, own);

            typeof(SiegeGame).GetMethod("Finish", Any).Invoke(SiegeGame.Current, new object[] { false });
            Assert.AreEqual("Over", Phase);
            Call("ChooseRematch");
            yield return UntilPlaying();
            Assert.AreEqual(1, Me.GetComponents<SiegeHero>().Length);
            Assert.AreEqual(1, Hero.Level);
            Assert.AreEqual(0, Hero.Xp + Hero.Gold);
            Assert.AreEqual(own, Me.GetComponent<Health>().Max, 0.01f);
            Assert.AreEqual(1f, Basic(Me).RunAttackSpeed);
        }

        // --- Awards -----------------------------------------------------------------------------------------------------

        [UnityTest]
        public IEnumerator AKill_PaysAtOnce_AndAFallingBossPaysForItsEscort()
        {
            yield return StartRun("Vael");
            var gains = new List<int>();
            Action<SiegeHero, int, int> note = (who, gold, xp) => gains.Add(gold);
            SiegeHero.Gained += note;
            SiegeEnemy marksman = SiegeGame.Current.SpawnEnemy(SiegeEnemyKind.Marksman, false, new Vector3(8f, 0f, 8f));
            marksman.Health.Strike(Hit.Direct(100000f), Me, null, true);
            int gold = Hero.Gold;
            Assert.AreEqual(SiegeRewards.GoldOf(SiegeEnemyKind.Marksman, false, 1, 1), gold, 1f);
            Assert.Greater(Hero.Xp, 0);
            Assert.AreEqual(gold, gains.Sum());

            // Poison, curses and the shrine kill for the players as well.
            SiegeEnemy alone = SiegeGame.Current.SpawnEnemy(SiegeEnemyKind.Swarmer, false, new Vector3(8f, 0f, 8f));
            alone.Health.TakeDamage(100000f, null, true);
            Assert.Greater(Hero.Gold, gold);

            gold = Hero.Gold;
            SiegeEnemy boss = SiegeGame.Current.SpawnEnemy(SiegeEnemyKind.BossBreaker, false, new Vector3(0f, 0f, 14f));
            for (int i = 0; i < 4; i++) SiegeGame.Current.SpawnEnemy(SiegeEnemyKind.Brute, false, new Vector3(-6f + i * 4f, 0f, 16f));
            boss.Health.Strike(Hit.Direct(1000000f), Me, null, true);
            float due = SiegeRewards.Gold(SiegeEnemyKind.BossBreaker, false, 1, 1) + 4f * SiegeRewards.Gold(SiegeEnemyKind.Brute, false, 1, 1);
            Assert.AreEqual(due, Hero.Gold - gold, 1.5f);
            SiegeHero.Gained -= note;
        }

        [UnityTest]
        public IEnumerator SmallAwards_AddUp_AndSpendingIsRefusedWithoutTheGold()
        {
            yield return StartRun("Vael");
            for (int i = 0; i < 100; i++) Hero.Award(0.3f, 0.7f);
            Assert.AreEqual(30, Hero.Gold);
            Assert.AreEqual(70, Hero.Xp);
            Assert.IsFalse(Hero.TrySpend(31));
            Assert.IsFalse(Hero.TrySpend(-1));
            Assert.IsTrue(Hero.TrySpend(30));
            Assert.AreEqual(0, Hero.Gold);
            Assert.AreEqual(70, Hero.Xp);
            Hero.Award(0f, 0f);
            Assert.AreEqual(70, Hero.Xp);
        }

        [UnityTest]
        public IEnumerator ACrowd_IsToldToTheOthersInOneMessage()
        {
            yield return StartRun("Vael");
            FieldInfo unsent = typeof(SiegeHero).GetField("unsent", Any), lastSent = typeof(SiegeHero).GetField("lastSent", Any);
            yield return Wait(0.3f);
            Hero.Award(1f, 1f);
            yield return null;
            Assert.IsFalse((bool)unsent.GetValue(Hero), "nothing was waiting, so it goes out at once");
            float sent = (float)lastSent.GetValue(Hero);
            for (int i = 0; i < 20; i++) Hero.Award(1f, 1f);
            Assert.AreEqual(21, Hero.Gold, "the server's own numbers never wait");
            yield return null;
            Assert.IsTrue((bool)unsent.GetValue(Hero));
            Assert.AreEqual(sent, (float)lastSent.GetValue(Hero));
            yield return Wait(0.3f);
            Assert.IsFalse((bool)unsent.GetValue(Hero));
        }

        [Test]
        public void Rewards_AreShared_AndSumToARunsWorth()
        {
            float Total(int wave, int players)
            {
                float gold = 0f;
                foreach (SiegeSpawn s in SiegeTuning.Plan(wave, players, 1f, new System.Random(wave + 100))) gold += SiegeRewards.Gold(s.Kind, s.Elite, wave, players);
                return gold;
            }

            float Kind(SiegeEnemyKind kind, bool elite = false) => SiegeRewards.Gold(kind, elite, 5, 1);
            Assert.Greater(Kind(SiegeEnemyKind.Marksman), Kind(SiegeEnemyKind.Swarmer));
            Assert.Greater(Kind(SiegeEnemyKind.Brute), 2f * Kind(SiegeEnemyKind.Marksman));
            Assert.Greater(Kind(SiegeEnemyKind.Brute, true), Kind(SiegeEnemyKind.Brute));
            Assert.Greater(Kind(SiegeEnemyKind.BossBreaker), 5f * Kind(SiegeEnemyKind.Brute));

            // The aim, reached whatever the plans hold: so much gold, and the level that comes with it, by the end of a wave.
            var aims = new Dictionary<int, (float gold, int level)> { { 5, (1200f, 6) }, { 10, (3000f, 11) }, { 15, (5500f, 15) } };
            float run = 0f, xp = 0f;
            for (int wave = 1; wave <= SiegeTuning.WaveCount; wave++)
            {
                float alone = Total(wave, 1);
                run += alone;
                foreach (SiegeSpawn s in SiegeTuning.Plan(wave, 1, 1f, new System.Random(wave + 100))) xp += SiegeRewards.Xp(s.Kind, s.Elite, wave, 1);
                Debug.Log($"[report] wave {wave,2}: {SiegeTuning.Plan(wave, 1, 1f, new System.Random(1)).Count,3} enemies, {alone,4:0} gold, {run,5:0} gold and {xp,5:0} XP so far, level {SiegeLevels.LevelOf(Mathf.FloorToInt(xp))}; each of three players {Total(wave, 3),4:0}");
                for (int players = 2; players <= SiegeTuning.MaxPlayers; players++) Assert.AreEqual(alone, Total(wave, players), alone * 0.12f, $"{players} players should earn about the same each, wave {wave}");
                Assert.Greater(alone, 100f);
                if (!aims.TryGetValue(wave, out (float gold, int level) aim)) continue;
                Assert.AreEqual(aim.gold, run, aim.gold * 0.1f, "gold by the end of wave " + wave);
                Assert.AreEqual(aim.level, SiegeLevels.LevelOf(Mathf.FloorToInt(xp)), 1f, "level by the end of wave " + wave);
            }
        }

        // --- What a player reads ------------------------------------------------------------------------------------------

        [Test]
        public void Levels_AreDescribedByTheirNumbers()
        {
            // Without what the attributes come to, but for the LMB damage: with the primary one's points it is what a level is worth.
            string Rest(float share, SiegeAttribute primary, int levels) =>
                ((share - SiegeAttributes.PrimaryDamage(primary) * SiegeAttributes.PrimaryPerLevel) * levels * 100f).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
            Assert.AreEqual($"+2 Strength, +1 Agility, +1 Intelligence, +5 maximum health, +{Rest(0.05f, SiegeAttribute.Strength, 1)}% LMB damage (+5% with Strength)", SiegeLevels.Describe(1, SiegeAttribute.Strength));
            Assert.AreEqual($"+2 Strength, +4 Agility, +2 Intelligence\n+10 maximum health, +{Rest(0.045f, SiegeAttribute.Agility, 2)}% LMB damage (+9% with Agility)", SiegeLevels.Describe(2, SiegeAttribute.Agility, "\n"));
            int cost = SiegeLevels.Cost(1);
            Assert.AreEqual(1, SiegeLevels.LevelOf(cost - 1));
            Assert.AreEqual(2, SiegeLevels.LevelOf(cost));
            Assert.AreEqual(0, SiegeLevels.Into(cost));
            Assert.AreEqual(5, SiegeLevels.Into(cost + 5));
            Assert.AreEqual(SiegeLevels.MaxLevel, SiegeLevels.LevelOf(int.MaxValue));
            Assert.AreEqual(1f, SiegeLevels.Progress(int.MaxValue));
        }

        [Test]
        public void HealthMarks_ThinOutOnlyBeyondTheArenasTotals()
        {
            foreach (CharacterSelectView.CharacterInfo info in CharacterSelectView.Roster)
            {
                GameObject go = Object.Instantiate(Resources.Load<GameObject>(info.prefabPath));
                spawned.Add(go);
                Assert.AreEqual(Health.ChunkSize, Health.ChunkFor(go.GetComponent<Health>().Max + 50f), KeyOf(info)); // 50: the largest upgrade
            }
            foreach (float max in new[] { 320f, 500f, 700f, 1500f, 6000f, 12000f, 30000f })
                Assert.That(max / Health.ChunkFor(max), Is.InRange(10f, 32f), max + " health");
        }

        // --- The arena ----------------------------------------------------------------------------------------------------

        [Test]
        public void WithoutARun_NothingIsScaled()
        {
            foreach (CharacterSelectView.CharacterInfo info in CharacterSelectView.Roster)
            {
                GameObject go = Object.Instantiate(Resources.Load<GameObject>(info.prefabPath));
                spawned.Add(go);
                Health health = go.GetComponent<Health>();
                Assert.IsNull(go.GetComponent<SiegeHero>());
                Assert.IsNull(health.HealScale);
                Assert.AreEqual(1f, health.ShieldScale);
                Assert.AreEqual(1f, SiegeHero.DealtScale(go, health));
                foreach (Ability a in go.GetComponents<Ability>())
                {
                    Assert.AreEqual(1f, (float)typeof(Ability).GetProperty("AttackSpeed", Any).GetValue(a), a.GetType().Name);
                    Assert.AreEqual(1f, (float)typeof(Ability).GetProperty("CooldownFactor", Any).GetValue(a), a.GetType().Name);
                    Assert.AreEqual(1f, a.RunAttackSpeed);
                }
            }
        }
    }
}
