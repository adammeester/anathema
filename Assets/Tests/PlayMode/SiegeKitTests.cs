using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Anathema.Abilities;
using Anathema.Abilities.Bullgryn;
using Anathema.Abilities.GreyKnightInterceptor;
using Anathema.Abilities.Hospitaller;
using Anathema.Abilities.KhorneBerserker;
using Anathema.Abilities.SanguinaryGuard;
using Anathema.Abilities.Sorcerer;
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
    // What kits do differently in a Siege run (Ability.SiegeRules), that a counter finds the enemy it caught, and that none of
    // it reaches the arena. Played alone, which is a hosted session: the messages that name an enemy by its id are the real
    // ones, but another machine's copy of it isn't covered.
    public class SiegeKitTests
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;

        static readonly Vector3 Spot = new Vector3(0f, 0.1f, -8f), Ahead = Vector3.back;

        static string KeyOf(CharacterSelectView.CharacterInfo info) => info.prefabPath.Substring(info.prefabPath.LastIndexOf('_') + 1);
        static string[] Champions => Array.ConvertAll(CharacterSelectView.Roster, KeyOf);

        NetGame game;
        readonly List<GameObject> spawned = new List<GameObject>();

        object Field(string name) => typeof(NetGame).GetField(name, Any).GetValue(game);
        void SetField(string name, object value) => typeof(NetGame).GetField(name, Any).SetValue(game, value);
        object Call(string name, params object[] args) => typeof(NetGame).GetMethod(name, Any).Invoke(game, args);

        static GameObject Me => NetPlayer.Local.gameObject;
        static Health Body => NetPlayer.Local.Health;
        static SiegeGame Run => SiegeGame.Current;

        [SetUp]
        public void SetUp()
        {
            SiegeProfile.Prefix = SiegeDifficultyRuleTests.TestPrefix; // the player's own account is never touched
            SiegeProfile.Clear();
            PlayerAccount.Clear();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            Time.captureDeltaTime = 0f;
            foreach (GameObject go in spawned) if (go != null) Object.DestroyImmediate(go);
            spawned.Clear();
            PlayerAccount.Clear();
            SiegeProfile.Clear();
            SiegeProfile.Prefix = SiegeProfile.RealPrefix;
            if (game == null) yield break;
            game.GetComponent<NetworkManager>().Shutdown();
            yield return null;
            yield return null;
            if (game != null) Object.Destroy(game.gameObject);
            game = null;
            Scene last = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("After siege kits " + Time.frameCount));
            yield return SceneManager.UnloadSceneAsync(last);
        }

        // Into the first countdown of a solo run, which then never ends, with every ability known.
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
            for (float end = Time.realtimeSinceStartup + 20f; Field("phase").ToString() != "Playing" && Time.realtimeSinceStartup < end;)
            {
                if (Field("phase").ToString() == "Prep")
                {
                    SetField("countdownEnd", 0f);
                    if ((bool)Field("prepLocked")) SetField("prepGoTime", 0f);
                }
                yield return null;
            }
            Assert.AreEqual("Playing", Field("phase").ToString());
            typeof(SiegeGame).GetProperty("StageEnds", Any).SetValue(Run, float.MaxValue);
            Time.captureDeltaTime = 0.02f;
            yield return null;
            yield return null;
            Me.GetComponent<SiegeHero>().GrantRanks(1);
            LogAssert.ignoreFailingMessages = true; // SiegeRunTests watches for errors
            Stand(Me, Spot);
        }

        // Aim is the mouse seen through the camera, which means nothing in a headless run: hold it straight ahead.
        static void Stand(GameObject who, Vector3 at, float aimAt = 3f)
        {
            var aim = who.GetComponent<MouseAim>();
            aim.enabled = false;
            var controller = who.GetComponent<CharacterController>();
            if (controller != null) controller.enabled = false;
            who.transform.SetPositionAndRotation(at, Quaternion.LookRotation(Ahead));
            if (controller != null) controller.enabled = true;
            typeof(MouseAim).GetProperty("AimDirection").SetValue(aim, Ahead);
            typeof(MouseAim).GetProperty("AimPoint").SetValue(aim, at + Ahead * aimAt);
            Physics.SyncTransforms();
        }

        static SiegeEnemy Enemy(float ahead, float aside = 0f, SiegeEnemyKind kind = SiegeEnemyKind.Swarmer)
        {
            Vector3 at = Me.transform.position + Ahead * ahead + Vector3.right * aside;
            at.y = 0f;
            SiegeEnemy e = Run.SpawnEnemy(kind, false, at);
            e.enabled = false;
            e.Health.SetRunMaxHealth(4000f);
            Physics.SyncTransforms();
            return e;
        }

        static IEnumerator Wait(float seconds)
        {
            for (float until = Time.time + seconds; Time.time < until;) yield return null;
            yield return null;
        }

        static float Read(Ability on, string field) => Convert.ToSingle(SiegeRankTable.FindField(on.GetType(), field).GetValue(on));
        static float Lost(Health of) => of.Max - of.Current;
        static void HitMe(SiegeEnemy by, float damage) => Body.Strike(Hit.Direct(damage), by.gameObject, null, true);

        // A champion outside any session, as the arena's offline tests have it, and somebody to fight.
        GameObject ArenaChampion(string name)
        {
            GameObject go = Object.Instantiate(Resources.Load<GameObject>("Net/Player_" + name), Spot, Quaternion.LookRotation(Ahead));
            spawned.Add(go);
            Stand(go, Spot);
            return go;
        }

        Health Dummy(float ahead, float aside = 0f)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            go.transform.position = Spot + Ahead * ahead + Vector3.right * aside + Vector3.up;
            Health h = go.AddComponent<Health>();
            h.Configure(1000f, 2);
            spawned.Add(go);
            Physics.SyncTransforms();
            return h;
        }

        // --- Counters -----------------------------------------------------------------------------------------------------

        // The enemy whose blow was caught gets the answer: it used to arrive as nobody.
        [UnityTest, Timeout(120000)]
        public IEnumerator ACounter_AnswersTheEnemyItCaught(
            [Values("GreyKnight", "KhorneBerserker", "Hospitaller", "SkitariiRanger", "OrkNob", "Mandrake")] string champion)
        {
            yield return StartRun(champion);
            SiegeEnemy e = Enemy(3f);
            var counter = Me.GetComponent<Counter>();
            counter.ReplayActivate();
            Assert.IsTrue(counter.IsGuarding);
            Vector3 from = Me.transform.position;
            float before = Body.Current;
            HitMe(e, 10f);
            Assert.AreEqual(before, Body.Current, 0.01f, "the hit got through the guard");
            for (int i = 0; i < 5; i++) yield return null;

            switch (champion)
            {
                case "GreyKnight": Assert.AreEqual(Read(counter, "riposteDamage"), Lost(e.Health), 0.05f); break;
                case "KhorneBerserker": Assert.AreEqual(Read(counter, "retaliationDamage"), Lost(e.Health), 0.05f); break;
                case "Hospitaller":
                    Assert.AreEqual(Read(counter, "smiteDamage"), Lost(e.Health), 0.05f);
                    Assert.IsTrue(Silenced.IsSilenced(e.gameObject));
                    break;
                case "OrkNob": Assert.IsNotNull(e.GetComponent<Slowed>()); break;
                case "Mandrake": Assert.Greater(Vector3.Distance(from, Me.transform.position), 1f, "he stayed where he was"); break;
                case "SkitariiRanger":
                    yield return Wait(1f);
                    Assert.Greater(Lost(e.Health), 1f, "no shot came back");
                    break;
            }
        }

        // --- Hospitaller ----------------------------------------------------------------------------------------------------

        [UnityTest, Timeout(120000)]
        public IEnumerator ABeam_MovesOnFromAFallenEnemy_ForTheTimeItHasLeft()
        {
            yield return StartRun("Hospitaller");
            var tether = Me.GetComponent<SanctifiedTether>();
            SiegeEnemy first = Enemy(4f), near = Enemy(4f, 3f), further = Enemy(4f, -5f);
            tether.ReplayActivate();
            Assert.AreSame(first.Health, tether.Target);
            yield return Wait(1f);
            Assert.AreEqual(0f, Lost(near.Health), "it holds one enemy at a time");
            first.Health.Strike(Hit.Direct(100000f), Me);
            yield return null;
            yield return null;
            Assert.AreSame(near.Health, tether.Target);
            yield return Wait(1f);
            Assert.Greater(Lost(near.Health), 0f);
            Assert.AreEqual(0f, Lost(further.Health));
            // Four seconds in all, not four more.
            yield return Wait(2.2f);
            Assert.IsNull(tether.Target, "moving on made the beam last longer");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator ABeam_EndsWithItsEnemy_WhenNobodyIsNear()
        {
            yield return StartRun("Hospitaller");
            var tether = Me.GetComponent<SanctifiedTether>();
            SiegeEnemy first = Enemy(4f), far = Enemy(-5f);
            Assert.Greater(Vector3.Distance(first.transform.position, far.transform.position), SanctifiedTether.MoveReach);
            tether.ReplayActivate();
            first.Health.Strike(Hit.Direct(100000f), Me);
            yield return null;
            yield return null;
            Assert.IsNull(tether.Target);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator BurningEnemies_BuildsFaith()
        {
            yield return StartRun("Hospitaller");
            SiegeEnemy e = Enemy(4f);
            Me.GetComponent<SanctifiedTether>().ReplayActivate();
            Assert.AreEqual(0, Faith.For(Me).Stacks);
            yield return Wait(3.9f);
            // 3 damage a tick, a little more with every stack: 20 of it make one.
            Assert.That(Faith.For(Me).Stacks, Is.InRange(2, 3), $"{Lost(e.Health)} damage dealt");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Martyrdom_Alone_BurnsWithHerOwnPain()
        {
            yield return StartRun("Hospitaller");
            var martyrdom = Me.GetComponent<Martyrdom>();
            SiegeEnemy e = Enemy(3f);
            Me.GetComponent<Energy>().Gain(1000f); // a full bar, whatever share of it a run pays
            martyrdom.ReplayActivate();
            yield return Wait(Read(martyrdom, "gatherTime") + 0.1f);
            float before = Body.Current;
            HitMe(e, 50f);
            float taken = before - Body.Current;
            Assert.Greater(taken, 5f);
            Assert.AreEqual(0f, Lost(e.Health));
            yield return Wait(Read(martyrdom, "duration") + 0.2f);
            float expected = Read(martyrdom, "burstBaseDamage") + taken * Read(martyrdom, "burstPerAbsorbed");
            Assert.AreEqual(expected, Lost(e.Health), 0.1f);
        }

        // --- Sanguinary Guard ------------------------------------------------------------------------------------------------

        [UnityTest, Timeout(120000)]
        public IEnumerator Chalice_Alone_CutsEnemies_AndFillsVitae([Values(0, 2, 6)] int enemies)
        {
            yield return StartRun("SanguinaryGuard");
            var chalice = Me.GetComponent<ChaliceOffering>();
            var vitae = Me.GetComponent<Vitae>();
            var near = new List<SiegeEnemy>();
            for (int i = 0; i < enemies; i++) near.Add(Enemy(2f * Mathf.Cos(i), 2f * Mathf.Sin(i)));
            SiegeEnemy far = Enemy(8f);
            float health = Body.Current, filled = vitae.Current;
            chalice.ReplayActivate();
            yield return Wait(0.45f);

            Assert.AreEqual(0f, Lost(far.Health));
            foreach (SiegeEnemy e in near) Assert.AreEqual(12f, Lost(e.Health), 0.05f);
            float cost = enemies > 0 ? Read(chalice, "cost") : 0f;
            Assert.AreEqual(cost, health - Body.Current, 0.05f, "paid");
            Assert.AreEqual(enemies > 0 ? chalice.ChargeCapacity - 1 : chalice.ChargeCapacity, chalice.ChargesReady);
            Assert.AreEqual(cost + ChaliceOffering.VitaePerCut * Mathf.Min(enemies, ChaliceOffering.MaxCutVitae), vitae.Current - filled, 0.5f);
        }

        // --- Smaller ones ------------------------------------------------------------------------------------------------------

        [UnityTest, Timeout(120000)]
        public IEnumerator DustForm_Alone_MendsHim()
        {
            yield return StartRun("Sorcerer");
            SiegeEnemy e = Enemy(6f, 6f);
            HitMe(e, 30f);
            float hurt = Body.Current;
            var dust = Me.GetComponent<DustForm>();
            dust.ReplayActivate();
            yield return Wait(1f);
            Assert.AreEqual(Read(dust, "allyHeal"), Body.Current - hurt, 1f);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator TheBullgryn_StunsABossHeCantMove([Values] bool charge)
        {
            yield return StartRun("Bullgryn");
            SiegeEnemy boss = Enemy(4f, 0f, SiegeEnemyKind.BossBreaker);
            Vector3 stood = boss.transform.position;
            Ability used = charge ? (Ability)Me.GetComponent<BullCharge>() : Me.GetComponent<ChainHaul>();
            used.ReplayActivate();
            bool stunned = false;
            for (float until = Time.time + 1.5f; Time.time < until && !stunned;)
            {
                stunned = Stunned.IsStunned(boss.gameObject);
                yield return null;
            }
            Assert.IsTrue(stunned);
            Assert.AreEqual(Read(used, "damage"), Lost(boss.Health), 0.05f);
            Assert.Less(Vector3.Distance(stood, boss.transform.position), 0.1f);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator EndlessHour_KnowsTheBullgrynsUltimate()
        {
            yield return StartRun("Bullgryn");
            var hero = Me.GetComponent<SiegeHero>();
            hero.Items.Set(null);
            hero.Items.Put(hero.Items.DealFor(SiegeItemCatalog.Get(SiegeItemCatalog.EndlessHour)).Place, SiegeItemCatalog.EndlessHour);
            hero.Changed();
            FieldInfo next = typeof(Ability).GetField("nextUseTime", Any);
            var wall = Me.GetComponent<LivingWall>();
            var bash = Me.GetComponents<Ability>().First(a => SiegeBoons.SlotOf(a) == "Q");
            Me.GetComponent<Energy>().Gain(1000f); // a full bar, whatever share of it a run pays

            next.SetValue(bash, Time.time + 30f);
            wall.ReplayActivate();
            yield return Wait(1.2f);
            Assert.IsTrue(wall.WallStanding);
            Assert.AreEqual(0f, bash.CooldownRemaining, 0.001f);

            next.SetValue(bash, Time.time + 30f);
            wall.ReplayActivate(); // the shove
            yield return null;
            yield return null;
            Assert.IsTrue(wall.WallShoved);
            Assert.Greater(bash.CooldownRemaining, 20f, "the shove counted as the ultimate");
        }

        // The card mends the same amount whatever the hero's healing is.
        [UnityTest, Timeout(120000)]
        public IEnumerator KeepersCovenant_MendsTheSame_ForAHealer()
        {
            yield return StartRun("Hospitaller");
            Me.GetComponent<SiegeHero>().Award(0f, 20000f);
            Assert.Greater(SiegeHero.HealingScale(Me), 1.1f);
            typeof(SiegeGame).GetMethod("StartWave", Any).Invoke(Run, null);
            yield return null;
            Assert.AreEqual(SiegeStage.Wave, Run.Stage);
            float shrine = Run.Shrine.Max * 0.5f;
            Run.Shrine.Set(shrine);
            typeof(SiegeBoons).GetMethod("Covenant", Any).Invoke(Me.GetComponent<SiegeBoons>(), null);
            Assert.AreEqual(shrine + SiegeBoonTuning.CovenantMend, Run.Shrine.Current, 0.01f);
        }

        [Test]
        public void EverySiegeText_BelongsToAnAbility()
        {
            foreach (string ability in new[] { nameof(SanctifiedTether), nameof(Martyrdom), nameof(ChaliceOffering), nameof(DustForm), nameof(BullCharge), nameof(ChainHaul) })
                StringAssert.StartsWith("Siege: ", SiegeKitText.For(ability, false));
            Assert.IsEmpty(SiegeKitText.For(nameof(ChaliceOffering), true));
            Assert.IsEmpty(SiegeKitText.For(nameof(AxeChop), false));
        }

        // --- The arena ----------------------------------------------------------------------------------------------------------

        [Test]
        public void TheRules_AreOnForARunOnly([ValueSource(nameof(Champions))] string champion)
        {
            GameObject go = ArenaChampion(champion);
            Ability[] kit = go.GetComponents<Ability>();
            Assert.IsTrue(kit.All(a => !a.SiegeRules), "on in the arena");
            var hero = go.AddComponent<SiegeHero>();
            Assert.IsTrue(kit.All(a => a.SiegeRules), "off in a run");
            Object.DestroyImmediate(hero);
            Assert.IsTrue(kit.All(a => !a.SiegeRules), "left on after the run");
        }

        [UnityTest]
        public IEnumerator InTheArena_ChaliceOffering_NeedsATeammate()
        {
            GameObject guard = ArenaChampion("SanguinaryGuard");
            Health enemy = Dummy(2f);
            yield return null;
            var health = guard.GetComponent<Health>();
            float before = health.Current;
            var chalice = guard.GetComponent<ChaliceOffering>();
            chalice.ReplayActivate();
            yield return Wait(0.6f);
            Assert.AreEqual(0f, Lost(enemy));
            Assert.AreEqual(before, health.Current, 0.01f);
            Assert.AreEqual(chalice.ChargeCapacity, chalice.ChargesReady);
        }

        [UnityTest]
        public IEnumerator InTheArena_TheTether_StaysWithItsTarget_AndBuildsNoFaith()
        {
            GameObject sister = ArenaChampion("Hospitaller");
            Health first = Dummy(4f), near = Dummy(4f, 3f);
            yield return null;
            var tether = sister.GetComponent<SanctifiedTether>();
            tether.ReplayActivate();
            Assert.AreSame(first, tether.Target);
            yield return Wait(2.5f);
            Assert.Greater(Lost(first), 20f);
            Assert.AreEqual(0, Faith.For(sister).Stacks);
            first.Strike(Hit.Direct(100000f), sister);
            yield return null;
            yield return null;
            Assert.IsNull(tether.Target);
            Assert.AreEqual(0f, Lost(near));
        }

        [UnityTest]
        public IEnumerator InTheArena_Martyrdom_CountsOnlySharedPain()
        {
            GameObject sister = ArenaChampion("Hospitaller");
            Health enemy = Dummy(3f);
            yield return null;
            var martyrdom = sister.GetComponent<Martyrdom>();
            sister.GetComponent<Energy>().Gain(1000f); // a full bar, whatever share of it a run pays
            martyrdom.ReplayActivate();
            yield return Wait(Read(martyrdom, "gatherTime") + 0.1f);
            sister.GetComponent<Health>().Strike(Hit.Direct(50f), enemy.gameObject);
            yield return Wait(Read(martyrdom, "duration") + 0.2f);
            Assert.AreEqual(Read(martyrdom, "burstBaseDamage"), Lost(enemy), 0.1f);
        }

        [UnityTest]
        public IEnumerator InTheArena_DustForm_DoesntHealTheSorcerer()
        {
            GameObject sorcerer = ArenaChampion("Sorcerer");
            Health enemy = Dummy(6f, 6f);
            yield return null;
            var health = sorcerer.GetComponent<Health>();
            health.Strike(Hit.Direct(30f), enemy.gameObject);
            float hurt = health.Current;
            sorcerer.GetComponent<DustForm>().ReplayActivate();
            yield return Wait(1f);
            Assert.LessOrEqual(health.Current, hurt + 0.01f);
        }
    }
}
