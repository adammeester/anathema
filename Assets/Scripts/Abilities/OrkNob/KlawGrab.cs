using Anathema.Abilities.Bullgryn;
using Anathema.Combat;
using UnityEngine;

namespace Anathema.Abilities.OrkNob
{
    // Q: Klaw Grab. A short wind-up, then he fires his power klaw out on its chain along his aim. It flies through allies
    // and stops on the first enemy (or a wall, or at the end of its reach); a caught enemy takes the grab damage and is
    // reeled in to just in front of him, snared: the slow lands with the grab and wears off over the reel and a moment
    // after, so they arrive bogged down but free to act, and he has a window to lay into them with the Choppa.
    // He walks freely through the wind-up and while the klaw is out (like Ruh Kaan's pull), but can't use his other
    // abilities until it is back. A miss puts the grab on half its cooldown. Stuns, silence, panic and
    // knockback during the wind-up interrupt it (refunded); C cancels it.
    //
    // EX (Shift+Q): Klaw Krush. The same throw, but he keeps them in the klaw: stunned through the reel and a hold after
    // it, then crushed at the end (no snare).
    //
    // Every copy throws and draws the klaw; the owner resolves the hits.
    [DefaultExecutionOrder(50)]
    public class KlawGrab : Ability, IChainHookOwner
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

        [Header("EX: Klaw Krush")]
        [SerializeField] float exEnergyCost = 35f;
        [SerializeField] float krushHold = 1f;
        [SerializeField] float krushDamage = 30f;

        static readonly string[] BoneNames = { "Spine", "UpperArm_L", "Forearm_L" };

        Energy energy;
        LimbPose pose;
        bool posed;
        Transform klawBone;
        Vector3 klawScale = Vector3.one;
        ChainHook klaw;
        bool krush;
        Health crushing;
        float crushAt;

        // The klaw is out on its chain: he can walk, but his hands are full until it's back.
        public bool KlawOut => klaw != null;

        public override string DisplayName => "Klaw Grab";
        public override string KeyLabel => "Q";
        public override float ExCost => exEnergyCost;
        public override string ExName => "Klaw Krush";
        public override string ExDescription => "Klaw Krush";

        protected override float WindupDuration => windup;
        protected override Color WindupColor => NobKit.Waaagh;

        void Reset()
        {
            cooldown = 10f;
        }

        protected override void Awake()
        {
            base.Awake();
            energy = GetComponent<Energy>();
            Transform model = transform.Find("Model");
            pose = new LimbPose(model, BoneNames);
            if (model != null)
                foreach (Transform t in model.GetComponentsInChildren<Transform>(true))
                    if (t.name == "Klaw") { klawBone = t; klawScale = t.localScale; break; }
        }

        protected override bool IsTriggered()
        {
            return Input.GetKeyDown(KeyCode.Q) && !NobKit.Shooting(gameObject);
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
            krush = ExActivation;
            Vector3 aim = IsReplica && Health.Net != null ? Health.Net.ReplicaAimPoint - transform.position : Aim.AimDirection;
            Vector3 dir = NobKit.FlatAim(aim, transform);
            Sfx.PlayAt(Sfx.AxeToss, transform.position, 0.45f, 0.6f, 0.7f, 0.5f);
            klaw = ChainHook.Throw(this, transform.position + Vector3.up * 1.3f + dir * 0.9f, dir, range, speed, hookRadius, ChainHook.Look.Klaw);
        }

        public bool Catches(Health target) => target.Team != Health.Team;

        // The klaw closed on an enemy: reel them in and snare them (Krush: hold them). Every copy draws the reel; the
        // owner strikes.
        public float OnHooked(Health target)
        {
            Vector3 to = transform.position - target.transform.position;
            to.y = 0f;
            float pull = Mathf.Max(0f, to.magnitude - stopDistance);
            float seconds = Mathf.Max(0.1f, pull / haulSpeed);
            if (IsReplica) return seconds;

            Hit hit = Hit.Direct(grabDamage);
            if (pull > 0.05f) hit = hit.WithKnockback(to.normalized, pull, seconds);
            // The snare starts easing off as the grab lands, so it lasts the reel plus snareSeconds.
            hit = krush ? hit.WithStun(seconds + krushHold) : hit.With(HitRider.FadingSnare(seconds + snareSeconds, snare));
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
                if (krush)
                {
                    crushing = target;
                    crushAt = Time.time + seconds + krushHold;
                }
            });
            return seconds;
        }

        public void OnMissed()
        {
            if (!IsReplica) Miss();
        }

        void Miss()
        {
            SetCooldownRemaining(cooldown * CooldownFactor * missCooldownScale);
            if (krush && energy != null) energy.Restore(exEnergyCost); // a whiffed Krush gives its energy back
            krush = false;
        }

        protected override void Cancel()
        {
            // Dying or C lets go: the klaw drops and nobody gets crushed.
            crushing = null;
            if (klaw != null) Destroy(klaw.gameObject);
            klaw = null;
        }

        protected override void Update()
        {
            base.Update();
            if (Health.IsDead && klaw != null) Cancel();
            if (crushing == null) return;
            if (crushing.IsDead || Health.IsDead)
            {
                crushing = null;
                return;
            }
            if (Time.time < crushAt) return;
            Krush();
        }

        void Krush()
        {
            Health target = crushing;
            crushing = null;
            target.Strike(Hit.Direct(krushDamage), gameObject, landed =>
            {
                if (!landed) return;
                MeleeSound.Impact(at: transform.position);
                Sfx.PlayAt(Sfx.HammerSmash, transform.position, 0.5f, 0.6f, 0.7f, 0.6f);
            });
        }

        void LateUpdate()
        {
            bool reaching = IsWindingUp;
            bool flying = KlawOut;
            // The klaw on his arm is the one flying out on the chain: hide it until it's back.
            if (klawBone != null) klawBone.localScale = flying ? Vector3.zero : klawScale;
            if (!reaching && !flying)
            {
                if (posed)
                {
                    pose.Reset();
                    posed = false;
                }
                return;
            }
            posed = true;
            pose.Reset();
            if (reaching)
            {
                // Cock the klaw arm back, then punch it out as the klaw fires.
                float t = WindupProgress;
                pose.Rotate("Spine", transform.up, Mathf.Lerp(0f, -15f, t));
                pose.Rotate("UpperArm_L", transform.right, Mathf.Lerp(0f, 30f, t));
                pose.Rotate("Forearm_L", transform.right, Mathf.Lerp(0f, -30f, t)); // the talons stay off the floor
            }
            else
            {
                pose.Rotate("Spine", transform.right, 6f);
                NobKit.LevelKlawArm(pose, transform);
            }
        }
    }
}
