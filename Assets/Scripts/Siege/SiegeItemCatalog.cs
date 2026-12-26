using System.Collections.Generic;
using UnityEngine;

namespace Anathema.Siege
{
    public enum SiegeItemSlot : byte { Weapon, Helmet, Armour, Gloves, Necklace, Ring, Trinket }

    // One thing the shop sells.
    public sealed class SiegeItem
    {
        public int Id;            // its place in SiegeItemCatalog.All; travels between machines
        public string Name;
        public SiegeItemSlot Slot;
        public int Tier;          // 1 to 3
        public int Price;
        public SiegeStats Stats;
        public string Description; // written from the numbers
    }

    // Everything the shop sells. Ids are the index: add new items at the end and never renumber them.
    public static class SiegeItemCatalog
    {
        public const int None = -1;

        public static readonly IReadOnlyList<SiegeItem> All = new List<SiegeItem>();

        public static SiegeItem Get(int id) => id >= 0 && id < All.Count ? All[id] : null;
    }
}
