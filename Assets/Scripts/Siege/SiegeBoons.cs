using UnityEngine;

namespace Anathema.Siege
{
    // The upgrades one player has taken this run. On that player's object on every machine.
    public class SiegeBoons : MonoBehaviour
    {
        public void Take(int boon) { }
        public void WaveStarted() { }
        public float TakenScale(GameObject source) => 1f;
        public static float DealtScale(GameObject source, SiegeEnemy victim) => 1f;
    }

    public static class SiegeBoonCatalog
    {
        public static int[] Roll(SiegeBoons owned, int count, uint unlocks, bool rareOnly, System.Random random) => new[] { 0, 1, 2 };
    }
}
