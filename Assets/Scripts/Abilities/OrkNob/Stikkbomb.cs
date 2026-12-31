using System.Collections.Generic;
using Anathema.Abilities.Bullgryn;
using Anathema.Combat;
using UnityEngine;

namespace Anathema.Abilities.OrkNob
{
    // E: Stikkbomb. A short wind-up, then he lobs a stick grenade to the cursor (pulled in between a minimum and maximum
    // range). It arcs over walls and characters; a ring marks where it lands and fills during the flight. The blast hurts
    // every enemy inside and shoves them a little outward.
    //
    // EX (Shift+E): Stikkbomb Bundle. Three bombs in a short line along his aim, landing one after another.
    //
    // Every copy throws its own bombs from the cue; only the owner's blasts do damage.
    public class Stikkbomb : Ability
    {
        [SerializeField] float windup = 0.25f;
        [SerializeField] float minRange = 3f;
        [SerializeField] float maxRange = 10f;
        [SerializeField] float flightTime = 0.7f;
        [SerializeField] float radius = 2.4f;
        [SerializeField] float damage = 18f;
        [SerializeField] float shove = 1f;
        [SerializeField] float shoveDuration = 0.15f;
        [SerializeField] float energyPerHit = 6f;

        [Header("EX: Stikkbomb Bundle")]
        [SerializeField] float exEnergyCost = 30f;
        [SerializeField] int exCount = 3;
        [SerializeField] float exSpacing = 1.8f;
        [SerializeField] float exDelay = 0.2f;
        [SerializeField] float exDamage = 14f;

        Energy energy;
        readonly List<Vector3> targets = new List<Vector3>();

        public override string DisplayName => "Stikkbomb";
        public override string KeyLabel => "E";
        public override float ExCost => exEnergyCost;
        public override string ExName => "Stikkbomb Bundle";
        public override string ExDescription => "Stikkbomb Bundle";

        // Bigger Boomz.
        float BlastRadius => NobUpgrade.Has(gameObject, NobUpgrade.BiggerBoomz) ? NobUpgrade.BiggerBoomzRadius : radius;

        protected override float WindupDuration => windup;
        protected override Color WindupColor => NobKit.Brass;

        void Reset()
        {
            cooldown = 7f;
        }

        protected override void Awake()
        {
            base.Awake();
            energy = GetComponent<Energy>();
        }

        protected override bool IsTriggered()
        {
            return Input.GetKeyDown(KeyCode.E) && !NobKit.Grabbing(gameObject);
        }

        protected override void OnWindupStart()
        {
            if (!IsReplica) ExActivation = TrySpendEx(energy, exEnergyCost);

            // Pick the landing spots now, so the rings show through the wind-up.
            targets.Clear();
            Vector3 here = transform.position;
            Vector3 to = NobKit.AimPoint(Health, Aim.AimPoint) - here;
            to.y = 0f;
            Vector3 dir = to.sqrMagnitude < 0.0001f ? transform.forward : to.normalized;
            float dist = Mathf.Clamp(to.magnitude, minRange, maxRange);
            int count = ExActivation ? Mathf.Max(1, exCount) : 1;
            for (int i = 0; i < count; i++)
            {
                // The bundle spreads along the aim, centred on the cursor.
                float along = dist + (i - (count - 1) * 0.5f) * exSpacing;
                along = Mathf.Clamp(along, minRange * 0.6f, maxRange + exSpacing);
                Vector3 spot = new Vector3(here.x + dir.x * along, here.y, here.z + dir.z * along);
                targets.Add(spot);
                BullgrynKit.GroundCircle(spot, BlastRadius, windup + flightTime + i * exDelay, NobKit.Brass);
            }
        }

        protected override void OnWindupCancel()
        {
            if (!IsReplica && ExActivation && energy != null) energy.Restore(exEnergyCost);
            targets.Clear();
        }

        protected override void Activate()
        {
            bool owner = !IsReplica;
            bool bundle = ExActivation;
            Vector3 hand = transform.position + Vector3.up * 1.8f + transform.right * 0.5f;
            for (int i = 0; i < targets.Count; i++)
            {
                Vector3 spot = targets[i];
                float delay = i * exDelay;
                float dmg = bundle ? exDamage : damage;
                // Burny Bombz: one burning area per use; a bundle lights it under the middle bomb.
                bool burns = i == targets.Count / 2 && NobUpgrade.Has(gameObject, NobUpgrade.BurnyBombz);
                if (delay <= 0f) Throw(hand, spot, dmg, owner, burns);
                else StartCoroutine(ThrowLater(delay, spot, dmg, owner, burns));
            }
            Sfx.PlayAt(Sfx.AxeToss, transform.position, 0.3f, 0.8f, 0.9f, 0.4f);
        }

        System.Collections.IEnumerator ThrowLater(float delay, Vector3 spot, float dmg, bool owner, bool burns)
        {
            yield return new WaitForSeconds(delay);
            Throw(transform.position + Vector3.up * 1.8f + transform.right * 0.5f, spot, dmg, owner, burns);
        }

        void Throw(Vector3 from, Vector3 spot, float dmg, bool owner, bool burns)
        {
            GrenadeShell.Launch(from, spot, flightTime, false, () => Burst(spot, dmg, owner, burns));
        }

        protected override void Cancel()
        {
            // Bombs already thrown keep flying.
        }

        void Burst(Vector3 centre, float dmg, bool owner, bool burns)
        {
            Anathema.Abilities.Psyker.PsykerFx.Ring(centre + Vector3.up * 0.1f, 0.2f, BlastRadius, 0.3f, new Color(1f, 0.55f, 0.15f, 0.9f), 0.25f);
            Sfx.PlayAt(Sfx.SlamExplosion, transform.position, 0.4f, 0.95f, 1.1f, 0.8f);
            if (this == null || Health == null) return;
            if (burns)
                Anathema.Abilities.Psyker.FirePool.Spawn(gameObject, Health.Team, centre, NobUpgrade.BurnyBombzRadius,
                    NobUpgrade.BurnyBombzSeconds, NobUpgrade.BurnyBombzDamagePerSecond, owner);
            if (!owner) return;

            bool marked = false;
            var struck = new List<Health>();
            foreach (Collider col in Physics.OverlapSphere(centre + Vector3.up, BlastRadius + 1f, ~0, QueryTriggerInteraction.Ignore))
            {
                Health enemy = col.GetComponentInParent<Health>();
                if (enemy == null || enemy.Team == Health.Team || enemy.IsDead || struck.Contains(enemy)) continue;
                Vector3 to = col.ClosestPoint(centre) - centre;
                to.y = 0f;
                if (to.magnitude > BlastRadius) continue;
                struck.Add(enemy);

                Vector3 out_ = enemy.transform.position - centre;
                out_.y = 0f;
                Hit blast = Hit.Direct(dmg).AsAoe();
                if (out_.sqrMagnitude > 0.01f) blast = blast.WithKnockback(out_.normalized, shove, shoveDuration);
                enemy.Strike(blast, gameObject, landed =>
                {
                    if (!landed) return;
                    if (energy != null) energy.Gain(energyPerHit);
                    if (marked) return;
                    marked = true;
                    HitMarkerSound.Play();
                });
            }
        }
    }
}
