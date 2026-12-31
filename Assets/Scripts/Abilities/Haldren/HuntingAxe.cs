using Anathema.Combat;
using Anathema.Abilities.Vesper;
using Anathema.Upgrades;
using UnityEngine;

namespace Anathema.Abilities.Haldren
{
    // Haldren's secondary (right mouse). Which attack it is depends on the weapon (weapon talent):
    //   Twin axes  - Hunting Axe: hurl a spinning axe along the aim direction. The first enemy it hits takes
    //                     damage and starts Bleeding. Walls stop the axe. (Twin Axes upgrade: two charges, each recharging independently.)
    //   Greataxe  - Ridge Cleaver: a wide frontal sweep that hits everything in reach, knocks it back and causes Bleed.
    //   Claymore     - Winter's End: an overhead strike with a long wind-up; bonus damage to low-health
    //                     targets, and it partly ignores armour and shields.
    // The strike leaves the hands when the wind-up ends, so C cancels it before then.
    [DefaultExecutionOrder(50)] // after ProceduralWalk, which also writes the arms every LateUpdate
    public class HuntingAxe : Ability
    {
        [SerializeField] float damage = 12f;
        [SerializeField] float bleedDamagePerSecond = 3.5f;
        [SerializeField] float bleedDuration = 5f;
        [SerializeField] float projectileSpeed = 24f;
        [SerializeField] float range = 12f;
        [SerializeField] float projectileRadius = 0.4f;
        [SerializeField] float muzzleHeight = 1f;
        [SerializeField] float energyPerHit = 8f;
        [SerializeField] float windupDuration = 0.12f;
        [SerializeField] float throwDuration = 0.08f;
        [SerializeField] float recoverDuration = 0.25f;

        [Header("Ridge Cleaver (Greataxe)")]
        [SerializeField] float cleaveDamage = 20f;
        [SerializeField] float cleaveRange = 4.2f;
        [SerializeField] float cleaveArcDegrees = 200f;
        [SerializeField] float cleaveWindupDuration = 0.3f;
        [SerializeField] float cleaveSwingDuration = 0.14f;
        [SerializeField] float cleaveRecoverDuration = 0.35f;
        [SerializeField] float cleaveCooldown = 7f;
        [SerializeField] float cleaveKnockbackDistance = 3.5f;
        [SerializeField] float cleaveKnockbackDuration = 0.25f;
        [SerializeField] float cleaveBleedDamagePerSecond = 5f;
        [SerializeField] float cleaveBleedDuration = 4f;

        [Header("Winter's End (Claymore)")]
        [SerializeField] float descentDamage = 26f;
        [SerializeField] float descentRange = 3.2f;
        [SerializeField] float descentArcDegrees = 80f;
        [SerializeField] float descentWindupDuration = 0.55f;
        [SerializeField] float descentSwingDuration = 0.1f;
        [SerializeField] float descentRecoverDuration = 0.5f;
        [SerializeField] float descentCooldown = 6.5f;
        [SerializeField] float descentExecuteThreshold = 0.5f;     // bonus starts below this share of max health
        [SerializeField] float descentMaxBonus = 1f;               // +100% damage against a target on the brink
        [SerializeField] float descentArmorPierce = 0.4f;
        [SerializeField] float descentShieldBreak = 1.5f;

        [Header("Pose")]
        [SerializeField] float armRaise = 85f;
        [SerializeField] float armFollowThrough = 40f;

        static readonly string[] ArmBones = { "UpperArm_R" };
        static readonly string[] FullBones = { "Spine", "UpperArm_L", "UpperArm_R" };

        // The dual-axe toss only drives the right arm (so it can overlap a chop); the heavy weapons drive the spine and both arms.
        LimbPose armPose;
        LimbPose fullPose;
        LimbPose pose;
        Energy energy;
        static Material steel, ember, hide;
        bool active;
        bool posed;
        bool throwPending;
        HaldrenWeapon weapon;      // the weapon this use started with
        float curWindup, curSwing, curRecover, curRaise, curFollow, curTwist;
        bool bothArms;
        float startTime;
        float lastArm;
        float lastTwist;
        float recoverFromTwist;
        float recoverFromArm;
        float recoverEndTime;

        public override string DisplayName
        {
            get
            {
                switch (HaldrenWeapons.Of(gameObject))
                {
                    case HaldrenWeapon.Greataxe: return "Ridge Cleaver";
                    case HaldrenWeapon.Claymore: return "Winter's End";
                    default: return "Hunting Axe";
                }
            }
        }

        public override int ChargeCapacity => TwoCharges ? 2 : 1;
        public override int ChargesReady => TwoCharges ? ReadyCharges : 0;

        // Twin Axes: the toss holds two charges that each recharge on their own.
        readonly float[] chargeReady = new float[2];
        protected override float[] ChargeTimers => chargeReady;
        int usedCharge = -1;

        bool TwoCharges => HaldrenWeapons.Of(gameObject) == HaldrenWeapon.TwinAxes && UpgradeState.Has(gameObject, HaldrenUpgrade.TwinAxes);

        int ReadyCharges
        {
            get
            {
                int n = 0;
                foreach (float t in chargeReady) if (Time.time >= t) n++;
                return n;
            }
        }

        protected override bool HasSpareCharge => TwoCharges && ReadyCharges > 0;

        public override float CooldownRemaining =>
            TwoCharges ? (ReadyCharges > 0 ? 0f : Mathf.Max(0f, Mathf.Min(chargeReady[0], chargeReady[1]) - Time.time)) : base.CooldownRemaining;

        public override float CooldownNormalized
        {
            get
            {
                if (!TwoCharges) return base.CooldownNormalized;
                float full = cooldown * CooldownFactor;
                return full > 0f ? Mathf.Clamp01(CooldownRemaining / full) : 0f;
            }
        }
        // One axe is ready and the other is still on its way back: report how far off it is.
        public override float ChargeRechargeNormalized
        {
            get
            {
                if (!TwoCharges || ReadyCharges != 1) return 0f;
                float full = cooldown * CooldownFactor;
                if (full <= 0f) return 0f;
                float pending = Time.time >= chargeReady[0] ? chargeReady[1] : chargeReady[0];
                return Mathf.Clamp01((pending - Time.time) / full);
            }
        }

        public override string KeyLabel => "RMB";

        // Applied only when added in the editor.
        void Reset()
        {
            cooldown = 6f;
        }

        protected override void Awake()
        {
            base.Awake();
            energy = GetComponent<Energy>();
            armPose = new LimbPose(transform.Find("Model"), ArmBones);
            fullPose = new LimbPose(transform.Find("Model"), FullBones);
            pose = armPose;
        }

        // True while this ability still holds its pose (wind-up, strike and recovery), and whether that pose uses the
        // spine and both arms (the heavy weapons). TwinFangs will not start while a full-body pose is held.
        public bool PoseBusy => active || Time.time < recoverEndTime;
        public bool UsesFullBody => bothArms;

        // The weapon's cooldown relative to the authored one (`cooldown`, from the prefab/JSON, is the dual-axe toss).
        float WeaponCooldownScale()
        {
            if (cooldown <= 0f) return 1f;
            UpgradeState upgrades = Upgrades;
            switch (HaldrenWeapons.Of(gameObject))
            {
                case HaldrenWeapon.Greataxe: return cleaveCooldown / cooldown;
                case HaldrenWeapon.Claymore:
                    return descentCooldown / cooldown * (upgrades != null && upgrades.Has(HaldrenUpgrade.HeadsmansMark) ? HaldrenUpgrade.HeadsmanCooldownScale : 1f);
                default:
                    return upgrades != null && upgrades.Has(HaldrenUpgrade.ChainFrenzy) ? HaldrenUpgrade.FrenzyTossCooldownScale : 1f;
            }
        }

        UpgradeState upgradeState;
        UpgradeState Upgrades => upgradeState != null ? upgradeState : (upgradeState = GetComponent<UpgradeState>());
        TwinFangs chop;

        protected override void Update()
        {
            CooldownScale = WeaponCooldownScale();
            base.Update();
        }

        // The end of the wind-up.
        void Strike()
        {
            throwPending = false;
            switch (weapon)
            {
                case HaldrenWeapon.Greataxe: Cleave(); break;
                case HaldrenWeapon.Claymore: Descent(); break;
                default: Throw(); break;
            }
        }

        void LateUpdate()
        {
            ApplyPose();
        }

        protected override bool IsTriggered()
        {
            // The heavy weapons drive the spine and both arms, so they may not overlap a chop (and vice versa).
            if (chop == null) chop = GetComponent<TwinFangs>();
            if (chop != null && chop.PoseBusy && HaldrenWeapons.Of(gameObject) != HaldrenWeapon.TwinAxes) return false;
            return Input.GetMouseButtonDown(1);
        }

        protected override void Activate()
        {
            ResolveWeapon();
            active = true;
            throwPending = true;
            startTime = BeginWindup(curWindup, Strike) - curWindup;

            usedCharge = -1;
            if (TwoCharges)
            {
                // Spend a ready charge (else the one closest to ready); only that charge starts recharging.
                usedCharge = Time.time >= chargeReady[0] ? 0 : Time.time >= chargeReady[1] ? 1 : (chargeReady[0] <= chargeReady[1] ? 0 : 1);
                chargeReady[usedCharge] = Time.time + cooldown * CooldownFactor;
            }
        }

        void ResolveWeapon()
        {
            weapon = HaldrenWeapons.Of(gameObject);
            if (posed) pose.Reset();
            pose = weapon == HaldrenWeapon.TwinAxes ? armPose : fullPose;
            switch (weapon)
            {
                case HaldrenWeapon.Greataxe:
                    curWindup = cleaveWindupDuration; curSwing = cleaveSwingDuration; curRecover = cleaveRecoverDuration;
                    curRaise = 80f; curFollow = 30f; curTwist = 50f; bothArms = true;
                    break;
                case HaldrenWeapon.Claymore:
                    curWindup = descentWindupDuration; curSwing = descentSwingDuration; curRecover = descentRecoverDuration;
                    curRaise = 125f; curFollow = 45f; curTwist = 0f; bothArms = true;
                    if (UpgradeState.Has(gameObject, HaldrenUpgrade.SwiftExecution)) curWindup *= HaldrenUpgrade.SwiftExecutionWindupScale;
                    break;
                default:
                    curWindup = windupDuration; curSwing = throwDuration; curRecover = recoverDuration;
                    curRaise = armRaise; curFollow = armFollowThrough; curTwist = 0f; bothArms = false;
                    break;
            }
        }

        protected override void Cancel()
        {
            if (!active) return;

            if (throwPending)
            {
                // The wind-up refunded the cooldown; the charge it used comes back too.
                if (usedCharge >= 0) chargeReady[usedCharge] = 0f;
            }
            usedCharge = -1;
            active = false;
            throwPending = false;
            recoverFromArm = lastArm;
            recoverFromTwist = lastTwist;
            recoverEndTime = Time.time + curRecover;
        }

        void Throw()
        {
            Vector3 dir = Aim.AimDirection;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) dir = transform.forward;
            dir.Normalize();

            LaunchAxe(dir);
        }

        void LaunchAxe(Vector3 dir)
        {
            Vector3 origin = transform.position + Vector3.up * muzzleHeight + dir * 0.7f;

            var go = new GameObject("Thrown Axe");
            go.transform.position = origin;
            BuildAxeVisual(go.transform);
            Sfx.PlayAt(Sfx.HuntingAxe, transform.position, 0.3f, 0.95f, 1.08f);

            go.AddComponent<Projectile>().Init(gameObject, Health.Team, damage, projectileSpeed, range, projectileRadius, dir, OnHit)
                .WithRiders(Hit.Direct(0f).WithBleed(bleedDamagePerSecond, bleedDuration));
        }

        // Ridge Cleaver: a wide frontal sweep. Everything in reach is hurt, thrown back and left bleeding.
        void Cleave()
        {
            Vector3 origin = transform.position;
            Vector3 aim = Aim.AimDirection;
            bool earthshaker = UpgradeState.Has(gameObject, HaldrenUpgrade.Earthshaker);
            bool rending = UpgradeState.Has(gameObject, HaldrenUpgrade.RendingGouges);
            float reach = cleaveRange * (earthshaker ? HaldrenUpgrade.EarthshakerRangeScale : 1f);
            float knock = cleaveKnockbackDistance * (earthshaker ? HaldrenUpgrade.EarthshakerKnockbackScale : 1f);
            SlashEffect.Spawn(origin, aim, reach, cleaveArcDegrees, curSwing * 3f, new Color(1f, 0.4f, 0.11f, 0.9f));
            MeleeSound.ChainSwing(0.55f, 0.8f, 0.9f, 1.4f, at: transform.position);
            if (!IsReplica) Anathema.Arena.CasketField.Cone(gameObject, origin, aim, reach, cleaveArcDegrees);

            // Butcher's Stride: a cleave that lands on anyone speeds him up, once however many it catches.
            bool stride = UpgradeState.Has(gameObject, HaldrenUpgrade.ButchersStride);

            foreach (Health target in HaldrenWeapons.EnemiesInCone(gameObject, Health, origin, aim, reach, cleaveArcDegrees))
            {
                float dealt = cleaveDamage * HaldrenUpgradeEffects.DamageScale(gameObject, target);
                Vector3 push = target.transform.position - origin;
                push.y = 0f;
                if (push.sqrMagnitude < 0.0001f) push = aim;
                Hit cleave = Hit.Direct(dealt)
                    .WithKnockback(push, knock, cleaveKnockbackDuration)
                    .WithBleed(rending ? cleaveBleedDamagePerSecond * HaldrenUpgrade.RendingBleedScale : cleaveBleedDamagePerSecond,
                               rending ? cleaveBleedDuration + HaldrenUpgrade.RendingExtraSeconds : cleaveBleedDuration);
                System.Action<bool> onResult = HaldrenUpgradeEffects.OnMeleeResult(gameObject, energy, energyPerHit, dealt, target, aim, 1f, true);
                target.Strike(cleave, gameObject, landed =>
                {
                    onResult(landed);
                    if (!landed || !stride) return;
                    stride = false;
                    Hasted.Apply(gameObject, HaldrenUpgrade.ButchersStrideSeconds);
                });
            }
        }

        // Winter's End: one overhead blow. The lower the target's health, the harder it lands.
        void Descent()
        {
            Vector3 origin = transform.position;
            Vector3 aim = Aim.AimDirection;
            float pierce = HaldrenUpgradeEffects.Pierce(gameObject, descentArmorPierce);
            float shieldBreak = HaldrenUpgradeEffects.ShieldBreak(gameObject, descentShieldBreak);
            SlashEffect.Spawn(origin, aim, descentRange, descentArcDegrees, curSwing * 4f, new Color(1f, 0.8f, 0.25f, 0.95f));
            MeleeSound.ChainSwing(0.6f, 0.72f, 0.82f, 1.6f, at: transform.position);

            foreach (Health target in HaldrenWeapons.EnemiesInCone(gameObject, Health, origin, aim, descentRange, descentArcDegrees))
            {
                float threshold = Mathf.Min(1f, descentExecuteThreshold * (UpgradeState.Has(gameObject, HaldrenUpgrade.HeadsmansMark) ? HaldrenUpgrade.HeadsmanThresholdScale : 1f));
                float wounded = Mathf.Clamp01((threshold - target.Normalized) / threshold);
                float dealt = descentDamage * (1f + wounded * descentMaxBonus) * HaldrenUpgradeEffects.DamageScale(gameObject, target);
                target.Strike(Hit.Direct(dealt).WithPierce(pierce).WithShieldBreak(shieldBreak), gameObject,
                    HaldrenUpgradeEffects.OnMeleeResult(gameObject, energy, energyPerHit, dealt, target, aim, 1f, true));
            }
        }

        void OnHit(Health target)
        {
            if (energy != null) energy.Gain(energyPerHit);
            HaldrenUpgradeEffects.RegisterHit(gameObject, damage);
            // Hunting Frenzy: every axe that lands feeds Hunting Fury a second time.
            if (UpgradeState.Has(gameObject, HaldrenUpgrade.ChainFrenzy)) HaldrenUpgradeEffects.GainHuntingFury(gameObject);
            BloodImpact.Play(target.transform.position + Vector3.up, target.transform.position - transform.position, 1f, true);
            // The bleed rides on the axe's hit (see LaunchAxe), so it only takes hold if the axe lands.
        }

        // Keep the flight axis on the projectile. The ember edge leaves a curved streak
        // as the head tumbles, picking up the colours of the equipped axes.
        void BuildAxeVisual(Transform root)
        {
            if (steel == null) steel = VisualUtil.UnlitMaterial(new Color(0.36f, 0.46f, 0.58f));
            if (hide == null) hide = VisualUtil.UnlitMaterial(new Color(0.32f, 0.11f, 0.06f));
            if (ember == null) ember = VisualUtil.UnlitMaterial(new Color(1f, 0.52f, 0.14f));

            var spinner = new GameObject("Spinner").transform;
            spinner.SetParent(root, false);
            spinner.gameObject.AddComponent<AxeSpin>();

            AddPart(spinner, new Vector3(0.08f, 0.7f, 0.08f), Vector3.zero, hide);
            AddPart(spinner, new Vector3(0.11f, 0.09f, 0.11f), new Vector3(0f, -0.32f, 0f), ember);
            AddPart(spinner, new Vector3(0.12f, 0.17f, 0.35f), new Vector3(0f, 0.3f, 0.08f), steel);
            AddPart(spinner, new Vector3(0.09f, 0.34f, 0.15f), new Vector3(0f, 0.25f, 0.29f), steel);
            var edge = AddPart(spinner, new Vector3(0.06f, 0.39f, 0.055f), new Vector3(0f, 0.25f, 0.39f), ember);
            var streak = new GameObject("Ember Trail");
            streak.transform.SetParent(edge.transform, false);
            var trail = streak.AddComponent<TrailRenderer>();
            trail.sharedMaterial = ember;
            trail.time = 0.07f;
            trail.startWidth = 0.1f;
            trail.endWidth = 0f;
            trail.endColor = Color.clear;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        static GameObject AddPart(Transform parent, Vector3 scale, Vector3 localPosition, Material material)
        {
            GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(part.GetComponent<Collider>());
            part.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            part.GetComponent<Renderer>().sharedMaterial = material;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = localPosition;
            part.transform.localScale = scale;
            return part;
        }

        // Wind-up: arm(s) hauled back and up. Strike: whips forward. Recovery: eases back to rest.
        // The dual-axe toss only moves the right arm; the heavy weapons use both arms and a spine twist.
        void ApplyPose()
        {
            float now = Time.time;
            float windupEnd = startTime + curWindup;
            float throwEnd = windupEnd + curSwing;
            float arm;
            float twist;

            if (active && now < windupEnd)
            {
                float t = Mathf.SmoothStep(0f, 1f, (now - startTime) / curWindup);
                arm = Mathf.Lerp(0f, -curRaise, t);
                twist = Mathf.Lerp(0f, -curTwist, t);
            }
            else if (active && now < throwEnd)
            {
                float t = (now - windupEnd) / curSwing;
                arm = Mathf.Lerp(-curRaise, curFollow, t);
                twist = Mathf.Lerp(-curTwist, curTwist, t);
            }
            else if (active)
            {
                // Strike finished: ease back from the follow-through.
                active = false;
                recoverFromArm = curFollow;
                recoverFromTwist = curTwist;
                recoverEndTime = now + curRecover;
                arm = curFollow;
                twist = curTwist;
            }
            else if (now < recoverEndTime)
            {
                float t = Mathf.SmoothStep(0f, 1f, 1f - (recoverEndTime - now) / curRecover);
                arm = Mathf.Lerp(recoverFromArm, 0f, t);
                twist = Mathf.Lerp(recoverFromTwist, 0f, t);
            }
            else
            {
                if (posed)
                {
                    pose.Reset();
                    posed = false;
                }
                lastArm = 0f;
                lastTwist = 0f;
                return;
            }

            lastArm = arm;
            lastTwist = twist;
            posed = true;

            pose.Reset();
            if (curTwist != 0f) pose.Rotate("Spine", Vector3.up, twist);
            // Two-handed weapons swing as one piece (TwoHandedGrip drives both arms).
            if (TwoHandedGrip.Swing(gameObject, pose, arm)) return;
            pose.Rotate("UpperArm_R", transform.right, arm);
            if (bothArms) pose.Rotate("UpperArm_L", transform.right, arm);
        }
    }
}
