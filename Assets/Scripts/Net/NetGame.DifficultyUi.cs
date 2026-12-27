using UnityEngine;

namespace Anathema.Net
{
    // Choosing how hard a run is, in the lobby.
    public partial class NetGame
    {
        // Champion select during Siege, lower right, in place of the match length: Rect(w - 700, 914, 670, 110), except that a
        // co-op leader's game mode buttons take the top 44 of it.
        void DrawSiegeDifficulty(float w) => DrawSiegeLobbyNote(w);
    }
}
