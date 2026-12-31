using Anathema.Siege;
using Unity.Netcode;

namespace Anathema.Net
{
    // The game settings of a Siege run in the lobby: how many lanes the map has and whether duels are held. SiegeRules is the
    // only place they are kept, on every machine: the server decides, everyone else is told with the lobby. It is static and
    // outlives a session, so every way into a lobby sets it anew, and nothing touches it while a run is on.
    public partial class NetGame
    {
        // One message for each, not one with both: a second click made before the first has come back from the server would
        // otherwise carry the old value of the other setting and undo it.
        void RegisterSiegeRulesHandlers(CustomMessagingManager msg)
        {
            msg.RegisterNamedMessageHandler("siegeLanes", OnSiegeLanesMessage);
            msg.RegisterNamedMessageHandler("siegeDuels", OnSiegeDuelsMessage);
        }

        // From the panel. What is chosen here is this player's own choice, so it is also what their next lobby opens with; what
        // someone else's lobby is set to never gets this far.
        void SetSiegeLanes(int lanes)
        {
            if (!IAmLeader) return;
            SiegeProfile.Lanes = lanes;
            if (manager.IsServer) ServerSetSiegeRules(lanes, SiegeRules.Duels);
            else SendToServer("siegeLanes", lanes);
        }

        void SetSiegeDuels(bool duels)
        {
            if (!IAmLeader) return;
            SiegeProfile.Duels = duels;
            if (manager.IsServer) ServerSetSiegeRules(SiegeRules.Lanes, duels);
            else SendToServer("siegeDuels", duels ? 1 : 0);
        }

        void OnSiegeLanesMessage(ulong sender, FastBufferReader reader)
        {
            if (!manager.IsServer) return;
            reader.ReadValueSafe(out int lanes);
            if (SenderIsLeader(sender)) ServerSetSiegeRules(lanes, SiegeRules.Duels);
        }

        void OnSiegeDuelsMessage(ulong sender, FastBufferReader reader)
        {
            if (!manager.IsServer) return;
            reader.ReadValueSafe(out int duels);
            if (SenderIsLeader(sender)) ServerSetSiegeRules(SiegeRules.Lanes, duels != 0);
        }

        void ServerSetSiegeRules(int lanes, bool duels)
        {
            if (!manager.IsServer || phase != Phase.Lobby || !SiegeMode) return;
            int lanesBefore = SiegeRules.Lanes;
            bool duelsBefore = SiegeRules.Duels;
            SiegeRules.Set(lanes, duels);
            if (SiegeRules.Lanes == lanesBefore && SiegeRules.Duels == duelsBefore) return;
            ServerUnreadyAll(); // as with every other rule: nobody starts a run they didn't agree to
            BroadcastLobby();
        }

        // This player's own choice: a solo run opens with it, and a host sees it until the server's first word arrives.
        static void UseMySiegeRules() => SiegeRules.Set(SiegeProfile.Lanes, SiegeProfile.Duels);

        // Server: what the host asked for, from `at` on in the connection payload: [lanes][duels: 0 or 1]. An older game sends
        // neither. Always sets both, so nothing of the last lobby is left.
        static void OpenSiegeRulesAsAsked(byte[] payload, int at)
        {
            int lanes = at < payload.Length ? payload[at] : 0, duels = at + 1 < payload.Length ? payload[at + 1] : -1;
            SiegeRules.Set(lanes >= SiegeRules.MinLanes && lanes <= SiegeMap.MaxLanes ? lanes : SiegeRules.DefaultLanes,
                duels == 0 ? false : duels == 1 || SiegeRules.DefaultDuels);
        }
    }
}
