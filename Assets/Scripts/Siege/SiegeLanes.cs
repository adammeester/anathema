using UnityEngine;

namespace Anathema.Siege
{
    // Puts the lanes this run is fought on onto the map (SiegeMap.Lanes). Siege.unity holds each of them twice, both switched
    // off: as it is in play, and for those that can be left out, as the plaza's edge running on where its mouth would be. One of
    // the two is switched on as the scene loads, before anything of it is drawn, on a dedicated server as everywhere else.
    public class SiegeLanes : MonoBehaviour
    {
        [SerializeField] GameObject[] open, closed; // by lane; the first ones are always in use and have nothing in `closed`

        void Awake() => Show();

        public void Show()
        {
            for (int i = 0; i < open.Length; i++)
            {
                bool used = i < SiegeMap.Lanes;
                open[i].SetActive(used);
                if (closed[i] != null) closed[i].SetActive(!used);
            }
        }

        // For the scene's builder.
        public void Configure(GameObject[] open, GameObject[] closed)
        {
            this.open = open;
            this.closed = closed;
        }
    }
}
