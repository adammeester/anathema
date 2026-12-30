using System.Collections.Generic;
using Anathema.Net;
using UnityEngine;

namespace Anathema.Siege
{
    // Gold and experience for every enemy that falls. Each player gets the full award whoever dealt the blow, so nobody
    // competes for kills; more players face more enemies, so an award is smaller the larger the party.
    //
    // What a whole wave pays is set here and shared out over the enemies it is planned with (SiegeTuning.Plan), so changing
    // how many come doesn't change what a run earns. Anything beyond the plan (a hunted elite, enemies a curse adds or a
    // boss calls) pays on top. A run without extras comes to about 1,200 gold by the end of wave 5, 3,000 by the end of
    // wave 10 and 5,500 by the end of wave 15.
    public static class SiegeRewards
    {
        const float WaveGold = 150f, WaveGoldGrowth = 28f; // the first wave's enemies together, and what each later wave adds
        const float Escort = 0.4f;                         // share of that the enemies beside a boss pay
        const float BossGold = 250f, BossGoldPerWave = 10f;
        const float XpPerGold = 0.95f;                     // level 6 by the end of wave 5, 11 by wave 10, 15 by wave 15
        const float Swarmer = 1f / SiegeTuning.SwarmersPerPoint, Marksman = 2f, Brute = 5f; // in points of the budget a wave is bought from
        const float Elite = 1.2f;                          // times an ordinary one of its kind

        // For one player, exactly. This is what is handed out; SiegeHero keeps the fractions until they make a point.
        public static float Gold(SiegeEnemyKind kind, bool elite, int wave, int players)
        {
            // There is one boss however many players there are, so its reward isn't divided.
            if (SiegeTuning.IsBoss(kind)) return (BossGold + BossGoldPerWave * wave) * (kind == SiegeEnemyKind.GateWarden ? SiegeGateTuning.WardenReward : 1f);
            float total = (WaveGold + WaveGoldGrowth * (wave - 1)) * (SiegeTuning.IsBossWave(wave) ? Escort : 1f);
            return total * Worth(kind) * (elite ? Elite : 1f) / PlannedWorth(wave) / SiegeTuning.CountScale(players);
        }

        public static float Xp(SiegeEnemyKind kind, bool elite, int wave, int players) => Gold(kind, elite, wave, players) * XpPerGold;

        // The same to the nearest whole point, for showing.
        public static int GoldOf(SiegeEnemyKind kind, bool elite, int wave, int players) => Mathf.RoundToInt(Gold(kind, elite, wave, players));
        public static int XpOf(SiegeEnemyKind kind, bool elite, int wave, int players) => Mathf.RoundToInt(Xp(kind, elite, wave, players));

        static float Worth(SiegeEnemyKind kind) => kind == SiegeEnemyKind.Brute ? Brute : kind == SiegeEnemyKind.Marksman ? Marksman : Swarmer;

        static readonly Dictionary<int, float> planned = new Dictionary<int, float>();

        // What one player's enemies of a wave are worth together, in points. The same however the dice fall: a plan
        // spends its whole budget.
        static float PlannedWorth(int wave)
        {
            if (planned.TryGetValue(wave, out float worth)) return worth;
            foreach (SiegeSpawn s in SiegeTuning.Plan(wave, 1, 1f, new System.Random(wave)))
                if (!SiegeTuning.IsBoss(s.Kind)) worth += Worth(s.Kind);
            return planned[wave] = Mathf.Max(1f, worth);
        }

        // Server: an enemy fell. `scale` multiplies the award; `bounty` is gold on top of it, as it is.
        public static void Pay(SiegeEnemy enemy, int wave, float scale = 1f, int bounty = 0)
        {
            int players = NetPlayer.All.Count;
            float gold = Gold(enemy.Kind, enemy.Elite, wave, players) * scale + bounty, xp = Xp(enemy.Kind, enemy.Elite, wave, players) * scale;
            foreach (NetPlayer p in NetPlayer.All)
                if (p != null && p.TryGetComponent(out SiegeHero hero)) hero.Award(gold, xp);
        }
    }
}
