using System.Collections.Generic;
using Anathema.Abilities;
using Anathema.Combat;
using Anathema.Player;
using Anathema.Siege;
using UnityEngine;

namespace Anathema.Net
{
    // Siege: the equipment this player wears (on the HUD and as a character sheet), and the shop's panel. It only reads
    // SiegeHero; what a player wants goes to the server through SiegeSendBuy and SiegeSendSell, and nothing changes on screen
    // before the server's answer has changed the hero. The forge's tab is in NetGame.SiegeForgeUi.cs.
    public partial class NetGame
    {
        enum SiegePanel { None, Shop, Inventory }

        const KeyCode ShopKey = KeyCode.B, InventoryKey = KeyCode.I;
        const float AnswerWait = 1f;   // how long a purchase waits for the server before it counts as refused
        const float ConfirmTime = 3f;  // how long "press again" stands
        const float NoteTime = 3f;

        static readonly string[] SlotNames = { "WEAPON", "HELMET", "ARMOUR", "GLOVES", "NECKLACE", "RING", "TRINKET", "ARTEFACT" };
        static readonly string[] SlotPictures = { "weapon", "helmet", "armour", "gloves", "necklace", "ring", "trinket", "artefact" };

        // One tab per slot the merchant sells for, and one after them for what is made of the others. Nothing is ever sold for the
        // artefacts' places, so the forge's tab has their number: whatever goes through the tabs or a tab's places leaves them out.
        const SiegeItemSlot ForgeTab = SiegeItemSlot.Artefact;
        const int ShopTabs = 8;

        // The number row, as far as the fullest tab needs it.
        static readonly KeyCode[] WareKeys =
        {
            KeyCode.Alpha1, KeyCode.Alpha2, KeyCode.Alpha3, KeyCode.Alpha4, KeyCode.Alpha5, KeyCode.Alpha6, KeyCode.Alpha7,
            KeyCode.Alpha8, KeyCode.Alpha9, KeyCode.Alpha0, KeyCode.Minus, KeyCode.Equals,
        };
        const string WareKeyNames = "1234567890-=";

        SiegePanel siegePanel;
        SiegeItemSlot shopTab;
        int sheetPlace;                        // selected on the character sheet, an index into SiegeInventory.Places
        int confirmBuy = -1, confirmSell = -1; // asked once; the same again within ConfirmTime does it
        float confirmUntil;
        int[] wornBefore;                      // what was worn when the open question to the server was asked; null: none open
        SiegeHero wornBy;
        string wornNote;                       // what to say if the answer is yes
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
            if (Input.GetKeyDown(KeyCode.Q)) StepShopTab(-1);
            if (Input.GetKeyDown(KeyCode.E)) StepShopTab(1);
            for (int i = 0; i < WareKeys.Length; i++)
                if (Input.GetKeyDown(WareKeys[i]) || (i < 9 && Input.GetKeyDown(KeyCode.Keypad1 + i))) AskToBuy(i);
            return false;
        }

        void ToggleSiegePanel(SiegePanel panel)
        {
            bool open = siegePanel != panel;
            CloseSiegePanel();
            if (!open) return;
            siegePanel = panel;
            if (panel == SiegePanel.Shop) OpenShopTab((int)shopTab);
        }

        void CloseSiegePanel()
        {
            siegePanel = SiegePanel.None;
            confirmBuy = confirmSell = -1;
            shopNote = null;
        }

        void OpenShopTab(int tab)
        {
            shopTab = (SiegeItemSlot)((tab + ShopTabs) % ShopTabs);
            confirmBuy = confirmSell = -1;
            shelf.Clear();
            foreach (SiegeItem item in SiegeItemCatalog.All) if (item.Forged ? shopTab == ForgeTab && item.Tier == forgeTier : item.Slot == shopTab && !item.Artefact) shelf.Add(item);
        }

        // --- Buying and selling -----------------------------------------------------------------------------------------------

        void AskToBuy(int index)
        {
            SiegeHero hero = MySiegeHero;
            if (index >= shelf.Count || wornBefore != null || hero == null) return;
            SiegeItem item = shelf[index];
            // The first press on something to be forged shows its recipe.
            if (item.Forged && item != ForgePick)
            {
                ShowRecipe(item);
                return;
            }
            SiegeRefusal refusal = SiegeGame.Current.Shop.Check(hero, item.Id, out SiegeDeal deal);
            if (refusal != SiegeRefusal.None)
            {
                Note(RefusalText(refusal, item, deal, hero), SiegeRed);
                return;
            }
            // Taking something else off costs half its price, so it is asked twice. An upgrade loses nothing.
            if (deal.Replaces != null && !deal.Upgrade && !Confirmed(ref confirmBuy, item.Id))
            {
                Note($"Replaces your {deal.Replaces.Name} (+{deal.Replaces.SellValue} gold). Again to confirm.", Gold);
                return;
            }
            Asked(hero, item.Forged ? $"Forged {item.Name}" : deal.Upgrade ? $"Upgraded to {item.Name}" : $"Bought {item.Name}");
            SiegeSendBuy(item.Id);
        }

        void AskToSell(int place)
        {
            SiegeHero hero = MySiegeHero;
            if (wornBefore != null || hero == null || hero.Items.At(place) == null || hero.Items.At(place).Artefact) return;
            SiegeItem item = hero.Items.At(place);
            if (!Confirmed(ref confirmSell, place))
            {
                Note($"Sells {item.Name} for {item.SellValue} gold. Again to confirm.", Gold);
                return;
            }
            Asked(hero, $"Sold {item.Name} for {item.SellValue} gold");
            SiegeSendSell(place);
        }

        bool Confirmed(ref int asked, int what)
        {
            bool yes = asked == what && Time.time < confirmUntil;
            confirmBuy = confirmSell = -1;
            if (yes) return true;
            asked = what;
            confirmUntil = Time.time + ConfirmTime;
            return false;
        }

        void Asked(SiegeHero hero, string note)
        {
            wornBy = hero;
            wornBefore = hero.Items.ToArray();
            wornNote = note;
            answerBy = Time.time + AnswerWait;
        }

        // The answer is the hero itself, changed.
        void FollowPurchase()
        {
            if (Time.time >= confirmUntil) confirmBuy = confirmSell = -1;
            if (wornBefore == null) return;
            bool changed = false;
            if (wornBy != null)
                for (int i = 0; i < wornBefore.Length; i++)
                    changed |= wornBefore[i] != (wornBy.Items.At(i)?.Id ?? SiegeItemCatalog.None);
            if (!changed && Time.time < answerBy && wornBy != null) return;
            wornBefore = null;
            if (changed) Sfx.Play(Sfx.HitMarker, 0.5f, 1.25f, 1.35f);
            if (siegePanel != SiegePanel.None) Note(changed ? wornNote : "The merchant did not accept that", changed ? SiegeGreen : SiegeRed);
        }

        void Note(string text, Color color)
        {
            shopNote = text;
            shopNoteColor = color;
            shopNoteUntil = Time.time + NoteTime;
        }

        static string RefusalText(SiegeRefusal refusal, SiegeItem item, in SiegeDeal deal, SiegeHero hero)
        {
            switch (refusal)
            {
                case SiegeRefusal.TooPoor: return $"{item.Name} costs {deal.Cost - hero.Gold} gold more than you have";
                case SiegeRefusal.AlreadyWorn: return $"You already wear {item.Name}";
                case SiegeRefusal.BetterWorn: return $"You wear a higher tier of {item.Name}";
                case SiegeRefusal.Included: return $"Your {hero.Items.At(deal.Place).Name} already includes {item.Name}";
                case SiegeRefusal.UniqueWorn: return $"Only one unique item can be worn. Sell your {hero.Items.At(deal.Place).Name} first";
                case SiegeRefusal.Locked: return $"{item.Name} can be forged once {LockedUntil(item)}";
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

        // An item in its tier's frame, or the outline of what goes in an empty place.
        void ItemIcon(Rect r, SiegeItem item, SiegeItemSlot slot, float alpha = 1f)
        {
            string tier = item == null ? "empty" : item.Artefact ? "artefact" : item.Forged ? "forged" + item.Tier : slot == SiegeItemSlot.Trinket ? "trinket" : item.Tier.ToString();
            float inset = r.width * (item == null ? 0.2f : 0.1f);
            var white = new Color(1f, 1f, 1f, alpha);
            ItemPicture(r, "back_" + tier, white);
            ItemPicture(new Rect(r.x + inset, r.y + inset, r.width - inset * 2f, r.height - inset * 2f),
                item == null ? "slot_" + SlotPictures[(int)slot] : item.Line, item == null ? new Color(1f, 1f, 1f, 0.22f * alpha) : white);
            ItemPicture(r, "frame_" + tier, white);
        }

        // By the tier of the recipe; the first is nobody's.
        static readonly Color[] ForgeColors = { Color.white, new Color(0.74f, 0.86f, 0.44f), new Color(0.47f, 0.68f, 1f), new Color(0.4f, 0.93f, 0.95f), new Color(1f, 0.52f, 0.3f) };
        static readonly Color GoldText = new Color(1f, 0.85f, 0.42f);

        static readonly Color ArtefactColor = new Color(1f, 0.68f, 0.73f); // nothing else a hero wears is rose

        static Color TierColor(SiegeItem item) => item.Artefact ? ArtefactColor : item.Forged ? ForgeColors[item.Tier] : item.Slot == SiegeItemSlot.Trinket ? new Color(0.78f, 0.62f, 1f)
            : item.Tier == 1 ? new Color(0.87f, 0.64f, 0.44f) : item.Tier == 2 ? new Color(0.75f, 0.85f, 0.97f) : new Color(1f, 0.82f, 0.4f);

        // "WEAPON · TIER 2", or only the slot when that says it all.
        static string KindOf(SiegeItemSlot slot, SiegeItem item) => slot == SiegeItemSlot.Artefact ? SiegeRules.Duels ? "ARTEFACT, WON IN A DUEL" : "ARTEFACT, NONE WITHOUT DUELS" :
            SlotNames[(int)slot] + (item == null || (slot == SiegeItemSlot.Trinket && !item.Forged) ? "" : "   ·   " + TierName(item).ToUpperInvariant());

        static string TierName(SiegeItem item) => item.Artefact ? "Artefact" : item.Unique ? "Unique" : item.Forged ? "Forged tier " + item.Tier : item.Slot == SiegeItemSlot.Trinket ? "Trinket" : "Tier " + item.Tier;

        // A coin and an amount, starting at the left of the rect; below zero it is what the player gets back. Returns its width.
        float Coins(Rect r, int amount, int size, Color color)
        {
            float coin = size * 1.15f;
            ItemPicture(new Rect(r.x, r.y + (r.height - coin) * 0.5f, coin, coin), "gold", Color.white);
            string text = (amount < 0 ? "+" : "") + Mathf.Abs(amount).ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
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
                if (game.Stage == SiegeStage.Wave || game.Stage == SiegeStage.Event || !SiegeShop.Worthwhile(hero)) return;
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
            var tip = new Rect(x - 12f - 330f, Cell(hovered).y, 330f, worn == null ? 74f : worn.Artefact ? 264f : worn.Forged && worn.Effect != "" ? 236f : 176f);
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
        bool PanelLive => GUI.enabled && !menuOpen && wornBefore == null;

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

        // --- The shop -----------------------------------------------------------------------------------------------------------

        void DrawShopPanel(Rect p, SiegeGame game, SiegeHero hero)
        {
            DrawPanelHead(p, "MERCHANT", ShopKey, hero);
            if (siegePanel != SiegePanel.Shop) return; // closed by the button just now

            bool narrow = p.width < 1000f;
            float tabs = narrow ? 152f : 196f;
            const float foot = 108f, pad = 14f;
            float top = p.y + PanelHead + pad, bottom = p.yMax - foot;
            shopHint = null;
            DrawShopTabs(new Rect(p.x + pad, top, tabs, bottom - top), hero);
            var ware = new Rect(p.x + pad * 2f + tabs, top, p.width - pad * 3f - tabs, bottom - top);
            if (shopTab == ForgeTab) DrawForge(ware, game, hero, narrow);
            else DrawShelf(ware, game, hero, narrow);
            DrawShopFoot(new Rect(p.x + pad, bottom + 6f, p.width - pad * 2f, foot - pad - 2f), hero);
        }

        void DrawShopTabs(Rect area, SiegeHero hero)
        {
            const float gap = 6f;
            float height = (area.height - gap * (ShopTabs - 1)) / ShopTabs;
            for (int i = 0; i < ShopTabs; i++)
            {
                var slot = (SiegeItemSlot)i;
                var r = new Rect(area.x, area.y + i * (height + gap), area.width, height);
                bool open = slot == shopTab, over = PanelLive && r.Contains(Event.current.mousePosition);
                Frame(r, open ? new Color(0.20f, 0.16f, 0.09f, 1f) : over ? new Color(0.13f, 0.13f, 0.15f, 1f) : new Color(0.08f, 0.085f, 0.11f, 1f), open ? Gold : DarkGold, 2f);
                float icon = height - 16f, x = r.x + 8f;
                // Two rings and two trinkets are worn: both show, side by side.
                bool pair = slot == SiegeItemSlot.Ring || slot == SiegeItemSlot.Trinket;
                if (pair) icon = Mathf.Min(icon, 36f);
                for (int place = 0; place < SiegeInventory.Places.Length; place++)
                {
                    if (SiegeInventory.Places[place] != slot || slot == ForgeTab) continue;
                    ItemIcon(new Rect(x, r.y + (r.height - icon) * 0.5f, icon, icon), hero.Items.At(place), slot);
                    x += icon + (pair ? 3f : 0f);
                }
                bool forge = slot == ForgeTab;
                if (forge)
                {
                    var anvil = new Rect(x, r.y + (r.height - icon) * 0.5f, icon, icon);
                    ItemPicture(anvil, "back_forged3", Color.white);
                    ItemPicture(new Rect(anvil.x + icon * 0.12f, anvil.y + icon * 0.12f, icon * 0.76f, icon * 0.76f), "forge", Color.white);
                    ItemPicture(anvil, "frame_forged3", Color.white);
                    x += icon;
                }
                x += pair ? 4f : 8f;
                SiegeFit(new Rect(x, r.y, r.xMax - x - 6f, r.height), forge ? "FORGE" : SlotNames[i] + (pair ? "S" : ""), 17,
                    open ? Color.white : forge ? ForgeColors[3] : SiegeText, TextAnchor.MiddleLeft);
                if (PanelLive && GUI.Button(r, GUIContent.none, GUIStyle.none)) OpenShopTab(i);
            }
        }

        // One row per line and one column per tier; trinkets, which are all sentences, in two wide columns.
        void DrawShelf(Rect area, SiegeGame game, SiegeHero hero, bool narrow)
        {
            const float gap = 10f;
            bool trinkets = shopTab == SiegeItemSlot.Trinket;
            int columns = trinkets ? 2 : 3, rows = (shelf.Count + columns - 1) / columns;
            float width = (area.width - gap * (columns - 1)) / columns, height = (area.height - gap * (rows - 1)) / rows;
            SiegeItem asked = null;
            for (int i = 0; i < shelf.Count; i++)
                asked = DrawWare(new Rect(area.x + i % columns * (width + gap), area.y + i / columns * (height + gap), width, height), i, game, hero, narrow) ?? asked;
            if (asked != null) ShowRecipe(asked);
        }

        // Returns the recipe whose picture on this card was clicked, if one was.
        SiegeItem DrawWare(Rect r, int index, SiegeGame game, SiegeHero hero, bool narrow)
        {
            SiegeItem item = shelf[index];
            SiegeRefusal refusal = game.Shop.Check(hero, item.Id, out SiegeDeal deal);
            bool worn = hero.Items.Wears(item.Id), sold = deal.Refusal == SiegeRefusal.None;
            bool asking = confirmBuy == item.Id, over = PanelLive && r.Contains(Event.current.mousePosition);
            if (over) HintNumbers(item, hero);
            Color tint = TierColor(item);
            Color edge = asking ? Color.Lerp(Gold, Color.white, SiegePulse(8f)) : worn ? SiegeGreen : over && sold ? tint : new Color(tint.r * 0.42f, tint.g * 0.42f, tint.b * 0.42f);
            Frame(r, over && sold ? new Color(0.13f, 0.14f, 0.19f, 1f) : new Color(0.085f, 0.09f, 0.125f, 1f), edge, asking || worn ? 3f : 2f);

            bool trinket = item.Slot == SiegeItemSlot.Trinket, tall = r.height > 220f;
            const float pad = 11f, foot = 32f;
            float icon = trinket ? Mathf.Min(66f, r.height - 58f) : tall ? (narrow ? 66f : 100f) : 56f;
            // Something better of its kind is worn: nothing to buy here.
            float alpha = sold || worn ? 1f : 0.4f;
            ItemIcon(new Rect(r.x + pad, r.y + pad, icon, icon), item, item.Slot, alpha);
            float textX = r.x + pad + icon + 10f, textWidth = r.xMax - pad - textX;
            Color nameTint = tint;
            nameTint.a = alpha;

            if (trinket)
            {
                SiegeLabel(new Rect(textX, r.y + 7f, textWidth, 24f), item.Name, narrow ? 17 : 19, nameTint, TextAnchor.MiddleLeft);
                SiegeParagraph(new Rect(textX, r.y + 32f, textWidth, r.height - 32f - foot), item.Description, 16, 12, SiegeText);
            }
            else
            {
                int size = narrow ? 16 : tall ? 23 : 19;
                float title = Mathf.Max(38f, tall ? icon - 40f : 0f), under = r.y + pad + (tall && !narrow ? 10f : -2f);
                string name = SiegeWidth(item.Name, size) > textWidth ? item.Name.Replace(' ', '\n') : item.Name;
                SiegeLabel(new Rect(textX, under, textWidth, title), name, size, nameTint, TextAnchor.MiddleLeft);
                SiegeFit(new Rect(textX, under + title + 1f, textWidth, 18f), TierName(item) + (worn && sold ? "  ·  WORN" : ""), 14,
                    worn && sold ? SiegeGreen : new Color(SiegeMuted.r, SiegeMuted.g, SiegeMuted.b, alpha), TextAnchor.MiddleLeft);
                DrawGains(new Rect(r.x + pad, r.y + pad + icon + 8f, r.width - pad * 2f, r.yMax - foot - (r.y + pad + icon + 8f)), item.Stats, hero.Items.Loses(deal),
                    deal.Replaces != null, alpha, narrow ? 19f : tall ? 29f : 23f, narrow ? 13 : tall ? 19 : 16);
            }

            // The price: what it costs this hero, after what comes off.
            var bottom = new Rect(r.x + 3f, r.yMax - foot, r.width - 6f, foot - 3f);
            Rect(bottom, new Color(0f, 0f, 0f, 0.35f));
            var line = new Rect(bottom.x + pad - 3f, bottom.y, bottom.width - pad * 2f + 6f, bottom.height);
            float after = line.x;
            if (sold)
            {
                bool poor = refusal == SiegeRefusal.TooPoor;
                after += Coins(line, deal.Cost, narrow ? 17 : 19, poor ? SiegeRed : deal.Cost < 0 ? SiegeGreen : GoldText) + (narrow ? 5f : 10f);
            }
            string mark = asking ? "CONFIRM" : !sold ? (worn ? "WORN" : deal.Refusal == SiegeRefusal.Included ? "INCLUDED" : "") : deal.Upgrade ? "UPGRADE" : deal.Replaces != null ? $"trade-in {deal.Back}" : "";
            const float keyWidth = 30f, into = 27f;
            // What it goes into, as far as there is room.
            SiegeItem asked = null;
            float right = line.xMax - keyWidth;
            for (int i = 0; i < item.Into.Count && i < (narrow ? 1 : 3); i++)
            {
                SiegeItem forged = item.Into[i];
                right -= into;
                var small = new Rect(right, line.y + (line.height - into) * 0.5f, into, into);
                ItemIcon(small, forged, forged.Slot, alpha);
                right -= 3f;
                if (PanelLive && small.Contains(Event.current.mousePosition)) shopHint = $"Goes into {forged.Name}. Click to see its recipe";
                if (PanelLive && GUI.Button(small, GUIContent.none, GUIStyle.none)) asked = forged;
            }
            // On a narrow screen the word alone has to do.
            if (sold && !asking && deal.Replaces != null && !deal.Upgrade && SiegeWidth(mark, 10) > right - after) mark = "trade-in";
            SiegeFit(new Rect(after, line.y, right - after, line.height), mark, 14, asking ? Color.white : deal.Upgrade || !sold ? SiegeGreen : SiegeMuted, TextAnchor.MiddleLeft);
            if (sold) SiegeLabel(line, $"[{WareKeyNames[index]}]", 16, over ? Color.white : SiegeMuted, TextAnchor.MiddleRight);
            if (PanelLive && GUI.Button(r, GUIContent.none, GUIStyle.none)) AskToBuy(index);
            return asked;
        }

        // What an item gives, one line each, then what only the items it takes off gave. In green and red what changes, if
        // anything comes off. Returns the height it took.
        float DrawGains(Rect area, SiegeStats all, SiegeStats before, bool compare, float alpha, float row, int size)
        {
            int lines = 0;
            foreach (SiegeStatKind kind in SiegeStatKind.All)
                if (!SiegeStatKind.Nothing(kind.Of(all)) || !SiegeStatKind.Nothing(kind.Of(before))) lines++;
            if (lines == 0) return 0f;
            row = Mathf.Min(row, area.height / lines);
            size = Mathf.Min(size, Mathf.FloorToInt(row * 0.8f));
            float y = area.y;
            for (int i = 0; i < SiegeStatKind.All.Count * 2; i++)
            {
                SiegeStatKind kind = SiegeStatKind.All[i % SiegeStatKind.All.Count];
                float gives = kind.Of(all), had = kind.Of(before);
                bool lost = i >= SiegeStatKind.All.Count;
                if (SiegeStatKind.Nothing(gives) != lost || (lost && SiegeStatKind.Nothing(had))) continue;
                var line = new Rect(area.x, y, area.width, row);
                y += row;
                Color text = lost ? SiegeMuted : SiegeText;
                text.a = alpha;
                SiegeLabel(line, lost ? kind.Name : $"{kind.Signed(gives)} {kind.Name}", size, text, TextAnchor.MiddleLeft, false);
                float change = gives - had;
                if (!compare || SiegeStatKind.Nothing(change)) continue;
                SiegeLabel(line, kind.Signed(change), size, change > 0f ? SiegeGreen : SiegeRed, TextAnchor.MiddleRight);
            }
            return y - area.y;
        }

        // What is worn in the open tab's slot, with what it sells for.
        void DrawShopFoot(Rect r, SiegeHero hero)
        {
            Rect(new Rect(r.x, r.y - 4f, r.width, 2f), DarkGold);
            if (shopTab == ForgeTab)
            {
                DrawForgeFoot(r);
                return;
            }
            int count = 0;
            foreach (SiegeItemSlot slot in SiegeInventory.Places) if (slot == shopTab) count++;
            const float gap = 12f, height = 62f;
            float width = count == 1 ? Mathf.Min(r.width, 640f) : (r.width - gap) * 0.5f, x = r.x;
            for (int place = 0; place < SiegeInventory.Places.Length; place++)
            {
                if (SiegeInventory.Places[place] != shopTab) continue;
                DrawWornRow(new Rect(x, r.y + 4f, width, height), place, hero);
                x += width + gap;
            }
            DrawNote(new Rect(r.x, r.y + height + 5f, r.width, 24f));
            if (shopNote != null && Time.time < shopNoteUntil) return;
            DrawHelp(new Rect(r.x, r.y + height + 5f, r.width, 24f),
                $"Q / E  change slot      1 - {shelf.Count}  buy      Selling returns {Percent(SiegeItemCatalog.SellShare)}%, upgrading costs the difference");
        }

        // The cards only have room for the numbers: what attribute points come to for this hero, what a critical hit is, and when more attack speed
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

        void DrawWornRow(Rect r, int place, SiegeHero hero)
        {
            SiegeItem item = hero.Items.At(place);
            Rect(r, new Color(0.08f, 0.085f, 0.11f, 1f));
            var icon = new Rect(r.x + 5f, r.y + 5f, r.height - 10f, r.height - 10f);
            ItemIcon(icon, item, shopTab);
            const float sell = 100f;
            float x = icon.xMax + 10f, width = r.xMax - x - (item != null ? sell + 14f : 8f);
            SiegeLabel(new Rect(x, r.y + (item != null ? 6f : 20f), width, 22f), item != null ? item.Name : "Nothing worn", 17, item != null ? TierColor(item) : SiegeMuted, TextAnchor.MiddleLeft);
            if (item == null) return;
            // A trinket's sentence is on its card, right above; a forged item's is too long for here.
            if (item.Slot != SiegeItemSlot.Trinket) SiegeParagraph(new Rect(x, r.y + 27f, width, r.height - 28f), SiegeStatKind.Describe(item.Stats, true) + ".", 14, 11, SiegeText);
            else SiegeLabel(new Rect(x, r.y + 28f, width, 22f), TierName(item), 14, SiegeMuted, TextAnchor.MiddleLeft, false);
            if (SellButton(new Rect(r.xMax - sell - 7f, r.y + 12f, sell, r.height - 24f), place, item)) AskToSell(place);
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
            DrawWornFigure(new Rect(p.x + pad, top, left - pad * 1.5f, height), hero);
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
                if (item != null && (item.Forged || (item.Slot != SiegeItemSlot.Trinket && !item.Artefact)))
                    SiegeFit(new Rect(cell.x, icon.yMax + (tight ? 37f : 21f), cell.width, 16f), TierName(item), 12, SiegeMuted);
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

        // The selected place: what is worn there, what comes after it, and at the stall a button to sell it.
        void DrawSelected(Rect r, SiegeGame game, SiegeHero hero)
        {
            SiegeItem item = hero.Items.At(sheetPlace);
            SiegeItemSlot slot = SiegeInventory.Places[sheetPlace];
            Frame(r, new Color(0.08f, 0.085f, 0.11f, 1f), item != null ? Color.Lerp(Color.black, TierColor(item), 0.6f) : DarkGold, 2f);
            var icon = new Rect(r.x + 14f, r.y + 14f, 74f, 74f);
            ItemIcon(icon, item, slot);
            float x = icon.xMax + 14f, width = r.xMax - 14f - x;
            SiegeLabel(new Rect(x, r.y + 16f, width, 30f), item != null ? item.Name : "Empty", 23, item != null ? TierColor(item) : SiegeMuted, TextAnchor.MiddleLeft);
            SiegeLabel(new Rect(x, r.y + 48f, width, 20f), KindOf(slot, item), 14, SiegeMuted, TextAnchor.MiddleLeft);

            var body = new Rect(r.x + 16f, icon.yMax + 12f, r.width - 32f, r.yMax - 62f - (icon.yMax + 12f));
            if (item == null)
            {
                SiegeParagraph(body, slot == SiegeItemSlot.Artefact && !SiegeRules.Duels
                    ? "Artefacts are only won in duels, and duels are off in this run."
                    : slot == SiegeItemSlot.Artefact
                    ? $"Won in a duel. Never sold. Each of the {SiegeEventTuning.Duels} duels of a run lets you choose one of three artefacts to fight for."
                    : "The merchant beside the shrine sells equipment for this place.", 18, 14, SiegeMuted);
                return;
            }
            SiegeItem next = SiegeItemCatalog.Get(item.Id + 1);
            if (next != null && next.Line != item.Line) next = null;
            // What it goes into, along the bottom.
            if (item.Into.Count > 0)
            {
                const float small = 30f;
                body.height -= small + 4f;
                DrawInto(new Rect(body.x, body.yMax + 4f, body.width, small), item, "Goes into", body.width < 420f ? 2 : 3);
            }
            if (slot != SiegeItemSlot.Trinket) body.yMin = DrawTiers(body, item, next) + 6f;
            if (item.Effect != "") SiegeParagraph(body, item.Effect, 18, 12, SiegeText);

            var foot = new Rect(r.x + 14f, r.yMax - 52f, r.width - 28f, 38f);
            if (item.Artefact) SiegeLabel(foot, "Won in a duel. Never sold", 15, SiegeMuted, TextAnchor.MiddleLeft, false);
            else if (game.Shop != null && game.Shop.InReach(hero.transform.position))
            {
                if (SellButton(new Rect(foot.x, foot.y, 130f, foot.height), sheetPlace, item)) AskToSell(sheetPlace);
                if (shopNote == null || Time.time >= shopNoteUntil) return;
                SiegeParagraph(new Rect(foot.x + 142f, foot.y, foot.width - 142f, foot.height), shopNote, 15, 11, shopNoteColor, TextAnchor.MiddleLeft);
            }
            else SiegeLabel(foot, $"Sells for {item.SellValue} gold at the merchant", 15, SiegeMuted, TextAnchor.MiddleLeft, false);
        }

        // What an item gives now, and beside it what its next tier would. Returns where it ends.
        float DrawTiers(Rect r, SiegeItem item, SiegeItem next)
        {
            // Closer together where there are many, or nothing would be left for what the item does.
            int lines = 0;
            foreach (SiegeStatKind kind in SiegeStatKind.All) if (!SiegeStatKind.Nothing(kind.Of(item.Stats))) lines++;
            float row = lines > 5 ? 19f : lines > 4 ? 21f : 26f;
            float column = Mathf.Min(200f, r.width * 0.46f), y = r.y + (next != null ? 28f : 0f);
            var right = new Rect(r.xMax - column, r.y, column, 22f);
            if (next != null)
            {
                SiegeFit(right, next.Name, 15, TierColor(next), TextAnchor.MiddleRight);
                Rect(new Rect(r.x, r.y + 24f, r.width, 1f), DarkGold);
            }
            foreach (SiegeStatKind kind in SiegeStatKind.All)
            {
                if (SiegeStatKind.Nothing(kind.Of(item.Stats))) continue;
                SiegeLabel(new Rect(r.x, y, r.width, row), $"{kind.Signed(kind.Of(item.Stats))} {kind.Name}", 17, SiegeText, TextAnchor.MiddleLeft, false);
                if (next != null) SiegeLabel(new Rect(right.x, y, column, row), kind.Signed(kind.Of(next.Stats)), 17, SiegeGreen, TextAnchor.MiddleRight);
                y += row;
            }
            if (next == null || y + row > r.yMax + 6f) return y;
            string cost = (next.Price - item.Price).ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
            Coins(new Rect(r.xMax - SiegeWidth(cost, 17) - 17f * 1.15f - 6f, y + 2f, 120f, row), next.Price - item.Price, 17, new Color(1f, 0.85f, 0.42f));
            SiegeLabel(new Rect(r.x, y + 2f, r.width, row), "Upgrade", 15, SiegeMuted, TextAnchor.MiddleLeft, false);
            return y + row;
        }
    }
}
