namespace Anathema.Siege
{
    // Why an item can't be bought, or that it can.
    public enum SiegeRefusal : byte { None, NotSold, Dead, TooFar, AlreadyWorn, BetterWorn, TooPoor }

    // What buying one item would do to one hero's equipment and purse.
    public readonly struct SiegeDeal
    {
        public readonly SiegeRefusal Refusal; // None: it can be worn. Says nothing about gold (see SiegeShop.Check)
        public readonly int Place;            // where it goes, an index into SiegeInventory.Places
        public readonly SiegeItem Replaces;   // what it takes off, or null
        public readonly bool Upgrade;         // the next step of what it takes off, which is paid for in full
        public readonly int Back;             // gold given for what it takes off
        public readonly int Cost;             // the price less Back; below zero when that is worth more

        internal SiegeDeal(SiegeItem item, int place, SiegeItem replaces, bool upgrade)
        {
            Refusal = SiegeRefusal.None;
            Place = place;
            Replaces = replaces;
            Upgrade = upgrade;
            Back = replaces == null ? 0 : upgrade ? replaces.Price : replaces.SellValue;
            Cost = item.Price - Back;
        }

        internal SiegeDeal(SiegeRefusal refusal, int place)
        {
            this = default;
            Refusal = refusal;
            Place = place;
        }
    }

    // What one hero is wearing. There is no bag: a bought item goes straight on, and replaces (and part refunds) what was
    // there. No order of buying and selling ends with more gold than it started with: an upgrade credits exactly what the
    // lower tier cost, and everything else gives back half.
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

        public bool Wears(int id)
        {
            foreach (int item in worn) if (item == id) return true;
            return false;
        }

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

        // What buying this item means for this hero:
        //   1. A lower tier of the same line is upgraded, for the difference in price.
        //   2. Otherwise it goes in the first free place of its slot, a second ring of the same kind included.
        //   3. Otherwise it takes the place of the cheapest item there. To choose another, that one is sold first.
        // An item never replaces its own line's equal or better, and the same trinket can't be worn twice: its effect
        // wouldn't add up.
        public SiegeDeal DealFor(SiegeItem item)
        {
            if (item == null) return new SiegeDeal(SiegeRefusal.NotSold, -1);
            int upgrade = -1, free = -1, cheapest = -1, same = -1;
            for (int i = 0; i < Places.Length; i++)
            {
                if (Places[i] != item.Slot) continue;
                SiegeItem old = At(i);
                if (old == null)
                {
                    if (free < 0) free = i;
                }
                else if (old.Line != item.Line)
                {
                    if (cheapest < 0 || old.Price < At(cheapest).Price) cheapest = i;
                }
                else if (old.Tier >= item.Tier) same = i;
                else if (upgrade < 0 || old.Tier > At(upgrade).Tier) upgrade = i;
            }
            if (upgrade >= 0) return new SiegeDeal(item, upgrade, At(upgrade), true);
            if (same >= 0 && (item.Slot == SiegeItemSlot.Trinket || (free < 0 && cheapest < 0)))
                return new SiegeDeal(At(same).Tier > item.Tier ? SiegeRefusal.BetterWorn : SiegeRefusal.AlreadyWorn, same);
            return free >= 0 ? new SiegeDeal(item, free, null, false) : new SiegeDeal(item, cheapest, At(cheapest), false);
        }

        public void Put(int place, int item) => worn[place] = item;

        public int[] ToArray() => (int[])worn.Clone();

        public void Set(int[] items)
        {
            for (int i = 0; i < worn.Length; i++) worn[i] = items != null && i < items.Length ? items[i] : SiegeItemCatalog.None;
        }
    }
}
