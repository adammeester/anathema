using System.Collections.Generic;
using Anathema.Abilities.Vael;
using Anathema.Combat;
using Anathema.Upgrades;
using Anathema.Player;
using UnityEngine;

namespace Anathema.Abilities.Vesper
{
    public enum VesperPose { None, HammerSweep, TollOfDusk, CannonOvercharge }

    // Each weapon has a complete model with its own authored grip. The active talent mask
    // selects one visual on every peer. Ability timers drive the pose and damage separately.
    [DefaultExecutionOrder(200)] // after every ability has posed the skeleton this frame
    public class VesperArmament : MonoBehaviour, IPrimaryAttackOverride
    {
        // ---- Greathammer: LMB sweep ---------------------------------------------------------------------------------
        float SweepDamage = 16f;
        float SweepRange = 3.0f;
        float SweepArc = 130f;
        float SweepWindup = 0.42f, SweepStrike = 0.16f, SweepRecover = 0.26f;
        float SweepCooldown = 1.05f;
        float SweepEnergy = 8f;

        // ---- Greathammer: Q slam ------------------------------------------------------------------------------------
        float SlamDamage = 14f;
        float SlamRadius = 2.7f;
        float SlamReach = 2.3f;
        float SlamWindup = 0.6f, SlamStrike = 0.14f, SlamRecover = 0.4f;
        float SlamCooldown = 6f;
        float SlamStun = 0.6f;
        float SlamEnergy = 10f;

        // ---- Starfall Orb: LMB shell, Q bash ----------------------------------------------------------------------------
        float ShellWindup = 0.12f;
        float ShellCooldown = 1.5f;
        float ShellEnergy = 8f;
        float OverchargeWindup = 0.8f;
        float OverchargeCooldown = 7f;
        float OverchargeDamage = 2.5f;   // times a normal shell
        float OverchargeRadius = 2f;     // times a normal blast
        float OverchargePanic = 2.5f;    // seconds

        static readonly Color SlashColor = new Color(0.45f, 1f, 0.89f, 0.85f);
        static readonly Color FireSlashColor = new Color(1f, 0.5f, 0.15f, 0.9f);

        // Move the wrists as a rigid pair. The baked hand rotations and the distance
        // between the hands are different for each weapon, so capture them per model.
        sealed class Grip
        {
            readonly LimbPose rest;
            readonly ArmIk left, right;
            readonly Transform shoulderL, shoulderR;

            public Grip(Transform visual)
            {
                rest = new LimbPose(visual, "UpperArm_L", "Forearm_L", "Hand_L", "UpperArm_R", "Forearm_R", "Hand_R");
                shoulderL = rest.Get("UpperArm_L");
                shoulderR = rest.Get("UpperArm_R");
                if (!shoulderL || !shoulderR || !rest.Has("Forearm_L") || !rest.Has("Forearm_R")
                    || !rest.Has("Hand_L") || !rest.Has("Hand_R")) return;
                left = new ArmIk(shoulderL, rest.Get("Forearm_L"), rest.Get("Hand_L"));
                right = new ArmIk(shoulderR, rest.Get("Forearm_R"), rest.Get("Hand_R"));
            }

            public void Apply(Transform root, float yaw, float pitch, float thrust, float kick, bool hammer)
            {
                if (left == null) return;
                rest.Reset();
                float amount = Mathf.Clamp01(Mathf.Abs(yaw) / 60f + Mathf.Abs(pitch) / 24f + Mathf.Abs(thrust) * 4f + kick);
                if (amount < 0.001f) return;

                Vector3 pivot = (shoulderL.position + shoulderR.position) * 0.5f;
                Vector3 a = right.Hand.position;
                Vector3 b = left.Hand.position;
                Vector3 centre = (a + b) * 0.5f;
                Vector3 up = root.up;
                Vector3 forward = Quaternion.AngleAxis(yaw, up) * root.forward;
                Vector3 side = Vector3.Cross(up, forward);
                // Turn the diagonal hammer out into the plane of the cut. The staff
                // stays across the body and recoils a little when the star leaves it.
                Vector3 axis = Quaternion.AngleAxis(pitch - kick * 5f, side) * (hammer ? forward : (b - a).normalized);
                Quaternion turn = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(b - a, axis), amount);
                Vector3 goal = pivot + forward * (0.37f + thrust * 0.4f - kick * 0.04f) - up * (0.24f + pitch * 0.003f);
                Vector3 midpoint = Vector3.Lerp(centre, goal, amount);
                Vector3 half = turn * ((b - a) * 0.5f);
                // Keep the pair within reach even at the ends of a wide swing.
                for (int i = 0; i < 3; i++)
                {
                    Vector3 r = midpoint - half - shoulderR.position;
                    midpoint += Vector3.ClampMagnitude(r, right.Reach * 0.998f) - r;
                    Vector3 l = midpoint + half - shoulderL.position;
                    midpoint += Vector3.ClampMagnitude(l, left.Reach * 0.998f) - l;
                }
                Quaternion wristR = turn * right.Hand.rotation;
                Quaternion wristL = turn * left.Hand.rotation;
                right.Solve(midpoint - half, side * 0.5f - up, amount);
                left.Solve(midpoint + half, -side * 0.5f - up, amount);
                right.Hand.rotation = wristR;
                left.Hand.rotation = wristL;
            }
        }

        Health health;
        Energy energy;
        MouseAim aim;
        Counter counter;
        DuskLance lance;
        Nightfall nova;
        TwilightSeal seal;
        LimbPose bracer;
        bool bracerRaised;

        Transform swordModel, hammerModel, staffModel, cannonMuzzle;
        Grip hammer, staff;
        VesperWeapon shownWeapon = (VesperWeapon)(-1);

        // Pose state.
        VesperPose pose;
        float poseStart, poseWindup, poseStrike, poseRecover;
        float dirSign = 1f;
        float yaw, pitch, thrust;     // the hold's current offsets (decay to zero when no pose runs)
        float kick;                   // cannon recoil, 1 = just fired

        readonly HashSet<Health> struck = new HashSet<Health>();

        VesperWeapon Weapon => VesperUpgrade.WeaponOf(gameObject);
        bool Replica => health != null && health.IsReplica;

        void Awake()
        {
            Anathema.Player.CharacterStats.ApplyTo(gameObject, this);
            health = GetComponent<Health>();
            energy = GetComponent<Energy>();
            aim = GetComponent<MouseAim>();
            counter = GetComponent<Counter>();
            lance = GetComponent<DuskLance>();
            nova = GetComponent<Nightfall>();
            seal = GetComponent<TwilightSeal>();

            Transform model = transform.Find("Model");
            if (model == null) { enabled = false; return; }

            swordModel = model.Find("VesperClassic");
            hammerModel = model.Find("VesperClassicGreathammer");
            staffModel = model.Find("VesperClassicBattlestaff");
            if (swordModel) bracer = new LimbPose(swordModel, "UpperArm_L", "Forearm_L");
            if (hammerModel) hammer = new Grip(hammerModel);
            if (staffModel)
            {
                staff = new Grip(staffModel);
                cannonMuzzle = ArenaRig.Find(staffModel, "StaffCast");
            }
            UpdateVisibility();
        }

        // ================================================================================================================
        // IPrimaryAttackOverride: the left mouse button
        // ================================================================================================================

        public bool Active => Weapon != VesperWeapon.Vigil;
        public string AttackName => Weapon == VesperWeapon.Greathammer ? "Bell Strike" : "Starfall Orb";
        public float AttackWindup => Weapon == VesperWeapon.Greathammer ? CurrentSweepWindup : ShellWindup;
        public float AttackCooldown => Weapon == VesperWeapon.Greathammer ? SweepCooldown : ShellCooldown;

        // Fading Light: the bracer fires faster for a moment after a Veilstep (which calls BeginClosingFire).
        float closingFireUntil;
        public float AttackSpeed => Time.time < closingFireUntil && Weapon == VesperWeapon.Vigil ? 1f + VesperUpgrade.ClosingFireAttackSpeed : 1f;
        public void BeginClosingFire() => closingFireUntil = Time.time + VesperUpgrade.ClosingFireSeconds;

        // Momentum: after a slam that lands, the next hammer sweep winds up faster.
        float momentumUntil;
        float CurrentSweepWindup => Time.time < momentumUntil ? SweepWindup * VesperUpgrade.MomentumWindupScale : SweepWindup;

        public void AttackBegin(float attackSpeed)
        {
            if (Weapon != VesperWeapon.Greathammer) return;
            dirSign = -dirSign; // successive swings alternate direction
            BeginPose(VesperPose.HammerSweep, CurrentSweepWindup / attackSpeed, SweepStrike / attackSpeed, SweepRecover / attackSpeed);
        }

        public void AttackStrike()
        {
            momentumUntil = 0f; // spent by the sweep that strikes, not by one that is interrupted
            if (Weapon == VesperWeapon.Greathammer) HammerSweep();
            else FireShell(basic: true);
        }

        public void AttackCancel() => CancelPose();

        // ================================================================================================================
        // Q (VigilArc asks for these while a weapon is held)
        // ================================================================================================================

        public float QWindup => Weapon == VesperWeapon.Greathammer ? SlamWindup : CurrentOverchargeWindup;
        float CurrentOverchargeWindup => UpgradeState.Has(gameObject, VesperUpgrade.RapidOvercharge) ? VesperUpgrade.RapidOverchargeWindup : OverchargeWindup;
        public float QCooldown => Weapon == VesperWeapon.Greathammer ? SlamCooldown : OverchargeCooldown;

        public void QBegin()
        {
            if (Weapon == VesperWeapon.Greathammer) BeginPose(VesperPose.TollOfDusk, SlamWindup, SlamStrike, SlamRecover);
            else
            {
                dirSign = -dirSign;
                BeginPose(VesperPose.CannonOvercharge, CurrentOverchargeWindup, 0.1f, 0.45f);
            }
        }

        public void QStrike(float damageScale)
        {
            if (Weapon == VesperWeapon.Greathammer) TollOfDusk(damageScale);
            else Overcharge(damageScale);
        }

        public void CancelPose() => pose = VesperPose.None;

        // ================================================================================================================
        // Damage
        // ================================================================================================================

        static bool Ember(GameObject g) => VesperUpgrade.HasEmber(g);

        // The left mouse button's swing: everything enemy in front of the Vesper within `range` and the arc.
        int ArcHits(float range, float arc, float damage, float knockback, float knockbackTime, float energyGain)
        {
            int hits = 0;
            struck.Clear();
            Vector3 origin = transform.position;
            foreach (Collider c in Physics.OverlapSphere(origin + Vector3.up, range, ~0, QueryTriggerInteraction.Ignore))
            {
                Health target = c.GetComponentInParent<Health>();
                if (target == null || target.Team == health.Team || target.IsDead || !struck.Add(target)) continue;

                Vector3 to = c.ClosestPoint(origin) - origin;
                to.y = 0f;
                if (to.sqrMagnitude > 0.0001f && Vector3.Angle(aim.AimDirection, to) > arc * 0.5f) continue;

                Hit hit = VesperUpgrade.Ignited(gameObject, Hit.Direct(damage).AsBasic());
                if (knockback > 0f) hit = hit.WithKnockback(to.sqrMagnitude > 0.0001f ? to : aim.AimDirection, knockback, knockbackTime);
                hits++; // counted when sent, for the impact sound
                target.Strike(hit, gameObject, landed =>
                {
                    if (landed && energy != null) energy.Gain(energyGain);
                });
            }
            return hits;
        }

        // A burning patch on the ground (Oath of Embers), shown everywhere, damaging only on the owner's machine.
        void GroundFire(Vector3 centre, float radius)
        {
            FirePool.Spawn(gameObject, health.Team, new Vector3(centre.x, transform.position.y, centre.z), radius,
                VesperUpgrade.GroundFireSeconds, VesperUpgrade.GroundFirePerSecond, !Replica);
        }

        void HammerSweep()
        {
            bool fire = Ember(gameObject);
            int hits = Replica ? 0 : ArcHits(SweepRange, SweepArc, SweepDamage, 0f, 0f, SweepEnergy);
            SlashEffect.Spawn(transform.position, aim.AimDirection, SweepRange, SweepArc, SweepStrike * 2f + 0.1f, fire ? FireSlashColor : SlashColor);
            VesperSound.Swing(false, hits > 0 || Replica, at: transform.position);
            if (hits > 0) Sfx.PlayAt(Sfx.HammerSmash, transform.position, Mathf.Min(0.4f + 0.05f * hits, 0.55f), 0.95f, 1.08f, 1.2f);
        }

        void TollOfDusk(float damageScale)
        {
            bool fire = Ember(gameObject);
            Vector3 centre = transform.position + aim.AimDirection * SlamReach;
            SlamHits(centre, damageScale, true);
            // On the Crucible the hammer smashes the floor plates it lands on.
            if (!Replica) Anathema.Arena.DestructibleFloor.Slam(gameObject, centre, centre, SlamRadius);

            BlastFx.Spawn(centre, SlamRadius, fire, true);
            Sfx.PlayAt(Sfx.HammerSmash, transform.position, 0.55f, 0.82f, 0.92f);
            Sfx.PlayAt(Sfx.SlamExplosion, transform.position, 0.5f, 0.95f, 1.05f);
            if (fire) GroundFire(centre, VesperUpgrade.GroundFireRadius * 1.3f);
            if (UpgradeState.Has(gameObject, VesperUpgrade.Aftershock)) StartCoroutine(Aftershock(centre, damageScale, fire));
        }

        // Aftershock: the ground he struck erupts again, weaker and without the stun.
        System.Collections.IEnumerator Aftershock(Vector3 centre, float damageScale, bool fire)
        {
            yield return new WaitForSeconds(VesperUpgrade.AftershockDelay);
            SlamHits(centre, damageScale * VesperUpgrade.AftershockDamageScale, false);
            BlastFx.Spawn(centre, SlamRadius, fire, true);
            Sfx.PlayAt(Sfx.SlamExplosion, centre, 0.35f, 0.8f, 0.9f);
        }

        // Everyone inside the slam's ring. `first`: the hammer itself, which stuns, builds energy and feeds Momentum.
        void SlamHits(Vector3 centre, float damageScale, bool first)
        {
            if (!Replica)
            {
                struck.Clear();
                foreach (Collider c in Physics.OverlapSphere(centre + Vector3.up, SlamRadius + 1f, ~0, QueryTriggerInteraction.Ignore))
                {
                    Health target = c.GetComponentInParent<Health>();
                    if (target == null || target.Team == health.Team || target.IsDead || struck.Contains(target)) continue;

                    Vector3 to = c.ClosestPoint(centre) - centre;
                    to.y = 0f;
                    if (to.magnitude > SlamRadius) continue;

                    struck.Add(target);
                    Hit slam = VesperUpgrade.Ignited(gameObject, first
                        ? Hit.Direct(SlamDamage * damageScale).AsAoe().WithStun(SlamStun)
                        : Hit.Direct(SlamDamage * damageScale).AsAoe());
                    target.Strike(slam, gameObject, landed =>
                    {
                        if (!landed || !first) return;
                        if (energy != null) energy.Gain(SlamEnergy);
                        if (UpgradeState.Has(gameObject, VesperUpgrade.Momentum)) momentumUntil = Time.time + VesperUpgrade.MomentumWindow;
                    });
                }
            }
        }


        // The Falling Star (Q): one huge shell that panics everything it catches.
        void Overcharge(float boost)
        {
            FireShell(OverchargeDamage * boost, OverchargeRadius, OverchargePanic,
                UpgradeState.Has(gameObject, VesperUpgrade.Shockburst) ? VesperUpgrade.ShockburstKnockback : 0f);
            kick = 2f;
        }

        void FireShell(float damageScale = 1f, float radiusScale = 1f, float panicSeconds = 0f, float knockback = 0f, bool basic = false)
        {
            Vector3 dir = aim.AimDirection;
            Vector3 origin = cannonMuzzle != null && Weapon == VesperWeapon.Battlestaff
                ? cannonMuzzle.position
                : transform.position + Vector3.up * 1.3f + dir * 1.1f;

            // The muzzle is offset from the body's centre line: aim from it at the cursor (flat), unless the cursor is too close.
            Vector3 toAim = aim.AimPoint - origin;
            toAim.y = 0f;
            if (toAim.sqrMagnitude > 0.25f) dir = toAim.normalized;
            dir.y = 0f;
            origin.y = Mathf.Max(origin.y, transform.position.y + 0.9f);

            PsychicShell.Fire(gameObject, health.Team, origin, dir, !Replica, Ember(gameObject), hits =>
            {
                if (energy != null && hits > 0) energy.Gain(ShellEnergy * hits);
            }, damageScale, radiusScale, panicSeconds, knockback, basic);
            kick = 1f;
            // The Falling Star is a bigger shell: deeper and louder. Heard from where it's fired, so it fades across the arena.
            bool big = radiusScale > 1f;
            Sfx.PlayAt(Sfx.BattlestaffShot, origin, big ? 0.42f : 0.3f, big ? 0.78f : 0.96f, big ? 0.86f : 1.06f, big ? 2.5f : 1.0f);
        }

        // ================================================================================================================
        // Pose
        // ================================================================================================================

        void BeginPose(VesperPose kind, float windup, float strike, float recover)
        {
            pose = kind;
            poseStart = Time.time;
            poseWindup = windup;
            poseStrike = strike;
            poseRecover = recover;
        }

        // The hold's yaw (swing about the vertical), pitch (about the shoulder axis; negative lifts the weapon up and
        // back) and thrust (forward push), by pose and phase. With no pose they ease back to zero.
        void TickPose()
        {
            float dt = Time.deltaTime;
            float targetYaw = 0f, targetPitch = 0f, targetThrust = 0f;
            bool running = pose != VesperPose.None;

            if (running)
            {
                float t = Time.time - poseStart;
                float wind = Mathf.Max(0.01f, poseWindup);
                float strike = Mathf.Max(0.01f, poseStrike);
                float recover = Mathf.Max(0.01f, poseRecover);

                // Phase values: a = wind-up progress, b = strike progress, c = recovery progress.
                float a = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / wind));
                float b = Mathf.Clamp01((t - wind) / strike);
                b = 1f - (1f - b) * (1f - b);
                float c = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - wind - strike) / recover));
                bool striking = t >= wind;
                bool recovering = t >= wind + strike;

                switch (pose)
                {
                    case VesperPose.HammerSweep:
                    {
                        float back = -(SweepArc * 0.5f + 20f) * dirSign, through = (SweepArc * 0.5f + 25f) * dirSign;
                        if (!striking) { targetYaw = Mathf.Lerp(0f, back, a); targetPitch = Mathf.Lerp(0f, -18f, a); }
                        else if (!recovering) { targetYaw = Mathf.Lerp(back, through, b); targetPitch = Mathf.Lerp(-18f, 6f, b); }
                        else { targetYaw = Mathf.Lerp(through, 0f, c); targetPitch = Mathf.Lerp(6f, 0f, c); }
                        break;
                    }
                    case VesperPose.TollOfDusk:
                    {
                        if (!striking) { targetPitch = Mathf.Lerp(0f, -80f, a); targetThrust = Mathf.Lerp(0f, -0.1f, a); }
                        else if (!recovering) { targetPitch = Mathf.Lerp(-80f, 28f, b); targetThrust = Mathf.Lerp(-0.1f, 0.2f, b); }
                        else { targetPitch = Mathf.Lerp(28f, 0f, c); targetThrust = Mathf.Lerp(0.2f, 0f, c); }
                        break;
                    }
                    case VesperPose.CannonOvercharge:
                    {
                        // The barrel rises as the round charges, then the cannon slams back from the recoil.
                        if (!striking) { targetPitch = Mathf.Lerp(0f, -24f, a); targetThrust = Mathf.Lerp(0f, -0.08f, a); }
                        else if (!recovering) { targetPitch = Mathf.Lerp(-24f, -6f, b); targetThrust = Mathf.Lerp(-0.08f, -0.3f, b); }
                        else { targetPitch = Mathf.Lerp(-6f, 0f, c); targetThrust = Mathf.Lerp(-0.3f, 0f, c); }
                        break;
                    }
                }

                if (t >= wind + strike + recover) pose = VesperPose.None;
                yaw = targetYaw;
                pitch = targetPitch;
                thrust = targetThrust;
            }
            else
            {
                float k = 1f - Mathf.Exp(-14f * dt);
                yaw = Mathf.Lerp(yaw, 0f, k);
                pitch = Mathf.Lerp(pitch, 0f, k);
                thrust = Mathf.Lerp(thrust, 0f, k);
            }

            kick = Mathf.MoveTowards(kick, 0f, dt * 7f);
        }

        // ================================================================================================================
        // Visibility
        // ================================================================================================================

        void UpdateVisibility()
        {
            VesperWeapon current = Weapon;
            if (current == shownWeapon || !swordModel) return;
            shownWeapon = current;
            bool useHammer = current == VesperWeapon.Greathammer && hammerModel;
            bool useStaff = current == VesperWeapon.Battlestaff && staffModel;
            swordModel.gameObject.SetActive(!useHammer && !useStaff);
            if (hammerModel) hammerModel.gameObject.SetActive(useHammer);
            if (staffModel) staffModel.gameObject.SetActive(useStaff);
        }

        void LateUpdate()
        {
            UpdateVisibility();
            TickPose();
            if (counter != null && counter.IsGuarding) return;
            // Use the actual wind-up progress, including the replica's catch-up.
            // There is no transition timer that could outlive an interrupt.
            float casting = Mathf.Max(lance ? lance.CastPose : 0f, seal ? seal.CastPose : 0f);
            float rising = nova ? nova.CastPose : 0f;
            float lift = Mathf.SmoothStep(0f, 1f, Mathf.Max(casting, rising));
            if (shownWeapon == VesperWeapon.Vigil && bracer != null)
            {
                if (lift > 0f || bracerRaised) bracer.Reset();
                bracerRaised = lift > 0f;
                if (bracerRaised)
                {
                    bracer.Rotate("UpperArm_L", transform.right, -(54f + 40f * rising) * lift);
                    bracer.Rotate("Forearm_L", transform.right, -21f * lift);
                }
                return;
            }
            float tilt = pitch - lift * (15f + 23f * rising);
            if (shownWeapon == VesperWeapon.Greathammer)
                hammer?.Apply(transform, yaw, tilt, thrust, kick, true);
            else if (shownWeapon == VesperWeapon.Battlestaff)
                staff?.Apply(transform, yaw, tilt, thrust, kick, false);
        }
    }
}
