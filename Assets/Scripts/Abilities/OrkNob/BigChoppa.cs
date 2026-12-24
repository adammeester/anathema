using Anathema.Abilities.GreyKnightInterceptor;
using Anathema.Combat;
using UnityEngine;

namespace Anathema.Abilities.OrkNob
{
    // LMB (click or hold): Big Choppa. Quick cleaves across the front, forehand then backhand. The choppa charges up by
    // itself over a few seconds, whether or not he is swinging (his counter fills it at once); when full, his next swing is the Krump: a slower
    // overhead slam that hits much harder and silences what it hits. He can sit on a full charge as long as
    // he likes (haul someone in with the Klaw, then Krump them). Landing it spends the charge; a Krump that hits nobody
    // keeps part of it, and one interrupted in the wind-up keeps all of it. Every round starts uncharged.
    // What a charged Krump hits is Krumped for a moment: his next Big Choppa hits on them deal a little more and heal him (the Krump itself heals nothing).
    // During WAAAGH! he swings faster and every second swing is a free Krump: damage only, no silence or heal, and it
    // leaves the charge alone.
    //
    // Online: the charge lives on the owner's machine. "Charged" is published as the empowered flag (the blade glows on
    // every screen), and whether a swing is a Krump travels as the cue's EX flag.
    [DefaultExecutionOrder(50)] // after ProceduralWalk, which also writes the spine and arms every LateUpdate
    public class BigChoppa : Ability, IPassiveStacks
    {
        [Header("Cleave")]
        [SerializeField] float damage = 14f;
        [SerializeField] float range = 2.6f;
        [SerializeField] float arcDegrees = 110f;
        [SerializeField] float windupDuration = 0.15f;
        [SerializeField] float swingDuration = 0.12f;
        [SerializeField] float recoverDuration = 0.25f;
        [SerializeField] float energyPerHit = 6f;

        [Header("Krump (charged)")]
        [SerializeField] float chargeSeconds = 8f;       // empty to full
        [SerializeField] float missedCharge = 0.5f;      // share of the charge left after a Krump that hits nobody
        [SerializeField] float krumpDamage = 28f;
        [SerializeField] float krumpSilence = 1f;
        [SerializeField] float krumpRange = 2.9f;
        [SerializeField] float krumpArcDegrees = 90f;
        [SerializeField] float krumpWindup = 0.3f;
        [SerializeField] float krumpEnergyPerHit = 10f;

        [Header("Krumped (after a charged Krump)")]
        [SerializeField] float krumpedSeconds = 2.5f;
        [SerializeField] float krumpedBonusDamage = 2f;
        [SerializeField] float krumpedHeal = 6f;         // once per swing, however many marked enemies it hits

        [Header("Free Krumps (WAAAGH!)")]
        [SerializeField] int waaaghKrumpEvery = 2;
        [SerializeField] float waaaghKrumpDamage = 22f;

        [Header("Pose")]
        [SerializeField] float spineTwist = 32f;
        [SerializeField] float armSwing = 70f;
        [SerializeField] float krumpRaise = 140f;

        static readonly string[] BoneNames = { "Spine", "UpperArm_R", "Forearm_R" };

        Energy energy;
        LimbPose pose;
        bool posed;
        bool active;
        bool krump;
        bool backhand;
        bool spendsCharge;      // owner: the swing in progress is the charged Krump, not a free one
        int cleavesSinceKrump;
        float charge;           // owner: 0..1
        bool replicaCharged;
        float speed = 1f;
        float strikeAt, swingEnd, recoverEnd, curWindup;

        public override string DisplayName => "Big Choppa";
        public override string KeyLabel => "LMB";
        protected override bool ScalesWithAttackSpeed => true;

        // The next swing is the charged Krump.
        public bool Charged => IsReplica ? replicaCharged : charge >= 1f;
        public override bool ShowsEmpowered => Charged;
        public override void ShowReplicaEmpowered(bool on) => replicaCharged = on;

        // The charge meter over the action bar.
        const int Pips = 4;
        public string PassiveName => "Krump";
        public int Stacks => Mathf.FloorToInt(charge * Pips + 0.0001f);
        public int MaxStacks => Pips;
        public Color StackColor => NobKit.Waaagh;
        public float NextStackProgress => Stacks >= Pips ? 0f : charge * Pips - Stacks;

        void Reset()
        {
            cooldown = 0.75f;
        }

        protected override void Awake()
        {
            base.Awake();
            energy = GetComponent<Energy>();
            pose = new LimbPose(transform.Find("Model"), BoneNames);
        }

        void Start()
        {
            gameObject.AddComponent<ChoppaGlow>().Init(this, transform.Find("Model"));
        }

        protected override void Update()
        {
            if (!IsReplica) TickCharge();
            base.Update();
        }

        // Charges the choppa on the spot (the counter, 'It Me!). Owner only: the charge lives on his machine.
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
            charge = Mathf.Min(1f, charge + Time.deltaTime / Mathf.Max(0.1f, NobUpgrade.Has(gameObject, NobUpgrade.ItchinToKrump) ? NobUpgrade.ItchinChargeTime : chargeSeconds));
            if (charge >= 1f) RevUp();
        }

        protected override bool IsTriggered()
        {
            if (PrimaryFireBlocked || NobKit.Grabbing(gameObject) || NobKit.Shooting(gameObject)) return false;
            return Input.GetMouseButton(0);
        }

        protected override void Activate()
        {
            if (!IsReplica)
            {
                spendsCharge = Charged;
                bool free = NobKit.Waaaghing(gameObject) && cleavesSinceKrump >= waaaghKrumpEvery - 1;
                ExActivation = spendsCharge || free;
                cleavesSinceKrump = ExActivation ? 0 : cleavesSinceKrump + 1;
            }
            krump = ExActivation;
            if (!krump) backhand = !backhand;

            speed = Enraged.AttackSpeedMultiplier(gameObject);
            curWindup = (krump ? krumpWindup : windupDuration) / speed;
            strikeAt = BeginWindup(curWindup, Strike);
            swingEnd = strikeAt + swingDuration / speed;
            recoverEnd = swingEnd + recoverDuration / speed;
            active = true;
        }

        protected override void Cancel()
        {
            if (!active) return;
            active = false;
            recoverEnd = Time.time + recoverDuration;
        }

        void Strike()
        {
            Vector3 dir = NobKit.FlatAim(Aim.AimDirection, transform);
            float reach = krump ? krumpRange : range;
            float arc = krump ? krumpArcDegrees : arcDegrees;

            SlashEffect.Spawn(transform.position, dir, reach, arc, swingDuration * 2f, krump ? NobKit.Red : NobKit.Iron);
            MeleeSound.Swing(false, krump ? 0.5f : 0.4f, krump ? 0.7f : 0.85f, krump ? 0.8f : 0.98f, at: transform.position);
            if (krump)
            {
                Anathema.Abilities.Psyker.PsykerFx.Ring(transform.position + dir * reach * 0.6f + Vector3.up * 0.1f, 0.3f, 1.6f, 0.3f, NobKit.Red, 0.2f);
                Sfx.PlayAt(Sfx.HammerSmash, transform.position, 0.5f, 0.75f, 0.85f, 0.6f);
            }
            if (IsReplica) return;

            bool charged = krump && spendsCharge;
            float dealt = charged ? krumpDamage : krump ? waaaghKrumpDamage : damage;
            bool healed = false;
            int hits = 0;
            foreach (Health enemy in NobKit.EnemiesInCone(Health, transform.position, dir, reach, arc).ToArray())
            {
                bool marked = !enemy.Structure && Krumped.IsMarked(enemy.gameObject, gameObject);
                Hit hit = Hit.Direct(marked ? dealt + krumpedBonusDamage : dealt);
                if (charged) hit = hit.WithSilence(krumpSilence);
                bool marks = charged && !enemy.Structure;
                float heal = marked ? krumpedHeal : 0f;
                hits++;
                float gain = krump ? krumpEnergyPerHit : energyPerHit;
                enemy.Strike(hit, gameObject, landed =>
                {
                    if (!landed) return;
                    if (energy != null) energy.Gain(gain);
                    if (marks) Krumped.Mark(enemy.gameObject, gameObject, krumpedSeconds);
                    if (heal <= 0f || healed) return;
                    healed = true;
                    Healing.Apply(Health, heal, gameObject);
                });
            }
            if (charged) charge = hits > 0 ? 0f : missedCharge;
            if (hits > 0) MeleeSound.Impact(hits, at: transform.position);
            // A Krump hits the ground hard enough to send a Hoarfrost casket across the ice.
            if (krump) Anathema.Arena.CasketField.Cone(gameObject, transform.position, dir, reach, arc);
        }

        void LateUpdate()
        {
            float now = Time.time;
            float twist = 0f, arm = 0f, lean = 0f;
            float side = backhand ? -1f : 1f;

            if (active && now < strikeAt)
            {
                float t = Mathf.SmoothStep(0f, 1f, 1f - (strikeAt - now) / Mathf.Max(0.01f, curWindup));
                if (krump) { arm = Mathf.Lerp(0f, -krumpRaise, t); lean = Mathf.Lerp(0f, -10f, t); }
                else { twist = Mathf.Lerp(0f, spineTwist * side, t); arm = Mathf.Lerp(0f, -armSwing * 0.6f, t); }
            }
            else if (active && now < swingEnd)
            {
                float t = 1f - (swingEnd - now) / Mathf.Max(0.01f, swingEnd - strikeAt);
                t = 1f - (1f - t) * (1f - t);
                if (krump) { arm = Mathf.Lerp(-krumpRaise, 25f, t); lean = Mathf.Lerp(-10f, 22f, t); }
                else { twist = Mathf.Lerp(spineTwist * side, -spineTwist * side, t); arm = Mathf.Lerp(-armSwing * 0.6f, -armSwing * 0.2f, t); }
            }
            else if (now < recoverEnd)
            {
                active = false;
                float t = Mathf.SmoothStep(0f, 1f, 1f - (recoverEnd - now) / Mathf.Max(0.01f, recoverEnd - swingEnd));
                if (krump) { arm = Mathf.Lerp(25f, 0f, t); lean = Mathf.Lerp(22f, 0f, t); }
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
