using System;
using System.Collections.Generic;
using Anathema.Combat;
using Anathema.Net;
using Anathema.Player;
using UnityEngine;

namespace Anathema.Siege
{
    // Special events (SiegeEventTuning): a stage of their own between two waves, held away from the map. The wave they follow
    // is over and paid for by then, no other timer runs, and the shrine can't be hurt outside a wave.
    //
    // Everybody enters an event at full health and is back at the shrine at full health after it, whatever happened there.
    // Falling in one costs what it would have paid and nothing else: it is no death of the run, there is no waiting to return,
    // and the energy a player came with is theirs again.
    public partial class SiegeGame
    {
        // --- What the HUD shows (every machine) -----------------------------------------------------------------------------

        public SiegeEventKind Event { get; private set; }           // None outside SiegeStage.Event
        public SiegeEventPhase EventPhase { get; private set; }     // its time left is StageRemaining
        public float EventPhaseSeconds { get; private set; }        // how long this phase lasts in all
        public bool EventFighting => Stage == SiegeStage.Event && EventPhase == SiegeEventPhase.Fight;
        public int EventLeft { get; private set; }                  // farming: enemies still to be killed, those to come included
        public int EventTotal { get; private set; }                 // farming: how many there are in all

        public int Kills { get; private set; }                      // by the whole party, in waves
        public int DuelsHeld { get; private set; }
        public int DuelAt { get; private set; }                     // the kills that open the next duel; 0 when there is none left
        public bool DuelOpen => DuelAt > 0 && Kills >= DuelAt;      // it follows this wave, or the next if another event does

        readonly Dictionary<ulong, SiegeEntrant> entrants = new Dictionary<ulong, SiegeEntrant>();
        public IReadOnlyDictionary<ulong, SiegeEntrant> Entrants => entrants;
        static readonly SiegeEntrant Outside = new SiegeEntrant { Arena = -1, State = SiegeEventState.Lost, Prize = -1 };
        public SiegeEntrant EntrantOf(ulong client) => entrants.TryGetValue(client, out SiegeEntrant e) ? e : Outside;
        public SiegeEntrant Mine => EntrantOf(NetGame.Instance.LocalClientId);

        public bool ChoosingPrize => Stage == SiegeStage.Event && EventPhase == SiegeEventPhase.Call && SiegeEventTuning.IsDuel(Event)
                                     && SiegeEventTuning.Prizes(Event).Count > 0 && entrants.ContainsKey(NetGame.Instance.LocalClientId) && Mine.Prize < 0;

        // The wave an event was earned with, which is what it pays by.
        int EventWave => Wave - 1;
        // What the event has paid each player who still stands in it, or would if it ended now, before what they wear adds to it.
        public int EventGold => Event == SiegeEventKind.Survival ? Mathf.FloorToInt(SiegeEventTuning.WavePay(EventWave) * SiegeEventTuning.SurvivalPay * RewardScale)
            : Event == SiegeEventKind.Farming && EventTotal > 0
                ? Mathf.FloorToInt(SiegeEventTuning.WavePay(EventWave) * SiegeEventTuning.FarmingPay * RewardScale * (EventTotal - EventLeft) / EventTotal) : 0;
        public string EventReward => SiegeEventTuning.Reward(Event, EventWave, RewardScale);

        public static event Action<SiegeEventPhase> EventPhaseChanged;

        // Who fights in this duel's arena, or null.
        public NetPlayer DuellistIn(int arena)
        {
            foreach (KeyValuePair<ulong, SiegeEntrant> e in entrants)
                if (e.Value.Arena == arena) return PlayerOf(e.Key);
            return null;
        }

        void EnterPhase(SiegeEventPhase phase, float seconds)
        {
            EventPhase = phase;
            EventPhaseSeconds = seconds;
            StageEnds = Time.time + seconds;
            // Whatever was still about to strike has nobody left to hurt.
            if (phase == SiegeEventPhase.Over) SiegeHazard.ClearAll();
            EventPhaseChanged?.Invoke(phase);
        }

        // --- Holding one (server) ---------------------------------------------------------------------------------------------

        int partyPlanned;            // the party size DuelAt was worked out for
        int farmingToCome;
        float farmingNext;

        // At the start of a run, and once a duel is over.
        void PlanDuel()
        {
            partyPlanned = Mathf.Max(1, NetPlayer.All.Count);
            DuelAt = DuelsHeld < SiegeEventTuning.Duels ? Mathf.Max(Kills + 1, SiegeEventTuning.DuelKills(DuelsHeld, partyPlanned)) : 0;
        }

        // A smaller party meets fewer enemies from now on, so what is left to kill shrinks with it.
        void ReplanDuel(int players)
        {
            players = Mathf.Max(1, players);
            if (DuelAt > Kills && players != partyPlanned)
                DuelAt = Kills + Mathf.CeilToInt((DuelAt - Kills) * SiegeTuning.CountScale(players) / SiegeTuning.CountScale(partyPlanned));
            partyPlanned = players;
        }

        // An enemy fell in a wave. Whoever killed it, it counts for everyone.
        void CountKill()
        {
            bool open = DuelOpen;
            Kills++;
            if (!open && DuelOpen && !EventsOver && Wave < SiegeTuning.WaveCount)
                Announce(SiegeEventTuning.Name(SiegeEventTuning.DuelKind(DuelsHeld)) + " UNLOCKED", $"It begins once wave {DuelWave} is cleared");
        }

        // The wave an open duel follows: this one, or the next when another event follows this one.
        public int DuelWave => SiegeEventTuning.After(Wave) != SiegeEventKind.None ? Wave + 1 : Wave;

        // No event is held any more: past the last wave there are only waves, and also once the run is won, however early that was.
        public bool EventsOver => Victory || Wave > SiegeTuning.WaveCount;

        SiegeEventKind DueEvent()
        {
            if (EventsOver || NetPlayer.All.Count == 0) return SiegeEventKind.None;
            SiegeEventKind due = SiegeEventTuning.After(Wave - 1);
            // Never two in one break: a duel opened at the same time follows the next wave.
            return due != SiegeEventKind.None ? due : DuelOpen ? SiegeEventTuning.DuelKind(DuelsHeld) : SiegeEventKind.None;
        }

        // Called between two waves, with the wave number already on the coming one. False when it is time for no event.
        bool BeginEvent()
        {
            SiegeEventKind kind = DueEvent();
            if (kind == SiegeEventKind.None) return false;
            HoldEvent(kind);
            return true;
        }

        void HoldEvent(SiegeEventKind kind)
        {
            Event = kind;
            bool duel = SiegeEventTuning.IsDuel(kind);
            entrants.Clear();
            int place = 0;
            foreach (NetPlayer p in NetPlayer.All)
                if (p != null)
                    entrants[p.OwnerClientId] = new SiegeEntrant { Arena = duel ? SiegeArenas.FirstDuel + place++ : SiegeArenas.Common, Prize = -1 };
            EventLeft = EventTotal = 0;
            float call = duel && SiegeEventTuning.Prizes(kind).Count > 0 ? SiegeEventTuning.PrizeSeconds : SiegeEventTuning.CallSeconds;
            EnterStage(SiegeStage.Event, call);
            EnterPhase(SiegeEventPhase.Call, call);
            SendState();
        }

        void TickEvent()
        {
            bool time = Time.time >= StageEnds;
            switch (EventPhase)
            {
                case SiegeEventPhase.Call:
                    if (time || EveryoneChose()) EnterArenas();
                    break;
                case SiegeEventPhase.Ready:
                    if (time) BeginFight();
                    break;
                case SiegeEventPhase.Fight:
                    if (Event == SiegeEventKind.Farming) TickFarming();
                    if (time || Settled()) EndFight();
                    break;
                case SiegeEventPhase.Over:
                    if (time) LeaveEvent();
                    break;
            }
        }

        bool EveryoneChose()
        {
            if (!SiegeEventTuning.IsDuel(Event) || SiegeEventTuning.Prizes(Event).Count == 0) return false;
            foreach (SiegeEntrant e in entrants.Values) if (e.Prize < 0) return false;
            return true;
        }

        void EnterArenas()
        {
            int prizes = SiegeEventTuning.IsDuel(Event) ? SiegeEventTuning.Prizes(Event).Count : 0;
            if (prizes > 0)
                foreach (ulong client in new List<ulong>(entrants.Keys))
                    if (entrants[client].Prize < 0) SetEntrant(client, prize: random.Next(prizes));

            EnterPhase(SiegeEventPhase.Ready, SiegeEventTuning.ReadySeconds);
            SendState(); // before the opponents: whose image a mirror is follows from the entrants
            int index = 0, together = entrants.Count;
            foreach (NetPlayer p in NetPlayer.All)
            {
                if (p == null || !entrants.TryGetValue(p.OwnerClientId, out SiegeEntrant e)) continue;
                bool common = e.Arena == SiegeArenas.Common;
                Restore(p, true);
                p.GetComponent<PlayerMovement>().ServerPlace(SiegeArenas.Start(e.Arena, common ? index++ : 0, common ? together : 1));
                if (!common) SpawnEnemy(Event == SiegeEventKind.Mirror ? SiegeEnemyKind.Mirror : SiegeEnemyKind.Duelist, false, SiegeArenas.Opposite(e.Arena));
            }
            if (Event == SiegeEventKind.Survival) SpawnEnemy(SiegeEnemyKind.Giant, false, SiegeArenas.Opposite(SiegeArenas.Common));
            if (Event == SiegeEventKind.Farming)
            {
                farmingToCome = EventLeft = EventTotal = SiegeEventTuning.FarmingCount(entrants.Count);
            }
            SendState();
        }

        void BeginFight()
        {
            EnterPhase(SiegeEventPhase.Fight, SiegeEventTuning.FightSeconds(Event));
            farmingNext = Time.time;
            SendState();
        }

        void TickFarming()
        {
            int alive = AliveEnemies();
            EventLeft = farmingToCome + alive;
            if (farmingToCome <= 0 || Time.time < farmingNext || alive >= SiegeEventTuning.FarmingAlive) return;
            farmingNext = Mathf.Max(farmingNext, Time.time - 1f) + SiegeEventTuning.FarmingArrive / EventTotal;
            farmingToCome--;
            // Along the edge, away from whoever stands there.
            Vector3 centre = SiegeArenas.Centre(SiegeArenas.Common), at = centre;
            float best = -1f;
            for (int i = 0; i < 4; i++)
            {
                Vector3 spot = centre + Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f) * Vector3.forward * (SiegeArenas.CommonRadius - 1f);
                float near = float.MaxValue;
                foreach (NetPlayer p in NetPlayer.All) if (p != null && !p.Health.IsDead) near = Mathf.Min(near, (p.transform.position - spot).sqrMagnitude);
                if (near <= best) continue;
                best = near;
                at = spot;
            }
            SpawnEnemy(SiegeEnemyKind.Straggler, false, at);
        }

        // Nothing is left to fight for, so the rest of the time needn't be waited out.
        bool Settled()
        {
            if (Event == SiegeEventKind.Farming && farmingToCome <= 0 && AliveEnemies() == 0) return true;
            foreach (SiegeEntrant e in entrants.Values) if (e.State == SiegeEventState.In) return false;
            return true;
        }

        // The time is up, or everyone's part in it is over.
        void EndFight()
        {
            bool duel = SiegeEventTuning.IsDuel(Event);
            foreach (NetPlayer p in NetPlayer.All)
            {
                if (p == null || EntrantOf(p.OwnerClientId).State != SiegeEventState.In) continue;
                SetEntrant(p.OwnerClientId, state: duel ? SiegeEventState.Lost : SiegeEventState.Won);
                if (Event == SiegeEventKind.Survival) PayEvent(p, SiegeEventTuning.SurvivalPay);
            }
            EnterPhase(SiegeEventPhase.Over, SiegeEventTuning.OverSeconds);
            DismissEnemies();
            SendState();
        }

        // Gold and experience for one player, as a share of what the wave before paid.
        void PayEvent(NetPlayer p, float share)
        {
            if (!p.TryGetComponent(out SiegeHero hero)) return;
            float gold = SiegeEventTuning.WavePay(EventWave) * share * RewardScale;
            hero.Award(gold, SiegeEventTuning.XpFor(gold, EventWave));
        }

        // They leave with the event: nobody killed them, so they pay nothing.
        void DismissEnemies()
        {
            foreach (SiegeEnemy e in SiegeEnemy.All.ToArray())
            {
                if (e == null || !SiegeEventEnemies.Is(e.Kind)) continue;
                NetGame.Instance.SiegeSendDeath(e.Id, Nobody);
                RemoveEnemy(e);
            }
        }

        void LeaveEvent()
        {
            DismissEnemies();
            if (SiegeEventTuning.IsDuel(Event))
            {
                DuelsHeld++;
                PlanDuel();
            }
            foreach (NetPlayer p in NetPlayer.All) if (p != null) Restore(p, false);
            Event = SiegeEventKind.None;
            entrants.Clear();
            ToNextWave();
        }

        // --- What happens in one (server) ---------------------------------------------------------------------------------------

        void SetEntrant(ulong client, SiegeEventState? state = null, int? prize = null)
        {
            if (!entrants.TryGetValue(client, out SiegeEntrant e)) return;
            if (state != null) e.State = state.Value;
            if (prize != null) e.Prize = prize.Value;
            entrants[client] = e;
        }

        // An enemy fell during an event. `killer` as in ServerEnemyDied.
        void EventEnemyDied(SiegeEnemy enemy, GameObject killer)
        {
            int arena = SiegeArenas.At(enemy.transform.position);
            SiegeEnemyKind kind = enemy.Kind;
            NetGame.Instance.SiegeSendDeath(enemy.Id, killer != null && killer.TryGetComponent(out NetPlayer player) ? player.OwnerClientId : Nobody);
            RemoveEnemy(enemy);
            if (!EventFighting) return;
            if (kind == SiegeEnemyKind.Straggler)
            {
                foreach (NetPlayer p in NetPlayer.All) if (p != null) PayEvent(p, SiegeEventTuning.FarmingPay / EventTotal);
                EventLeft = Mathf.Max(0, EventLeft - 1);
                return;
            }
            NetPlayer winner = DuellistIn(arena);
            if (!SiegeEventEnemies.IsDuelist(kind) || winner == null || EntrantOf(winner.OwnerClientId).State != SiegeEventState.In) return;
            SetEntrant(winner.OwnerClientId, state: SiegeEventState.Won);
            IReadOnlyList<int> prizes = SiegeEventTuning.Prizes(Event);
            int prize = EntrantOf(winner.OwnerClientId).Prize;
            if (prize >= 0 && prize < prizes.Count && winner.TryGetComponent(out SiegeHero hero)) SiegeArtefacts.Give(hero, prizes[prize]);
            SendState();
        }

        // A player fell. True when it happened in an event, which is then all there is to it.
        bool EventPlayerDied(NetPlayer player)
        {
            if (Stage != SiegeStage.Event) return false;
            SiegeEntrant e = EntrantOf(player.OwnerClientId);
            if (e.State == SiegeEventState.In && EventPhase == SiegeEventPhase.Fight)
            {
                SetEntrant(player.OwnerClientId, state: SiegeEventState.Lost);
                if (SiegeEventTuning.IsDuel(Event)) ClearDuel(e.Arena);
            }
            SendState();
            return true;
        }

        // The opponent of somebody who fell or left has nobody to fight.
        void ClearDuel(int arena)
        {
            foreach (SiegeEnemy enemy in SiegeEnemy.All.ToArray())
                if (enemy != null && SiegeEventEnemies.IsDuelist(enemy.Kind) && SiegeArenas.At(enemy.transform.position) == arena)
                {
                    enemy.CallOff();
                    NetGame.Instance.SiegeSendDeath(enemy.Id, Nobody);
                    RemoveEnemy(enemy);
                }
        }

        void EventPlayerLeft(ulong client)
        {
            int players = 0;
            foreach (NetPlayer p in NetPlayer.All) if (p != null && p.OwnerClientId != client) players++;
            ReplanDuel(players);
            if (!entrants.TryGetValue(client, out SiegeEntrant e)) return;
            entrants.Remove(client);
            if (Stage == SiegeStage.Event && SiegeEventTuning.IsDuel(Event)) ClearDuel(e.Arena);
        }

        // Nobody can be hurt in an event but by what they are fighting in it.
        bool Sheltered(NetPlayer p) => Stage == SiegeStage.Event && (EventPhase != SiegeEventPhase.Fight || EntrantOf(p.OwnerClientId).State != SiegeEventState.In);

        // Any machine: the prize this player fights for.
        public void ChoosePrize(int index)
        {
            if (!ChoosingPrize || index < 0 || index >= SiegeEventTuning.Prizes(Event).Count) return;
            NetGame.Instance.SiegeSendPrize(index);
            SetEntrant(NetGame.Instance.LocalClientId, prize: index); // shown at once; the server's next state agrees
        }

        public void ServerPrize(ulong client, int index)
        {
            if (!authority || Stage != SiegeStage.Event || EventPhase != SiegeEventPhase.Call || index < 0 || index >= SiegeEventTuning.Prizes(Event).Count) return;
            SetEntrant(client, prize: index);
            SendState();
        }

        // --- In and out of the arenas -----------------------------------------------------------------------------------------

        // Server: full health, nothing left that goes on hurting, standing at the shrine. On the way in the caller then puts
        // them in their arena. A stun or a slow is over long before the next fight begins.
        void Restore(NetPlayer p, bool entering)
        {
            returnsAt.Remove(p.OwnerClientId);
            p.ServerDead = false;
            p.ServerResetForRound();
            if (p.TryGetComponent(out Abilities.OrkNob.ArdAsNails nails)) nails.Clear();
            Timeslipped.Clear(p.gameObject);
            if (p.IsOwner) Refit(entering);
            else NetGame.Instance.SiegeSendRefit(p.OwnerClientId, entering);
        }

        static float energyKept;

        // The owner's side of it: whatever they were in the middle of ends, every ability is ready, and what energy an event
        // has used up comes back after it.
        public static void Refit(bool entering)
        {
            NetPlayer me = NetPlayer.Local;
            if (me == null || !me.TryGetComponent(out Energy energy)) return;
            // First of all, so that whoever is in the middle of going somewhere stays where the server has put them.
            if (me.TryGetComponent(out Abilities.Sorcerer.DustForm dust)) dust.EndHere();
            Timeslipped.Clear(me.gameObject);
            // The other machines hear of this one, so no copy goes on holding up a shield. What a wind-up had cost comes back
            // with it, before the energy is counted.
            Abilities.Ability.InterruptAll(me.gameObject);
            if (entering) energyKept = energy.Current;
            float has = Mathf.Max(energyKept, energy.Current);
            me.ResetForRematch();
            foreach (Abilities.Ability a in me.GetComponents<Abilities.Ability>()) a.RefillCharges();
            energy.Restore(has);
        }

        // --- State for the other machines ---------------------------------------------------------------------------------------

        void WriteEvents(ref Unity.Netcode.FastBufferWriter w)
        {
            w.WriteValueSafe(Kills);
            w.WriteValueSafe(DuelAt);
            w.WriteValueSafe((byte)DuelsHeld);
            w.WriteValueSafe((byte)Event);
            if (Event == SiegeEventKind.None) return;
            w.WriteValueSafe((byte)EventPhase);
            w.WriteValueSafe(EventPhaseSeconds);
            w.WriteValueSafe(EventLeft);
            w.WriteValueSafe(EventTotal);
            w.WriteValueSafe((byte)entrants.Count);
            foreach (KeyValuePair<ulong, SiegeEntrant> e in entrants)
            {
                w.WriteValueSafe(e.Key);
                w.WriteValueSafe((byte)e.Value.Arena);
                w.WriteValueSafe((byte)e.Value.State);
                w.WriteValueSafe((sbyte)e.Value.Prize);
            }
        }

        void ReadEvents(Unity.Netcode.FastBufferReader r)
        {
            r.ReadValueSafe(out int kills);
            r.ReadValueSafe(out int duelAt);
            r.ReadValueSafe(out byte held);
            r.ReadValueSafe(out byte kind);
            Kills = kills;
            DuelAt = duelAt;
            DuelsHeld = held;
            bool fresh = Event != (SiegeEventKind)kind;
            int mine = fresh ? -1 : Mine.Prize;
            Event = (SiegeEventKind)kind;
            entrants.Clear();
            if (Event == SiegeEventKind.None) return;
            r.ReadValueSafe(out byte phase);
            r.ReadValueSafe(out float seconds);
            r.ReadValueSafe(out int left);
            r.ReadValueSafe(out int total);
            r.ReadValueSafe(out byte count);
            for (int i = 0; i < count; i++)
            {
                r.ReadValueSafe(out ulong client);
                r.ReadValueSafe(out byte arena);
                r.ReadValueSafe(out byte state);
                r.ReadValueSafe(out sbyte prize);
                entrants[client] = new SiegeEntrant { Arena = arena, State = (SiegeEventState)state, Prize = prize };
            }
            EventLeft = left;
            EventTotal = total;
            // This player's own choice stands until the server has heard it.
            if (mine >= 0 && Mine.Prize < 0) SetEntrant(NetGame.Instance.LocalClientId, prize: mine);
            // ReceiveState sets StageEnds right after this, to what is really left of it.
            if (fresh || EventPhase != (SiegeEventPhase)phase) EnterPhase((SiegeEventPhase)phase, seconds);
            EventPhaseSeconds = seconds;
        }
    }
}
