using Anathema.Abilities.Vesper;
using Anathema.Combat;
using UnityEngine;
using Anathema.Player;

namespace Anathema.Abilities.Varkesh
{
    // LMB (click or hold): Fang Rake. Quick cleaves across the front, forehand then backhand. The claw charges up by
    // itself over a few seconds, whether or not he is swinging (his counter fills it at once); when full, his next swing is the Rend: a slower
    // overhead slam that hits much harder and silences what it hits. He can sit on a full charge as long as
    // he likes (haul someone in with Tendril Snare, then Rend them). Landing it spends the charge; a Rend that hits nobody
    // keeps part of it, and one interrupted in the wind-up keeps all of it. Every round starts uncharged.
    // What a charged Rend hits is Riven for a moment: his next Fang Rake hits on them deal a little more and heal him (the Rend itself heals nothing).
    // During Devouring Roar he swings faster and every second swing is a free Rend: damage only, no silence or heal, and it
    // leaves the charge alone.
    //
    // Online: the charge lives on the owner's machine. "Charged" is published as the empowered flag (the blade glows on
    // every screen), and whether a swing is a Rend travels as the cue's EX flag.
    [DefaultExecutionOrder(50)] // after ProceduralWalk, which also writes the spine and arms every LateUpdate
    public class FangRake : Ability, IPassiveStacks
    {
        [Header("Cleave")]
        [SerializeField] float damage = 14f;
        [SerializeField] float range = 2.6f;
        [SerializeField] float arcDegrees = 110f;
        [SerializeField] float windupDuration = 0.15f;
        [SerializeField] float swingDuration = 0.12f;
        [SerializeField] float recoverDuration = 0.25f;
        [SerializeField] float energyPerHit = 6f;

        [Header("Rend (charged)")]
        [SerializeField] float chargeSeconds = 8f;       // empty to full
        [SerializeField] float missedCharge = 0.5f;      // share of the charge left after a Rend that hits nobody
        [SerializeField] float rendDamage = 28f;
        [SerializeField] float rendSilence = 1f;
        [SerializeField] float rendRange = 2.9f;
        [SerializeField] float rendArcDegrees = 90f;
        [SerializeField] float rendWindup = 0.3f;
        [SerializeField] float rendEnergyPerHit = 10f;

        [Header("Riven (after a charged Rend)")]
        [SerializeField] float rivenSeconds = 2.5f;
        [SerializeField] float rivenBonusDamage = 2f;
        [SerializeField] float rivenHeal = 6f;         // once per swing, however many marked enemies it hits

        [Header("Free Rends (Devouring Roar)")]
        [SerializeField] int roarRendEvery = 2;
        [SerializeField] float roarRendDamage = 22f;

        [Header("Pose")]
        [SerializeField] float spineTwist = 32f;
        [SerializeField] float armSwing = 70f;
        [SerializeField] float rendRaise = 140f;

        static readonly string[] BoneNames = { "Spine", "UpperArm_R", "Forearm_R" };

        Energy energy;
        LimbPose pose;
        Transform model;
        bool posed;
        bool cancelled;
        bool active;
        bool rend;
        bool backhand;
        bool spendsCharge;      // owner: the swing in progress is the charged Rend, not a free one
        int cleavesSinceRend;
        float charge;           // owner: 0..1
        bool replicaCharged;
        float speed = 1f;
        float strikeAt, swingEnd, recoverEnd, curWindup;

        public override string DisplayName => "Fang Rake";
        public override string KeyLabel => "LMB";
        protected override bool ScalesWithAttackSpeed => true;

        // The next swing is the charged Rend.
        public bool Charged => IsReplica ? replicaCharged : charge >= 1f;
        public override bool ShowsEmpowered => Charged;
        public override void ShowReplicaEmpowered(bool on) => replicaCharged = on;

        // The charge meter over the action bar.
        const int Pips = 4;
        public string PassiveName => "Rend";
        public int Stacks => Mathf.FloorToInt(charge * Pips + 0.0001f);
        public int MaxStacks => Pips;
        public Color StackColor => VarkeshKit.DevouringRoar;
        public float NextStackProgress => Stacks >= Pips ? 0f : charge * Pips - Stacks;

        void Reset()
        {
            cooldown = 0.75f;
        }

        protected override void Awake()
        {
            base.Awake();
            energy = GetComponent<Energy>();
            model = transform.Find("Model");
            pose = new LimbPose(model, BoneNames);
        }

        void Start()
        {
            gameObject.AddComponent<ClawGlow>().Init(this, transform.Find("Model"));
        }

        protected override void Update()
        {
            if (!IsReplica) TickCharge();
            base.Update();
        }

        // Charges the claw on the spot (the counter, Bared Fangs). Owner only: the charge lives on his machine.
        public void FillCharge()
        {
            if (IsReplica || charge >= 1f) return;
            charge = 1f;
            RevUp();
        }

        // The chain revs up as the charge fills.
        void RevUp() => MeleeSound.ChainSwing(0.35f, 0.7f, 0.75f, 0.6f, at: transform.position);

        void TickCharge()
        {
            // Nothing carries over a death, a round's end or prep (a ready room's dummies are fair game).
            if (Health.IsDead || Anathema.Net.NetGame.Frozen
                || (Anathema.Net.NetGame.InPrep && !Anathema.Arena.ReadyRoom.CanTrain(gameObject)))
            {
                charge = 0f;
                return;
            }
            if (charge >= 1f) return;
            charge = Mathf.Min(1f, charge + Time.deltaTime / Mathf.Max(0.1f, VarkeshUpgrade.Has(gameObject, VarkeshUpgrade.SharpenedTalons) ? VarkeshUpgrade.ItchinChargeTime : chargeSeconds));
            if (charge >= 1f) RevUp();
        }

        protected override bool IsTriggered()
        {
            if (PrimaryFireBlocked || VarkeshKit.Grabbing(gameObject) || VarkeshKit.Shooting(gameObject)) return false;
            return Input.GetMouseButton(0);
        }

        protected override void Activate()
        {
            if (!IsReplica)
            {
                spendsCharge = Charged;
                bool free = VarkeshKit.DevouringRoaring(gameObject) && cleavesSinceRend >= roarRendEvery - 1;
                ExActivation = spendsCharge || free;
                cleavesSinceRend = ExActivation ? 0 : cleavesSinceRend + 1;
            }
            rend = ExActivation;
            if (!rend) backhand = !backhand;

            speed = Enraged.AttackSpeedMultiplier(gameObject);
            curWindup = (rend ? rendWindup : windupDuration) / speed;
            strikeAt = BeginWindup(curWindup, Strike);
            swingEnd = strikeAt + swingDuration / speed;
            recoverEnd = swingEnd + recoverDuration / speed;
            active = true;
            cancelled = false;
        }

        protected override void Cancel()
        {
            if (!active) return;
            cancelled = true;
            active = false;
            recoverEnd = Time.time + recoverDuration;
        }

        void Strike()
        {
            Vector3 dir = VarkeshKit.FlatAim(Aim.AimDirection, transform);
            float reach = rend ? rendRange : range;
            float arc = rend ? rendArcDegrees : arcDegrees;

            SlashEffect.Spawn(transform.position, dir, reach, arc, swingDuration * 2f, rend ? VarkeshKit.Red : VarkeshKit.Iron);
            MeleeSound.Swing(false, rend ? 0.5f : 0.4f, rend ? 0.7f : 0.85f, rend ? 0.8f : 0.98f, at: transform.position);
            if (rend)
            {
                Anathema.Abilities.Vael.VaelFx.Ring(transform.position + dir * reach * 0.6f + Vector3.up * 0.1f, 0.3f, 1.6f, 0.3f, VarkeshKit.Red, 0.2f);
                Sfx.PlayAt(Sfx.HammerSmash, transform.position, 0.5f, 0.75f, 0.85f, 0.6f);
            }
            if (IsReplica) return;

            bool charged = rend && spendsCharge;
            float dealt = charged ? rendDamage : rend ? roarRendDamage : damage;
            bool healed = false;
            int hits = 0;
            foreach (Health enemy in VarkeshKit.EnemiesInCone(Health, transform.position, dir, reach, arc).ToArray())
            {
                bool marked = !enemy.Structure && Riven.IsMarked(enemy.gameObject, gameObject);
                Hit hit = Hit.Direct(marked ? dealt + rivenBonusDamage : dealt);
                if (charged) hit = hit.WithSilence(rendSilence);
                bool marks = charged && !enemy.Structure;
                float heal = marked ? rivenHeal : 0f;
                hits++;
                float gain = rend ? rendEnergyPerHit : energyPerHit;
                enemy.Strike(hit, gameObject, landed =>
                {
                    if (!landed) return;
                    if (energy != null) energy.Gain(gain);
                    if (marks) Riven.Mark(enemy.gameObject, gameObject, rivenSeconds);
                    if (heal <= 0f || healed) return;
                    healed = true;
                    Healing.Apply(Health, heal, gameObject);
                });
            }
            if (charged) charge = hits > 0 ? 0f : missedCharge;
            if (hits > 0) MeleeSound.Impact(hits, at: transform.position);
            // A Rend hits the ground hard enough to send a Hoarfrost casket across the ice.
            if (rend) Anathema.Arena.CasketField.Cone(gameObject, transform.position, dir, reach, arc);
        }

        void LateUpdate()
        {
            float now = Time.time;
            // Contact is frame 11/22. Follow the live strike deadline even on a
            // shortened replica wind-up. An interrupted slash never plays through contact.
            if (!rend && now < recoverEnd)
            {
                if (cancelled) return;
                float frame = now < strikeAt ? 11f * WindupProgress
                    : now < swingEnd ? Mathf.Lerp(11f, 16f, Mathf.InverseLerp(strikeAt, swingEnd, now))
                    : Mathf.Lerp(16f, 22f, Mathf.InverseLerp(swingEnd, recoverEnd, now));
                if (now >= swingEnd) active = false;
                if (ArenaIdle.Sample(model, "Strike", frame / 22f)) return;
            }
            float twist = 0f, arm = 0f, lean = 0f;
            float side = backhand ? -1f : 1f;

            if (active && now < strikeAt)
            {
                float t = Mathf.SmoothStep(0f, 1f, 1f - (strikeAt - now) / Mathf.Max(0.01f, curWindup));
                if (rend) { arm = Mathf.Lerp(0f, -rendRaise, t); lean = Mathf.Lerp(0f, -10f, t); }
                else { twist = Mathf.Lerp(0f, spineTwist * side, t); arm = Mathf.Lerp(0f, -armSwing * 0.6f, t); }
            }
            else if (active && now < swingEnd)
            {
                float t = 1f - (swingEnd - now) / Mathf.Max(0.01f, swingEnd - strikeAt);
                t = 1f - (1f - t) * (1f - t);
                if (rend) { arm = Mathf.Lerp(-rendRaise, 25f, t); lean = Mathf.Lerp(-10f, 22f, t); }
                else { twist = Mathf.Lerp(spineTwist * side, -spineTwist * side, t); arm = Mathf.Lerp(-armSwing * 0.6f, -armSwing * 0.2f, t); }
            }
            else if (now < recoverEnd)
            {
                active = false;
                float t = Mathf.SmoothStep(0f, 1f, 1f - (recoverEnd - now) / Mathf.Max(0.01f, recoverEnd - swingEnd));
                if (rend) { arm = Mathf.Lerp(25f, 0f, t); lean = Mathf.Lerp(22f, 0f, t); }
                else { twist = Mathf.Lerp(-spineTwist * side, 0f, t); arm = Mathf.Lerp(-armSwing * 0.2f, 0f, t); }
            }
            else
            {
                active = false;
                if (posed)
                {
                    pose.Reset();
                    posed = false;
                }
                return;
            }

            posed = true;
            pose.Reset();
            pose.Rotate("Spine", Vector3.up, twist);
            pose.Rotate("Spine", transform.right, lean);
            pose.Rotate("UpperArm_R", transform.right, arm);
        }
    }
}
