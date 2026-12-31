using System.Collections.Generic;
using Anathema.Combat;
using UnityEngine;

namespace Anathema.Abilities.Varkesh
{
    // Shared pieces of Varkesh's kit: colours, aim helpers, and the "is something else holding his arms" checks his
    // abilities use to keep out of each other's way.
    public static class VarkeshKit
    {
        public static readonly Color DevouringRoar = new Color(1f, 0.25f, 0.045f, 0.9f);
        public static readonly Color Red = new Color(0.97f, 0.05f, 0.12f, 0.9f);
        public static readonly Color Brass = new Color(1f, 0.72f, 0.28f, 0.9f);
        public static readonly Color Iron = new Color(0.7f, 0.68f, 0.62f, 0.9f);

        public static List<Health> EnemiesInCone(Health self, Vector3 origin, Vector3 aim, float reach, float arc)
        {
            return Neth.NethKit.EnemiesInCone(self, origin, aim, reach, arc);
        }

        public static Vector3 FlatAim(Vector3 aim, Transform fallback)
        {
            aim.y = 0f;
            return aim.sqrMagnitude < 0.0001f ? fallback.forward : aim.normalized;
        }

        // Where this copy should treat the cursor as: the owner's own aim, or the owner's synced aim on a replica.
        public static Vector3 AimPoint(Health health, Vector3 ownAim)
        {
            if (health != null && health.IsReplica && health.Net != null) return health.Net.ReplicaAimPoint;
            return ownAim;
        }

        // True while Tendril Snare is out on its chain: his hands are full.
        public static bool Grabbing(GameObject nob) => nob.TryGetComponent(out TendrilSnare tendril) && tendril.TendrilOut;

        // True while the Cinder Volley or the Infernal Breath is firing (the Furnace Spit is a single shot).
        public static bool Shooting(GameObject nob) => nob.TryGetComponent(out CinderVolley volley) && volley.Firing;

        // True while his counter's guard is up.
        public static bool Guarding(GameObject nob) => nob.TryGetComponent(out BaredFangs guard) && guard.IsGuarding;

        // True while Devouring Roar is running.
        public static bool DevouringRoaring(GameObject nob) => nob.TryGetComponent(out DevouringRoar w) && w.Active;
    }
}
