using System.Collections.Generic;
using Anathema.Net;
using Unity.Netcode;
using UnityEngine;

namespace Anathema.Siege
{
    // Breakable gates and the finale behind them (SiegeGateTuning has the rules in short and the numbers). The server decides;
    // the other machines are told with the rest of the state (WriteGates).
    public partial class SiegeGame
    {
        // --- What the HUD shows (every machine) -------------------------------------------------------------------------

        public IReadOnlyList<SiegeGate> Gates => breakable;
        readonly List<SiegeGate> breakable = new List<SiegeGate>(); // by lane

        readonly List<SiegeLaneClosure> closures = new List<SiegeLaneClosure>(); // likewise

        public int FallenMask { get; private set; }  // a bit per lane whose gate is down; none once they are rebuilt after a victory
        public int GatesDown { get; private set; }   // destroyed in this run, whether or not they were rebuilt since
        // Of the enemies that come from now on. The gates destroyed count, not those that are down: rebuilding them after a victory
        // doesn't bring the first theme back.
        public SiegeTheme Theme => SiegeThemes.After(GatesDown);
        public int FinaleFrom { get; private set; }  // the wave the first of the final bosses counts as; 0 until the last gate falls
        bool gatesOpen;                              // enemies are still on their way through them, so they can be damaged

        public int FinaleBosses => FinaleFrom > 0 ? SiegeGateTuning.FinaleLength(FinaleFrom) : 0;
        public int FinaleLast => FinaleFrom > 0 ? FinaleFrom + FinaleBosses - 1 : 0;
        public bool IsFinale(int wave) => FinaleFrom > 0 && wave >= FinaleFrom && wave <= FinaleLast;
        public bool InFinale => IsFinale(Wave);
        // The last gate is down and the final bosses are still to be beaten.
        public bool FinaleAhead => FinaleFrom > 0 && !Victory;
        // Which of the final bosses this wave is, from 1.
        public int FinaleNumber => InFinale ? Wave - FinaleFrom + 1 : 0;
        public SiegeEnemyKind FinaleBossOf(int wave) => Cast(SiegeGateTuning.FinaleBoss(FinaleFrom, wave));

        // The wave whose end is the victory, or was; 0 while a gate stands, since only the final bosses' fall wins a run.
        public int WonAt => FinaleLast;

        public SiegeGateState GateState(int lane) =>
            (FallenMask & 1 << lane) != 0 ? SiegeGateState.Fallen
            : Victory ? SiegeGateState.Sealed
            : gatesOpen && Stage == SiegeStage.Wave && (BreachMask & 1 << lane) != 0 ? SiegeGateState.Open : SiegeGateState.Closed;

        // The wave whose growth the enemies on the field have.
        public int StrengthWave => InFinale ? SiegeGateTuning.FinaleStrength : Wave;
        // What the destroyed gates have made of their health and damage, on top of that.
        public float GateScale => InFinale ? 1f : SiegeGateTuning.EnemyScale(GatesDown);
        // What one enemy's blows are multiplied by. Null for damage nobody deals.
        public float DamageScaleOf(SiegeEnemy enemy)
        {
            if (enemy == null) return EnemyDamageScale;
            if (enemy.Kind == SiegeEnemyKind.GateWarden) return SiegeTuning.DamageGrowth(Mathf.Max(Wave, enemy.StrengthWave)) * GateScale * Modifiers.EnemyDamage;
            float scale = EnemyDamageScale * (enemy.Kind == SiegeEnemyKind.BossGatemaster ? SiegeGateTuning.LastBossDamage : 1f);
            return InFinale && enemy.LeadsWave ? Mathf.Min(scale, SiegeGateTuning.FinaleMostScale) : scale;
        }

        // Bosses that have fallen by the end of a wave, those of the finale included. Never less than before for a later wave.
        int BossesBy(int waves)
        {
            if (FinaleFrom == 0 || waves < FinaleFrom) return SiegeTuning.BossesBy(waves);
            int last = Mathf.Min(waves, FinaleLast);
            return SiegeTuning.BossesBy(FinaleFrom - 1) + last - FinaleFrom + 1 + SiegeTuning.BossesBy(waves) - SiegeTuning.BossesBy(last);
        }

        // For telling players what is ahead (SiegeTuning.NextUpgradeWave): the next wave from `wave` on whose boss earns them
        // upgrades, 0 for none. The last of the final bosses ends the run, so there is nothing left to choose for.
        public int NextUpgradeWave(int wave)
        {
            if (!FinaleAhead) return SiegeTuning.NextUpgradeWave(wave);
            wave = Mathf.Max(wave, FinaleFrom);
            return wave < FinaleLast ? wave : 0;
        }

        // --- Every machine ------------------------------------------------------------------------------------------------

        void BuildGates()
        {
            for (int i = 0; i < SiegeMap.Lanes; i++)
            {
                SiegeGate gate = SiegeGate.Build(i, transform, authority, SiegeGateTuning.HealthFor(NetPlayer.All.Count));
                gate.Fell += GateFell;
                gate.Hurt += GateHurt;
                breakable.Add(gate);
                closures.Add(SiegeLaneClosure.Build(i, transform));
            }
            ShowGates(); // in the frame they are built, or they would stand there sealed for one
        }

        void ShowGates()
        {
            foreach (SiegeGate gate in breakable)
            {
                SiegeGateState state = GateState(gate.Lane);
                gate.Show(state);
                closures[gate.Lane].Show(state == SiegeGateState.Fallen);
            }
        }

        // --- The run (server) -----------------------------------------------------------------------------------------------

        // Only while enemies are still to come through them. Otherwise a wave with one enemy left alive would give players all the
        // time they want, and there would be nothing to weigh up.
        void TickGates()
        {
            bool open = Stage == SiegeStage.Wave && queue.Count > 0 && !Victory;
            if (open == gatesOpen) return;
            gatesOpen = open;
            ShowGates();
            SendState();
        }

        // Another number of players since the last wave: the gates are as tough as bosses are for that many.
        void FitGates()
        {
            foreach (SiegeGate gate in breakable) gate.SetMax(SiegeGateTuning.HealthFor(NetPlayer.All.Count));
        }

        // Its health reaches the other machines sooner than the rest of the state would, but not once for every hit.
        void GateHurt() => nextState = Mathf.Min(nextState, Time.time + 0.15f);

        void GateFell(SiegeGate gate)
        {
            int bit = 1 << gate.Lane;
            if (!authority || Finished || (FallenMask & bit) != 0) return;
            FallenMask |= bit;
            GatesDown++;
            BreachMask = GatesFor(Wave);
            Vector3 at = SiegeMap.Gate(gate.Lane);
            // Ground to hold in this lane moves to one that enemies still use, and what has been held of it counts.
            if (HoldActive && BreachMask != 0 && Vector3.Angle(HoldPoint, SiegeMap.Path(gate.Lane)[1]) < 1f) HoldPoint = SiegeMap.HoldPoint(random, BreachMask);
            SpawnEnemy(SiegeEnemyKind.GateWarden, false, at);
            // What it was done for comes first; what it costs after that.
            if (GatesDown < SiegeMap.Lanes)
                Announce(SiegeMap.LaneName(gate.Lane) + " CLOSED: " + ThemeAttacks, "No more enemies come out of it. A gate warden heads for the shrine, and enemies gain "
                    + $"{Mathf.RoundToInt(SiegeGateTuning.EnemyGrowth * 100f)}% health and damage");
            else
            {
                BeginFinale(Wave + 1);
                CallOffTheRest(at);
                Announce((SiegeMap.Lanes == 1 ? SiegeMap.LaneName(gate.Lane) + " CLOSED: " : "ALL LANES CLOSED: ") + ThemeAttacks,
                    $"The final bosses follow this wave, at full strength. A {(SiegeMap.Lanes == 1 ? "" : "last ")}gate warden heads for the shrine");
            }
            ShowGates();
            SendState();
        }

        // In the banner's title: its second line is full already.
        string ThemeAttacks => SiegeThemes.Name(Theme).ToUpperInvariant() + " ATTACKS";

        // Where the boss of this wave of the finale appears, or the one that returns beside it.
        public Vector3 FinalePlace(bool second = false) => SiegeMap.FinalePlace(Wave + (second ? 1 : 0));

        // The final bosses, once they are due. Not out of a lane: those are closed.
        void TickFinale()
        {
            if (queue.Count == 0 || Time.time < nextSpawn) return;
            nextSpawn = Time.time + spawnGap;
            SiegeSpawn next = queue[0];
            queue.RemoveAt(0);
            Vector3 at = FinalePlace(next.Returning);
            Fx(SiegeFxKind.Burst, new Color(1f, 0.42f, 0.1f), at, 5f, 0.6f);
            Bring(next, at);
        }

        // No gate is left for the enemies still to come. Each player is paid for them as if they had fallen, so a wave is worth the
        // same however it ends. A boss or an elite isn't let off: it comes out with the warden.
        void CallOffTheRest(Vector3 at)
        {
            float gold = 0f, xp = 0f;
            foreach (SiegeSpawn next in queue.ToArray())
            {
                if (next.Elite || SiegeTuning.IsBoss(next.Kind))
                {
                    Bring(next, at);
                    continue;
                }
                gold += SiegeRewards.Gold(next.Kind, false, Wave, NetPlayer.All.Count);
                xp += SiegeRewards.Xp(next.Kind, false, Wave, NetPlayer.All.Count);
            }
            queue.Clear();
            foreach (NetPlayer p in NetPlayer.All)
                if (p != null && p.TryGetComponent(out SiegeHero hero)) hero.Award(gold * RewardScale, xp * RewardScale);
        }

        // Whether it was a gate warden that fell. It leads nothing: the wave goes on without it, and doesn't end before it has fallen.
        bool WardenFell(SiegeEnemy enemy)
        {
            if (enemy.Kind != SiegeEnemyKind.GateWarden) return false;
            picksEarned += SiegeGateTuning.WardenPicks;
            Announce("GATE WARDEN DEFEATED", SiegeGateTuning.WardenPicks == 1 ? "Each player chooses an upgrade after this wave"
                : $"Each player chooses {SiegeGateTuning.WardenPicks} upgrades after this wave");
            return true;
        }

        // As many lanes as the wave always uses: while not all are in use yet, another one takes the place of a closed lane. None in
        // the finale: it only begins once all of them are closed (FinalePlace).
        int GatesFor(int wave)
        {
            if (IsFinale(wave)) return 0;
            int planned = SiegeTuning.OpenGates(wave), open = planned & ~FallenMask, missing = 0;
            for (int i = 0; i < SiegeMap.Lanes; i++) if ((planned & ~open & 1 << i) != 0) missing++;
            for (int i = 0; i < SiegeMap.Lanes && missing > 0; i++)
            {
                if (((open | FallenMask) & 1 << i) != 0) continue;
                open |= 1 << i;
                missing--;
            }
            return open;
        }

        float BreakBefore(int wave) =>
            IsFinale(wave) && wave > FinaleFrom ? Mathf.Min(SiegeGateTuning.FinalePause, SiegeDifficulty.BreakSeconds(Tier)) : SiegeDifficulty.BreakSeconds(Tier);

        // The players go on after a victory: every lane is open again, and stays so.
        void RebuildGates()
        {
            if (!Victory || FallenMask == 0) return;
            FallenMask = 0;
            foreach (SiegeGate gate in breakable) gate.Rebuild();
            // The one time a closed lane is used again, so nobody should have to find out from the enemies.
            if (SiegeMap.Lanes == 1) Announce("THE LANE OPENS AGAIN", "The gate is rebuilt and can't be destroyed any more");
            else Announce("ALL LANES OPEN AGAIN", "The gates are rebuilt and can't be destroyed any more");
        }

        float HealthNow(SiegeEnemyKind kind) =>
            InFinale && SiegeTuning.LeadsWave(kind) ? SiegeGateTuning.FinaleHealthOf(kind, NetPlayer.All.Count)
                : SiegeTuning.HealthOf(kind, kind == SiegeEnemyKind.GateWarden ? SiegeGateTuning.WardenStrength(GatesDown, Wave) : StrengthWave, NetPlayer.All.Count, Theme) * GateScale;

        // --- Banners --------------------------------------------------------------------------------------------------------

        string WaveTitle() => !InFinale ? "WAVE " + Wave : Wave == FinaleLast ? "THE LAST BOSS" : $"FINAL BOSS {FinaleNumber} OF {FinaleBosses}";

        string FinaleLine()
        {
            string leader = SiegeBosses.Title(FinaleBossOf(Wave));
            return SiegeGateTuning.HasSecond(FinaleFrom, Wave, Tier) ? $"{leader}. {SiegeBosses.Name(Cast(SiegeGateTuning.FinaleSecond(FinaleFrom, Wave)))} returns beside it" : leader;
        }

        string ClearedTitle() => InFinale ? $"FINAL BOSS {FinaleNumber} OF {FinaleBosses} DEFEATED" : $"WAVE {Wave} CLEARED";

        string ClearedLine() =>
            BossesBy(Wave) >= SiegeItemCatalog.UniqueBosses && BossesBy(Wave - 1) < SiegeItemCatalog.UniqueBosses ? "The merchant now sells the recipes for unique items"
            : FinaleAhead ? $"Next: {SiegeBosses.Name(FinaleBossOf(Wave + 1))}"
            // Somebody who expects the run to end here has to hear what it takes.
            : Wave == SiegeTuning.WaveCount && !Victory ? $"Enemies now gain {Mathf.RoundToInt(SiegeTuning.EndlessPerWave * 100f)}% health and damage with each wave. Destroy the gates and beat the final bosses to win"
            : SiegeTuning.IsBossWave(Wave + 1) ? "A boss leads the next one" : "";

        // --- State for the other machines ---------------------------------------------------------------------------------------

        void WriteGates(ref FastBufferWriter w)
        {
            w.WriteValueSafe((byte)FallenMask);
            w.WriteValueSafe((byte)GatesDown);
            w.WriteValueSafe(FinaleFrom);
            w.WriteValueSafe((byte)RunFinalBoss);
            w.WriteValueSafe(gatesOpen);
            w.WriteValueSafe((byte)breakable.Count);
            foreach (SiegeGate gate in breakable)
            {
                w.WriteValueSafe(gate.Health.Current);
                w.WriteValueSafe(gate.Health.Max);
                w.WriteValueSafe((byte)gate.ReadFlags());
            }
        }

        // Before the stage changes: what the run is worth by then depends on it (SiegeAccountRun.Settle).
        void ReadGates(FastBufferReader r)
        {
            r.ReadValueSafe(out byte fallen);
            r.ReadValueSafe(out byte down);
            r.ReadValueSafe(out int finale);
            r.ReadValueSafe(out byte finalBoss);
            r.ReadValueSafe(out gatesOpen);
            FallenMask = fallen;
            GatesDown = down;
            FinaleFrom = finale;
            RunFinalBoss = (SiegeEnemyKind)finalBoss;
            r.ReadValueSafe(out byte count);
            for (int i = 0; i < count; i++)
            {
                r.ReadValueSafe(out float health);
                r.ReadValueSafe(out float max);
                r.ReadValueSafe(out byte flags);
                if (i < breakable.Count) breakable[i].Receive(health, max, flags);
            }
        }
    }
}
