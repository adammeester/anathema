using UnityEngine;

namespace Anathema.Siege
{
    // The second duel's opponent: the image of the champion it faces.
    public static class SiegeMirror
    {
        public const float Speed = 4.8f;

        public static float HealthOn(int wave) => 2400f;

        public static float Build(Transform root, int arena, out float radius, out string displayName)
        {
            SiegeBody.Part(root, PrimitiveType.Capsule, new Color(0.3f, 0.2f, 0.5f), new Vector3(0f, 1.1f, 0f), new Vector3(1f, 1.1f, 1f));
            radius = 0.55f;
            displayName = "Your Image";
            return 2.2f;
        }
    }

    public class MirrorBrain : SiegeBossBrain
    {
        protected override void Think() { }
    }
}
