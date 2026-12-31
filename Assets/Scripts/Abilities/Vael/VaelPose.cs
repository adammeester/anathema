using Anathema.Player;
using UnityEngine;

namespace Anathema.Abilities.Vael
{
    // ProceduralWalk restores the sampled idle before this overlay every frame.
    // Pose only the spine and shoulders, preserving the animated shards and captive bolt.
    [DefaultExecutionOrder(35)]
    [DisallowMultipleComponent]
    public sealed class VaelPose : MonoBehaviour
    {
        SparkLance primary;
        ForkedSky arc;
        FulminatingBind bind;
        Thunderclap snap;
        Flashstep step;
        GaleWard ward;
        LimbPose pose;
        Transform crystal, palm;

        void Awake()
        {
            var model = transform.Find("Model");
            primary = GetComponent<SparkLance>();
            arc = GetComponent<ForkedSky>();
            bind = GetComponent<FulminatingBind>();
            snap = GetComponent<Thunderclap>();
            step = GetComponent<Flashstep>();
            ward = GetComponent<GaleWard>();
            pose = new LimbPose(model, "Spine", "UpperArm_L", "UpperArm_R");
            crystal = ArenaRig.Find(model, "StaffCast");
            palm = ArenaRig.Find(model, "CastPoint");
        }

        // The sockets attach effects only. Physics traces and projectile spawns stay on the aim line.
        public static Vector3 Socket(Transform caster, Vector3 fallback, bool staff = false)
        {
            if (!caster.TryGetComponent(out VaelPose rig)) return fallback;
            var socket = staff ? rig.crystal : rig.palm;
            return socket != null ? socket.position : fallback;
        }

        void LateUpdate()
        {
            if (Time.deltaTime <= 0f) return;
            if (arc != null && arc.IsWindingUp)
            {
                float t = arc.CastProgress;
                bool slam = VaelUpgrade.HoldsStave(gameObject);
                Gesture(t, slam ? -12f : -5f, slam ? -38f : -18f, -12f);
            }
            else if (snap != null && snap.IsWindingUp) Gesture(snap.CastProgress, -6f, -14f, -30f);
            else if (bind != null && bind.IsWindingUp) Gesture(bind.CastProgress, 7f, -20f, -16f);
            else if (ward != null && ward.IsWindingUp) Gesture(ward.CastProgress, -10f, -24f, -22f);
            else if (step != null && step.IsWindingUp) Gesture(step.CastProgress, 16f, 10f, 18f);
            else if (primary != null && primary.IsWindingUp)
            {
                float t = primary.CastProgress;
                if (VaelUpgrade.HoldsStave(gameObject))
                {
                    // Wind away from the strike, then cut across the aim line as it lands.
                    float swing = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 1f, t));
                    float wind = Mathf.SmoothStep(0f, 1f, t / 0.45f);
                    pose.Rotate("Spine", Vector3.up, 28f * wind - 60f * swing);
                    pose.Rotate("UpperArm_R", transform.right, -18f * wind + 32f * swing);
                }
                else Gesture(t, 6f, -6f, -18f);
            }
        }

        void Gesture(float progress, float lean, float staff, float reach)
        {
            float t = Mathf.SmoothStep(0f, 1f, progress);
            pose.Rotate("Spine", transform.right, lean * t);
            pose.Rotate("UpperArm_R", transform.right, staff * t);
            pose.Rotate("UpperArm_L", transform.right, reach * t);
        }
    }
}
