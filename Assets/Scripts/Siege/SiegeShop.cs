using UnityEngine;

namespace Anathema.Siege
{
    // The merchant's stall near the shrine. A player standing within Reach can open it and buy, at any time in a run.
    public class SiegeShop : MonoBehaviour
    {
        public const float Reach = 4f;

        public static SiegeShop Build(Vector3 at)
        {
            var go = new GameObject("Siege Shop");
            go.transform.position = at;
            return go.AddComponent<SiegeShop>();
        }

        public bool InReach(Vector3 position)
        {
            Vector3 off = position - transform.position;
            off.y = 0f;
            return off.magnitude <= Reach;
        }

        // Server: `hero` asks for an item, or to sell what is in a place of their inventory. Refuses anything that isn't allowed.
        public void ServerBuy(SiegeHero hero, int item) { }
        public void ServerSell(SiegeHero hero, int place) { }
    }
}
