using UnityEngine;

namespace Anathema.Siege
{
    // What the leader of a lobby may change about a Siege run: how many lanes the map has, and whether duels are held. The
    // server decides, every machine is told with the lobby (NetGame.SiegeRules), and nothing here changes during a run.
    public static class SiegeRules
    {
        public const int MinLanes = 1;
        public const int DefaultLanes = SiegeMap.MaxLanes;
        public const bool DefaultDuels = true;

        // The lanes in use are always the first ones: 0 to Lanes - 1. The others are not on the map at all.
        public static int Lanes { get; private set; } = DefaultLanes;
        public static bool Duels { get; private set; } = DefaultDuels; // every kind: between players, and against a champion or an image

        public static void Set(int lanes, bool duels)
        {
            Lanes = Mathf.Clamp(lanes, MinLanes, SiegeMap.MaxLanes);
            Duels = duels;
        }

        public static void Reset() => Set(DefaultLanes, DefaultDuels);
    }
}
