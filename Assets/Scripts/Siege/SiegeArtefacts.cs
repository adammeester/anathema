using System;
using System.Collections.Generic;

namespace Anathema.Siege
{
    // The items only a duel can win.
    public static class SiegeArtefacts
    {
        // Catalogue ids of what the winner of this duel can choose from.
        public static IReadOnlyList<int> Prizes(SiegeEventKind kind) => Array.Empty<int>();

        // Server: puts an artefact on a hero. It has a place of its own, so nothing comes off for it.
        public static void Give(SiegeHero hero, int id) { }
    }
}
