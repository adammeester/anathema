using System.Collections.Generic;
using Anathema.Combat;
using UnityEngine;

namespace Anathema.Abilities.OrkNob
{
    // Shared pieces of the Ork Nob's kit: colours, aim helpers, and the "is something else holding his arms" checks his
    // abilities use to keep out of each other's way.
    public static class NobKit
    {
        public static readonly Color Waaagh = new Color(0.45f, 1f, 0.2f, 0.9f);   // ork green
        public static readonly Color Red = new Color(0.95f, 0.18f, 0.06f, 0.9f);   // red paint: it goes fasta
        public static readonly Color Brass = new Color(1f, 0.72f, 0.28f, 0.9f);
        public static readonly Color Iron = new Color(0.7f, 0.68f, 0.62f, 0.9f);

        public static List<Health> EnemiesInCone(Health self, Vector3 origin, Vector3 aim, float reach, float arc)
        {
            return Mandrake.MandrakeKit.EnemiesInCone(self, origin, aim, reach, arc);
        }

        // Raises the klaw arm in front of him with the klaw and its gun level and pointing straight ahead (KustomShoota's
        // muzzle offsets assume this pose). The pose must have UpperArm_L and Forearm_L.
        public static void LevelKlawArm(LimbPose pose, Transform nob, float kick = 0f)
        {
            pose.Rotate("UpperArm_L", nob.right, -40f + kick);
            pose.Rotate("Forearm_L", nob.right, 25.7f); // back down to level...
            pose.Rotate("Forearm_L", nob.up, -12.3f);   // ...and out, since the arm angles inward at rest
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

        // True while the Klaw is out on its chain: his hands are full.
        public static bool Grabbing(GameObject nob) => nob.TryGetComponent(out KlawGrab klaw) && klaw.KlawOut;

        // True while the Kustom Shoota or the Burna is firing (the Rokkit Launcha is a single shot).
        public static bool Shooting(GameObject nob) => nob.TryGetComponent(out KustomShoota shoota) && shoota.Firing;

        // True while his counter's guard is up.
        public static bool Guarding(GameObject nob) => nob.TryGetComponent(out ItMe guard) && guard.IsGuarding;

        // True while WAAAGH! is running.
        public static bool Waaaghing(GameObject nob) => nob.TryGetComponent(out Waaagh w) && w.Active;
    }
}
