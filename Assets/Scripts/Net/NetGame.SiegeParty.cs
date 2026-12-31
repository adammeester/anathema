using System;
using System.Text;
using Anathema.Siege;
using Unity.Netcode;
using UnityEngine;

namespace Anathema.Net
{
    // How many players a Siege run is for. The run starts once exactly that many are in the lobby and all are ready, so a
    // party never sets out before a friend who is still on the way. The leader chooses it; the server keeps it, never lets it
    // drop below the players present, and turns away whoever would be one too many.
    public partial class NetGame
    {
        int partySize = 1; // decided by the server, sent with the lobby; means nothing in the arena modes

        // `wanted`, as far as a run allows and the players already here leave room for.
        void FitPartySize(int wanted) => partySize = Mathf.Clamp(Mathf.Max(wanted, UsedSeats()), 1, SiegeTuning.MaxPlayers);

        void SetPartySize(int size)
        {
            if (manager.IsServer) ServerSetPartySize(size);
            else if (IAmLeader) SendToServer("party", size);
        }

        void OnPartyMessage(ulong sender, FastBufferReader reader)
        {
            if (!manager.IsServer) return;
            reader.ReadValueSafe(out int size);
            if (SenderIsLeader(sender)) ServerSetPartySize(size);
        }

        void ServerSetPartySize(int size)
        {
            if (!manager.IsServer || phase != Phase.Lobby || !SiegeMode || solo) return;
            int before = partySize;
            FitPartySize(size);
            if (partySize == before) return;
            // As with the other rules: nobody starts a run they didn't agree to.
            for (int i = 0; i < seats.Length; i++) seats[i].ready = false;
            myReady = false;
            BroadcastLobby();
        }

        string PartyFullReason => partySize < SiegeTuning.MaxPlayers
            ? $"This Siege lobby is full: it is set to {Plural(partySize, "player")}. Its leader can raise the number."
            : $"This Siege lobby is full: a run takes up to {SiegeTuning.MaxPlayers} players.";

        // --- What a connecting player tells the server --------------------------------------------------------------------
        // [intent byte][UTF-8 display name], and from a host [0][mode][party size][lanes][duels] after it. No name contains a
        // 0, and a server that doesn't know the rest drops it as characters no name may have. None of it can be trusted: whatever
        // is missing or makes no sense becomes a free-for-all lobby, on the default game settings.

        static byte[] ConnectionPayload(bool host, string name, GameMode mode, int size, int lanes, bool duels)
        {
            int bytes = Encoding.UTF8.GetByteCount(name);
            var payload = new byte[1 + bytes + (host ? 5 : 0)];
            payload[0] = host ? IntentHost : IntentJoin;
            Encoding.UTF8.GetBytes(name, 0, name.Length, payload, 1);
            if (host)
            {
                payload[bytes + 2] = (byte)mode;
                payload[bytes + 3] = (byte)size;
                payload[bytes + 4] = (byte)lanes;
                payload[bytes + 5] = (byte)(duels ? 1 : 0);
            }
            return payload;
        }

        static int NameEnd(byte[] payload)
        {
            int end = Array.IndexOf(payload, (byte)0, 1);
            return end < 0 ? payload.Length : end;
        }

        // Server: a host has just been let into the empty lobby. Its rules hold from here on, before the host even has a seat,
        // so nobody can join or start under what the last lobby was set to.
        void OpenLobbyAsAsked(byte[] payload)
        {
            int rules = NameEnd(payload) + 1;
            mode = rules < payload.Length && payload[rules] <= (byte)GameMode.Siege ? (GameMode)payload[rules] : GameMode.FreeForAll;
            FitPartySize(rules + 1 < payload.Length ? payload[rules + 1] : 1);
            OpenSiegeRulesAsAsked(payload, rules + 2);
        }
    }
}
