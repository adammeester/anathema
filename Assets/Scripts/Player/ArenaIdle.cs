using System;
using System.Collections.Generic;
using UnityEngine;

namespace Anathema.Player
{
    // One per imported visual. There is no animation state machine or transition timer:
    // first lay down the authored idle, then walking, then the ability's current pose.
    // When an ability stops requesting its pose it is gone on the very next draw.
    [DisallowMultipleComponent]
    public sealed class ArenaIdle : MonoBehaviour
    {
        public AnimationClip clip;
        public AnimationClip[] actions;

        Dictionary<string, Transform> bones;
        readonly Dictionary<Transform, Pose> bind = new Dictionary<Transform, Pose>();
        readonly Dictionary<string, AnimationClip> takes = new Dictionary<string, AnimationClip>();
        static readonly string[] LowerBody = { "Hips", "Thigh_L", "Shin_L", "Foot_L", "Thigh_R", "Shin_R", "Foot_R" };
        readonly Pose[] gait = new Pose[LowerBody.Length];

        // The standalone player strips unused Animator components from imported FBXs.
        // Generic clip sampling still needs one, even without a runtime controller.
        public static void Prepare(GameObject visual)
        {
            if (!visual.TryGetComponent<Animator>(out var animator)) animator = visual.AddComponent<Animator>();
            animator.applyRootMotion = false;
            animator.enabled = false;
        }

        void Awake()
        {
            Prepare(gameObject);
            Initialise();
        }

        void Initialise()
        {
            if (bones != null) return;
            bones = ArenaRig.Index(transform);
            foreach (Transform t in bones.Values)
                bind.TryAdd(t, new Pose(t.localPosition, t.localRotation));
        }

        internal Transform Bone(string name)
        {
            Initialise();
            return bones.TryGetValue(name, out var t) ? t : null;
        }

        // Cached before sampling so a newly equipped weapon or a pose added during a cast
        // never records the previous frame's follow-through as its neutral position.
        internal Pose Rest(Transform bone)
        {
            Initialise();
            return bind[bone];
        }

        internal void Idle(float seconds)
        {
            if (clip != null && clip.length > 0f) Draw(clip, Mathf.Repeat(seconds, clip.length));
        }

        // Called in an ability's LateUpdate with its own normalized gameplay phase, including
        // any replay catch-up. Keep the moving legs unless the skill specifically plants them.
        public static bool Sample(Transform model, string action, float progress01, bool fullBody = false)
        {
            Transform visual = ArenaRig.Active(model);
            if (visual == null || !visual.TryGetComponent(out ArenaIdle idle)) return false;
            AnimationClip take = idle.Take(action);
            if (take == null) return false;
            if (!fullBody) idle.KeepGait(true);
            idle.Draw(take, Mathf.Clamp01(progress01) * take.length);
            if (!fullBody) idle.KeepGait(false);
            return true;
        }

        AnimationClip Take(string action)
        {
            if (actions == null || string.IsNullOrEmpty(action)) return null;
            if (takes.TryGetValue(action, out var take)) return take;
            foreach (var item in actions)
                if (item != null && item.name.EndsWith(action, StringComparison.OrdinalIgnoreCase))
                    return takes[action] = item;
            return takes[action] = null;
        }

        void KeepGait(bool save)
        {
            for (int i = 0; i < LowerBody.Length; i++)
            {
                Transform bone = Bone(LowerBody[i]);
                if (bone == null) continue;
                if (save) gait[i] = new Pose(bone.localPosition, bone.localRotation);
                else bone.SetLocalPositionAndRotation(gait[i].position, gait[i].rotation);
            }
        }

        void Draw(AnimationClip take, float seconds)
        {
            // Never let an imported root track drive the player or erase visual alignment.
            transform.GetLocalPositionAndRotation(out var position, out var rotation);
            Vector3 scale = transform.localScale;
            take.SampleAnimation(gameObject, seconds);
            transform.SetLocalPositionAndRotation(position, rotation);
            transform.localScale = scale;
        }
    }
}
