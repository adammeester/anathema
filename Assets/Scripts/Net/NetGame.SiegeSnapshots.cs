using System.Collections.Generic;
using Anathema.Siege;
using Unity.Collections;
using Unity.Netcode;

namespace Anathema.Net
{
    // Siege's enemies on the way to the other machines. They have no NetworkObject of their own: SiegeSnapshot packs them.
    public partial class NetGame
    {
        readonly List<SiegeSnapshot.Entry> siegeEntries = new List<SiegeSnapshot.Entry>();

        public void SiegeSendSnapshot()
        {
            if (!SiegeListeners) return;
            siegeEntries.Clear();
            foreach (SiegeEnemy e in SiegeEnemy.All)
                if (e != null)
                    siegeEntries.Add(new SiegeSnapshot.Entry
                    {
                        Id = e.Id,
                        Position = e.transform.position,
                        Yaw = e.transform.eulerAngles.y,
                        Health = e.Health.Normalized,
                        Flags = e.ReadFlags(),
                    });

            for (int next = 0; next < siegeEntries.Count;)
            {
                using var w = new FastBufferWriter(SiegeSnapshot.MaxBytes, Allocator.Temp);
                next = SiegeSnapshot.Write(w, siegeEntries, next);
                manager.CustomMessagingManager.SendNamedMessageToAll("siegeSnap", w, NetworkDelivery.UnreliableSequenced);
            }
        }

        void OnSiegeSnapshot(ulong sender, FastBufferReader r)
        {
            if (manager.IsServer || SiegeGame.Current == null) return;
            siegeEntries.Clear();
            SiegeSnapshot.Read(r, siegeEntries);
            foreach (SiegeSnapshot.Entry entry in siegeEntries)
            {
                SiegeEnemy e = SiegeEnemy.Find(entry.Id);
                if (e != null) e.ReceiveSnapshot(entry.Position, entry.Yaw, entry.Health * e.Health.Max, entry.Flags);
            }
        }
    }
}
