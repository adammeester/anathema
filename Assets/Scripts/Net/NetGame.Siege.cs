using System.Collections.Generic;
using Anathema.Combat;
using Anathema.Siege;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.SinglePlayer;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Anathema.Net
{
    // Siege's side of the session: starting it alone or from the lobby, and carrying SiegeGame's messages.
    //
    // Alone, this machine hosts a session nobody can join (Netcode's single-player transport opens no port), so a solo run
    // goes through the same champion select, upgrades and run code as a co-op one on the dedicated server.
    public partial class NetGame
    {
        bool solo;

        public static bool Solo => Instance != null && Instance.solo;
        public ulong LocalClientId => manager != null ? manager.LocalClientId : 0UL;
        bool SiegeMode => mode == GameMode.Siege;
        // Talents belong to the arena: a Siege run is played with the base kit and has its own upgrades.
        public static bool TalentsInPlay => Instance == null || !Instance.SiegeMode;

        void StartSolo()
        {
            if (manager.IsListening) return;
            notice = "";
            playerName = SanitizeName(playerName);

            var local = GetComponent<SinglePlayerTransport>();
            if (local == null) local = gameObject.AddComponent<SinglePlayerTransport>();
            manager.NetworkConfig.NetworkTransport = local;
            manager.NetworkConfig.ConnectionApproval = false;
            manager.OnClientConnectedCallback += OnClientConnected;
            manager.OnClientDisconnectCallback += OnClientDisconnected;
            if (!manager.StartHost())
            {
                manager.OnClientConnectedCallback -= OnClientConnected;
                manager.OnClientDisconnectCallback -= OnClientDisconnected;
                manager.NetworkConfig.NetworkTransport = transport;
                manager.NetworkConfig.ConnectionApproval = true;
                notice = "Could not start a solo run.";
                return;
            }

            manager.SceneManager.OnLoadEventCompleted += OnLoadEventCompleted;
            RegisterHandlers();
            for (int i = 0; i < seats.Length; i++) seats[i] = default;
            seats[0] = new Seat { used = true, clientId = manager.LocalClientId, character = myCharacter,
                // Nobody else sees it, but a nameless seat is never allowed to ready up (see ApplyReady).
                name = string.IsNullOrEmpty(playerName) ? "Player" : playerName };
            solo = true;
            myReady = false;
            mode = GameMode.Siege;
            partySize = 1;
            phase = Phase.Lobby;
        }

        // Everyone starts in a ring round the shrine, facing out.
        Vector3 SiegeSpawnPosition(int seat, out Quaternion rotation)
        {
            int index = 0, count = 0;
            for (int i = 0; i < seats.Length; i++)
            {
                if (!seats[i].used) continue;
                if (i < seat) index++;
                count++;
            }
            float angle = (-90f + 360f * index / Mathf.Max(1, count)) * Mathf.Deg2Rad;
            var outward = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            rotation = Quaternion.LookRotation(outward);
            return SiegeMap.Shrine + outward * SiegeMap.SpawnRing + Vector3.up * 0.1f;
        }

        // Server: the run is over; the result screen is SiegeGame's to draw.
        public void SiegeOver(bool won)
        {
            using var writer = new FastBufferWriter(16, Allocator.Temp);
            int winner = won ? SiegeTuning.PlayerTeam : SiegeTuning.EnemyTeam;
            writer.WriteValueSafe(winner);
            writer.WriteValueSafe(-1);
            manager.CustomMessagingManager.SendNamedMessageToAll("over", writer);
            EnterMatchOver(winner, -1);
        }

        // --- Messages -------------------------------------------------------------------------------------------------------
        // "siege": server -> clients, "siegeAsk": client -> server; both start with one of these. Enemy snapshots go
        // unreliably on "siegeSnap", since the next one replaces a lost one.

        const byte OpState = 0, OpSpawn = 1, OpDeath = 2, OpHazard = 3, OpHazardCancel = 4, OpShot = 5, OpFx = 6, OpAnnounce = 7, OpOffer = 8, OpTake = 9, OpReturn = 10, OpHero = 11,
                   OpPassives = 12, OpEndless = 13;
        const byte AskHit = 0, AskStatus = 1, AskPick = 2, AskVote = 3, AskUnlocks = 4, AskBuy = 5, AskSell = 6, AskReady = 7, AskLearn = 8,
                   AskPassives = 9, AskEndless = 10;

        void RegisterSiegeHandlers(CustomMessagingManager msg)
        {
            msg.RegisterNamedMessageHandler("party", OnPartyMessage);
            msg.RegisterNamedMessageHandler("siege", OnSiegeMessage);
            msg.RegisterNamedMessageHandler("siegeAsk", OnSiegeAsk);
            msg.RegisterNamedMessageHandler("siegeSnap", OnSiegeSnapshot);
        }

        bool SiegeListeners => manager != null && manager.IsServer && manager.ConnectedClientsIds.Count > (manager.IsHost ? 1 : 0);

        static FastBufferWriter SiegeWriter(byte op, int size = 256)
        {
            var writer = new FastBufferWriter(size, Allocator.Temp, 4096);
            writer.WriteValueSafe(op);
            return writer;
        }

        void SiegeToAll(FastBufferWriter writer) => manager.CustomMessagingManager.SendNamedMessageToAll("siege", writer);
        void SiegeAsk(FastBufferWriter writer) => manager.CustomMessagingManager.SendNamedMessage("siegeAsk", NetworkManager.ServerClientId, writer);

        public void SiegeSendState()
        {
            if (!SiegeListeners || SiegeGame.Current == null) return;
            FastBufferWriter w = SiegeWriter(OpState);
            SiegeGame.Current.WriteState(ref w);
            SiegeToAll(w);
            w.Dispose();
        }

        public void SiegeSendSpawn(int id, SiegeEnemyKind kind, bool elite, Vector3 at, float health)
        {
            if (!SiegeListeners) return;
            using FastBufferWriter w = SiegeWriter(OpSpawn);
            w.WriteValueSafe(id);
            w.WriteValueSafe((byte)kind);
            w.WriteValueSafe(elite);
            w.WriteValueSafe(at);
            w.WriteValueSafe(health);
            SiegeToAll(w);
        }

        // With the client whose kill it was: that player's upgrades may answer it on their own machine.
        public void SiegeSendDeath(int id, ulong killer)
        {
            if (!SiegeListeners) return;
            using FastBufferWriter w = SiegeWriter(OpDeath);
            w.WriteValueSafe(id);
            w.WriteValueSafe(killer);
            SiegeToAll(w);
        }

        public void SiegeSendHazardCancel(int id)
        {
            if (!SiegeListeners) return;
            using FastBufferWriter w = SiegeWriter(OpHazardCancel);
            w.WriteValueSafe(id);
            SiegeToAll(w);
        }

        public void SiegeSendHazard(int id, int owner, HazardSpec s)
        {
            if (!SiegeListeners) return;
            using FastBufferWriter w = SiegeWriter(OpHazard);
            w.WriteValueSafe(id);
            w.WriteValueSafe(owner);
            w.WriteValueSafe((byte)s.Shape);
            w.WriteValueSafe(s.Origin);
            w.WriteValueSafe(s.Direction);
            w.WriteValueSafe(s.Length);
            w.WriteValueSafe(s.Width);
            w.WriteValueSafe(s.Windup);
            w.WriteValueSafe(s.Tint);
            SiegeToAll(w);
        }

        public void SiegeSendShot(int shooter, Vector3 direction, float damage, float speed, float range, float radius)
        {
            if (!SiegeListeners) return;
            using FastBufferWriter w = SiegeWriter(OpShot);
            w.WriteValueSafe(shooter);
            w.WriteValueSafe(direction);
            w.WriteValueSafe(damage);
            w.WriteValueSafe(speed);
            w.WriteValueSafe(range);
            w.WriteValueSafe(radius);
            SiegeToAll(w);
        }

        public void SiegeSendFx(SiegeFxKind kind, Color color, Vector3 position, float size, float seconds, Vector3 to)
        {
            if (!SiegeListeners) return;
            using FastBufferWriter w = SiegeWriter(OpFx);
            w.WriteValueSafe((byte)kind);
            w.WriteValueSafe(color);
            w.WriteValueSafe(position);
            w.WriteValueSafe(size);
            w.WriteValueSafe(seconds);
            w.WriteValueSafe(to);
            SiegeToAll(w);
        }

        public void SiegeSendAnnounce(string title, string line)
        {
            if (!SiegeListeners) return;
            using FastBufferWriter w = SiegeWriter(OpAnnounce, 512);
            w.WriteValueSafe(title);
            w.WriteValueSafe(line);
            SiegeToAll(w);
        }

        public void SiegeSendOffer(ulong client, int[] cards, int left)
        {
            if (client == manager.LocalClientId && !dedicated)
            {
                SiegeGame.Current.ReceiveOffer(cards, left);
                return;
            }
            using FastBufferWriter w = SiegeWriter(OpOffer);
            w.WriteValueSafe(left);
            w.WriteValueSafe(cards);
            manager.CustomMessagingManager.SendNamedMessage("siege", client, w);
        }

        public void SiegeSendTake(ulong client, int boon)
        {
            if (!SiegeListeners) return;
            using FastBufferWriter w = SiegeWriter(OpTake);
            w.WriteValueSafe(client);
            w.WriteValueSafe(boon);
            SiegeToAll(w);
        }

        // A player's experience, gold, equipment, ability and attribute ranks: to everyone, since every copy works out its own
        // bonuses from them.
        public void SiegeSendHero(ulong client, int xp, int gold, int[] items, int ranks, int attributes)
        {
            if (!SiegeListeners) return;
            using FastBufferWriter w = SiegeWriter(OpHero);
            w.WriteValueSafe(client);
            w.WriteValueSafe(xp);
            w.WriteValueSafe(gold);
            w.WriteValueSafe(items);
            w.WriteValueSafe(ranks);
            w.WriteValueSafe(attributes);
            SiegeToAll(w);
        }

        // The passives a player started the run with, packed into one number: to everyone.
        public void SiegeSendPassives(ulong client, int packed)
        {
            if (!SiegeListeners) return;
            using FastBufferWriter w = SiegePassiveWriter(client, -1, packed);
            SiegeToAll(w);
        }

        // Something one of them pays out on its owner's machine.
        public void SiegeSendPassiveCue(ulong client, int passive, int value)
        {
            using FastBufferWriter w = SiegePassiveWriter(client, passive, value);
            manager.CustomMessagingManager.SendNamedMessage("siege", client, w);
        }

        static FastBufferWriter SiegePassiveWriter(ulong client, int passive, int value)
        {
            FastBufferWriter w = SiegeWriter(OpPassives);
            w.WriteValueSafe(client);
            w.WriteValueSafe(passive);
            w.WriteValueSafe(value);
            return w;
        }

        public void SiegeSendReturn(ulong client)
        {
            using FastBufferWriter w = SiegeWriter(OpReturn);
            manager.CustomMessagingManager.SendNamedMessage("siege", client, w);
        }

        void OnSiegeMessage(ulong sender, FastBufferReader r)
        {
            SiegeGame game = SiegeGame.Current;
            if (manager.IsServer || game == null) return;
            r.ReadValueSafe(out byte op);
            int id;
            switch (op)
            {
                case OpState: game.ReceiveState(r); break;
                case OpSpawn:
                {
                    r.ReadValueSafe(out id);
                    r.ReadValueSafe(out byte kind);
                    r.ReadValueSafe(out bool elite);
                    r.ReadValueSafe(out Vector3 at);
                    r.ReadValueSafe(out float health);
                    SiegeEnemy.Create(id, (SiegeEnemyKind)kind, elite, at, health, false);
                    break;
                }
                case OpDeath:
                    r.ReadValueSafe(out id);
                    r.ReadValueSafe(out ulong killer);
                    game.ReceiveDeath(id, killer);
                    break;
                case OpHazardCancel:
                    r.ReadValueSafe(out id);
                    SiegeHazard.Cancel(id);
                    break;
                case OpHazard:
                {
                    r.ReadValueSafe(out id);
                    r.ReadValueSafe(out int ownerId);
                    var s = new HazardSpec();
                    r.ReadValueSafe(out byte shape);
                    s.Shape = (HazardShape)shape;
                    r.ReadValueSafe(out s.Origin);
                    r.ReadValueSafe(out s.Direction);
                    r.ReadValueSafe(out s.Length);
                    r.ReadValueSafe(out s.Width);
                    r.ReadValueSafe(out s.Windup);
                    r.ReadValueSafe(out s.Tint);
                    SiegeEnemy owner = SiegeEnemy.Find(ownerId);
                    SiegeHazard.Show(id, owner, s, null);
                    if (owner != null) owner.ShowWindup(id, s.Windup);
                    break;
                }
                case OpShot:
                {
                    r.ReadValueSafe(out id);
                    r.ReadValueSafe(out Vector3 direction);
                    r.ReadValueSafe(out float damage);
                    r.ReadValueSafe(out float speed);
                    r.ReadValueSafe(out float range);
                    r.ReadValueSafe(out float radius);
                    SiegeEnemy shooter = SiegeEnemy.Find(id);
                    if (shooter != null) SiegeGame.LaunchShot(shooter, direction, damage, speed, range, radius);
                    break;
                }
                case OpFx:
                {
                    r.ReadValueSafe(out byte kind);
                    r.ReadValueSafe(out Color color);
                    r.ReadValueSafe(out Vector3 position);
                    r.ReadValueSafe(out float size);
                    r.ReadValueSafe(out float seconds);
                    r.ReadValueSafe(out Vector3 to);
                    SiegeFx.Play((SiegeFxKind)kind, color, position, size, seconds, to);
                    break;
                }
                case OpAnnounce:
                    r.ReadValueSafe(out string title);
                    r.ReadValueSafe(out string line);
                    game.ReceiveAnnounce(title, line);
                    break;
                case OpOffer:
                    r.ReadValueSafe(out int left);
                    r.ReadValueSafe(out int[] cards);
                    game.ReceiveOffer(cards, left);
                    break;
                case OpTake:
                    r.ReadValueSafe(out ulong client);
                    r.ReadValueSafe(out int boon);
                    game.TakeBoon(client, boon);
                    break;
                case OpHero:
                    r.ReadValueSafe(out ulong heroClient);
                    r.ReadValueSafe(out int xp);
                    r.ReadValueSafe(out int gold);
                    r.ReadValueSafe(out int[] items);
                    r.ReadValueSafe(out int ranks);
                    r.ReadValueSafe(out int attributes);
                    game.ReceiveHero(heroClient, xp, gold, items, ranks, attributes);
                    break;
                case OpPassives:
                    r.ReadValueSafe(out ulong passiveClient);
                    r.ReadValueSafe(out int passive);
                    r.ReadValueSafe(out int passiveValue);
                    SiegePassives.Receive(passiveClient, passive, passiveValue);
                    break;
                case OpReturn:
                    if (NetPlayer.Local != null) NetPlayer.Local.ResetForRematch();
                    break;
            }
        }

        public void SiegeSendSnapshot()
        {
            if (!SiegeListeners) return;
            for (int from = 0; from < SiegeEnemy.All.Count; from += SnapshotEnemies)
            {
                using FastBufferWriter w = SiegeSnapshot(from);
                manager.CustomMessagingManager.SendNamedMessageToAll("siegeSnap", w, NetworkDelivery.UnreliableSequenced);
            }
        }

        // An unreliable message has to fit one network packet (about 1,300 bytes) and an enemy takes 15, so a large crowd goes
        // out as several. Each stands alone: losing one leaves only its own enemies to the next update.
        public const int SnapshotEnemies = 64;

        // The enemies from this place in the list on, as many as go into one message.
        static FastBufferWriter SiegeSnapshot(int from)
        {
            int to = Mathf.Min(from + SnapshotEnemies, SiegeEnemy.All.Count);
            var w = new FastBufferWriter(8 + (to - from) * 16, Allocator.Temp);
            int count = 0;
            for (int i = from; i < to; i++) if (SiegeEnemy.All[i] != null) count++;
            w.WriteValueSafe((byte)count);
            for (int i = from; i < to; i++)
            {
                SiegeEnemy e = SiegeEnemy.All[i];
                if (e == null) continue;
                Vector3 p = e.transform.position;
                w.WriteValueSafe(e.Id);
                w.WriteValueSafe((short)Mathf.RoundToInt(p.x * 100f));
                w.WriteValueSafe((short)Mathf.RoundToInt(p.z * 100f));
                w.WriteValueSafe((byte)Mathf.RoundToInt(Mathf.Repeat(e.transform.eulerAngles.y, 360f) / 360f * 255f));
                w.WriteValueSafe(e.Health.Current);
                w.WriteValueSafe((ushort)e.ReadFlags());
            }
            return w;
        }

        void OnSiegeSnapshot(ulong sender, FastBufferReader r)
        {
            if (manager.IsServer || SiegeGame.Current == null) return;
            r.ReadValueSafe(out byte count);
            for (int i = 0; i < count; i++)
            {
                r.ReadValueSafe(out int id);
                r.ReadValueSafe(out short x);
                r.ReadValueSafe(out short z);
                r.ReadValueSafe(out byte yaw);
                r.ReadValueSafe(out float health);
                r.ReadValueSafe(out ushort flags);
                SiegeEnemy e = SiegeEnemy.Find(id);
                if (e != null) e.ReceiveSnapshot(new Vector3(x / 100f, 0f, z / 100f), yaw / 255f * 360f, health, flags);
            }
        }

        // --- Asking the server (on the server itself these are answered at once) ---------------------------------------------

        public void SiegeSendHit(int enemy, Hit hit)
        {
            using FastBufferWriter w = SiegeWriter(AskHit);
            w.WriteValueSafe(enemy);
            w.WriteNetworkSerializable(hit);
            SiegeAsk(w);
        }

        public void SiegeSendStatus(int enemy, NetPlayer.StatusKind kind, float a, float b, Vector3 direction)
        {
            using FastBufferWriter w = SiegeWriter(AskStatus);
            w.WriteValueSafe(enemy);
            w.WriteValueSafe((int)kind);
            w.WriteValueSafe(a);
            w.WriteValueSafe(b);
            w.WriteValueSafe(direction);
            SiegeAsk(w);
        }

        public void SiegeSendPick(int boon)
        {
            if (manager.IsServer) SiegeGame.Current.ServerPick(manager.LocalClientId, boon);
            else SiegeAskInt(AskPick, boon);
        }

        public void SiegeSendVote(int option)
        {
            if (manager.IsServer) SiegeGame.Current.ServerVote(manager.LocalClientId, option);
            else SiegeAskInt(AskVote, option);
        }

        // Whether to play on after the last wave: SiegeGame.GoOn or EndRun.
        public void SiegeSendGoOn(int choice)
        {
            if (manager.IsServer) SiegeGame.Current.ServerGoOn(manager.LocalClientId, choice);
            else SiegeAskInt(AskEndless, choice);
        }

        public void SiegeSendBuy(int item)
        {
            if (manager.IsServer) SiegeGame.Current.ServerBuy(manager.LocalClientId, item);
            else SiegeAskInt(AskBuy, item);
        }

        // `place`: an index into SiegeInventory.Places.
        public void SiegeSendSell(int place)
        {
            if (manager.IsServer) SiegeGame.Current.ServerSell(manager.LocalClientId, place);
            else SiegeAskInt(AskSell, place);
        }

        // An ability point to spend (SiegeRanks.Request). A host's own hero never asks: its copy is the one that decides.
        public void SiegeSendLearn(int request) => SiegeAskInt(AskLearn, request);

        // The keys mean something else for now (the menu, or a shop panel that sells by Q, E and numbers), so they don't
        // spend ability points either.
        public static bool SiegeKeysBusy => MenuOpen || SiegePanelOpen;

        public void SiegeSendReady(bool ready)
        {
            if (manager.IsServer) SiegeGame.Current.ServerReady(manager.LocalClientId, ready);
            else SiegeAskInt(AskReady, ready ? 1 : 0);
        }

        public void SiegeSendUnlocks(uint mask)
        {
            if (dedicated) return;
            if (manager.IsServer) SiegeGame.Current.ServerUnlocks(manager.LocalClientId, mask);
            else SiegeAskInt(AskUnlocks, unchecked((int)mask));
        }

        // What this player's champion starts the run with (SiegePassiveCatalog.Pack).
        public void SiegeAskPassives(int packed)
        {
            if (manager.IsServer) SiegePassives.ServerReceive(manager.LocalClientId, packed);
            else SiegeAskInt(AskPassives, packed);
        }

        void SiegeAskInt(byte op, int value)
        {
            using FastBufferWriter w = SiegeWriter(op);
            w.WriteValueSafe(value);
            SiegeAsk(w);
        }

        const float MaxSiegeHit = 500f, MaxSiegeStatus = 30f, MaxSiegeDot = 60f;

        void OnSiegeAsk(ulong sender, FastBufferReader r)
        {
            SiegeGame game = SiegeGame.Current;
            if (!manager.IsServer || game == null) return;
            r.ReadValueSafe(out byte op);
            if (op != AskHit && op != AskStatus)
            {
                r.ReadValueSafe(out int value);
                switch (op)
                {
                    case AskPick: game.ServerPick(sender, value); break;
                    case AskVote: game.ServerVote(sender, value); break;
                    case AskUnlocks: game.ServerUnlocks(sender, unchecked((uint)value)); break;
                    case AskBuy: game.ServerBuy(sender, value); break;
                    case AskSell: game.ServerSell(sender, value); break;
                    case AskReady: game.ServerReady(sender, value != 0); break;
                    case AskLearn: game.ServerLearn(sender, value); break;
                    case AskPassives: SiegePassives.ServerReceive(sender, value); break;
                    case AskEndless: game.ServerGoOn(sender, value); break;
                }
                return;
            }

            // An attack is always the sender's own living character's, and the numbers must be plausible.
            NetPlayer attacker = null;
            foreach (NetPlayer p in NetPlayer.All)
                if (p != null && p.OwnerClientId == sender && !p.Health.IsDead) attacker = p;
            r.ReadValueSafe(out int id);
            SiegeEnemy enemy = SiegeEnemy.Find(id);
            if (attacker == null || enemy == null || enemy.Health.IsDead || frozen) return;

            if (op == AskHit)
            {
                r.ReadNetworkSerializable(out Hit hit);
                // A bolt thrown back is as strong as the wave it came from.
                if (hit.Damage > 0f && hit.Damage <= MaxSiegeHit * SiegeTuning.EndlessGrowth(game.Wave)) enemy.Health.ApplyHitLocal(hit, attacker.gameObject);
                return;
            }
            r.ReadValueSafe(out int kind);
            r.ReadValueSafe(out float a);
            r.ReadValueSafe(out float b);
            r.ReadValueSafe(out Vector3 direction);
            bool plausible = Mathf.Abs(a) <= MaxSiegeDot && Mathf.Abs(b) <= MaxSiegeStatus;
            if (plausible) enemy.ApplyStatus((NetPlayer.StatusKind)kind, a, b, direction, attacker.gameObject);
        }
    }
}
