using System.Collections.Generic;

namespace Anathema.Siege
{
    // What this player has unlocked between runs: more options, never more power.
    public static class SiegeProfile
    {
        public static uint Unlocks => 0u;
        public static List<string> RecordRun(SiegeRunResult result) => new List<string>();
    }
}
