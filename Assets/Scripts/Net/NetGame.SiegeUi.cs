using Anathema.Siege;
using UnityEngine;

namespace Anathema.Net
{
    // Everything Siege draws: the run's HUD, the upgrade cards, the vote, and the result screen.
    public partial class NetGame
    {
        // Called every OnGUI while a siege match is on (phases Playing, Prep and Over), in the 1080-high virtual space.
        void DrawSiege(float w, float h)
        {
            if (phase == Phase.Prep) { DrawMatch(w, h); return; }
        }
    }
}
