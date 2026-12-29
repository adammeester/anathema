using System;
using Anathema.Abilities.Bullgryn;
using Anathema.Combat;
using Anathema.Player;
using UnityEngine;

namespace Anathema.Abilities.Sorcerer
{
    // Q: Kine Shield. The Sorcerer throws up a half-circle of telekinetic force in front of him for a moment. Attacks and
    // projectiles from the front are negated; melee attackers are hurled back. The first enemy shot it stops is held
    // spinning in the shield: press Q again within a few seconds to relaunch that same shot along your aim, now his (its
    // damage and carried effects come back; the shooter's own on-hit payoffs don't).
    //
    // EX (Shift+Q): Warp Rift. Tear open a rift at the cursor instead: enemies inside are slowed and enemy projectiles
    // that enter it are turned back (a ReflectDome).
    //
    // Online: projectiles fly on every machine, so each copy of the shield stops its own copy of the shot (like the
    // reflect dome), and a shot stopped on the shooter's machine never sends a hit. Direct hits are judged on the
    // server's copy (DamageModifier), which also hurls melee attackers back. What he holds is the server's call: its
    // copy of the shield catches the shot and sends what it was (a ShotSpec) to every machine (ConfirmCapture), and only
    // then can he throw it. It only grants a capture from a shooter it would also block a hit from, so a shot is never
    // both held and landed. Each machine shows the catch at once with its own copy of the shot's look; that copy is
    // dropped if the server's word doesn't come, or names a different shot.
    public class KineShield : Ability, IProjectileCatcher, IMoveSpeedModifier
    {
        [SerializeField] float shieldDuration = 1.2f;
        [SerializeField] float arcDegrees = 180f;
        [SerializeField] float catchRadius = 1.9f;
        [SerializeField] float meleeRange = 3.6f;
        [SerializeField] float meleeKnockback = 2.5f;
        [SerializeField] float meleeKnockbackDuration = 0.25f;
        [SerializeField] float moveSpeedScale = 0.7f;
        [SerializeField] float recastWindow = 4.5f;
        [SerializeField] float throwRange = 14f;
        [SerializeField] float throwMinSpeed = 24f;
        [SerializeField] float throwRadius = 0.35f;
        [SerializeField] float throwEnergyPerHit = 8f;

        [Header("EX: Warp Rift")]
        [SerializeField] float exEnergyCost = 25f;
        [SerializeField] float riftRange = 9f;
        [SerializeField] float riftRadius = 2.6f;
        [SerializeField] float riftDuration = 2f;
        [SerializeField] float riftSlow = 0.4f;

        static readonly Color ShieldColor = new Color(0.35f, 0.8f, 1f, 0.85f);

        // How long after the shield drops a shown catch waits for the server's word before it is let go.
        const float ConfirmGrace = 1.5f;

        Energy energy;
        BlockArc arc;
        bool shieldUp;
        float shieldEnd;
        float lastRaise = float.NegativeInfinity;
        float raiseCooldownEnd;
        int negated; // attacks negated since the shield went up (Kinetic Ward)
        bool grantedThisRaise; // server: this raise has already given its one capture

        // This machine's own catch, shown at once: the first shot its copy of the shield stopped this raise.
        bool seenCatch;
        ShotSpec seenSpec;
        GameObject seenVisual;

        // The capture the server confirmed: held until thrown or until the window closes.
        bool holding;
        float holdingUntil;
        ShotSpec heldSpec;
        GameObject heldVisual; // this machine's copy of the held shot's look (null: a plain warp orb stands in)

        Transform shownOrb; // what spins in the hourglass: a shot's copy, or the warp orb
        Material orbMaterial;

        public override string DisplayName => holding ? "Kine Shield (throw)" : "Kine Shield";
        public override string KeyLabel => "Q";
        public override float ExCost => holding ? 0f : exEnergyCost;
        public override string ExName => "Warp Rift";
        public override string ExDescription => "Warp Rift";
        public float MoveSpeedMultiplier => shieldUp ? moveSpeedScale : 1f;

        // A held shot can be thrown whatever the cooldown says.
        protected override bool HasSpareCharge => holding;

        // Cult of Raptora: the shield stays up for longer.
        float ShieldSeconds => SorcererUpgrade.Has(gameObject, SorcererUpgrade.CultOfRaptora) ? SorcererUpgrade.RaptoraShieldSeconds : shieldDuration;

        // Time taken off the shield also counts when a throw puts the cooldown back.
        public override void ReduceCooldown(float seconds)
        {
            base.ReduceCooldown(seconds);
            if (!IsCasting && seconds > 0f) raiseCooldownEnd -= seconds;
        }

        void Reset()
        {
            cooldown = 8f;
        }

        protected override void Awake()
        {
            base.Awake();
            energy = GetComponent<Energy>();
            // Drawn on every screen, so enemies can see which side is covered.
            arc = BlockArc.Create(transform, Vector3.zero, catchRadius, arcDegrees, 2.4f, ShieldColor);
            arc.gameObject.SetActive(false);
        }

        void OnDestroy()
        {
            Projectile.Catchers.Remove(this);
            DropHeld();
            ForgetSeen();
            if (orbMaterial != null) Destroy(orbMaterial);
        }

        protected override bool IsTriggered() => Input.GetKeyDown(KeyCode.Q);

        protected override void Activate()
        {
            if (!IsReplica)
            {
                if (holding)
                {
                    Throw();
                    return;
                }
                ExActivation = TrySpendEx(energy, exEnergyCost);
                if (ExActivation) Rift();
                else Raise();
                return;
            }

            // Replica: the owner can't raise again before the cooldown, so a cue soon after a raise is the throw (even if
            // the server's word about the catch hasn't reached this machine).
            if (ExActivation) Rift();
            else if (holding || Time.time - lastRaise < ShieldSeconds + recastWindow + 0.3f) Throw();
            else Raise();
        }

        void Raise()
        {
            shieldUp = true;
            negated = 0;
            grantedThisRaise = false;
            ForgetSeen();
            lastRaise = Time.time;
            shieldEnd = Time.time + ShieldSeconds;
            raiseCooldownEnd = Time.time + cooldown * CooldownFactor;
            arc.gameObject.SetActive(true);
            if (!Projectile.Catchers.Contains(this)) Projectile.Catchers.Add(this);
            Health.DamageModifier = OnIncomingDamage;
            Anathema.Abilities.Psyker.PsykerFx.Arc(transform.position, transform.forward, arcDegrees * 0.5f, catchRadius, 0.25f, ShieldColor);
            Sfx.PlayAt(Sfx.TeleportCrackle, transform.position, 0.35f, 1.3f, 1.45f, 0.5f);
        }

        void Lower()
        {
            if (!shieldUp) return;
            shieldUp = false;
            arc.gameObject.SetActive(false);
            Projectile.Catchers.Remove(this);
            if (Health.DamageModifier == (Func<float, GameObject, float>)OnIncomingDamage) Health.DamageModifier = null;
        }

        void Rift()
        {
            Vector3 offset = Aim.AimPoint - transform.position;
            offset.y = 0f;
            if (offset.magnitude > riftRange) offset = offset.normalized * riftRange;
            Vector3 spot = transform.position + offset;
            ReflectDome.Spawn(gameObject, spot, riftRadius, riftDuration, riftSlow, SorcererFx.Warp);
            Sfx.PlayAt(Sfx.ElectricShock, transform.position, 0.35f, 0.7f, 0.8f, 0.6f);
        }

        bool InFront(Vector3 point)
        {
            Vector3 to = point - transform.position;
            to.y = 0f;
            return to.sqrMagnitude >= 0.0001f && Vector3.Angle(transform.forward, to) <= arcDegrees * 0.5f;
        }

        // Every machine, for its own copy of each enemy shot: it is stopped here either way. The server's copy also
        // decides whether it is his to hold.
        public bool TryCatch(ICatchableShot shot)
        {
            if (!shieldUp || Health.IsDead || shot.OwnerTeam == Health.Team) return false;
            Vector3 to = shot.Position - transform.position;
            to.y = 0f;
            if (to.magnitude > catchRadius || !InFront(shot.Position)) return false;

            arc.Flash();
            Sfx.PlayAt(Sfx.MagicImpact, transform.position, 0.35f, 1.4f, 1.6f, 0.4f);
            if (!IsReplica) Ward();

            ShotSpec spec = shot.Describe();
            if (!seenCatch && !holding)
            {
                // Shown at once; it becomes the held shot when the server confirms it.
                seenCatch = true;
                seenSpec = spec;
                Component body = shot as Component;
                if (body != null) seenVisual = ShotVisual.Copy(body.gameObject);
                ShowOrb(seenVisual);
            }

            // The server's call (or this machine's, offline). It only grants a shot from a shooter it would also block a
            // direct hit from (the same test as OnIncomingDamage), so the shot can't land on him and be held as well.
            if (Health.IsAuthority && !grantedThisRaise && !holding && (shot.Shooter == null || InFront(shot.Shooter.transform.position)))
            {
                grantedThisRaise = true;
                if (Health.Net != null && Health.Net.IsSpawned) Health.Net.ServerKineCapture(spec);
                else ConfirmCapture(spec);
            }
            return true;
        }

        // Every machine: the server says his shield caught `spec`. It is his to throw until the window closes.
        public void ConfirmCapture(ShotSpec spec)
        {
            if (holding || Health.IsDead) return;
            holding = true;
            holdingUntil = Time.time + recastWindow;
            heldSpec = spec;

            // This machine's own copy of the catch shows it, if it saw the same shot; otherwise a plain orb stands in.
            if (seenCatch && seenVisual != null && seenSpec.SameShot(spec))
            {
                heldVisual = seenVisual;
                seenVisual = null;
            }
            seenCatch = false;
            ForgetSeen();
            ShowOrb(heldVisual);
        }

        // Where damage is resolved (the server's copy online). Direct hits from the front are negated; a melee attacker
        // close enough is hurled back.
        float OnIncomingDamage(float amount, GameObject source)
        {
            if (!shieldUp || source == null || source == gameObject || !InFront(source.transform.position)) return amount;

            arc.Flash();
            // Projectiles are rewarded where they are caught (the owner); direct hits here, where they are judged.
            if (Health.IsAuthority) Ward();
            Vector3 to = source.transform.position - transform.position;
            to.y = 0f;
            if (to.magnitude <= meleeRange && source.TryGetComponent(out Health attacker) && attacker.Team != Health.Team)
                Knockback.Apply(source, to.normalized, meleeKnockback, meleeKnockbackDuration);
            return 0f;
        }

        // Kinetic Ward (talent): every negated attack gives a barrier, smaller each time.
        void Ward()
        {
            if (!SorcererUpgrade.Has(gameObject, SorcererUpgrade.KineticWard)) return;
            float[] steps = SorcererUpgrade.KineticWardSteps;
            float amount = steps[Mathf.Min(negated, steps.Length - 1)];
            negated++;
            float cap = 0f;
            foreach (float a in steps) cap += a;
            Barrier.Grant(gameObject, amount, SorcererUpgrade.KineticWardSeconds, cap, gameObject);
        }

        void Throw()
        {
            Vector3 dir = SorcererFx.Flat(Aim.AimDirection, transform);
            // Flung from the free (non-staff) hand.
            SorcererPose pose = SorcererPose.For(gameObject);
            Vector3 origin = transform.position + Vector3.up * 1.5f + dir * 0.9f + pose.SideOffset(SorcererPose.Hand.Free);
            pose.Strike(SorcererPose.Hand.Free, transform.position + dir * 5f, 0.05f);

            bool had = holding;
            ShotSpec spec = heldSpec;
            GameObject visual = heldVisual;
            if (visual != null && shownOrb == visual.transform) shownOrb = null; // leaves the hourglass intact, to fly
            heldVisual = null; // it flies now; no longer ours to drop
            holding = false;
            ShowOrb(null);
            ForgetSeen();
            Lower();

            Sfx.PlayAt(Sfx.PsycannonShot, transform.position, 0.4f, 0.9f, 1f, 0.5f);
            if (had)
            {
                spec.Launch(visual, gameObject, Health.Team, origin, dir, OnThrowHit);
            }
            else
            {
                // Only a replica whose word of the catch hasn't arrived gets here: it draws a stand-in (replicas deal no hits).
                if (visual != null) Destroy(visual);
                GameObject bolt = SorcererFx.Bolt("Kine Throw", origin, throwRadius, SorcererFx.Warp, SorcererFx.Sand);
                bolt.AddComponent<Projectile>().Init(gameObject, Health.Team, 1f, throwMinSpeed, throwRange, throwRadius, dir, OnThrowHit);
            }

            // The throw doesn't restart the shield's cooldown.
            if (!IsReplica) SetCooldownRemaining(raiseCooldownEnd - Time.time);
        }

        void OnThrowHit(Health target)
        {
            HitMarkerSound.Play();
            if (energy != null) energy.Gain(throwEnergyPerHit);
            // Cursed Return: laid once the throw has landed, on top of whatever the caught shot carried.
            if (SorcererUpgrade.Has(gameObject, SorcererUpgrade.CursedReturn))
                RubricMark.Apply(target.gameObject, gameObject, SorcererUpgrade.CurseDamage, SorcererUpgrade.CurseSeconds);
        }

        // Puts `shot` (a copy of a shot's look) in the hourglass, or the plain warp orb when it is null. Taking it out
        // again never destroys a shot's copy: its owner (seenVisual / heldVisual) does that.
        void ShowOrb(GameObject shot)
        {
            if (shownOrb != null)
            {
                if (IsOwnOrb(shownOrb)) Destroy(shownOrb.gameObject);
                shownOrb = null;
            }
            if (shot == null && !holding && !seenCatch) return; // nothing to show

            if (shot != null)
            {
                shownOrb = shot.transform;
                shownOrb.SetParent(transform, true);
                shownOrb.localRotation = Quaternion.identity;
                return;
            }
            GameObject orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            orb.name = "Held Bolt";
            Destroy(orb.GetComponent<Collider>());
            if (orbMaterial == null) orbMaterial = VisualUtil.UnlitMaterial(SorcererFx.Warp, 3003);
            orb.GetComponent<Renderer>().sharedMaterial = orbMaterial;
            orb.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            orb.transform.SetParent(transform, false);
            shownOrb = orb.transform;
        }

        bool IsOwnOrb(Transform t) =>
            t != null && (heldVisual == null || t != heldVisual.transform) && (seenVisual == null || t != seenVisual.transform);

        // This machine's shown catch, never confirmed (or replaced by the server's word).
        void ForgetSeen()
        {
            if (seenVisual != null)
            {
                if (shownOrb == seenVisual.transform) shownOrb = null;
                Destroy(seenVisual);
            }
            seenVisual = null;
            seenCatch = false;
        }

        // The window closed (or he died) with the shot still held: it fizzles.
        void DropHeld()
        {
            holding = false;
            if (heldVisual != null)
            {
                if (shownOrb == heldVisual.transform) shownOrb = null;
                Destroy(heldVisual);
            }
            heldVisual = null;
            ShowOrb(null);
        }

        protected override void Update()
        {
            base.Update();
            if (shieldUp && (Time.time >= shieldEnd || Health.IsDead)) Lower();
            if (holding && (Time.time >= holdingUntil || Health.IsDead))
            {
                DropHeld();
                Anathema.Abilities.Psyker.PsykerFx.Ring(transform.position + Vector3.up * 1.4f + transform.forward * 0.8f, 0.4f, 0.05f, 0.25f, SorcererFx.Warp, 0.08f);
            }
            // A catch this machine showed that the server never confirmed: let it go.
            if (seenCatch && !holding && !shieldUp && (Time.time >= shieldEnd + ConfirmGrace || Health.IsDead))
            {
                ForgetSeen();
                ShowOrb(null);
            }
            if (shownOrb != null)
            {
                // The shot spins in the crook of the staff, in front of him.
                if (IsOwnOrb(shownOrb)) shownOrb.localScale = Vector3.one * (0.32f + 0.05f * Mathf.Sin(Time.time * 16f));
                else shownOrb.Rotate(Vector3.up, 360f * Time.deltaTime, Space.Self);
                shownOrb.localPosition = new Vector3(0.45f + 0.1f * Mathf.Cos(Time.time * 7f), 1.7f, 0.75f + 0.1f * Mathf.Sin(Time.time * 7f));
            }
        }

        protected override void Cancel()
        {
            Lower();
            if (Health != null && Health.IsDead)
            {
                DropHeld();
                ForgetSeen();
                ShowOrb(null);
            }
        }
    }
}
