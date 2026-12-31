using System.Collections.Generic;
using Anathema.Player;
using UnityEngine;

namespace Anathema.Abilities
{
    // Procedural attack layer over the current loadout's idle and locomotion.
    // Bones are looked up by name under `modelRoot`, remembered at their rest rotation, and rotated about
    // world-space axes so the rig's bone roll does not matter. Call Reset() then Rotate() in hierarchy order
    // (parent bones first) each frame the pose is active, and Reset() once when it ends.
    public class LimbPose
    {
        readonly Dictionary<string, Transform> bones = new Dictionary<string, Transform>();
        readonly Dictionary<string, Pose> rest = new Dictionary<string, Pose>();
        readonly Transform model;
        readonly string[] names;
        Transform visual;

        public LimbPose(Transform modelRoot, params string[] boneNames)
        {
            model = modelRoot;
            names = boneNames;
            Bind();
        }

        // The ability may survive many swaps. Retain its phase and only change the joints it drives.
        void Bind()
        {
            if (model == null || (visual != null && visual.gameObject.activeSelf)) return;
            var next = ArenaRig.Active(model);
            if (next == visual) return;
            visual = next;
            bones.Clear();
            rest.Clear();
            var idle = visual.GetComponent<ArenaIdle>();
            var index = idle == null ? ArenaRig.Index(visual) : null;
            foreach (string name in names)
            {
                Transform t;
                if (idle != null) t = idle.Bone(name);
                else index.TryGetValue(name, out t);
                if (t == null) continue;
                bones[name] = t;
                rest[name] = idle != null ? idle.Rest(t) : new Pose(t.localPosition, t.localRotation);
            }
        }

        public bool Has(string bone)
        {
            return Get(bone) != null;
        }

        public void Reset()
        {
            Bind();
            foreach (var pair in bones)
            {
                Pose pose = rest[pair.Key];
                if (pair.Value != null) pair.Value.SetLocalPositionAndRotation(pose.position, pose.rotation);
            }
        }

        // The bone's transform, or null when the model does not have it.
        public Transform Get(string bone)
        {
            Bind();
            return bones.TryGetValue(bone, out Transform t) ? t : null;
        }

        // Rotates `bone` about its own joint by `degrees` around a world-space axis. Missing bones are ignored.
        public void Rotate(string bone, Vector3 worldAxis, float degrees)
        {
            Transform t = Get(bone);
            if (t == null) return;
            t.rotation = Quaternion.AngleAxis(degrees, worldAxis) * t.rotation;
        }
    }
}
