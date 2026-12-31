namespace Anathema.Siege
{
    // The Wild Hunt: fast and fragile. It tests dodging and reacting.
    public static class SiegeHuntBrains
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
