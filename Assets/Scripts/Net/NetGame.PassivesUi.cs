using UnityEngine;

namespace Anathema.Net
{
    // Unlocking passives for a champion and choosing which of them a run starts with.
    public partial class NetGame
    {
        // Main menu, under the account's badge: Rect(w - 430, 132, 400, 52) is its own.
        void DrawPassivesMenuButton(float w) { }

        // Champion select during Siege, where the arena modes show VIEW ALL UPGRADES. `r` is that button's place.
        void DrawPassivesLobbyButton(Rect r, string champion) { }

        void DrawPassivesScreen(float w, float h) { }
    }
}
