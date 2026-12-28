using UnityEngine;

namespace Anathema.Siege
{
    // The first duel's opponent.
    public static class SiegeDuelist
    {
        public const float Speed = 4.6f;

        public static float HealthOn(int wave) => 1200f;

        public static float Build(Transform root, out float radius, out string displayName)
        {
            SiegeBody.Part(root, PrimitiveType.Capsule, new Color(0.6f, 0.2f, 0.2f), new Vector3(0f, 1.1f, 0f), new Vector3(1f, 1.1f, 1f));
            radius = 0.6f;
            displayName = "The Champion";
            return 2.3f;
        }
    }

    public class DuelistBrain : SiegeBossBrain
    {
        protected override void Think() { }
    }
}
