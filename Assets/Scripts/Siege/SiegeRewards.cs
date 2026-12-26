using Anathema.Net;
using UnityEngine;

namespace Anathema.Siege
{
    // Gold and experience for every enemy that falls. Each player gets the full award whoever dealt the blow, so nobody
    // competes for kills; more players face more enemies, so an award is smaller the larger the party.
    public static class SiegeRewards
    {
        public static int GoldOf(SiegeEnemyKind kind, bool elite, int wave, int players) => 0;
        public static int XpOf(SiegeEnemyKind kind, bool elite, int wave, int players) => 0;

        // Server: an enemy fell. `scale`: what the relics taken so far make of an award; `bounty`: gold on top of it.
        public static void Pay(SiegeEnemy enemy, int wave, float scale = 1f, int bounty = 0)
        {
            int players = NetPlayer.All.Count;
            foreach (NetPlayer p in NetPlayer.All)
                if (p != null && p.TryGetComponent(out SiegeHero hero))
                    hero.Award(Mathf.RoundToInt(GoldOf(enemy.Kind, enemy.Elite, wave, players) * scale) + bounty,
                        Mathf.RoundToInt(XpOf(enemy.Kind, enemy.Elite, wave, players) * scale));
        }
    }
}
