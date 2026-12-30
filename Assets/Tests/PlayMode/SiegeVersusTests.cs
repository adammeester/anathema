using System.Collections;
using System.Collections.Generic;
using System.Linq;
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
    // Siege's duel between two players of the party. The others aren't really there (SiegeEventRun.AddFriend), so their deaths
    // are reported by hand; what their own machines make of it needs joined clients.
    public class SiegeVersusTests : SiegeEventRun
    {
        const int Wave = 7;

        NetPlayer Friend(ulong id)
        {
            NetPlayer friend = AddFriend(id);
            friend.gameObject.SetActive(true); // for as long as it takes what the run puts on a player to wake up
            friend.gameObject.AddComponent<SiegeBoons>();
            var hero = friend.gameObject.AddComponent<SiegeHero>();
            friend.gameObject.SetActive(false);
            friend.Health.DamageScale = source => (float)CallSiege("PlayerTakes", friend, hero, source);
            return friend;
        }

        static void Die(NetPlayer p)
        {
            Fall(p);
            if (p != Me) Run.ServerPlayerDied(p);
        }

        // Holds the duel again and again until this player's part in it is `state`.
        static void Hold(SiegeEventState state, SiegeEventKind kind = SiegeEventKind.Versus)
        {
            EndOfWave(Wave);
            for (int i = 0; i < 200; i++)
            {
                CallSiege("HoldEvent", kind);
                if (Run.Mine.State == state) return;
            }
            Assert.Fail("never " + state);
        }

        static IEnumerator IntoFight(SiegeEventState state = SiegeEventState.In, int prize = 0)
        {
            Hold(state);
            if (state == SiegeEventState.In) Run.ChoosePrize(prize);
            yield return WaitFor(() => Run.EventFighting, 20f, 8f);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator TwoAreDrawnAtRandom_AndTheThirdWatches()
        {
            yield return StartRun();
            Friend(77);
            Friend(78);
            EndOfWave(Wave);
            var watched = new Dictionary<ulong, int>();
            for (int i = 0; i < 300; i++)
            {
                CallSiege("HoldEvent", SiegeEventKind.Versus);
                Assert.AreEqual(3, Run.Entrants.Count);
                Assert.AreEqual(2, Run.Entrants.Values.Count(e => e.State == SiegeEventState.In));
                ulong who = Run.Entrants.Single(e => e.Value.State == SiegeEventState.Watching).Key;
                watched[who] = watched.TryGetValue(who, out int n) ? n + 1 : 1;
            }
            Assert.AreEqual(3, watched.Count);
            foreach (int n in watched.Values) Assert.That(n, Is.InRange(60, 140), "each as likely as the others");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator AVoteOfTwo_HoldsADuelBetweenThem()
        {
            yield return StartRun();
            Friend(77);
            typeof(SiegeGame).GetField("duelChance", Any).SetValue(Run, 1f);
            EndOfWave(5);
            SetSiege("Wave", 6);
            CallSiege("ToNextWave");
            int duel = Run.VoteOptions.IndexOf(SiegeRisk.Duel);
            Assert.AreEqual(2, duel);
            Run.CastVote(duel);
            Run.ServerVote(77, duel);
            yield return WaitFor(() => Run.Stage == SiegeStage.Event);
            Assert.AreEqual(SiegeEventKind.Versus, Run.Event);
            Assert.IsTrue(Run.ChoosingPrize);
            Assert.AreEqual(0, SiegeEnemy.All.Count);
            SetSiege("StageEnds", 0f);
            yield return WaitFor(() => Run.EventPhase == SiegeEventPhase.Ready);
            Assert.That(Run.Mine.Prize, Is.InRange(0, 2), "chosen for whoever didn't");
            Assert.That(Run.EntrantOf(77).Prize, Is.InRange(0, 2));
        }

        // They face each other across the arena, and are on the same side until the countdown ends.
        [UnityTest, Timeout(120000)]
        public IEnumerator TheTwoAreOpponents_OnlyWhileTheyFight()
        {
            yield return StartRun();
            NetPlayer friend = Friend(77);
            Hold(SiegeEventState.In);
            Run.ChoosePrize(0);
            Run.ServerPrize(77, 1);
            yield return WaitFor(() => Run.EventPhase == SiegeEventPhase.Ready, 20f, 8f);
            yield return null;
            Assert.AreEqual(friend.Health.Team, Me.Health.Team);
            Assert.IsTrue(Run.HoldsFire);
            Assert.IsTrue(NetGame.BlocksInput);
            Assert.AreEqual(SiegeArenas.FirstDuel, SiegeArenas.At(Me.transform.position));
            Assert.AreEqual(SiegeArenas.FirstDuel, SiegeArenas.At(friend.transform.position));
            Vector3 centre = SiegeArenas.Centre(SiegeArenas.FirstDuel);
            Assert.AreEqual(Mathf.Abs(Me.transform.position.z - centre.z), Mathf.Abs(friend.transform.position.z - centre.z), 0.3f);
            Assert.Greater(Vector3.Distance(Me.transform.position, friend.transform.position), 10f);

            yield return WaitFor(() => Run.EventFighting, 20f, 8f);
            Assert.AreNotEqual(friend.Health.Team, Me.Health.Team);
            Assert.IsFalse(Run.HoldsFire);
            Assert.AreSame(friend, Run.RivalOf(Me));
            Assert.AreEqual(0, SiegeEnemy.All.Count, "nobody else is in it");
            yield return WaitFor(() => Run.EventFighting && Time.time > 0f);
            Assert.IsTrue(Run.EventFighting, "it goes on without an enemy");

            Die(friend);
            yield return WaitFor(() => Run.EventPhase == SiegeEventPhase.Over);
            Assert.AreEqual(SiegeTuning.PlayerTeam, friend.Health.Team);
            Assert.AreEqual(SiegeTuning.PlayerTeam, Me.Health.Team);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator TheWinner_TakesTheArtefact_AndTheOthersArePaid()
        {
            yield return StartRun();
            NetPlayer friend = Friend(77), third = Friend(78);
            var heroes = new[] { friend.GetComponent<SiegeHero>(), third.GetComponent<SiegeHero>() };
            yield return IntoFight(SiegeEventState.In, 1);
            NetPlayer rival = Run.RivalOf(Me);
            int gold = Hero.Gold, theirs = heroes.Sum(h => h.Gold);
            // Whichever of the two has changed teams, only the opponent is shown as an enemy.
            NetPlayer onlooker = rival == friend ? third : friend;
            Assert.IsFalse(SiegeGame.FriendHere(rival.Health));
            Assert.IsTrue(SiegeGame.FriendHere(onlooker.Health));
            Me.Health.SetTeam(SiegeTuning.EnemyTeam);
            rival.Health.SetTeam(SiegeTuning.PlayerTeam);
            Assert.IsFalse(SiegeGame.FriendHere(rival.Health));
            Assert.IsTrue(SiegeGame.FriendHere(onlooker.Health));

            Die(rival);
            Assert.AreEqual(SiegeEventState.Won, Run.Mine.State);
            Assert.AreEqual(SiegeEventState.Lost, Run.EntrantOf(rival.OwnerClientId).State);
            Assert.AreEqual(SiegeArtefacts.Prizes(SiegeEventKind.Versus)[1], Hero.Items.At(9)?.Id);
            yield return WaitFor(() => Run.EventPhase == SiegeEventPhase.Over);
            int paid = SiegeEventTuning.VersusGold(Run.EventWave, Run.RewardScale);
            Assert.Greater(paid, 0);
            Assert.AreEqual(gold, Hero.Gold, "the artefact is the winner's pay");
            Assert.AreEqual(2 * paid, heroes.Sum(h => h.Gold) - theirs, 2f, "the loser and whoever watched get the same");
            yield return WaitFor(() => Run.Stage != SiegeStage.Event, 20f, 8f);
            Assert.AreEqual(SiegeStage.Warmup, Run.Stage);
            Assert.AreEqual(1, Run.DuelsHeld);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator TheLoser_IsPaid_AndHasNotDiedInTheRun()
        {
            yield return StartRun();
            NetPlayer friend = Friend(77);
            yield return IntoFight();
            Run.ServerPrize(77, 0); // too late: it changes nothing
            int chosen = Run.EntrantOf(77).Prize, gold = Hero.Gold;
            Die(Me);
            Assert.AreEqual(SiegeEventState.Lost, Run.Mine.State);
            Assert.AreEqual(SiegeEventState.Won, Run.EntrantOf(77).State);
            Assert.AreEqual(SiegeArtefacts.Prizes(SiegeEventKind.Versus)[chosen], friend.GetComponent<SiegeHero>().Items.At(9)?.Id);
            yield return WaitFor(() => Run.Stage != SiegeStage.Event, 20f, 8f);
            yield return null;
            Assert.AreEqual(SiegeEventTuning.VersusGold(Wave - 1, 1f), Hero.Gold - gold, 1f);
            Assert.AreEqual(0, Run.MyDeaths);
            Assert.AreEqual(Me.Health.Max, Me.Health.Current, 0.01f);
            Assert.IsNull(Hero.Items.At(9));
        }

        // Out of time, the higher share of health left wins, not the higher number.
        [UnityTest, Timeout(120000)]
        public IEnumerator OutOfTime_TheHigherShareOfHealthWins()
        {
            yield return StartRun();
            NetPlayer friend = Friend(77);
            yield return IntoFight();
            Me.Health.DamageScale = null;
            Me.Health.TakeDamage(Me.Health.Max * 0.3f, null, true);
            friend.Health.DamageScale = null;
            friend.Health.TakeDamage(friend.Health.Max * 0.2f, null, true);
            SetSiege("StageEnds", 0f);
            yield return WaitFor(() => Run.EventPhase == SiegeEventPhase.Over);
            Assert.AreEqual(SiegeEventState.Lost, Run.Mine.State);
            Assert.AreEqual(SiegeEventState.Won, Run.EntrantOf(77).State);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator OutOfTime_WithNobodyHurt_NobodyWins()
        {
            yield return StartRun();
            Friend(77);
            yield return IntoFight();
            int gold = Hero.Gold;
            SetSiege("StageEnds", 0f);
            yield return WaitFor(() => Run.EventPhase == SiegeEventPhase.Over);
            Assert.AreEqual(SiegeEventState.Lost, Run.Mine.State);
            Assert.AreEqual(SiegeEventState.Lost, Run.EntrantOf(77).State);
            Assert.Greater(Hero.Gold, gold);
            Assert.IsNull(Hero.Items.At(9));
        }

        // What a player has put into damage counts as much as what the other has put into health.
        [UnityTest, Timeout(120000)]
        public IEnumerator WhatTheyHaveBought_CountsInTheDuel()
        {
            yield return StartRun();
            NetPlayer friend = Friend(77);
            Hero.Award(0f, 5000f);
            Hero.Changed();
            Assert.Greater(Hero.Stats.AbilityDamage, 0f);
            yield return IntoFight();
            float before = friend.Health.Current, expected = 20f * SiegeHero.DealtScale(Me.gameObject, friend.Health) * friend.GetComponent<SiegeHero>().TakenScale(Me.gameObject);
            Assert.Greater(expected, 20f);
            Assert.IsTrue(friend.Health.ApplyHitLocal(Hit.Direct(20f), Me.gameObject));
            Assert.AreEqual(expected, before - friend.Health.Current, 0.1f);

            // Critical hits too, from LMB.
            SiegeItem band = SiegeItemCatalog.All.First(i => i.Slot == SiegeItemSlot.Ring && i.Stats.CriticalChance > 0f);
            Hero.Items.Put(Hero.Items.DealFor(band).Place, band.Id);
            Hero.Changed();
            System.Reflection.FieldInfo luck = typeof(SiegeHero).GetField("luck", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            object real = luck.GetValue(null);
            try
            {
                float Lost(float roll)
                {
                    luck.SetValue(null, (System.Func<float>)(() => roll));
                    float had = friend.Health.Current;
                    Assert.IsTrue(friend.Health.ApplyHitLocal(Hit.Direct(10f).AsBasic(), Me.gameObject));
                    return had - friend.Health.Current;
                }
                float plain = Lost(1f);
                Assert.Greater(plain, 0f);
                Assert.AreEqual(plain * SiegeHero.CriticalDamage, Lost(0f), 0.1f);
            }
            finally { luck.SetValue(null, real); }
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator WhoeverWatches_StaysAtTheShrine_AndSeesTheDuel()
        {
            yield return StartRun();
            NetPlayer friend = Friend(77), third = Friend(78);
            friend.gameObject.SetActive(true); // the camera follows somebody who is there
            Hold(SiegeEventState.Watching);
            Assert.IsFalse(Run.ChoosingPrize);
            Assert.IsFalse(Run.Watching, "not before the two are in the arena");
            yield return WaitFor(() => Run.EventPhase == SiegeEventPhase.Ready, 30f, 8f);
            yield return WaitFor(() => Run.EventFighting, 20f, 8f);
            yield return null;
            Assert.IsTrue(Run.Watching);
            Assert.IsTrue(NetGame.BlocksInput);
            Assert.IsTrue(SiegeGame.FriendHere(friend.Health) && SiegeGame.FriendHere(third.Health), "neither of the two is shown as an enemy");
            Assert.AreEqual(-1, SiegeArenas.At(Me.transform.position));
            var seen = (NetPlayer)Field("spectateTarget");
            Assert.IsTrue(seen == friend || seen == third);
            Call("UpdateSpectate");
            Assert.AreEqual(SiegeArenas.FirstDuel, SiegeArenas.At(((NetPlayer)Field("spectateTarget")).transform.position));
            Me.Health.TakeDamage(50f, null, true);
            Assert.AreEqual(Me.Health.Max, Me.Health.Current, 0.01f, "nothing can happen to them meanwhile");

            int gold = Hero.Gold;
            Die(friend);
            Assert.AreEqual(SiegeEventState.Won, Run.EntrantOf(78).State);
            yield return null;
            Assert.IsTrue(Run.Watching, "until everybody is back");
            Assert.AreSame(third, Field("spectateTarget"));
            yield return WaitFor(() => Run.Stage != SiegeStage.Event, 20f, 8f);
            yield return null;
            Assert.IsNull(Field("spectateTarget"));
            Assert.IsFalse(NetGame.BlocksInput);
            Assert.Greater(Hero.Gold, gold);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator WhenOneLeavesTheFight_TheOtherWins()
        {
            yield return StartRun();
            Friend(77);
            yield return IntoFight();
            NetPlayer.All.RemoveAll(p => p.OwnerClientId == 77);
            Run.PlayerLeft(77);
            Assert.AreEqual(SiegeEventState.Won, Run.Mine.State);
            yield return WaitFor(() => Run.EventPhase == SiegeEventPhase.Over);
            Assert.AreEqual(SiegeTuning.PlayerTeam, Me.Health.Team);
            Assert.IsNotNull(Hero.Items.At(9));
        }

        // Before it has begun, whoever is left makes up the duel, or meets the champion alone.
        [UnityTest, Timeout(120000)]
        public IEnumerator WhenOneLeavesBeforehand_TheDuelIsDrawnAgain()
        {
            yield return StartRun();
            Friend(77);
            Friend(78);
            Hold(SiegeEventState.Watching);
            NetPlayer.All.RemoveAll(p => p.OwnerClientId == 77);
            Run.PlayerLeft(77);
            yield return null;
            Assert.AreEqual(SiegeEventKind.Versus, Run.Event);
            Assert.AreEqual(SiegeEventState.In, Run.Mine.State);
            Assert.AreEqual(SiegeEventState.In, Run.EntrantOf(78).State);
            NetPlayer.All.RemoveAll(p => p.OwnerClientId == 78);
            Run.PlayerLeft(78);
            yield return null;
            Assert.AreEqual(SiegeEventKind.Duel, Run.Event);
            Assert.AreEqual(1, Run.Entrants.Count);
            Assert.AreEqual(SiegeEventPhase.Call, Run.EventPhase);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator ARunThatEndsInADuel_LeavesNobodyOnTheOtherSide()
        {
            yield return StartRun();
            NetPlayer friend = Friend(77);
            yield return IntoFight();
            Assert.AreNotEqual(Me.Health.Team, friend.Health.Team);
            SiegeGame.End();
            Assert.AreEqual(SiegeTuning.PlayerTeam, Me.Health.Team);
            Assert.AreEqual(SiegeTuning.PlayerTeam, friend.Health.Team);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator TheStateMessage_SaysWhoWatches()
        {
            yield return StartRun();
            Friend(77);
            Friend(78);
            yield return IntoFight(SiegeEventState.Watching);
            var go = new GameObject("Other machine");
            var copy = go.AddComponent<SiegeGame>();
            typeof(SiegeGame).GetProperty("Shrine", Any).SetValue(copy, SiegeShrine.Build(Vector3.up * 50f, SiegeTuning.ShrineHealth));
            var writer = new FastBufferWriter(1024, Allocator.Temp);
            Run.WriteState(ref writer);
            using (var reader = new FastBufferReader(writer, Allocator.Temp)) copy.ReceiveState(reader);
            writer.Dispose();
            Assert.AreEqual(SiegeEventKind.Versus, copy.Event);
            Assert.IsTrue(copy.Watching);
            Run.Duellists(out NetPlayer a, out NetPlayer b);
            copy.Duellists(out NetPlayer c, out NetPlayer d);
            Assert.AreSame(a, c);
            Assert.AreSame(b, d);
            Object.DestroyImmediate(copy.Shrine.gameObject);
            Object.DestroyImmediate(go);
        }
    }
}
