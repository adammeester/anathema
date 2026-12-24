using System.Collections.Generic;
using UnityEngine;

namespace Anathema.Siege
{
    // Siege: one to three players defend a shrine against waves from the breaches in the arena wall, choosing an upgrade
    // after every wave. The enemies are nameless placeholders built from primitives, and nothing in this mode names the
    // setting, so models and lore can be swapped in later without touching the rules.
    public enum SiegeStage : byte { Warmup, Wave, Boons, Vote, Won, Lost }

    // What the players voted to take on for the next wave.
    public enum SiegeRisk : byte
    {
        Steady,     // nothing extra, and nothing extra earned
        EliteHunt,  // a much tougher enemy joins the wave; everyone chooses a second upgrade afterwards
        Relic,      // a curse for the rest of the run; the next upgrade choice holds rare ones only
        HoldGround, // a marked spot to hold during the wave: held, the shrine is mended; lost, the shrine is hurt
    }

    public enum SiegeEnemyKind : byte
    {
        Swarmer,  // melee, heads for the shrine
        Marksman, // keeps its distance; slow, readable shots
        Brute,    // big telegraphed slam
        BossBreaker,
        BossHerald,
        BossTyrant,
    }

    public struct SiegeSpawn
    {
        public SiegeEnemyKind Kind;
        public bool Elite;
    }

    // Every number that shapes a run. PvE only: nothing here reaches the arena modes.
    public static class SiegeTuning
    {
        public const int PlayerTeam = 1, EnemyTeam = 2;
        public const int MaxPlayers = 3;
        public const string Arena = "Versus";

        public const int WaveCount = 12;
        public const float WarmupSeconds = 5f;
        public const float BoonSeconds = 30f;
        public const float VoteSeconds = 15f;
        public const int BoonChoices = 3;

        public const float ShrineHealth = 600f;
        public const float WaveHeal = 0.35f;         // share of max health every player gets back after a wave
        public const float RespawnSeconds = 8f, RespawnPerWave = 1f;
        public const float SpawnRing = 5f;           // players start (and come back) this far from the shrine
        public const float BreachDistance = 25f;
        public static readonly float[] BreachAngles = { 90f, 210f, 330f };

        public const int MaxAlive = 26;
        public const float SpawnInterval = 1.1f;

        public const float HoldRadius = 3f, HoldSeconds = 18f, HoldReward = 0.3f, HoldPenalty = 0.1f;

        // Turning a boss's heavy blow aside (a counter, i-frames) or interrupting its channel leaves it open this long.
        public const float StaggerSeconds = 3f, StaggerDamage = 1.4f;

        public static bool IsBossWave(int wave) => wave % 4 == 0;
        public static bool IsBoss(SiegeEnemyKind kind) => kind >= SiegeEnemyKind.BossBreaker;

        public static SiegeEnemyKind BossOf(int wave) =>
            wave <= 4 ? SiegeEnemyKind.BossBreaker : wave <= 8 ? SiegeEnemyKind.BossHerald : SiegeEnemyKind.BossTyrant;

        // More players face more enemies rather than tougher ones; only bosses gain health with the party.
        public static float CountScale(int players) => 1f + 0.6f * (Mathf.Max(1, players) - 1);
        public static float BossHealthScale(int players) => 1f + 0.8f * (Mathf.Max(1, players) - 1);

        public static float HealthOf(SiegeEnemyKind kind, int wave, int players)
        {
            float growth = 1f + 0.04f * (wave - 1);
            switch (kind)
            {
                case SiegeEnemyKind.Swarmer: return 32f * growth;
                case SiegeEnemyKind.Marksman: return 44f * growth;
                case SiegeEnemyKind.Brute: return 180f * growth;
                case SiegeEnemyKind.BossBreaker: return 1300f * BossHealthScale(players);
                case SiegeEnemyKind.BossHerald: return 1700f * BossHealthScale(players);
                default: return 2400f * BossHealthScale(players);
            }
        }

        public static float DamageGrowth(int wave) => 1f + 0.03f * (wave - 1);

        public static float SpeedOf(SiegeEnemyKind kind)
        {
            switch (kind)
            {
                case SiegeEnemyKind.Swarmer: return 4.3f; // champions walk at 4.8 to 5.2
                case SiegeEnemyKind.Marksman: return 3.4f;
                case SiegeEnemyKind.Brute: return 3f;
                default: return 3.6f;
            }
        }

        static int Cost(SiegeEnemyKind kind) => kind == SiegeEnemyKind.Brute ? 5 : kind == SiegeEnemyKind.Marksman ? 2 : 1;

        // The enemies of one wave, in the order they come through the breaches.
        public static List<SiegeSpawn> Plan(int wave, int players, float countScale, System.Random random)
        {
            var plan = new List<SiegeSpawn>();
            bool boss = IsBossWave(wave);
            if (boss) plan.Add(new SiegeSpawn { Kind = BossOf(wave) });

            float budget = (8f + 3f * wave) * CountScale(players) * countScale * (boss ? 0.4f : 1f);
            while (budget >= 1f)
            {
                double roll = random.NextDouble();
                SiegeEnemyKind kind = wave >= 3 && roll < 0.12 ? SiegeEnemyKind.Brute
                    : wave >= 2 && roll < 0.35 ? SiegeEnemyKind.Marksman : SiegeEnemyKind.Swarmer;
                if (Cost(kind) > budget) kind = SiegeEnemyKind.Swarmer;
                budget -= Cost(kind);
                plan.Add(new SiegeSpawn { Kind = kind });
            }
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
        public int WavesCleared, BossesKilled, Curses, Players, Deaths;
        public string Champion;
        public float ShrineShare; // health left on the shrine, 0 to 1
    }
}
