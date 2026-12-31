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
                if (used) Darken(i, false); // the run before this one may have closed it
            }
        }

        static readonly int Tint = Shader.PropertyToID("_Color"), Glow = Shader.PropertyToID("_EmissionColor");

        // A lane whose gate has been destroyed: its fires are out, and what has its colour is grey.
        public void Darken(int lane, bool dark)
        {
            foreach (Light light in open[lane].GetComponentsInChildren<Light>(true)) light.enabled = !dark;
            foreach (Renderer r in open[lane].GetComponentsInChildren<Renderer>(true))
            {
                string material = r.sharedMaterial != null ? r.sharedMaterial.name : "";
                if (material.StartsWith("SiegeFlame") || material == "SiegeFire" || material == "SiegePool") r.enabled = !dark;
                else if (material.StartsWith("SiegeInlay") || material.StartsWith("SiegeCloth"))
                {
                    MaterialPropertyBlock grey = null;
                    if (dark)
                    {
                        grey = new MaterialPropertyBlock();
                        grey.SetColor(Tint, new Color(0.16f, 0.16f, 0.17f));
                        grey.SetColor(Glow, Color.black);
                    }
                    r.SetPropertyBlock(grey);
                }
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
