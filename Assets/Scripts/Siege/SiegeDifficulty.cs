namespace Anathema.Siege
{
    // How hard a run is. Tier 0 is the run as it is tuned in SiegeTuning.
    public static class SiegeDifficulty
    {
        // What a run on this tier pays the account, times what tier 0 pays.
        public static float AccountScale(int tier) => 1f;

        public static string Name(int tier) => "";
    }
}
