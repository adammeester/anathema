using Anathema.Net;
using UnityEngine;

namespace Anathema.Siege
{
    // The farming event's enemy: weak, slow to strike and worth gold.
    public static class SiegeStraggler
    {
        public const float Speed = 4f; // a little under a swarmer's: what it carries is heavy

        // Well under a second of a hero's damage on any wave: one or two hits of a basic attack, and always fewer than a swarmer
        // takes.
        public static float HealthOn(int wave) =>
            Mathf.Min(16f * (1f + SiegeTuning.HealthPerWave * (wave - 1)), 0.6f * SiegeTuning.HealthOf(SiegeEnemyKind.Swarmer, wave, 1));

        // Bent double under a sack of gold as large as itself, which is most of what shows from above.
        public static float Build(Transform root, out float radius, out string displayName)
        {
            var cloth = new Color(0.24f, 0.3f, 0.27f);
            var sack = new Color(0.86f, 0.58f, 0.14f);
            var gold = new Color(1f, 0.85f, 0.25f);
            SiegeBody.Part(root, PrimitiveType.Capsule, cloth, new Vector3(0f, 0.45f, 0.05f), new Vector3(0.42f, 0.42f, 0.42f), new Vector3(28f, 0f, 0f));
            SiegeBody.Part(root, PrimitiveType.Sphere, cloth * 1.9f, new Vector3(0f, 0.8f, 0.38f), Vector3.one * 0.3f);
            SiegeBody.Part(root, PrimitiveType.Sphere, sack, new Vector3(0f, 0.85f, -0.25f), new Vector3(0.76f, 0.72f, 0.72f));
            SiegeBody.Part(root, PrimitiveType.Cylinder, gold, new Vector3(0f, 1.2f, -0.25f), new Vector3(0.42f, 0.06f, 0.42f));
            foreach (float side in new[] { -1f, 1f })
                SiegeBody.Part(root, PrimitiveType.Cylinder, gold, new Vector3(0.13f * side, 1.29f, -0.25f + 0.08f * side), new Vector3(0.24f, 0.03f, 0.24f), new Vector3(20f * side, 0f, -25f * side));
            radius = 0.35f;
            displayName = "Straggler";
            return 1.3f;
        }
    }

    // Runs at the nearest player and swings, slowly and weakly. A crowd comes at them from every side rather than in a heap:
    // each keeps to a side of its own, and steps back after a blow to let another one in.
    public class StragglerBrain : SiegeBrain
    {
        const float Reach = 1.6f;
        // A swarmer takes 10 with a blow, about every 1.2 seconds. This is an event about killing: standing in the middle of
        // a full crowd wears a hero down, but no single blow is worth stepping back for.
        public const float Damage = 1.8f, Windup = 0.9f, Recovery = 1.2f;
        const float Beside = 1.1f, Back = 2.8f, BackFor = 1.4f; // metres from the player, waiting for a chance and after a blow; seconds

        int arena;
        Vector3 side, stroll;
        float strollUntil, backUntil;

        protected override void Started()
        {
            arena = SiegeArenas.At(At);
            side = Quaternion.Euler(0f, Me.Id * 137.5f, 0f) * Vector3.forward; // never near the ones just before it
        }

        public override void Tick()
        {
            NetPlayer player = Nearest(SiegeArenas.CommonRadius * 2f);
            if (player == null)
            {
                Stroll();
                return;
            }
            Vector3 target = player.transform.position;
            float distance = Flat(target, At);
            bool back = Time.time < backUntil;
            if (distance <= Reach && Me.Ready && !back)
            {
                Me.Begin(new SiegeAttack
                {
                    Spec = HazardSpec.Cone(At, Toward(target), 1.9f, 80f, Windup),
                    Damage = Damage,
                    Recovery = Recovery,
                });
                backUntil = Time.time + Windup + Recovery + BackFor;
                return;
            }
            // Wide of them while it is far away, and closing in from its own side.
            Me.WalkTo(SiegeMap.Keep(target + side * Mathf.Clamp(distance * 0.35f, back ? Back : Beside, 4f), Me.Radius), 0.3f);
        }

        // Nobody to be seen: about the arena, from one spot to another.
        void Stroll()
        {
            if (Time.time >= strollUntil)
            {
                stroll = SiegeArenas.Centre(arena) + Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * Random.Range(0f, SiegeArenas.CommonRadius - 2f);
                strollUntil = Time.time + Random.Range(2f, 4f);
            }
            Me.WalkTo(stroll, 0.5f, 0.6f);
        }
    }
}
