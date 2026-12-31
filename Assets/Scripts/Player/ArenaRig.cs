using System.Collections.Generic;
using UnityEngine;

namespace Anathema.Player
{
    // Model is the permanent child used for smoothing, leaps and spins. Each loadout underneath
    // it owns a complete skeleton. Search just the visible loadout, never its counter-glow copy.
    public static class ArenaRig
    {
        public static Transform Active(Transform model)
        {
            if (model == null || model.TryGetComponent<ArenaIdle>(out _)) return model;
            Transform first = null;
            for (int i = 0; i < model.childCount; i++)
            {
                var child = model.GetChild(i);
                if (!child.TryGetComponent<ArenaIdle>(out _)) continue;
                if (child.gameObject.activeSelf) return child;
                if (first == null) first = child;
            }
            // During startup all variants may still be hidden. Bind one complete rig,
            // rather than mixing similarly named bones from different loadouts.
            return first != null ? first : model;
        }

        // Gameplay poses use consistent joint names. The artists use three different leg
        // conventions and two for elbows. Preserve exact names for authored sockets.
        public static Transform Find(Transform root, string canonicalName)
        {
            Transform visual = Active(root);
            if (visual == null || string.IsNullOrEmpty(canonicalName)) return null;
            if (visual.TryGetComponent(out ArenaIdle idle)) return idle.Bone(canonicalName);
            return Index(visual).TryGetValue(canonicalName, out var t) ? t : null;
        }

        internal static Dictionary<string, Transform> Index(Transform visual)
        {
            var bones = new Dictionary<string, Transform>();
            foreach (Transform t in visual.GetComponentsInChildren<Transform>(true))
            {
                string name = t.name;
                bones.TryAdd(name, t);
                if (name.Length < 3 || name[name.Length - 2] != '.') continue;
                char side = name[name.Length - 1];
                if (side != 'L' && side != 'R') continue;
                string joint = name.Substring(0, name.Length - 2);
                bones.TryAdd(joint + "_" + side, t);
                switch (joint)
                {
                    case "UpperLeg": bones.TryAdd("Thigh_" + side, t); break;
                    case "Calf":
                    case "LowerLeg": bones.TryAdd("Shin_" + side, t); break;
                    case "LowerArm": bones.TryAdd("Forearm_" + side, t); break;
                }
            }
            return bones;
        }
    }
}
