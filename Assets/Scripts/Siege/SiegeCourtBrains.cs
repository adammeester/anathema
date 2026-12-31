namespace Anathema.Siege
{
    // The Fell Court: its attacks come in patterns with safe ground in them. It tests reading them.
    public static class SiegeCourtBrains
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
