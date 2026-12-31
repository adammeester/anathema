using Anathema.Abilities.Torvald;
using Anathema.Combat;
using UnityEngine;
using Anathema.Player;

namespace Anathema.Abilities.Varkesh
{
    // Q: Tendril Snare. A short wind-up, then he fires his power tendril out on its chain along his aim. It flies through allies
    // and stops on the first enemy (or a wall, or at the end of its reach); a caught enemy takes the grab damage and is
    // reeled in to just in front of him, snared: the slow lands with the grab and wears off over the reel and a moment
    // after, so they arrive bogged down but free to act, and he has a window to lay into them with the Claw.
    // He walks freely through the wind-up and while the tendril is out (like Ruh Kaan's pull), but can't use his other
    // abilities until it is back. A miss puts the grab on half its cooldown. Stuns, silence, panic and
    // knockback during the wind-up interrupt it (refunded); C cancels it.
    //
    // EX (Shift+Q): Constrict. The same throw, but he keeps them in the tendril: stunned through the reel and a hold after
    // it, then crushed at the end (no snare).
    //
    // Every copy throws and draws the tendril; the owner resolves the hits.
    [DefaultExecutionOrder(70)]
    public class TendrilSnare : Ability, IChainHookOwner
    {
        [SerializeField] float windup = 0.2f;
        [SerializeField] float range = 6f;
        [SerializeField] float speed = 26f;
        [SerializeField] float hookRadius = 0.5f;
        [SerializeField] float grabDamage = 10f;
        [SerializeField] float stopDistance = 1.6f;   // reeled-in enemies end up this far from him
        [SerializeField] float haulSpeed = 18f;       // metres per second of the reel
        [SerializeField] float snareSeconds = 1.2f;   // how long the snare lasts after they arrive
        [SerializeField] float snare = 0.7f;          // slow when the grab lands, easing to nothing
        [SerializeField] float missCooldownScale = 0.5f;
        [SerializeField] float energyPerHit = 10f;

        [Header("EX: Constrict")]
        [SerializeField] float exEnergyCost = 35f;
        [SerializeField] float constrictHold = 1f;
        [SerializeField] float constrictDamage = 30f;

        Energy energy;
        Transform model;
        readonly Transform[] tendrils = new Transform[63];
        float launched, reelStart, reelDuration, holdEnd;
        Health held;
        ChainHook tendril;
        bool constrict;
        Health crushing;
        float crushAt;

        // The tendril is out on its chain: he can walk, but his hands are full until it's back.
        public bool TendrilOut => tendril != null;

        public override string DisplayName => "Tendril Snare";
        public override string KeyLabel => "Q";
        public override float ExCost => exEnergyCost;
        public override string ExName => "Constrict";
        public override string ExDescription => "Constrict";

        protected override float WindupDuration => windup;
        protected override Color WindupColor => VarkeshKit.DevouringRoar;

        void Reset()
        {
            cooldown = 10f;
        }

        protected override void Awake()
        {
            base.Awake();
            energy = GetComponent<Energy>();
            model = transform.Find("Model");
            if (model == null) return;
            for (int i = 0; i < tendrils.Length; i++)
                tendrils[i] = ArenaRig.Find(model, $"Snare{i / 21}_{i % 21:00}");
        }

        protected override bool IsTriggered()
        {
            return Input.GetKeyDown(KeyCode.Q) && !VarkeshKit.Shooting(gameObject);
        }

        protected override void OnWindupStart()
        {
            if (!IsReplica) ExActivation = TrySpendEx(energy, exEnergyCost);
        }

        protected override void OnWindupCancel()
        {
            if (!IsReplica && ExActivation && energy != null) energy.Restore(exEnergyCost);
        }

        protected override void Activate()
        {
            constrict = ExActivation;
            held = null;
            launched = Time.time;
            reelDuration = 0f;
            Vector3 aim = IsReplica && Health.Net != null ? Health.Net.ReplicaAimPoint - transform.position : Aim.AimDirection;
            Vector3 dir = VarkeshKit.FlatAim(aim, transform);
            Sfx.PlayAt(Sfx.HuntingAxe, transform.position, 0.45f, 0.6f, 0.7f, 0.5f);
            tendril = ChainHook.Throw(this, transform.position + Vector3.up * 1.3f + dir * 0.9f, dir, range, speed, hookRadius, ChainHook.Look.Tendril);
        }

        public bool Catches(Health target) => target.Team != Health.Team;

        // The tendril closed on an enemy: reel them in and snare them (Constrict: hold them). Every copy draws the reel; the
        // owner strikes.
        public float OnHooked(Health target)
        {
            Vector3 to = transform.position - target.transform.position;
            to.y = 0f;
            float pull = Mathf.Max(0f, to.magnitude - stopDistance);
            float seconds = Mathf.Max(0.1f, pull / haulSpeed);
            reelStart = Time.time;
            reelDuration = seconds;
            held = target;
            holdEnd = reelStart + seconds + (constrict ? constrictHold : 0f);
            if (IsReplica) return seconds;

            Hit hit = Hit.Direct(grabDamage);
            if (pull > 0.05f) hit = hit.WithKnockback(to.normalized, pull, seconds);
            // The snare starts easing off as the grab lands, so it lasts the reel plus snareSeconds.
            hit = constrict ? hit.WithStun(seconds + constrictHold) : hit.With(HitRider.FadingSnare(seconds + snareSeconds, snare));
            target.Strike(hit, gameObject, landed =>
            {
                if (this == null) return;
                if (!landed)
                {
                    Miss();
                    return;
                }
                if (energy != null) energy.Gain(energyPerHit);
                HitMarkerSound.Play();
                MeleeSound.Impact(at: transform.position);
                if (constrict)
                {
                    crushing = target;
                    crushAt = Time.time + seconds + constrictHold;
                }
            });
            return seconds;
        }

        public void OnMissed()
        {
            reelStart = Time.time;
            reelDuration = 0.2f;
            if (!IsReplica) Miss();
        }

        void Miss()
        {
            held = null;
            SetCooldownRemaining(cooldown * CooldownFactor * missCooldownScale);
            if (constrict && energy != null) energy.Restore(exEnergyCost); // a whiffed Constrict gives its energy back
            constrict = false;
        }

        protected override void Cancel()
        {
            // Dying or C lets go: the tendril drops and nobody gets crushed.
            crushing = null;
            if (tendril != null) Destroy(tendril.gameObject);
            tendril = null;
            held = null;
        }

        protected override void Update()
        {
            base.Update();
            if (Health.IsDead && tendril != null) Cancel();
            if (crushing == null) return;
            if (crushing.IsDead || Health.IsDead)
            {
                crushing = null;
                return;
            }
            if (Time.time < crushAt) return;
            Constrict();
        }

        void Constrict()
        {
            Health target = crushing;
            crushing = null;
            target.Strike(Hit.Direct(constrictDamage), gameObject, landed =>
            {
                if (!landed) return;
                MeleeSound.Impact(at: transform.position);
                Sfx.PlayAt(Sfx.HammerSmash, transform.position, 0.5f, 0.6f, 0.7f, 0.6f);
            });
        }

        void LateUpdate()
        {
            if (IsWindingUp)
            {
                ArenaIdle.Sample(model, "Reel", WindupProgress * (6f / 36f));
                return;
            }

            // The original hook keeps all hit tests and displacement. Its position
            // drives the fingertips while in flight, then the victim drives the grip.
            bool holding = held != null && !held.IsDead && Time.time < holdEnd;
            if (!TendrilOut && !holding) return;
            float frame = reelDuration <= 0f
                ? Mathf.Lerp(6f, 13f, (Time.time - launched) * speed / Mathf.Max(range, 0.01f))
                : Mathf.Lerp(13f, holding ? 19f : 31f, (Time.time - reelStart) / reelDuration);
            if (!ArenaIdle.Sample(model, "Reel", frame / 36f)) return;
            Vector3 goal = holding ? held.transform.position + Vector3.up * 1.2f : tendril.transform.position;
            if (tendrils[20] == null || tendrils[41] == null || tendrils[62] == null) return;
            Vector3 tip = (tendrils[20].position + tendrils[41].position + tendrils[62].position) / 3f;
            Vector3 offset = goal - tip;
            // The three parallel control chains retain their authored curl.
            for (int i = 1; i < 21; i++)
                for (int strand = 0; strand < 3; strand++)
                {
                    Transform joint = tendrils[21 * strand + i];
                    if (joint != null) joint.position += offset * (i / 20f);
                }
        }
    }
}
