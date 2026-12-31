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
    //
    // A duel between two players is fought with everything an arena match is: for as long as the fight lasts one of the two is
    // on the other side (NetPlayer.ServerSetTeam), and their champions do to each other what they do there. What they have
    // bought and learnt counts, against the other's health and armour. Effects of items and upgrades that look for enemies of
    // the siege find none.
    public partial class SiegeGame
    {
        // --- What the HUD shows (every machine) -----------------------------------------------------------------------------

        public SiegeEventKind Event { get; private set; }           // None outside SiegeStage.Event
        public SiegeEventPhase EventPhase { get; private set; }     // its time left is StageRemaining
        public float EventPhaseSeconds { get; private set; }        // how long this phase lasts in all
        public bool EventFighting => Stage == SiegeStage.Event && EventPhase == SiegeEventPhase.Fight;
        public int EventLeft { get; private set; }                  // farming: enemies still to be killed, those to come included
        public int EventTotal { get; private set; }                 // farming: how many there are in all

        public int DuelsHeld { get; private set; }

        readonly Dictionary<ulong, SiegeEntrant> entrants = new Dictionary<ulong, SiegeEntrant>();
        public IReadOnlyDictionary<ulong, SiegeEntrant> Entrants => entrants;
        static readonly SiegeEntrant Outside = new SiegeEntrant { Arena = -1, State = SiegeEventState.Lost, Prize = -1 };
        public SiegeEntrant EntrantOf(ulong client) => entrants.TryGetValue(client, out SiegeEntrant e) ? e : Outside;
        public SiegeEntrant Mine => EntrantOf(NetGame.Instance.LocalClientId);

        public bool ChoosingPrize => Stage == SiegeStage.Event && EventPhase == SiegeEventPhase.Call && SiegeEventTuning.IsDuel(Event)
                                     && SiegeEventTuning.Prizes(Event).Count > 0 && entrants.ContainsKey(NetGame.Instance.LocalClientId) && Mine.State == SiegeEventState.In && Mine.Prize < 0;

        bool Versus => Stage == SiegeStage.Event && SiegeEventTuning.IsVersus(Event);
        // This player looks on at a duel between two others, from the moment those two are in the arena.
        public bool Watching => Versus && EventPhase != SiegeEventPhase.Call && Mine.State == SiegeEventState.Watching;
        // Their abilities hold still: a player who watches, and both opponents until the countdown is over. Until then they are
        // still on the same side, and what one of them laid down would be the other's as well.
        public bool HoldsFire => Watching || (Versus && EventPhase == SiegeEventPhase.Ready);
        // Who the camera of somebody who has fallen or watches can follow.
        public bool WorthWatching(NetPlayer p) => !Versus || EntrantOf(p.OwnerClientId).State != SiegeEventState.Watching;

        // The two of a duel between players, in the same order on every machine; null for one who has left.
        public void Duellists(out NetPlayer first, out NetPlayer second)
        {
            first = second = null;
            foreach (NetPlayer p in NetPlayer.All)
            {
                if (p == null || !entrants.TryGetValue(p.OwnerClientId, out SiegeEntrant e) || e.State == SiegeEventState.Watching) continue;
                if (first == null) first = p;
                else second = p;
            }
            if (second != null && second.OwnerClientId < first.OwnerClientId) (first, second) = (second, first);
        }

        // Whoever fights `p` in a duel between players.
        public NetPlayer RivalOf(NetPlayer p)
        {
            Duellists(out NetPlayer first, out NetPlayer second);
            return p == first ? second : p == second ? first : null;
        }

        // Whether this machine shows a fighter as a friend. In a duel between players one of the two changes teams, which would show
        // that player everybody who watches as an enemy, and those who watch one of the two in red: only the opponent is an enemy.
        public static bool FriendHere(Health h)
        {
            NetPlayer me = NetPlayer.Local;
            if (me == null || h == null) return false;
            if (h.Team == me.Health.Team) return true;
            if (Current == null || !Current.Versus || !h.TryGetComponent(out NetPlayer p)) return false;
            return p != Current.RivalOf(me);
        }

        // The wave an event was earned with, which is what it pays by.
        public int EventWave => Wave - 1;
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
                if (e.Value.Arena == arena && e.Value.State != SiegeEventState.Watching) return PlayerOf(e.Key);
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

        float duelChance = SiegeEventTuning.DuelChance;
        int farmingToCome;
        float farmingNext;

        // Whether the vote before this wave has a duel among its choices. Drawn anew each time, so one that was voted down can
        // come back later.
        bool OffersDuel() => !EventsOver && SiegeEventTuning.CanOffer(DuelsHeld, Wave) && random.NextDouble() < duelChance;

        // No event is held any more: past wave 15 there are only waves, once the last gate is down only the final bosses are left,
        // and after the victory it is waves again, however early that was. Whoever goes for the finale early misses what was to come.
        public bool EventsOver => Victory || FinaleFrom > 0 || Wave > SiegeTuning.WaveCount;

        SiegeEventKind DueEvent() => EventsOver || NetPlayer.All.Count == 0 ? SiegeEventKind.None : SiegeEventTuning.After(Wave - 1);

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
            if (SiegeEventTuning.IsVersus(kind)) DrawDuellists();
            else
            {
                int place = 0;
                foreach (NetPlayer p in NetPlayer.All)
                    if (p != null)
                        entrants[p.OwnerClientId] = new SiegeEntrant { Arena = duel ? SiegeArenas.FirstDuel + place++ : SiegeArenas.Common, Prize = -1 };
            }
            EventLeft = EventTotal = 0;
            float call = duel && SiegeEventTuning.Prizes(kind).Count > 0 ? SiegeEventTuning.PrizeSeconds : SiegeEventTuning.CallSeconds;
            EnterStage(SiegeStage.Event, call);
            EnterPhase(SiegeEventPhase.Call, call);
            SendState();
        }

        // Two at random, whoever fought the last time. Everybody else watches.
        void DrawDuellists()
        {
            var party = new List<ulong>();
            foreach (NetPlayer p in NetPlayer.All) if (p != null) party.Add(p.OwnerClientId);
            for (int drawn = 0; party.Count > 0; drawn++)
            {
                int i = random.Next(party.Count);
                entrants[party[i]] = new SiegeEntrant { Arena = SiegeArenas.FirstDuel, State = drawn < 2 ? SiegeEventState.In : SiegeEventState.Watching, Prize = -1 };
                party.RemoveAt(i);
            }
        }

        void TickEvent()
        {
            bool time = Time.time >= StageEnds;
            switch (EventPhase)
            {
                case SiegeEventPhase.Call:
                    // One of the two has left before it began: whoever is still there makes up the duel.
                    if (Versus && MissingDuellist())
                    {
                        HoldEvent(SiegeEventTuning.DuelKind(DuelsHeld, NetPlayer.All.Count));
                        break;
                    }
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

        bool MissingDuellist()
        {
            Duellists(out _, out NetPlayer second);
            return second == null;
        }

        bool EveryoneChose()
        {
            if (!SiegeEventTuning.IsDuel(Event) || SiegeEventTuning.Prizes(Event).Count == 0) return false;
            foreach (SiegeEntrant e in entrants.Values) if (e.State == SiegeEventState.In && e.Prize < 0) return false;
            return true;
        }

        void EnterArenas()
        {
            int prizes = SiegeEventTuning.IsDuel(Event) ? SiegeEventTuning.Prizes(Event).Count : 0;
            if (prizes > 0)
                foreach (ulong client in new List<ulong>(entrants.Keys))
                    if (entrants[client].State == SiegeEventState.In && entrants[client].Prize < 0) SetEntrant(client, prize: random.Next(prizes));

            EnterPhase(SiegeEventPhase.Ready, SiegeEventTuning.ReadySeconds);
            SendState(); // before the opponents: whose image a mirror is follows from the entrants
            int index = 0, together = entrants.Count;
            Duellists(out _, out NetPlayer second);
            foreach (NetPlayer p in NetPlayer.All)
            {
                if (p == null || !entrants.TryGetValue(p.OwnerClientId, out SiegeEntrant e)) continue;
                bool common = e.Arena == SiegeArenas.Common;
                Restore(p, true);
                if (e.State == SiegeEventState.Watching) continue;
                if (SiegeEventTuning.IsVersus(Event))
                {
                    p.GetComponent<PlayerMovement>().ServerPlace(p == second ? SiegeArenas.Across(e.Arena) : SiegeArenas.Start(e.Arena, 0, 1));
                    continue;
                }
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
            if (SiegeEventTuning.IsVersus(Event))
            {
                Duellists(out _, out NetPlayer second);
                if (second != null) second.ServerSetTeam(SiegeTuning.EnemyTeam);
            }
            SendState();
        }

        // Everybody defends the same shrine again.
        static void Reunite()
        {
            foreach (NetPlayer p in NetPlayer.All) if (p != null) p.ServerSetTeam(SiegeTuning.PlayerTeam);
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
            if (SiegeEventTuning.IsVersus(Event)) EndVersus();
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

        // Out of time, whoever has kept more of their health wins. The same share, which is what two who never fought have, wins
        // nobody anything.
        void EndVersus()
        {
            Reunite();
            Duellists(out NetPlayer first, out NetPlayer second);
            if (first != null && second != null && EntrantOf(first.OwnerClientId).State == SiegeEventState.In && EntrantOf(second.OwnerClientId).State == SiegeEventState.In)
            {
                float ahead = first.Health.Normalized - second.Health.Normalized;
                if (Mathf.Abs(ahead) > 0.001f) WinDuel(ahead > 0f ? first : second);
            }
            foreach (NetPlayer p in NetPlayer.All)
                if (p != null && EntrantOf(p.OwnerClientId).State != SiegeEventState.Won) PayEvent(p, SiegeEventTuning.VersusPay);
        }

        // The artefact they fought for is theirs.
        void WinDuel(NetPlayer winner)
        {
            SetEntrant(winner.OwnerClientId, state: SiegeEventState.Won);
            IReadOnlyList<int> prizes = SiegeEventTuning.Prizes(Event);
            int prize = EntrantOf(winner.OwnerClientId).Prize;
            if (prize >= 0 && prize < prizes.Count && winner.TryGetComponent(out SiegeHero hero)) SiegeArtefacts.Give(hero, prizes[prize]);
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
                RemoveEnemy(e, false);
            }
        }

        void LeaveEvent()
        {
            DismissEnemies();
            Reunite();
            bool duel = SiegeEventTuning.IsDuel(Event);
            if (duel) DuelsHeld++;
            foreach (NetPlayer p in NetPlayer.All) if (p != null) Restore(p, false);
            Event = SiegeEventKind.None;
            entrants.Clear();
            if (duel) StartBreak(); // it was the choice of this wave's vote
            else ToNextWave();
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
            RemoveEnemy(enemy, true);
            if (!EventFighting) return;
            if (kind == SiegeEnemyKind.Straggler)
            {
                foreach (NetPlayer p in NetPlayer.All) if (p != null) PayEvent(p, SiegeEventTuning.FarmingPay / EventTotal);
                EventLeft = Mathf.Max(0, EventLeft - 1);
                return;
            }
            NetPlayer winner = DuellistIn(arena);
            if (!SiegeEventEnemies.IsDuelist(kind) || winner == null || EntrantOf(winner.OwnerClientId).State != SiegeEventState.In) return;
            WinDuel(winner);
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
                if (SiegeEventTuning.IsVersus(Event)) WonByDefault();
                else if (SiegeEventTuning.IsDuel(Event)) ClearDuel(e.Arena);
            }
            SendState();
            return true;
        }

        // One of two opponents fell or left, so the duel is the other's.
        void WonByDefault()
        {
            foreach (NetPlayer p in NetPlayer.All)
                if (p != null && EntrantOf(p.OwnerClientId).State == SiegeEventState.In)
                {
                    WinDuel(p);
                    return;
                }
        }

        // The opponent of somebody who fell or left has nobody to fight.
        void ClearDuel(int arena)
        {
            foreach (SiegeEnemy enemy in SiegeEnemy.All.ToArray())
                if (enemy != null && SiegeEventEnemies.IsDuelist(enemy.Kind) && SiegeArenas.At(enemy.transform.position) == arena)
                {
                    enemy.CallOff();
                    NetGame.Instance.SiegeSendDeath(enemy.Id, Nobody);
                    RemoveEnemy(enemy, false);
                }
        }

        void EventPlayerLeft(ulong client)
        {
            if (!entrants.TryGetValue(client, out SiegeEntrant e)) return;
            entrants.Remove(client);
            if (Stage != SiegeStage.Event || !SiegeEventTuning.IsDuel(Event)) return;
            if (!SiegeEventTuning.IsVersus(Event)) ClearDuel(e.Arena);
            else if (e.State == SiegeEventState.In && EventPhase != SiegeEventPhase.Call) WonByDefault();
        }

        // Nobody can be hurt in an event but by what they are fighting in it.
        bool Sheltered(NetPlayer p) => Stage == SiegeStage.Event && (EventPhase != SiegeEventPhase.Fight || EntrantOf(p.OwnerClientId).State != SiegeEventState.In);

        // How much of a hit on a player goes through. In a duel between two of them each hits as hard as they do anything else,
        // or whoever has put their gold into health and armour would win it.
        float PlayerTakes(NetPlayer player, SiegeHero hero, GameObject source)
        {
            if (Sheltered(player)) return 0f;
            float scale = hero.TakenScale(source);
            if (!Versus || source == null || source == player.gameObject || !source.TryGetComponent(out NetPlayer _)) return scale;
            return scale * SiegeHero.DealtScale(source, player.Health) * SiegeBoons.DealtScale(source, player.Health, null)
                   * SiegeHero.CriticalScale(source, player.Health, player.transform.position + Vector3.up, 0.5f);
        }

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
            if (EntrantOf(client).State != SiegeEventState.In) return;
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
            if (p.TryGetComponent(out Abilities.Varkesh.RavenousScales nails)) nails.Clear();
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
            if (me.TryGetComponent(out Abilities.Sahar.Driftwind dust)) dust.EndHere();
            Timeslipped.Clear(me.gameObject);
            // The other machines hear of this one, so no copy goes on holding up a shield. What a wind-up had cost comes back
            // with it, before the energy is counted.
            Abilities.Ability.InterruptAll(me.gameObject);
            if (entering) energyKept = energy.Current;
            float has = Mathf.Max(energyKept, energy.Current);
            me.ResetForRematch();
            foreach (Abilities.Ability a in me.GetComponents<Abilities.Ability>()) a.RefillCharges();
            energy.PutBack(has);
        }

        // --- State for the other machines ---------------------------------------------------------------------------------------

        void WriteEvents(ref Unity.Netcode.FastBufferWriter w)
        {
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
            r.ReadValueSafe(out byte held);
            r.ReadValueSafe(out byte kind);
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
