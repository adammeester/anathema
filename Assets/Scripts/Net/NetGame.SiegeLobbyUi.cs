using UnityEngine;

namespace Anathema.Net
{
    // Setting up a Siege run: the menu page where the number of players is chosen, and its place in the lobby.
    public partial class NetGame
    {
        GameMode hostMode; // what the lobby this player is about to host should open on

        void DrawSiegePage(float w, float h)
        {
            DrawMenuPageHeader(w, "SIEGE", "1 - 3 PLAYERS  ·  DEFEND THE SHRINE");
            DrawAccountBadge(w);
            DrawPassivesMenuButton(w);
            DrawSiegeMenu(w * 0.5f - 230, 330, 460);
        }

        // Once this player leads a lobby they opened, sets it to what they chose on the menu.
        void ApplyHostWishes() { }
    }
}
