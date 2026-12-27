using Anathema.Siege;
using UnityEngine;

namespace Anathema.Net
{
    // The account: its level and currency on the main menu, its own screen, and what a run paid on the result screen.
    public partial class NetGame
    {
        // Main menu, upper right corner: Rect(w - 430, 24, 400, 96) is its own.
        void DrawAccountBadge(float w) { }

        void DrawAccountScreen(float w, float h) { }

        // Result screen, between the upgrades and the buttons. Returns nothing drawn when the run paid nothing.
        void DrawAccountEarnings(float cx, SiegeGame game) { }
    }
}
