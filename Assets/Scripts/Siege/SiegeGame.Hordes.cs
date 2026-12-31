using UnityEngine;

namespace Anathema.Siege
{
    // How a wave comes through the gates.
    public partial class SiegeGame
    {
        // Server: the next pack, once it is due and there is room for all of it. The gates that are open take turns.
        void TickSpawns()
        {
            if (InFinale) TickFinale();
            if (queue.Count == 0 || BreachMask == 0 || Time.time < nextSpawn) return;
            int pack = PackLength();
            if (AliveEnemies() + pack > SiegeTuning.MaxAlive) return;
            nextSpawn = Time.time + spawnGap * pack;

            int tries = 0; // never more than once round: a mask without a gate that is there would hang the game
            do nextBreach = (nextBreach + 1) % SiegeMap.Lanes;
            while ((BreachMask & (1 << nextBreach)) == 0 && ++tries < SiegeMap.Lanes);
            Vector3 gate = SiegeMap.Gate(nextBreach), across = Vector3.Cross(Vector3.up, SiegeMap.GateFacing(nextBreach));
            for (int i = 0; i < pack; i++)
            {
                float side = pack > 1 ? (i - (pack - 1) * 0.5f) * SiegeTuning.PackSpacing : UnityEngine.Random.Range(-1.5f, 1.5f);
                Bring(queue[i], gate + across * side);
            }
            queue.RemoveRange(0, pack);
        }

        void Bring(SiegeSpawn next, Vector3 at)
        {
            SiegeEnemy enemy = SpawnEnemy(next.Kind, next.Elite, at, next.Returning ? SiegeDifficulty.SecondBossHealth : 1f);
            if (next.Vanguard) vanguard = enemy.Id;
        }

        // A boss has the gate to itself.
        int PackLength()
        {
            if (SiegeTuning.IsBoss(queue[0].Kind)) return 1;
            int pack = 1;
            while (pack < SiegeTuning.PackSize && pack < queue.Count && !SiegeTuning.IsBoss(queue[pack].Kind)) pack++;
            return pack;
        }
    }
}
