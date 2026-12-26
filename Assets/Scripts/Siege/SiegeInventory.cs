using System.Collections.Generic;

namespace Anathema.Siege
{
    // What one hero is wearing. There is no bag: a bought item goes straight on, and replaces (and part refunds) what was
    // there.
    public sealed class SiegeInventory
    {
        // One entry per place on the hero. Two rings and two trinkets fit.
        public static readonly SiegeItemSlot[] Places =
        {
            SiegeItemSlot.Weapon, SiegeItemSlot.Helmet, SiegeItemSlot.Armour, SiegeItemSlot.Gloves, SiegeItemSlot.Necklace,
            SiegeItemSlot.Ring, SiegeItemSlot.Ring, SiegeItemSlot.Trinket, SiegeItemSlot.Trinket,
        };

        readonly int[] worn = new int[Places.Length];

        public SiegeInventory()
        {
            for (int i = 0; i < worn.Length; i++) worn[i] = SiegeItemCatalog.None;
        }

        public SiegeItem At(int place) => SiegeItemCatalog.Get(worn[place]);

        public SiegeStats Total
        {
            get
            {
                var total = new SiegeStats();
                for (int i = 0; i < worn.Length; i++)
                    if (At(i) != null) total += At(i).Stats;
                return total;
            }
        }

        public int[] ToArray() => (int[])worn.Clone();

        public void Set(int[] items)
        {
            for (int i = 0; i < worn.Length; i++) worn[i] = items != null && i < items.Length ? items[i] : SiegeItemCatalog.None;
        }
    }
}
