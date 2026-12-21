using Anathema.Abilities.Bullgryn;
using Anathema.Combat;
using UnityEngine;

namespace Anathema.Abilities.OrkNob
{
    // R: Oi! Ova 'Ere! A short, planted wind-up (a ring marks the reach), then he bellows. Every enemy inside is Taunted
    // for a moment (they walk straight at him and can't attack or use abilities; hits don't break it) and is exposed,
    // taking more damage for a few seconds. Peel that sets up his own damage: it drags divers off his backline and
    // straight onto the choppa. Stuns, silence, panic and knockback during the wind-up interrupt it (refunded).
    public class OiOvaEre : Ability
    {
        [SerializeField] float windup = 0.3f;
        [SerializeField] float radius = 4f;
        [SerializeField] float damage = 4f;
        [SerializeField] float tauntSeconds = 0.9f;
        [SerializeField] float exposed = 0.15f;
        [SerializeField] float exposedSeconds = 2.5f;
        [SerializeField] float energyPerHit = 5f;

        Energy energy;

        public override string DisplayName => "Oi! Ova 'Ere!";
        public override string KeyLabel => "R";
        public override bool RootsMovement => IsWindingUp;

        protected override float WindupDuration => windup;
        protected override Color WindupColor => NobKit.Red;

        void Reset()
        {
            cooldown = 12f;
        }

        protected override void Awake()
        {
            base.Awake();
            energy = GetComponent<Energy>();
        }

        protected override bool IsTriggered()
        {
            return Input.GetKeyDown(KeyCode.R) && !NobKit.Grabbing(gameObject);
        }

        protected override void OnWindupStart()
        {
            BullgrynKit.GroundCircle(transform.position, radius, windup, NobKit.Red);
        }

        protected override void Activate()
        {
            Anathema.Abilities.Psyker.PsykerFx.Ring(transform.position + Vector3.up * 0.1f, 0.5f, radius, 0.35f, NobKit.Red, 0.3f);
            Anathema.Abilities.Psyker.PsykerFx.Ring(transform.position + Vector3.up * 1.6f, 0.3f, radius * 0.6f, 0.25f, NobKit.Red, 0.15f);
            Sfx.PlayAt(Sfx.Fissure, transform.position, 0.45f, 0.55f, 0.65f, 0.8f);
            if (IsReplica) return;

            bool marked = false;
            foreach (Health enemy in NobKit.EnemiesInCone(Health, transform.position, transform.forward, radius, 360f))
            {
                if (enemy.Structure) continue;
                Hit shout = Hit.Direct(damage).AsAoe().WithTaunt(tauntSeconds).WithIrradiate(exposed, exposedSeconds);
                enemy.Strike(shout, gameObject, landed =>
                {
                    if (!landed) return;
                    if (energy != null) energy.Gain(energyPerHit);
                    if (marked) return;
                    marked = true;
                    HitMarkerSound.Play();
                });
            }
        }

        protected override void Cancel() { }
    }
}
