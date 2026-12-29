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
            bool open = false, sealedAll = true;
            foreach (SiegeGate gate in game.Gates)
            {
                SiegeGateState state = game.GateState(gate.Lane);
                open |= state == SiegeGateState.Open;
                sealedAll &= state == SiegeGateState.Sealed || state == SiegeGateState.Fallen;
            }
            SiegeWorldLabel(new Rect(r.x, r.y, r.width, 24f), "GATES", 17, open ? Ember : Gold);
            string when = open ? "CAN BE DAMAGED" : !sealedAll ? "SHUT UNTIL THE WAVE" : game.Wave < SiegeGateTuning.FirstWave ? $"SEALED UNTIL WAVE {SiegeGateTuning.FirstWave}" : "SEALED";
            SiegeSide(new Rect(r.x, r.y, r.width, 24f), when, 14, open ? Ember : SiegeMuted);
            if (sealedAll && game.FallenMask == 0) return; // three full bars would only say the same again

            float y = r.y + 28f;
            foreach (SiegeGate gate in game.Gates)
            {
                bool fallen = game.GateState(gate.Lane) == SiegeGateState.Fallen;
                Color lane = SiegeMap.LaneColor(gate.Lane);
                var bar = new Rect(r.x, y, r.width, GateRow - 6f);
                SiegeBar(bar, fallen ? 0f : gate.Health.Normalized, open ? GateOpenFill : GateShutFill, fallen ? GateShutFill : open ? Color.Lerp(DarkGold, Ember, SiegePulse(4f)) : DarkGold);
                Rect(new Rect(bar.x + 3f, bar.y + 3f, 6f, bar.height - 6f), fallen ? lane * 0.5f + new Color(0f, 0f, 0f, 0.5f) : lane);
                var inside = new Rect(bar.x + 18f, bar.y, bar.width - 28f, bar.height);
                SiegeLabel(inside, SiegeMap.LaneName(gate.Lane), 15, fallen ? SiegeMuted : Color.white, TextAnchor.MiddleLeft);
                SiegeLabel(inside, fallen ? "DESTROYED" : GateHealthText(gate), 14, fallen ? SiegeMuted : Color.white, TextAnchor.MiddleRight);
                y += GateRow;
            }

            // What a fall does, while there is time to read it: between two waves.
            if (game.Stage == SiegeStage.Wave || sealedAll) return;
            string text = game.GatesDown == SiegeMap.Lanes - 1
                ? "Destroying the last gate ends the wave's attack, releases a gate warden and brings the final bosses after the wave. Beating them wins the run."
                : "Destroying a gate shuts its lane and releases a gate warden, which heads for the shrine. Once all three are destroyed, the final bosses follow.";
            siegeContent.text = text;
            float height = SiegeStyle(16, TextAnchor.UpperLeft, false, true).CalcHeight(siegeContent, r.width - 20f);
            var box = new Rect(r.x, y + 2f, r.width, height + 14f);
            Frame(box, Panel, DarkGold, 2f);
            SiegeLabel(new Rect(box.x + 10f, box.y + 7f, box.width - 20f, height), text, 16, SiegeText, TextAnchor.UpperLeft, false, true);
        }

        void DrawFinalBosses(Rect r, SiegeGame game)
        {
            SiegeWorldLabel(new Rect(r.x, r.y, r.width, 24f), "FINAL BOSSES", 17, Ember);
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
        }

        static string GateHealthText(SiegeGate gate) => $"{Mathf.CeilToInt(gate.Health.Current)} / {Mathf.CeilToInt(gate.Health.Max)}";

        // At the right end of a line whose left end is a heading over the arena.
        void SiegeSide(Rect r, string text, int size, Color color)
        {
            SiegeLabel(new Rect(r.x + 2f, r.y + 2f, r.width, r.height), text, size, new Color(0f, 0f, 0f, 0.85f), TextAnchor.MiddleRight);
            SiegeLabel(r, text, size, color, TextAnchor.MiddleRight);
        }

        // --- In the arena -----------------------------------------------------------------------------------------------------

        // Over a gate in view that can be hit, or was hit before: its health, where the player is looking.
        void DrawGateBars(float w, float h, SiegeGame game)
        {
            Camera cam = Camera.main;
            if (cam == null || game.Stage != SiegeStage.Wave) return;
            foreach (SiegeGate gate in game.Gates)
            {
                if (game.GateState(gate.Lane) != SiegeGateState.Open) continue;
                Vector3 s = cam.WorldToScreenPoint(gate.transform.position + Vector3.up * (SiegeGate.TargetHeight + 1f));
                var at = new Vector2(s.x / uiScale, (Screen.height - s.y) / uiScale);
                if (s.z <= 0f || at.x < 0f || at.x > w || at.y < 0f || at.y > h - 230f) continue;
                // Below what is stacked at the top of the screen, and clear of the panels at the sides.
                const float width = 220f;
                float x = Mathf.Clamp(at.x - width * 0.5f, SidePanel + 14f, w - SidePanel - 14f - width), y = Mathf.Max(at.y, 236f);
                SiegeWorldLabel(new Rect(x, y - 26f, width, 24f), "GATE", 17, Ember);
                SiegeBar(new Rect(x, y, width, 22f), gate.Health.Normalized, GateOpenFill, Color.Lerp(DarkGold, Ember, SiegePulse(4f)));
                SiegeWorldLabel(new Rect(x, y, width, 22f), GateHealthText(gate), 15, Color.white);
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
            game.InFinale && !game.Endless ? $"FINAL BOSS {game.FinaleNumber} / {game.FinaleBosses}"
            : game.Endless || game.FinaleAhead ? $"WAVE {game.Wave}" : $"WAVE {game.Wave} / {SiegeTuning.WaveCount}";

        // The line under the shrine's bar once the last gate is down; null before.
        static string FinaleRiskLine(SiegeGame game)
        {
            if (!game.FinaleAhead) return null;
            if (!game.InFinale) return "ALL GATES DESTROYED   ·   The final bosses follow this wave";
            string name = SiegeBosses.Name(game.FinaleBossOf(game.Wave)).ToUpperInvariant();
            return game.Wave == game.FinaleLast ? $"{name}   ·   The last boss. Beating it wins the run"
                : $"{name}   ·   Killing {(SiegeDifficulty.BossesReturn(game.Tier) ? "each" : "the")} boss earns each player {SiegeTuning.BoonPicks} upgrades";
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
