using System.Collections.Generic;
using System.Globalization;
using Anathema.Siege;
using UnityEngine;

namespace Anathema.Net
{
    // Siege: the shop's last tab, where items are made of others. The four tiers of recipes along the top, the open one's on the
    // left, and on the right the one that was picked: what it gives, what it goes into, what it is made of, and how much of
    // that the hero already wears.
    public partial class NetGame
    {
        int forgeTier = 1;                                               // the tier of recipes on show
        readonly int[] forgePicks = new int[SiegeItemCatalog.UniqueTier + 1]; // by tier, the item id last picked there; 0 for none yet

        static string ForgeTierName(int tier) => tier == SiegeItemCatalog.UniqueTier ? "UNIQUE" : "TIER " + tier;

        SiegeItem ForgePick => SiegeItemCatalog.Get(forgePicks[forgeTier]) is { Forged: true } item ? item : shelf[0];

        void OpenForge(int tier)
        {
            forgeTier = Mathf.Clamp(tier, 1, SiegeItemCatalog.UniqueTier);
            OpenShopTab((int)ForgeTab);
        }

        void ShowRecipe(SiegeItem item)
        {
            forgePicks[item.Tier] = item.Id;
            if (shopTab != ForgeTab || forgeTier != item.Tier) OpenForge(item.Tier);
            confirmBuy = confirmSell = -1;
        }

        // A tab further along, or back; the forge counts as one for each tier.
        void StepShopTab(int by)
        {
            int tier = forgeTier + by;
            if (shopTab == ForgeTab && tier >= 1 && tier <= SiegeItemCatalog.UniqueTier) OpenForge(tier);
            else
            {
                forgeTier = by > 0 ? 1 : SiegeItemCatalog.UniqueTier;
                OpenShopTab((int)shopTab + by);
            }
        }

        void DrawForge(Rect area, SiegeGame game, SiegeHero hero, bool narrow)
        {
            const float gap = 8f, middle = 12f, strip = 44f;
            const int columns = 2;
            float left = Mathf.Round(area.width * (narrow ? 0.5f : 0.55f)) - middle;
            DrawForgeTiers(new Rect(area.x, area.y, left, strip));
            float top = area.y + strip + gap;
            int rows = (shelf.Count + columns - 1) / columns;
            float width = (left - gap * (columns - 1)) / columns, height = Mathf.Min(92f, (area.yMax - top - gap * (rows - 1)) / rows);
            for (int i = 0; i < shelf.Count; i++)
                DrawForgeCard(new Rect(area.x + i % columns * (width + gap), top + i / columns * (height + gap), width, height), i, game, hero, narrow);
            DrawRecipe(new Rect(area.x + left + middle, area.y, area.width - left - middle, area.height), ForgePick, game, hero, narrow);
        }

        void DrawForgeTiers(Rect area)
        {
            const float gap = 6f;
            const int count = SiegeItemCatalog.UniqueTier;
            float width = (area.width - gap * (count - 1)) / count;
            for (int tier = 1; tier <= count; tier++)
            {
                var r = new Rect(area.x + (tier - 1) * (width + gap), area.y, width, area.height);
                bool open = tier == forgeTier, over = PanelLive && r.Contains(Event.current.mousePosition);
                Color tint = ForgeColors[tier];
                Frame(r, open ? new Color(tint.r * 0.24f, tint.g * 0.24f, tint.b * 0.24f, 1f) : over ? new Color(0.13f, 0.14f, 0.19f, 1f) : new Color(0.085f, 0.09f, 0.125f, 1f),
                    open ? tint : new Color(tint.r * 0.42f, tint.g * 0.42f, tint.b * 0.42f), open ? 3f : 2f);
                SiegeFit(new Rect(r.x + 4f, r.y + 4f, r.width - 8f, 21f), ForgeTierName(tier), 17, open ? Color.white : tint);

                // What it takes to begin here.
                int cheapest = int.MaxValue;
                SiegeItem first = null;
                foreach (SiegeItem item in SiegeItemCatalog.All)
                    if (item.Forged && item.Tier == tier && item.Price < cheapest)
                    {
                        cheapest = item.Price;
                        first = item;
                    }
                bool locked = SiegeShop.Locked(first);
                SiegeFit(new Rect(r.x + 3f, r.y + 23f, r.width - 6f, 16f), locked ? $"after {first.Bosses} bosses" : "from " + cheapest.ToString("N0", CultureInfo.InvariantCulture),
                    13, locked ? SiegeRed : SiegeMuted);
                if (PanelLive && GUI.Button(r, GUIContent.none, GUIStyle.none)) OpenForge(tier);
            }
        }

        // Bosses rather than a wave: final bosses may come sooner (SiegeGateTuning).
        static string LockedUntil(SiegeItem item) => $"{item.Bosses} bosses have fallen";

        // One recipe: its picture and name, what it would cost this hero now, and which of its parts they wear any of.
        void DrawForgeCard(Rect r, int index, SiegeGame game, SiegeHero hero, bool narrow)
        {
            SiegeItem item = shelf[index];
            SiegeRefusal refusal = game.Shop.Check(hero, item.Id, out SiegeDeal deal);
            bool worn = hero.Items.Wears(item.Id), sold = deal.Refusal == SiegeRefusal.None;
            bool picked = item == ForgePick, over = PanelLive && r.Contains(Event.current.mousePosition);
            Color tint = TierColor(item);
            Frame(r, picked ? new Color(tint.r * 0.2f, tint.g * 0.2f, tint.b * 0.2f, 1f) : over ? new Color(0.13f, 0.14f, 0.19f, 1f) : new Color(0.085f, 0.09f, 0.125f, 1f),
                picked ? tint : worn ? SiegeGreen : new Color(tint.r * 0.35f, tint.g * 0.35f, tint.b * 0.35f), picked || worn ? 3f : 2f);

            const float pad = 8f, foot = 24f;
            float icon = Mathf.Min(narrow ? 42f : 62f, r.height - pad * 2f);
            var picture = new Rect(r.x + pad, r.y + (r.height - icon) * 0.5f, icon, icon);
            ItemIcon(picture, item, item.Slot);
            float x = picture.xMax + 8f, width = r.xMax - (narrow ? 4f : pad) - x;
            // Breaks between words only, so the longest one decides the size.
            int size = narrow ? 13 : 17;
            foreach (string word in item.Name.Split(' ')) while (size > 9 && SiegeWidth(word, size) > width) size--;
            SiegeParagraph(new Rect(x, r.y + 5f, width, r.height - foot - 8f), item.Name, size, 9, picked ? Color.white : tint, TextAnchor.MiddleLeft);

            var line = new Rect(x, r.yMax - foot - 4f, width, foot);
            if (worn) SiegeLabel(line, "WORN", 14, SiegeGreen, TextAnchor.MiddleLeft);
            else if (deal.Refusal == SiegeRefusal.Included) SiegeLabel(line, "INCLUDED", narrow ? 12 : 14, SiegeGreen, TextAnchor.MiddleLeft);
            else Coins(line, sold ? deal.Cost : item.Price, narrow ? 14 : 16, !sold || refusal == SiegeRefusal.Locked ? SiegeMuted : refusal == SiegeRefusal.TooPoor ? SiegeRed : GoldText);
            // On a narrow screen there is room for the key only on the picture, and none for the parts.
            string key = $"[{WareKeyNames[index]}]";
            if (narrow) SiegeWorldLabel(new Rect(picture.x - 4f, picture.yMax - 7f, picture.width + 8f, 16f), key, 13, over ? Color.white : SiegeMuted);
            else SiegeLabel(line, key, 15, over ? Color.white : SiegeMuted, TextAnchor.MiddleRight);
            if (!narrow && sold)
                for (int i = 0, used = 0; i < item.Parts.Length; i++)
                {
                    SiegeItem part = SiegeItemCatalog.Get(item.Parts[i]);
                    bool has = hero.Items.Gather(part, item, ref used) > 0;
                    ItemIcon(new Rect(line.xMax - 28f - (item.Parts.Length - i) * 25f, line.y + 1f, 22f, 22f), part, part.Slot, has ? 1f : 0.3f);
                }
            if (PanelLive && GUI.Button(r, GUIContent.none, GUIStyle.none)) ShowRecipe(item);
        }

        void DrawRecipe(Rect r, SiegeItem item, SiegeGame game, SiegeHero hero, bool narrow)
        {
            SiegeRefusal refusal = game.Shop.Check(hero, item.Id, out SiegeDeal deal);
            bool can = deal.Refusal == SiegeRefusal.None;
            if (PanelLive && r.Contains(Event.current.mousePosition)) HintNumbers(item, hero);
            Color tint = TierColor(item);
            Frame(r, new Color(0.075f, 0.085f, 0.11f, 1f), new Color(tint.r * 0.6f, tint.g * 0.6f, tint.b * 0.6f), 2f);
            float pad = narrow ? 10f : 14f, icon = narrow ? 56f : 72f;
            var inside = new Rect(r.x + pad, r.y + pad, r.width - pad * 2f, r.height - pad * 2f);
            ItemIcon(new Rect(inside.x, inside.y, icon, icon), item, item.Slot);
            float x = inside.x + icon + 12f;
            SiegeFit(new Rect(x, inside.y + icon * 0.5f - 30f, inside.xMax - x, 32f), item.Name, narrow ? 20 : 26, tint, TextAnchor.MiddleLeft);
            SiegeFit(new Rect(x, inside.y + icon * 0.5f + 4f, inside.xMax - x, 20f), KindOf(item.Slot, item), 14, SiegeMuted, TextAnchor.MiddleLeft);

            // From the bottom up: the button, what is paid and what comes off it, the parts, where it leads. What the item does
            // gets the rest.
            const float button = 44f, partRow = 44f, line = 21f;
            var press = new Rect(inside.x, inside.yMax - button, inside.width, button);
            bool displaces = can && deal.Replaces != null, counts = can && deal.Credit > 0;
            float parts = press.y - 6f - line * (1f + (displaces ? 1f : 0f) + (counts ? 1f : 0f)) - partRow * item.Parts.Length;
            float above = parts - 26f;
            if (item.Into.Count > 0)
            {
                above -= 34f;
                SiegeItem asked = DrawInto(new Rect(inside.x, above + 2f, inside.width, 28f), item, "Goes into", int.MaxValue);
                if (asked != null)
                {
                    ShowRecipe(asked);
                    return;
                }
            }
            var texts = new Rect(inside.x, inside.y + icon + 8f, inside.width, above - 4f - (inside.y + icon + 8f));
            texts.yMin += DrawGains(new Rect(texts.x, texts.y, texts.width, texts.height * (item.Effect == "" ? 1f : 0.58f)), item.Stats, can ? hero.Items.Loses(deal) : default,
                can && (deal.Upgrade || displaces), 1f, 25f, narrow ? 15 : 18) + 5f;
            SiegeParagraph(texts, item.Effect, narrow ? 16 : 18, 10, Color.Lerp(tint, Color.white, 0.6f));

            SiegeLabel(new Rect(inside.x, parts - 23f, inside.width, 20f), "MADE OF", 14, Gold, TextAnchor.MiddleLeft);
            Rect(new Rect(inside.x, parts - 2f, inside.width, 1f), DarkGold);
            int used = 0;
            for (int i = 0; i < item.Parts.Length; i++)
            {
                SiegeItem part = SiegeItemCatalog.Get(item.Parts[i]);
                int before = used;
                if (can) hero.Items.Gather(part, item, ref used);
                if (!DrawPart(new Rect(inside.x, parts + i * partRow, inside.width, partRow), part, hero, used & ~before)) continue;
                if (part.Forged) ShowRecipe(part);
                else OpenShopTab((int)part.Slot);
                return;
            }
            float y = parts + partRow * item.Parts.Length;
            Sum("Forging", item.Forging, SiegeText);
            if (counts) Sum("What you wear counts for", -deal.Credit, SiegeGreen);
            if (displaces) Sum("Trade-in of your " + deal.Replaces.Name, -deal.Replaces.SellValue, SiegeGreen);

            if (!can || refusal == SiegeRefusal.Locked)
            {
                bool worn = deal.Refusal == SiegeRefusal.AlreadyWorn, included = deal.Refusal == SiegeRefusal.Included;
                Frame(press, worn || included ? new Color(0.07f, 0.12f, 0.08f, 1f) : new Color(0.11f, 0.10f, 0.10f, 1f), worn || included ? SiegeGreen : DarkGold, 2f);
                SiegeFit(new Rect(press.x + 8f, press.y, press.width - 16f, press.height),
                    worn ? "WORN" : included ? "INCLUDED" : can ? "WHEN " + LockedUntil(item).ToUpperInvariant() : "ONE UNIQUE ITEM AT A TIME",
                    worn || included ? 20 : 17, worn || included ? SiegeGreen : SiegeMuted);
                return;
            }
            bool asking = confirmBuy == item.Id, poor = refusal == SiegeRefusal.TooPoor;
            bool go = PanelButton(press, "", 20, Gold);
            string word = asking ? "CONFIRM" : "FORGE";
            float price = CoinsWidth(deal.Cost, 22), wide = SiegeWidth(word, 22) + 18f + price, start = press.center.x - wide * 0.5f;
            SiegeLabel(new Rect(start, press.y, wide, press.height), word, 22, poor ? SiegeMuted : Color.white, TextAnchor.MiddleLeft);
            Coins(new Rect(start + wide - price, press.y, price, press.height), deal.Cost, 22, poor ? SiegeRed : deal.Cost < 0 ? SiegeGreen : GoldText);
            if (go) AskToBuy(shelf.IndexOf(item));

            void Sum(string what, int gold, Color color)
            {
                SiegeFit(new Rect(inside.x, y, inside.width - 80f, line), what, 15, SiegeText, TextAnchor.MiddleLeft);
                CoinsRight(new Rect(inside.x, y, inside.width, line), gold, 15, color);
                y += line;
            }
        }

        // A part and its price, and what the hero wears of it (`places`, a bit each). True when it was clicked, to see where it
        // comes from.
        bool DrawPart(Rect r, SiegeItem part, SiegeHero hero, int places)
        {
            bool over = PanelLive && r.Contains(Event.current.mousePosition);
            if (over) Rect(r, new Color(1f, 1f, 1f, 0.05f));
            var names = new List<string>();
            bool whole = false;
            for (int i = 0; i < SiegeInventory.Places.Length; i++)
                if ((places & 1 << i) != 0)
                {
                    names.Add(hero.Items.At(i).Name);
                    whole |= hero.Items.At(i) == part;
                }
            float icon = r.height - 6f;
            ItemIcon(new Rect(r.x, r.y + 3f, icon, icon), part, part.Slot, whole ? 1f : 0.6f);
            float x = r.x + icon + 10f, width = r.xMax - 74f - x;
            SiegeFit(new Rect(x, r.y + 2f, width, 22f), part.Name, 17, TierColor(part), TextAnchor.MiddleLeft);
            SiegeFit(new Rect(x, r.y + 23f, width, 17f), whole ? "WORN" : names.Count > 0 ? "You wear " + string.Join(", ", names) : KindOf(part.Slot, part), 13,
                names.Count > 0 ? SiegeGreen : SiegeMuted, TextAnchor.MiddleLeft);
            CoinsRight(r, part.Price, 16, whole ? SiegeMuted : GoldText);
            if (over) shopHint = part.Forged ? $"Click to see the recipe for {part.Name}" : $"Click to see {part.Name} in the shop";
            return PanelLive && GUI.Button(r, GUIContent.none, GUIStyle.none);
        }

        // The recipes an item goes into, by picture and name, `most` of them. Returns the one that was clicked.
        SiegeItem DrawInto(Rect r, SiegeItem item, string heading, int most)
        {
            SiegeItem asked = null;
            float at = r.x + SiegeWidth(heading, 15) + 8f;
            SiegeLabel(r, heading, 15, SiegeMuted, TextAnchor.MiddleLeft, false);
            int count = Mathf.Min(most, item.Into.Count);
            float share = (r.xMax - at) / count;
            for (int i = 0; i < count; i++, at += share)
            {
                SiegeItem into = item.Into[i];
                var all = new Rect(at, r.y, share - 4f, r.height);
                bool over = siegePanel == SiegePanel.Shop && PanelLive && all.Contains(Event.current.mousePosition);
                ItemIcon(new Rect(at, r.y, r.height, r.height), into, into.Slot);
                SiegeFit(new Rect(at + r.height + 6f, r.y, share - r.height - 12f, r.height), into.Name, 15, over ? Color.white : TierColor(into), TextAnchor.MiddleLeft);
                if (over) shopHint = $"Click to see the recipe for {into.Name}";
                if (siegePanel == SiegePanel.Shop && PanelLive && GUI.Button(all, GUIContent.none, GUIStyle.none)) asked = into;
            }
            return asked;
        }

        void DrawForgeFoot(Rect r)
        {
            const float text = 62f;
            SiegeParagraph(new Rect(r.x, r.y + 4f, r.width, text),
                (forgeTier == SiegeItemCatalog.UniqueTier ? $"Unique items can be forged once {LockedUntil(shelf[0])}, and only one can be worn. " : "Each tier of recipes goes into the next. ")
                + "Whatever you wear of a recipe is used up and counts at its full price; the merchant adds the rest. "
                + "If two items you wear have the same effect, only the stronger one counts.", 17, 12, SiegeText, TextAnchor.MiddleCenter);
            var bottom = new Rect(r.x, r.y + text + 5f, r.width, 24f);
            DrawNote(bottom);
            if (shopNote != null && Time.time < shopNoteUntil) return;
            DrawHelp(bottom, $"Q / E  change tier      1 to {WareKeyNames[shelf.Count - 1]}  show a recipe, again to forge");
        }

        // As Coins, ending at the right of the rect.
        void CoinsRight(Rect r, int amount, int size, Color color)
        {
            float wide = CoinsWidth(amount, size);
            Coins(new Rect(r.xMax - wide, r.y, wide, r.height), amount, size, color);
        }

        float CoinsWidth(int amount, int size) =>
            size * 1.15f + 6f + SiegeWidth((amount < 0 ? "+" : "") + Mathf.Abs(amount).ToString("N0", CultureInfo.InvariantCulture), size);
    }
}
