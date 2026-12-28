using UnityEngine;

namespace Anathema.Siege
{
    // The farming event's enemy: weak, slow to strike and worth gold.
    public static class SiegeStraggler
    {
        public const float Speed = 3.6f;

        public static float HealthOn(int wave) => 20f * (1f + SiegeTuning.HealthPerWave * (wave - 1));

        public static float Build(Transform root, out float radius, out string displayName)
        {
            SiegeBody.Part(root, PrimitiveType.Capsule, new Color(0.85f, 0.7f, 0.25f), new Vector3(0f, 0.7f, 0f), new Vector3(0.6f, 0.6f, 0.6f));
            radius = 0.4f;
            displayName = "Straggler";
            return 1.5f;
        }
    }

    public class StragglerBrain : SiegeBrain
    {
        public override void Tick() { }
    }
}
