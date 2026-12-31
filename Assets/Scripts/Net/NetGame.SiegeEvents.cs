using Anathema.Siege;
using Unity.Netcode;

namespace Anathema.Net
{
    // The messages of Siege's special events (SiegeGame.Events). Everything about them but these two things is part of the
    // run's state. Numbered away from the others, so that either list can grow.
    public partial class NetGame
    {
        const byte OpRefit = 40, AskPrize = 40;

        // Server -> the owner of a character that is taken to an event's arena, or back from it.
        public void SiegeSendRefit(ulong client, bool entering)
        {
            if (!manager.ConnectedClients.ContainsKey(client)) return; // just gone
            using FastBufferWriter w = SiegeWriter(OpRefit);
            w.WriteValueSafe(entering);
            manager.CustomMessagingManager.SendNamedMessage("siege", client, w);
        }

        // The prize a player fights for: an index into SiegeEventTuning.Prizes.
        public void SiegeSendPrize(int index)
        {
            if (manager.IsServer) SiegeGame.Current.ServerPrize(manager.LocalClientId, index);
            else SiegeAskInt(AskPrize, index);
        }
    }
}
