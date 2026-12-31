using Anathema.Net;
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
            if (AliveEnemies() + pack > SiegeTuning.MaxAlive(Wave, NetPlayer.All.Count)) return;
            nextSpawn = Time.time + spawnGap * pack;

            int tries = 0; // never more than once round: a mask without a gate that is there would hang the game
            do nextBreach = (nextBreach + 1) % SiegeMap.Lanes;
            while ((BreachMask & (1 << nextBreach)) == 0 && ++tries < SiegeMap.Lanes);
            Vector3 gate = SiegeMap.Gate(nextBreach), across = Vector3.Cross(Vector3.up, SiegeMap.GateFacing(nextBreach));
            for (int i = 0; i < pack; i++)
            {
                Vector2 place = pack > 1 ? InPack(i, pack) : new Vector2(UnityEngine.Random.Range(-1.5f, 1.5f), 0f);
                Bring(queue[i], gate + across * place.x + SiegeMap.GateFacing(nextBreach) * place.y);
            }
            queue.RemoveRange(0, pack);
        }

        // Where in its pack somebody comes in, in metres from the middle of the gate: across the lane, and down it for the rows in
        // front. The rows are as even as the number allows, so none is a straggler behind the others.
        public static Vector2 InPack(int index, int pack)
        {
            int rows = (pack + SiegeTuning.PackRow - 1) / SiegeTuning.PackRow, row = index % rows;
            int wide = (pack - row + rows - 1) / rows;
            return new Vector2(index / rows - (wide - 1) * 0.5f, row) * SiegeTuning.PackSpacing;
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
            int pack = 1, most = SiegeTuning.PackSize(Wave);
            while (pack < most && pack < queue.Count && !SiegeTuning.IsBoss(queue[pack].Kind)) pack++;
            return pack;
        }
    }
}
