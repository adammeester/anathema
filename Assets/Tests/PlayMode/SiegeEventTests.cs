using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Anathema.Abilities;
using Anathema.Abilities.Bullgryn;
using Anathema.Abilities.Hospitaller;
using Anathema.Abilities.OrkNob;
using Anathema.Abilities.SanguinaryGuard;
using Anathema.Abilities.Sorcerer;
using Anathema.Combat;
using Anathema.Net;
using Anathema.Siege;
using NUnit.Framework;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.TestTools;

namespace Anathema.Tests
{
    // When the special events are held, as numbers, and the floors they are held on.
    public class SiegeEventRuleTests
    {
        const int Last = SiegeTuning.WaveCount;

        [Test]
        public void FixedEvents_NeverFollowABoss_AndComeOnceEach()
        {
            var held = new List<SiegeEventKind>();
            for (int wave = 1; wave < Last; wave++)
            {
                SiegeEventKind kind = SiegeEventTuning.After(wave);
                if (kind == SiegeEventKind.None) continue;
                Assert.IsFalse(SiegeTuning.IsBossWave(wave));
                held.Add(kind);
            }
            CollectionAssert.AreEqual(new[] { SiegeEventKind.Survival, SiegeEventKind.Farming }, held);
            Assert.AreEqual(SiegeEventTuning.SurvivalAfter, SiegeEventTuning.NextFixed(1));
            Assert.AreEqual(SiegeEventTuning.FarmingAfter, SiegeEventTuning.NextFixed(SiegeEventTuning.SurvivalAfter + 1));
            Assert.AreEqual(0, SiegeEventTuning.NextFixed(SiegeEventTuning.FarmingAfter + 1));
        }

        // Whatever the waves are planned as, the first duel comes about halfway and the second before the last boss, even when
        // every boss falls before its escort has arrived.
        [Test]
        public void DuelKills_AreReachedMidRunAndLate([Values(1, 2, 3)] int players)
        {
            int first = SiegeEventTuning.DuelKills(0, players), second = SiegeEventTuning.DuelKills(1, players), kills = 0, firstBy = 0, secondBy = 0;
            Assert.Greater(first, 0);
            Assert.Greater(second, first);
            for (int wave = 1; wave < Last; wave++)
            {
                if (!SiegeTuning.IsBossWave(wave)) kills += SiegeTuning.Plan(wave, players, 1f, new System.Random(wave)).Count;
                if (firstBy == 0 && kills >= first) firstBy = wave;
                if (secondBy == 0 && kills >= second) secondBy = wave;
            }
            Assert.That(firstBy, Is.InRange(5, 8));
            Assert.That(secondBy, Is.InRange(11, Last - 2));
        }

        [Test]
        public void TheEvents_TakeFiveAndAHalfMinutesOfARunAtMost()
        {
            float seconds = 0f;
            foreach (SiegeEventKind kind in new[] { SiegeEventKind.Survival, SiegeEventKind.Farming, SiegeEventKind.Duel, SiegeEventKind.Mirror })
                seconds += (SiegeEventTuning.IsDuel(kind) ? SiegeEventTuning.PrizeSeconds : SiegeEventTuning.CallSeconds)
                           + SiegeEventTuning.ReadySeconds + SiegeEventTuning.FightSeconds(kind) + SiegeEventTuning.OverSeconds;
            Assert.LessOrEqual(seconds, 330f, "if every duel runs to its limit");
        }

        // What is on the screen before and during an event: complete, and in plain words of the mode's own.
        [Test]
        public void EveryText_IsThere_AndNamesNothingFromTheChampionsWorld()
        {
            var texts = new List<string>();
            foreach (SiegeEventKind kind in new[] { SiegeEventKind.Survival, SiegeEventKind.Farming, SiegeEventKind.Duel, SiegeEventKind.Mirror })
            {
                texts.AddRange(new[]
                {
                    SiegeEventTuning.Name(kind), SiegeEventTuning.Title(kind), SiegeEventTuning.Goal(kind), SiegeEventTuning.Reward(kind, 6, 1f),
                    SiegeEventTuning.Falling(kind, false), SiegeEventTuning.Falling(kind, true),
                });
                Assert.AreEqual(SiegeEventTuning.Name(kind), SiegeEventTuning.Title(kind).ToUpperInvariant(), "one name everywhere");
                foreach (int id in SiegeEventTuning.Prizes(kind)) texts.AddRange(new[] { SiegeItemCatalog.Get(id).Name, SiegeItemCatalog.Get(id).Effect });
            }
            foreach (SiegeEnemyKind kind in new[] { SiegeEnemyKind.Giant, SiegeEnemyKind.Straggler, SiegeEnemyKind.Duelist, SiegeEnemyKind.Mirror })
            {
                var root = new GameObject("body");
                SiegeEventEnemies.Build(kind, root.transform, -1, out _, out string name);
                Object.DestroyImmediate(root);
                texts.Add(name);
            }
            foreach (string text in texts)
            {
                Assert.IsNotEmpty(text);
                foreach (string word in new[] { "Emperor", "Chaos", "Khorne", "Imperi", "Warp", "Daemon", "Ork", "Xenos", "Astartes", "Tzeentch", "Nurgle" })
                    StringAssert.DoesNotMatch(@"\b" + word, text);
            }
        }

        [Test]
        public void EventKinds_AreNoBosses()
        {
            foreach (SiegeEnemyKind kind in new[] { SiegeEnemyKind.Giant, SiegeEnemyKind.Straggler, SiegeEnemyKind.Duelist, SiegeEnemyKind.Mirror })
            {
                Assert.IsFalse(SiegeTuning.IsBoss(kind));
                Assert.IsTrue(SiegeEventEnemies.Is(kind));
            }
            Assert.IsTrue(SiegeTuning.IsBoss(SiegeEnemyKind.BossTyrant));
            Assert.AreEqual(3, SiegeTuning.BossKinds);
        }

        // Out of sight and reach of the map and of each other, and inside what an enemy's position can travel as.
        [Test]
        public void Arenas_LieApart_AndHoldWhoeverIsOnThem()
        {
            for (int i = 0; i < SiegeArenas.Count; i++)
            {
                Vector3 centre = SiegeArenas.Centre(i);
                float radius = SiegeArenas.Radius(i);
                Assert.Greater(centre.magnitude - radius - SiegeMap.Reach, 40f);
                Assert.Less(Mathf.Max(Mathf.Abs(centre.x), Mathf.Abs(centre.z)) + radius, 327f);
                for (int j = 0; j < i; j++) Assert.Greater(Vector3.Distance(centre, SiegeArenas.Centre(j)) - radius - SiegeArenas.Radius(j), 40f);

                Assert.AreEqual(i, SiegeArenas.At(centre));
                Assert.IsTrue(SiegeMap.Inside(centre + Vector3.right * (radius - 0.5f), 0.4f));
                Vector3 off = centre + Vector3.right * (radius + 6f);
                Assert.AreEqual(i, SiegeArenas.At(off));
                Assert.IsFalse(SiegeMap.Inside(off));
                Vector3 kept = SiegeMap.Keep(off, 0.4f);
                Assert.IsTrue(SiegeMap.Inside(kept, 0.4f));
                Assert.AreEqual(i, SiegeArenas.At(kept));
                Vector3 goal = centre + Vector3.forward * (radius * 0.5f);
                Assert.Less(Vector3.Distance(goal, SiegeMap.Next(centre, goal)), 0.01f);
                Assert.Less(Vector3.Distance(centre, SiegeMap.Next(goal, SiegeMap.Shrine)), 0.01f, "there is no way out");
            }
            Assert.AreEqual(-1, SiegeArenas.At(SiegeMap.Shrine));
            for (int lane = 0; lane < SiegeMap.Lanes; lane++) Assert.AreEqual(-1, SiegeArenas.At(SiegeMap.Gate(lane)));
        }
    }

    // The events' place in a run: what leads into them, what they leave alone and how a run goes on from them.
    public class SiegeEventTests : SiegeEventRun
    {
        [UnityTest, Timeout(120000)]
        public IEnumerator Survival_FollowsItsWave_AndTheVoteFollowsIt()
        {
            yield return StartRun();
            int cleared = SiegeEventTuning.SurvivalAfter;
            EndOfWave(cleared);
            float shrine = Run.Shrine.Max * 0.5f;
            Run.Shrine.Set(shrine);
            yield return WaitFor(() => Run.Stage == SiegeStage.Event);
            Assert.AreEqual(SiegeEventKind.Survival, Run.Event);
            Assert.AreEqual(SiegeEventPhase.Call, Run.EventPhase);
            Assert.AreEqual(cleared + 1, Run.Wave);
            Assert.AreEqual(cleared, Run.Result.WavesCleared, "the wave before it is paid for already");
            Assert.AreEqual(-1, SiegeArenas.At(Me.transform.position), "still at the shrine");

            yield return WaitFor(() => Run.EventPhase == SiegeEventPhase.Ready, 20f, 8f);
            yield return null;
            Assert.AreEqual(SiegeArenas.Common, SiegeArenas.At(Me.transform.position));
            Run.DamageShrine(500f);
            Assert.AreEqual(shrine, Run.Shrine.Current, 0.01f, "nobody is there to defend it");

            yield return WaitFor(() => Run.EventFighting, 20f, 8f);
            Me.Health.Invulnerable = true;
            yield return WaitFor(() => Run.EventPhase == SiegeEventPhase.Over, 40f, 20f);
            Assert.AreEqual(SiegeEventState.Won, Run.Mine.State);
            yield return WaitFor(() => Run.Stage != SiegeStage.Event, 20f, 8f);
            Assert.AreEqual(SiegeStage.Vote, Run.Stage);
            Assert.AreEqual(cleared + 1, Run.Wave);
            Assert.AreEqual(SiegeEventKind.None, Run.Event);
            Assert.AreEqual(0, SiegeEnemy.All.Count);
            yield return null;
            Assert.AreEqual(-1, SiegeArenas.At(Me.transform.position));
            Assert.AreEqual(Me.Health.Max, Me.Health.Current, 0.01f);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator TheFirstDuel_OpensByKills_AndWaitsForTheWaveToEnd()
        {
            yield return StartRun();
            Assert.AreEqual(SiegeEventTuning.DuelKills(0, 1), Run.DuelAt);
            SetSiege("Kills", Run.DuelAt - 1);
            EndOfWave(6);
            Run.SpawnEnemy(SiegeEnemyKind.Swarmer, false, SiegeMap.Gate(0));
            Assert.IsFalse(Run.DuelOpen);
            KillEverything();
            Assert.IsTrue(Run.DuelOpen, "every enemy a wave brings counts");
            Assert.AreEqual(SiegeStage.Wave, Run.Stage);
            yield return WaitFor(() => Run.Stage == SiegeStage.Event);
            Assert.AreEqual(SiegeEventKind.Duel, Run.Event);
            Assert.AreEqual(SiegeArenas.FirstDuel, Run.Mine.Arena);
            int kills = Run.Kills;
            yield return PlayUntil(() => Run.Stage != SiegeStage.Event);
            Assert.AreEqual(kills, Run.Kills, "what falls in an event opens no other");
            Assert.AreEqual(1, Run.DuelsHeld);
            Assert.AreEqual(SiegeEventTuning.DuelKills(1, 1), Run.DuelAt);
            Assert.IsFalse(Run.DuelOpen);
        }

        // Two in a row would keep the players from the shop for minutes.
        [UnityTest, Timeout(120000)]
        public IEnumerator ADuelOpenedBeforeAnotherEvent_FollowsTheNextWave()
        {
            yield return StartRun();
            SetSiege("Kills", Run.DuelAt + 5);
            EndOfWave(SiegeEventTuning.FarmingAfter);
            yield return WaitFor(() => Run.Stage == SiegeStage.Event);
            Assert.AreEqual(SiegeEventKind.Farming, Run.Event);
            yield return PlayUntil(() => Run.Stage != SiegeStage.Event);
            Assert.AreEqual(SiegeStage.Warmup, Run.Stage, "a boss wave is next");
            EndOfWave(SiegeEventTuning.FarmingAfter + 2);
            yield return WaitFor(() => Run.Stage == SiegeStage.Event);
            Assert.AreEqual(SiegeEventKind.Duel, Run.Event);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator PastTheLastWave_ThereAreNoEvents()
        {
            yield return StartRun();
            SetSiege("Kills", 100000);
            EndOfWave(SiegeTuning.WaveCount + 1);
            SetSiege("Victory", true);
            yield return WaitFor(() => Run.Stage != SiegeStage.Wave);
            Assert.AreNotEqual(SiegeStage.Event, Run.Stage);
            Assert.AreEqual(SiegeTuning.WaveCount + 2, Run.Wave);
        }

        // The waves after an early victory have the numbers of a run's, but they are endless ones.
        [UnityTest, Timeout(120000)]
        public IEnumerator OnceTheRunIsWon_ThereAreNoEvents()
        {
            yield return StartRun();
            SetSiege("Kills", 100000);
            EndOfWave(SiegeEventTuning.SurvivalAfter);
            SetSiege("Victory", true);
            yield return WaitFor(() => Run.Stage != SiegeStage.Wave);
            Assert.AreNotEqual(SiegeStage.Event, Run.Stage);
            Assert.AreEqual(SiegeEventTuning.SurvivalAfter + 1, Run.Wave);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator FallingInAnEvent_IsNoDeathOfTheRun_AndCostsNoEnergy()
        {
            yield return StartRun();
            var energy = Me.GetComponent<Energy>();
            energy.Restore(60f);
            int gold = Hero.Gold;
            yield return IntoEvent(SiegeEventKind.Survival);
            Assert.AreEqual(60f, energy.Current, 0.01f, "the way in costs none");
            Fall(Me);
            yield return null;
            Assert.AreEqual(SiegeEventState.Lost, Run.Mine.State);
            Assert.AreEqual(0f, Run.ReturnIn(Me.OwnerClientId), "there is nothing to wait for");
            Assert.AreEqual(SiegeEventPhase.Over, Run.EventPhase, "nobody is left in it");
            yield return WaitFor(() => Run.Stage != SiegeStage.Event, 20f, 8f);
            yield return null;
            Assert.IsFalse(Me.Health.IsDead);
            Assert.AreEqual(Me.Health.Max, Me.Health.Current, 0.01f);
            Assert.AreEqual(-1, SiegeArenas.At(Me.transform.position));
            Assert.AreEqual(60f, energy.Current, 0.01f);
            Assert.AreEqual(0, Run.MyDeaths);
            Assert.AreEqual(gold, Hero.Gold);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator WhoeverFellJustBefore_TakesPart()
        {
            yield return StartRun();
            EndOfWave(SiegeEventTuning.SurvivalAfter);
            Me.Health.TakeDamage(100000f, null, true);
            Assert.IsTrue(Me.Health.IsDead);
            Assert.AreEqual(1, Run.MyDeaths);
            yield return WaitFor(() => Run.Stage == SiegeStage.Event);
            yield return WaitFor(() => Run.EventFighting, 20f, 8f);
            Assert.IsFalse(Me.Health.IsDead);
            Assert.AreEqual(SiegeEventState.In, Run.Mine.State);
            Assert.AreEqual(SiegeArenas.Common, SiegeArenas.At(Me.transform.position));
            Assert.AreEqual(0f, Run.ReturnIn(Me.OwnerClientId));
        }

        // Before and after the fight, and once their own part is over.
        [UnityTest, Timeout(120000)]
        public IEnumerator NobodyIsHurt_OutsideTheFight()
        {
            yield return StartRun();
            EndOfWave(7);
            CallSiege("HoldEvent", SiegeEventKind.Survival);
            Me.Health.TakeDamage(50f, null, true);
            Assert.AreEqual(Me.Health.Max, Me.Health.Current, 0.01f);
            yield return WaitFor(() => Run.EventPhase == SiegeEventPhase.Ready, 20f, 8f);
            Me.Health.TakeDamage(50f, null, true);
            Assert.AreEqual(Me.Health.Max, Me.Health.Current, 0.01f);
            yield return WaitFor(() => Run.EventFighting, 20f, 8f);
            Me.Health.TakeDamage(50f, null, true);
            Assert.Less(Me.Health.Current, Me.Health.Max);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator EachPlayerDuelsInAnArenaOfTheirOwn_AndOneWhoLeavesTakesTheirOpponentAlong()
        {
            yield return StartRun();
            AddFriend(77);
            yield return IntoEvent(SiegeEventKind.Duel);
            Assert.AreEqual(2, Run.Entrants.Count);
            Assert.AreEqual(2, SiegeEnemy.All.Count);
            int mine = Run.Mine.Arena, theirs = Run.EntrantOf(77).Arena;
            Assert.AreNotEqual(mine, theirs);
            Assert.IsTrue(SiegeEnemy.All.Exists(e => SiegeArenas.At(e.transform.position) == mine));
            Assert.IsTrue(SiegeEnemy.All.Exists(e => SiegeArenas.At(e.transform.position) == theirs));

            NetPlayer.All.RemoveAll(p => p.OwnerClientId == 77);
            Run.PlayerLeft(77);
            Assert.AreEqual(1, Run.Entrants.Count);
            Assert.AreEqual(1, SiegeEnemy.All.Count);
            yield return null;
            Assert.IsTrue(Run.EventFighting, "the other goes on");
            KillEverything();
            yield return null;
            Assert.AreEqual(SiegeEventState.Won, Run.Mine.State);
            Assert.AreEqual(SiegeEventPhase.Over, Run.EventPhase);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator ASmallerParty_NeedsFewerKillsForTheNextDuel()
        {
            yield return StartRun();
            AddFriend(77);
            CallSiege("PlanDuel");
            int together = Run.DuelAt;
            Assert.AreEqual(SiegeEventTuning.DuelKills(0, 2), together);
            SetSiege("Kills", 20);
            NetPlayer.All.RemoveAll(p => p.OwnerClientId == 77);
            Run.PlayerLeft(77);
            Assert.AreEqual(20 + (together - 20) / SiegeTuning.CountScale(2), Run.DuelAt, 1.01f);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator ADuelThatRunsOutOfTime_IsLost_AndCostsNothing()
        {
            yield return StartRun();
            int[] items = Hero.Items.ToArray();
            int gold = Hero.Gold;
            yield return IntoEvent(SiegeEventKind.Duel);
            Me.Health.Invulnerable = true;
            SetSiege("StageEnds", Time.time + 0.1f);
            yield return WaitFor(() => Run.EventPhase == SiegeEventPhase.Over);
            Assert.AreEqual(SiegeEventState.Lost, Run.Mine.State);
            Assert.AreEqual(0, SiegeEnemy.All.Count);
            yield return WaitFor(() => Run.Stage != SiegeStage.Event, 20f, 8f);
            CollectionAssert.AreEqual(items, Hero.Items.ToArray());
            Assert.AreEqual(gold, Hero.Gold);
            Assert.AreEqual(1, Run.DuelsHeld, "there is no second try at it");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator ANewRun_StartsWithoutWhatTheLastOneWasIn()
        {
            yield return StartRun();
            yield return IntoEvent(SiegeEventKind.Duel);
            SiegeGame old = Run;
            SiegeGame.Begin(true); // what RETRY does to it
            yield return null;
            Assert.AreNotSame(old, Run);
            Assert.AreEqual(SiegeStage.Warmup, Run.Stage);
            Assert.AreEqual(SiegeEventKind.None, Run.Event);
            Assert.AreEqual(0, Run.Kills);
            Assert.AreEqual(0, SiegeEnemy.All.Count);
            Assert.AreEqual(SiegeEventTuning.DuelKills(0, 1), Run.DuelAt);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator TheStateMessage_CarriesTheEvent()
        {
            yield return StartRun();
            AddFriend(77);
            SetSiege("Kills", 42);
            yield return IntoEvent(SiegeEventKind.Duel);
            CallSiege("SetEntrant", 77UL, (SiegeEventState?)SiegeEventState.Lost, (int?)1);
            var go = new GameObject("Other machine");
            var copy = go.AddComponent<SiegeGame>();
            typeof(SiegeGame).GetProperty("Shrine", Any).SetValue(copy, SiegeShrine.Build(Vector3.up * 50f, SiegeTuning.ShrineHealth));
            void Tell()
            {
                var writer = new FastBufferWriter(1024, Allocator.Temp);
                Run.WriteState(ref writer);
                using (var reader = new FastBufferReader(writer, Allocator.Temp)) copy.ReceiveState(reader);
                writer.Dispose();
            }
            Tell();
            Assert.AreEqual(SiegeStage.Event, copy.Stage);
            Assert.AreEqual(SiegeEventKind.Duel, copy.Event);
            Assert.IsTrue(copy.EventFighting);
            Assert.AreEqual(Run.StageRemaining, copy.StageRemaining, 0.2f);
            Assert.AreEqual(SiegeEventTuning.DuelSeconds, copy.EventPhaseSeconds, 0.01f);
            Assert.AreEqual(42, copy.Kills);
            Assert.AreEqual(Run.DuelAt, copy.DuelAt);
            Assert.AreEqual(2, copy.Entrants.Count);
            Assert.AreEqual(SiegeEventState.Lost, copy.EntrantOf(77).State);
            Assert.AreEqual(1, copy.EntrantOf(77).Prize);
            Assert.AreEqual(Run.EntrantOf(77).Arena, copy.EntrantOf(77).Arena);
            Assert.AreEqual(0, copy.MyDeaths);

            yield return PlayUntil(() => Run.Stage != SiegeStage.Event);
            Tell();
            Assert.AreEqual(SiegeEventKind.None, copy.Event);
            Assert.AreEqual(0, copy.Entrants.Count);
            Assert.AreEqual(1, copy.DuelsHeld);
            Object.DestroyImmediate(copy.Shrine.gameObject);
            Object.DestroyImmediate(go);
        }

        // It is settled as each stage begins, and an event is one more of those.
        [UnityTest, Timeout(120000)]
        public IEnumerator AnEvent_NeverMakesTheRunWorthLess()
        {
            yield return StartRun();
            EndOfWave(SiegeEventTuning.SurvivalAfter);
            Run.Account.Settle(Run);
            int before = Run.Account.Sigils;
            yield return WaitFor(() => Run.Stage == SiegeStage.Event);
            int during = Run.Account.Sigils;
            Assert.GreaterOrEqual(during, before);
            yield return PlayUntil(() => Run.Stage != SiegeStage.Event);
            Assert.AreEqual(during, Run.Account.Sigils, "the wave it follows was paid for as it began");
        }
    }

    // A player is moved into an arena and back again whatever they are doing at that moment.
    public class SiegeEventMoveTests : SiegeEventRun
    {
        // From a fight that has just been won, back to the shrine.
        IEnumerator UntilLeaving(string champion)
        {
            yield return StartRun(champion);
            yield return IntoEvent(SiegeEventKind.Survival);
            CallSiege("EndFight");
            yield return null;
            Assert.AreEqual(SiegeEventPhase.Over, Run.EventPhase);
            Assert.AreEqual(SiegeArenas.Common, SiegeArenas.At(Me.transform.position));
        }

        static void Travel(bool timeslip)
        {
            if (timeslip) Timeslipped.Begin(Me.gameObject, Me.gameObject, 0.5f, 13f, new Timeslipped.Arrival());
            else Me.GetComponent<DustForm>().ReplayActivate();
        }

        static void AssertWhole()
        {
            Assert.IsFalse(Timeslipped.IsActive(Me.gameObject));
            Assert.IsFalse(Me.GetComponent<DustForm>().CarriesCharacter);
            Assert.IsFalse(Me.Health.Invulnerable);
            Assert.IsTrue(Me.GetComponent<CharacterController>().enabled);
            Assert.IsTrue(Me.GetComponentsInChildren<Renderer>().Any(r => r.enabled && !(r is LineRenderer)), "to be seen again");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator InTheMiddleOfTravelling_AsItEnds_APlayerStaysAtTheShrine([Values(false, true)] bool timeslip)
        {
            yield return UntilLeaving("Sorcerer");
            Travel(timeslip);
            yield return new WaitForSeconds(0.15f);
            CallSiege("LeaveEvent");
            yield return new WaitForSeconds(1f);
            Assert.AreEqual(-1, SiegeArenas.At(Me.transform.position), "not back in the arena, where nobody would ever find them");
            Assert.Less(Vector3.Distance(Me.transform.position, SiegeMap.Shrine), 15f);
            AssertWhole();
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator InTheMiddleOfTravelling_AsItBegins_APlayerIsInTheArena([Values(false, true)] bool timeslip)
        {
            yield return StartRun("Sorcerer");
            EndOfWave(4);
            CallSiege("HoldEvent", SiegeEventKind.Farming);
            Travel(timeslip);
            yield return new WaitForSeconds(0.15f);
            CallSiege("EnterArenas");
            yield return new WaitForSeconds(1f);
            Assert.AreEqual(SiegeArenas.Common, SiegeArenas.At(Me.transform.position));
            AssertWhole();
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator AnUltimateCutShort_GivesItsEnergyBack()
        {
            yield return StartRun("SanguinaryGuard");
            EndOfWave(4);
            CallSiege("HoldEvent", SiegeEventKind.Farming);
            var energy = Me.GetComponent<Energy>();
            energy.Restore(energy.Max);
            typeof(Ability).GetMethod("BeginCast", Any).Invoke(Me.GetComponent<WingsOfTheAngel>(), null);
            yield return null;
            Assert.Less(energy.Current, energy.Max, "it is being cast");
            CallSiege("EnterArenas");
            Assert.AreEqual(energy.Max, energy.Current, 0.01f);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator SpentCharges_AreThereAgain([Values("Hospitaller", "Bullgryn")] string champion)
        {
            yield return StartRun(champion);
            Ability ability = champion == "Bullgryn" ? (Ability)Me.GetComponent<Brace>() : Me.GetComponent<DoveStrike>();
            int Ready() => champion == "Bullgryn" ? ability.ExChargesReady : ability.ChargesReady;
            int all = Ready();
            Assert.Greater(all, 0);
            object timers = champion == "Bullgryn"
                ? typeof(Brace).GetProperty("RationSlots", Any).GetValue(ability)
                : typeof(DoveStrike).GetField("chargeReady", Any).GetValue(ability);
            for (int i = 0; i < ((float[])timers).Length; i++) ((float[])timers)[i] = Time.time + 60f;
            Assert.AreEqual(0, Ready());
            SiegeGame.Refit(true);
            Assert.AreEqual(all, Ready());
        }

        // It goes on ticking past everything that shelters a player, so it must not come along.
        [UnityTest, Timeout(120000)]
        public IEnumerator DamageStillOwed_IsForgotten()
        {
            yield return StartRun("OrkNob");
            var pain = Me.GetComponent<ArdAsNails>();
            Me.Health.TakeDamage(60f, null);
            Assert.Greater(pain.Pool, 0f);
            CallSiege("Restore", Me, true);
            Assert.AreEqual(0f, pain.Pool);
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(Me.Health.Max, Me.Health.Current, 0.01f);
        }

        // What a client's copy of an enemy answers its own player before the server has.
        [UnityTest, Timeout(120000)]
        public IEnumerator NothingLandsOnTheGiant_ForAClientEither()
        {
            yield return StartRun();
            yield return IntoEvent(SiegeEventKind.Survival);
            bool? landed = null;
            typeof(SiegeEnemy).GetMethod("RelayStrike", Any).Invoke(SiegeEnemy.All[0], new object[] { Hit.Direct(20f), Me.gameObject, (System.Action<bool>)(ok => landed = ok) });
            Assert.AreEqual(false, landed);
        }

        // Its two lines cross under the player.
        [UnityTest, Timeout(120000)]
        public IEnumerator ACross_StrikesOnlyOnce()
        {
            yield return StartRun();
            yield return IntoEvent(SiegeEventKind.Mirror, 13);
            SetSiege("StageEnds", Time.time + 1000f);
            var brain = (MirrorBrain)SiegeEnemy.All[0].Brain;
            brain.Use(MirrorKits.Of("Mandrake"));
            typeof(SiegeBossBrain).GetMethod("DropPlans", Any).Invoke(brain, null);
            SiegeEnemy.All[0].CallOff();
            Me.Health.SetRunMaxHealth(20000f);
            Me.Health.HealPermanent(20000f, null);
            int hits = 0;
            Me.Health.DamageTaken += (_, __) => hits++;
            yield return null; // its player is where it looks for them
            MirrorMove cross = brain.Kit.Moves.First(m => m.Kind == MirrorKind.Cross);
            Assert.IsTrue((bool)typeof(MirrorBrain).GetMethod("Strike", Any).Invoke(brain, new object[] { cross, cross.Reach, 6f }));
            Assert.AreEqual(2, Object.FindObjectsByType<SiegeHazard>().Count(h => h.Spec.Contains(Me.transform.position)));
            yield return new WaitForSeconds(cross.Windup + 0.3f);
            Assert.AreEqual(1, hits);
        }

        // Thrown at it while everybody waits for the fight, a stun would otherwise give the first seconds away.
        [UnityTest, Timeout(120000)]
        public IEnumerator BeforeTheFight_NothingHoldsAnOpponent()
        {
            yield return StartRun();
            EndOfWave(7);
            CallSiege("HoldEvent", SiegeEventKind.Duel);
            Run.ChoosePrize(0);
            yield return WaitFor(() => Run.EventPhase == SiegeEventPhase.Ready);
            GameObject foe = SiegeEnemy.All[0].gameObject;
            Stunned.Apply(foe, 8f);
            Assert.IsFalse(Stunned.IsStunned(foe));
            yield return WaitFor(() => Run.EventFighting, 20f, 8f);
            Stunned.Apply(foe, 1f);
            Assert.IsTrue(Stunned.IsStunned(foe), "from then on it can be");
        }
    }
}
