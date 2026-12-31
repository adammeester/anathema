namespace Anathema.Siege
{
    // The Rift Brood: slow and tough, and it fights over ground. It tests whether the players can hold theirs.
    public static class SiegeBroodBrains
    {
        public static SiegeBrain For(SiegeEnemyKind kind, bool elite)
        {
            switch (kind)
            {
                case SiegeEnemyKind.Marksman: return new MarksmanBrain();
                case SiegeEnemyKind.Brute: return new BruteBrain();
                default: return new SwarmerBrain();
            }
        }
    }
}
