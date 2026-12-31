using System.Collections.Generic;
using UnityEngine;

namespace Anathema.Siege
{
    // Siege: one to five players defend a shrine against waves from the gates at the ends of the lanes. Between waves they
    // spend the gold their kills earned, and every boss that falls lets them choose upgrades for the rest of the run.
    // SiegeThemes assigns appearances independently of these rules.
    public enum SiegeStage : byte
    {
        Warmup, // the break before a wave: shopping, until the countdown ends or everyone is ready
        Wave,
        Boons,  // upgrade cards, after a boss wave
        Vote,   // the risk of the coming wave
        Won,
        Lost,
        GoOn,   // the last boss has fallen: play on without an end, or stop here
        Event = 32, // a special event away from the map (SiegeGame.Events)
    }

    // What the players voted to take on for the next wave.
    public enum SiegeRisk : byte
    {
        Steady,     // nothing extra, and nothing extra earned
        EliteHunt,  // a much tougher enemy joins the wave, carrying a bounty for every player
        Relic,      // a curse for the rest of the run, and more gold and experience from every kill for as long
        HoldGround, // a marked spot to hold during the wave: held, the shrine is mended; lost, the shrine is hurt
        Duel = 32,  // no risk of the wave's: a duel is held before it (SiegeGame.Events), and the wave stays as it is
    }

    public enum SiegeEnemyKind : byte
    {
        Swarmer,  // melee, heads for the shrine; the crowd, felled by a hit or two
        Marksman, // keeps its distance; slow, readable shots
        Brute,    // big telegraphed slam
        BossBreaker,
        BossHerald,
        BossTyrant,   // one of the final bosses, and what wave plans call whichever of them the run has (SiegeGame.FinalBoss)
        BossColossus,
        BossWeaver,
        BossTempest,
        BossMatriarch,
        // Numbered apart, so kinds added elsewhere don't move them (SiegeGateTuning).
        GateWarden = 20,     // comes out of a gate that was destroyed; leads no wave
        BossGatemaster = 21, // the last of the final bosses
        // Only in special events (SiegeEventEnemies). Every kind between the first boss and these is a boss, the gates' two included.
        Giant = 32,
        Straggler,
        Duelist,
        Mirror,
    }

    public struct SiegeSpawn
    {
        public SiegeEnemyKind Kind;
        public bool Elite;
        public bool Vanguard;  // the elite a difficulty tier puts in a wave: no hunt's bounty is on it
        public bool Returning; // a boss from earlier in the run, back beside this wave's own
    }

    // Every number that shapes a run, apart from what heroes gain (SiegeLevels, SiegeRewards, SiegeItemCatalog) and what each
    // attack does (the brains). PvE only: nothing here reaches the arena modes.
    //
    // The scale they are set against: by the last wave a hero deals 5 to 7 times the damage of the first and has a good twice
    // the health. An ordinary wave should last 50 to 80 seconds and a whole run 20 to 30 minutes, breaks included.
    public static class SiegeTuning
    {
        public const int PlayerTeam = 1, EnemyTeam = 2;
        public const int MaxPlayers = 5;

        // --- The run ----------------------------------------------------------------------------------------------------

        // How far the growth below goes evenly; from there on it compounds (EndlessPerWave). Not the end of a run: only the final
        // bosses are, whenever the players let them come (SiegeGateTuning).
        public const int WaveCount = 15;
        public const int BossEvery = 5;              // every so many waves is led by a boss

        public const float FirstBreakSeconds = 10f;  // before wave 1, when there is nothing to spend yet
        public const float BreakSeconds = 12f;       // before every other wave; cut short once everyone is ready. The way to the
                                                     // merchant and back takes 10 of them, and the enemy as long to reach the plaza
        public const float VoteSeconds = 10f;        // cut short once everyone has voted
        public const float BoonSeconds = 30f;        // for all of a player's picks for one boss together

        // Upgrades are what a boss is killed for: every one that falls earns each player this many, whatever the wave.
        public const int BoonPicks = 2;              // taken one after the other, once the wave is over
        public const int BoonChoices = 3;            // cards to choose each one from
        public const int RarePicks = 1;              // for each boss, the first so many of them are sure to include a rare one

        public const float GoOnSeconds = 20f;        // to decide whether to play on after the victory
        public const float RespawnSeconds = 20f;     // from falling to standing at the shrine again, on every wave
        public const float WaveHeal = 0.35f;         // share of maximum health every standing player gets back after a wave
        public const float OrbHeal = 0.12f;          // share of maximum health one healing orb restores
        public const int EliteOrbs = 2, BossOrbs = 4; // how many they drop

        // --- Risks ------------------------------------------------------------------------------------------------------

        public const float EliteHealth = 2.5f;       // times an ordinary brute's, for one player (EliteHealthScale)
        public const float EliteDamage = 1.3f;       // likewise
        public const float EliteBounty = 1.5f;       // its bounty, in ordinary brutes' worth of gold; with the kill, 45% of wave 6's pay, 24% of wave 14's
        public const float RelicBonus = 0.2f;        // gold and experience each relic adds to every kill; relics add up
        public const float HoldRadius = 3f, HoldSeconds = 18f;
        public const float HoldReward = 0.3f, HoldPenalty = 0.1f; // shares of the shrine's maximum health

        // --- The shrine -------------------------------------------------------------------------------------------------

        // It has to outlast one respawn with nobody defending it, which for a lone player is every time they fall.
        public const float ShrineHealth = 1200f;
        public const float GruntShrineDamage = 0.16f;  // share of an ordinary enemy's shrine damage that counts: they come in crowds
        public const float ShrineDamagePerWave = 0.02f; // slower than what heroes face: the shrine doesn't level up

        // --- How a wave grows -------------------------------------------------------------------------------------------

        // A wave has a budget: what it pays follows from that, and how many marksmen and brutes it has.
        public const float BudgetFirst = 14f, BudgetPerWave = 3.2f;
        public const float BossBudget = 0.6f;        // a boss's escort, as a share of an ordinary wave: of its budget and of its crowd
        // How many come is set apart from it, because it is what players see of a wave's growth: ordinary enemies for one player.
        // Each wave adds more than the one before did, about 9 on wave 2 and 31 on wave 14, which brings 300. From wave 15 on every
        // wave adds as many as that one, without an end (Crowd). Whatever isn't a marksman or a brute is a swarmer, and they share
        // what those leave of the budget.
        public const int CrowdFirst = 42;
        const float CrowdPerWave = 8f, CrowdFaster = 0.91f;
        // So that a larger crowd isn't a harder wave by as much, each swarmer has less health and lighter blows the more of them
        // come: a tenth less each wave until about half is left, and a little less each wave after that. What a late horde asks of
        // a hero is to hit many at once, not to hit harder: whoever fells one at a time can't keep up with their number.
        const float LighterPerWave = 0.1f, LaterStrength = 0.62f, LaterLighterPerWave = 0.015f;
        public const int SwarmersPerPoint = 3;       // on the first wave: what a swarmer does to the shrine is a third of what one of the others would
        const int MarksmanCost = 2, BruteCost = 5;
        // What one of its blows does to the shrine, before what ordinary enemies share (GruntShrineDamage). It doesn't get lighter with
        // the rest: those a hero lets through are what a late wave is lost to. On wave 14 it is two and a half times the first
        // wave's. About fifteen find a place round the shrine, however many got there, so it never falls at once.
        const float SwarmerShrine = 4f / SwarmersPerPoint, SwarmerShrinePerWave = 0.12f;
        // The share of the budget each kind takes once it is common, the first wave it is seen on, and how many waves it
        // takes to get from one to the other. Swarmers fill the rest. These two stay few, ten in a late wave alone and twenty
        // for three players, or nobody could read their marks among so many others.
        const float MarksmanShare = 0.22f, BruteShare = 0.32f;
        const int MarksmanFrom = 2, MixWaves = 3;
        public const int BruteFrom = 3;

        // An ordinary wave comes in evenly over this long however many there are, so it can't be over sooner; a boss's escort
        // is spread over most of the fight. Past wave 15 it stays as it is there: more come in the same time.
        public const float SpawnSeconds = 35f, SpawnSecondsPerWave = 1f, EscortSeconds = 60f;
        // They come in packs, each through one gate: something to cut through, and a moment to breathe before the next. Packs grow
        // with the waves, or a larger wave would only be a denser trickle of the same small groups: a wave is seven of them for
        // one player at first, ten near wave 14. Six full rows are the most: one
        // column nearly seven metres long, behind which the next pack is still a pack of its own.
        const int PackFirst = 6, PackMost = 36;
        const float PackPerWave = 1f, PackFaster = 0.065f;
        public const int PackRow = 6;                // side by side; a larger pack comes in rows, one behind the other
        public const float PackSpacing = 1.3f;       // between neighbours and between rows: a full row fills a lane but for its edges
        // How many may be alive at once before the rest wait at the gates (MaxAlive). It rises with every wave, also past the last,
        // and each player after the first adds a share of it. A hero who clears packs as they come never sees it; for one who
        // doesn't it is how deep the horde gets.
        const int AliveFirst = 60, AlivePerWave = 8;
        const float AlivePerPlayer = 0.35f;

        public const float HealthPerWave = 0.14f;    // added to ordinary enemies' health each wave, following heroes' damage
        public const float DamagePerWave = 0.2f;     // added to every enemy's damage each wave: faster than heroes' health grows,
                                                     // because they kill faster too and wear armour

        const float SwarmerHealth = 11f, MarksmanHealth = 44f, BruteHealth = 180f;
        const float BreakerHealth = 2200f, HeraldHealth = 3300f, TyrantHealth = 5400f; // for one player, on their own wave; every final boss has the Tyrant's

        // --- Past wave 15 -----------------------------------------------------------------------------------------------

        // Players who leave a gate standing get there, and so do those who play on after a victory, until the shrine falls. Every
        // wave past it multiplies what has grown by then: enemies' health, their damage, and what they do to the shrine. Heroes
        // go on gaining levels, but each adds the same amount, so growth that compounds overtakes any build in the end: it
        // doubles every nine waves. The horde goes on growing as well, by as many each wave as wave 15 added, but the time it
        // arrives over stays as it is there, or late waves would take minutes each and a run would drag on rather than end.
        public const float EndlessPerWave = 0.08f;

        // Turning a boss's heavy blow aside (a counter, i-frames) or interrupting its channel leaves it open this long.
        public const float StaggerSeconds = 3f, StaggerDamage = 1.4f;

        // ----------------------------------------------------------------------------------------------------------------

        public static bool IsBossWave(int wave) => wave % BossEvery == 0;
        public static bool IsBoss(SiegeEnemyKind kind) => kind >= SiegeEnemyKind.BossBreaker && kind < SiegeEnemyKind.Giant;
        // The attack breaks once the last of these in a wave has fallen, and each earns upgrades.
        public static bool LeadsWave(SiegeEnemyKind kind) => IsBoss(kind) && kind != SiegeEnemyKind.GateWarden;

        // How many bosses have fallen once this many waves are cleared.
        public static int BossesBy(int waves) => waves / BossEvery;

        public const int BossKinds = SiegeEnemyKind.BossTyrant - SiegeEnemyKind.BossBreaker + 1;

        // After the last of them they come round again in the same order. The third stands for all of the final bosses: which one
        // it is depends on the run, so ask SiegeGame.BossOf about the run on screen.
        public static SiegeEnemyKind BossOf(int wave) => (SiegeEnemyKind)((int)SiegeEnemyKind.BossBreaker + (wave - 1) / BossEvery % BossKinds);

        // Whether the next of a player's remaining picks is sure to include a rare upgrade.
        public static bool RareChoice(int picksLeft) => (picksLeft - 1) % BoonPicks >= BoonPicks - RarePicks;

        public static float BoonTime(int picks) => BoonSeconds * picks / BoonPicks;

        // For telling players what is ahead: the first wave from `wave` on whose boss earns them upgrades. What grants them is
        // the kill itself (SiegeGame.ServerEnemyDied), and the finale has its own (SiegeGame.NextUpgradeWave).
        public static int NextUpgradeWave(int wave) => (Mathf.Max(wave, 1) + BossEvery - 1) / BossEvery * BossEvery;

        // What waves past the last multiply health and damage by; 1 up to there.
        public static float EndlessGrowth(int wave) => wave <= WaveCount ? 1f : Mathf.Pow(1f + EndlessPerWave, wave - WaveCount);

        // The wave whose even growth counts: past the last, it stays the last. The size of the crowd, its packs and how many may be
        // alive don't ask for it, because those never stop growing.
        static int Sized(int wave) => Mathf.Min(wave, WaveCount);

        // --- The party --------------------------------------------------------------------------------------------------

        // More players face more enemies, and bosses and elites with more health; ordinary enemies are as tough as ever. Players
        // who fight side by side are worth more than their number, so everyone who joins adds more than the one before did.
        // The second player adds `Second`, and each after that `Further` more than the last.
        const float CountSecond = 0.6f, CountFurther = 0.2f;           // 1, 1.6, 2.4, 3.4, 4.6 times a lone player's
        const float BossHealthSecond = 0.8f, BossHealthFurther = 0.3f; // 1, 1.8, 2.9, 4.3, 6

        static float PartyScale(int players, float second, float further)
        {
            int others = Mathf.Max(1, players) - 1;
            return 1f + second * others + further * (others * (others - 1) / 2);
        }

        public static float CountScale(int players) => PartyScale(players, CountSecond, CountFurther);
        public static float BossHealthScale(int players) => PartyScale(players, BossHealthSecond, BossHealthFurther);

        // An elite's health, in ordinary ones of its kind. The whole party turns on it as on a boss, so it grows like one.
        public static float EliteHealthScale(int players) => EliteHealth * BossHealthScale(players);

        public static float HealthOf(SiegeEnemyKind kind, int wave, int players, SiegeTheme theme) => HealthOf(kind, wave, players) * SiegeThemes.HealthScale(theme, kind);

        // The same without a theme, which is as the first one has it.
        public static float HealthOf(SiegeEnemyKind kind, int wave, int players)
        {
            if (SiegeGateTuning.Adds(kind)) return SiegeGateTuning.HealthOf(kind, wave, players);
            if (SiegeEventEnemies.Is(kind)) return SiegeEventEnemies.HealthOf(kind, wave);
            float growth = (1f + HealthPerWave * (Sized(wave) - 1)) * EndlessGrowth(wave);
            // Each boss is made for one wave. Past the last they are all as tough as the toughest.
            if (wave > WaveCount && IsBoss(kind)) return TyrantHealth * BossHealthScale(players) * EndlessGrowth(wave);
            switch (kind)
            {
                case SiegeEnemyKind.Swarmer: return SwarmerHealth * growth * SwarmerStrength(wave);
                case SiegeEnemyKind.Marksman: return MarksmanHealth * growth;
                case SiegeEnemyKind.Brute: return BruteHealth * growth;
                case SiegeEnemyKind.BossBreaker: return BreakerHealth * BossHealthScale(players);
                case SiegeEnemyKind.BossHerald: return HeraldHealth * BossHealthScale(players);
                default: return TyrantHealth * BossHealthScale(players);
            }
        }

        // Ordinary enemies of a wave without a boss, for one player.
        static float Crowd(int wave)
        {
            int even = Sized(wave) - 1;
            return CrowdFirst + CrowdPerWave * even + CrowdFaster * even * even
                + (wave - 1 - even) * (CrowdPerWave + CrowdFaster * (2 * even - 1)); // each as many as the last of those before
        }

        // What a swarmer has of the health and damage it would have if as few of them came as on the first wave.
        public static float SwarmerStrength(int wave) => Mathf.Max(1f - LighterPerWave * (wave - 1), LaterStrength - LaterLighterPerWave * (Sized(wave) - 1));

        // `blow`: what a hero takes from that swarmer on the first wave. Some themes strike more slowly and harder.
        public static float SwarmerShrineDamage(int wave, float blow = 4f) => blow / 4f * SwarmerShrine * (1f + SwarmerShrinePerWave * (Sized(wave) - 1));

        // How many a boss calls at a time, where three of the first wave's would do.
        public static int SwarmersCalled(int wave) => Mathf.RoundToInt(SwarmersPerPoint / SwarmerStrength(wave));

        public static int PackSize(int wave) => Mathf.Min(PackMost, Mathf.RoundToInt(PackFirst + PackPerWave * (wave - 1) + PackFaster * (wave - 1) * (wave - 1)));

        public static int MaxAlive(int wave, int players) =>
            Mathf.RoundToInt((AliveFirst + AlivePerWave * (Mathf.Max(1, wave) - 1)) * (1f + AlivePerPlayer * (Mathf.Max(1, players) - 1)));

        public static float DamageGrowth(int wave) => (1f + DamagePerWave * (Sized(wave) - 1)) * EndlessGrowth(wave);

        // How much of an attack's shrine damage goes through.
        public static float ShrineDamageScale(int wave, bool boss) =>
            (1f + ShrineDamagePerWave * (Sized(wave) - 1)) * EndlessGrowth(wave) * (boss ? 1f : GruntShrineDamage);

        public static float SpeedOf(SiegeEnemyKind kind, SiegeTheme theme) => SpeedOf(kind) * SiegeThemes.SpeedScale(theme, kind);

        public static float SpeedOf(SiegeEnemyKind kind)
        {
            if (SiegeEventEnemies.Is(kind)) return SiegeEventEnemies.SpeedOf(kind);
            switch (kind)
            {
                case SiegeEnemyKind.Swarmer: return 4.3f; // champions walk at 4.8 to 5.2
                case SiegeEnemyKind.Marksman: return 3.4f;
                case SiegeEnemyKind.Brute: return 3f;
                case SiegeEnemyKind.GateWarden: return SiegeGateTuning.WardenSpeed;
                default: return 3.6f;
            }
        }

        // The gold a hunted elite carries for every player, on top of what it pays as a kill.
        public static float BountyOf(int wave, int players) =>
            EliteBounty * SiegeRewards.GoldOf(SiegeEnemyKind.Brute, false, wave, players);

        // Which gates a wave comes through, a bit per lane: one, then two of them in turn, and from the first boss on all
        // that this run's map has. A wave is as large as ever on a map with fewer: they only decide where it comes from.
        public static int OpenGates(int wave)
        {
            int open = wave == 1 ? 1 : wave < BossEvery ? 2 : SiegeMap.Lanes, mask = 0;
            for (int i = 0; i < Mathf.Min(open, SiegeMap.Lanes); i++) mask |= 1 << (wave + i) % SiegeMap.Lanes;
            return mask;
        }

        // Seconds a wave takes for each of its enemies. A pack takes as many together.
        public static float SpawnInterval(int wave, int enemies) =>
            (IsBossWave(wave) ? EscortSeconds : SpawnSeconds + SpawnSecondsPerWave * (Sized(wave) - 1)) / Mathf.Max(1, enemies);

        static int Bought(float budget, float share, int from, int cost, int wave) =>
            wave < from ? 0 : Mathf.Max(1, Mathf.RoundToInt(budget * share * Mathf.Min(1f, (wave - from + 1f) / MixWaves) / cost));

        static float Budget(int wave, float scale, out int brutes, out int marksmen, out int swarmers)
        {
            if (IsBossWave(wave)) scale *= BossBudget;
            float budget = (BudgetFirst + BudgetPerWave * (Sized(wave) - 1)) * scale;
            brutes = Bought(budget, BruteShare, BruteFrom, BruteCost, wave);
            marksmen = Bought(budget, MarksmanShare, MarksmanFrom, MarksmanCost, wave);
            swarmers = Mathf.Max(1, Mathf.RoundToInt(Crowd(wave) * scale) - brutes - marksmen);
            return budget;
        }

        // What one ordinary enemy is of its whole wave: its share of the budget, and so of what the wave pays (SiegeRewards). The
        // enemies of a wave as planned come to exactly 1, however many they are.
        public static float ShareOf(SiegeEnemyKind kind, int wave, int players)
        {
            float budget = Budget(wave, CountScale(players), out int brutes, out int marksmen, out int swarmers);
            float points = kind == SiegeEnemyKind.Brute ? BruteCost : kind == SiegeEnemyKind.Marksman ? MarksmanCost
                : (budget - brutes * BruteCost - marksmen * MarksmanCost) / swarmers;
            return points / budget;
        }

        // The enemies of one wave, in the order they come through the gates. How many of each kind is fixed, so a wave is worth
        // the same every time; only their order is random. A boss always comes first.
        public static List<SiegeSpawn> Plan(int wave, int players, float countScale, System.Random random)
        {
            bool boss = IsBossWave(wave);
            Budget(wave, CountScale(players) * countScale, out int brutes, out int marksmen, out int swarmers);

            var plan = new List<SiegeSpawn>();
            for (int i = 0; i < brutes; i++) plan.Add(new SiegeSpawn { Kind = SiegeEnemyKind.Brute });
            for (int i = 0; i < marksmen; i++) plan.Add(new SiegeSpawn { Kind = SiegeEnemyKind.Marksman });
            for (int i = 0; i < swarmers; i++) plan.Add(new SiegeSpawn { Kind = SiegeEnemyKind.Swarmer });
            for (int i = plan.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (plan[i], plan[j]) = (plan[j], plan[i]);
            }
            if (boss) plan.Insert(0, new SiegeSpawn { Kind = BossOf(wave) });
            return plan;
        }
    }

    // How the curses in play bend a run (see SiegeCurses.Modifiers). 1 = unchanged.
    public struct SiegeModifiers
    {
        public float EnemyHealth, EnemyDamage, EnemySpeed, EnemyCount, WaveHeal, RespawnDelay, ShrineDamage;

        public static SiegeModifiers None => new SiegeModifiers
        {
            EnemyHealth = 1f, EnemyDamage = 1f, EnemySpeed = 1f, EnemyCount = 1f, WaveHeal = 1f, RespawnDelay = 1f, ShrineDamage = 1f
        };
    }

    // What a finished run hands to the unlock tracker (SiegeProfile.RecordRun).
    public struct SiegeRunResult
    {
        public bool Won;
        public int WavesCleared, BossesKilled, Players, Deaths;
        public int GatesDown;     // destroyed (SiegeGame.Gates)
        public int Curses;        // taken with relics; the one a tier starts with is part of the tier (SiegeDifficulty.StartingCurses)
        public int Tier;          // SiegeDifficulty
        public string Champion;
        public float ShrineShare; // health left on the shrine, 0 to 1
    }
}
