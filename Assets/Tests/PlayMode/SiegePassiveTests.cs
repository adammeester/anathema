using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Anathema.Abilities;
using Anathema.Abilities.Bullgryn;
using Anathema.Abilities.Hospitaller;
using Anathema.Abilities.OrkNob;
using Anathema.Abilities.PlagueSurgeon;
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
using Id = Anathema.Siege.SiegePassiveCatalog;
using T = Anathema.Siege.SiegePassiveTuning;

namespace Anathema.Tests
{
    // The passives a champion starts a Siege run with: what is on offer, what an account may do with it, what the server
    // accepts, and that each one does what its text says. Played alone, which is a hosted session: the server's side and
    // the owner's are the real ones but share a machine. What goes over to a joined client (the loadout, and the cues of
    // Faith Rewarded and Shared Rot) isn't covered.
    public class SiegePassiveTests
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
        const float Tolerance = 0.05f;

        static readonly Vector3 Spot = new Vector3(0f, 0.1f, -8f), Ahead = Vector3.back;

        static string KeyOf(CharacterSelectView.CharacterInfo info) => info.prefabPath.Substring(info.prefabPath.LastIndexOf('_') + 1);
        static string[] Champions => Array.ConvertAll(CharacterSelectView.Roster, KeyOf);
        static int[] Ids => SiegePassiveCatalog.All.Select(p => p.Id).ToArray();

        NetGame game;

        object Field(string name) => typeof(NetGame).GetField(name, Any).GetValue(game);
        void SetField(string name, object value) => typeof(NetGame).GetField(name, Any).SetValue(game, value);
        object Call(string name, params object[] args) => typeof(NetGame).GetMethod(name, Any).Invoke(game, args);
        string Phase => Field("phase").ToString();

        static GameObject Me => NetPlayer.Local.gameObject;
        static Health Body => NetPlayer.Local.Health;
        static SiegeHero Hero => SiegeHero.Of(Me);
        static SiegePassives Mine => SiegePassives.Of(Me);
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
            SceneManager.SetActiveScene(SceneManager.CreateScene("After siege passives " + Time.frameCount));
            yield return SceneManager.UnloadSceneAsync(last);
        }

        // --- What is on offer ---------------------------------------------------------------------------------------------

        [Test]
        public void EveryChampion_HasSix_TwoOfThemTheirOwn()
        {
            foreach (string champion in Champions)
            {
                List<SiegePassive> six = SiegePassiveCatalog.For(champion);
                Assert.AreEqual(SiegePassiveCatalog.PerChampion, six.Count, champion);
                Assert.AreEqual(2, six.Count(p => p.Champion == champion), champion);
                Assert.AreEqual(6, six.Select(p => p.Name).Distinct().Count(), champion);
                // Seven won runs' pay for the set, at about 100 a win.
                CollectionAssert.AreEquivalent(new[] { T.Small, T.Small, T.Medium, T.Medium, T.Medium, T.Large }, six.Select(p => p.Price), champion);
                Assert.AreEqual(680, six.Sum(p => p.Price), champion);
            }
            Assert.AreEqual(4 + 2 * Champions.Length, SiegePassiveCatalog.All.Count);
            Assert.IsTrue(SiegePassiveCatalog.All.All(p => p.Champion == null || Champions.Contains(p.Champion)), "a passive for nobody in the roster");
        }

        [Test]
        public void EveryPassive_IsWellFormed()
        {
            var names = new HashSet<string>(SiegeBoonCatalog.All.Select(b => b.Name).Concat(SiegeItemCatalog.All.Select(i => i.Name)));
            for (int i = 0; i < SiegePassiveCatalog.All.Count; i++)
            {
                SiegePassive p = SiegePassiveCatalog.All[i];
                Assert.AreEqual(i, p.Id);
                Assert.AreSame(p, SiegePassiveCatalog.Get(i));
                Assert.IsTrue(names.Add(p.Name), p.Name + " is also the name of something else in a run");
                Assert.IsNotEmpty(p.Description);
                Assert.LessOrEqual(p.Description.Length, 190, p.Name);
                StringAssert.DoesNotContain("{", p.Description);
                CollectionAssert.Contains(new[] { T.Small, T.Medium, T.Large }, p.Price);
                Assert.IsNotNull(Resources.Load<Texture2D>(p.Picture), p.Name + " has no picture at " + p.Picture);
                Assert.Greater(p.Tint.a, 0f, p.Name);
            }
            Assert.IsNull(SiegePassiveCatalog.Get(-1));
            Assert.IsNull(SiegePassiveCatalog.Get(SiegePassiveCatalog.All.Count));
        }

        // Saved in accounts: a change here takes something away from somebody.
        [Test]
        public void Ids_AreTheOnesAlreadySaved()
        {
            string[] saved =
            {
                "Starting Purse", "Stored Energy", "Second Skin", "Head Start", "Point Blank", "Stunning Reply", "Blood Trail", "Open Wounds",
                "Shared Rot", "Parting Gift", "Charged Arrival", "Living Current", "Pinning Fire", "Through Shot", "Binding Light", "Faith Rewarded",
                "Venomous Reply", "Unseen Recovery", "Shrine Cover", "Stored Impact", "Cursed Wake", "Wandering Curse", "Full Chalice", "Crowded Arc",
                "Loaded Guard", "Come Closer",
            };
            CollectionAssert.AreEqual(saved, SiegePassiveCatalog.All.Take(saved.Length).Select(p => p.Name));
        }

        [Test]
        public void ALoadout_FitsOneNumber()
        {
            foreach (int[] ids in new[] { new int[0], new[] { 0 }, new[] { 3, 25, 0 }, new[] { 1, 1 }, new[] { 25, 24, 23, 22 } })
                CollectionAssert.AreEqual(ids, SiegePassiveCatalog.Unpack(SiegePassiveCatalog.Pack(ids)));
            Assert.AreEqual(0, SiegePassiveCatalog.Pack(new int[0]));
        }

        [Test]
        public void OnlyALoadoutThatCouldBeEquipped_IsAccepted()
        {
            Assert.IsTrue(SiegePassiveCatalog.Accepts("Psyker", new int[0]));
            Assert.IsTrue(SiegePassiveCatalog.Accepts("Psyker", new[] { Id.Purse, Id.LivingCurrent, Id.ChargedArrival }));
            Assert.IsFalse(SiegePassiveCatalog.Accepts("Psyker", new[] { Id.Purse, Id.Reserve, Id.SecondSkin, Id.HeadStart }), "four");
            Assert.IsFalse(SiegePassiveCatalog.Accepts("Psyker", new[] { Id.Purse, Id.Purse }), "the same one twice");
            Assert.IsFalse(SiegePassiveCatalog.Accepts("Psyker", new[] { Id.PointBlank }), "another champion's");
            Assert.IsFalse(SiegePassiveCatalog.Accepts("Psyker", new[] { 200 }), "unknown");
            Assert.IsFalse(SiegePassiveCatalog.Accepts("Psyker", new[] { -1 }), "unknown");
            Assert.IsFalse(SiegePassiveCatalog.Accepts(null, new[] { Id.Purse }), "nobody's");
            Assert.IsFalse(SiegePassiveCatalog.Accepts("Psyker", null));
        }

        // An account from another version, or one edited by hand.
        [Test]
        public void WhatThisVersionDoesNotKnow_IsLeftOutOfTheLoadout()
        {
            PlayerAccount.Earn(0, 1000);
            foreach (int id in new[] { 77, Id.PointBlank, Id.Purse, Id.Reserve, Id.SecondSkin, Id.HeadStart }) PlayerAccount.TryUnlock("Psyker", id, 0);
            PlayerAccount.SetEquipped("Psyker", new[] { 77, Id.PointBlank, Id.Purse, Id.Reserve, Id.SecondSkin, Id.HeadStart });
            CollectionAssert.AreEqual(new[] { Id.Purse, Id.Reserve, Id.SecondSkin }, SiegePassiveCatalog.Loadout("Psyker"));
            Assert.IsEmpty(SiegePassiveCatalog.Loadout("Mandrake"));
        }

        // --- Buying and equipping -------------------------------------------------------------------------------------------

        IEnumerator Menu()
        {
            SceneManager.LoadScene(NetGame.MenuScene);
            yield return null;
            yield return null;
            game = NetGame.Instance;
        }

        void Click(string champion, int passive) => Call("Unlock", champion, SiegePassiveCatalog.Get(passive));

        [UnityTest, Timeout(60000)]
        public IEnumerator AnUnlock_AsksTwice_IsPaidOnce_AndIsForOneChampion()
        {
            yield return Menu();
            PlayerAccount.Earn(0, 200);
            Click("Psyker", Id.ChargedArrival);
            Assert.AreEqual(200, PlayerAccount.Balance, "paid without asking");
            Assert.IsFalse(PlayerAccount.Owns("Psyker", Id.ChargedArrival));

            // Asking about another one is a new question, and an old question lapses.
            Click("Psyker", Id.Purse);
            Click("Psyker", Id.ChargedArrival);
            Assert.AreEqual(200, PlayerAccount.Balance);
            SetField("askedUntil", 0f);
            Click("Psyker", Id.ChargedArrival);
            Assert.AreEqual(200, PlayerAccount.Balance);

            Click("Psyker", Id.ChargedArrival);
            Assert.AreEqual(200 - T.Medium, PlayerAccount.Balance);
            Assert.IsTrue(PlayerAccount.Owns("Psyker", Id.ChargedArrival));
            CollectionAssert.AreEqual(new[] { Id.ChargedArrival }, SiegePassiveCatalog.Loadout("Psyker"), "put straight into a free place");
            foreach (string other in Champions.Where(c => c != "Psyker")) Assert.IsEmpty(PlayerAccount.Owned(other), other);

            // Once more changes nothing, and neither does one that can't be paid for.
            Click("Psyker", Id.ChargedArrival);
            Click("Psyker", Id.ChargedArrival);
            Click("Psyker", Id.LivingCurrent);
            Click("Psyker", Id.LivingCurrent);
            Assert.AreEqual(200 - T.Medium, PlayerAccount.Balance);
            Assert.AreEqual(1, PlayerAccount.Owned("Psyker").Count);
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator NoMoreThanThree_AreEquipped()
        {
            yield return Menu();
            PlayerAccount.Earn(0, 680);
            foreach (SiegePassive p in SiegePassiveCatalog.For("OrkNob"))
            {
                Click("OrkNob", p.Id);
                Click("OrkNob", p.Id);
            }
            Assert.AreEqual(0, PlayerAccount.Balance);
            Assert.AreEqual(6, PlayerAccount.Owned("OrkNob").Count);
            int[] first = SiegePassiveCatalog.For("OrkNob").Take(3).Select(p => p.Id).ToArray();
            CollectionAssert.AreEqual(first, PlayerAccount.Equipped("OrkNob"));

            Call("Equip", "OrkNob", first, Id.HeadStart, true);
            CollectionAssert.AreEqual(first, PlayerAccount.Equipped("OrkNob"));
            Call("Equip", "OrkNob", first, first[0], false);
            Call("Equip", "OrkNob", SiegePassiveCatalog.Loadout("OrkNob"), Id.HeadStart, true);
            CollectionAssert.AreEqual(new[] { first[1], first[2], Id.HeadStart }, PlayerAccount.Equipped("OrkNob"));
        }

        // --- Into a run -------------------------------------------------------------------------------------------------------

        static void Give(string champion, params int[] ids)
        {
            foreach (int id in ids) Assert.IsTrue(PlayerAccount.TryUnlock(champion, id, 0) || PlayerAccount.Owns(champion, id));
            PlayerAccount.SetEquipped(champion, ids);
        }

        // Into the first countdown of a solo run, which then never ends, with these equipped.
        IEnumerator StartRun(string champion, params int[] ids)
        {
            yield return Menu();
            Give(champion, ids);
            Call("StartSolo");
            Call("SetMyCharacter", Array.IndexOf(Champions, champion));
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
            SetRun("StageEnds", float.MaxValue);
            Time.captureDeltaTime = 0.02f; // game time runs as fast as the frames do, and the same everywhere
            yield return null;
            yield return null;
            Stand(Spot);
        }

        static void SetRun(string property, object value) => typeof(SiegeGame).GetProperty(property, Any).SetValue(Run, value);

        // Aim is the mouse seen through the camera, which means nothing in a headless run: hold it straight ahead.
        static void Stand(Vector3 at, float aimAt = 1.8f)
        {
            var aim = Me.GetComponent<MouseAim>();
            aim.enabled = false;
            var controller = Me.GetComponent<CharacterController>();
            if (controller != null) controller.enabled = false;
            Me.transform.SetPositionAndRotation(at, Quaternion.LookRotation(Ahead));
            if (controller != null) controller.enabled = true;
            typeof(MouseAim).GetProperty("AimDirection").SetValue(aim, Ahead);
            typeof(MouseAim).GetProperty("AimPoint").SetValue(aim, at + Ahead * aimAt);
            Physics.SyncTransforms();
        }

        // An enemy that stands still `ahead` metres in front of the hero, and `aside` to the right of that.
        static SiegeEnemy Enemy(float ahead, float aside = 0f)
        {
            Vector3 at = Me.transform.position + Ahead * ahead + Vector3.right * aside;
            at.y = 0f;
            SiegeEnemy e = Run.SpawnEnemy(SiegeEnemyKind.Swarmer, false, at);
            e.enabled = false;
            e.Health.SetRunMaxHealth(4000f);
            Physics.SyncTransforms();
            return e;
        }

        static void ClearEnemies()
        {
            foreach (SiegeEnemy e in SiegeEnemy.All.ToArray())
                if (e != null) Object.DestroyImmediate(e.gameObject);
            SiegeEnemy.All.Clear();
        }

        static IEnumerator Wait(float seconds)
        {
            for (float until = Time.time + seconds; Time.time < until;) yield return null;
            yield return null;
        }

        static float Lost(Health of, Action by)
        {
            float before = of.Current;
            by();
            return before - of.Current;
        }

        static void Basic(SiegeEnemy victim, float damage = 10f) => victim.Health.Strike(Hit.Direct(damage).AsBasic(), Me);
        static void Special(SiegeEnemy victim, float damage = 10f) => victim.Health.Strike(Hit.Direct(damage), Me);
        static void HitMe(SiegeEnemy by, float damage) => Body.Strike(Hit.Direct(damage), by.gameObject, null, true);

        static T1 Ability<T1>() where T1 : Ability => Me.GetComponent<T1>();
        static void Use(Ability ability) => ability.ReplayActivate();

        // The guard goes up and catches a hit.
        static void Catch(SiegeEnemy by)
        {
            Use(Ability<Counter>());
            Assert.IsTrue(Ability<Counter>().IsGuarding);
            Assert.AreEqual(0f, Lost(Body, () => HitMe(by, 10f)), "the hit got through the guard");
        }

        static void StartWave() => typeof(SiegeGame).GetMethod("StartWave", Any).Invoke(Run, null);
        static float Slow(SiegeEnemy e) => e.GetComponent<Slowed>() != null ? 1f : 0f;
        static int Rot(SiegeEnemy e) => e.TryGetComponent(out Festering rot) ? rot.Stacks : 0;
        static float BarrierLeft => Me.TryGetComponent(out Barrier b) ? (float)typeof(Barrier).GetField("remaining", Any).GetValue(b) : 0f;

        // Every passive on its champion, in a run, against what the text promises.
        [UnityTest, Timeout(120000)]
        public IEnumerator EachPassive_DoesWhatItSays([ValueSource(nameof(Ids))] int id)
        {
            SiegePassive passive = SiegePassiveCatalog.Get(id);
            yield return StartRun(passive.Champion ?? "Psyker", id);
            CollectionAssert.AreEqual(new[] { id }, Mine.Equipped);
            LogAssert.ignoreFailingMessages = true; // SiegeRunTests watches for errors; this test is about the numbers
            IEnumerator check = Check(id);
            Assert.IsNotNull(check, passive.Name + " has no test");
            yield return check;
        }

        IEnumerator Check(int id)
        {
            switch (id)
            {
                case Id.Purse: return Purse();
                case Id.Reserve: return Reserve();
                case Id.SecondSkin: return SecondSkin();
                case Id.HeadStart: return HeadStart();
                case Id.PointBlank: return PointBlank();
                case Id.StunningReply: return StunningReply();
                case Id.BloodTrail: return BloodTrail();
                case Id.OpenWounds: return OpenWounds();
                case Id.SharedRot: return SharedRot();
                case Id.PartingGift: return PartingGift();
                case Id.ChargedArrival: return ChargedArrival();
                case Id.LivingCurrent: return LivingCurrent();
                case Id.PinningFire: return PinningFire();
                case Id.ThroughShot: return ThroughShot();
                case Id.BindingLight: return BindingLight();
                case Id.FaithRewarded: return FaithRewarded();
                case Id.VenomousReply: return VenomousReply();
                case Id.UnseenRecovery: return UnseenRecovery();
                case Id.ShrineCover: return ShrineCover();
                case Id.StoredImpact: return StoredImpact();
                case Id.CursedWake: return CursedWake();
                case Id.WanderingCurse: return WanderingCurse();
                case Id.FullChalice: return FullChalice();
                case Id.CrowdedArc: return CrowdedArc();
                case Id.LoadedGuard: return LoadedGuard();
                case Id.ComeCloser: return ComeCloser();
                default: return null;
            }
        }

        // --- Any champion ---------------------------------------------------------------------------------------------------

        IEnumerator Purse()
        {
            Assert.AreEqual(T.StartGold, Hero.Gold);
            Assert.AreEqual(0, Hero.Xp);
            Assert.AreEqual(0, Run.GoldEarned(Hero), "gold brought along isn't gold earned");
            yield break;
        }

        IEnumerator Reserve()
        {
            var energy = Me.GetComponent<Energy>();
            Assert.AreEqual(0f, energy.Current);
            StartWave();
            yield return null;
            yield return null;
            Assert.AreEqual(T.WaveEnergy, energy.Current, Tolerance);
            ClearEnemies();
            yield return Wait(0.5f);
            Assert.AreEqual(T.WaveEnergy, energy.Current, Tolerance, "once a wave");
        }

        IEnumerator SecondSkin()
        {
            SiegeEnemy e = Enemy(5f);
            HitMe(e, 10f);
            yield return Wait(T.RestSeconds - 0.5f);
            Assert.IsFalse(Barrier.IsForReal(Me), "too early");
            yield return Wait(0.6f);
            Assert.AreEqual(T.RestBarrier, BarrierLeft, Tolerance);
            Assert.AreEqual(0f, Lost(Body, () => HitMe(e, T.RestBarrier)), Tolerance);
            // Broken without a scratch: the wait starts over all the same.
            yield return Wait(T.RestSeconds - 0.5f);
            Assert.IsFalse(Barrier.IsForReal(Me), "back at once");
            yield return Wait(0.6f);
            Assert.IsTrue(Barrier.IsForReal(Me));
            yield return Wait(T.RestBarrierSeconds + 0.3f);
            Assert.AreEqual(T.RestBarrier, BarrierLeft, Tolerance, "not renewed");
        }

        IEnumerator HeadStart()
        {
            Assert.AreEqual(1, Hero.Level);
            Assert.AreEqual(1 + T.ExtraPoints, Hero.Points);
            int[] basics = Enumerable.Range(0, SiegeRanks.Count).Where(i => Hero.CanLearn(i)).Take(2).ToArray();
            foreach (int slot in basics) Assert.IsTrue(Hero.ServerLearn(SiegeRanks.Request(slot, Hero.RankOf(slot) + 1)));
            Assert.AreEqual(0, Hero.Points);
            yield break;
        }

        // --- Grey Knight ----------------------------------------------------------------------------------------------------

        IEnumerator PointBlank()
        {
            SiegeEnemy near = Enemy(T.CloseRange - 0.5f), far = Enemy(T.CloseRange + 2f);
            Assert.AreEqual(10f * (1f + T.CloseBonus), Lost(near.Health, () => Basic(near)), Tolerance);
            Assert.AreEqual(10f, Lost(far.Health, () => Basic(far)), Tolerance);
            Assert.AreEqual(10f, Lost(near.Health, () => Special(near)), Tolerance, "only LMB");
            yield break;
        }

        IEnumerator StunningReply()
        {
            SiegeEnemy attacker = Enemy(3f), near = Enemy(0f, 3.5f), far = Enemy(0f, T.AnswerRadius + 3f);
            Catch(attacker);
            yield return null;
            yield return null;
            Assert.IsTrue(Stunned.IsStunned(attacker.gameObject));
            Assert.IsTrue(Stunned.IsStunned(near.gameObject));
            Assert.IsFalse(Stunned.IsStunned(far.gameObject));
            yield return Wait(T.AnswerStun + 0.1f);
            Assert.IsFalse(Stunned.IsStunned(near.gameObject));
            Catch(attacker);
            yield return null;
            yield return null;
            Assert.IsFalse(Stunned.IsStunned(near.gameObject), "again within the gap");
            yield return Wait(T.AnswerGap);
            Catch(attacker);
            yield return null;
            yield return null;
            Assert.IsTrue(Stunned.IsStunned(near.gameObject));
        }

        // --- Khorne Berserker -------------------------------------------------------------------------------------------------

        IEnumerator BloodTrail()
        {
            SiegeEnemy e = Enemy(2f);
            HitMe(e, 60f);
            Assert.Greater(Body.Recoverable, 15f);
            float before = Body.Current;
            Basic(e);
            yield return null;
            Assert.AreEqual(before, Body.Current, Tolerance, "it isn't bleeding");

            Bleeding.Apply(e.gameObject, Me, 1f, 5f);
            Basic(e);
            Basic(e);
            yield return null;
            Assert.AreEqual(T.TrailHeal, Body.Current - before, Tolerance);
            yield return Wait(T.TrailGap);
            Basic(e);
            yield return null;
            Assert.AreEqual(T.TrailHeal * 2f, Body.Current - before, Tolerance);
            Special(e);
            yield return Wait(T.TrailGap);
            Special(e);
            yield return null;
            Assert.AreEqual(T.TrailHeal * 2f, Body.Current - before, Tolerance, "only LMB");
        }

        IEnumerator OpenWounds()
        {
            SiegeEnemy e = Enemy(2f);
            for (int i = 1; i < Rage.DefaultMaxStacks; i++) Rage.Gain(Me);
            yield return null;
            Basic(e);
            yield return null;
            Assert.IsFalse(Bleeding.IsBleedingForReal(e.gameObject), "short of full Rage");
            Rage.Gain(Me);
            yield return null;
            yield return null;
            Basic(e);
            yield return null;
            Assert.IsTrue(Bleeding.IsBleedingForReal(e.gameObject));
            float before = e.Health.Current;
            yield return Wait(T.WoundSeconds + 0.6f);
            Assert.IsFalse(Bleeding.IsBleedingForReal(e.gameObject));
            Assert.AreEqual(T.WoundDamage * T.WoundSeconds, before - e.Health.Current, T.WoundDamage);
        }

        // --- Plague Surgeon -----------------------------------------------------------------------------------------------------

        static void Infect(SiegeEnemy e, int stacks) => Festering.Apply(e.gameObject, Me, Me.GetComponent<Energy>(), 5f, 1f, stacks);

        IEnumerator SharedRot()
        {
            SiegeEnemy host = Enemy(5f), next = Enemy(5f, 2f), third = Enemy(5f, -3f), far = Enemy(5f, T.SharedRotRadius + 3f);
            Infect(host, Festering.MaxStacks - 1);
            Basic(host);
            yield return null;
            yield return null;
            Assert.AreEqual(0, Rot(next), "the first enemy wasn't full");
            Infect(host, 1);
            Basic(host);
            Basic(host);
            yield return null;
            yield return null;
            Assert.AreEqual(1, Rot(next));
            Assert.AreEqual(0, Rot(third) + Rot(far));
            yield return Wait(T.SharedRotGap);
            Infect(host, 1);
            Basic(host);
            yield return null;
            yield return null;
            Assert.AreEqual(2, Rot(next));
        }

        IEnumerator PartingGift()
        {
            Stand(Spot, 6f);
            SiegeEnemy near = Enemy(-3f), aside = Enemy(0f, 3.5f), far = Enemy(0f, T.PartingRadius + 3f);
            Use(Ability<WingedEscape>());
            Assert.AreEqual(0, Rot(near), "his wings open first");
            yield return Wait(0.35f);
            Assert.AreEqual(T.PartingStacks, Rot(near));
            Assert.AreEqual(T.PartingStacks, Rot(aside));
            Assert.AreEqual(0, Rot(far));
            float before = near.Health.Current;
            yield return Wait(1.2f);
            Assert.Less(near.Health.Current, before, "the rot does nothing");
        }

        // --- Psyker -------------------------------------------------------------------------------------------------------------

        IEnumerator ChargedArrival()
        {
            Stand(Spot, 6f);
            SiegeEnemy start = Enemy(-1.5f), there = Enemy(6f, 3f), beyond = Enemy(6f, T.ArrivalRadius + 3f);
            Use(Me.GetComponents<Ability>().First(a => a.GetType().Name == "WarpStep"));
            yield return Wait(0.6f); // its wind-up
            Assert.Greater(Vector3.Distance(Me.transform.position, Spot), 4f, "never stepped");
            Assert.IsTrue(Charged.IsCharged(there.gameObject));
            Assert.IsFalse(Charged.IsCharged(start.gameObject));
            Assert.IsFalse(Charged.IsCharged(beyond.gameObject));
        }

        IEnumerator LivingCurrent()
        {
            SiegeEnemy first = Enemy(3f);
            Assert.AreEqual(50f, Lost(Body, () => HitMe(first, 50f)), Tolerance);
            Charged.Apply(first.gameObject);
            Charged.Apply(Enemy(T.CurrentRadius + 3f).gameObject);
            Assert.AreEqual(50f * (1f - T.CurrentEach), Lost(Body, () => HitMe(first, 50f)), Tolerance, "one within reach");
            for (int i = 0; i < T.CurrentMost + 1; i++) Charged.Apply(Enemy(4f, i - 2).gameObject);
            Assert.AreEqual(50f * (1f - T.CurrentEach * T.CurrentMost), Lost(Body, () => HitMe(first, 50f)), Tolerance, "more than count");
            yield break;
        }

        // --- Skitarii Ranger ------------------------------------------------------------------------------------------------------

        IEnumerator PinningFire()
        {
            SiegeEnemy e = Enemy(8f), other = Enemy(8f, 3f);
            for (int i = 1; i < T.PinningHits; i++) Basic(e);
            yield return null;
            Assert.AreEqual(0f, Slow(e));
            Basic(other); // not in a row any more
            Basic(e);
            yield return null;
            Assert.AreEqual(0f, Slow(e));
            for (int i = 1; i < T.PinningHits; i++) Basic(e);
            yield return null;
            Assert.AreEqual(1f, Slow(e));
            Assert.AreEqual(0f, Slow(other));
            Assert.AreEqual(1f - T.PinningSlow, e.GetComponent<Slowed>().SpeedMultiplier, 0.01f);
            yield return Wait(T.PinningSeconds + 0.1f);
            Assert.AreEqual(0f, Slow(e));
        }

        IEnumerator ThroughShot()
        {
            SiegeEnemy target = Enemy(T.ThroughFrom + 0.5f), before = Enemy(T.ThroughFrom - 1f, 1f), behind = Enemy(T.ThroughFrom + 3f, 0.5f), far = Enemy(T.ThroughFrom + 9f);
            float a = behind.Health.Current, b = before.Health.Current, c = far.Health.Current;
            Basic(target, 40f);
            yield return null;
            Assert.AreEqual(40f * T.ThroughShare, a - behind.Health.Current, Tolerance);
            Assert.AreEqual(b, before.Health.Current, Tolerance);
            Assert.AreEqual(c, far.Health.Current, Tolerance);
            Basic(before, 40f); // too close for it
            Special(target, 40f);
            yield return null;
            Assert.AreEqual(40f * T.ThroughShare, a - behind.Health.Current, Tolerance);

            // Of what the shot really dealt, whatever levels add to either kind of damage.
            Hero.Award(0f, 5000f);
            a = behind.Health.Current;
            float dealt = Lost(target.Health, () => Basic(target, 40f));
            Assert.Greater(dealt, 41f);
            yield return null;
            Assert.AreEqual(dealt * T.ThroughShare, a - behind.Health.Current, Tolerance);
        }

        // --- Hospitaller ------------------------------------------------------------------------------------------------------------

        IEnumerator BindingLight()
        {
            SiegeEnemy held = Enemy(4f), second = Enemy(2f, 4f);
            Assert.AreEqual(50f, Lost(Body, () => HitMe(held, 50f)), Tolerance);
            Use(Ability<SanctifiedTether>());
            yield return Wait(0.8f);
            Assert.IsNotNull(Ability<SanctifiedTether>().Target, "the tether caught nothing");
            Assert.AreEqual(1f - T.HeldEach, Mine.TakenScale(), 0.001f);
            Assert.AreEqual(50f * (1f - T.HeldEach), Lost(Body, () => HitMe(second, 50f)), Tolerance);
            Basic(second, 3f);
            Assert.AreEqual(1f - T.HeldEach * T.HeldMost, Mine.TakenScale(), 0.001f);
            Basic(Enemy(3f, -3f), 3f);
            Assert.AreEqual(1f - T.HeldEach * T.HeldMost, Mine.TakenScale(), 0.001f, "more than it can hold");
            ClearEnemies();
            yield return Wait(T.HeldFor + 0.1f);
            Assert.AreEqual(1f, Mine.TakenScale(), 0.001f, "let go");
        }

        IEnumerator FaithRewarded()
        {
            SiegeEnemy e = Enemy(3f);
            Assert.AreEqual(0, Faith.For(Me).Stacks);
            Catch(e);
            yield return null;
            yield return null;
            Assert.AreEqual(T.GraceStacks, Faith.For(Me).Stacks);
        }

        // --- Mandrake ---------------------------------------------------------------------------------------------------------------

        IEnumerator VenomousReply()
        {
            SiegeEnemy attacker = Enemy(2f), near = Enemy(0f, 3.5f), far = Enemy(0f, T.VenomRadius + 3f);
            Catch(attacker);
            yield return null;
            yield return null;
            Assert.AreEqual(T.VenomStacks, attacker.GetComponent<Poisoned>().Stacks);
            Assert.AreEqual(T.VenomStacks, near.GetComponent<Poisoned>().Stacks);
            Assert.IsNull(far.GetComponent<Poisoned>());

            // The same poison his third strike lays.
            Ability blade = Me.GetComponents<Ability>().First(a => a.KeyLabel == "LMB");
            Assert.AreEqual(Read(blade, "poisonDamagePerSecond"), T.VenomDamage);
            Assert.AreEqual(Read(blade, "poisonDuration"), T.VenomSeconds);
        }

        static float Read(Ability on, string field) => Convert.ToSingle(on.GetType().GetField(field, Any).GetValue(on));

        IEnumerator UnseenRecovery()
        {
            HitMe(Enemy(3f), 60f);
            float before = Body.Current;
            yield return Wait(1f);
            Assert.AreEqual(before, Body.Current, Tolerance, "in plain sight");
            Stealthed.Apply(Me, 1.95f);
            yield return Wait(2.5f);
            Assert.IsFalse(Stealthed.IsStealthed(Me));
            Assert.AreEqual(T.UnseenHeal * 2f, Body.Current - before, T.UnseenHeal * T.UnseenTick + Tolerance);
            before = Body.Current;
            yield return Wait(1f);
            Assert.AreEqual(before, Body.Current, Tolerance);
        }

        // --- Bullgryn ---------------------------------------------------------------------------------------------------------------

        IEnumerator ShrineCover()
        {
            StartWave();
            float Damage()
            {
                float before = Run.Shrine.Current;
                Run.DamageShrine(100f);
                return before - Run.Shrine.Current;
            }

            Stand(SiegeMap.Shrine + Vector3.back * (T.CoverRadius - 1f) + Vector3.up * 0.1f);
            float open = Damage();
            Assert.Greater(open, 0f);
            Use(Ability<Brace>()); // lowered again by its next Update, since no key is held
            Assert.IsTrue(Ability<Brace>().IsBracing);
            Assert.AreEqual(open * (1f - T.CoverShare), Damage(), Tolerance);
            Stand(SiegeMap.Shrine + Vector3.back * (T.CoverRadius + 1f) + Vector3.up * 0.1f);
            Assert.AreEqual(open, Damage(), Tolerance, "too far away");
            ClearEnemies();
            yield break;
        }

        IEnumerator StoredImpact()
        {
            SiegeEnemy target = Enemy(2f), beside = Enemy(2f, 3f), far = Enemy(2f, T.StoredRadius + 3f);
            float Struck(SiegeEnemy e) => e.Health.Max - e.Health.Current;

            Use(Ability<Brace>());
            Assert.AreEqual(0f, Lost(Body, () => HitMe(target, 30f)), "not blocked");
            Special(target);
            yield return null;
            Assert.AreEqual(10f, Struck(target), Tolerance, "waits for LMB");
            Basic(target);
            yield return null;
            Assert.AreEqual(20f + 30f * T.StoredShare, Struck(target), Tolerance);
            Assert.AreEqual(30f * T.StoredShare, Struck(beside), Tolerance);
            Assert.AreEqual(0f, Struck(far), Tolerance);
            Basic(target);
            yield return null;
            Assert.AreEqual(30f + 30f * T.StoredShare, Struck(target), Tolerance, "given out twice");

            Use(Ability<Brace>());
            HitMe(target, 45f);
            HitMe(target, 45f);
            Basic(target);
            yield return null;
            Assert.AreEqual(30f * T.StoredShare + T.StoredMost, Struck(beside), Tolerance, "more than it can store");
        }

        // --- Sorcerer ---------------------------------------------------------------------------------------------------------------

        IEnumerator CursedWake()
        {
            Stand(Spot, 6f);
            SiegeEnemy near = Enemy(-3f), aside = Enemy(0f, 3.5f), far = Enemy(0f, T.WakeRadius + 3f);
            Use(Ability<DustForm>());
            Assert.IsTrue(RubricMark.IsMarkedForReal(near.gameObject));
            Assert.IsTrue(RubricMark.IsMarkedForReal(aside.gameObject));
            Assert.IsFalse(RubricMark.IsMarked(far.gameObject));
            float before = near.Health.Current;
            yield return Wait(T.WakeSeconds + 0.1f);
            Assert.AreEqual(T.WakeDamage, before - near.Health.Current, Tolerance);

            // "As an LMB hit does."
            Ability sands = Me.GetComponents<Ability>().First(a => a.KeyLabel == "LMB");
            Assert.AreEqual(Read(sands, "markDamage"), T.WakeDamage);
            Assert.AreEqual(Read(sands, "markSeconds"), T.WakeSeconds);
        }

        IEnumerator WanderingCurse()
        {
            SiegeEnemy first = Enemy(5f), next = Enemy(5f, 2f), third = Enemy(5f, -3f), far = Enemy(5f, T.PassOnRadius + 6f);
            RubricMark.Apply(first.gameObject, Me, 10f, 3.5f);
            RubricMark.Detonate(first.gameObject, Me);
            yield return null;
            yield return null;
            Assert.IsTrue(RubricMark.IsMarkedForReal(next.gameObject));
            Assert.IsFalse(RubricMark.IsMarked(first.gameObject) || RubricMark.IsMarked(third.gameObject) || RubricMark.IsMarked(far.gameObject));

            // Straight on to the next would be a second one within the gap.
            RubricMark.Detonate(next.gameObject, Me);
            yield return null;
            yield return null;
            Assert.AreEqual(0, SiegeEnemy.All.Count(e => RubricMark.IsMarked(e.gameObject)));
            yield return Wait(T.PassOnGap);
            // Somebody else's curse is no business of his.
            RubricMark.Apply(first.gameObject, null, 10f, 3.5f);
            RubricMark.Detonate(first.gameObject, null);
            yield return null;
            yield return null;
            Assert.AreEqual(0, SiegeEnemy.All.Count(e => RubricMark.IsMarked(e.gameObject)));
            // Left alone it goes on by itself.
            RubricMark.Apply(first.gameObject, Me, 10f, 0.5f);
            yield return Wait(0.6f);
            Assert.IsTrue(RubricMark.IsMarkedForReal(next.gameObject));
            yield return Wait(T.WakeSeconds + 0.1f);
            Assert.IsTrue(RubricMark.IsMarkedForReal(first.gameObject));
        }

        // --- Sanguinary Guard ---------------------------------------------------------------------------------------------------------

        IEnumerator FullChalice()
        {
            var chalice = Me.GetComponent<Vitae>();
            Assert.IsFalse(chalice.Full);
            StartWave();
            yield return null;
            yield return null;
            ClearEnemies();
            Assert.IsTrue(chalice.Full);
            chalice.Spend();
            yield return null;
            Assert.IsFalse(chalice.Full, "once a wave");
        }

        IEnumerator CrowdedArc()
        {
            var chalice = Me.GetComponent<Vitae>();
            Ability sword = Me.GetComponents<Ability>().First(a => a.KeyLabel == "LMB");
            for (int i = 0; i < T.CrowdSize - 1; i++) Enemy(1.8f, (i - (T.CrowdSize - 2) * 0.5f) * 0.6f);
            chalice.Add(chalice.Max);
            Use(sword);
            yield return Wait(1.2f);
            Assert.IsFalse(chalice.Full, "no Arc came of it");
            Assert.IsFalse(Barrier.IsForReal(Me), "too few");

            Enemy(-1.8f);
            Use(sword); // a plain swing
            yield return Wait(1.2f);
            Assert.IsFalse(Barrier.IsForReal(Me), "not an Arc");
            chalice.Add(chalice.Max);
            Use(sword);
            yield return Wait(1.2f);
            Assert.AreEqual(T.CrowdBarrier, BarrierLeft, Tolerance);
            foreach (SiegeEnemy e in SiegeEnemy.All.ToArray()) e.Health.TakeDamage(100000f, null, true);
            yield return Wait(T.CrowdSeconds);
            Assert.IsFalse(Barrier.IsForReal(Me));

            // The ones it kills were hit as well.
            for (int i = 0; i < T.CrowdSize; i++) Enemy(1.8f, (i - (T.CrowdSize - 1) * 0.5f) * 0.6f).Health.SetRunMaxHealth(0f);
            chalice.Add(chalice.Max);
            Use(sword);
            yield return Wait(1.2f);
            Assert.IsEmpty(SiegeEnemy.All.Where(e => e != null && !e.Health.IsDead), "meant to fall to it");
            Assert.AreEqual(T.CrowdBarrier, BarrierLeft, Tolerance, "a swing that leaves nobody standing");
        }

        // --- Ork Nob ------------------------------------------------------------------------------------------------------------------

        IEnumerator LoadedGuard()
        {
            SiegeEnemy e = Enemy(3f);
            var choppa = Ability<BigChoppa>();
            typeof(BigChoppa).GetField("charge", Any).SetValue(choppa, 0f);
            Assert.AreEqual(1f, Mine.TakenScale());
            choppa.FillCharge();
            Assert.AreEqual(1f - T.LoadedCut, Mine.TakenScale(), 0.001f);
            Assert.AreEqual(1f - T.LoadedCut, Body.DamageScale(e.gameObject), 0.001f);
            yield break;
        }

        IEnumerator ComeCloser()
        {
            SiegeEnemy near = Enemy(-3.5f), aside = Enemy(0f, 4.5f), far = Enemy(0f, T.DareRadius + 3f);
            var choppa = Ability<BigChoppa>();
            typeof(BigChoppa).GetField("charge", Any).SetValue(choppa, 0f);
            Use(choppa);
            yield return Wait(0.6f);
            Assert.IsFalse(Panicked.IsPanicked(near.gameObject), "a plain swing");
            choppa.FillCharge();
            Use(choppa);
            yield return Wait(0.5f);
            Assert.IsTrue(near.TryGetComponent(out Panicked one) && one.IsTaunt);
            Assert.IsTrue(aside.TryGetComponent(out Panicked two) && two.IsTaunt);
            Assert.IsFalse(Panicked.IsPanicked(far.gameObject));
            yield return Wait(T.DareSeconds + 0.2f);
            Assert.IsFalse(Panicked.IsPanicked(near.gameObject));
        }

        // --- For the whole run --------------------------------------------------------------------------------------------------------

        [UnityTest, Timeout(120000)]
        public IEnumerator TheServer_RefusesWhatCouldNotBeEquipped_AndSettlesOnce()
        {
            yield return StartRun("Psyker", Id.Purse);
            ulong me = NetPlayer.Local.OwnerClientId;
            Assert.AreEqual(T.StartGold, Hero.Gold);

            // Settled: nothing is swapped or paid for a second time.
            SiegePassives.ServerReceive(me, SiegePassiveCatalog.Pack(new[] { Id.HeadStart }));
            SiegePassives.ServerReceive(me, SiegePassiveCatalog.Pack(new[] { Id.Purse }));
            CollectionAssert.AreEqual(new[] { Id.Purse }, Mine.Equipped);
            Assert.AreEqual(T.StartGold, Hero.Gold);

            // Before that, only what could have been equipped counts. (What is owned, only the player's machine knows.)
            typeof(SiegePassives).GetField("settled", Any).SetValue(Mine, false);
            typeof(SiegePassives).GetField("equipped", Any).SetValue(Mine, new int[0]);
            foreach (int[] bad in new[] { new[] { Id.PointBlank }, new[] { Id.Reserve, Id.Reserve }, new[] { 90 }, new[] { 0, 1, 2, 3 } })
            {
                SiegePassives.ServerReceive(me, SiegePassiveCatalog.Pack(bad));
                Assert.IsEmpty(Mine.Equipped, string.Join(",", bad));
            }
            SiegePassives.ServerReceive(me + 40, SiegePassiveCatalog.Pack(new[] { Id.Reserve })); // nobody here
            Assert.IsEmpty(Mine.Equipped);
            SiegePassives.ServerReceive(me, SiegePassiveCatalog.Pack(new[] { Id.LivingCurrent, Id.Reserve }));
            CollectionAssert.AreEqual(new[] { Id.LivingCurrent, Id.Reserve }, Mine.Equipped);
        }

        // What another machine makes of the two messages. The way there needs a real client.
        [UnityTest, Timeout(120000)]
        public IEnumerator AMessage_IsTakenByThePlayerItNames()
        {
            yield return StartRun("Hospitaller");
            ulong me = NetPlayer.Local.OwnerClientId;
            Assert.IsEmpty(Mine.Equipped);
            SiegePassives.Receive(me, Id.FaithRewarded, 2);
            Assert.AreEqual(0, Faith.For(Me).Stacks, "paid for a passive they don't have");
            SiegePassives.Receive(me + 40, -1, SiegePassiveCatalog.Pack(new[] { Id.Reserve }));
            Assert.IsEmpty(Mine.Equipped);
            SiegePassives.Receive(me, -1, SiegePassiveCatalog.Pack(new[] { Id.FaithRewarded }));
            CollectionAssert.AreEqual(new[] { Id.FaithRewarded }, Mine.Equipped);
            SiegePassives.Receive(me, Id.FaithRewarded, 2);
            Assert.AreEqual(2, Faith.For(Me).Stacks);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Passives_OutlastAFall_AndARetryStartsAfresh()
        {
            yield return StartRun("Psyker", Id.Purse, Id.HeadStart, Id.Reserve);
            Assert.IsTrue(Hero.TrySpend(100));
            StartWave();
            ClearEnemies();
            yield return null;
            yield return null;

            Body.Invulnerable = false;
            Body.TakeDamage(99999f, null, true);
            Assert.IsTrue(Body.IsDead);
            // A wave that starts without them pays its energy when they are back.
            StartWave();
            ClearEnemies();
            yield return null;
            Assert.AreEqual(0f, Me.GetComponent<Energy>().Current);
            ((Dictionary<ulong, float>)typeof(SiegeGame).GetField("returnsAt", Any).GetValue(Run))[NetPlayer.Local.OwnerClientId] = Time.time;
            for (int i = 0; i < 10 && Body.IsDead; i++) yield return null;
            Assert.IsFalse(Body.IsDead);
            yield return null;
            yield return null;
            CollectionAssert.AreEqual(new[] { Id.Purse, Id.HeadStart, Id.Reserve }, Mine.Equipped);
            Assert.AreEqual(T.StartGold - 100, Hero.Gold, "paid again for falling");
            Assert.AreEqual(1 + T.ExtraPoints, Hero.Points);
            Assert.AreEqual(T.WaveEnergy, Me.GetComponent<Energy>().Current, Tolerance);

            // Changed between two runs: the next one starts with the new ones.
            Give("Psyker", Id.Purse, Id.LivingCurrent);
            Time.captureDeltaTime = 0f;
            typeof(SiegeGame).GetMethod("Finish", Any).Invoke(Run, new object[] { false });
            for (float end = Time.realtimeSinceStartup + 10f; Phase != "Over" && Time.realtimeSinceStartup < end;) yield return null;
            Call("ChooseRematch");
            yield return UntilPlaying();
            yield return Wait(2f);
            Assert.AreEqual(1, Me.GetComponents<SiegePassives>().Length);
            CollectionAssert.AreEqual(new[] { Id.Purse, Id.LivingCurrent }, Mine.Equipped);
            Assert.AreEqual(T.StartGold, Hero.Gold);
            Assert.AreEqual(1, Hero.Points);
        }

        // Nothing unlocked, and somebody else's unlocks: exactly the hero there was before passives existed.
        [UnityTest, Timeout(120000)]
        public IEnumerator WithoutPassives_NothingChanges([ValueSource(nameof(Champions))] string champion)
        {
            string other = Champions.First(c => c != champion);
            foreach (int id in new[] { Id.Purse, Id.HeadStart, Id.Reserve }) PlayerAccount.TryUnlock(other, id, 0);
            PlayerAccount.SetEquipped(other, new[] { Id.Purse, Id.HeadStart, Id.Reserve });
            yield return StartRun(champion);
            LogAssert.ignoreFailingMessages = true;
            Assert.IsEmpty(Mine.Equipped);
            Assert.AreEqual(0, Hero.Gold);
            Assert.AreEqual(1, Hero.Points);
            Assert.AreEqual(1f, Mine.TakenScale());

            SiegeEnemy e = Enemy(3f), beside = Enemy(3f, 2f);
            Assert.AreEqual(10f, Lost(e.Health, () => Basic(e)), Tolerance);
            Ability space = Me.GetComponents<Ability>().First(a => SiegeBoons.SlotOf(a) == "SPACE");
            Use(space);
            HitMe(e, 10f);
            yield return Wait(0.5f);
            Assert.IsNull(beside.GetComponent<Festering>());
            Assert.IsFalse(Charged.IsCharged(beside.gameObject) || RubricMark.IsMarked(beside.gameObject) || Stunned.IsStunned(beside.gameObject) || Poisoned.IsPoisoned(beside.gameObject));
            ClearEnemies();
            float energy = Me.GetComponent<Energy>().Current; // a counter that caught the hit may have paid a little
            StartWave();
            yield return null;
            yield return null;
            ClearEnemies();
            Assert.AreEqual(energy, Me.GetComponent<Energy>().Current, Tolerance);
            yield return Wait(T.RestSeconds + 1f);
            Assert.IsFalse(Barrier.IsForReal(Me));
        }
    }
}
