using Anathema.Siege;
using UnityEngine;

namespace Anathema.Net
{
    // What Siege shows of its breakable gates: the panel in the upper left corner, the bar over a gate that can be hit, the way
    // to a gate warden and to a final boss, and the wording that changes once the last gate is down.
    public partial class NetGame
    {
        static readonly Color GateOpenFill = new Color(0.80f, 0.36f, 0.10f), GateShutFill = new Color(0.36f, 0.30f, 0.27f);

        // --- The panel ------------------------------------------------------------------------------------------------------

        const float GatePanelY = 88f, GateRow = 30f; // level with the list on the other side (DrawSiegeList)

        // Until the last gate falls: each gate and whether it can be damaged. After that: the final bosses, and which are left.
        void DrawSiegeGates(SiegeGame game)
        {
            if (game.Victory || game.Gates.Count == 0) return;
            var r = new Rect(26f, GatePanelY, SidePanel - 26f, 0f);
            if (game.FinaleAhead) DrawFinalBosses(r, game);
            else DrawGateRows(r, game);
        }

        void DrawGateRows(Rect r, SiegeGame game)
        {
            bool open = false;
            foreach (SiegeGate gate in game.Gates) open |= game.GateState(gate.Lane) == SiegeGateState.Open;
            SiegeHeading(new Rect(r.x, r.y, r.width, 24f), "GATES", 17, open ? Ember : Gold, TextAnchor.MiddleLeft);
            // Not "shut" or "closed" for a gate that stands: those words are kept for a lane that is, for good.
            string when = open ? "OPEN: CAN BE DAMAGED" : game.Stage == SiegeStage.Wave ? "LOCKED UNTIL NEXT WAVE" : "OPEN DURING A WAVE";
            SiegeHeading(new Rect(r.x, r.y, r.width, 24f), when, 14, open ? Ember : SiegeMuted, TextAnchor.MiddleRight);

            float y = r.y + 28f;
            foreach (SiegeGate gate in game.Gates)
            {
                SiegeGateState state = game.GateState(gate.Lane);
                bool fallen = state == SiegeGateState.Fallen;
                open = state == SiegeGateState.Open;
                Color lane = SiegeMap.LaneColor(gate.Lane);
                var bar = new Rect(r.x, y, r.width, GateRow - 6f);
                SiegeBar(bar, fallen ? 0f : gate.Health.Normalized, open ? GateOpenFill : GateShutFill, fallen ? GateShutFill : open ? Color.Lerp(DarkGold, Ember, SiegePulse(4f)) : DarkGold);
                Rect(new Rect(bar.x + 3f, bar.y + 3f, 6f, bar.height - 6f), fallen ? lane * 0.5f + new Color(0f, 0f, 0f, 0.5f) : lane);
                var inside = new Rect(bar.x + 18f, bar.y, bar.width - 28f, bar.height);
                SiegeLabel(inside, SiegeMap.LaneName(gate.Lane), 15, fallen ? SiegeMuted : Color.white, TextAnchor.MiddleLeft);
                SiegeLabel(inside, GateRowText(game, gate), 14, fallen ? SiegeGreen : Color.white, TextAnchor.MiddleRight);
                y += GateRow;
            }

            if (game.GatesDown > 0)
            {
                SiegeHeading(new Rect(r.x, y - 2f, r.width, 24f), $"ENEMIES: +{Percent(game.GateScale - 1f)}% HEALTH, DAMAGE", 14, Ember, TextAnchor.MiddleLeft);
                y += 24f;
            }

            // What a fall does: in short while there is something to hit, in full while there is time to read it.
            if (game.Stage == SiegeStage.Wave) GatePanelText(r.x, y + 2f, r.width, GateAimText(game));
            else GatePanelText(r.x, y + 2f, r.width, GateRulesText(game) + FinaleStrengthText(game));
        }

        static string GateRowText(SiegeGame game, SiegeGate gate) =>
            game.GateState(gate.Lane) == SiegeGateState.Fallen ? "CLOSED" : GateHealthText(gate);

        static string GateAimText(SiegeGame game) => game.GatesDown < SiegeMap.Lanes - 1 ? "Destroy a gate to close its lane for the rest of the run."
            : $"Destroy the {(SiegeMap.Lanes == 1 ? "" : "last ")}gate to close {(SiegeMap.Lanes == 1 ? "the" : "its")} lane and bring the final bosses.";

        static string GateRulesText(SiegeGame game)
        {
            if (game.GatesDown == SiegeMap.Lanes - 1)
                return $"Destroying the {(SiegeMap.Lanes == 1 ? "" : "last ")}gate closes {(SiegeMap.Lanes == 1 ? "the" : "its")} lane, releases a gate warden and brings the final bosses after the wave. Only beating them wins the run."
                    + (game.EventsOver ? "" : " Events that haven't been held by then are skipped.");
            return "Destroying a gate closes its lane for the rest of the run: the enemies use the other lanes. It also releases a gate warden and gives enemies "
                + $"{Percent(SiegeGateTuning.EnemyGrowth)}% more health and damage. With all {(SiegeMap.Lanes == 2 ? "two" : "three")} lanes closed, the final bosses follow. Only beating them wins the run.";
        }

        void GatePanelText(float x, float y, float width, string text)
        {
            siegeContent.text = text;
            float height = SiegeStyle(16, TextAnchor.UpperLeft, false, true).CalcHeight(siegeContent, width - 20f);
            var box = new Rect(x, y, width, height + 14f);
            Frame(box, Panel, DarkGold, 2f);
            SiegeLabel(new Rect(box.x + 10f, box.y + 7f, box.width - 20f, height), text, 16, SiegeText, TextAnchor.UpperLeft, false, true);
        }

        void DrawFinalBosses(Rect r, SiegeGame game)
        {
            SiegeHeading(new Rect(r.x, r.y, r.width, 24f), "FINAL BOSSES", 17, Ember, TextAnchor.MiddleLeft);
            float y = r.y + 28f;
            for (int wave = game.FinaleFrom; wave <= game.FinaleLast; wave++, y += GateRow)
            {
                bool now = wave == game.Wave && game.Stage == SiegeStage.Wave;
                bool beaten = wave < game.Wave || wave == game.Wave && game.Stage != SiegeStage.Wave && game.Stage != SiegeStage.Warmup;
                Color tint = now ? Color.white : beaten ? SiegeMuted : SiegeText;
                var row = new Rect(r.x, y, r.width, GateRow - 6f);
                Frame(row, now ? new Color(0.36f, 0.08f, 0.06f, 0.92f) : Panel, now ? Ember : DarkGold, 2f);
                var inside = new Rect(row.x + 12f, row.y, row.width - 22f, row.height);
                SiegeLabel(inside, SiegeBosses.Name(game.FinaleBossOf(wave)), 15, tint, TextAnchor.MiddleLeft);
                SiegeLabel(inside, now ? "FIGHTING" : beaten ? "DEFEATED" : wave == game.FinaleLast ? "LAST" : "", 13, now ? Ember : SiegeMuted, TextAnchor.MiddleRight);
            }
            // How to keep the shrine standing, which is what a finale is lost by.
            if (game.Stage != SiegeStage.Wave)
                GatePanelText(r.x, y + 2f, r.width, "A final boss attacks the shrine after each hit it lands on a hero, and while no hero is near it. Its hits on the shrine deal "
                    + $"{SiegeGateTuning.FinaleShrine:0.#} times the usual damage.");
        }

        static string GateHealthText(SiegeGate gate) => $"{Mathf.CeilToInt(gate.Health.Current)} / {Mathf.CeilToInt(gate.Health.Max)}";

        // What the team has to weigh up: the final bosses don't get easier by coming early, so they are measured against now.
        static string FinaleStrengthText(SiegeGame game)
        {
            float health = SiegeGateTuning.FinaleHealthOf(SiegeEnemyKind.BossBreaker, NetPlayer.All.Count) * game.Modifiers.EnemyHealth;
            float last = SiegeGateTuning.FinaleHealthOf(SiegeEnemyKind.BossGatemaster, NetPlayer.All.Count) * game.Modifiers.EnemyHealth;
            float harder = SiegeTuning.DamageGrowth(SiegeGateTuning.FinaleStrength) / (SiegeTuning.DamageGrowth(game.Wave) * game.GateScale);
            return $"\n\nThey are just as strong on every wave, meant for heroes of about level {SiegeGateTuning.FinaleLevel}: {health:N0} health each, the last one {last:N0}"
                + (Mathf.Abs(harder - 1f) >= 0.05f ? $", and {harder:0.0} times the damage of this wave's enemies." : ".");
        }

        // As SiegeWorldLabel, at one end of its line.
        void SiegeHeading(Rect r, string text, int size, Color color, TextAnchor anchor)
        {
            SiegeLabel(new Rect(r.x + 2f, r.y + 2f, r.width, r.height), text, size, new Color(0f, 0f, 0f, 0.85f), anchor);
            SiegeLabel(r, text, size, color, anchor);
        }

        // --- In the arena -----------------------------------------------------------------------------------------------------

        // Over a gate in view that can be hit: its health, where the player is looking. Someone who stands right in front of it has
        // its top above the edge of the screen; the bar then stays at the edge.
        const float GateBarNear = 16f; // metres
        void DrawGateBars(float w, float h, SiegeGame game)
        {
            Camera cam = Camera.main;
            if (cam == null || game.Stage != SiegeStage.Wave) return;
            foreach (SiegeGate gate in game.Gates)
            {
                if (game.GateState(gate.Lane) != SiegeGateState.Open) continue;
                Vector3 foot = gate.transform.position, s = cam.WorldToScreenPoint(foot + Vector3.up * (SiegeGate.TargetHeight + 1f));
                var at = new Vector2(s.x / uiScale, (Screen.height - s.y) / uiScale);
                bool near = NetPlayer.Local != null && Vector3.Distance(NetPlayer.Local.transform.position, foot) < GateBarNear;
                if (s.z <= 0f || !near && (at.x < 0f || at.x > w || at.y < 0f || at.y > h - 230f)) continue;
                // Below what is stacked at the top of the screen, and clear of the panels at the sides.
                const float width = 220f;
                float x = Mathf.Clamp(at.x - width * 0.5f, SidePanel + 14f, w - SidePanel - 14f - width), y = Mathf.Clamp(at.y, siegeBosses.Count > 0 ? 200f : 176f, h - 260f);
                SiegeWorldLabel(new Rect(x - 80f, y - 26f, width + 160f, 24f), "DESTROY IT TO CLOSE THE LANE", 17, Ember);
                SiegeBar(new Rect(x, y, width, 22f), gate.Health.Normalized, GateOpenFill, Color.Lerp(DarkGold, Ember, SiegePulse(4f)));
                SiegeWorldLabel(new Rect(x, y, width, 22f), GateHealthText(gate), 15, Color.white);
            }
        }

        // On the bars in the mouth of a closed lane, while they are in view (SiegeLaneClosure). And where the next final boss will
        // appear, since no lane points to it.
        void DrawClosedLanes(float w, float h, SiegeGame game)
        {
            if (game.Stage != SiegeStage.Warmup && game.Stage != SiegeStage.Wave) return;
            if (game.Stage == SiegeStage.Warmup && game.InFinale)
                SiegePointer(w, h, game.FinalePlace() + Vector3.up * 1.5f, SiegeBosses.Name(game.FinaleBossOf(game.Wave)).ToUpperInvariant(), Color.Lerp(Ember, SiegeRed, SiegePulse(5f)), true);
            Camera cam = Camera.main;
            if (cam == null) return;
            foreach (SiegeGate gate in game.Gates)
            {
                if (game.GateState(gate.Lane) != SiegeGateState.Fallen) continue;
                if (game.Stage == SiegeStage.Warmup)
                {
                    // Beside the arrows to the lanes the next wave uses: grey and still, so it can't be taken for one of them.
                    SiegePointer(w, h, SiegeLaneClosure.Mouth(gate.Lane), SiegeMap.LaneName(gate.Lane) + " CLOSED", SiegeMuted, true);
                    continue;
                }
                Vector3 s = cam.WorldToScreenPoint(SiegeLaneClosure.Mouth(gate.Lane));
                var at = new Vector2(s.x / uiScale, (Screen.height - s.y) / uiScale);
                // Under the panels it couldn't be read, and it would be in their way.
                if (s.z <= 0f || at.x < SidePanel + 110f || at.x > w - SidePanel - 110f || at.y < 200f || at.y > h - 250f) continue;
                SiegeWorldLabel(new Rect(at.x - 160f, at.y - 16f, 320f, 32f), SiegeMap.LaneName(gate.Lane) + " CLOSED", 20, SiegeText);
            }
        }

        // The way to a gate warden out of view: it heads for the shrine whether or not anyone is there. And to a final boss,
        // who is alone on the field.
        void DrawGatePointers(float w, float h, SiegeGame game)
        {
            foreach (SiegeEnemy e in SiegeEnemy.All)
            {
                if (e == null || e.Health.IsDead) continue;
                bool warden = e.Kind == SiegeEnemyKind.GateWarden;
                if (!warden && !(game.InFinale && e.IsBoss)) continue;
                SiegePointer(w, h, e.transform.position + Vector3.up * 1.5f, e.DisplayName.ToUpperInvariant(), Color.Lerp(Ember, SiegeRed, SiegePulse(6f)), false);
            }
        }

        // --- Wording ------------------------------------------------------------------------------------------------------------

        static string SiegeWaveText(SiegeGame game) =>
            game.InFinale ? $"FINAL BOSS {game.FinaleNumber} / {game.FinaleBosses}" : $"WAVE {game.Wave}";

        // The line under the shrine's bar once the last gate is down; null before.
        static string FinaleRiskLine(SiegeGame game)
        {
            if (!game.FinaleAhead) return null;
            if (!game.InFinale) return (SiegeMap.Lanes == 1 ? "THE LANE IS CLOSED" : "ALL LANES CLOSED") + "   ·   The final bosses follow this wave";
            string name = SiegeBosses.Name(game.FinaleBossOf(game.Wave)).ToUpperInvariant();
            return game.Wave == game.FinaleLast ? $"{name}   ·   The last boss. Beating it wins the run"
                : $"{name}   ·   Killing {(SiegeGateTuning.HasSecond(game.FinaleFrom, game.Wave, game.Tier) ? "each" : "the")} boss earns each player {SiegeTuning.BoonPicks} upgrades";
        }

        // Which boss the next upgrades wait for.
        static string NextUpgradesText(SiegeGame game, int wave) =>
            game.IsFinale(wave) && game.FinaleAhead ? $"final boss {wave - game.FinaleFrom + 1}" : $"boss of wave {wave}";

        // What the upgrades on screen were earned with. A warden may have fallen in a boss's wave as well.
        static string UpgradesEarnedText(SiegeGame game) =>
            game.InFinale || SiegeTuning.IsBossWave(game.Wave) ? "BOSS DEFEATED" : "GATE WARDEN DEFEATED";

        // How many upgrades the last boss earned, chosen only if the players go on.
        static int UpgradesAfterVictory(SiegeGame game) =>
            SiegeTuning.BoonPicks * ((game.InFinale ? SiegeDifficulty.BossesReturn(game.Tier) : SiegeDifficulty.HasSecondBoss(game.Tier, game.Wave)) ? 2 : 1);
    }
}
