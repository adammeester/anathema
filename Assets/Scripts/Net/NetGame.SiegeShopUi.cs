using System.Collections.Generic;
using Anathema.Abilities;
using Anathema.Combat;
using Anathema.Player;
using Anathema.Siege;
using UnityEngine;

namespace Anathema.Net
{
    // Siege: the equipment this player wears and their bag (on the HUD and as a character sheet), and asking the merchant. It only
    // reads SiegeHero; what a player wants goes to the server through SiegeSendBuy, SiegeSendSell and SiegeSendMove, and nothing
    // changes on screen before the server's answer has changed the hero. The shop's panel is in NetGame.SiegeBuildUi.cs.
    public partial class NetGame
    {
        enum SiegePanel { None, Shop, Inventory }

        const KeyCode ShopKey = KeyCode.B, InventoryKey = KeyCode.I, FilterKey = KeyCode.R;
        const float AnswerWait = 1f;   // how long a purchase waits for the server before it counts as refused
        const float ConfirmTime = 3f;  // how long "press again" stands
        const float NoteTime = 3f;

        static readonly string[] SlotNames = { "WEAPON", "HELMET", "ARMOUR", "GLOVES", "NECKLACE", "RING", "TRINKET", "ARTEFACT" };
        static readonly string[] SlotPictures = { "weapon", "helmet", "armour", "gloves", "necklace", "ring", "trinket", "artefact" };

        // The number row. A slot shown for every kind of hero can have more items than that; the rest are clicked.
        static readonly KeyCode[] WareKeys =
        {
            KeyCode.Alpha1, KeyCode.Alpha2, KeyCode.Alpha3, KeyCode.Alpha4, KeyCode.Alpha5, KeyCode.Alpha6, KeyCode.Alpha7,
            KeyCode.Alpha8, KeyCode.Alpha9, KeyCode.Alpha0, KeyCode.Minus, KeyCode.Equals,
        };
        const string WareKeyNames = "1234567890-=";

        SiegePanel siegePanel;
        SiegeItemSlot shopTab;
        int sheetPlace;                        // selected in the shop or on the character sheet, one of SiegeInventory's
        int confirmSell = -1;                  // asked once; the same again within ConfirmTime does it
        float confirmUntil;
        int[] heldBefore;                      // what the hero had when the open question to the server was asked; null: none open
        SiegeHero heldBy;
        string heldNote;                       // what to say if the answer is yes
        float answerBy;
        string shopNote;
        Color shopNoteColor;
        float shopNoteUntil;
        string shopHint; // about what the cursor is on, in place of the help at the bottom

        readonly Dictionary<string, Texture2D> itemPictures = new Dictionary<string, Texture2D>();
        readonly List<SiegeItem> shelf = new List<SiegeItem>(); // what the open tab sells, in the order of its number keys

        // A panel that needs the cursor is up: the cursor shows and abilities hold still, but the player can still walk.
        static bool SiegePanelOpen => Instance != null && Instance.siegePanel != SiegePanel.None;

        static SiegeHero MySiegeHero => NetPlayer.Local != null ? SiegeHero.Of(NetPlayer.Local.gameObject) : null;

        // --- Keys -------------------------------------------------------------------------------------------------------------

        // Every frame, before the menu looks at Esc. True when Esc closed a panel, and so shouldn't open the menu.
        bool UpdateSiegePanel()
        {
            FollowPurchase();
            SiegeGame game = SiegeGame.Current;
            SiegeHero hero = MySiegeHero;
            bool can = game != null && hero != null && phase == Phase.Playing && !game.Choosing && !game.Finished && !NetPlayer.Local.Health.IsDead;
            bool near = can && game.Shop != null && game.Shop.InReach(hero.transform.position);
            if (!can || (siegePanel == SiegePanel.Shop && !near)) CloseSiegePanel();
            if (!can || menuOpen) return false;

            if (Input.GetKeyDown(InventoryKey)) ToggleSiegePanel(SiegePanel.Inventory);
            else if (Input.GetKeyDown(ShopKey) && (near || siegePanel == SiegePanel.Shop)) ToggleSiegePanel(SiegePanel.Shop);
            else if (Input.GetKeyDown(KeyCode.Escape) && siegePanel != SiegePanel.None)
            {
                CloseSiegePanel();
                return true;
            }

            if (siegePanel != SiegePanel.Shop) return false;
            if (Input.GetKeyDown(KeyCode.Q)) OpenShopTab((int)shopTab - 1);
            if (Input.GetKeyDown(KeyCode.E)) OpenShopTab((int)shopTab + 1);
            if (Input.GetKeyDown(FilterKey)) FilterShop(Filters[(System.Array.IndexOf(Filters, shopFilter) + 1) % Filters.Length]);
            for (int i = 0; i < WareKeys.Length; i++)
                if (Input.GetKeyDown(WareKeys[i]) || (i < 9 && Input.GetKeyDown(KeyCode.Keypad1 + i))) PressWare(i);
            return false;
        }

        void ToggleSiegePanel(SiegePanel panel)
        {
            bool open = siegePanel != panel;
            CloseSiegePanel();
            if (!open) return;
            siegePanel = panel;
            if (panel == SiegePanel.Shop) SetUpShop(MySiegeHero);
        }

        void CloseSiegePanel()
        {
            siegePanel = SiegePanel.None;
            confirmSell = -1;
            shopNote = null;
        }

        // --- Buying and selling -----------------------------------------------------------------------------------------------

        // The first press on an item shows it, the next one buys it.
        void PressWare(int index)
        {
            if (index >= shelf.Count || !PanelLive) return;
            if (shelf[index] == ShopPick) AskToBuy(ShopPick);
            else shopPick = shelf[index].Id;
        }

        // An item with everything it lacks, or a recipe.
        void AskToBuy(SiegeItem item)
        {
            SiegeHero hero = MySiegeHero;
            if (heldBefore != null || hero == null) return;
            SiegeRefusal refusal = SiegeGame.Current.Shop.Check(hero, item.Id, out SiegeDeal deal);
            if (refusal != SiegeRefusal.None)
            {
                Note(RefusalText(refusal, item, deal, hero), SiegeRed);
                return;
            }
            string built = deal.Makes.Count > 0 ? deal.Makes[deal.Makes.Count - 1].Name : null, where = SiegeInventory.InBag(deal.Place) ? ". It is in your bag" : "";
            Asked(hero, built != null ? $"Bought {item.Name} and built {built}" : (item.Built ? "Built " : "Bought ") + item.Name + where);
            SiegeSendBuy(item.Id);
        }

        // On if it is in the bag, off if it is worn.
        void AskToSwap(int place)
        {
            SiegeHero hero = MySiegeHero;
            if (heldBefore != null || hero == null || !(hero.Items.At(place) is SiegeItem item)) return;
            bool wear = SiegeInventory.InBag(place);
            int to = hero.Items.Swap(place);
            if (to < 0)
            {
                Note(SwapRefusal(hero.Items, place, item), SiegeRed);
                return;
            }
            Asked(hero, wear ? $"You wear {item.Name}" : $"{item.Name} is in your bag");
            SiegeSendMove(place, to);
            sheetPlace = to;
        }

        static string SwapRefusal(SiegeInventory items, int place, SiegeItem item)
        {
            if (item.IsRecipe) return "A recipe is not worn. It combines with its parts by itself";
            if (item.Artefact) return "An artefact stays where it is";
            if (!SiegeInventory.InBag(place)) return "Your bag is full";
            for (int i = 0; i < SiegeInventory.Bag; i++)
                if (items.CanMove(place, i) == SiegeRefusal.UniqueWorn) return "Only one unique item can be worn";
            return $"You already wear {item.Name}";
        }

        void AskToSell(int place)
        {
            SiegeHero hero = MySiegeHero;
            if (heldBefore != null || hero == null || hero.Items.At(place) == null || hero.Items.At(place).Artefact) return;
            SiegeItem item = hero.Items.At(place);
            if (!Confirmed(place))
            {
                Note($"Sells {item.Name} for {item.SellValue} gold. Again to confirm.", Gold);
                return;
            }
            Asked(hero, $"Sold {item.Name} for {item.SellValue} gold");
            SiegeSendSell(place);
        }

        bool Confirmed(int place)
        {
            bool yes = confirmSell == place && Time.time < confirmUntil;
            confirmSell = -1;
            if (yes) return true;
            confirmSell = place;
            confirmUntil = Time.time + ConfirmTime;
            return false;
        }

        void Asked(SiegeHero hero, string note)
        {
            heldBy = hero;
            heldBefore = hero.Items.Held();
            heldNote = note;
            answerBy = Time.time + AnswerWait;
        }

        // The answer is the hero itself, changed.
        void FollowPurchase()
        {
            if (Time.time >= confirmUntil) confirmSell = -1;
            if (heldBefore == null) return;
            bool changed = false;
            if (heldBy != null)
                for (int i = 0; i < heldBefore.Length; i++)
                    changed |= heldBefore[i] != (heldBy.Items.At(i)?.Id ?? SiegeItemCatalog.None);
            if (!changed && Time.time < answerBy && heldBy != null) return;
            heldBefore = null;
            if (changed) Sfx.Play(Sfx.HitMarker, 0.5f, 1.25f, 1.35f);
            if (siegePanel != SiegePanel.None) Note(changed ? heldNote : "The merchant did not accept that", changed ? SiegeGreen : SiegeRed);
        }

        void Note(string text, Color color)
        {
            shopNote = text;
            shopNoteColor = color;
            shopNoteUntil = Time.time + NoteTime;
        }

        static string RefusalText(SiegeRefusal refusal, SiegeItem item, SiegeDeal deal, SiegeHero hero)
        {
            switch (refusal)
            {
                case SiegeRefusal.TooPoor: return $"{item.Name} costs {deal.Cost - hero.Gold} gold more than you have";
                case SiegeRefusal.Owned: return $"You already own {item.Name}";
                case SiegeRefusal.BagFull: return "Your bag is full. Sell something or wear it first";
                case SiegeRefusal.Locked: return $"{item.Name} is sold once {LockedUntil(item)}";
                case SiegeRefusal.TooFar: return "Out of reach of the merchant";
                case SiegeRefusal.Dead: return "You are down";
                default: return "Not for sale";
            }
        }

        // --- Pictures -----------------------------------------------------------------------------------------------------------

        void ItemPicture(Rect r, string name, Color tint)
        {
            if (!itemPictures.TryGetValue(name, out Texture2D picture)) itemPictures[name] = picture = Resources.Load<Texture2D>("SiegeItems/" + name);
            if (picture == null) return;
            Color old = GUI.color;
            GUI.color = tint;
            GUI.DrawTexture(r, picture);
            GUI.color = old;
        }

        // One line, in the largest size up to `size` that fits.
        void SiegeFit(Rect r, string text, int size, Color color, TextAnchor anchor = TextAnchor.MiddleCenter)
        {
            while (size > 10 && SiegeWidth(text, size) > r.width) size--;
            SiegeLabel(r, text, size, color, anchor);
        }

        // An item in its tier's frame, or the outline of what goes in an empty place. A recipe is a scroll with what it is for in
        // the corner.
        void ItemIcon(Rect r, SiegeItem item, SiegeItemSlot slot, float alpha = 1f)
        {
            string tier = item == null ? "empty" : item.Artefact ? "artefact" : item.Built ? "built" + item.Tier : item.IsRecipe ? "recipe" : slot == SiegeItemSlot.Trinket ? "trinket" : "basic";
            float inset = r.width * (item == null ? 0.2f : 0.1f);
            var white = new Color(1f, 1f, 1f, alpha);
            ItemPicture(r, "back_" + tier, white);
            ItemPicture(new Rect(r.x + inset, r.y + inset, r.width - inset * 2f, r.height - inset * 2f),
                item == null ? "slot_" + SlotPictures[(int)slot] : item.Line, item == null ? new Color(1f, 1f, 1f, 0.22f * alpha) : white);
            ItemPicture(r, "frame_" + tier, white);
            if (item != null && item.IsRecipe) ItemPicture(new Rect(r.x + r.width * 0.46f, r.y + r.height * 0.46f, r.width * 0.5f, r.height * 0.5f), item.Makes.Line, white);
        }

        // By tier; the first is nobody's.
        static readonly Color[] BuiltColors = { Color.white, new Color(0.74f, 0.86f, 0.44f), new Color(0.47f, 0.68f, 1f), new Color(0.4f, 0.93f, 0.95f), new Color(1f, 0.52f, 0.3f) };
        static readonly Color BasicColor = new Color(0.87f, 0.64f, 0.44f), TrinketColor = new Color(0.78f, 0.62f, 1f), RecipeColor = new Color(0.93f, 0.86f, 0.68f);
        static readonly Color GoldText = new Color(1f, 0.85f, 0.42f);

        static readonly Color ArtefactColor = new Color(1f, 0.68f, 0.73f); // nothing else a hero wears is rose

        static Color TierColor(SiegeItem item) => item.Artefact ? ArtefactColor : item.Built ? BuiltColors[item.Tier] : item.IsRecipe ? RecipeColor
            : item.Slot == SiegeItemSlot.Trinket ? TrinketColor : BasicColor;

        // "WEAPON · TIER 2", or only the slot when that says it all.
        static string KindOf(SiegeItemSlot slot, SiegeItem item) => slot == SiegeItemSlot.Artefact ? SiegeRules.Duels ? "ARTEFACT, WON IN A DUEL" : "ARTEFACT, NONE WITHOUT DUELS" :
            SlotNames[(int)slot] + (item == null ? "" : "   ·   " + TierName(item).ToUpperInvariant());

        static string TierName(SiegeItem item) => item.Artefact ? "Artefact" : item.IsRecipe ? "Recipe" : item.Unique ? "Unique" : item.Built ? "Tier " + item.Tier : "Basic";

        // A coin and an amount, starting at the left of the rect. Returns its width.
        float Coins(Rect r, int amount, int size, Color color)
        {
            float coin = size * 1.15f;
            ItemPicture(new Rect(r.x, r.y + (r.height - coin) * 0.5f, coin, coin), "gold", Color.white);
            string text = amount.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
            SiegeLabel(new Rect(r.x + coin + 6f, r.y, 200f, r.height), text, size, color, TextAnchor.MiddleLeft);
            return coin + 6f + SiegeWidth(text, size);
        }

        // --- Drawing ------------------------------------------------------------------------------------------------------------

        void DrawSiegeShop(float w, float h, SiegeGame game)
        {
            SiegeHero hero = MySiegeHero;
            if (hero == null) return;
            DrawWornGrid(w, game, hero);
            if (game.Choosing || game.Finished || NetPlayer.Local.Health.IsDead) return;

            bool live = GUI.enabled;
            // Clear of the shrine and the wave at the top (and of a boss's bar), of the ability bar below, and of the frames,
            // the hero's numbers and the equipment at the sides.
            float top = siegeBosses.Count > 0 ? 172f : 112f, width = Mathf.Min(1180f, w - 640f);
            var panel = new Rect((w - width) * 0.5f, top, width, 832f - top);
            if (siegePanel == SiegePanel.Shop) DrawShopPanel(panel, game, hero);
            else if (siegePanel == SiegePanel.Inventory) DrawSheet(panel, game, hero);
            else DrawShopSigns(w, h, game, hero);
            GUI.enabled = live;
        }

        // What leads to the stall: the key when standing at it, the way to it while there is time and gold for something.
        void DrawShopSigns(float w, float h, SiegeGame game, SiegeHero hero)
        {
            Camera cam = Camera.main;
            if (game.Shop == null || cam == null || Event.current.type != EventType.Repaint) return;
            // Over the coin on its roof, but always below what is stacked at the top of the screen.
            Vector3 s = cam.WorldToScreenPoint(game.Shop.Sign);
            const float width = 172f, height = 50f;
            var box = new Rect(Mathf.Clamp(s.x / uiScale - width * 0.5f, 320f, w - 320f - width), Mathf.Clamp((Screen.height - s.y) / uiScale - height, 176f, 760f), width, height);
            // Seen from further back the roof goes up under that stack and the box can't follow: then it stands beside the
            // merchant, not in front of him.
            Vector3 hood = cam.WorldToScreenPoint(game.Shop.Merchant);
            if (box.yMax > (Screen.height - hood.y) / uiScale) box.x = Mathf.Min(hood.x / uiScale + 62f, w - 320f - width);
            if (!game.Shop.InReach(hero.transform.position))
            {
                if (game.Stage == SiegeStage.Wave || game.Stage == SiegeStage.Event || Advice(hero) == null) return;
                Color sign = new Color(1f, 0.82f, 0.4f, 0.7f + 0.3f * SiegePulse(4f));
                Vector3 counter = game.Shop.transform.position + Vector3.up;
                Vector3 seen = cam.WorldToScreenPoint(counter);
                float x = seen.x / uiScale, y = (Screen.height - seen.y) / uiScale;
                if (seen.z <= 0f || x < 0f || x > w || y < 0f || y > h - 60f)
                {
                    SiegePointer(w, h, counter, "MERCHANT", sign, false);
                    return;
                }
                Frame(box, Panel, Color.Lerp(DarkGold, Gold, SiegePulse(4f)), 2f);
                ItemPicture(new Rect(box.x + 9f, box.y + 12f, 26f, 26f), "gold", Color.white);
                SiegeLabel(new Rect(box.x + 38f, box.y, box.width - 42f, box.height), "MERCHANT", 20, Gold);
                return;
            }
            Frame(box, Panel, Gold);
            var key = new Rect(box.x + 9f, box.y + 8f, 34f, 34f);
            Frame(key, new Color(0.18f, 0.15f, 0.09f, 1f), Color.Lerp(Gold, Color.white, 0.5f * SiegePulse(4f)), 2f);
            SiegeLabel(key, ShopKey.ToString(), 22, Color.white);
            SiegeLabel(new Rect(key.xMax + 6f, box.y, box.xMax - key.xMax - 10f, box.height), "SHOP", 24, Gold);
        }

        // --- Worn equipment on the HUD (right edge) ------------------------------------------------------------------------------

        // Which place each cell of the grid shows: weapon, helmet, necklace / gloves, armour, ring / trinket, trinket, ring, and in
        // a shorter row of their own underneath the artefacts.
        static readonly int[] GridPlaces = { 0, 1, 4, 3, 2, 5, 7, 8, 6, 9, 10 };

        void DrawWornGrid(float w, SiegeGame game, SiegeHero hero)
        {
            // The artefacts are as large as fits above the energy bar.
            const float cell = 82f, gap = 8f, size = cell * 3f + gap * 2f, small = 66f;
            float x = w - 26f - size, y = 566f;
            // On a narrow screen the outer card reaches over it.
            if (game.Choosing && CardRect(w, 2, 3).xMax > x - 12f) return;
            SiegeLabel(new Rect(x, 540f, size, 24f), "EQUIPMENT", 17, Gold, TextAnchor.MiddleLeft);
            SiegeLabel(new Rect(x, 540f, size, 24f), $"[ {InventoryKey} ]", 17, SiegeMuted, TextAnchor.MiddleRight);
            if (hero.Items.BagUsed > 0) SiegeLabel(new Rect(x, 541f, size - 44f, 24f), $"BAG {hero.Items.BagUsed}/{SiegeInventory.BagSize}", 14, SiegeText, TextAnchor.MiddleRight);

            hero.TryGetComponent(out SiegeTrinkets trinkets);
            bool canHover = Cursor.visible && !menuOpen && siegePanel == SiegePanel.None && !game.Choosing;
            int hovered = -1;
            Rect Cell(int i) => i < 9 ? new Rect(x + i % 3 * (cell + gap), y + i / 3 * (cell + gap), cell, cell)
                : new Rect(x + size * 0.5f + (i == 9 ? -small - gap * 0.5f : gap * 0.5f), y + 3f * (cell + gap) - 1f, small, small);
            for (int i = 0; i < GridPlaces.Length; i++)
            {
                Rect r = Cell(i);
                SiegeItem item = hero.Items.At(GridPlaces[i]);
                ItemIcon(r, item, SiegeInventory.Places[GridPlaces[i]]);
                string readout = item != null && trinkets != null ? trinkets.Readout(item.Id) : "";
                if (readout != "") SiegeWorldLabel(new Rect(r.x, r.yMax - 27f, r.width - 8f, 22f), readout, 17, Color.white);
                if (canHover && r.Contains(Event.current.mousePosition)) hovered = i;
            }
            if (hovered < 0) return;

            int place = GridPlaces[hovered];
            SiegeItem worn = hero.Items.At(place);
            var tip = new Rect(x - 12f - 330f, Cell(hovered).y, 330f, worn == null ? 74f : worn.Artefact ? 264f : worn.Built && worn.Effect != "" ? 250f : 176f);
            tip.y = Mathf.Min(tip.y, 832f - tip.height);
            Frame(tip, new Color(0.05f, 0.05f, 0.07f, 0.97f), worn != null ? TierColor(worn) : DarkGold, 2f);
            var inside = new Rect(tip.x + 14f, tip.y + 10f, tip.width - 28f, tip.height - 20f);
            SiegeLabel(new Rect(inside.x, inside.y, inside.width, 26f), worn != null ? worn.Name : "Empty", 21, worn != null ? TierColor(worn) : SiegeMuted, TextAnchor.MiddleLeft);
            SiegeLabel(new Rect(inside.x, inside.y + 27f, inside.width, 20f), KindOf(SiegeInventory.Places[place], worn), 14, SiegeMuted, TextAnchor.MiddleLeft);
            if (worn != null) SiegeParagraph(new Rect(inside.x, inside.y + 54f, inside.width, inside.height - 54f), worn.Description, 18, 13, SiegeText);
        }

        // --- Panels -------------------------------------------------------------------------------------------------------------

        const float PanelHead = 58f;

        void DrawPanelHead(Rect p, string heading, KeyCode key, SiegeHero hero)
        {
            Frame(p, new Color(0.05f, 0.055f, 0.08f, 0.97f), DarkGold);
            Rect(new Rect(p.x + 3f, p.y + 3f, p.width - 6f, PanelHead - 3f), new Color(0.13f, 0.10f, 0.06f, 0.95f));
            Rect(new Rect(p.x + 3f, p.y + PanelHead, p.width - 6f, 2f), DarkGold);
            SiegeLabel(new Rect(p.x + 20f, p.y, 400f, PanelHead), heading, 28, Gold, TextAnchor.MiddleLeft);

            float right = p.xMax - 14f;
            var close = new Rect(right - 108f, p.y + 11f, 108f, 38f);
            if (PanelButton(close, $"CLOSE  [{key}]", 16, Gold)) CloseSiegePanel();
            float wide = SiegeWidth(hero.Gold.ToString("N0", System.Globalization.CultureInfo.InvariantCulture), 28) + 28f * 1.15f + 6f;
            Coins(new Rect(close.x - 28f - wide, p.y, wide, PanelHead), hero.Gold, 28, new Color(1f, 0.85f, 0.42f));
        }

        // A click made while the game menu is up, or while the server is still answering, does nothing.
        bool PanelLive => GUI.enabled && !menuOpen && heldBefore == null;

        bool PanelButton(Rect r, string text, int size, Color color)
        {
            bool over = PanelLive && r.Contains(Event.current.mousePosition);
            Frame(r, over ? new Color(0.30f, 0.24f, 0.12f, 1f) : new Color(0.14f, 0.13f, 0.12f, 1f), over ? Gold : DarkGold, 2f);
            SiegeLabel(r, text, size, over ? Color.white : color);
            return PanelLive && GUI.Button(r, GUIContent.none, GUIStyle.none);
        }

        void DrawNote(Rect r)
        {
            if (shopNote == null || Time.time >= shopNoteUntil) return;
            Color c = shopNoteColor;
            c.a = Mathf.Clamp01((shopNoteUntil - Time.time) * 2f);
            SiegeLabel(r, shopNote, 18, c);
        }

        // What an item gives, one line each, then what only the items it takes the place of gave. In green and red what changes, if
        // it does take one's place. In two columns where there is little height for many lines. Returns the height it took.
        float DrawGains(Rect area, SiegeStats all, SiegeStats before, bool compare, float row, int size, bool pairs = false)
        {
            int lines = 0;
            foreach (SiegeStatKind kind in SiegeStatKind.All)
                if (!SiegeStatKind.Nothing(kind.Of(all)) || !SiegeStatKind.Nothing(kind.Of(before))) lines++;
            if (lines == 0) return 0f;
            int columns = pairs && lines > 3 ? 2 : 1, rows = (lines + columns - 1) / columns, at = 0;
            row = Mathf.Min(row, area.height / rows);
            size = Mathf.Min(size, Mathf.FloorToInt(row * 0.8f));
            float width = (area.width - (columns - 1) * 12f) / columns;
            for (int i = 0; i < SiegeStatKind.All.Count * 2; i++)
            {
                SiegeStatKind kind = SiegeStatKind.All[i % SiegeStatKind.All.Count];
                float gives = kind.Of(all), had = kind.Of(before);
                bool lost = i >= SiegeStatKind.All.Count;
                if (SiegeStatKind.Nothing(gives) != lost || (lost && SiegeStatKind.Nothing(had))) continue;
                var line = new Rect(area.x + at % columns * (width + 12f), area.y + at / columns * row, width, row);
                at++;
                float change = gives - had, room = 0f;
                if (compare && !SiegeStatKind.Nothing(change))
                {
                    room = SiegeWidth(kind.Signed(change), size) + 6f;
                    SiegeLabel(line, kind.Signed(change), size, change > 0f ? SiegeGreen : SiegeRed, TextAnchor.MiddleRight);
                }
                string text = lost ? kind.Name : $"{kind.Signed(gives)} {kind.Name}";
                int fits = size;
                while (fits > 9 && SiegeWidth(text, fits, false) > width - room) fits--;
                SiegeLabel(line, text, fits, lost ? SiegeMuted : SiegeText, TextAnchor.MiddleLeft, false);
            }
            return rows * row;
        }

        // There is only room for the numbers: what attribute points come to for this hero, what a critical hit is, and when more attack speed
        // would be wasted.
        void HintNumbers(SiegeItem item, SiegeHero hero)
        {
            string hint = "";
            foreach (SiegeStatKind kind in SiegeStatKind.All)
            {
                float points = kind.Attribute < 0 ? 0f : kind.Of(item.Stats);
                if (points > 0f) hint += $"{(hint == "" ? "" : ", ")}{kind.Amount(points)} {kind.Name}{(hint == "" ? " gives" : "")} {SiegeStatKind.Describe(SiegeAttributes.Worth(kind.Attribute, points, hero.Primary)).Replace(", ", " and ")}";
            }
            if (hero.AtMaxAttackSpeed && SiegeAttributes.Effects(item.Stats, hero.Primary).AttackSpeed > 0f)
                hint += $"{(hint == "" ? "" : ". ")}Attack speed is at its limit of +{Percent(SiegeHero.MaxAttackSpeed)}%";
            else if (item.Stats.CriticalChance > 0f) hint += $"{(hint == "" ? "" : ". ")}A critical LMB hit deals {Percent(SiegeHero.CriticalDamage - 1f)}% more damage";
            if (hint != "") shopHint = hint;
        }

        void DrawHelp(Rect r, string help)
        {
            string text = shopHint ?? help;
            int size = r.width < 900f ? 14 : 16;
            while (size > 11 && SiegeWidth(text, size, false) > r.width) size--;
            SiegeLabel(r, text, size, shopHint != null ? SiegeText : SiegeMuted, TextAnchor.MiddleCenter, false);
        }

        bool SellButton(Rect r, int place, SiegeItem item)
        {
            bool asking = confirmSell == place;
            return PanelButton(r, asking ? "CONFIRM" : $"SELL  {item.SellValue}", 16, asking ? Color.white : Gold);
        }

        // --- The character sheet --------------------------------------------------------------------------------------------------

        // Where each place sits round the hero, as (column, row): one side from the head down, the other the jewellery, what is
        // held and carried along the bottom, with the artefacts next to the weapon.
        static readonly Vector2Int[] SheetCells =
        {
            new Vector2Int(2, 3), new Vector2Int(0, 0), new Vector2Int(0, 1), new Vector2Int(0, 2), new Vector2Int(4, 0),
            new Vector2Int(4, 1), new Vector2Int(4, 2), new Vector2Int(0, 3), new Vector2Int(4, 3), new Vector2Int(1, 3), new Vector2Int(3, 3),
        };

        void DrawSheet(Rect p, SiegeGame game, SiegeHero hero)
        {
            DrawPanelHead(p, "INVENTORY", InventoryKey, hero);
            if (siegePanel != SiegePanel.Inventory) return;

            const float pad = 14f;
            float top = p.y + PanelHead + pad, height = p.yMax - pad - top;
            float left = Mathf.Round(p.width * 0.52f);
            const float bag = 78f;
            DrawWornFigure(new Rect(p.x + pad, top, left - pad * 1.5f, height - bag), hero);
            var strip = new Rect(p.x + pad, top + height - bag + 6f, left - pad * 1.5f, bag - 6f);
            float cell = Mathf.Min(strip.height - 19f, (strip.width - 25f) / SiegeInventory.BagSize), wide = SiegeInventory.BagSize * (cell + 5f) - 5f;
            SiegeLabel(new Rect(strip.x, strip.y - 2f, strip.width, 18f), $"BAG  {hero.Items.BagUsed}/{SiegeInventory.BagSize}", 13, Gold);
            DrawBag(new Rect(strip.center.x - wide * 0.5f, strip.y + 18f, cell, cell), 5f, hero);
            var side = new Rect(p.x + left + pad * 0.5f, top, p.width - left - pad * 1.5f, height);
            float table = DrawBonuses(side, hero);
            DrawSelected(new Rect(side.x, side.y + table + 12f, side.width, side.height - table - 12f), game, hero);
        }

        void DrawWornFigure(Rect area, SiegeHero hero)
        {
            Rect(area, new Color(0.075f, 0.08f, 0.11f, 1f));
            float row = area.height / 4f, column = Mathf.Min(160f, area.width * 0.31f);
            Texture figure = HeroFigure.Get(CharacterStats.Identify(hero.gameObject));
            var middle = new Rect(area.x + column, area.y + 8f, area.width - column * 2f, row * 3f - 12f);
            ItemPicture(middle, "alcove", Color.white);
            if (figure != null)
            {
                // Standing on the alcove's floor.
                float wide = Mathf.Min(middle.width * 0.94f, middle.height * 0.88f * figure.width / figure.height), high = wide * figure.height / figure.width;
                GUI.DrawTexture(new Rect(middle.center.x - wide * 0.5f, middle.yMax - middle.height * 0.07f - high, wide, high), figure);
            }

            for (int place = 0; place < SiegeInventory.Places.Length; place++)
            {
                Vector2Int at = SheetCells[place];
                // Five share the bottom row. On a narrow screen they need all of its width to be of any size.
                float step = (area.width - column) * 0.25f, wide = column;
                if (at.y == 3)
                {
                    if (step < 100f) step = area.width * 0.2f;
                    wide = step;
                }
                bool tight = wide < 100f;
                float cx = area.center.x + (at.x - 2) * step;
                var cell = new Rect(cx - wide * 0.5f, area.y + at.y * row, wide, row);
                float size = Mathf.Min(row - 66f, 96f, wide - 12f);
                var icon = new Rect(cx - size * 0.5f, cell.y + 24f, size, size);
                SiegeItem item = hero.Items.At(place);
                bool over = PanelLive && cell.Contains(Event.current.mousePosition);
                if (place == sheetPlace) Rect(new Rect(icon.x - 4f, icon.y - 4f, icon.width + 8f, icon.height + 8f), Gold);
                else if (over) Rect(new Rect(icon.x - 3f, icon.y - 3f, icon.width + 6f, icon.height + 6f), DarkGold);
                SiegeFit(new Rect(cell.x, cell.y + 3f, cell.width, 18f), SlotNames[(int)SiegeInventory.Places[place]], 13, SiegeMuted);
                ItemIcon(icon, item, SiegeInventory.Places[place]);
                string name = item != null ? item.Name : "Empty";
                Color tint = item != null ? TierColor(item) : SiegeMuted;
                // Where a name doesn't fit on one line it takes two.
                if (tight) SiegeParagraph(new Rect(cell.x + 1f, icon.yMax + 3f, cell.width - 2f, 34f), name, 14, 10, tint, TextAnchor.UpperCenter);
                else SiegeFit(new Rect(cell.x + 2f, icon.yMax + 4f, cell.width - 4f, 19f), name, 15, tint);
                if (item != null && !item.Artefact)
                    SiegeFit(new Rect(cell.x, icon.yMax + (tight ? 37f : 21f), cell.width, 16f), TierName(item), 12, SiegeMuted);
                if (over && item != null && Event.current.type == EventType.MouseDown && Event.current.button == 1)
                {
                    sheetPlace = place;
                    Event.current.Use();
                    AskToSwap(place);
                    return;
                }
                if (!PanelLive || !GUI.Button(cell, GUIContent.none, GUIStyle.none)) continue;
                sheetPlace = place;
                confirmSell = -1;
            }
        }

        // The level, and what levels and items add, apart and together. Returns the height it took.
        float DrawBonuses(Rect r, SiegeHero hero)
        {
            SiegeLabel(new Rect(r.x, r.y, r.width, 28f), $"LEVEL {hero.Level}", 23, Color.white, TextAnchor.MiddleLeft);
            string next = hero.Level >= SiegeLevels.MaxLevel ? "HIGHEST LEVEL" : $"{Percent(hero.LevelProgress)}% to level {hero.Level + 1}";
            SiegeLabel(new Rect(r.x, r.y, r.width, 28f), next, 15, SiegeMuted, TextAnchor.MiddleRight, false);
            SiegeBar(new Rect(r.x, r.y + 32f, r.width, 14f), hero.LevelProgress, new Color(0.35f, 0.55f, 0.9f), DarkGold);

            // Bought here as well as in the corner: the sheet is where they are weighed against equipment.
            float third = r.width / SiegeAttributes.Count;
            for (int i = 0; i < SiegeAttributes.Count; i++)
            {
                var cell = new Rect(r.x + i * third, r.y + 52f, third, 52f);
                var number = new Rect(cell.x, cell.y, Mathf.Min(cell.width, 110f), cell.height);
                DrawAttribute(number, hero, i);
                int worn = hero.ItemPoints(i);
                if (worn > 0) SiegeLabel(new Rect(number.x, number.y + 2f, number.width - 6f, 18f), $"+{worn} items", 13, SiegeGreen, TextAnchor.MiddleRight, false);
                int slot = SiegeAttributes.SlotOf(i);
                if (PanelLive && hero.CanLearn(slot) && GUI.Button(cell, GUIContent.none, GUIStyle.none)) hero.AskLearn(slot);
            }

            float column = r.width < 420f ? 66f : 84f, y = r.y + 106f;
            const float row = 20f;
            Cells(y, "BONUS", "LEVELS", "ITEMS", "TOTAL", 13, SiegeMuted, SiegeMuted, SiegeMuted);
            y += 24f;
            Rect(new Rect(r.x, y - 2f, r.width, 2f), DarkGold);
            SiegeStats levels = hero.Grown, items = SiegeAttributes.Effects(hero.Items.Total, hero.Primary);
            int size = r.width < 420f ? 15 : 16;
            for (int i = 0; i < SiegeStatKind.Bonuses.Count; i++, y += row)
            {
                SiegeStatKind kind = SiegeStatKind.Bonuses[i];
                if (i % 2 == 0) Rect(new Rect(r.x, y, r.width, row), new Color(1f, 1f, 1f, 0.03f));
                float level = kind.Of(levels), item = kind.Of(items), all = kind.Of(hero.Stats);
                string name = char.ToUpperInvariant(kind.Name[0]) + kind.Name.Substring(1);
                if (hero.AtMaxAttackSpeed && kind.Of(new SiegeStats { AttackSpeed = 1f }) > 0f) name += " (max)";
                Cells(y, name, Bonus(level), Bonus(item), Bonus(all), size,
                    SiegeText, SiegeStatKind.Nothing(item) ? SiegeMuted : SiegeGreen, SiegeStatKind.Nothing(all) ? SiegeMuted : Gold);

                // Sums, so tenths of a percent will do, and whole ones from a hundred on: the columns are narrow at 4:3.
                string Bonus(float value)
                {
                    float steps = Mathf.Abs(value) < 1f ? 1000f : 100f;
                    return SiegeStatKind.Nothing(value) ? "-" : kind.Signed(kind.Share ? Mathf.Round(value * steps) / steps : value);
                }
            }
            return y - r.y;

            void Cells(float at, string name, string a, string b, string c, int text, Color plain, Color middle, Color last)
            {
                SiegeLabel(new Rect(r.x + 6f, at, r.width - column * 3f, row), name, text, plain, TextAnchor.MiddleLeft, text < 15);
                SiegeLabel(new Rect(r.xMax - column * 3f, at, column - 6f, row), a, text, plain, TextAnchor.MiddleRight);
                SiegeLabel(new Rect(r.xMax - column * 2f, at, column - 6f, row), b, text, middle, TextAnchor.MiddleRight);
                SiegeLabel(new Rect(r.xMax - column, at, column - 6f, row), c, text, last, TextAnchor.MiddleRight);
            }
        }

        // The selected place: what it holds, what that is built into, and what can be done with it.
        void DrawSelected(Rect r, SiegeGame game, SiegeHero hero)
        {
            SiegeItem item = hero.Items.At(sheetPlace);
            bool bag = SiegeInventory.InBag(sheetPlace);
            Frame(r, new Color(0.08f, 0.085f, 0.11f, 1f), item != null ? Color.Lerp(Color.black, TierColor(item), 0.6f) : DarkGold, 2f);
            var icon = new Rect(r.x + 14f, r.y + 12f, 66f, 66f);
            if (item == null && bag) ItemPicture(icon, "back_empty", Color.white);
            SiegeItemSlot slot = item != null ? item.Slot : bag ? SiegeItemSlot.Trinket : SiegeInventory.Places[sheetPlace];
            if (item != null || !bag) ItemIcon(icon, item, slot);
            float x = icon.xMax + 14f, width = r.xMax - 14f - x;
            SiegeFit(new Rect(x, r.y + 12f, width, 30f), item != null ? item.Name : "Empty", 23, item != null ? TierColor(item) : SiegeMuted, TextAnchor.MiddleLeft);
            SiegeFit(new Rect(x, r.y + 44f, width, 20f), item == null && bag ? "BAG" : KindOf(slot, item) + (bag ? "   ·   IN YOUR BAG" : ""), 14, SiegeMuted, TextAnchor.MiddleLeft);

            var body = new Rect(r.x + 16f, icon.yMax + 8f, r.width - 32f, r.yMax - 58f - (icon.yMax + 8f));
            if (item == null)
            {
                SiegeParagraph(body, bag ? "Holds what you don't wear: parts, recipes and items to change to. Nothing in it counts, but parts combine from here as well."
                    : slot == SiegeItemSlot.Artefact && !SiegeRules.Duels
                    ? "Artefacts are only won in duels, and duels are off in this run."
                    : slot == SiegeItemSlot.Artefact
                    ? $"Won in a duel. Never sold. Each of the {SiegeEventTuning.Duels} duels of a run lets you choose one of three artefacts to fight for."
                    : "The merchant beside the shrine sells equipment for this place.", 18, 13, SiegeMuted);
                return;
            }
            if (item.Into.Count > 0 && !item.IsRecipe && body.height > 90f)
            {
                const float small = 26f;
                body.height -= small + 4f;
                SiegeItem go = null;
                DrawInto(new Rect(body.x, body.yMax + 4f, body.width, small), item, ref go);
            }
            body.yMin += DrawGains(new Rect(body.x, body.y, body.width, body.height * (item.Effect == "" ? 1f : 0.5f)), item.Stats, default, false, 24f, 16, item.Effect != "") + 4f;
            string text = item.IsRecipe ? Contents(item.Makes) : item.Effect;
            if (text != "") SiegeParagraph(body, text, 17, 10, SiegeText);

            var foot = new Rect(r.x + 12f, r.yMax - 48f, r.width - 24f, 36f);
            if (item.Artefact)
            {
                SiegeLabel(foot, "Won in a duel. Never sold", 15, SiegeMuted, TextAnchor.MiddleLeft, false);
                return;
            }
            float at = foot.x;
            if (!item.IsRecipe)
            {
                if (PanelButton(new Rect(at, foot.y, 104f, foot.height), bag ? "WEAR" : "TAKE OFF", 16, Gold)) AskToSwap(sheetPlace);
                at += 112f;
            }
            bool stall = game.Shop != null && game.Shop.InReach(hero.transform.position);
            if (stall)
            {
                if (SellButton(new Rect(at, foot.y, 104f, foot.height), sheetPlace, item)) AskToSell(sheetPlace);
                at += 112f;
            }
            var rest = new Rect(at, foot.y, foot.xMax - at, foot.height);
            if (shopNote != null && Time.time < shopNoteUntil) SiegeParagraph(rest, shopNote, 15, 10, shopNoteColor, TextAnchor.MiddleLeft);
            else if (!stall) SiegeParagraph(rest, $"Sells for {item.SellValue} gold at the merchant", 14, 10, SiegeMuted, TextAnchor.MiddleLeft);
        }

        static string Contents(SiegeItem item)
        {
            var names = new List<string>();
            foreach (int part in item.Parts) names.Add(SiegeItemCatalog.Get(part).Name);
            return $"{item.Name} is built from {string.Join(" and ", names)} with this recipe.";
        }
    }
}
