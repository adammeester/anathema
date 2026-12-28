using System.Collections.Generic;
using Anathema.Combat;
using Anathema.Siege;
using UnityEngine;

namespace Anathema.Net
{
    // Where the account's currency is spent: a champion's passives, unlocked for that champion alone, and which of them
    // they start a Siege run with. Opened from the main menu, or from champion select on the champion chosen there.
    public partial class NetGame
    {
        const float UnlockConfirmTime = 4f; // how long "click again" stands: an unlock can't be taken back

        static readonly Color PassiveLocked = new Color(0.25f, 0.24f, 0.22f);

        int passivesOf = -1;       // whose are shown, an index into the roster
        int askedPassive = -1;     // clicked once
        float askedUntil;

        // --- The ways in ----------------------------------------------------------------------------------------------------

        // Main menu, under the account's badge.
        void DrawPassivesMenuButton(float w)
        {
            float width = Mathf.Min(400f, w * 0.5f - 405f); // the badge's: a narrow screen's corner has the game's name reaching into it
            if (GUI.Button(new Rect(w - 30f - width, 132f, width, 52f), "CHAMPION PASSIVES", PassiveButton)) OpenPassives(passivesOf >= 0 ? passivesOf : myCharacter);
        }

        // Champion select during Siege, where the arena modes show VIEW ALL UPGRADES. `r` is that button's place.
        void DrawPassivesLobbyButton(Rect r, string champion)
        {
            int count = SiegePassiveCatalog.Loadout(champion).Length;
            if (GUI.Button(r, $"PASSIVES   {count} / {SiegePassiveCatalog.MaxEquipped}", PassiveButton)) OpenPassives(myCharacter);
        }

        void OpenPassives(int character)
        {
            passivesOf = Mathf.Clamp(character, 0, CharacterSelectView.Roster.Length - 1);
            askedPassive = -1;
            siegeScreen = SiegeScreen.Passives;
        }

        GUIStyle passiveButton;
        GUIStyle PassiveButton => passiveButton ?? (passiveButton = new GUIStyle(button) { fontSize = 22 });

        // --- The screen -----------------------------------------------------------------------------------------------------

        void DrawPassivesScreen(float w, float h)
        {
            var roster = CharacterSelectView.Roster;
            passivesOf = Mathf.Clamp(passivesOf, 0, roster.Length - 1);
            if (Time.time >= askedUntil) askedPassive = -1;

            float width = Mathf.Min(1560f, w - 48f);
            var panel = new Rect((w - width) * 0.5f, 36f, width, h - 72f);
            Frame(panel, Panel, DarkGold);
            SiegeLabel(new Rect(panel.x, panel.y + 14f, panel.width, 52f), "CHAMPION PASSIVES", 42, Gold);
            SiegeLabel(new Rect(panel.x, panel.y + 66f, panel.width, 28f), $"A champion starts every Siege run with up to {SiegePassiveCatalog.MaxEquipped} passives equipped here", 20, SiegeMuted, TextAnchor.MiddleCenter, false);

            var purse = new Rect(panel.xMax - 254f, panel.y + 22f, 230f, 62f);
            Frame(purse, new Color(0.09f, 0.08f, 0.06f, 1f), Gold, 2f);
            SiegeLabel(new Rect(purse.x + 16f, purse.y, 100f, purse.height), PlayerAccount.Currency.ToUpperInvariant(), 19, SiegeMuted, TextAnchor.MiddleLeft);
            SiegeLabel(new Rect(purse.x, purse.y, purse.width - 16f, purse.height), PlayerAccount.Balance.ToString(), 32, Gold, TextAnchor.MiddleRight);
            Rect(new Rect(panel.x + 24f, panel.y + 104f, panel.width - 48f, 2f), DarkGold);

            var list = new Rect(panel.x + 24f, panel.y + 120f, 312f, panel.height - 120f - 92f);
            DrawPassiveChampions(list);
            DrawChampionPassives(new Rect(list.xMax + 20f, list.y, panel.xMax - 24f - list.xMax - 20f, list.height), roster[passivesOf]);

            bool fromLobby = phase == Phase.Lobby;
            if (GUI.Button(new Rect(panel.center.x - 170f, panel.yMax - 74f, 340f, 56f), fromLobby ? "BACK TO CHAMPIONS" : "BACK", button)) siegeScreen = SiegeScreen.None;
            if (fromLobby)
                SiegeLabel(new Rect(panel.x + 24f, panel.yMax - 74f, panel.center.x - 200f - panel.x, 56f), "Changes count from the next run on", 18, SiegeMuted, TextAnchor.MiddleLeft, false);
        }

        // Every champion, with how many of their passives are unlocked and a mark for each one equipped.
        void DrawPassiveChampions(Rect area)
        {
            var roster = CharacterSelectView.Roster;
            float row = Mathf.Min(74f, area.height / roster.Length);
            for (int i = 0; i < roster.Length; i++)
            {
                var info = roster[i];
                string key = UpgradeKey(info);
                var r = new Rect(area.x, area.y + i * row, area.width, row - 6f);
                bool shown = i == passivesOf, over = GUI.enabled && r.Contains(Event.current.mousePosition);
                Rect(r, shown ? Gold : over ? DarkGold : new Color(0.2f, 0.18f, 0.14f));
                Rect(new Rect(r.x + 2f, r.y + 2f, r.width - 4f, r.height - 4f), shown ? new Color(0.17f, 0.14f, 0.08f, 1f) : new Color(0.07f, 0.075f, 0.1f, 1f));
                Rect(new Rect(r.x + 2f, r.y + 2f, 5f, r.height - 4f), info.accent);

                SiegeFit(new Rect(r.x + 18f, r.y + 5f, r.width - 30f, r.height * 0.5f), info.name, 20, shown ? Color.white : SiegeText, TextAnchor.MiddleLeft);
                int owned = 0;
                foreach (SiegePassive p in SiegePassiveCatalog.For(key)) if (PlayerAccount.Owns(key, p.Id)) owned++;
                SiegeLabel(new Rect(r.x + 18f, r.y + r.height * 0.5f, 170f, r.height * 0.42f), $"{owned} / {SiegePassiveCatalog.PerChampion} unlocked", 15, owned > 0 ? SiegeText : SiegeMuted, TextAnchor.MiddleLeft, false);
                int equipped = SiegePassiveCatalog.Loadout(key).Length;
                for (int mark = 0; mark < SiegePassiveCatalog.MaxEquipped; mark++)
                    Rect(new Rect(r.xMax - 14f - (SiegePassiveCatalog.MaxEquipped - mark) * 20f, r.y + r.height * 0.66f, 14f, 7f), mark < equipped ? Gold : PassiveLocked);

                if (!GUI.Button(r, GUIContent.none, GUIStyle.none) || shown) continue;
                passivesOf = i;
                askedPassive = -1;
            }
        }

        void DrawChampionPassives(Rect area, CharacterSelectView.CharacterInfo info)
        {
            string key = UpgradeKey(info);
            int[] loadout = SiegePassiveCatalog.Loadout(key);

            // Who this is for, and that nothing here is shared with the others.
            const float headH = 118f;
            var head = new Rect(area.x, area.y, area.width, headH);
            Rect(head, new Color(0.09f, 0.095f, 0.125f, 1f));
            Rect(new Rect(head.x, head.y, head.width, 5f), info.accent);
            // Head and shoulders of the full figure.
            Texture figure = HeroFigure.Get(key);
            float textX = head.x + 20f;
            if (figure != null)
            {
                const float size = headH - 5f;
                GUI.DrawTextureWithTexCoords(new Rect(head.x + 10f, head.y + 5f, size, size), figure, new Rect(0.12f, 0.56f, 0.76f, 0.76f * HeroFigure.Width / HeroFigure.Height));
                textX += size + 4f;
            }
            SiegeLabel(new Rect(textX, head.y + 12f, head.width * 0.5f, 42f), info.name, 32, Color.white, TextAnchor.MiddleLeft);
            float slotsW = Mathf.Min(270f, head.width * 0.32f);
            SiegeParagraph(new Rect(textX, head.y + 56f, head.xMax - slotsW - 24f - textX, 54f),
                $"{PlayerAccount.Currency} spent here unlock a passive for this champion only. Every other champion unlocks their own.", 20, 15, SiegeText);

            var slots = new Rect(head.xMax - slotsW - 14f, head.y + 14f, slotsW, headH - 22f);
            SiegeLabel(new Rect(slots.x, slots.y, slots.width, 24f), $"EQUIPPED   {loadout.Length} / {SiegePassiveCatalog.MaxEquipped}", 17, Gold, TextAnchor.MiddleLeft);
            for (int i = 0; i < SiegePassiveCatalog.MaxEquipped; i++)
            {
                var s = new Rect(slots.x, slots.y + 26f + i * 24f, slots.width, 21f);
                SiegePassive p = i < loadout.Length ? SiegePassiveCatalog.Get(loadout[i]) : null;
                Rect(s, new Color(0.05f, 0.055f, 0.08f, 1f));
                Rect(new Rect(s.x, s.y, 4f, s.height), p != null ? p.Tint : PassiveLocked);
                SiegeLabel(new Rect(s.x + 12f, s.y, s.width - 16f, s.height), p != null ? p.Name : "Empty", 15, p != null ? Color.white : SiegeMuted, TextAnchor.MiddleLeft, p != null);
            }

            // Three across, two down: the champion's own two come first.
            const float gap = 14f;
            List<SiegePassive> passives = SiegePassiveCatalog.For(key);
            float top = head.yMax + gap, cardW = (area.width - gap * 2f) / 3f, cardH = (area.yMax - top - gap) * 0.5f;
            for (int i = 0; i < passives.Count; i++)
                DrawPassiveCard(new Rect(area.x + i % 3 * (cardW + gap), top + i / 3 * (cardH + gap), cardW, cardH), key, info, passives[i], loadout);
        }

        void DrawPassiveCard(Rect r, string champion, CharacterSelectView.CharacterInfo info, SiegePassive passive, int[] loadout)
        {
            bool owned = PlayerAccount.Owns(champion, passive.Id), equipped = System.Array.IndexOf(loadout, passive.Id) >= 0;
            bool affordable = PlayerAccount.Balance >= passive.Price, asked = !owned && askedPassive == passive.Id;
            bool full = loadout.Length >= SiegePassiveCatalog.MaxEquipped;

            Frame(r, equipped ? new Color(0.13f, 0.115f, 0.075f, 1f) : new Color(0.075f, 0.08f, 0.11f, 1f),
                asked ? Color.Lerp(Gold, SiegeRed, SiegePulse(8f)) : equipped ? Gold : owned ? DarkGold : PassiveLocked, equipped || asked ? 4f : 3f);
            Rect(new Rect(r.x + 4f, r.y + 4f, r.width - 8f, 5f), new Color(passive.Tint.r, passive.Tint.g, passive.Tint.b, owned ? 1f : 0.45f));

            const float pad = 18f, icon = 72f;
            PassivePicture(new Rect(r.x + pad, r.y + 22f, icon, icon), passive, owned || affordable ? 1f : 0.45f);
            float nameX = r.x + pad + icon + 14f, nameW = r.xMax - pad - nameX;
            SiegeFit(new Rect(nameX, r.y + 24f, nameW, 34f), passive.Name, 25, owned || affordable ? Color.white : SiegeMuted, TextAnchor.MiddleLeft);
            SiegeFit(new Rect(nameX, r.y + 58f, nameW, 24f), passive.Champion != null ? "SIGNATURE PASSIVE" : "GENERAL PASSIVE", 14, passive.Champion != null ? info.accent : SiegeMuted, TextAnchor.MiddleLeft);

            const float buttonH = 46f, stateH = 30f;
            var press = new Rect(r.x + pad, r.yMax - pad - buttonH, r.width - pad * 2f, buttonH);
            var state = new Rect(press.x, press.y - stateH - 6f, press.width, stateH);
            float textY = r.y + 22f + icon + 12f;
            SiegeParagraph(new Rect(r.x + pad, textY, r.width - pad * 2f, state.y - 6f - textY), passive.Description, 20, 13, owned || affordable ? SiegeText : SiegeMuted);

            string price = $"{passive.Price} {PlayerAccount.Currency}";
            if (owned)
            {
                SiegeLabel(state, equipped ? "EQUIPPED" : "UNLOCKED", 17, equipped ? Gold : SiegeGreen, TextAnchor.MiddleLeft);
                if (equipped)
                {
                    if (GUI.Button(press, "UNEQUIP", PassiveButton)) Equip(champion, loadout, passive.Id, false);
                }
                else if (full) DeadButton(press, $"{SiegePassiveCatalog.MaxEquipped} ALREADY EQUIPPED");
                else if (GUI.Button(press, "EQUIP", PassiveButton)) Equip(champion, loadout, passive.Id, true);
                return;
            }

            if (!affordable)
            {
                SiegeLabel(state, "LOCKED", 17, SiegeMuted, TextAnchor.MiddleLeft);
                SiegeLabel(state, price, 20, SiegeRed, TextAnchor.MiddleRight);
                DeadButton(press, $"{passive.Price - PlayerAccount.Balance} MORE {PlayerAccount.Currency.ToUpperInvariant()} NEEDED");
                return;
            }
            SiegeFit(new Rect(state.x, state.y, state.width * (asked ? 1f : 0.45f), state.height), asked ? $"Spend {price}? This can't be undone." : "LOCKED", 17, asked ? Color.white : SiegeMuted, TextAnchor.MiddleLeft);
            if (!asked) SiegeLabel(state, price, 20, Gold, TextAnchor.MiddleRight);
            if (asked) Rect(new Rect(press.x - 3f, press.y - 3f, press.width + 6f, press.height + 6f), Gold);
            if (GUI.Button(press, asked ? "CLICK AGAIN TO UNLOCK" : "UNLOCK", PassiveButton)) Unlock(champion, passive);
        }

        void DeadButton(Rect r, string text)
        {
            Rect(r, new Color(0.11f, 0.11f, 0.12f, 1f));
            SiegeFit(new Rect(r.x + 8f, r.y, r.width - 16f, r.height), text, 18, SiegeMuted);
        }

        // The first click asks, a second one soon after pays.
        void Unlock(string champion, SiegePassive passive)
        {
            if (askedPassive != passive.Id || Time.time >= askedUntil)
            {
                askedPassive = passive.Id;
                askedUntil = Time.time + UnlockConfirmTime;
                return;
            }
            askedPassive = -1;
            if (!PlayerAccount.TryUnlock(champion, passive.Id, passive.Price)) return;
            Sfx.Play(Sfx.HitMarker, 0.5f, 1.25f, 1.35f);
            // Bought to be used: it goes straight into a free place.
            Equip(champion, SiegePassiveCatalog.Loadout(champion), passive.Id, true);
        }

        static void Equip(string champion, int[] loadout, int passive, bool on)
        {
            var next = new List<int>(loadout);
            next.Remove(passive);
            if (on && next.Count < SiegePassiveCatalog.MaxEquipped) next.Add(passive);
            PlayerAccount.SetEquipped(champion, next);
        }

        readonly Dictionary<string, Texture2D> passivePictures = new Dictionary<string, Texture2D>();

        void PassivePicture(Rect r, SiegePassive passive, float alpha)
        {
            if (!passivePictures.TryGetValue(passive.Picture, out Texture2D picture)) passivePictures[passive.Picture] = picture = Resources.Load<Texture2D>(passive.Picture);
            if (picture == null) return;
            Color old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.DrawTexture(r, picture);
            GUI.color = old;
        }

        // --- In a run ---------------------------------------------------------------------------------------------------------

        // Between the curses and the upgrades in the list on the right edge (DrawSiegeList, whose row and hover text it uses).
        void DrawPassiveRows(float x, ref float y, float width, float row, bool canHover, ref string tipTitle, ref string tipText, ref Color tipTint, ref float tipY)
        {
            SiegePassives passives = NetPlayer.Local != null ? SiegePassives.Of(NetPlayer.Local.gameObject) : null;
            if (passives == null || passives.Equipped.Count == 0) return;
            SiegeWorldLabel(new Rect(x, y, width, 24f), "PASSIVES", 17, Gold);
            y += 26f;
            foreach (int id in passives.Equipped)
            {
                SiegePassive passive = SiegePassiveCatalog.Get(id);
                if (passive == null) continue; // from a newer version of the server
                var r = new Rect(x, y, width, row - 3f);
                SiegeRow(r, passive.Name, passives.Readout(id), passive.Tint);
                if (canHover && r.Contains(Event.current.mousePosition)) { tipTitle = passive.Name; tipText = passive.Description; tipTint = passive.Tint; tipY = r.y; }
                y += row;
            }
            y += 8f;
        }
    }
}
