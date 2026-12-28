using UnityEngine;

namespace Anathema.Siege
{
    // The survival event's giant: it can't be hurt, moved or held.
    public static class SiegeGiant
    {
        public const float Speed = 3f;

        public static float Build(Transform root, out float radius, out string displayName)
        {
            SiegeBody.Part(root, PrimitiveType.Capsule, new Color(0.4f, 0.42f, 0.46f), new Vector3(0f, 3f, 0f), new Vector3(3f, 3f, 3f));
            radius = 1.8f;
            displayName = "The Giant";
            return 6f;
        }
    }

    public class GiantBrain : SiegeBossBrain
    {
        protected override void Think() { }
    }
}
