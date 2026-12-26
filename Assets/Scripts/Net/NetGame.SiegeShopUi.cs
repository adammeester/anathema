using Anathema.Siege;
using UnityEngine;

namespace Anathema.Net
{
    // Siege: the equipment this player wears, and the shop's panel.
    public partial class NetGame
    {
        // A panel that needs the cursor is up: the cursor shows and abilities hold still, but the player can still walk.
        static bool SiegePanelOpen => false;

        void DrawSiegeShop(float w, float h, SiegeGame game) { }
    }
}
