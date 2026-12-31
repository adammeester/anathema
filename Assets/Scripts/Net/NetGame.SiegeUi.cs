using System.Collections.Generic;
using Anathema.Abilities;
using Anathema.Siege;
using UnityEngine;

namespace Anathema.Net
{
    // Everything Siege draws: the run's HUD, the upgrade cards, the vote, the result screen, and its parts of the main menu
    // and the lobby. It only reads SiegeGame; what a player decides goes back through ChooseBoon, CastVote and ToggleReady.
    // PlayerHud draws health and abilities over all of this, so the bottom 230 px of the centre stay empty. The lower corners
    // belong to the levels panel (left, from y 604) and the equipment (right, from y 540): see SidePanel.
    public partial class NetGame
    {
        static readonly Color SiegeGreen = new Color(0.4f, 1f, 0.5f);
        static readonly Color SiegeRed = new Color(1f, 0.4f, 0.35f);
        static readonly Color SiegeText = new Color(0.9f, 0.88f, 0.82f);
        static readonly Color SiegeMuted = new Color(0.75f, 0.7f, 0.65f);
        static readonly Color SiegeCurse = new Color(0.85f, 0.45f, 1f);
        static readonly Color SiegeHold = new Color(0.45f, 0.8f, 1f);

        const float ShrineLow = 0.35f;     // share of its health at which the shrine's bar starts to pulse
        const float ShrineHitTime = 1.5f;  // how long "under attack" stays up after a hit
        const float CardGuard = 0.6f;      // cards ignore input this long, so a click meant for the fight doesn't choose one
        const float SidePanel = 306f;      // how far the panels in the lower corners reach in from the edge
        const KeyCode ReadyKey = KeyCode.G;

        SiegeGame siegeSeen;               // the run the fields below belong to
        float shrineShown, shrineHitAt = -999f;
        SiegeStage siegeStageSeen;
        int[] siegeOffersSeen;
        float siegeCardsAt;                // when the cards on screen appeared
        KeyCode siegeKeyHeld;              // a held number key repeats; only the first press counts

        // --- Announcements ------------------------------------------------------------------------------------------------
        // Heard through a static handler, so there is one subscription for the program's lifetime and no NetGame is kept
        // alive by it. They queue: "ground lost" and what follows it are both readable.

        const float BannerTime = 3.2f, BannerRushed = 1.4f; // the second when another one is waiting

        static bool siegeListening;
        static readonly Queue<KeyValuePair<string, string>> siegeBanners = new Queue<KeyValuePair<string, string>>();
        static float siegeBannerAt;

        static void OnSiegeAnnounced(string bannerTitle, string line)
        {
            if (siegeBanners.Count == 0) siegeBannerAt = Time.time;
            siegeBanners.Enqueue(new KeyValuePair<string, string>(bannerTitle, line));
        }

        // --- Drawing helpers ------------------------------------------------------------------------------------------------

        readonly Dictionary<int, GUIStyle> siegeStyles = new Dictionary<int, GUIStyle>();
        readonly GUIContent siegeContent = new GUIContent();
        Texture2D siegeArrow;

        GUIStyle SiegeStyle(int size, TextAnchor anchor, bool bold, bool wrap)
        {
            int key = size * 64 + (int)anchor * 4 + (bold ? 2 : 0) + (wrap ? 1 : 0);
            if (siegeStyles.TryGetValue(key, out GUIStyle style)) return style;
            style = new GUIStyle(label) { fontSize = size, alignment = anchor, wordWrap = wrap, fontStyle = bold ? FontStyle.Bold : FontStyle.Normal };
            style.normal.textColor = Color.white; // tinted per call
            siegeStyles[key] = style;
            return style;
        }

        void SiegeLabel(Rect r, string text, int size, Color color, TextAnchor anchor = TextAnchor.MiddleCenter, bool bold = true, bool wrap = false)
        {
            Color old = GUI.contentColor;
            GUI.contentColor = color;
            GUI.Label(r, text, SiegeStyle(size, anchor, bold, wrap));
            GUI.contentColor = old;
        }

        // Over the arena rather than a panel: a dark copy underneath keeps it readable on any floor.
        void SiegeWorldLabel(Rect r, string text, int size, Color color)
        {
            SiegeLabel(new Rect(r.x + 2f, r.y + 2f, r.width, r.height), text, size, new Color(0f, 0f, 0f, 0.85f * color.a));
            SiegeLabel(r, text, size, color);
        }

        // The largest size between `max` and `min` at which the text fits the box.
        void SiegeParagraph(Rect r, string text, int max, int min, Color color, TextAnchor anchor = TextAnchor.UpperLeft)
        {
            if (Event.current.type != EventType.Repaint) return;
            siegeContent.text = text;
            int size = max;
            while (size > min && SiegeStyle(size, anchor, false, true).CalcHeight(siegeContent, r.width) > r.height) size--;
            SiegeLabel(r, text, size, color, anchor, false, true);
        }

        float SiegeWidth(string text, int size, bool bold = true)
        {
            siegeContent.text = text;
            return SiegeStyle(size, TextAnchor.MiddleLeft, bold, false).CalcSize(siegeContent).x;
        }

        static float SiegePulse(float speed) => 0.5f + 0.5f * Mathf.Sin(Time.time * speed);
        static int Percent(float share) => Mathf.RoundToInt(share * 100f);
        static string Plural(int n, string noun) => n == 1 ? $"{n} {noun}" : $"{n} {noun}s";

        void SiegeBar(Rect r, float share, Color fill, Color border)
        {
            Frame(r, new Color(0.05f, 0.04f, 0.05f, 0.95f), border, 3f);
            Rect(new Rect(r.x + 3f, r.y + 3f, (r.width - 6f) * Mathf.Clamp01(share), r.height - 6f), fill);
        }

        // Points at something in the arena from the edge of the clear part of the screen. When it is in view, its label sits
        // on it instead if `mark` is set.
        void SiegePointer(float w, float h, Vector3 world, string text, Color color, bool mark)
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            Vector3 s = cam.WorldToScreenPoint(world);
            var at = new Vector2(s.x / uiScale, (Screen.height - s.y) / uiScale);
            if (s.z <= 0f) at = new Vector2(w - at.x, h - at.y); // behind the camera projects mirrored
            if (s.z > 0f && at.x > 0f && at.x < w && at.y > 0f && at.y < h - 60f)
            {
                if (mark) SiegeWorldLabel(new Rect(at.x - 160f, at.y - 18f, 320f, 36f), text, 24, color);
                return;
            }

            // Kept clear of the panels on both sides, of what is stacked at the top, and of the ability bar or, for a fallen
            // player, the notice above it.
            bool down = NetPlayer.Local != null && NetPlayer.Local.Health.IsDead;
            const float top = 240f;
            float floor = down ? 670f : 780f;
            var centre = new Vector2(w * 0.5f, h * 0.5f);
            Vector2 way = at - centre;
            if (way.sqrMagnitude < 1f) return;
            float across = (w * 0.5f - SidePanel - 34f) / Mathf.Max(0.001f, Mathf.Abs(way.x));
            float along = (way.y < 0f ? centre.y - top : floor - centre.y) / Mathf.Max(0.001f, Mathf.Abs(way.y));
            Vector2 p = centre + way * Mathf.Min(across, along);

            if (siegeArrow == null) siegeArrow = BuildArrow();
            Matrix4x4 saved = GUI.matrix;
            Color old = GUI.color;
            // Turned in the 1080-high space, inside the screen scale already in the matrix.
            GUI.matrix = saved * Matrix4x4.TRS(p, Quaternion.Euler(0f, 0f, Mathf.Atan2(way.y, way.x) * Mathf.Rad2Deg), Vector3.one);
            GUI.color = new Color(0f, 0f, 0f, 0.7f * color.a);
            GUI.DrawTexture(new Rect(-27f, -27f, 54f, 54f), siegeArrow);
            GUI.color = color;
            GUI.DrawTexture(new Rect(-21f, -21f, 42f, 42f), siegeArrow);
            GUI.color = old;
            GUI.matrix = saved;
            float wide = SiegeWidth(text, 20) + 8f;
            float left = Mathf.Clamp(p.x - wide * 0.5f, SidePanel + 8f, w - SidePanel - 8f - wide);
            SiegeWorldLabel(new Rect(left, p.y + 26f, wide, 30f), text, 20, color);
        }

        // An arrowhead pointing right, slim and notched: an even triangle would seem to point three ways at once.
        static Texture2D BuildArrow()
        {
            const int size = 64;
            var t = new Texture2D(size, size) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float off = Mathf.Abs(y - (size - 1) * 0.5f), half = (size - 6 - x) * 0.4f; // half: of its height at this column
                float notch = 4f + 20f * Mathf.Clamp01(1f - off / 22f);
                t.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(Mathf.Min(half - off, x - notch))));
            }
            t.Apply();
            return t;
        }

        // --- The match --------------------------------------------------------------------------------------------------------

        // Called every OnGUI while a siege match is on (phases Playing, Prep and Over), in the 1080-high virtual space.
        void DrawSiege(float w, float h)
        {
            if (!siegeListening)
            {
                siegeListening = true;
                SiegeGame.Announced += OnSiegeAnnounced;
            }

            if (phase == Phase.Prep)
            {
                DrawNameTags();
                if (GUI.Button(new Rect(w - 190, 18, 160, 52), "MENU", button)) OpenGameMenu();
                DrawMatchIntro(w, h);
                return;
            }

            SiegeGame game = SiegeGame.Current;
            if (game != null) FollowSiege(game);
            if (phase == Phase.Over)
            {
                DrawSiegeOver(w, h, game);
                return;
            }

            DrawNameTags();
            if (game != null)
            {
                // The cards take the middle of the screen: an open shop waits behind them, and so do the side panels where a
                // narrow screen has no room for both.
                bool cards = SiegeCardsUp(game), cramped = cards && CardRect(w, 0, 3).x < SidePanel + 14f;
                DrawSiegePointers(w, h, game);
                DrawGateBars(w, h, game);
                DrawSiegeTop(w, game);
                DrawSiegeGates(game);
                if (!cramped) DrawSiegeHero(w, h, game);
                if (!cramped && !(cards && SiegePanelOpen)) DrawSiegeShop(w, h, game);
                if (game.Stage == SiegeStage.Boons) DrawBoons(w, h, game);
                else if (cards && game.Stage == SiegeStage.GoOn) DrawGoOn(w, h, game);
                else if (game.Stage == SiegeStage.Event) DrawSiegeEvent(w, h, game);
                else if (cards) DrawVote(w, h, game);
                DrawSiegeDown(w, game, cards); // over the shade the cards lay on the arena
                DrawSiegeList(w, game); // over the cards' shade: what is already owned bears on the choice
                DrawSiegeBanner(w);
            }
            if (GUI.Button(new Rect(w - 190, 18, 160, 52), "MENU", button)) OpenGameMenu();
        }

        // Cards are on screen: upgrades to choose from, or the vote. A player who has voted may shop while the others decide.
        static bool SiegeCardsUp(SiegeGame game) =>
            game.Stage == SiegeStage.Boons ? game.MyOffers.Length > 0 : game.Stage == SiegeStage.Event ? game.ChoosingPrize
            : (game.Stage == SiegeStage.GoOn || (game.Stage == SiegeStage.Vote && game.VoteOptions.Count > 0)) && (game.Choosing || !SiegePanelOpen);

        // Notices what changed since the last frame: a new run, the shrine losing health, new cards.
        void FollowSiege(SiegeGame game)
        {
            if (siegeSeen != game)
            {
                siegeSeen = game;
                siegeStageSeen = game.Stage;
                siegeOffersSeen = null;
                shrineShown = game.Shrine.Current;
                shrineHitAt = -999f;
                siegeBanners.Clear();
                OnSiegeAnnounced("DEFEND THE SHRINE", "The run is lost when its health reaches 0");
                SiegeHudMarker.Attach(game);
            }

            if (game.Shrine.Current < shrineShown - 0.01f) shrineHitAt = Time.time;
            shrineShown = game.Shrine.Current;

            if (game.Stage != siegeStageSeen || game.MyOffers != siegeOffersSeen)
            {
                siegeStageSeen = game.Stage;
                siegeOffersSeen = game.MyOffers;
                siegeCardsAt = Time.time;
            }

            Event e = Event.current;
            if (e.type == EventType.KeyUp && e.keyCode == siegeKeyHeld) siegeKeyHeld = KeyCode.None;
        }

        readonly List<SiegeEnemy> siegeBosses = new List<SiegeEnemy>(); // on the field, for this frame's bars

        // Wave, shrine, boss, the wave's risk and the break before it, stacked down from the top centre.
        void DrawSiegeTop(float w, SiegeGame game)
        {
            if (game.Stage == SiegeStage.Event)
            {
                DrawEventTop(w, game);
                return;
            }
            float cx = w * 0.5f;
            var strip = new Rect(cx - 230f, 12f, 460f, 46f);
            Frame(strip, Panel, DarkGold);
            var inside = new Rect(strip.x + 18f, strip.y, strip.width - 36f, strip.height);
            SiegeLabel(inside, SiegeWaveText(game), 26, Gold, TextAnchor.MiddleLeft);
            DrawSiegeTopTabs(strip, game);
            string status = game.Stage == SiegeStage.Warmup ? $"{(game.InFinale ? "COMES" : game.Wave == 1 ? "FIRST WAVE" : "NEXT WAVE")} IN {Mathf.CeilToInt(game.StageRemaining)}"
                : game.Stage == SiegeStage.Wave && game.InFinale ? "" // the boss's own bar says it
                : game.Stage == SiegeStage.Wave ? (game.EnemiesLeft == 1 ? "1 ENEMY LEFT" : $"{game.EnemiesLeft} ENEMIES LEFT")
                : game.Stage == SiegeStage.Boons || game.Stage == SiegeStage.GoOn ? "CLEARED" : "NEXT";
            SiegeLabel(inside, status, 22, game.Stage == SiegeStage.Warmup ? Ember : SiegeText, TextAnchor.MiddleRight);

            // The shrine: a white-hot border while it is losing health, a pulsing bar once it is low.
            float share = game.Shrine.Normalized;
            bool hit = Time.time - shrineHitAt < ShrineHitTime, low = share < ShrineLow;
            Color fill = Color.Lerp(new Color(0.75f, 0.12f, 0.08f), new Color(0.80f, 0.58f, 0.18f), Mathf.InverseLerp(0.15f, 0.7f, share));
            if (low) fill = Color.Lerp(fill, new Color(1f, 0.45f, 0.3f), SiegePulse(7f));
            var bar = new Rect(cx - 230f, 64f, 460f, 34f);
            SiegeBar(bar, share, fill, hit ? Color.Lerp(Ember, Color.white, SiegePulse(16f)) : DarkGold);
            string shrineText = $"SHRINE   {Mathf.CeilToInt(game.Shrine.Current)} / {Mathf.CeilToInt(game.Shrine.Max)}";
            if (low) shrineText += "   LOW";
            SiegeWorldLabel(bar, shrineText, 21, Color.white);

            float y = 104f;
            siegeBosses.Clear();
            foreach (SiegeEnemy e in SiegeEnemy.All) if (e != null && e.IsBoss && !e.Health.IsDead) siegeBosses.Add(e);
            for (int i = 0; i < siegeBosses.Count; i++)
            {
                // Side by side, so two of them take no more height than one.
                SiegeEnemy boss = siegeBosses[i];
                float gap = 14f, width = siegeBosses.Count == 1 ? 660f : (780f - gap * (siegeBosses.Count - 1)) / siegeBosses.Count;
                var bossBar = new Rect(cx - (width * siegeBosses.Count + gap * (siegeBosses.Count - 1)) * 0.5f + i * (width + gap), y + 30f, width, 28f);
                bool open = boss.Staggered;
                string bossName = (boss.DisplayName ?? "").ToUpperInvariant();
                string opening = siegeBosses.Count == 1 ? $"STAGGERED  (+{Percent(SiegeTuning.StaggerDamage - 1f)}% DAMAGE TAKEN)" : "STAGGERED";
                string heading = open ? $"{bossName}   ·   {opening}" : bossName;
                int size = 22;
                while (siegeBosses.Count > 1 && size > 12 && SiegeWidth(heading, size) > width) size--; // several in a row leave little room each
                SiegeWorldLabel(new Rect(bossBar.x - 50f, y, width + 100f, 28f), heading, size, open ? Gold : SiegeRed);
                SiegeBar(bossBar, boss.Health.Normalized, open ? Color.Lerp(Gold, Color.white, 0.4f * SiegePulse(10f)) : new Color(0.68f, 0.10f, 0.12f), open ? Gold : DarkGold);
                SiegeWorldLabel(bossBar, $"{Mathf.CeilToInt(boss.Health.Current)} / {Mathf.CeilToInt(boss.Health.Max)}", 17, Color.white);
            }
            if (siegeBosses.Count > 0) return; // the countdown already said what this wave is, and the fight needs the room

            // An open shop covers the rest; the countdown stays above it.
            if (SiegePanelOpen || (game.Stage != SiegeStage.Warmup && game.Stage != SiegeStage.Wave)) return;
            string risk = SiegeRiskLine(game, out Color tint);
            if (risk != null)
            {
                float wide = Mathf.Max(560f, SiegeWidth(risk, 19) + 32f);
                var line = new Rect(cx - wide * 0.5f, y, wide, 32f);
                if (game.HoldActive) SiegeBar(line, game.HoldProgress, new Color(0.15f, 0.38f, 0.55f), SiegeHold);
                else Frame(line, Panel, new Color(tint.r * 0.6f, tint.g * 0.6f, tint.b * 0.6f), 2f);
                SiegeLabel(line, risk, 19, tint);
                y += 38f;
            }
            if (game.Stage == SiegeStage.Warmup) DrawSiegeBreak(cx, y, game);
        }

        // The key that ends the break early, and who has pressed it.
        void DrawSiegeBreak(float cx, float y, SiegeGame game)
        {
            Event e = Event.current;
            if (e.type == EventType.KeyDown && e.keyCode == ReadyKey && e.keyCode != siegeKeyHeld && !menuOpen)
            {
                siegeKeyHeld = e.keyCode;
                game.ToggleReady();
                e.Use();
            }

            int players = NetPlayer.All.Count;
            bool ready = game.MyReady;
            float wide = Mathf.Max(560f, 28f + players * 154f); // room for every name
            var box = new Rect(cx - wide * 0.5f, y, wide, players > 1 ? 62f : 36f);
            Frame(box, Panel, ready ? SiegeGreen : DarkGold, 2f);
            string key = ready ? $"READY   ·   [{ReadyKey}] TO CANCEL" : players > 1 ? $"[{ReadyKey}]  READY" : $"[{ReadyKey}]  START THE WAVE NOW";
            SiegeLabel(new Rect(box.x + 14f, y, 330f, 36f), key, 20, ready ? SiegeGreen : Gold, TextAnchor.MiddleLeft);
            int choice = game.NextUpgradeWave(game.Wave);
            // On the boss wave itself the line above says so (SiegeRiskLine).
            if (choice > game.Wave) SiegeLabel(new Rect(box.x, y, box.width - 14f, 36f), "Upgrades: " + NextUpgradesText(game, choice), 17, SiegeMuted, TextAnchor.MiddleRight, false);
            if (players < 2) return;

            // One column per player: a full box once they are ready. Nobody waits for the fallen.
            float col = (box.width - 28f) / players, x = box.x + 14f;
            foreach (NetPlayer p in NetPlayer.All)
            {
                if (p == null) continue;
                bool set = game.Ready.Contains(p.OwnerClientId);
                Color tint = set ? SiegeGreen : p.Health.IsDead ? SiegeMuted : SiegeText;
                Frame(new Rect(x, y + 40f, 12f, 12f), set ? tint : Panel, tint, 2f);
                DrawFitted(new Rect(x + 18f, y + 34f, col - 22f, 24f), p.Health.IsDead && !set ? NameOf(p.OwnerClientId) + " (down)" : NameOf(p.OwnerClientId), 15, tint, true);
                x += col;
            }
        }

        // What this wave asks for or pays beyond the usual; null when it is an ordinary one.
        static string SiegeRiskLine(SiegeGame game, out Color tint)
        {
            tint = Gold;
            if (FinaleRiskLine(game) is string finale) return finale;
            if (SiegeTuning.IsBossWave(game.Wave))
                return $"BOSS WAVE   ·   Killing {(SiegeDifficulty.HasSecondBoss(game.Tier, game.Wave) ? "each" : "the")} boss earns each player {SiegeTuning.BoonPicks} upgrades";
            switch (game.Risk)
            {
                case SiegeRisk.EliteHunt:
                    tint = Ember;
                    if (game.Stage == SiegeStage.Wave && !game.HuntActive) return "ELITE HUNT   ·   Bounty claimed";
                    return $"ELITE HUNT   ·   Bounty of {game.Bounty} gold for each player";
                case SiegeRisk.Relic:
                    tint = SiegeCurse;
                    return $"RELIC   ·   Kills now pay {Percent(game.RewardScale - 1f)}% more gold and experience";
                case SiegeRisk.HoldGround:
                    tint = SiegeHold;
                    if (game.Stage == SiegeStage.Warmup) return "HOLD GROUND   ·   The spot is marked when the wave begins";
                    if (!game.HoldActive) return "GROUND HELD";
                    tint = Color.white;
                    return $"HOLD THE MARKED GROUND   ·   {Mathf.FloorToInt(game.HoldProgress * SiegeTuning.HoldSeconds)} / {Mathf.RoundToInt(SiegeTuning.HoldSeconds)} s";
                default: return null;
            }
        }

        void DrawSiegePointers(float w, float h, SiegeGame game)
        {
            if (game.Stage == SiegeStage.Warmup)
                for (int i = 0; i < SiegeMap.Lanes; i++)
                    if ((game.BreachMask & (1 << i)) != 0)
                        {
                        Color lane = SiegeMap.LaneColor(i);
                        lane.a = 0.65f + 0.35f * SiegePulse(5f);
                        SiegePointer(w, h, SiegeMap.Gate(i) + Vector3.up * 1.5f, SiegeMap.LaneName(i), lane, false);
                    }
            DrawClosedLanes(w, h, game);
            if (game.EventFighting) DrawEventPointer(w, h, game);
            if (game.Stage != SiegeStage.Wave) return;
            DrawGatePointers(w, h, game);

            // Only until they stand on it, so the pointer going out is the all-clear.
            NetPlayer me = NetPlayer.Local;
            if (me != null && !me.Health.IsDead && SiegeHazard.MustReach(me.transform.position, out Vector3 clear))
                SiegePointer(w, h, clear + Vector3.up * 0.5f, "CLEAR GROUND", Color.Lerp(HazardSpec.Clear, Color.white, SiegePulse(10f)), true);
            if (game.HoldActive)
                SiegePointer(w, h, game.HoldPoint + Vector3.up * 0.5f, $"HOLD  {Percent(game.HoldProgress)}%", SiegeHold, true);
            // Only when the shrine is out of view: in view, its own body and the bar show it.
            Vector3 shrine = game.Shrine.transform.position + Vector3.up * 1.5f;
            if (Time.time - shrineHitAt < ShrineHitTime)
                SiegePointer(w, h, shrine, "SHRINE UNDER ATTACK", Color.Lerp(Ember, Color.white, 0.6f * SiegePulse(12f)), false);
            else if (game.Shrine.Normalized < ShrineLow)
                SiegePointer(w, h, shrine, "SHRINE LOW", SiegeRed, false);
        }

        // --- Curses and upgrades in play (right edge, above the equipment) ------------------------------------------------------

        readonly List<int> siegeOwned = new List<int>(); // one entry per different upgrade, in the order first taken

        SiegeBoons CollectBoons(NetPlayer player)
        {
            siegeOwned.Clear();
            if (player == null || !player.TryGetComponent(out SiegeBoons boons) || boons.Taken == null) return null;
            foreach (int id in boons.Taken)
                if (!siegeOwned.Contains(id) && SiegeBoonCatalog.Get(id) != null) siegeOwned.Add(id);
            return boons;
        }

        void DrawSiegeList(float w, SiegeGame game)
        {
            const float width = 280f, row = 27f;
            float x = w - 26f - width, y = 88f;
            // On a narrow screen the outer card reaches under the list, which then stops above it.
            bool cards = SiegeCardsUp(game);
            float bottom = cards && CardRect(w, 2, 3).xMax > x - 12f ? CardTop - 20f : 520f;
            string tipTitle = null, tipText = null;
            Color tipTint = Gold;
            float tipY = 0f;
            // The cursor only exists while Alt is held, a choice is open or this player is down.
            bool canHover = Cursor.visible && !menuOpen;
            Vector2 mouse = Event.current.mousePosition;

            if (game.Curses != 0)
            {
                SiegeWorldLabel(new Rect(x, y, width, 24f), game.RewardScale > 1f ? $"CURSES   +{Percent(game.RewardScale - 1f)}% GOLD / XP" : "CURSES", 17, SiegeCurse);
                y += 26f;
                for (int i = 0; i < SiegeCurses.Count && i < 32; i++)
                {
                    if ((game.Curses & (1u << i)) == 0) continue;
                    var r = new Rect(x, y, width, row - 3f);
                    SiegeRow(r, SiegeCurses.Name(i), "", SiegeCurse);
                    if (canHover && r.Contains(mouse)) { tipTitle = SiegeCurses.Name(i); tipText = SiegeCurses.Description(i); tipTint = SiegeCurse; tipY = r.y; }
                    y += row;
                }
                y += 8f;
            }

            DrawEventRows(game, x, ref y, width, row, canHover, ref tipTitle, ref tipText, ref tipTint, ref tipY);
            DrawPassiveRows(x, ref y, width, row, canHover, ref tipTitle, ref tipText, ref tipTint, ref tipY);

            SiegeBoons boons = CollectBoons(NetPlayer.Local);
            int choice = game.Stage == SiegeStage.GoOn ? 0 : game.NextUpgradeWave(game.Stage == SiegeStage.Boons ? game.Wave + 1 : game.Wave);
            if (siegeOwned.Count > 0 || choice > 0)
            {
                SiegeWorldLabel(new Rect(x, y, width, 24f), "UPGRADES", 17, Gold);
                y += 26f;
                if (choice > 0) bottom -= 26f; // for the line under them
                for (int i = 0; i < siegeOwned.Count; i++)
                {
                    if (y + row * 2f > bottom && i < siegeOwned.Count - 1)
                    {
                        SiegeWorldLabel(new Rect(x, y, width, row - 3f), $"and {siegeOwned.Count - i} more", 16, SiegeMuted);
                        y += row;
                        break;
                    }
                    int id = siegeOwned[i];
                    SiegeBoon boon = SiegeBoonCatalog.Get(id);
                    int count = boons.Count(id);
                    var r = new Rect(x, y, width, row - 3f);
                    string running = id == SiegeBoonCatalog.KillingSpree && boons.Spree > 0 ? $"  {boons.Spree}/{SiegeBoonTuning.SpreeMost}" : "";
                    SiegeRow(r, count > 1 ? $"{boon.Name}  x{count}" : boon.Name + running, boon.Slot, boon.Tint);
                    if (canHover && r.Contains(mouse)) { tipTitle = boon.Name; tipText = boon.Description; tipTint = boon.Tint; tipY = r.y; }
                    y += row;
                }
                if (choice > 0) SiegeWorldLabel(new Rect(x, y, width, 24f), "Next upgrades: " + NextUpgradesText(game, choice), 16, SiegeMuted);
            }

            if (tipTitle == null || string.IsNullOrEmpty(tipText)) return;
            siegeContent.text = tipText;
            float textH = SiegeStyle(19, TextAnchor.UpperLeft, false, true).CalcHeight(siegeContent, 352f);
            var tip = new Rect(x - 396f, tipY, 380f, textH + 58f);
            Frame(tip, new Color(0.04f, 0.05f, 0.08f, 0.98f), tipTint, 2f);
            SiegeLabel(new Rect(tip.x + 14f, tip.y + 8f, 352f, 30f), tipTitle, 22, tipTint, TextAnchor.MiddleLeft);
            SiegeLabel(new Rect(tip.x + 14f, tip.y + 42f, 352f, textH), tipText, 19, SiegeText, TextAnchor.UpperLeft, false, true);
        }

        void SiegeRow(Rect r, string text, string slot, Color tint)
        {
            Rect(r, new Color(0.05f, 0.06f, 0.09f, 0.72f));
            Rect(new Rect(r.x, r.y, 4f, r.height), tint);
            bool keyed = !string.IsNullOrEmpty(slot);
            if (keyed) SiegeLabel(new Rect(r.xMax - 76f, r.y, 70f, r.height), slot, 13, SiegeMuted, TextAnchor.MiddleRight);
            SiegeLabel(new Rect(r.x + 12f, r.y, r.width - (keyed ? 86f : 18f), r.height), text, 16, SiegeText, TextAnchor.MiddleLeft);
        }

        // --- Down, and the banner ----------------------------------------------------------------------------------------------------

        // Under the cards when there are any: the fallen choose and vote like everyone else.
        void DrawSiegeDown(float w, SiegeGame game, bool cards)
        {
            NetPlayer me = NetPlayer.Local;
            if (me == null || !me.Health.IsDead || game.EventPhase == SiegeEventPhase.Over && game.Stage == SiegeStage.Event) return;
            var box = new Rect(w * 0.5f - 300f, cards ? CardTop + CardHeight + 14f : 734f, 600f, cards ? 48f : 104f);
            Frame(box, Panel, DarkGold);
            int seconds = Mathf.CeilToInt(game.ReturnIn(LocalClientId));
            SiegeLabel(new Rect(box.x, cards ? box.y : box.y + 8f, box.width, 48f), game.Stage == SiegeStage.Event ? "YOU HAVE FALLEN" : seconds > 0 ? $"YOU RETURN IN {seconds}" : "RETURNING", cards ? 28 : 36, Ember);
            if (cards) return;
            string line = game.Stage == SiegeStage.Event ? "You return at full health when the event ends" : "At the shrine, at full health   ·   the run continues while it stands";
            if (spectateTarget != null)
            {
                int standing = 0;
                foreach (NetPlayer p in NetPlayer.All) if (p != null && p != me && !p.Health.IsDead) standing++;
                line = $"Spectating {NameOf(spectateTarget.OwnerClientId)}" + (standing > 1 ? "   ·   click to switch" : "");
            }
            SiegeLabel(new Rect(box.x, box.y + 60f, box.width, 32f), line, 19, SiegeMuted, TextAnchor.MiddleCenter, false);
        }

        void DrawSiegeBanner(float w)
        {
            if (siegeBanners.Count == 0) return;
            float age = Time.time - siegeBannerAt, life = siegeBanners.Count > 1 ? BannerRushed : BannerTime;
            if (age >= life)
            {
                siegeBanners.Dequeue();
                siegeBannerAt = Time.time;
                if (siegeBanners.Count == 0) return;
                age = 0f;
            }
            KeyValuePair<string, string> banner = siegeBanners.Peek();
            float alpha = Mathf.Min(Mathf.Clamp01(age / 0.15f), Mathf.Clamp01((life - age) / 0.4f));
            bool line = !string.IsNullOrEmpty(banner.Value);
            var strip = new Rect(0f, 206f, w, line ? 92f : 68f);
            Rect(strip, new Color(0f, 0f, 0f, 0.6f * alpha));
            Rect(new Rect(0f, strip.y, w, 2f), new Color(Gold.r, Gold.g, Gold.b, 0.8f * alpha));
            Rect(new Rect(0f, strip.yMax - 2f, w, 2f), new Color(Gold.r, Gold.g, Gold.b, 0.8f * alpha));
            SiegeLabel(new Rect(0f, strip.y + 2f, w, 62f), banner.Key, 46, new Color(1f, 0.86f, 0.5f, alpha));
            if (line) SiegeLabel(new Rect(0f, strip.y + 58f, w, 28f), banner.Value, 22, new Color(SiegeText.r, SiegeText.g, SiegeText.b, alpha), TextAnchor.MiddleCenter, false);
        }

        // --- Cards: upgrades and the vote ------------------------------------------------------------------------------------------------

        const float CardTop = 384f, CardHeight = 392f;

        static Rect CardRect(float w, int index, int count)
        {
            const float gap = 28f;
            float width = Mathf.Min(390f, (w - 80f - gap * (count - 1)) / count);
            float x = (w - width * count - gap * (count - 1)) * 0.5f;
            return new Rect(x + index * (width + gap), CardTop, width, CardHeight);
        }

        bool CardsLive => GUI.enabled && !menuOpen && Time.time - siegeCardsAt >= CardGuard;

        // The number key pressed in this event as a card index, or -1.
        int CardKey(int count)
        {
            Event e = Event.current;
            if (e.type != EventType.KeyDown || menuOpen) return -1;
            int index = e.keyCode >= KeyCode.Alpha1 && e.keyCode <= KeyCode.Alpha9 ? e.keyCode - KeyCode.Alpha1
                : e.keyCode >= KeyCode.Keypad1 && e.keyCode <= KeyCode.Keypad9 ? e.keyCode - KeyCode.Keypad1 : -1;
            if (index < 0 || index >= count || e.keyCode == siegeKeyHeld) return -1;
            siegeKeyHeld = e.keyCode;
            if (!CardsLive) return -1;
            // Alt or Ctrl + 1 can spend a point on an attribute, and then it is no choice of card.
            if (index < SiegeAttributes.Count && MySiegeHero is SiegeHero hero && hero.TakesNumber(index)) return -1;
            e.Use();
            return index;
        }

        // The card's frame and key; true when it was clicked.
        bool DrawCardFrame(Rect r, int index, Color tint, bool strong)
        {
            bool over = CardsLive && Cursor.visible && r.Contains(Event.current.mousePosition);
            if (over) pointerOverVote = true; // the click is the card's, not an attack
            float edge = strong ? 6f : 3f;
            Color border = over || strong ? tint : new Color(tint.r * 0.55f, tint.g * 0.55f, tint.b * 0.55f);
            Rect(new Rect(r.x - edge, r.y - edge, r.width + edge * 2f, r.height + edge * 2f), border);
            Rect(r, over ? new Color(0.11f, 0.12f, 0.17f, 0.99f) : new Color(0.06f, 0.07f, 0.10f, 0.98f));
            SiegeLabel(new Rect(r.x, r.yMax - 42f, r.width, 34f), $"[ {index + 1} ]", 22, Gold);
            return CardsLive && GUI.Button(r, GUIContent.none, GUIStyle.none);
        }

        void DrawCardHeader(float w, float h, string heading, string line, float remaining, float total, bool dim)
        {
            if (dim) Rect(new Rect(0f, 0f, w, h), new Color(0f, 0f, 0f, 0.5f));
            else Rect(new Rect(0f, 298f, w, 74f), new Color(0f, 0f, 0f, 0.55f));
            SiegeLabel(new Rect(0f, 298f, w, 44f), heading, 38, Gold);
            SiegeLabel(new Rect(0f, 338f, w, 28f), line, 21, SiegeText, TextAnchor.MiddleCenter, false);
            float left = Mathf.Clamp01(remaining / total) * 560f;
            Rect(new Rect(w * 0.5f - 280f, 369f, 560f, 4f), new Color(0.2f, 0.18f, 0.15f, 1f));
            Rect(new Rect(w * 0.5f - left * 0.5f, 369f, left, 4f), remaining < 5f ? Ember : Gold);
        }

        void DrawBoons(float w, float h, SiegeGame game)
        {
            int seconds = Mathf.CeilToInt(game.StageRemaining);
            int[] offers = game.MyOffers;
            if (offers.Length == 0)
            {
                // Between two picks the next cards are already on their way.
                if (game.PlayersChoosing > 0 && game.MyPicksLeft <= 0)
                    DrawCardHeader(w, h, $"WAITING FOR {Plural(game.PlayersChoosing, "PLAYER").ToUpperInvariant()}", $"They are choosing upgrades   ·   {seconds} s", game.StageRemaining, SiegeTuning.BoonTime(game.MyPicksTotal), false);
                return;
            }

            DrawCardHeader(w, h, $"{UpgradesEarnedText(game)}   ·   CHOOSE AN UPGRADE   {game.MyPicksTotal - game.MyPicksLeft + 1} / {game.MyPicksTotal}",
                $"Lasts for the rest of the run   ·   chosen at random in {seconds} s", game.StageRemaining, SiegeTuning.BoonTime(game.MyPicksTotal), true);

            SiegeBoons owned = NetPlayer.Local != null ? NetPlayer.Local.GetComponent<SiegeBoons>() : null;
            int chosen = CardKey(offers.Length);
            for (int i = 0; i < offers.Length; i++)
                if (DrawBoonCard(CardRect(w, i, offers.Length), i, SiegeBoonCatalog.Get(offers[i]), owned)) chosen = i;
            // Cards with an effect of their own name the numbers of a hero at level 1 (SiegeBoonTuning).
            float grown = SiegeHero.HealingScale(NetPlayer.Local != null ? NetPlayer.Local.gameObject : null) - 1f;
            Rect card = CardRect(w, 0, offers.Length);
            if (grown > 0f && System.Array.Exists(offers, id => SiegeBoonCatalog.Get(id) != null && SiegeBoonCatalog.Get(id).Changes.Count == 0)) SiegeLabel(new Rect(0f, card.yMax + (NetPlayer.Local.Health.IsDead ? 66f : 8f), w, 26f), $"Your ability damage raises the damage, healing and barriers named on these cards by {Mathf.RoundToInt(grown * 100f)}%", 18, SiegeText);
            if (chosen >= 0) game.ChooseBoon(chosen);
        }

        bool DrawBoonCard(Rect r, int index, SiegeBoon boon, SiegeBoons owned)
        {
            if (boon == null) return DrawCardFrame(r, index, DarkGold, false); // not in this build's catalog: still selectable
            bool rare = boon.Rarity == SiegeRarity.Rare;
            bool clicked = DrawCardFrame(r, index, boon.Tint, rare);

            var band = new Rect(r.x, r.y, r.width, 42f);
            Rect(band, new Color(boon.Tint.r * 0.35f, boon.Tint.g * 0.35f, boon.Tint.b * 0.35f, 1f));
            SiegeLabel(new Rect(band.x + 16f, band.y, 200f, band.height), boon.Slot, 22, Color.white, TextAnchor.MiddleLeft);
            SiegeLabel(new Rect(band.x, band.y, band.width - 16f, band.height), rare ? "RARE" : "COMMON", 18, rare ? Gold : SiegeMuted, TextAnchor.MiddleRight);

            SiegeLabel(new Rect(r.x + 16f, r.y + 50f, r.width - 32f, 44f), boon.Name, 28, Color.white, TextAnchor.MiddleCenter);
            SiegeLabel(new Rect(r.x + 16f, r.y + 94f, r.width - 32f, 26f), BoonTarget(boon, owned), 18, boon.Tint);
            Rect(new Rect(r.x + 36f, r.y + 128f, r.width - 72f, 2f), DarkGold);
            SiegeParagraph(new Rect(r.x + 22f, r.y + 142f, r.width - 44f, r.height - 142f - 138f), boon.Description, 22, 15, SiegeText);
            // What this champion's own numbers would become, ranks and earlier stacks included.
            string becomes = owned != null && owned.TryGetComponent(out SiegeHero hero) ? hero.DescribeCard(boon) : "";
            if (becomes.Length > 0) SiegeParagraph(new Rect(r.x + 16f, r.yMax - 134f, r.width - 32f, 58f), becomes, 17, 13, Gold, TextAnchor.MiddleCenter);

            int count = owned != null ? owned.Count(boon.Id) : 0;
            string stacks = count > 0 ? $"Owned: {count} of {boon.MaxStacks}" : boon.MaxStacks > 1 ? $"Can be taken {boon.MaxStacks} times" : "";
            SiegeLabel(new Rect(r.x, r.yMax - 74f, r.width, 28f), stacks, 18, count > 0 ? SiegeGreen : SiegeMuted);
            return clicked;
        }

        // The name of the ability a card improves, as the ability bar gives it.
        static string BoonTarget(SiegeBoon boon, SiegeBoons owned)
        {
            if (owned == null || boon.Slot == SiegeBoon.Abilities) return "";
            foreach (Ability a in owned.GetComponents<Ability>())
                if (boon.Changes.Count > 0 ? a.GetType().Name == boon.Changes[0].Ability : SiegeBoons.SlotOf(a) == boon.Slot) return a.DisplayName;
            return "";
        }

        void DrawVote(float w, float h, SiegeGame game)
        {
            int count = game.VoteOptions.Count, mine = game.MyVote, players = NetPlayer.All.Count;
            if (count == 0) return;
            int seconds = Mathf.CeilToInt(game.StageRemaining);
            string line = mine >= 0 ? $"Vote cast   ·   press another number to change it   ·   {seconds} s"
                : players > 1 ? $"The most votes wins, a tie is settled at random   ·   with no votes, Steady is chosen in {seconds} s"
                : $"With no vote, Steady is chosen in {seconds} s";
            DrawCardHeader(w, h, $"CHOOSE THE RISK FOR WAVE {game.Wave}", line, game.StageRemaining, SiegeTuning.VoteSeconds, mine < 0);

            int chosen = CardKey(count);
            for (int i = 0; i < count; i++)
            {
                Rect r = CardRect(w, i, count);
                SiegeRiskText(game, game.VoteOptions[i], out string name, out string risk, out string reward, out Color tint);
                if (DrawCardFrame(r, i, i == mine ? Gold : tint, i == mine)) chosen = i;

                SiegeLabel(new Rect(r.x + 12f, r.y + 10f, r.width - 24f, 46f), name, 30, tint);
                Rect(new Rect(r.x + 36f, r.y + 60f, r.width - 72f, 2f), DarkGold);
                SiegeLabel(new Rect(r.x + 22f, r.y + 70f, 200f, 24f), "RISK", 17, SiegeRed, TextAnchor.MiddleLeft);
                SiegeParagraph(new Rect(r.x + 22f, r.y + 96f, r.width - 44f, 112f), risk, 20, 15, SiegeText);
                SiegeLabel(new Rect(r.x + 22f, r.y + 212f, 200f, 24f), "REWARD", 17, SiegeGreen, TextAnchor.MiddleLeft);
                SiegeParagraph(new Rect(r.x + 22f, r.y + 238f, r.width - 44f, 74f), reward, 20, 15, SiegeText);

                int votes = 0;
                foreach (int v in game.Votes.Values) if (v == i) votes++;
                string tally = players > 1 ? Plural(votes, "vote") : "";
                if (i == mine) tally = players > 1 ? $"{tally}   ·   yours" : "Your vote";
                SiegeLabel(new Rect(r.x, r.yMax - 72f, r.width, 28f), tally, 20, i == mine ? Gold : votes > 0 ? Color.white : SiegeMuted);
            }
            if (chosen >= 0 && chosen != mine) game.CastVote(chosen);
        }

        // Every number comes from SiegeTuning, so a balance change there can't leave a card wrong.
        static void SiegeRiskText(SiegeGame game, SiegeRisk option, out string name, out string risk, out string reward, out Color tint)
        {
            switch (option)
            {
                case SiegeRisk.EliteHunt:
                    name = "ELITE HUNT";
                    tint = Ember;
                    risk = $"An elite brute with {SiegeTuning.EliteHealthScale(NetPlayer.All.Count):0.#} times the health joins the wave.";
                    reward = $"When it falls, each player gains a bounty of {game.Bounty} gold on top of its normal reward.";
                    break;
                case SiegeRisk.Relic:
                    name = "RELIC";
                    tint = SiegeCurse;
                    risk = "Adds a random curse that lasts for the rest of the run.";
                    reward = $"Every kill pays {Percent(SiegeTuning.RelicBonus)}% more gold and experience for the rest of the run. Relics add up.";
                    break;
                case SiegeRisk.HoldGround:
                    name = "HOLD GROUND";
                    tint = SiegeHold;
                    risk = $"A player must stand on a marked spot for {SiegeTuning.HoldSeconds:0} seconds in total before the wave ends. Otherwise the shrine loses {Percent(SiegeTuning.HoldPenalty)}% of its maximum health.";
                    reward = $"Once held, the shrine regains {Percent(SiegeTuning.HoldReward)}% of its maximum health.";
                    break;
                case SiegeRisk.Duel:
                    name = "DUEL";
                    tint = DuelTint;
                    SiegeEventKind duel = SiegeEventTuning.DuelKind(game.DuelsHeld, NetPlayer.All.Count);
                    bool versus = SiegeEventTuning.IsVersus(duel);
                    risk = (versus ? NetPlayer.All.Count > 2 ? "Two players drawn at random fight each other in an arena, and the others watch." : "The two of you fight each other in an arena."
                        : duel == SiegeEventKind.Mirror ? "You fight the image of your own champion in an arena." : "You fight a champion in an arena.") + " The wave that follows is unchanged.";
                    reward = versus ? $"The winner takes 1 of {SiegeEventTuning.Prizes(duel).Count} artefacts. Everyone else gains {SiegeEventTuning.VersusGold(game.EventWave, game.RewardScale)} gold, and experience."
                        : $"1 of {SiegeEventTuning.Prizes(duel).Count} artefacts, if you win. Losing costs nothing.";
                    break;
                default:
                    name = "STEADY";
                    tint = SiegeMuted;
                    risk = "None. The wave is unchanged.";
                    reward = "None.";
                    break;
            }
        }

        // --- The end of the run ----------------------------------------------------------------------------------------------------------------

        readonly List<NetPlayer> siegeRows = new List<NetPlayer>();

        void DrawSiegeOver(float w, float h, SiegeGame game)
        {
            Rect(new Rect(0f, 0f, w, h), new Color(0f, 0f, 0f, 0.72f));
            bool won = winnerTeam == SiegeTuning.PlayerTeam;
            bool endless = game != null && game.Endless;
            SiegeLabel(new Rect(0f, 40f, w, 110f), endless ? $"ENDLESS: WAVE {game.Wave}" : won ? "THE SHRINE STANDS" : "THE SHRINE HAS FALLEN", 84, endless ? Gold : won ? SiegeGreen : SiegeRed);
            float cx = w * 0.5f;

            if (game != null)
            {
                SiegeRunResult result = game.Result;
                DrawSiegeOverStats(new Rect(30f, 150f, w - 60f, 40f), game, result);

                // The account's pay and the unlocks have a fixed height; the upgrades take what the players' rows leave. Any
                // room to spare is shared out between the parts, up to a point.
                bool unlocked = game.NewUnlocks != null && game.NewUnlocks.Count > 0;
                const float gap = 10f, unlockedHeight = 66f, floor = 760f;
                float lowest = floor - EarningsHeight - (unlocked ? unlockedHeight + gap : 0f);
                float y = DrawSiegeTaken(cx, DrawSiegeReport(cx, 206f, game), lowest - gap);
                float space = gap + Mathf.Min(26f, (lowest - gap - y) / (unlocked ? 3f : 2f));
                DrawAccountEarnings(cx, y + space, game);
                if (unlocked)
                {
                    var box = new Rect(cx - EarningsWidth * 0.5f, y + space * 2f + EarningsHeight, EarningsWidth, unlockedHeight);
                    Frame(box, Panel, Gold);
                    SiegeLabel(new Rect(box.x, box.y + 5f, box.width, 22f), "UNLOCKED FOR FUTURE RUNS", 17, Gold);
                    SiegeParagraph(new Rect(box.x + 16f, box.y + 28f, box.width - 32f, 34f), string.Join("   ·   ", game.NewUnlocks), 20, 13, Color.white, TextAnchor.MiddleCenter);
                }
            }

            // One row, so the whole screen ends above the ability bar.
            const float bw = 390f, bh = 66f, by = 770f;
            if (IAmLeader)
            {
                if (GUI.Button(new Rect(cx - bw * 1.5f - 16f, by, bw, bh), "RETRY", buttonBig)) { ChooseRematch(); return; }
                if (GUI.Button(new Rect(cx - bw * 0.5f, by, bw, bh), "BACK TO CHAMPIONS", button)) { ChooseLobby(); return; }
            }
            else
            {
                SiegeLabel(new Rect(cx - bw * 1.5f - 16f, by, bw * 2f + 16f, bh), "Waiting for the leader to choose...", 24, SiegeText, TextAnchor.MiddleCenter, false);
            }
            if (GUI.Button(new Rect(cx + bw * 0.5f + 16f, by, bw, bh), "MAIN MENU", button)) LeaveToMenu("");
        }

        // One row per player, this one first. Damage taken is left out: the server starts that count again at every return.
        float DrawSiegeReport(float cx, float y, SiegeGame game)
        {
            siegeRows.Clear();
            foreach (NetPlayer p in NetPlayer.All)
            {
                if (p == null) continue;
                if (p == NetPlayer.Local) siegeRows.Insert(0, p);
                else siegeRows.Add(p);
            }

            const float nameW = 300f, rowH = 38f;
            string[] columns = { "LEVEL", "GOLD EARNED", "DAMAGE DEALT", "HEALING DONE", "UPGRADES" };
            float[] widths = { 110f, 160f, 170f, 170f, 140f };
            var panel = new Rect(cx - 550f, y, 1100f, 50f + siegeRows.Count * rowH);
            Frame(panel, Panel, DarkGold);
            float x = panel.x + 25f;
            SiegeLabel(new Rect(x, y + 10f, nameW, 28f), "PLAYER", 18, SiegeMuted, TextAnchor.MiddleLeft);
            float at = x + nameW;
            for (int c = 0; c < columns.Length; at += widths[c++]) SiegeLabel(new Rect(at, y + 10f, widths[c], 28f), columns[c], 17, SiegeMuted);
            for (int i = 0; i < siegeRows.Count; i++)
            {
                NetPlayer p = siegeRows[i];
                Color tint = p == NetPlayer.Local ? SiegeGreen : TeamAColor;
                float ry = y + 42f + i * rowH;
                int taken = p.TryGetComponent(out SiegeBoons boons) && boons.Taken != null ? boons.Taken.Count : 0;
                SiegeHero hero = SiegeHero.Of(p.gameObject);
                int[] values = { hero != null ? hero.Level : 1, game.GoldEarned(hero), Mathf.RoundToInt(p.RoundDamageDealt), Mathf.RoundToInt(p.RoundHealingDone), taken };
                SiegeLabel(new Rect(x, ry, nameW, rowH), solo ? "You" : NameOf(p.OwnerClientId), 24, tint, TextAnchor.MiddleLeft);
                at = x + nameW;
                for (int c = 0; c < values.Length; at += widths[c++]) SiegeLabel(new Rect(at, ry, widths[c], rowH), values[c].ToString(), 26, tint);
            }
            return panel.yMax;
        }

        // This player's upgrades as chips under `y`, wrapping. Those that don't fit above `bottom` are counted. Returns where
        // they end.
        float DrawSiegeTaken(float cx, float y, float bottom)
        {
            SiegeBoons boons = CollectBoons(NetPlayer.Local);
            if (boons == null || siegeOwned.Count == 0) return y;
            SiegeLabel(new Rect(cx - 500f, y + 10f, 1000f, 24f), "YOUR UPGRADES", 18, Gold);
            y += 38f;
            const float gap = 8f, more = 100f;
            for (int next = 0; next < siegeOwned.Count; y += 36f)
            {
                // As many as fit on this row, then the row is centred.
                bool last = y + 66f > bottom;
                int end = next;
                float row = -gap;
                while (end < siegeOwned.Count && (end == next || row + gap + ChipWidth(siegeOwned[end]) <= EarningsWidth - (last ? more : 0f))) row += gap + ChipWidth(siegeOwned[end++]);
                if (last && end < siegeOwned.Count)
                {
                    SiegeLabel(new Rect(cx + (row - more) * 0.5f + gap, y, more, 30f), $"and {siegeOwned.Count - end} more", 17, SiegeMuted, TextAnchor.MiddleLeft);
                    row += more;
                }
                for (float x = cx - row * 0.5f; next < end; next++)
                {
                    int id = siegeOwned[next];
                    var chip = new Rect(x, y, ChipWidth(id), 30f);
                    Rect(chip, new Color(0.05f, 0.06f, 0.09f, 0.95f));
                    Rect(new Rect(chip.x, chip.y, 4f, chip.height), SiegeBoonCatalog.Get(id).Tint);
                    SiegeLabel(new Rect(chip.x + 14f, chip.y, chip.width - 18f, chip.height), ChipText(id), 18, SiegeText, TextAnchor.MiddleLeft);
                    x += chip.width + gap;
                }
                if (last) return y + 30f;
            }
            return y - 6f;

            string ChipText(int id) => SiegeBoonCatalog.Get(id).Name + (boons.Count(id) > 1 ? $"  x{boons.Count(id)}" : "");
            float ChipWidth(int id) => SiegeWidth(ChipText(id), 18) + 28f;
        }

        // --- Main menu and lobby -------------------------------------------------------------------------------------------------------------------

        enum SiegeScreen { None, Record, Account, Passives, Settings }
        SiegeScreen siegeScreen; // what is open over the main menu; the passives also open over champion select, the settings only there

        // Esc closes whichever is open.
        bool SiegeScreenClosed()
        {
            Event e = Event.current;
            if (e.type != EventType.KeyDown || e.keyCode != KeyCode.Escape) return false;
            e.Use();
            siegeScreen = SiegeScreen.None;
            return true;
        }

        void DrawSiegeScreen(float w, float h)
        {
            if (SiegeScreenClosed()) return;
            switch (siegeScreen)
            {
                case SiegeScreen.Record: DrawSiegeRecord(w, h); break;
                case SiegeScreen.Account: DrawAccountScreen(w, h); break;
                case SiegeScreen.Passives: DrawPassivesScreen(w, h); break;
                case SiegeScreen.Settings: DrawSiegeSettings(w); break;
            }
        }

        GUIStyle SiegeSmallButton => quietButton;

        // Every milestone: what it unlocks, what it asks for, and whether it is done.
        void DrawSiegeRecord(float w, float h)
        {
            var panel = new Rect(w * 0.5f - 600f, 70f, 1200f, h - 140f);
            Frame(panel, Panel, DarkGold);
            SiegeLabel(new Rect(panel.x, panel.y + 16f, panel.width, 56f), "SIEGE UNLOCKS", 42, Gold);
            IReadOnlyList<SiegeMilestone> list = SiegeProfile.Milestones;
            int count = list != null ? list.Count : 0, done = 0;
            for (int i = 0; i < count; i++) if (list[i].Unlocked) done++;
            SiegeLabel(new Rect(panel.x, panel.y + 72f, panel.width, 30f),
                $"{done} / {count} unlocked   ·   best wave {SiegeProfile.BestWave}   ·   victories {SiegeProfile.Victories}", 21, SiegeMuted, TextAnchor.MiddleCenter, false);
            Rect(new Rect(panel.x + 30f, panel.y + 112f, panel.width - 60f, 2f), DarkGold);

            // Rows shrink rather than scroll when the list grows.
            float top = panel.y + 126f, row = Mathf.Min(62f, (panel.yMax - 96f - top) / Mathf.Max(1, count));
            int size = Mathf.Clamp(Mathf.RoundToInt(row * 0.4f), 12, 22);
            for (int i = 0; i < count; i++)
            {
                SiegeMilestone m = list[i];
                var r = new Rect(panel.x + 30f, top + i * row, panel.width - 60f, row - 5f);
                Rect(r, new Color(1f, 1f, 1f, m.Unlocked ? 0.08f : 0.03f));
                Rect(new Rect(r.x, r.y, 5f, r.height), m.Unlocked ? Gold : new Color(0.25f, 0.24f, 0.22f));
                SiegeLabel(new Rect(r.x + 20f, r.y, 430f, r.height), m.Name, size, m.Unlocked ? Color.white : SiegeMuted, TextAnchor.MiddleLeft, true, true);
                SiegeLabel(new Rect(r.x + 465f, r.y, 520f, r.height), m.Requirement, size, m.Unlocked ? SiegeText : SiegeMuted, TextAnchor.MiddleLeft, false, true);
                SiegeLabel(new Rect(r.x, r.y, r.width - 16f, r.height), m.Unlocked ? "UNLOCKED" : "LOCKED", Mathf.Min(size, 18), m.Unlocked ? Gold : SiegeMuted, TextAnchor.MiddleRight);
            }
            if (GUI.Button(new Rect(panel.center.x - 150f, panel.yMax - 76f, 300f, 56f), "CLOSE", button)) siegeScreen = SiegeScreen.None;
        }
    }
}
