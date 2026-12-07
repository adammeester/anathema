using Anathema.Combat;
using Anathema.Player;
using UnityEngine;

namespace Anathema.Abilities
{
    // Base for character-specific abilities. Each ability is its own component, added to the player only for the
    // character that owns it, and lives in Scripts/Abilities/<Character>/.
    // Pressing C (or dying) calls Cancel() on every ability, so Cancel must be safe to call when nothing is active.
    [RequireComponent(typeof(MouseAim), typeof(Health))]
    public abstract class Ability : MonoBehaviour
    {
        public const KeyCode CancelKey = KeyCode.C;

        [SerializeField] protected float cooldown = 1f;

        protected MouseAim Aim { get; private set; }
        protected Health Health { get; private set; }

        // Set by an ability that has borrowed the left mouse button (e.g. click-to-teleport) so the basic attack stays quiet.
        public static bool PrimaryFireBlocked { get; set; }

        float nextUseTime;

        // Shown on the HUD ability bar.
        public virtual string DisplayName => GetType().Name;
        public virtual string KeyLabel => "";
        // Ultimates sit on F; the HUD always puts them at the end of the bar.
        public virtual bool IsUltimate => KeyLabel == "F";

        // EX version info for the HUD's EX menu (shown while Shift is held). ExCost <= 0 means no EX version.
        public virtual float ExCost => 0f;
        public virtual string ExDescription => "";
        public virtual string ExName => DisplayName;

        // An EX that lives in a separate component on the same key (e.g. the Berserker's Whirling Carnage on Shift+Q):
        // the base ability names it here and the HUD draws it in this slot while Shift is held. The EX component itself
        // hides from the bar (ShownOnBar), so the key is not shown twice.
        public virtual Ability ExSibling => null;
        public virtual bool ShownOnBar => true;

        // EX versions with charges of their own (e.g. the Bullgryn's Ration Break): pips drawn on the slot while Shift is
        // held, and the EX can't be used while none is ready (ExReady).
        public virtual int ExChargeCapacity => 0;
        public virtual int ExChargesReady => 0;
        protected virtual bool ExReady => true;

        // False while something other than the cooldown stops this ability being used (e.g. an ultimate without a
        // full energy bar). Only affects how the HUD draws the slot.
        public virtual bool Available => true;

        // Online: a charge this ability is holding that everyone should see (e.g. an empowered next swing). The owner
        // reports it here, NetPlayer publishes it, and other machines are told through ShowReplicaEmpowered.
        public virtual bool ShowsEmpowered => false;
        public virtual void ShowReplicaEmpowered(bool on) { }
        // A second, independent charge published the same way, for kits with two at once (e.g. the Bullgryn's Grit
        // Slab Slam and his Haymaker).
        public virtual bool ShowsPrimed => false;
        public virtual void ShowReplicaPrimed(bool on) { }

        // Abilities that move their own caster (dash, leap, teleport): how far one use can carry them, and for how long
        // after the cast the movement may still be happening. The server lets the owner report that movement up to this
        // range (PlayerMovement.GrantAbilityMove). 0 = the ability never moves its caster.
        public virtual float MovementRange => 0f;
        public virtual float MovementWindow => 3f;

        // True for a dedicated movement ability: cast while pinned to a sliding Hoarfrost casket, it breaks the carry
        // (no stun). Every ability that moves its caster counts unless it says otherwise (ultimates opt out).
        public virtual bool EscapesCasket => MovementRange > 0f;

        // True while this ability holds the character in place (PlayerMovement stops walking; gravity still applies).
        public virtual bool RootsMovement => false;

        // True while this ability is carrying the character itself (a leap moving the transform straight over walls):
        // PlayerMovement skips its own step entirely, so the character controller doesn't push them back out of a wall
        // they are passing over.
        public virtual bool CarriesCharacter => false;

        // Leaps (anything that carries the character through the air) make them untouchable while airborne: no damage
        // and nothing riding on a hit (stuns, slows, bleeds), since Health.Invulnerable fails the hit outright. Call
        // SetAirborne(true) on take-off and SetAirborne(false) on landing or cancel, on every machine: only the copy where
        // Health is the authority (the server online) is changed, and landing only clears invulnerability this leap
        // gave (never round prep's or another ability's).
        bool airborneInvulnerable;

        protected void SetAirborne(bool on)
        {
            if (Health == null) return;
            if (on)
            {
                if (!Health.IsAuthority || Health.Invulnerable || Health.IsDead) return;
                Health.Invulnerable = true;
                airborneInvulnerable = true;
            }
            else if (airborneInvulnerable)
            {
                airborneInvulnerable = false;
                Health.Invulnerable = false;
            }
        }

        // Defender's grace (Net.DefenderGrace): true for a defensive ability whose protection starts the instant it is
        // pressed (a counter's guard, an escape's i-frames). Online, hits the server took just before its press arrived
        // are taken back. Abilities with a wind-up never qualify: a hit during the wind-up would have stopped them anyway.
        protected virtual bool DefensiveGrace => false;
        public bool GrantsDefenderGrace => DefensiveGrace && WindupDuration <= 0f;

        // Which hits this ability's grace takes back (never damage-over-time ticks).
        public virtual bool GraceCovers(Hit hit) => !hit.Dot;

        // How many of those hits it takes back (oldest first): a guard only ever catches one.
        public virtual int GraceMaxHits => int.MaxValue;

        // Upgrades shorten (or lengthen) this ability's cooldown by setting this; 1 = as authored.
        public float CooldownScale { get; set; } = 1f;
        float EffectiveCooldown => cooldown * CooldownScale;

        public virtual float CooldownRemaining => IsCasting ? 0f : Mathf.Max(0f, nextUseTime - Time.time);
        // 1 = just used, 0 = ready.
        // For multi-charge abilities: while the slot is usable but a spent charge is still recharging, how much of that
        // recharge is left (1 = just spent, 0 = back). 0 when nothing is recharging. Drawn as a faint curtain behind the name.
        public virtual float ChargeRechargeNormalized => 0f;
        // Multi-charge abilities: how many charges the slot can hold and how many are ready now. The HUD draws one gold
        // pip per charge along the top of the slot when ChargeCapacity > 1.
        public virtual int ChargeCapacity => 1;
        public virtual int ChargesReady => 0;
        public virtual float CooldownNormalized => EffectiveCooldown > 0f ? Mathf.Clamp01(CooldownRemaining / EffectiveCooldown) : 0f;

        protected virtual void Awake()
        {
            Aim = GetComponent<MouseAim>();
            Health = GetComponent<Health>();
        }

        bool awaitRelease;

        // Online: another player's character. Abilities there only replay visuals when the owner's machine says so
        // (ReplayActivate / ReplayCancel); they never read this machine's input or deal damage.
        protected bool IsReplica => Health.IsReplica;

        int abilityIndex = -1;

        // Cue indices at or above this mean "ability (index - offset), EX version" (see NetPlayer.SendCue).
        public const int ExCueOffset = 100;

        // Set by an ability's Activate() when this use is the EX (energy-spending) version. On a replica it is
        // pre-set from the owner's cue before Activate() runs, so visuals can match.
        protected bool ExActivation { get; set; }

        // Called on a replica when the owner activated this ability.
        public void ReplayActivate(bool ex = false)
        {
            ExActivation = ex;
            if (!Health.IsDead) BeginCast();
        }

        // ---- Wind-up -------------------------------------------------------------------------------------------------
        // An ability with WindupDuration > 0 doesn't fire when the key is pressed: it winds up first (a charging orb and
        // a collapsing ring show it), then Activate() runs as the strike. C, death, a stun, silence, panic or knockback
        // during the wind-up cancels it: OnWindupCancel() is called, the cooldown is refunded and nothing fires.
        // The cooldown still starts at the press, so the fire rate of a wound-up ability is unchanged.
        // Energy for an EX version is spent in OnWindupStart() (owner only) and given back in OnWindupCancel().

        protected virtual float WindupDuration => 0f;
        protected virtual Color WindupColor => new Color(0.6f, 1f, 0.6f, 1f);

        // Called when the wind-up begins, on the owner and on replicas. The owner decides ExActivation here.
        protected virtual void OnWindupStart() { }

        // Called when a wind-up is cancelled before it strikes. Undo anything OnWindupStart() spent or posed.
        protected virtual void OnWindupCancel() { }

        public bool IsWindingUp => windingUp;

        // Seconds left in the wind-up in progress (0 when not winding up), for poses that follow it.
        protected float WindupRemaining => windingUp ? Mathf.Max(0f, windupEnd - Time.time) : 0f;

        bool windingUp;
        float windupEnd;

        // The least of a wind-up another player's copy still shows, however late its cue arrived.
        const float MinReplayWindup = 0.05f;

        // Every wind-up starts through this: the shared one above, and an ability's own (a swing's windupDuration, a
        // gather, a fuse). On another player's character the wind-up began on their machine before its cue got here,
        // so it skips that much (always leaving MinReplayWindup) and strikes when it really does: defenders see it on
        // time. The lag it uses up no longer applies to what the strike fires (a shot then starts from the hand: see
        // NetPlayer.ReplayLagOf). Returns the seconds to skip: 0 on your own character and offline. Call it once, as
        // the wind-up starts, and take the result off its length (or put its start that much earlier).
        protected float ReplayHeadStart(float windup)
        {
            if (!IsReplica || Health.Net == null) return 0f;
            return Health.Net.TakeReplayLag(windup - MinReplayWindup);
        }
        WindupFx windupFx;

        void BeginCast()
        {
            float wind = WindupDuration;
            if (wind <= 0f)
            {
                Activate();
                return;
            }

            wind -= ReplayHeadStart(wind);

            windingUp = true;
            windupEnd = Time.time + wind;
            OnWindupStart();
            if (windupFx != null) Destroy(windupFx.gameObject);
            windupFx = WindupFx.Spawn(transform, WindupColor, wind);
        }

        void EndWindup()
        {
            windingUp = false;
            if (windupFx != null) Destroy(windupFx.gameObject);
            windupFx = null;
        }

        // Stops a wind-up in progress (refunding it), then whatever the ability itself has running.
        void CancelCast()
        {
            if (windingUp)
            {
                EndWindup();
                OnWindupCancel();
                if (!IsReplica) RefundCooldown();
            }
            Cancel();
        }

        // True while something stops this character acting: a stun, silence, panic or knockback.
        protected bool IsDisabled => Stunned.IsStunned(gameObject) || Silenced.IsSilenced(gameObject)
                                     || Panicked.IsPanicked(gameObject) || GetComponent<Knockback>() != null
                                     || IsGuardingOtherAbility;

        // True while the character's Counter guard is up: no other ability may start or continue.
        bool IsGuardingOtherAbility
        {
            get
            {
                if (this is Counter) return false;
                var counter = GetComponent<Counter>();
                return counter != null && counter.IsGuarding;
            }
        }

        // Owner only: cancel this ability (refunding a wind-up) and tell the other machine to stop replaying it.
        protected void InterruptSelf()
        {
            CancelCast();
            if (Health.Net != null && Health.Net.IsSpawned) Health.Net.SendCue(-1, Aim.AimPoint);
        }

        // Used by the Counter: stop this ability's wind-up or channel the moment the guard goes up.
        public void InterruptForGuard()
        {
            if (!IsReplica) CancelCast();
        }

        void TickWindup()
        {
            if (!windingUp) return;

            if (!IsReplica && IsDisabled)
            {
                InterruptSelf();
                return;
            }

            if (Time.time < windupEnd) return;
            EndWindup();
            Activate();
        }

        Energy exEnergy;

        // True when the EX menu (Shift) is held and this ability has an EX version the character can't afford:
        // pressing the key then does nothing at all (no normal-version fallback).
        public bool ExBlocked
        {
            get
            {
                if (ExCost <= 0f || !Input.GetKey(KeyCode.LeftShift)) return false;
                if (!ExReady) return true;
                if (exEnergy == null) exEnergy = GetComponent<Energy>();
                return exEnergy == null || exEnergy.Current < ExCost;
            }
        }

        // True when the EX modifier is held and enough energy was spent. Owner only; replicas read ExActivation.
        protected bool TrySpendEx(Energy energy, float cost)
        {
            if (!Input.GetKey(KeyCode.LeftShift) || energy == null) return false;
            return energy.TrySpend(cost);
        }

        public void ReplayCancel()
        {
            CancelCast();
        }

        // Online: an ability that picks its own targets sends them with SendTargets (owner, before its cue goes out);
        // the other machines' copies receive them here. Entries are null for characters that are not networked.
        public virtual void ReceiveTargets(System.Collections.Generic.List<Health> targets) { }

        protected void SendTargets(System.Collections.Generic.IList<Health> targets)
        {
            if (Health.Net == null || !Health.Net.IsSpawned) return;
            if (abilityIndex < 0) abilityIndex = System.Array.IndexOf(GetComponents<Ability>(), this);
            var gos = new GameObject[targets.Count];
            for (int i = 0; i < gos.Length; i++) gos[i] = targets[i] != null ? targets[i].gameObject : null;
            Health.Net.SendTargets(abilityIndex, gos);
        }

        protected virtual void Update()
        {
            if (IsReplica)
            {
                if (Health.IsDead) CancelCast();
                else TickWindup();
                return;
            }

            bool cancelPressed = Input.GetKeyDown(CancelKey);
            if (Health.IsDead || cancelPressed) CancelCast();
            if (cancelPressed && Health.Net != null && Health.Net.IsSpawned) Health.Net.SendCue(-1, Aim.AimPoint);
            // Prep is no-fighting, except inside a ready room, where the training dummies are.
            if (Health.IsDead || Anathema.Net.NetGame.Frozen
                || (Anathema.Net.NetGame.InPrep && !Anathema.Arena.ReadyRoom.CanTrain(gameObject))) return;

            TickWindup();

            // The in-game menu (or a click on the surrender vote) owns the mouse and keys: nothing fires underneath it.
            bool triggered = !Anathema.Net.NetGame.BlocksInput && IsTriggered();
            // After a refunded cancel, a held key must be released before it can fire again, otherwise
            // cancelling a hold-to-use ability would instantly restart it.
            if (awaitRelease)
            {
                if (triggered) return;
                awaitRelease = false;
            }

            if (windingUp || (Time.time < nextUseTime && !HasSpareCharge) || !triggered || Silenced.IsSilenced(gameObject) || Stunned.IsStunned(gameObject)
                || Panicked.IsPanicked(gameObject) || IsGuardingOtherAbility) return;

            if (ExBlocked) return;

            // Wind-up abilities hold the cooldown back until their effect lands (they call StartCooldown()).
            float cooldownScale = ScalesWithAttackSpeed ? Enraged.AttackSpeedMultiplier(gameObject) : 1f;
            nextUseTime = CooldownStartsOnStrike ? float.PositiveInfinity : Time.time + EffectiveCooldown / cooldownScale;
            ExActivation = false;
            // Pinned to a sliding casket: a movement ability breaks free before it runs (the server is told first, so
            // the escape reaches it ahead of this ability's cue).
            if (EscapesCasket && CasketCarried.IsCarried(gameObject)) CasketCarried.Escape(gameObject);
            BeginCast();

            // Tell the other machines to replay this ability's visuals.
            if (Health.Net != null && Health.Net.IsSpawned)
            {
                if (abilityIndex < 0) abilityIndex = System.Array.IndexOf(GetComponents<Ability>(), this);
                if (GrantsDefenderGrace) Health.Net.NoteDefensivePress();
                Health.Net.SendCue(abilityIndex + (ExActivation ? ExCueOffset : 0), Aim.AimPoint);
            }
        }

        // True for basic attacks: their cooldown (and swing timings) speed up with attack speed bonuses such as Enraged.
        protected virtual bool ScalesWithAttackSpeed => false;

        // True for abilities with a wind-up: the cooldown only begins when the ability calls StartCooldown().
        protected virtual bool CooldownStartsOnStrike => false;

        // True from pressing the key until the strike lands, for abilities with CooldownStartsOnStrike.
        public bool IsCasting => float.IsPositiveInfinity(nextUseTime);

        // Makes the ability ready right now (e.g. another ability's payoff resets it). Does not interrupt a cast in progress.
        public void ResetCooldown()
        {
            if (!IsCasting) nextUseTime = 0f;
        }

        // Takes `seconds` off the cooldown still running (e.g. a passive refunding it). Does nothing during a cast.
        public void ReduceCooldown(float seconds)
        {
            if (!IsCasting && seconds > 0f) nextUseTime -= seconds;
        }

        protected void StartCooldown()
        {
            nextUseTime = Time.time + EffectiveCooldown;
        }

        // Puts the cooldown back to `seconds` from now, e.g. when a use that bypassed it (an add-on to something already
        // running) should not restart it.
        protected void SetCooldownRemaining(float seconds)
        {
            nextUseTime = Time.time + Mathf.Max(0f, seconds);
        }

        // Call from Cancel() when the ability is stopped before its effect lands (e.g. during a wind-up):
        // the cooldown is cleared as if it was never used.
        protected void RefundCooldown()
        {
            nextUseTime = 0f;
            awaitRelease = true;
        }

        // True when a spare charge lets the ability be used although its main cooldown is still running.
        protected virtual bool HasSpareCharge => false;

        protected abstract bool IsTriggered();
        protected abstract void Activate();

        // Stop any animation, effect or window this ability has running. The cooldown is not refunded by default;
        // abilities with a wind-up call RefundCooldown() when cancelled before the effect lands.
        protected abstract void Cancel();

        // Cuts off every ability this character is casting or channelling (a silence with the interrupt flag does this),
        // and tells the other machine to stop replaying them. Runs on the victim's own machine.
        public static void InterruptAll(GameObject target)
        {
            Ability[] abilities = target.GetComponents<Ability>();
            foreach (Ability a in abilities) a.CancelCast();
            if (abilities.Length == 0) return;
            Health h = abilities[0].Health;
            if (h.Net != null && h.Net.IsSpawned) h.Net.SendCue(-1, abilities[0].Aim.AimPoint);
        }

        // The charge-up telegraph: an orb gathering at the chest and a ring collapsing onto the caster's feet.
        // Destroyed by the ability when the wind-up strikes or is cancelled.
        sealed class WindupFx : MonoBehaviour
        {
            const int RingPoints = 36;

            Transform target;
            Transform orb;
            LineRenderer ring;
            Material orbMaterial;
            Material ringMaterial;
            Color color;
            float duration;
            float start;

            public static WindupFx Spawn(Transform caster, Color color, float duration)
            {
                var go = new GameObject("Windup Fx");
                go.transform.SetParent(caster, false);
                var fx = go.AddComponent<WindupFx>();
                fx.target = caster;
                fx.color = color;
                fx.duration = Mathf.Max(0.05f, duration);
                fx.start = Time.time;
                fx.Build();
                return fx;
            }

            void Build()
            {
                orbMaterial = VisualUtil.UnlitMaterial(new Color(color.r, color.g, color.b, 0.55f), 3001);
                ringMaterial = VisualUtil.UnlitMaterial(color, 3000);

                GameObject s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                s.name = "Windup Orb";
                Destroy(s.GetComponent<Collider>());
                s.GetComponent<Renderer>().sharedMaterial = orbMaterial;
                s.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                s.transform.SetParent(transform, false);
                s.transform.localPosition = Vector3.up * 1.3f;
                orb = s.transform;

                var ringObject = new GameObject("Windup Ring");
                ringObject.transform.SetParent(transform, false);
                ring = ringObject.AddComponent<LineRenderer>();
                ring.useWorldSpace = true;
                ring.loop = true;
                ring.positionCount = RingPoints;
                ring.numCapVertices = 2;
                ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                ring.sharedMaterial = ringMaterial;
                Update();
            }

            void Update()
            {
                float t = Mathf.Clamp01((Time.time - start) / duration);

                // The orb swells and flickers faster as the strike nears.
                float size = (0.15f + 0.55f * t) * (1f + 0.12f * Mathf.Sin(Time.time * (20f + 30f * t)));
                orb.localScale = Vector3.one * size;

                float radius = Mathf.Lerp(1.5f, 0.35f, t * t);
                Vector3 centre = target.position + Vector3.up * 0.08f;
                for (int i = 0; i < RingPoints; i++)
                {
                    float a = i / (float)RingPoints * Mathf.PI * 2f;
                    ring.SetPosition(i, centre + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius);
                }
                ring.startWidth = ring.endWidth = 0.08f + 0.1f * t;

                Color c = color;
                c.a = Mathf.Lerp(0.3f, 0.95f, t);
                ringMaterial.color = c;
            }

            void OnDestroy()
            {
                if (orbMaterial != null) Destroy(orbMaterial);
                if (ringMaterial != null) Destroy(ringMaterial);
            }
        }
    }
}
