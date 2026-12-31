using UnityEngine;

namespace Anathema.Siege
{
    // Lives on Body, below the gameplay root. The hazard owns the hit, including its
    // cancellation. A clip reaching its contact frame cannot deal damage or launch a shot.
    [DisallowMultipleComponent]
    public sealed class SiegeMonsterAnimator : MonoBehaviour
    {
        // Ground distance per authored Move cycle. A flier beats its wings on its own clock.
        public float StrideMetres { get; set; } = 1.6f;

        Transform visual;
        AnimationClip idle, move, attack, death;
        Vector3 offset, scale, previous;
        Quaternion facing;
        float idlePhase, movePhase, contactTime;
        int attackId;
        float started, windup;
        bool struck, dying;

        public void Initialise(Transform visual, AnimationClip idle, AnimationClip move,
                               AnimationClip attack, AnimationClip death, float contact01)
        {
            this.visual = visual;
            this.idle = idle;
            this.move = move;
            this.attack = attack;
            this.death = death;
            contactTime = attack != null ? Mathf.Clamp01(contact01) * attack.length : 0f;
            visual.GetLocalPositionAndRotation(out offset, out facing);
            scale = visual.localScale;

            // Generic clip sampling needs an Animator even when the player build stripped
            // it from the FBX. No automatic playback, transitions, or root motion.
            if (!visual.TryGetComponent<Animator>(out var animator))
                animator = visual.gameObject.AddComponent<Animator>();
            animator.applyRootMotion = false;
            animator.enabled = false;

            previous = transform.position;
            // Break up a wave's steps without touching the simulation's random sequence.
            idlePhase = movePhase = Mathf.Repeat(previous.x * 0.37f + previous.z * 0.61f, 1f);
            attackId = 0;
            dying = false;
            enabled = false; // SiegeEnemy drives Tick. Only a detached corpse needs Update.
            Idle();
        }

        public void Windup(int id, float seconds)
        {
            if (dying || attack == null || id == 0 || id == attackId) return;
            attackId = id;
            started = Time.time;
            windup = seconds;
            struck = false;
        }

        public void Strike(int id)
        {
            if (id == 0 || id != attackId || struck) return;
            struck = true;
            started = Time.time;
            // Hazard.Update can run after SiegeEnemy.Update on the impact frame.
            Sample(attack, contactTime);
        }

        public void Cancel(int id)
        {
            if (id == 0 || id != attackId) return;
            attackId = 0;
            Idle();
        }

        public void Tick(bool staggered, bool disabled)
        {
            if (dying || visual == null) return;
            Vector3 position = transform.position;
            Vector3 delta = position - previous;
            previous = position;
            delta.y = 0f;
            float dt = Time.deltaTime;
            if (idle != null && idle.length > 0f)
                idlePhase = Mathf.Repeat(idlePhase + dt / idle.length, 1f);

            if (staggered)
            {
                Idle(20f + 4f * Mathf.Sin(Time.time * 9f));
                return;
            }

            // Only an explicit cancellation ends a wind-up early. An uninterruptible
            // boss cast can continue during crowd control.
            if (attackId != 0)
            {
                float elapsed = Time.time - started;
                if (!struck)
                {
                    float t = windup > 0f ? Mathf.Clamp01(elapsed / windup) : 1f;
                    Sample(attack, t * contactTime);
                    return;
                }
                if (contactTime + elapsed < attack.length)
                {
                    Sample(attack, contactTime + elapsed);
                    return;
                }
                attackId = 0;
            }

            // Follow real ground travel, including slows and fleeing. Ignore tiny replica
            // corrections and cap the cadence during shoves or large snapshot jumps.
            float distance = delta.magnitude;
            if (move != null && move.length > 0f && dt > 0f && distance > 0.05f * dt)
            {
                float cycles = StrideMetres > 0f ? Mathf.Min(distance / StrideMetres, 3f * dt) : dt / move.length;
                movePhase = Mathf.Repeat(movePhase + cycles, 1f);
                Sample(move, movePhase * move.length);
            }
            else Idle(disabled ? 10f : 0f);
        }

        void Idle(float pitch = 0f)
        {
            if (idle != null) Sample(idle, idlePhase * idle.length, pitch);
        }

        void Sample(AnimationClip clip, float seconds, float pitch = 0f)
        {
            clip.SampleAnimation(visual.gameObject, seconds);
            // Preserve the FBX alignment and the scale chosen for this enemy. Only the
            // visual leans. Neither its collider nor the direction of a hazard can change.
            visual.SetLocalPositionAndRotation(offset, pitch == 0f ? facing : Quaternion.Euler(pitch, 0f, 0f) * facing);
            visual.localScale = scale;
        }

        public void Die()
        {
            if (dying) return;
            dying = true;
            attackId = 0;
            if (visual == null || death == null || death.length <= 0f)
            {
                Destroy(gameObject);
                return;
            }
            // The enemy, its collider, health and rewards are removed in the usual frame.
            // Only the cosmetic Body survives long enough to finish its collapse.
            transform.SetParent(null, true);
            started = Time.time;
            Sample(death, 0f);
            enabled = true;
        }

        void Update()
        {
            if (!dying) return;
            float elapsed = Time.time - started;
            Sample(death, Mathf.Min(elapsed, death.length));
            if (elapsed >= death.length) Destroy(gameObject);
        }
    }
}
