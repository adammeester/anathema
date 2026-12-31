using System.Collections.Generic;

namespace Anathema.Siege
{
    // Why something can't be bought, worn or sold, or that it can.
    public enum SiegeRefusal : byte
    {
        None, NotSold, Dead, TooFar, Owned, BagFull, Locked, TooPoor,
        // Moving things about.
        NothingThere, WrongPlace, WornTwice, UniqueWorn, Stays,
    }

    // What buying one item would do to one hero's equipment. For a finished item that is buying everything it still lacks.
    public sealed class SiegeDeal
    {
        public SiegeRefusal Refusal;   // None: there is room for it. Says nothing about gold (see SiegeShop.Check)
        public int Cost;               // the full price of everything in Buys
        public int Place = -1;         // where the item ends up; -1 if it goes straight into something else
        public readonly List<SiegeItem> Buys = new List<SiegeItem>();  // the parts and recipes still to be paid for, or the item itself
        public readonly List<SiegeItem> Makes = new List<SiegeItem>(); // the finished items this completes, in order
        public int[] Held;             // everything the hero has afterwards
        internal int Used;

        // Is what lies there now used up by it? One bit for each place.
        public bool Uses(int place) => (Used & 1 << place) != 0;
    }

    // Everything one hero owns: what they wear, which is what counts, and a bag. A bought item goes on if its place is free and
    // into the bag otherwise; the two are exchanged at any time and anywhere, except in the middle of being dead.
    //
    // A finished item's parts and its recipe combine by themselves as soon as all of them are here, worn or not. Nothing is
    // ever used up in part, or for less than it cost, so whatever the order an item costs its price: selling gives back half of
    // it, and no way round of buying, combining, wearing and selling ends with more gold than it began with.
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

        // Is there one place only for items of this slot?
        public static bool Single(SiegeItemSlot slot) => slot != SiegeItemSlot.Ring && slot != SiegeItemSlot.Trinket && slot != SiegeItemSlot.Artefact;

        // The bag's places are numbered on from those.
        public const int BagSize = 6;
        public static readonly int Bag = Places.Length, Size = Places.Length + BagSize;
        public static bool InBag(int place) => place >= Bag && place < Size;

        readonly int[] held = Empty(Size);
        readonly Dictionary<int, SiegeDeal> deals = new Dictionary<int, SiegeDeal>(); // worked out since the last change

        static int[] Empty(int size)
        {
            var items = new int[size];
            for (int i = 0; i < size; i++) items[i] = SiegeItemCatalog.None;
            return items;
        }

        // Grows with every change, for whoever keeps something worked out from it.
        public int Version { get; private set; }

        public SiegeItem At(int place) => place >= 0 && place < held.Length ? SiegeItemCatalog.Get(held[place]) : null;

        public bool Wears(int id)
        {
            for (int i = 0; i < Bag; i++) if (held[i] == id) return true;
            return false;
        }

        // Worn or in the bag.
        public int Count(int id)
        {
            int count = 0;
            foreach (int item in held) if (item == id) count++;
            return count;
        }

        public int BagUsed
        {
            get
            {
                int count = 0;
                for (int i = Bag; i < Size; i++) if (held[i] != SiegeItemCatalog.None) count++;
                return count;
            }
        }

        // The numbers of everything worn. The bag's don't count.
        public SiegeStats Total => TotalOf(held);

        public static SiegeStats TotalOf(int[] items)
        {
            var total = new SiegeStats();
            for (int i = 0; i < Bag; i++)
                if (SiegeItemCatalog.Get(items[i]) is SiegeItem item) total += item.Stats;
            return total;
        }

        // --- Buying ---------------------------------------------------------------------------------------------------------

        // What buying this means for this hero:
        //   - A basic item or a recipe is bought as it is.
        //   - For a finished item everything still missing is: a part that is owned is used, a finished part that isn't is made
        //     from its own parts, and each recipe is paid in full.
        // Then it goes on if its place is free, into the bag if not, and completes whatever it was the last part of.
        public SiegeDeal DealFor(SiegeItem item)
        {
            if (item == null) return new SiegeDeal { Refusal = SiegeRefusal.NotSold };
            if (deals.TryGetValue(item.Id, out SiegeDeal known)) return known;
            return deals[item.Id] = WorkOut(item);
        }

        SiegeDeal WorkOut(SiegeItem item)
        {
            var deal = new SiegeDeal();
            // A second one of a finished item is gold thrown away unless two different things are made from it.
            bool useful = item.IsRecipe ? Count(item.Id) == 0 && Useful(item.Makes) : item.Basic || Useful(item);
            if (item.Artefact) deal.Refusal = SiegeRefusal.NotSold;
            else if (!useful)
            {
                deal.Refusal = SiegeRefusal.Owned;
                deal.Place = System.Array.IndexOf(held, item.Id);
            }
            if (deal.Refusal != SiegeRefusal.None) return deal;

            // One place more than there is, for what is only passing through: the last part of something may be bought with a
            // full bag.
            int[] after = Empty(Size + 1);
            held.CopyTo(after, 0);
            if (item.Built)
            {
                deal.Used = Take(after, item, deal.Buys);
                Keep(after, item, deal.Used);
            }
            else
            {
                deal.Buys.Add(item);
                Keep(after, item, 0);
            }
            foreach (SiegeItem bought in deal.Buys) deal.Cost += bought.Price;
            Combine(after, deal);
            if (after[Size] != SiegeItemCatalog.None)
            {
                int free = System.Array.IndexOf(after, SiegeItemCatalog.None, Bag);
                if (free >= 0 && free < Size) (after[free], after[Size]) = (after[Size], after[free]);
                else deal.Refusal = SiegeRefusal.BagFull;
            }
            deal.Place = -1;
            for (int i = Size - 1; i >= 0; i--)
                if (after[i] == item.Id && (held[i] != item.Id || deal.Uses(i))) deal.Place = i;
            deal.Held = new int[Size];
            System.Array.Copy(after, deal.Held, Size);
            return deal;
        }

        bool Useful(SiegeItem finished) => finished.Into.Count > 1 || Count(finished.Id) == 0;

        // Removes from `items` whatever is there of what `item` is made of, adds the rest to `missing`, and returns the places
        // emptied.
        static int Take(int[] items, SiegeItem item, List<SiegeItem> missing)
        {
            int used = 0;
            foreach (int id in item.Parts)
            {
                SiegeItem part = SiegeItemCatalog.Get(id);
                int place = Find(items, part, item.Slot);
                if (place >= 0)
                {
                    items[place] = SiegeItemCatalog.None;
                    used |= 1 << place;
                }
                else if (part.Built) used |= Take(items, part, missing);
                else missing.Add(part);
            }
            int recipe = System.Array.IndexOf(items, item.Recipe.Id);
            if (recipe >= 0)
            {
                items[recipe] = SiegeItemCatalog.None;
                used |= 1 << recipe;
            }
            else missing.Add(item.Recipe);
            return used;
        }

        // Of two, the worn one goes into something for its own place, and the one in the bag into anything else: a hero is never
        // left with an empty place that the bag could have spared them.
        static int Find(int[] items, SiegeItem part, SiegeItemSlot making)
        {
            int worn = System.Array.IndexOf(items, part.Id, 0, Bag), bag = System.Array.IndexOf(items, part.Id, Bag);
            if (worn < 0 || bag < 0) return worn < 0 ? bag : worn;
            return part.Slot == making ? worn : bag;
        }

        // Puts a new item down: where something that went into it was worn, else where it can be worn, else in the bag, else in the
        // place that isn't there.
        static void Keep(int[] items, SiegeItem item, int used)
        {
            int place = -1;
            for (int i = Bag - 1; i >= 0; i--)
                if (items[i] == SiegeItemCatalog.None && MayWear(items, item, i, -1) == SiegeRefusal.None && (place < 0 || (used & 1 << i) != 0 || (used & 1 << place) == 0)) place = i;
            if (place < 0) place = System.Array.IndexOf(items, SiegeItemCatalog.None, Bag);
            items[place] = item.Id;
        }

        // Makes everything whose recipe is here with all its parts.
        static void Combine(int[] items, SiegeDeal deal)
        {
            for (int i = 0; i < items.Length; i++)
            {
                SiegeItem making = SiegeItemCatalog.Get(items[i])?.Makes;
                if (making == null) continue;
                var tried = (int[])items.Clone();
                var missing = new List<SiegeItem>();
                // A finished part has to be here as itself: without its own recipe it can't be made, and with it, it is by now or
                // will be before this comes round again.
                int used = Take(tried, making, missing);
                if (missing.Count > 0) continue;
                tried.CopyTo(items, 0);
                deal.Used |= used;
                Keep(items, making, used);
                deal.Makes.Add(making);
                i = -1; // it may have been the last part of something looked at already
            }
        }

        // Everything as it is after the deal. Paying for it is the shop's business.
        public void Accept(SiegeDeal deal) => Set(deal.Held);

        // --- Wearing --------------------------------------------------------------------------------------------------------

        // May this be worn in that place, whatever is there now? `leaving` is a place whose item goes off at the same time.
        static SiegeRefusal MayWear(int[] items, SiegeItem item, int place, int leaving)
        {
            if (item == null || item.IsRecipe || place < 0 || place >= Bag || Places[place] != item.Slot) return SiegeRefusal.WrongPlace;
            for (int i = 0; i < Bag; i++)
            {
                if (i == place || i == leaving || !(SiegeItemCatalog.Get(items[i]) is SiegeItem other)) continue;
                if (other.Unique && item.Unique) return SiegeRefusal.UniqueWorn;
                // An effect doesn't add up with itself. Two rings that only have numbers do.
                if (other == item && item.Slot != SiegeItemSlot.Artefact && !(item.Basic && item.Slot == SiegeItemSlot.Ring)) return SiegeRefusal.WornTwice;
            }
            return SiegeRefusal.None;
        }

        // May what is in one place go to the other, and what is there, if anything, come back?
        public SiegeRefusal CanMove(int from, int to)
        {
            if (from < 0 || to < 0 || from >= Size || to >= Size || from == to) return SiegeRefusal.WrongPlace;
            SiegeItem item = At(from), other = At(to);
            if (item == null) return SiegeRefusal.NothingThere;
            if (item.Artefact || (other != null && other.Artefact)) return SiegeRefusal.Stays;
            if (!InBag(to))
            {
                SiegeRefusal on = MayWear(held, item, to, from);
                if (on != SiegeRefusal.None) return on;
            }
            return other != null && !InBag(from) ? MayWear(held, other, from, to) : SiegeRefusal.None;
        }

        // Where to put what is in the bag to wear it, or what is worn to take it off; -1 for nowhere. A free place first, and
        // otherwise the one with the cheapest item.
        public int Swap(int from)
        {
            int best = -1;
            if (InBag(from))
            {
                for (int i = 0; i < Bag; i++)
                    if (CanMove(from, i) == SiegeRefusal.None && (best < 0 || Worth(i) < Worth(best))) best = i;
                return best;
            }
            for (int i = Bag; i < Size && best < 0; i++)
                if (At(i) == null && CanMove(from, i) == SiegeRefusal.None) best = i;
            return best;

            int Worth(int place) => At(place)?.Price ?? -1;
        }

        public void Move(int from, int to)
        {
            (held[from], held[to]) = (held[to], held[from]);
            Changed();
        }

        // --- Contents ------------------------------------------------------------------------------------------------------

        public void Put(int place, int item)
        {
            held[place] = item;
            Changed();
        }

        // What is worn, and everything.
        public int[] ToArray()
        {
            var worn = new int[Bag];
            System.Array.Copy(held, worn, Bag);
            return worn;
        }

        public int[] Held() => (int[])held.Clone();

        // Whatever `items` is too short for is empty.
        public void Set(int[] items)
        {
            for (int i = 0; i < held.Length; i++) held[i] = items != null && i < items.Length ? items[i] : SiegeItemCatalog.None;
            Changed();
        }

        void Changed()
        {
            Version++;
            deals.Clear();
        }
    }
}
