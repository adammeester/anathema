namespace Anathema.Siege
{
    // Why an item can't be bought, or that it can.
    public enum SiegeRefusal : byte { None, NotSold, Dead, TooFar, AlreadyWorn, BetterWorn, Included, UniqueWorn, Locked, TooPoor }

    // What buying one item would do to one hero's equipment and purse.
    public readonly struct SiegeDeal
    {
        public readonly SiegeRefusal Refusal; // None: it can be worn. Says nothing about gold (see SiegeShop.Check)
        public readonly int Place;            // where it goes, an index into SiegeInventory.Places. When refused, what is in the way
        public readonly SiegeItem Replaces;   // what it takes off that place, or null
        public readonly bool Upgrade;         // made of something worn, which counts at its full price, and nothing else comes off
        public readonly int Back;             // gold given for what it uses up and takes off
        public readonly int Cost;             // the price less Back; below zero when that is worth more
        readonly int used;                    // the places whose items go into it, one bit each

        internal SiegeDeal(SiegeItem item, int place, SiegeItem replaces, int used, int credit)
        {
            Refusal = SiegeRefusal.None;
            Place = place;
            Replaces = replaces;
            this.used = used;
            bool lost = replaces != null && (used & 1 << place) == 0;
            Upgrade = used != 0 && !lost;
            Back = credit + (lost ? replaces.SellValue : 0);
            Cost = item.Price - Back;
        }

        // Is what is worn there used up in making the new item? True of a lower tier that is upgraded, and of what a recipe asks for.
        public bool Uses(int place) => (used & 1 << place) != 0;

        // What those cost, or as good as (SiegeInventory.DealFor).
        public int Credit => Back - (Replaces != null && !Uses(Place) ? Replaces.SellValue : 0);

        internal SiegeDeal(SiegeRefusal refusal, int place)
        {
            this = default;
            Refusal = refusal;
            Place = place;
        }
    }

    // What one hero is wearing. There is no bag: a bought item goes straight on, and replaces (and part refunds) what was
    // there. No order of buying and selling ends with more gold than it started with: what goes into a new item credits what it
    // cost, up to the new one's price, and everything else gives back half.
    public sealed class SiegeInventory
    {
        // One entry per place on the hero. Two rings and two trinkets fit, and the prizes of two duels, which have places of their
        // own so that nothing bought comes off for them.
        public static readonly SiegeItemSlot[] Places =
        {
            SiegeItemSlot.Weapon, SiegeItemSlot.Helmet, SiegeItemSlot.Armour, SiegeItemSlot.Gloves, SiegeItemSlot.Necklace,
            SiegeItemSlot.Ring, SiegeItemSlot.Ring, SiegeItemSlot.Trinket, SiegeItemSlot.Trinket,
            SiegeItemSlot.Artefact, SiegeItemSlot.Artefact,
        };

        // Is there one place only for items of this slot, so that a new one always takes the old one off?
        public static bool Single(SiegeItemSlot slot) => slot != SiegeItemSlot.Ring && slot != SiegeItemSlot.Trinket && slot != SiegeItemSlot.Artefact;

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
        //   1. A lower tier of the same line is upgraded, for the difference in price. A forged item uses up what is worn of its
        //      recipe in the same way (Gather), and only the rest is paid.
        //   2. Otherwise it goes in the first free place of its slot, a second ring of the same kind included.
        //   3. Otherwise it takes the place of the cheapest item there. To choose another, that one is sold first.
        // An item never replaces its own line's equal or better, nor a forged item it is part of. A trinket or forged item can't be
        // worn twice, nor a trinket beside something made with it, because the effect wouldn't add up; and of the unique
        // items a hero wears one at most. Artefacts aren't for sale and get in the way of nothing that is.
        public SiegeDeal DealFor(SiegeItem item)
        {
            if (item == null || item.Artefact) return new SiegeDeal(SiegeRefusal.NotSold, -1);
            // Before its parts are looked for: a ring that goes into a worn one may be worn on the other hand, and would make a
            // second.
            for (int i = 0; i < Places.Length; i++)
            {
                if (item.Forged && At(i) == item) return new SiegeDeal(SiegeRefusal.AlreadyWorn, i);
                if (item.Unique && At(i) != null && At(i).Unique) return new SiegeDeal(SiegeRefusal.UniqueWorn, i);
            }

            int used = 0, credit = 0, home = -1;
            if (item.Forged)
                foreach (int part in item.Parts) credit += Gather(SiegeItemCatalog.Get(part), item, ref used);
            else
            {
                int lower = Furthest(item, i => i.Tier < item.Tier, 0);
                if (lower >= 0)
                {
                    used = 1 << lower;
                    credit = At(lower).Price;
                }
            }
            // Dear things put into a cheap one: what is left over is paid back as if it had been sold.
            if (credit > item.Price) credit = item.Price + (int)((credit - item.Price) * SiegeItemCatalog.SellShare);
            for (int i = Places.Length - 1; i >= 0; i--)
                if ((used & 1 << i) != 0 && Places[i] == item.Slot) home = i;
            if (home >= 0) return new SiegeDeal(item, home, item.Forged ? null : At(home), used, credit);

            int free = -1, cheapest = -1, same = -1;
            bool trinket = item.Slot == SiegeItemSlot.Trinket;
            for (int i = 0; i < Places.Length; i++)
            {
                SiegeItem old = At(i);
                if (Places[i] != item.Slot)
                {
                    if (trinket && old != null && old.Includes(item)) same = i;
                }
                else if (old == null)
                {
                    if (free < 0) free = i;
                }
                else if (old.Includes(item)) same = i;
                else if (cheapest < 0 || old.Price < At(cheapest).Price) cheapest = i;
            }
            if (same >= 0 && (trinket || (free < 0 && cheapest < 0)))
                return new SiegeDeal(At(same) == item ? SiegeRefusal.AlreadyWorn : At(same).Line == item.Line ? SiegeRefusal.BetterWorn : SiegeRefusal.Included, same);
            return free >= 0 ? new SiegeDeal(item, free, null, used, credit) : new SiegeDeal(item, cheapest, At(cheapest), used, credit);
        }

        // Adds to `used` the places of everything worn that goes into `part` when `item` is made, and returns what it all cost: the
        // part itself or a lower tier of it, or failing that whatever is worn of its own recipe.
        public int Gather(SiegeItem part, SiegeItem item, ref int used)
        {
            int place = Furthest(part, i => Counts(i, part, item), used);
            if (place >= 0)
            {
                used |= 1 << place;
                return At(place).Price;
            }
            int credit = 0;
            foreach (int inner in part.Parts) credit += Gather(SiegeItemCatalog.Get(inner), item, ref used);
            return credit;
        }

        // Besides the part and its lower tiers, a higher tier counts in the place the new item needs, where it would come off
        // anyway, as long as the new one is worth more. So somebody who first bought the best sword loses nothing by it. Worn
        // elsewhere it is left alone: nobody wants their best ring melted down for want of the cheapest.
        static bool Counts(SiegeItem worn, SiegeItem part, SiegeItem item) =>
            worn.Tier <= part.Tier || (worn.Slot == item.Slot && Single(item.Slot) && worn.Price < item.Price);

        // The place that wears the highest tier of this item's line that will do, leaving out places already `used`; -1 for none.
        int Furthest(SiegeItem item, System.Predicate<SiegeItem> will, int used)
        {
            int best = -1;
            for (int i = 0; i < Places.Length; i++)
            {
                SiegeItem old = At(i);
                if (old == null || old.Line != item.Line || !will(old) || (used & 1 << i) != 0) continue;
                if (best < 0 || old.Tier > At(best).Tier) best = i;
            }
            return best;
        }

        // The numbers of everything that would come off for this deal.
        public SiegeStats Loses(in SiegeDeal deal)
        {
            var total = new SiegeStats();
            for (int i = 0; i < Places.Length; i++)
                if (At(i) != null && (deal.Uses(i) || (deal.Replaces != null && i == deal.Place))) total += At(i).Stats;
            return total;
        }

        public void Put(int place, int item) => worn[place] = item;

        public int[] ToArray() => (int[])worn.Clone();

        public void Set(int[] items)
        {
            for (int i = 0; i < worn.Length; i++) worn[i] = items != null && i < items.Length ? items[i] : SiegeItemCatalog.None;
        }
    }
}
