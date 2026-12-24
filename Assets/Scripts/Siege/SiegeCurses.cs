namespace Anathema.Siege
{
    // Curses taken from relics; each lasts for the rest of the run.
    public static class SiegeCurses
    {
        public static int Roll(uint active, uint unlocks, System.Random random) => -1; // -1: none left
        public static string Name(int curse) => "";
        public static string Description(int curse) => "";
        public static SiegeModifiers Modifiers(uint active) => SiegeModifiers.None;
    }
}
