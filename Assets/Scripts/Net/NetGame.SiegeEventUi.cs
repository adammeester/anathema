using Anathema.Siege;
using UnityEngine;

namespace Anathema.Net
{
    // What Siege draws for its special events: the way to the next ones while waves are on, then what an event asks and pays,
    // the choice of prize before a duel, the time left, the opponent, and how it went. Like the rest of the HUD it only reads
    // SiegeGame; the chosen prize goes back through ChoosePrize.
    public partial class NetGame
    {
        static Color EventTint(SiegeEventKind kind) =>
            kind == SiegeEventKind.Survival ? Ember : kind == SiegeEventKind.Farming ? GoldText : kind == SiegeEventKind.Mirror ? SiegeCurse : SiegeHold;

        // --- Before one -------------------------------------------------------------------------------------------------------

        // At the head of the list at the right edge: the next fixed event and the kills to the next duel, each with its rules
        // when pointed at. The first is there from the start, so nothing about an event comes as a surprise.
        void DrawEventRows(SiegeGame game, float x, ref float y, float width, float row, bool canHover, ref string tipTitle, ref string tipText, ref Color tipTint, ref float tipY)
        {
            if (game.Stage == SiegeStage.Event || game.EventsOver || game.Stage == SiegeStage.GoOn) return;
            // Until the upgrades are chosen the number is still the cleared wave's; from the vote on it is the coming one's.
            int from = game.Stage == SiegeStage.Boons ? game.Wave + 1 : game.Wave;
            int next = SiegeEventTuning.NextFixed(from);
            bool duel = game.DuelAt > 0 && from < SiegeTuning.WaveCount;
            if (next == 0 && !duel) return;

            SiegeWorldLabel(new Rect(x, y, width, 24f), "EVENTS", 17, Gold);
            y += 26f;
            if (next > 0)
            {
                SiegeEventKind kind = SiegeEventTuning.After(next);
                EventRow(game, kind, next == game.Wave ? "after this wave" : $"after wave {next}", 0f, next, x, ref y, width, row, canHover, ref tipTitle, ref tipText, ref tipTint, ref tipY);
            }
            if (duel)
            {
                SiegeEventKind kind = SiegeEventTuning.DuelKind(game.DuelsHeld);
                string when = !game.DuelOpen ? $"{game.Kills} / {game.DuelAt} kills" : game.DuelWave == game.Wave ? "after this wave" : $"after wave {game.DuelWave}";
                EventRow(game, kind, when, Mathf.Clamp01(game.Kills / (float)game.DuelAt), 0, x, ref y, width, row, canHover, ref tipTitle, ref tipText, ref tipTint, ref tipY);
            }
            y += 8f;
        }

        void EventRow(SiegeGame game, SiegeEventKind kind, string when, float share, int wave, float x, ref float y, float width, float row, bool canHover,
            ref string tipTitle, ref string tipText, ref Color tipTint, ref float tipY)
        {
            Color tint = EventTint(kind);
            var r = new Rect(x, y, width, row - 3f);
            Rect(r, new Color(0.05f, 0.06f, 0.09f, 0.72f));
            if (share > 0f) Rect(new Rect(r.x, r.y, r.width * share, r.height), new Color(tint.r * 0.45f, tint.g * 0.45f, tint.b * 0.45f, 0.6f));
            Rect(new Rect(r.x, r.y, 4f, r.height), tint);
            SiegeLabel(new Rect(r.x + 12f, r.y, 130f, r.height), SiegeEventTuning.Title(kind), 16, SiegeText, TextAnchor.MiddleLeft);
            SiegeLabel(new Rect(r.x + 130f, r.y, r.width - 138f, r.height), when, 15, share >= 1f ? Gold : SiegeMuted, TextAnchor.MiddleRight);
            if (canHover && r.Contains(Event.current.mousePosition))
            {
                tipTitle = SiegeEventTuning.Title(kind);
                tipText = SiegeEventTuning.Goal(kind) + ".\n" + (SiegeEventTuning.IsDuel(kind) ? $"Opens after {game.DuelAt} kills by all players together, once the wave is cleared.\n" : "")
                          + "Reward: " + SiegeEventTuning.Reward(kind, wave, game.RewardScale) + ".";
                tipTint = tint;
                tipY = r.y;
            }
            y += row;
        }

        // --- During one --------------------------------------------------------------------------------------------------------

        // In the place of the wave and the shrine, which has nothing to fear while an event is on.
        void DrawEventTop(float w, SiegeGame game)
        {
            float cx = w * 0.5f;
            Color tint = EventTint(game.Event);
            var strip = new Rect(cx - 230f, 12f, 460f, 46f);
            Frame(strip, Panel, new Color(tint.r * 0.6f, tint.g * 0.6f, tint.b * 0.6f));
            var inside = new Rect(strip.x + 18f, strip.y, strip.width - 36f, strip.height);
            SiegeLabel(inside, SiegeEventTuning.Name(game.Event), 26, tint, TextAnchor.MiddleLeft);
            string status = game.EventPhase == SiegeEventPhase.Over ? "OVER"
                : !game.EventFighting ? $"BEGINS IN {Mathf.CeilToInt(game.StageRemaining)}"
                : game.Event == SiegeEventKind.Farming ? $"{game.EventTotal - game.EventLeft} / {game.EventTotal} KILLED" : "";
            SiegeLabel(inside, status, 22, SiegeText, TextAnchor.MiddleRight);
            if (!game.EventFighting) return;

            // The time left, which is what every event is about.
            float left = game.StageRemaining;
            var bar = new Rect(cx - 230f, 64f, 460f, 34f);
            // Running out is good news only for whoever has to last.
            bool late = left < 10f, last = game.Event == SiegeEventKind.Survival;
            Color fill = late ? Color.Lerp(last ? new Color(0.2f, 0.5f, 0.25f) : new Color(0.68f, 0.1f, 0.12f), last ? SiegeGreen : SiegeRed, 0.5f * SiegePulse(7f)) : new Color(tint.r * 0.5f, tint.g * 0.5f, tint.b * 0.5f);
            SiegeBar(bar, left / game.EventPhaseSeconds, fill, DarkGold);
            SiegeWorldLabel(bar, $"{Mathf.CeilToInt(left)} SECONDS LEFT", 21, Color.white);
            float y = 104f;

            if (!SiegeEventTuning.IsDuel(game.Event)) return;
            SiegeEnemy opponent = OpponentInView(game);
            if (opponent != null)
            {
                var health = new Rect(cx - 330f, y + 30f, 660f, 28f);
                bool open = opponent.Staggered;
                string name = (opponent.DisplayName ?? "").ToUpperInvariant();
                SiegeWorldLabel(new Rect(health.x - 50f, y, health.width + 100f, 28f), open ? $"{name}   ·   STAGGERED  (+{Percent(SiegeTuning.StaggerDamage - 1f)}% DAMAGE TAKEN)" : name, 22, open ? Gold : SiegeRed);
                SiegeBar(health, opponent.Health.Normalized, open ? Color.Lerp(Gold, Color.white, 0.4f * SiegePulse(10f)) : new Color(0.68f, 0.10f, 0.12f), open ? Gold : DarkGold);
                SiegeWorldLabel(health, $"{Mathf.CeilToInt(opponent.Health.Current)} / {Mathf.CeilToInt(opponent.Health.Max)}", 17, Color.white);
            }
            if (NetPlayer.All.Count > 1) DrawDuelists(cx, y + 64f, game);
        }

        // The opponent in the arena this player looks at: their own, or after a fall that of whoever they watch.
        SiegeEnemy OpponentInView(SiegeGame game)
        {
            NetPlayer seen = NetPlayer.Local != null && NetPlayer.Local.Health.IsDead && spectateTarget != null ? spectateTarget : NetPlayer.Local;
            if (seen == null) return null;
            int arena = game.EntrantOf(seen.OwnerClientId).Arena;
            foreach (SiegeEnemy e in SiegeEnemy.All)
                if (e != null && !e.Health.IsDead && SiegeEventEnemies.IsDuelist(e.Kind) && SiegeArenas.At(e.transform.position) == arena) return e;
            return null;
        }

        // How everybody's duel is going, one column per player.
        void DrawDuelists(float cx, float y, SiegeGame game)
        {
            var box = new Rect(cx - 330f, y, 660f, 32f);
            Frame(box, Panel, DarkGold, 2f);
            float col = (box.width - 28f) / Mathf.Max(1, NetPlayer.All.Count), x = box.x + 14f;
            foreach (NetPlayer p in NetPlayer.All)
            {
                if (p == null) continue;
                SiegeEventState state = game.EntrantOf(p.OwnerClientId).State;
                string how = state == SiegeEventState.Won ? "won" : state == SiegeEventState.Lost ? "lost" : "fighting";
                SiegeFit(new Rect(x, y, col - 8f, 32f), $"{NameOf(p.OwnerClientId)}: {how}", 16, state == SiegeEventState.Won ? SiegeGreen : state == SiegeEventState.Lost ? SiegeRed : SiegeText);
                x += col;
            }
        }

        // Where the opponent is, once out of view.
        void DrawEventPointer(float w, float h, SiegeGame game)
        {
            SiegeEnemy enemy = null;
            if (SiegeEventTuning.IsDuel(game.Event)) enemy = OpponentInView(game);
            else foreach (SiegeEnemy e in SiegeEnemy.All) if (e != null && e.Kind == SiegeEnemyKind.Giant) enemy = e;
            if (enemy != null) SiegePointer(w, h, enemy.transform.position + Vector3.up, (enemy.DisplayName ?? "").ToUpperInvariant(), SiegeRed, false);
        }

        // The middle of the screen: what is coming, the prizes, the countdown and the outcome.
        void DrawSiegeEvent(float w, float h, SiegeGame game)
        {
            int seconds = Mathf.CeilToInt(game.StageRemaining);
            switch (game.EventPhase)
            {
                case SiegeEventPhase.Call:
                    if (game.ChoosingPrize) DrawPrizes(w, h, game, seconds);
                    else DrawEventRules(w, game, seconds);
                    break;
                case SiegeEventPhase.Ready:
                    // Above whoever stands in the middle of the screen, where the banner for its beginning will be.
                    Rect(new Rect(0f, 176f, w, 136f), new Color(0f, 0f, 0f, 0.6f));
                    SiegeLabel(new Rect(0f, 182f, w, 36f), SiegeEventTuning.Goal(game.Event), 26, SiegeText);
                    SiegeLabel(new Rect(0f, 214f, w, 96f), seconds.ToString(), 84, EventTint(game.Event));
                    break;
                case SiegeEventPhase.Fight:
                    // Done before the others are.
                    if (NetPlayer.Local != null && !NetPlayer.Local.Health.IsDead && game.Mine.State == SiegeEventState.Won)
                        DrawOutcome(w, "DUEL WON", PrizeLine(game), SiegeGreen, "Waiting for the other players");
                    break;
                case SiegeEventPhase.Over:
                    DrawEventResult(w, game);
                    break;
            }
        }

        void DrawEventRules(float w, SiegeGame game, int seconds)
        {
            Color tint = EventTint(game.Event);
            bool duel = SiegeEventTuning.IsDuel(game.Event);
            var box = new Rect(w * 0.5f - 400f, 300f, 800f, 258f);
            Frame(box, new Color(0.05f, 0.06f, 0.09f, 0.95f), tint);
            SiegeLabel(new Rect(box.x, box.y + 12f, box.width, 50f), SiegeEventTuning.Name(game.Event), 40, tint);
            SiegeFit(new Rect(box.x + 24f, box.y + 64f, box.width - 48f, 32f), SiegeEventTuning.Goal(game.Event), 24, SiegeText);
            Rect(new Rect(box.x + 60f, box.y + 108f, box.width - 120f, 2f), DarkGold);
            SiegeLabel(new Rect(box.x + 30f, box.y + 120f, 130f, 30f), "REWARD", 17, SiegeGreen, TextAnchor.MiddleLeft);
            SiegeFit(new Rect(box.x + 165f, box.y + 120f, box.width - 195f, 30f), duel && game.Mine.Prize >= 0 ? PrizeName(game) : game.EventReward, 20, SiegeText, TextAnchor.MiddleLeft);
            SiegeLabel(new Rect(box.x + 30f, box.y + 152f, 130f, 30f), "IF YOU FALL", 17, SiegeRed, TextAnchor.MiddleLeft);
            SiegeFit(new Rect(box.x + 165f, box.y + 152f, box.width - 195f, 30f), SiegeEventTuning.Falling(game.Event, NetPlayer.All.Count <= 1), 20, SiegeText, TextAnchor.MiddleLeft);
            int choosing = 0;
            if (duel) foreach (SiegeEntrant e in game.Entrants.Values) if (e.Prize < 0) choosing++;
            string wait = choosing > 0 ? $"Waiting for {Plural(choosing, "player")} to choose   ·   {seconds} s" : $"The shrine can't be attacked meanwhile   ·   begins in {seconds}";
            SiegeLabel(new Rect(box.x, box.y + 204f, box.width, 32f), wait, 20, SiegeMuted, TextAnchor.MiddleCenter, false);
        }

        // --- The prizes of a duel ---------------------------------------------------------------------------------------------------

        void DrawPrizes(float w, float h, SiegeGame game, int seconds)
        {
            System.Collections.Generic.IReadOnlyList<int> prizes = SiegeEventTuning.Prizes(game.Event);
            DrawCardHeader(w, h, $"{SiegeEventTuning.Name(game.Event)}   ·   CHOOSE THE ARTEFACT TO FIGHT FOR",
                $"{SiegeEventTuning.Goal(game.Event)}   ·   losing costs nothing else   ·   chosen at random in {seconds} s", game.StageRemaining, SiegeEventTuning.PrizeSeconds, true);
            int chosen = CardKey(prizes.Count);
            for (int i = 0; i < prizes.Count; i++)
            {
                Rect r = CardRect(w, i, prizes.Count);
                SiegeItem item = SiegeItemCatalog.Get(prizes[i]);
                if (item == null) { if (DrawCardFrame(r, i, DarkGold, false)) chosen = i; continue; } // from a newer server: still selectable
                Color tint = TierColor(item);
                if (DrawCardFrame(r, i, tint, true)) chosen = i;
                const float icon = 104f;
                ItemIcon(new Rect(r.x + (r.width - icon) * 0.5f, r.y + 14f, icon, icon), item, item.Slot);
                SiegeFit(new Rect(r.x + 16f, r.y + 124f, r.width - 32f, 38f), item.Name, 28, Color.white);
                Rect(new Rect(r.x + 36f, r.y + 166f, r.width - 72f, 2f), DarkGold);
                SiegeParagraph(new Rect(r.x + 22f, r.y + 176f, r.width - 44f, 112f), item.Effect, 21, 14, SiegeText);
                SiegeParagraph(new Rect(r.x + 18f, r.y + 292f, r.width - 36f, 56f), SiegeStatKind.Describe(item.Stats), 17, 13, Gold, TextAnchor.MiddleCenter);
            }
            if (chosen >= 0) game.ChoosePrize(chosen);
        }

        static SiegeItem PrizeOf(SiegeGame game)
        {
            System.Collections.Generic.IReadOnlyList<int> prizes = SiegeEventTuning.Prizes(game.Event);
            int prize = game.Mine.Prize;
            return prize >= 0 && prize < prizes.Count ? SiegeItemCatalog.Get(prizes[prize]) : null;
        }

        static string PrizeName(SiegeGame game) => PrizeOf(game)?.Name ?? "";
        static string PrizeLine(SiegeGame game) => PrizeOf(game) != null ? $"You now wear {PrizeOf(game).Name}" : "";

        // --- After one ---------------------------------------------------------------------------------------------------------------

        void DrawEventResult(float w, SiegeGame game)
        {
            bool won = game.Mine.State == SiegeEventState.Won;
            switch (game.Event)
            {
                case SiegeEventKind.Survival:
                    if (won) DrawOutcome(w, "SURVIVED", $"+{game.EventGold} gold, and experience", SiegeGreen, "");
                    else DrawOutcome(w, "FALLEN", "No bonus. Nothing else is lost", SiegeRed, "");
                    break;
                case SiegeEventKind.Farming:
                    DrawOutcome(w, $"{game.EventTotal - game.EventLeft} / {game.EventTotal} KILLED", $"+{game.EventGold} gold, and experience", GoldText, "");
                    break;
                default:
                    if (won) DrawOutcome(w, "DUEL WON", PrizeLine(game), SiegeGreen, "");
                    else DrawOutcome(w, "DUEL LOST", "No artefact. Nothing else is lost", SiegeRed, "");
                    break;
            }
        }

        void DrawOutcome(float w, string title, string line, Color tint, string below)
        {
            SiegeItem prize = SiegeGame.Current.Mine.State == SiegeEventState.Won ? PrizeOf(SiegeGame.Current) : null;
            var strip = new Rect(0f, 304f, w, below.Length > 0 ? 144f : 116f);
            Rect(strip, new Color(0f, 0f, 0f, 0.6f));
            Rect(new Rect(0f, strip.y, w, 2f), tint);
            Rect(new Rect(0f, strip.yMax - 2f, w, 2f), tint);
            SiegeLabel(new Rect(0f, strip.y + 4f, w, 62f), title, 46, tint);
            float text = SiegeWidth(line, 24);
            if (prize != null) ItemIcon(new Rect(w * 0.5f - text * 0.5f - 56f, strip.y + 62f, 46f, 46f), prize, prize.Slot);
            SiegeLabel(new Rect(0f, strip.y + 68f, w, 34f), line, 24, SiegeText);
            if (below.Length > 0) SiegeLabel(new Rect(0f, strip.y + 108f, w, 28f), below, 19, SiegeMuted, TextAnchor.MiddleCenter, false);
        }
    }
}
