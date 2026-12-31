using Anathema.Player;
using UnityEngine;

namespace Anathema.Abilities.Ilyra
{
    // Action clips follow the current cast phase. A tether originates in the reliquary,
    // leaving the hands free to direct the flock, raise a ward or repel an attacker.
    [DefaultExecutionOrder(50)] // after ProceduralWalk, which writes both arms every LateUpdate
    public class IlyraPose : MonoBehaviour
    {
        const float FadeIn = 0.1f;
        const float FadeOut = 0.2f;

        Transform model, reliquary;
        LastLight ultimate;
        float doveUntil;
        const float DoveGesture = 0.3f;
        ArmIk right;
        Transform rightShoulder;
        float rightOutward = -1f;

        bool raise;
        float start;
        float until;
        Vector3 pointAt;

        public static IlyraPose For(GameObject character)
        {
            var pose = character.GetComponent<IlyraPose>();
            if (pose == null) pose = character.AddComponent<IlyraPose>();
            return pose;
        }

        void Awake()
        {
            model = transform.Find("Model");
            if (model == null)
            {
                enabled = false;
                return;
            }

            ultimate = GetComponent<LastLight>();
            reliquary = ArenaRig.Find(model, "Reliquary");
            var upperL = ArenaRig.Find(model, "UpperArm_L");
            rightShoulder = ArenaRig.Find(model, "UpperArm_R");
            var foreR = ArenaRig.Find(model, "Forearm_R");
            var handR = ArenaRig.Find(model, "Hand_R");
            if (rightShoulder != null && foreR != null && handR != null)
            {
                right = new ArmIk(rightShoulder, foreR, handR);
                if (upperL != null) rightOutward = Mathf.Sign(Vector3.Dot(rightShoulder.position - upperL.position, transform.right));
            }
        }

        public Vector3 Heart => reliquary != null ? reliquary.position : transform.position + Vector3.up * 1.3f;

        public void SendDoves() => doveUntil = Time.time + DoveGesture;

        public void Point(Vector3 target, float duration)
        {
            Begin(false, duration);
            pointAt = target;
        }

        // Raise the hand high overhead for `duration` seconds.
        public void Raise(float duration)
        {
            Begin(true, duration);
        }

        public void Release()
        {
            if (until > Time.time + 0.1f) until = Time.time + 0.1f;
        }

        void Begin(bool raised, float duration)
        {
            doveUntil = 0f;
            float now = Time.time;
            if (now >= until || raise != raised) start = now;
            raise = raised;
            until = now + duration;
        }

        void LateUpdate()
        {
            if (ultimate != null && ultimate.SampleGesture(model)) return;
            if (Time.time < doveUntil)
            {
                // The dive begins immediately. Start at the authored launch frame and play
                // the follow-through inside the original pointing window.
                float t = 1f - (doveUntil - Time.time) / DoveGesture;
                if (ArenaIdle.Sample(model, "SendDoves", Mathf.Lerp(0.43f, 1f, t))) return;
            }

            if (right == null || Time.time >= until) return;

            float fade = Mathf.Min(Mathf.Clamp01((Time.time - start) / FadeIn), Mathf.Clamp01((until - Time.time) / FadeOut));
            float weight = Mathf.SmoothStep(0f, 1f, fade);
            float reach = right.Reach * 0.95f;
            Vector3 side = transform.right * rightOutward;
            Vector3 shoulder = rightShoulder.position;

            Vector3 target;
            if (raise)
            {
                Vector3 fwd = transform.forward;
                target = shoulder + (Vector3.up * 0.9f + fwd * 0.3f + side * 0.15f).normalized * reach;
            }
            else
            {
                Vector3 dir = pointAt - shoulder;
                dir.y = Mathf.Clamp(dir.y, -0.5f, 0.5f);
                dir = dir.sqrMagnitude > 1e-4f ? dir.normalized : transform.forward;
                target = shoulder + dir * reach + Vector3.up * (reach * 0.1f);
            }

            right.Solve(target, side + Vector3.down * 0.6f, weight);
        }
    }
}
