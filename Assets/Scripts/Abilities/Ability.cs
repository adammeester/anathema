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

        // An EX that lives in a separate component on the same key (e.g. Haldren's Blade Tempest on Shift+Q):
        // the base ability names it here and the HUD draws it in this slot while Shift is held. The EX component itself
        // hides from the bar (ShownOnBar), so the key is not shown twice.
        public virtual Ability ExSibling => null;
        public virtual bool ShownOnBar => true;

        // EX versions with charges of their own (e.g. Torvald's Hearth Bread): pips drawn on the slot while Shift is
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
        // A second, independent charge published the same way, for kits with two at once (e.g. Torvald's IronResolve
        // Anvil Crash and his Haymaker).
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
            else
            {
                if (airborneInvulnerable)
                {
                    airborneInvulnerable = false;
                    Health.Invulnerable = false;
                }
                // Siege: a long frame can carry a leap past the landing it picked and off the floor, and a leap cut short may be
                // over the drop. The movement step that puts a hero back comes after the slam, and not at all once the run is
                // over, so it is done here as well.
                if (!IsReplica && TryGetComponent(out CharacterController body)) Anathema.Siege.SiegeMap.HoldInside(body);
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
        // The same for one Siege run's upgrades, kept apart from CooldownScale so neither overwrites the other.
        public float RunCooldownScale { get; set; } = 1f;
        // Siege: this kit plays by its Siege rules. Parts that need an ally to be worth anything get something to do without one.
        // Set on every machine's copy for the length of a run; always false in the arena, where kits play as written.
        public bool SiegeRules { get; set; }
        // For abilities that time a charge or a second stage themselves: both of the above together.
        protected float CooldownFactor => CooldownScale * RunCooldownScale;
        // Siege: the cooldown an ultimate has during a run, in place of its own (0 = none, always so in the arena). While it is
        // set, no refund or upgrade takes seconds off it; only what shortens cooldowns as a share does.
        public float RunCooldown { get; set; }
        float EffectiveCooldown => (RunCooldown > 0f ? RunCooldown : cooldown) * CooldownFactor;
        bool runCooling;

        // An ultimate in a run can finish its cooldown with the bar already full: its ready line has to be asked for again.
        void WatchRunCooldown()
        {
            bool cooling = RunCooldown > 0f && (IsCasting || CooldownRemaining > 0f);
            if (runCooling && !cooling && TryGetComponent(out Energy energy)) energy.Announce();
            runCooling = cooling;
        }

        // Siege: not learned yet, so it can't be used in any form. Anything else in the kit that would set it off has to ask
        // as well. Always false in the arena.
        public bool RunLocked { get; set; }
        // Siege: whether a key ("Q", "LMB") is being used to spend an ability point, in which case it doesn't use the ability.
        public System.Func<string, bool> RunKeyTaken { get; set; }
        protected bool KeyTaken(string key) => RunKeyTaken != null && RunKeyTaken(key);
        string runKey;
        bool OwnKeyTaken => RunKeyTaken != null && RunKeyTaken(runKey ??= KeyLabel.ToUpperInvariant());

        // For Voice.AnnounceUltimateReady: no energy is enough for an ultimate that isn't learned, or is on a run's cooldown.
        protected float ReadyCost(float cost) => RunLocked || (RunCooldown > 0f && CooldownRemaining > 0f) ? float.PositiveInfinity : cost;

        // How much faster this basic attack goes: its cooldown, wind-up and swing are all divided by it. 1 for everything else.
        protected float AttackSpeed => ScalesWithAttackSpeed ? Enraged.AttackSpeedMultiplier(gameObject) : 1f;
        // The part of AttackSpeed that comes from a Siege run (levels and equipment); 1 in the arena. For what the arena's
        // own bonuses leave alone: the Caelith's swing timings, and the HUD's cooldown sweep.
        public float RunAttackSpeed { get; set; } = 1f;

        // Raised once per use, when it takes effect: at the strike for anything with a wind-up, so a cancelled one never
        // counts. Raised on the owner and on every replica (the server's copy included). Receives (ability, EX version).
        public static event System.Action<Ability, bool> Used;
        bool usePending;

        void RaiseUsed()
        {
            if (!usePending || windingUp) return; // Activate() went into a wind-up of its own: wait for that to strike
            usePending = false;
            Used?.Invoke(this, ExActivation);
        }

        // The icon file for this ability (AbilityIcons/<Character>/<IconName>). Overridden where a talent swaps the weapon.
        public virtual string IconName => GetType().Name;

        public virtual float CooldownRemaining => IsCasting ? 0f : Mathf.Max(0f, nextUseTime - Time.time);
        // 1 = just used, 0 = ready.
        // For multi-charge abilities: while the slot is usable but a spent charge is still recharging, how much of that
        // recharge is left (1 = just spent, 0 = back). 0 when nothing is recharging. Drawn as a faint curtain behind the name.
        public virtual float ChargeRechargeNormalized => 0f;
        // Multi-charge abilities: how many charges the slot can hold and how many are ready now. The HUD draws one gold
        // pip per charge along the top of the slot when ChargeCapacity > 1.
        public virtual int ChargeCapacity => 1;
        public virtual int ChargesReady => 0;
        public virtual float CooldownNormalized => EffectiveCooldown > 0f ? Mathf.Clamp01(CooldownRemaining * RunAttackSpeed / EffectiveCooldown) : 0f;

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

        // ---- Wind-up -------------------------------------------------------------------------------------------------
        // Every wind-up in the game runs through BeginWindup: the time between pressing an attack and its strike, be it
        // a melee swing, a gather, a channel or a fuse. The ability passes its length and what to do at the end; the base
        // owns the timer, the timing for other players' copies, interrupts and the refund. Each ability still draws its
        // own wind-up (poses, telegraphs, sights) from WindupProgress / WindupRemaining.
        //
        // The simple form: an ability with WindupDuration > 0 doesn't fire when the key is pressed. It winds up first (a
        // charging orb and a collapsing ring show it), then Activate() runs as the strike. OnWindupStart() and
        // OnWindupCancel() bracket it; energy for an EX version is spent in the first (owner only) and given back in the
        // second. The cooldown still starts at the press, so the fire rate of a wound-up ability is unchanged.

        // How a wind-up may be cut short. By default C, death, a stun, silence, panic, knockback or the Counter's guard
        // cancels it, the cooldown comes back and nothing strikes.
        [System.Flags]
        protected enum WindupRules
        {
            Default = 0,
            // Only C and death stop it: a stun, silence, panic or knockback lets it carry on.
            Uninterruptible = 1,
            // Cancelling it leaves the cooldown alone: the ability's Cancel() settles what an unfinished wind-up costs.
            KeepCooldown = 2,
        }

        protected virtual float WindupDuration => 0f;
        protected virtual Color WindupColor => new Color(0.6f, 1f, 0.6f, 1f);

        // Called when the WindupDuration wind-up begins, on the owner and on replicas. The owner decides ExActivation here.
        protected virtual void OnWindupStart() { }

        // Called when the WindupDuration wind-up is cancelled before it strikes. Undo anything OnWindupStart() spent or posed.
        protected virtual void OnWindupCancel() { }

        public bool IsWindingUp => windingUp;

        // Seconds left in the wind-up in progress (0 when not winding up), for poses that follow it.
        protected float WindupRemaining => windingUp ? Mathf.Max(0f, windupEnd - Time.time) : 0f;

        // How far through its wind-up this ability is, 0 to 1, measured against the length it was given (so another
        // player's copy, which starts part-way, starts part-filled). 1 when not winding up.
        protected float WindupProgress => windingUp && windupLength > 0f ? Mathf.Clamp01(1f - WindupRemaining / windupLength) : 1f;

        bool windingUp;
        float windupEnd;
        float windupLength;
        WindupRules windupRules;
        System.Action windupStrike;
        bool sharedWindup; // the WindupDuration one, which has the ring and OnWindupCancel()
        WindupFx windupFx;

        // The least of a wind-up another player's copy still shows, however late its cue arrived.
        const float MinReplayWindup = 0.05f;

        // Starts a wind-up of `seconds`; `strike` runs when it ends, unless it was cancelled first. Call it once per use,
        // on the owner and on replicas alike (usually from Activate()). Starting one while another runs replaces it.
        //
        // On another player's character the wind-up began on their machine before its cue got here, so it skips that
        // much (always leaving MinReplayWindup) and strikes when it really does: defenders see it on time. The lag it
        // uses up no longer applies to what the strike fires (a shot then starts from the hand: see
        // NetPlayer.ReplayLagOf). Returns the time the strike lands, for anything timed after it (a recovery).
        protected float BeginWindup(float seconds, System.Action strike, WindupRules rules = WindupRules.Default)
        {
            EndWindup();
            windupLength = Mathf.Max(0f, seconds);
            float skip = 0f;
            if (IsReplica && Health.Net != null && windupLength > MinReplayWindup)
                skip = Health.Net.TakeReplayLag(windupLength - MinReplayWindup);

            windingUp = true;
            windupEnd = Time.time + windupLength - skip;
            windupRules = rules;
            windupStrike = strike;
            sharedWindup = false;
            return windupEnd;
        }

        // Another machine's copy: something this ability holds went from one Siege enemy to another (NetPlayer.SendTargetMoved).
        public virtual void ReceiveTargetMoved(int from, int to, bool ex, float seconds) { }

        // Called on a replica when the owner activated this ability.
        public void ReplayActivate(bool ex = false)
        {
            // The server's copy deals the damage, so it is the one to refuse an ability this player hasn't learned.
            if (RunLocked && Health.IsAuthority) return;
            ExActivation = ex;
            if (!Health.IsDead) BeginCast();
        }

        void BeginCast()
        {
            float wind = WindupDuration;
            usePending = true;
            if (wind <= 0f)
            {
                Activate();
                RaiseUsed();
                return;
            }

            BeginWindup(wind, Activate);
            sharedWindup = true;
            OnWindupStart();
            windupFx = WindupFx.Spawn(transform, WindupColor, WindupRemaining);
        }

        void EndWindup()
        {
            windingUp = false;
            windupStrike = null;
            if (windupFx != null) Destroy(windupFx.gameObject);
            windupFx = null;
        }

        // Stops a wind-up in progress (refunding it unless its rules say otherwise), then whatever the ability itself has
        // running.
        void CancelCast()
        {
            if (windingUp)
            {
                usePending = false;
                bool shared = sharedWindup;
                bool refund = (windupRules & WindupRules.KeepCooldown) == 0;
                EndWindup();
                if (shared) OnWindupCancel();
                if (refund && !IsReplica) RefundCooldown();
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

            if (!IsReplica && IsDisabled && (windupRules & WindupRules.Uninterruptible) == 0)
            {
                InterruptSelf();
                return;
            }

            if (Time.time < windupEnd) return;
            System.Action strike = windupStrike;
            EndWindup();
            strike?.Invoke();
            RaiseUsed();
        }

        Energy exEnergy;
        static System.Func<bool> exKey = () => Input.GetKey(KeyCode.LeftShift); // the tests hold it themselves

        // True when the EX menu (Shift) is held and this ability has an EX version the character can't afford:
        // pressing the key then does nothing at all (no normal-version fallback).
        public bool ExBlocked
        {
            get
            {
                if (ExCost <= 0f || !exKey()) return false;
                if (!ExReady) return true;
                if (exEnergy == null) exEnergy = GetComponent<Energy>();
                return exEnergy == null || exEnergy.Current < ExCost;
            }
        }

        // True when the EX modifier is held and enough energy was spent. Owner only; replicas read ExActivation.
        protected bool TrySpendEx(Energy energy, float cost)
        {
            if (!exKey() || energy == null) return false;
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

        // Siege: tells the other machines that this ability went from one enemy to another by itself (ReceiveTargetMoved).
        protected void SendTargetMoved(int from, int to, bool ex, float seconds)
        {
            if (Health.Net == null || !Health.Net.IsSpawned) return;
            if (abilityIndex < 0) abilityIndex = System.Array.IndexOf(GetComponents<Ability>(), this);
            Health.Net.SendTargetMoved(abilityIndex, from, to, ex, seconds);
        }

        protected virtual void Update()
        {
            // A wind-up still running when the round ends is cancelled as if C were pressed (refunded, nothing fires),
            // rather than waiting out the freeze and striking in the next round. Replicas drop theirs too, so the
            // other screens don't show it firing during the round-end pause.
            bool roundOver = windingUp && Anathema.Net.NetGame.Frozen;

            if (IsReplica)
            {
                if (Health.IsDead || roundOver) CancelCast();
                else TickWindup();
                return;
            }

            if (roundOver && !Health.IsDead) InterruptSelf();
            WatchRunCooldown();

            bool cancelPressed = Input.GetKeyDown(CancelKey);
            if (Health.IsDead || cancelPressed) CancelCast();
            if (cancelPressed && Health.Net != null && Health.Net.IsSpawned) Health.Net.SendCue(-1, Aim.AimPoint);
            // Prep is no-fighting, except inside a ready room, where the training dummies are.
            if (Health.IsDead || Anathema.Net.NetGame.Frozen
                || (Anathema.Net.NetGame.InPrep && !Anathema.Arena.ReadyRoom.CanTrain(gameObject))) return;

            TickWindup();

            // The in-game menu (or a click on the surrender vote) owns the mouse and keys: nothing fires underneath it.
            bool triggered = !Anathema.Net.NetGame.BlocksInput && !Anathema.Upgrades.TalentInspect.BlocksInput
                && !Anathema.Upgrades.TalentScreen.Typing && !RunLocked && !OwnKeyTaken && IsTriggered();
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
            nextUseTime = CooldownStartsOnStrike ? float.PositiveInfinity : Time.time + EffectiveCooldown / AttackSpeed;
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

            // A wind-up of no length strikes on the press's own frame, after its cue has gone out.
            TickWindup();
        }

        // True for basic attacks: their cooldown speeds up with attack speed bonuses such as Enraged. The wind-up and swing
        // are the ability's own to divide by AttackSpeed. In the arena only the Haldren, the Caelith and the Ork
        // Varkesh ever have such a bonus; in Siege everyone does.
        protected virtual bool ScalesWithAttackSpeed => KeyLabel == "LMB";

        // True for abilities with a wind-up: the cooldown only begins when the ability calls StartCooldown().
        protected virtual bool CooldownStartsOnStrike => false;

        // True from pressing the key until the strike lands, for abilities with CooldownStartsOnStrike.
        public bool IsCasting => float.IsPositiveInfinity(nextUseTime);

        // Makes the ability ready right now (e.g. another ability's payoff resets it). Does not interrupt a cast in progress.
        public virtual void ResetCooldown()
        {
            if (!IsCasting) nextUseTime = 0f;
        }

        // Takes `seconds` off the cooldown still running (e.g. a passive refunding it). Does nothing during a cast.
        public virtual void ReduceCooldown(float seconds)
        {
            if (!IsCasting && seconds > 0f && RunCooldown <= 0f) nextUseTime -= seconds;
        }

        // When each spent charge is ready again, for abilities with charges that recharge on their own.
        protected virtual float[] ChargeTimers => null;

        // A Siege upgrade: takes `seconds` off everything this ability is waiting for, spent charges included. Owner only.
        public void HastenRecharge(float seconds)
        {
            ReduceCooldown(seconds);
            if (ChargeTimers == null || seconds <= 0f) return;
            for (int i = 0; i < ChargeTimers.Length; i++) ChargeTimers[i] -= seconds;
        }

        // For abilities that hold charges: takes `seconds` off the one charge that is closest to coming back.
        protected static void ReduceNextCharge(float[] chargeReady, float seconds)
        {
            int next = -1;
            for (int i = 0; i < chargeReady.Length; i++)
                if (chargeReady[i] > Time.time && (next < 0 || chargeReady[i] < chargeReady[next])) next = i;
            if (next >= 0) chargeReady[next] -= seconds;
        }

        // A refund decided where damage is resolved (e.g. by a mark going off). The owner runs the cooldown, so the
        // server's copy of someone else's character passes it on.
        public void RefundFromAuthority(float seconds)
        {
            if (!IsReplica)
            {
                ReduceCooldown(seconds);
                return;
            }
            if (!Health.IsAuthority || Health.Net == null) return;
            Health.Net.ForwardStatusToOwner(Anathema.Net.NetPlayer.StatusKind.CooldownRefund, seconds,
                System.Array.IndexOf(GetComponents<Ability>(), this), Vector3.zero, null);
        }

        // Every spent charge is there again at once. Owner only.
        public virtual void RefillCharges()
        {
            for (int i = 0; ChargeTimers != null && i < ChargeTimers.Length; i++) ChargeTimers[i] = 0f;
        }

        protected void StartCooldown()
        {
            nextUseTime = Time.time + EffectiveCooldown / AttackSpeed;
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

        // Stop any animation, effect or window this ability has running. The cooldown is not refunded here: a wind-up
        // started with BeginWindup refunds it itself when cancelled before the strike (unless its rules keep it).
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
