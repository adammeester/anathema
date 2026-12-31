using System.Collections.Generic;
using System.Globalization;
using Anathema.Siege;
using UnityEngine;

namespace Anathema.Net
{
    // Siege: the shop's panel. A tab for each slot, and in it the basic items and below them the finished ones by tier. On the
    // right the one that was picked: what it gives, what it is built from and how much of that the hero has, and what it builds
    // into. Along the bottom what the hero wears in this slot, and their bag.
    public partial class NetGame
    {
        const int ShopTabs = 7; // every slot but the artefacts', which nothing is sold for

        SiegeAttribute shopFilter = SiegeAttribute.None; // only what is meant for heroes of this attribute; None: everything
        SiegeHero shopFilterFor;                         // whose champion it was set for when they first opened the shop
        int shopPick;                                    // the item on the right, a catalogue id

        SiegeItem ShopPick => SiegeItemCatalog.Get(shopPick);

        // Where everything is, from the panel's size alone. Narrow is a 4:3 screen.
        struct ShopLayout
        {
            public bool Narrow;
            public Rect Tabs, Filter, Advice, Shelf, Detail, Foot;
            public int Columns;

            public static ShopLayout For(Rect p)
            {
                var l = new ShopLayout { Narrow = p.width < 1000f };
                float pad = l.Narrow ? 10f : 14f, gap = l.Narrow ? 8f : 12f, tabs = l.Narrow ? 84f : 148f, detail = l.Narrow ? 326f : 452f;
                const float foot = 104f, bar = 36f;
                float top = p.y + PanelHead + 12f, bottom = p.yMax - 10f - foot - 8f;
                l.Tabs = new Rect(p.x + pad, top, tabs, bottom - top);
                l.Detail = new Rect(p.xMax - pad - detail, top, detail, bottom - top);
                float left = l.Tabs.xMax + gap, width = l.Detail.x - gap - left, filter = l.Narrow ? 172f : 252f;
                l.Filter = new Rect(left, top, filter, bar);
                l.Advice = new Rect(l.Filter.xMax + 8f, top, width - filter - 8f, bar);
                l.Shelf = new Rect(left, top + bar + 6f, width, bottom - top - bar - 6f);
                l.Foot = new Rect(p.x + pad, bottom + 8f, p.width - pad * 2f, foot);
                l.Columns = l.Narrow ? 5 : 6;
                return l;
            }

            // Where each item of the shelf goes, and the headings between the tiers.
            public Rect[] Cards(IReadOnlyList<SiegeItem> items, List<(Rect at, int tier)> headings)
            {
                const float heading = 18f, gap = 6f;
                int rows = 0, tiers = 0;
                for (int i = 0; i < items.Count;)
                {
                    int count = Same(items, i);
                    rows += (count + Columns - 1) / Columns;
                    tiers++;
                    i += count;
                }
                float width = (Shelf.width - gap * (Columns - 1)) / Columns;
                float height = rows == 0 ? 0f : Mathf.Min(104f, (Shelf.height - heading * tiers) / rows - gap);
                var cards = new Rect[items.Count];
                float y = Shelf.y;
                for (int i = 0; i < items.Count;)
                {
                    int count = Same(items, i);
                    headings?.Add((new Rect(Shelf.x, y, Shelf.width, heading), items[i].Tier));
                    y += heading;
                    for (int j = 0; j < count; j++)
                        cards[i + j] = new Rect(Shelf.x + j % Columns * (width + gap), y + j / Columns * (height + gap), width, height);
                    y += (count + Columns - 1) / Columns * (height + gap);
                    i += count;
                }
                return cards;
            }

            static int Same(IReadOnlyList<SiegeItem> items, int from)
            {
                int to = from;
                while (to < items.Count && items[to].Tier == items[from].Tier) to++;
                return to - from;
            }
        }

        // --- What is on show --------------------------------------------------------------------------------------------------

        void OpenShopTab(int tab)
        {
            shopTab = (SiegeItemSlot)((tab + ShopTabs) % ShopTabs);
            confirmSell = -1;
            shelf.Clear();
            for (int tier = 0; tier <= SiegeItemCatalog.UniqueTier; tier++)
                foreach (SiegeItem item in SiegeItemCatalog.All)
                    if (item.Slot == shopTab && item.Tier == tier && item.Suits(shopFilter)) shelf.Add(item);
            if (shelf.Contains(ShopPick)) return;
            SiegeItem advice = Advice(MySiegeHero);
            shopPick = (shelf.Contains(advice) ? advice : shelf[0]).Id;
        }

        // Goes to an item, wherever it is.
        void ShowItem(SiegeItem item)
        {
            if (!item.Suits(shopFilter)) shopFilter = SiegeAttribute.None;
            shopPick = item.Id;
            OpenShopTab((int)item.Slot);
        }

        void FilterShop(SiegeAttribute attribute)
        {
            shopFilter = attribute;
            OpenShopTab((int)shopTab);
        }

        // The first time a hero opens the shop it shows what is meant for them.
        void SetUpShop(SiegeHero hero)
        {
            if (shopFilterFor != hero) shopFilter = hero.Primary;
            shopFilterFor = hero;
            OpenShopTab((int)shopTab);
        }

        SiegeItem advice; // SiegeShop.Advice, which looks at everything there is, until something it depends on changes
        (SiegeHero, int, int, int) adviceFor;

        SiegeItem Advice(SiegeHero hero)
        {
            if (hero == null) return null;
            var now = (hero, hero.Gold, hero.Items.Version, SiegeGame.Current != null ? SiegeGame.Current.BossesDown : 0);
            if (now != adviceFor) advice = SiegeShop.Advice(hero);
            adviceFor = now;
            return advice;
        }

        static string TierHeading(int tier) => tier == 0 ? "BASIC ITEMS" : tier == SiegeItemCatalog.UniqueTier ? "UNIQUE" : "TIER " + tier;

        // Bosses rather than a wave: final bosses may come sooner (SiegeGateTuning).
        static string LockedUntil(SiegeItem item) => $"{item.Bosses} bosses have fallen";

        // --- Drawing ------------------------------------------------------------------------------------------------------------

        void DrawShopPanel(Rect p, SiegeGame game, SiegeHero hero)
        {
            DrawPanelHead(p, "MERCHANT", ShopKey, hero);
            if (siegePanel != SiegePanel.Shop) return; // closed by the button just now

            ShopLayout l = ShopLayout.For(p);
            shopHint = null;
            // What was clicked is gone to at the end, so nothing is drawn half from one item and half from another.
            SiegeItem go = null;
            DrawShopTabs(l.Tabs, hero, l.Narrow);
            DrawFilter(l.Filter);
            DrawAdvice(l.Advice, hero, ref go);
            DrawShelf(l, game, hero, ref go);
            DrawDetail(l.Detail, ShopPick, game, hero, l.Narrow, ref go);
            DrawShopFoot(l.Foot, hero, l.Narrow);
            if (go != null) ShowItem(go);
        }

        void DrawShopTabs(Rect area, SiegeHero hero, bool narrow)
        {
            const float gap = 6f;
            float height = (area.height - gap * (ShopTabs - 1)) / ShopTabs;
            for (int i = 0; i < ShopTabs; i++)
            {
                var slot = (SiegeItemSlot)i;
                var r = new Rect(area.x, area.y + i * (height + gap), area.width, height);
                bool open = slot == shopTab, over = PanelLive && r.Contains(Event.current.mousePosition);
                Frame(r, open ? new Color(0.20f, 0.16f, 0.09f, 1f) : over ? new Color(0.13f, 0.13f, 0.15f, 1f) : new Color(0.08f, 0.085f, 0.11f, 1f), open ? Gold : DarkGold, 2f);
                // Two rings and two trinkets are worn: both show, side by side.
                bool pair = !SiegeInventory.Single(slot);
                float icon = narrow ? Mathf.Min(height - 26f, 36f) : Mathf.Min(height - 14f, pair ? 27f : 44f);
                float x = narrow ? r.center.x - (pair ? icon + 1f : icon * 0.5f) : r.x + 7f, y = narrow ? r.y + 5f : r.center.y - icon * 0.5f;
                for (int place = 0; place < SiegeInventory.Places.Length; place++)
                {
                    if (SiegeInventory.Places[place] != slot) continue;
                    ItemIcon(new Rect(x, y, icon, icon), hero.Items.At(place), slot);
                    x += icon + 2f;
                }
                var name = narrow ? new Rect(r.x + 4f, r.yMax - 21f, r.width - 8f, 18f) : new Rect(x + 4f, r.y, r.xMax - x - 9f, r.height);
                SiegeFit(name, SlotNames[i] + (pair ? "S" : ""), narrow ? 13 : 16, open ? Color.white : SiegeText, narrow ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft);
                if (PanelLive && GUI.Button(r, GUIContent.none, GUIStyle.none)) OpenShopTab(i);
            }
        }

        static readonly SiegeAttribute[] Filters = { SiegeAttribute.None, SiegeAttribute.Strength, SiegeAttribute.Agility, SiegeAttribute.Intelligence };

        void DrawFilter(Rect area)
        {
            const float gap = 4f;
            float width = (area.width - gap * (Filters.Length - 1)) / Filters.Length;
            for (int i = 0; i < Filters.Length; i++)
            {
                var r = new Rect(area.x + i * (width + gap), area.y, width, area.height);
                bool open = Filters[i] == shopFilter, over = PanelLive && r.Contains(Event.current.mousePosition);
                Frame(r, open ? new Color(0.20f, 0.16f, 0.09f, 1f) : over ? new Color(0.13f, 0.13f, 0.15f, 1f) : new Color(0.08f, 0.085f, 0.11f, 1f), open ? Gold : DarkGold, 2f);
                SiegeFit(new Rect(r.x + 3f, r.y, r.width - 6f, r.height), Filters[i] == SiegeAttribute.None ? "ALL" : SiegeAttributes.Short[(int)Filters[i]], 16, open ? Color.white : SiegeMuted);
                if (over) shopHint = Filters[i] == SiegeAttribute.None ? "Shows every item" : $"Shows items for {SiegeAttributes.Names[(int)Filters[i]]} champions";
                if (PanelLive && GUI.Button(r, GUIContent.none, GUIStyle.none)) FilterShop(Filters[i]);
            }
        }

        // What the merchant would sell this hero now (SiegeShop.Advice).
        void DrawAdvice(Rect r, SiegeHero hero, ref SiegeItem go)
        {
            SiegeItem item = Advice(hero);
            if (item == null) return;
            bool over = PanelLive && r.Contains(Event.current.mousePosition);
            Frame(r, over ? new Color(0.13f, 0.14f, 0.19f, 1f) : new Color(0.085f, 0.09f, 0.125f, 1f), over ? Gold : DarkGold, 2f);
            var icon = new Rect(r.x + 4f, r.y + 4f, r.height - 8f, r.height - 8f);
            ItemIcon(icon, item, item.Slot);
            float x = icon.xMax + 6f;
            SiegeLabel(new Rect(x, r.y + 2f, r.xMax - x - 4f, 14f), "RECOMMENDED", 10, SiegeMuted, TextAnchor.MiddleLeft);
            SiegeFit(new Rect(x, r.y + 15f, r.xMax - x - 5f, 18f), item.Name, 15, TierColor(item), TextAnchor.MiddleLeft);
            if (over) shopHint = $"You can afford {item.Name}. Click to see it";
            if (PanelLive && GUI.Button(r, GUIContent.none, GUIStyle.none)) go = item;
        }

        readonly List<(Rect at, int tier)> shelfHeadings = new List<(Rect, int)>();

        void DrawShelf(ShopLayout l, SiegeGame game, SiegeHero hero, ref SiegeItem go)
        {
            shelfHeadings.Clear();
            Rect[] cards = l.Cards(shelf, shelfHeadings);
            foreach ((Rect at, int tier) in shelfHeadings)
            {
                Color tint = tier == 0 ? BasicColor : BuiltColors[tier];
                string text = TierHeading(tier);
                SiegeLabel(new Rect(at.x, at.y - 1f, at.width, at.height), text, 13, tint, TextAnchor.MiddleLeft);
                float x = at.x + SiegeWidth(text, 13) + 8f;
                if (tier == SiegeItemCatalog.UniqueTier && game.BossesDown < SiegeItemCatalog.UniqueBosses)
                {
                    string until = $"sold once {SiegeItemCatalog.UniqueBosses} bosses have fallen";
                    SiegeLabel(new Rect(x, at.y - 1f, at.xMax - x, at.height), until, 12, SiegeRed, TextAnchor.MiddleLeft, false);
                    x += SiegeWidth(until, 12, false) + 8f;
                }
                if (x < at.xMax) Rect(new Rect(x, at.center.y - 1f, at.xMax - x, 1f), new Color(tint.r * 0.4f, tint.g * 0.4f, tint.b * 0.4f));
            }
            SiegeItem recommended = Advice(hero);
            for (int i = 0; i < cards.Length; i++) DrawCard(cards[i], i, hero, shelf[i] == recommended, ref go);
        }

        // One item: picture, name where there is room for it, and its whole price. What of that is paid already is on the right.
        void DrawCard(Rect r, int index, SiegeHero hero, bool recommended, ref SiegeItem go)
        {
            SiegeItem item = shelf[index];
            SiegeDeal deal = hero.Items.DealFor(item);
            bool picked = item == ShopPick, owned = hero.Items.Count(item.Id) > 0, locked = SiegeShop.Locked(item), over = PanelLive && r.Contains(Event.current.mousePosition);
            Color tint = TierColor(item);
            Frame(r, picked ? new Color(tint.r * 0.24f, tint.g * 0.24f, tint.b * 0.24f, 1f) : over ? new Color(0.13f, 0.14f, 0.19f, 1f) : new Color(0.085f, 0.09f, 0.125f, 1f),
                picked ? Color.white : owned ? SiegeGreen : recommended ? Gold : new Color(tint.r * 0.35f, tint.g * 0.35f, tint.b * 0.35f), picked || owned || recommended ? 3f : 2f);

            const float price = 17f;
            bool named = r.height >= 92f;
            float room = r.height - price - 8f - (named ? 27f : 0f), icon = Mathf.Min(room, r.width - 10f);
            ItemIcon(new Rect(r.center.x - icon * 0.5f, r.y + 4f, icon, icon), item, item.Slot, locked ? 0.45f : 1f);
            if (named) SiegeParagraph(new Rect(r.x + 4f, r.y + 5f + icon, r.width - 8f, 27f), item.Name, 13, 9, picked ? Color.white : tint, TextAnchor.MiddleCenter);
            var line = new Rect(r.x + 3f, r.yMax - price - 3f, r.width - 6f, price);
            int size = CoinsWidth(item.Price, 14) <= line.width - 2f ? 14 : 12; // four digits on a 4:3 screen
            float wide = CoinsWidth(item.Price, size);
            Coins(new Rect(line.center.x - wide * 0.5f, line.y, wide, price), item.Price, size, locked ? SiegeMuted : deal.Refusal == SiegeRefusal.None && deal.Cost > hero.Gold ? SiegeRed : GoldText);
            if (index < WareKeys.Length) SiegeWorldLabel(new Rect(r.x + 3f, r.y + 2f, 14f, 15f), WareKeyNames[index].ToString(), 12, over ? Color.white : SiegeMuted);
            if (over) shopHint = item.Name + (owned ? ", which you own" : deal.Refusal == SiegeRefusal.None && deal.Cost < item.Price ? $": you have parts worth {item.Price - deal.Cost} gold of it" : "");
            if (PanelLive && GUI.Button(r, GUIContent.none, GUIStyle.none)) go = item;
        }

        // --- One item -------------------------------------------------------------------------------------------------------------

        void DrawDetail(Rect r, SiegeItem item, SiegeGame game, SiegeHero hero, bool narrow, ref SiegeItem go)
        {
            SiegeRefusal refusal = game.Shop.Check(hero, item.Id, out SiegeDeal deal);
            Color tint = TierColor(item);
            Frame(r, new Color(0.075f, 0.085f, 0.11f, 1f), new Color(tint.r * 0.6f, tint.g * 0.6f, tint.b * 0.6f), 2f);
            float pad = narrow ? 10f : 14f, icon = narrow ? 52f : 68f;
            var inside = new Rect(r.x + pad, r.y + pad, r.width - pad * 2f, r.height - pad * 2f);
            if (PanelLive && new Rect(r.x, r.y, r.width, r.height * 0.45f).Contains(Event.current.mousePosition)) HintNumbers(item, hero);
            ItemIcon(new Rect(inside.x, inside.y, icon, icon), item, item.Slot);
            float x = inside.x + icon + 12f;
            SiegeFit(new Rect(x, inside.y + icon * 0.5f - 28f, inside.xMax - x, 30f), item.Name, narrow ? 20 : 26, tint, TextAnchor.MiddleLeft);
            int have = hero.Items.Count(item.Id);
            SiegeFit(new Rect(x, inside.y + icon * 0.5f + 4f, inside.xMax - x, 20f), KindOf(item.Slot, item) + (have > 0 ? hero.Items.Wears(item.Id) ? "   ·   WORN" : "   ·   IN YOUR BAG" : ""),
                14, have > 0 ? SiegeGreen : SiegeMuted, TextAnchor.MiddleLeft);

            // From the bottom up: the button, what is still missing, the parts, where it leads. What the item does gets the rest.
            const float button = 42f, line = 20f, into = 28f;
            float partRow = narrow ? 34f : 38f;
            var press = new Rect(inside.x, inside.yMax - button, inside.width, button);
            float parts = press.y - 5f;
            if (item.Built)
            {
                parts -= line + partRow * (item.Parts.Length + 1);
                DrawParts(new Rect(inside.x, parts, inside.width, partRow * (item.Parts.Length + 1)), item, hero, ref go);
                var sum = new Rect(inside.x, press.y - 5f - line, inside.width, line);
                bool some = deal.Refusal != SiegeRefusal.Owned && deal.Cost < item.Price;
                SiegeFit(new Rect(sum.x, sum.y, sum.width - 90f, line), some ? "Still missing" : "In total", 15, SiegeText, TextAnchor.MiddleLeft);
                CoinsRight(sum, some ? deal.Cost : item.Price, 16, GoldText);
                parts -= 20f;
                SiegeLabel(new Rect(inside.x, parts, inside.width, 18f), "BUILT FROM", 13, Gold, TextAnchor.MiddleLeft);
                Rect(new Rect(inside.x, parts + 18f, inside.width, 1f), DarkGold);
            }
            if (item.Into.Count > 0)
            {
                parts -= into + 4f;
                DrawInto(new Rect(inside.x, parts, inside.width, into), item, ref go);
            }

            var texts = new Rect(inside.x, inside.y + icon + 7f, inside.width, parts - 5f - (inside.y + icon + 7f));
            SiegeStats? before = InPlaceOf(item, deal, hero);
            texts.yMin += DrawGains(new Rect(texts.x, texts.y, texts.width, texts.height * (item.Effect == "" ? 1f : 0.5f)), item.Stats, before ?? default, before.HasValue,
                narrow ? 20f : 24f, narrow ? 14 : 17, item.Effect != "" && (narrow || item.Built)) + 5f;
            SiegeParagraph(texts, item.Effect, narrow ? 15 : 17, 10, Color.Lerp(tint, Color.white, 0.6f));

            DrawBuyButton(press, item, refusal, deal, hero);
        }

        // The numbers this would replace: those of its worn parts, or of what is worn in its place while it goes to the bag. Null
        // when it takes nothing's place.
        static SiegeStats? InPlaceOf(SiegeItem item, SiegeDeal deal, SiegeHero hero)
        {
            if (deal.Refusal != SiegeRefusal.None || deal.Place < 0) return null;
            var before = new SiegeStats();
            bool any = false;
            if (SiegeInventory.InBag(deal.Place))
            {
                int cheapest = -1;
                for (int i = 0; i < SiegeInventory.Bag; i++)
                    if (SiegeInventory.Places[i] == item.Slot && hero.Items.At(i) != null && (cheapest < 0 || hero.Items.At(i).Price < hero.Items.At(cheapest).Price)) cheapest = i;
                return cheapest < 0 ? (SiegeStats?)null : hero.Items.At(cheapest).Stats;
            }
            for (int i = 0; i < SiegeInventory.Bag; i++)
            {
                if (!deal.Uses(i) || hero.Items.At(i) == null) continue;
                before += hero.Items.At(i).Stats;
                any = true;
            }
            return any ? before : (SiegeStats?)null;
        }

        void DrawParts(Rect area, SiegeItem item, SiegeHero hero, ref SiegeItem go)
        {
            float row = area.height / (item.Parts.Length + 1);
            var counted = new Dictionary<int, int>(); // two daggers of a pair are two rows, and one that is owned fills one of them
            for (int i = 0; i <= item.Parts.Length; i++)
            {
                SiegeItem part = i < item.Parts.Length ? SiegeItemCatalog.Get(item.Parts[i]) : item.Recipe;
                counted.TryGetValue(part.Id, out int before);
                counted[part.Id] = before + 1;
                DrawPart(new Rect(area.x, area.y + i * row, area.width, row), part, hero, hero.Items.Count(part.Id) > before, ref go);
            }
        }

        // A part or the recipe: owned, or a button to buy it alone. The rest of the row leads to the part.
        void DrawPart(Rect r, SiegeItem part, SiegeHero hero, bool owned, ref SiegeItem go)
        {
            const float buy = 96f;
            var name = new Rect(r.x, r.y, r.width - buy - 4f, r.height);
            bool over = PanelLive && name.Contains(Event.current.mousePosition);
            if (over && !part.IsRecipe) Rect(name, new Color(1f, 1f, 1f, 0.05f));
            float icon = r.height - 6f, x = r.x + icon + 9f;
            ItemIcon(new Rect(r.x, r.y + 3f, icon, icon), part, part.Slot, owned ? 1f : 0.55f);
            SiegeFit(new Rect(x, r.y, name.xMax - x, r.height), part.IsRecipe ? "Recipe" : part.Name, 16, owned ? SiegeGreen : TierColor(part), TextAnchor.MiddleLeft);
            var right = new Rect(r.xMax - buy, r.y + 4f, buy, r.height - 8f);
            if (over && !part.IsRecipe) shopHint = $"Click to see {part.Name}";
            if (owned) SiegeLabel(right, "OWNED", 14, SiegeGreen);
            else
            {
                SiegeRefusal refusal = SiegeGame.Current.Shop.Check(hero, part.Id, out SiegeDeal deal);
                bool can = refusal == SiegeRefusal.None;
                if (PanelButton(right, "", 14, Gold)) AskToBuy(part);
                float wide = CoinsWidth(deal.Refusal == SiegeRefusal.None ? deal.Cost : part.Price, 15);
                Coins(new Rect(right.center.x - wide * 0.5f, right.y, wide, right.height), deal.Refusal == SiegeRefusal.None ? deal.Cost : part.Price, 15, can ? GoldText : refusal == SiegeRefusal.TooPoor ? SiegeRed : SiegeMuted);
                if (PanelLive && right.Contains(Event.current.mousePosition)) shopHint = part.IsRecipe ? "Buys the recipe alone" : $"Buys {part.Name} alone";
            }
            if (!part.IsRecipe && PanelLive && GUI.Button(name, GUIContent.none, GUIStyle.none)) go = part;
        }

        // What can be built from it, as pictures.
        void DrawInto(Rect r, SiegeItem item, ref SiegeItem go)
        {
            const string heading = "BUILDS INTO";
            SiegeLabel(r, heading, 13, Gold, TextAnchor.MiddleLeft);
            float at = r.x + SiegeWidth(heading, 13) + 10f;
            bool named = item.Into.Count == 1;
            foreach (SiegeItem into in item.Into)
            {
                var all = new Rect(at, r.y, named ? r.xMax - at : r.height, r.height);
                bool over = PanelLive && all.Contains(Event.current.mousePosition);
                ItemIcon(new Rect(at, r.y, r.height, r.height), into, into.Slot);
                if (named) SiegeFit(new Rect(at + r.height + 6f, r.y, all.width - r.height - 6f, r.height), into.Name, 15, over ? Color.white : TierColor(into), TextAnchor.MiddleLeft);
                if (over) shopHint = $"Click to see {into.Name}";
                if (PanelLive && siegePanel == SiegePanel.Shop && GUI.Button(all, GUIContent.none, GUIStyle.none)) go = into;
                at += r.height + 6f;
            }
        }

        // Of what is missing of an item too dear to finish now, the dearest thing there is gold for.
        static SiegeItem NextPart(SiegeItem item, SiegeDeal deal, SiegeHero hero)
        {
            SiegeItem best = null;
            if (!item.Built) return null;
            foreach (SiegeItem part in deal.Buys)
                if (part.Price <= hero.Gold && (best == null || part.Price > best.Price) && !SiegeShop.Locked(part) && hero.Items.DealFor(part).Refusal == SiegeRefusal.None) best = part;
            return best;
        }

        void DrawBuyButton(Rect press, SiegeItem item, SiegeRefusal refusal, SiegeDeal deal, SiegeHero hero)
        {
            if (refusal != SiegeRefusal.None && refusal != SiegeRefusal.TooPoor)
            {
                bool owned = refusal == SiegeRefusal.Owned;
                Frame(press, owned ? new Color(0.07f, 0.12f, 0.08f, 1f) : new Color(0.11f, 0.10f, 0.10f, 1f), owned ? SiegeGreen : DarkGold, 2f);
                SiegeFit(new Rect(press.x + 8f, press.y, press.width - 16f, press.height),
                    owned ? "OWNED" : refusal == SiegeRefusal.Locked ? "ONCE " + LockedUntil(item).ToUpperInvariant() : refusal == SiegeRefusal.BagFull ? "YOUR BAG IS FULL" : "NOT AVAILABLE",
                    owned ? 20 : 17, owned ? SiegeGreen : SiegeMuted);
                return;
            }
            SiegeItem part = refusal == SiegeRefusal.TooPoor ? NextPart(item, deal, hero) : null;
            bool poor = refusal == SiegeRefusal.TooPoor && part == null;
            bool pressed = PanelButton(press, "", 20, Gold);
            string word = part != null ? part.IsRecipe ? "BUY RECIPE" : "BUY " + part.Name.ToUpperInvariant() : !item.Built ? "BUY" : deal.Cost < item.Price ? "BUY THE REST" : "BUY ALL PARTS";
            int cost = part != null ? part.Price : deal.Cost, size = 21;
            while (size > 12 && SiegeWidth(word, size) + 18f + CoinsWidth(cost, size) > press.width - 16f) size--;
            float price = CoinsWidth(cost, size), wide = SiegeWidth(word, size) + 18f + price, start = press.center.x - wide * 0.5f;
            SiegeLabel(new Rect(start, press.y, wide, press.height), word, size, poor ? SiegeMuted : Color.white, TextAnchor.MiddleLeft);
            Coins(new Rect(start + wide - price, press.y, price, press.height), cost, size, poor ? SiegeRed : GoldText);
            if (pressed) AskToBuy(part ?? item);
        }

        // --- What the hero has ------------------------------------------------------------------------------------------------------

        void DrawShopFoot(Rect r, SiegeHero hero, bool narrow)
        {
            Rect(new Rect(r.x, r.y - 5f, r.width, 2f), DarkGold);
            float cell = narrow ? 46f : 54f, gap = 5f, x = r.x;
            const float heading = 17f;
            SiegeLabel(new Rect(x, r.y - 1f, 80f, heading), "WORN", 13, Gold, TextAnchor.MiddleLeft);
            for (int place = 0; place < SiegeInventory.Bag; place++)
            {
                if (SiegeInventory.Places[place] != shopTab) continue;
                DrawHeld(new Rect(x, r.y + heading, cell, cell), place, hero);
                x += cell + gap;
            }
            x += 12f;
            SiegeLabel(new Rect(x, r.y - 1f, 200f, heading), $"BAG  {hero.Items.BagUsed}/{SiegeInventory.BagSize}", 13, Gold, TextAnchor.MiddleLeft);
            x = DrawBag(new Rect(x, r.y + heading, cell, cell), gap, hero) + 10f;
            DrawChosen(new Rect(x, r.y + heading, r.xMax - x, cell), hero, narrow);

            var bottom = new Rect(r.x, r.y + heading + cell + 6f, r.width, r.height - heading - cell - 6f);
            DrawNote(bottom);
            if (shopNote != null && Time.time < shopNoteUntil) return;
            DrawHelp(bottom, "Q / E  change slot      R  change filter      Number keys  show an item, again to buy it      Right click  wear or take off");
        }

        // Returns where it ends.
        float DrawBag(Rect first, float gap, SiegeHero hero)
        {
            for (int i = 0; i < SiegeInventory.BagSize; i++) DrawHeld(new Rect(first.x + i * (first.width + gap), first.y, first.width, first.height), SiegeInventory.Bag + i, hero);
            return first.x + SiegeInventory.BagSize * (first.width + gap);
        }

        // One place of the inventory: a click selects it, a right click puts the item on or takes it off.
        void DrawHeld(Rect r, int place, SiegeHero hero)
        {
            SiegeItem item = hero.Items.At(place);
            bool bag = SiegeInventory.InBag(place), over = PanelLive && r.Contains(Event.current.mousePosition);
            if (place == sheetPlace) Rect(new Rect(r.x - 3f, r.y - 3f, r.width + 6f, r.height + 6f), Gold);
            else if (over) Rect(new Rect(r.x - 2f, r.y - 2f, r.width + 4f, r.height + 4f), DarkGold);
            if (item == null && bag) ItemPicture(r, "back_empty", Color.white);
            else ItemIcon(r, item, bag ? item.Slot : SiegeInventory.Places[place]);
            if (over && item != null) shopHint = item.Name;
            if (over && item != null && Event.current.type == EventType.MouseDown && Event.current.button == 1)
            {
                sheetPlace = place;
                Event.current.Use();
                AskToSwap(place);
                return;
            }
            if (!PanelLive || !GUI.Button(r, GUIContent.none, GUIStyle.none)) return;
            sheetPlace = place;
            confirmSell = -1;
        }

        // The selected place: what it holds, and what can be done with that.
        void DrawChosen(Rect r, SiegeHero hero, bool narrow)
        {
            Rect(r, new Color(0.08f, 0.085f, 0.11f, 1f));
            SiegeItem item = hero.Items.At(sheetPlace);
            if (item == null)
            {
                SiegeParagraph(new Rect(r.x + 10f, r.y, r.width - 20f, r.height), "Only what you wear counts. Parts and their recipe combine by themselves, worn or in the bag.", 15, 11, SiegeMuted, TextAnchor.MiddleLeft);
                return;
            }
            float button = narrow ? 82f : 104f, x = r.xMax - 7f;
            if (!item.Artefact)
            {
                x -= button;
                if (SellButton(new Rect(x, r.y + 8f, button, r.height - 16f), sheetPlace, item)) AskToSell(sheetPlace);
                x -= 6f;
                if (!item.IsRecipe)
                {
                    x -= button;
                    if (PanelButton(new Rect(x, r.y + 8f, button, r.height - 16f), SiegeInventory.InBag(sheetPlace) ? "WEAR" : "TAKE OFF", narrow ? 14 : 16, Gold)) AskToSwap(sheetPlace);
                    x -= 6f;
                }
            }
            var text = new Rect(r.x + 9f, r.y + 4f, x - r.x - 12f, r.height - 8f);
            SiegeFit(new Rect(text.x, text.y, text.width, 22f), item.Name, 17, TierColor(item), TextAnchor.MiddleLeft);
            SiegeParagraph(new Rect(text.x, text.y + 22f, text.width, text.height - 22f), item.IsRecipe ? item.Description : item.Stats.Equals(default(SiegeStats)) ? TierName(item) : SiegeStatKind.Describe(item.Stats, true) + ".", 13, 9, SiegeText);
        }

        // As Coins, ending at the right of the rect.
        void CoinsRight(Rect r, int amount, int size, Color color)
        {
            float wide = CoinsWidth(amount, size);
            Coins(new Rect(r.xMax - wide, r.y, wide, r.height), amount, size, color);
        }

        float CoinsWidth(int amount, int size) => size * 1.15f + 6f + SiegeWidth(amount.ToString("N0", CultureInfo.InvariantCulture), size);
    }
}
