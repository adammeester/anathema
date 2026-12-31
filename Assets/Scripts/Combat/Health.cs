using System;
using Anathema.Net;
using UnityEngine;

namespace Anathema.Combat
{
    public class Health : MonoBehaviour
    {
        [SerializeField] float maxHealth = 100f;
        [SerializeField] int team;

        // Battlerite-style health: damage first becomes "recoverable" (shown as black in the bar). Healing abilities
        // (Heal) can restore it. If it isn't healed for a while it decays into permanent loss (an empty, see-through
        // part of the bar), which only healing orbs (HealPermanent) can restore. At most MaxRecoverableFraction of max
        // health can be recoverable at once; damage beyond that is permanent immediately.
        // The same for everyone, so constants rather than per-prefab fields (older prefabs still carry the old serialized
        // values, which are now ignored).
        const float recoverableDecayDelay = 5f;   // seconds after the last hit before white starts decaying (was 4)
        const float recoverableDecayRate = 4f;    // white health lost to permanent loss per second (was 6)

        // Health bars are split into chunks of this much health (display only).
        public const float ChunkSize = 10f;
        // Beyond what a champion has in the arena (Siege heroes and enemies) the chunks grow, or the marks would fill the bar.
        static readonly float[] chunkSizes = { ChunkSize, 25f, 50f, 100f, 250f };
        const int MostChunks = 32;

        public static float ChunkFor(float max)
        {
            foreach (float size in chunkSizes)
                if (max <= size * MostChunks) return size;
            return max / MostChunks;
        }

        // Share of max health (bonus max health included) that can be healable at once, so tanky characters get a
        // proportionally larger pool: 175 hp -> 52, 260 hp -> 78. Large enough that a healer's burst can undo a few
        // seconds of one attacker's damage; anything beyond it is still lost for good. One value for every character
        // (a constant, not a serialized field, so no prefab or scene holds a stale copy).
        public const float MaxRecoverableFraction = 0.3f;
        public float MaxRecoverable => maxHealth * MaxRecoverableFraction + (Time.time < recoverableBonusEnd ? recoverableBonus : 0f);

        // Healable health on this character fades this many times later and slower (Bearer of Burdens). Set from the
        // upgrade mask on every copy; only the authority's decay matters.
        public float RecoverableLinger { get; set; } = 1f;

        // A short window in which this character can hold more healable health (Hallowed Ground). Authority only; the
        // larger bonus and the later end win.
        float recoverableBonus;
        float recoverableBonusEnd = float.NegativeInfinity;

        public void RaiseRecoverableCap(float bonus, float seconds)
        {
            recoverableBonus = Mathf.Max(Time.time < recoverableBonusEnd ? recoverableBonus : 0f, Mathf.Max(0f, bonus));
            recoverableBonusEnd = Mathf.Max(recoverableBonusEnd, Time.time + seconds);
        }

        NetPlayer net;
        float lastDamageTime = float.NegativeInfinity;

        public float Max => maxHealth;
        public float Current { get; private set; }
        // The white, healable part sitting just above Current.
        public float Recoverable { get; private set; }
        public float RecoverableNormalized => maxHealth > 0f ? Recoverable / maxHealth : 0f;
        // Health lost for good (only orbs can bring it back).
        public float PermanentLoss => Mathf.Max(0f, maxHealth - Current - Recoverable);
        public float Normalized => maxHealth > 0f ? Current / maxHealth : 0f;
        public int Team => team;
        // Post-round damage report: totals since the last reset (owner/offline only; NetPlayer syncs them to the opponent).
        public float RoundDamageTaken { get; private set; }
        public float RoundHealed { get; private set; }
        public bool IsDead => Current <= 0f;

        // Armour from Endurance upgrades: the fraction of every hit (damage over time included) that is shrugged off.
        // Attacks with `pierce` ignore that share of it. Capped so nothing becomes immune.
        public const float MaxArmor = 0.6f;
        float armor;
        public float Armor
        {
            get => armor;
            set => armor = Mathf.Clamp(value, 0f, MaxArmor);
        }

        // Crowd control (stun, silence, root, panic, maim, slow) lasts this much as long on this character (Unstoppable).
        public float CrowdControlScale { get; set; } = 1f;

        public static float CrowdControlScaleOf(GameObject target)
        {
            return target != null && target.TryGetComponent(out Health h) ? h.CrowdControlScale : 1f;
        }

        // A short burst of extra armour (Feel No Pain), on top of the permanent kind.
        float tempArmor;
        float tempArmorEnd;

        public void GrantTemporaryArmor(float fraction, float seconds)
        {
            tempArmor = Mathf.Max(Time.time < tempArmorEnd ? tempArmor : 0f, fraction);
            tempArmorEnd = Mathf.Max(tempArmorEnd, Time.time + seconds);
        }

        // A window in which healing received (Heal; orbs are unaffected) is cut by a share (WispBurn's burst).
        // Authority only; the stronger share and the later end win.
        float healCut;
        float healCutEnd = float.NegativeInfinity;

        public void CutHealing(float share, float seconds)
        {
            healCut = Mathf.Clamp01(Mathf.Max(Time.time < healCutEnd ? healCut : 0f, share));
            healCutEnd = Mathf.Max(healCutEnd, Time.time + seconds);
        }

        public float HealingMultiplier => Time.time < healCutEnd ? 1f - healCut : 1f;

        // A window in which this character takes extra damage from every source (RubyVerdict). Authority only; the
        // stronger share and the later end win.
        float exposed;
        float exposedEnd = float.NegativeInfinity;

        public void Expose(float extraFraction, float seconds)
        {
            exposed = Mathf.Max(Time.time < exposedEnd ? exposed : 0f, Mathf.Max(0f, extraFraction));
            exposedEnd = Mathf.Max(exposedEnd, Time.time + seconds);
        }

        public float ExposedMultiplier => Time.time < exposedEnd ? 1f + exposed : 1f;

        // ClearSkies: lifts any healing cut and extra damage taken (RubyVerdict, Holy Pyre, WispBurn...). Authority only.
        public void ClearAfflictions()
        {
            healCutEnd = float.NegativeInfinity;
            exposedEnd = float.NegativeInfinity;
        }

        // Armour held by a passive that keeps refreshing it (Ilyra's Faith). Unlike GrantTemporaryArmor each
        // refresh replaces the value, so it can fall as well as rise; it lapses if the refreshes stop. Authority only.
        float heldArmor;
        float heldArmorEnd = float.NegativeInfinity;

        public void HoldArmor(float fraction, float seconds)
        {
            heldArmor = Mathf.Clamp(fraction, 0f, MaxArmor);
            heldArmorEnd = Time.time + seconds;
        }

        public float EffectiveArmor => Mathf.Min(MaxArmor, armor + (Time.time < tempArmorEnd ? tempArmor : 0f)
                                                           + (Time.time < heldArmorEnd ? heldArmor : 0f));

        // Extra resistance to area damage and damage over time only (Disgustingly Resilient), on top of armour.
        float areaResistance;
        public float AreaResistance
        {
            get => areaResistance;
            set => areaResistance = Mathf.Clamp(value, 0f, MaxArmor);
        }

        // A short window in which damage over time is reduced (Field Triage). Authority only; refreshed while it lasts.
        float dotWardFraction;
        float dotWardEnd;

        public void GrantDotWard(float fraction, float seconds)
        {
            dotWardFraction = Mathf.Max(Time.time < dotWardEnd ? dotWardFraction : 0f, Mathf.Clamp01(fraction));
            dotWardEnd = Mathf.Max(dotWardEnd, Time.time + seconds);
        }

        // What the last hit resolved here was (set just before Damaged is raised), so listeners can tell an attack from
        // area damage or a damage-over-time tick.
        public bool LastHitAoe { get; private set; }
        public bool LastHitDot { get; private set; }

        // Martyr's Resolve (Paladin Order): once per round a lethal hit is survived at 1 health, followed by brief immunity.
        public const float LastStandSeconds = 2f;
        public bool LastStand { get; set; }
        bool lastStandUsed;
        float lastStandUntil = float.NegativeInfinity;

        // Siege has no rounds to give it back, so an item that grants it decides when (SiegeTrinkets).
        public bool LastStandSpent => lastStandUsed;
        public bool LastStandRunning => Time.time < lastStandUntil; // the moment of immunity after it
        public void RenewLastStand() => lastStandUsed = false;

        // Sloughing Flesh (Morcant): once per round a lethal hit is offered to this handler (given the hit's
        // source); returning true leaves the character at 1 health, with no immunity. Authority only.
        public Func<GameObject, bool> LethalSave;
        bool lethalSaveUsed;

        // Extra maximum health from upgrades. Set absolutely (not added), so re-applying it is harmless.
        float bonusMaxHealth;

        // Online play: the owning machine is authoritative for this character. Everywhere else it is a "replica":
        // it follows synced state and only replays the owner's ability visuals (no damage, no input).
        public NetPlayer Net => net;
        public bool IsReplica => net != null && net.IsSpawned && !net.IsOwner;
        public bool IsMine => !IsReplica;

        // The machine whose copy of this character is the truth for health, shields and damage: the server (dedicated
        // or host) when online, this machine otherwise. Everywhere else the numbers are copied from the server.
        // (Movement, aim and the enforcement of stuns and roots stay with the owner: see IsReplica.)
        public bool IsAuthority => StrikeRelay == null && (net == null || !net.IsSpawned || net.IsServer);

        // A neutral object rather than a character (the arena's charge orb): only a character's attacks hurt it (no
        // gas, bleeds or burns), status effects never take hold, it cannot be shoved or healed, and none of its
        // lost health is healable.
        public bool Structure { get; set; }

        // Set on a client's copy of a server-owned object that has no NetPlayer (the charge orb): this copy is then
        // not the authority, and attacks on it are handed to this to pass on to the server.
        public Action<Hit, GameObject, Action<bool>> StrikeRelay;

        // Set alongside StrikeRelay on a client's copy of a server-owned enemy (Siege): status effects this machine lays on it
        // directly, rather than riding on a hit, are passed on to the server. Receives (kind, a, b, direction).
        public Action<NetPlayer.StatusKind, float, float, Vector3> StatusRelay;

        // Scales every hit taken here, area damage and damage over time included, by who dealt it (Siege: run upgrades and
        // PvE tuning). Authority only; null outside that mode. Receives the source, which may be null.
        public Func<GameObject, float> DamageScale;
        // Set round damage that was already scaled when it was dealt, and only lands now (the Varkesh's Ravenous Scales).
        [NonSerialized] public bool DamageAlreadyScaled; // only true for a moment, so it has no place in the prefabs

        // True while a hit from a basic attack is being resolved here, for DamageScale. Damage over time never counts as one.
        public bool ResolvingBasic { get; private set; }

        // Scales every heal that reaches this character (Heal; orbs are unaffected) by who gave it (Siege: levels and
        // equipment). Authority only; null outside that mode. Receives the source, which may be null.
        public Func<GameObject, float> HealScale;

        // How much each point of any shield on this character soaks up, the Torvald's raised slabshield included (Siege:
        // shields keep pace with levels). The same on every copy.
        public float ShieldScale { get; set; } = 1f;

        // Structures only (the charge orb): when above zero, every landed hit costs exactly this much, whoever lands it
        // and however hard it hits, so breaking it is a matter of hits landed rather than damage dealt.
        public float FixedHitDamage { get; set; }

        // Structures only: asked (with the attacker) before a hit lands; false turns the hit away. The charge orb uses
        // it for a short per-attacker lockout so beams and volleys can't land a burst of hits at once.
        public Func<GameObject, bool> HitGate;

        // Lets an ability (e.g. a counter) rewrite or negate incoming damage. Receives (amount, source); returns the new amount.
        public Func<float, GameObject, float> DamageModifier;

        // A shield: soaks up incoming damage (AoE and damage over time included, unlike DamageModifier) and returns
        // whatever is left over to go through to health. Receives (amount, source).
        public Func<float, GameObject, float> Absorber;

        // A second, independent shield slot (e.g. Vael's teleport shield) so it never fights over `Absorber`
        // with an ability shield. It soaks first; whatever it leaves goes on to `Absorber`.
        public Func<float, GameObject, float> BonusAbsorber;

        // A third shield slot for a short generic barrier (see Barrier: Overdose, Chitinous Wings). It soaks first.
        public Func<float, GameObject, float> BarrierAbsorber;

        // A fourth shield slot for a status effect's own shell (Petrified's dust-glass). It soaks before every other.
        public Func<float, GameObject, float> StatusAbsorber;

        // Each passes part of every hit (after armour, before shields) to someone else, in the order added. Receives
        // (amount, source); returns the amount this character still takes. Added by Ilyra's Heartstring
        // and LastLight on allies; runs on the authority. `first`: ahead of the others, for one that has to see the whole hit.
        readonly System.Collections.Generic.List<Func<float, GameObject, float>> damageSharers =
            new System.Collections.Generic.List<Func<float, GameObject, float>>();

        public void AddDamageSharer(Func<float, GameObject, float> sharer, bool first = false)
        {
            if (sharer != null && !damageSharers.Contains(sharer)) damageSharers.Insert(first ? 0 : damageSharers.Count, sharer);
        }

        public void RemoveDamageSharer(Func<float, GameObject, float> sharer) => damageSharers.Remove(sharer);

        // I-frames: while set, nothing hurts this character (including AoE, gas and bleeds, which skip DamageModifier).
        public bool Invulnerable { get; set; }

        public event Action<Health, float, GameObject> Damaged;
        public event Action<Health, GameObject> Died;
        // Raised on the victim's machine with the health actually lost (after modifiers/absorbs), for damage-report credit.
        public event Action<float, GameObject> DamageTaken;
        // Raised on the authority for every victim, with the health actually lost and the source: lets an attacker's
        // own passive react to the damage it deals where that damage is resolved (Varkesh's Ravenous Scales).
        public static event Action<Health, float, GameObject> DamageResolved;

        void Awake()
        {
            net = GetComponent<NetPlayer>();
            Current = maxHealth;
        }

        public void SetTeam(int teamId)
        {
            team = teamId;
        }

        public void Configure(float max, int teamId)
        {
            maxHealth = max;
            team = teamId;
            Current = max;
            Recoverable = 0f;
        }

        void Update()
        {
            // Authority only; everyone else copies the server's numbers.
            if (!IsAuthority || Recoverable <= 0f || IsDead) return;
            float linger = Mathf.Max(0.01f, RecoverableLinger);
            if (Time.time - lastDamageTime < recoverableDecayDelay * linger) return;
            Recoverable = Mathf.Max(0f, Recoverable - recoverableDecayRate / linger * Time.deltaTime);
            // When a raised cap runs out, anything above the normal cap is lost for good.
            Recoverable = Mathf.Min(Recoverable, MaxRecoverable);
        }

        public void SetBonusMaxHealth(float bonus)
        {
            float delta = bonus - bonusMaxHealth;
            if (Mathf.Approximately(delta, 0f)) return;

            bonusMaxHealth = bonus;
            maxHealth += delta;
            // Gaining max health also grants that much current health; a fighter who is down stays down.
            if (!IsDead) Current = Mathf.Clamp(Current + delta, 1f, maxHealth);
        }

        // Extra maximum health from a Siege run's levels and equipment, kept apart from the upgrades' so neither overwrites
        // the other. Set on every copy.
        float runMaxHealth;

        public void SetRunMaxHealth(float bonus, float notGranted = 0f)
        {
            float delta = bonus - runMaxHealth;
            if (Mathf.Approximately(delta, 0f)) return;

            runMaxHealth = bonus;
            maxHealth += delta;
            if (IsDead) return;
            Current = Mathf.Clamp(Current + Mathf.Max(0f, delta - notGranted), 1f, maxHealth);
            Recoverable = Mathf.Clamp(Recoverable, 0f, maxHealth - Current);
        }

        // Entry point for everything that hurts a character. Online it decides where the damage is actually applied.
        // `pierce` (0-1) is the share of the victim's armour this hit ignores; `shieldBreak` multiplies how much of a
        // shield (Absorber) the hit uses up (1.5 = it burns through shields 50% faster).
        // `dot` marks a damage-over-time tick (bleed, burn, gas, plague): it never breaks panic.
        // Server-side damage that is not an attack: bleed and burn ticks, the gas. Only the authority applies it; every
        // other machine ignores it (its copy of the effect is visual only). Attacks use Strike.
        public bool TakeDamage(float amount, GameObject source, bool aoe = false, float pierce = 0f, float shieldBreak = 1f, bool dot = false)
        {
            if (IsDead || amount <= 0f || !IsAuthority) return false;
            // Set off by a basic attack or not, this is damage of its own (see ResolvingBasic).
            bool basicBefore = ResolvingBasic;
            ResolvingBasic = false;
            try { return ApplyDamageLocal(amount, source, aoe, pierce, shieldBreak, dot); }
            finally { ResolvingBasic = basicBefore; }
        }

        // The way an attack hurts someone: damage and its status effects as one unit. `onResult` (optional) is told
        // whether the hit actually landed (false if it was countered, dodged, blocked or illegal), for hit markers and
        // energy gain. On the authority (the server, or offline) it is resolved straight away; anywhere else it is sent
        // to the server, which validates and resolves it against its own copy of the target.
        // `trusted`: the server's own effects (e.g. a ward's rupture) whose source is another player's character.
        public void Strike(Hit hit, GameObject source, Action<bool> onResult = null, bool trusted = false)
        {
            if (IsDead || hit.Damage <= 0f)
            {
                onResult?.Invoke(false);
                return;
            }

            // Another player's character only replays visuals on this machine (its projectiles fly here too); the real
            // hit comes from that player's own machine.
            if (!trusted && NetPlayer.IsReplicaObject(source)) return;

            // Hitting a structure (the charge orb) builds no energy: the attacker's on-hit gains all run inside this
            // callback, so they are switched off while it runs. Only the kill pays out (see ChargeOrb).
            if (Structure && onResult != null)
            {
                Action<bool> inner = onResult;
                onResult = landed =>
                {
                    Energy.Suppressed++;
                    try { inner(landed); }
                    finally { Energy.Suppressed--; }
                };
            }

            // Siege: the attacker's energy needs to know which enemy is paying (see Energy.SetRunRules).
            if (onResult != null && source != null && source.TryGetComponent(out Energy earner) && earner.InRun)
            {
                Action<bool> inner = onResult;
                onResult = landed =>
                {
                    Health before = Energy.HitTarget;
                    Energy.HitTarget = this;
                    try { inner(landed); }
                    finally { Energy.HitTarget = before; }
                };
            }

            if (!IsAuthority)
            {
                // Environmental damage (gas) is the server's business.
                if (source != null && !source.TryGetComponent(out NetPlayer _)) return;
                if (StrikeRelay != null) StrikeRelay(hit, source, onResult);
                else net.SendHit(hit, source, onResult);
                return;
            }

            // Resolved on its own line: inside onResult?.Invoke(...) it would be skipped whenever there is no callback.
            bool applied = ApplyHitLocal(hit, source);
            onResult?.Invoke(applied);
        }

        // On the authority: resolve the damage (counters, shields, armour...), then apply the riders if it landed and
        // left the victim standing.
        public bool ApplyHitLocal(Hit hit, GameObject source)
        {
            float currentBefore = Current;
            float recoverableBefore = Recoverable;
            bool savesBefore = lastStandUsed || lethalSaveUsed;

            // Put back afterwards: a hit can set off another one while it is being resolved.
            bool basicBefore = ResolvingBasic;
            ResolvingBasic = hit.Basic && !hit.Dot;
            bool landed;
            try { landed = ApplyDamageLocal(hit.Damage, source, hit.Aoe, hit.Pierce, hit.ShieldBreak, hit.Dot); }
            finally { ResolvingBasic = basicBefore; }
            if (!landed) return false;
            // A landed hit from whoever lit this character's wispfire sets it off (before this hit's own riders, so the
            // hit that lights it doesn't burst it).
            if (!IsDead && !hit.Dot) WispBurn.OnStruck(gameObject, source);
            if (!IsDead && !Structure) hit.ApplyRiders(gameObject, source);

            // A hit that killed or spent a last stand is final; anything else can still be taken back for a moment.
            if (!IsDead && (lastStandUsed || lethalSaveUsed) == savesBefore)
                LogGraceHit(hit, source, currentBefore - Current, Recoverable - recoverableBefore);
            return true;
        }

        // --- Defender's grace (Net.DefenderGrace) -----------------------------------------------------------------
        // The server's copy of a remote player keeps the hits it resolved for a moment, so a counter or escape whose
        // press arrives just after one can take it back.

        // Server, while another player's hit is being resolved: when it really landed, on the server's clock (NaN for
        // anything else, which is treated as landing now). Set by NetPlayer around ApplyHitLocal.
        public float IncomingImpact { get; set; } = float.NaN;

        // Server: when this character's owner really pressed their latest defensive ability (counter, escape), on the
        // server's clock.
        public float ProtectedSince { get; set; } = float.NegativeInfinity;

        // True while resolving a hit that landed before the defensive press that raised this character's guard or
        // i-frames: that defence wasn't up yet, so the hit gets through it.
        public bool HitBeatsProtection =>
            !float.IsNaN(IncomingImpact)
            && Time.time - ProtectedSince <= DefenderGrace.RaceSeconds
            && IncomingImpact < ProtectedSince - DefenderGrace.Slack;

        struct GraceHit
        {
            public float Time;
            // The latest press time (server clock) that still beats this hit: when it really landed, plus the jitter
            // slack.
            public float Deadline;
            public Hit Hit;
            public GameObject Source;
            public float Dealt;
            public float RecoverableGain;
        }

        readonly System.Collections.Generic.List<GraceHit> graceLog = new System.Collections.Generic.List<GraceHit>();

        bool LogsGraceHits => net != null && net.IsSpawned && net.IsServer && !net.IsOwner && !Structure;

        void LogGraceHit(Hit hit, GameObject source, float dealt, float recoverableGain)
        {
            if (hit.Dot || !LogsGraceHits) return;
            graceLog.RemoveAll(g => Time.time - g.Time > DefenderGrace.LogSeconds);
            float landed = float.IsNaN(IncomingImpact) ? Time.time : IncomingImpact;
            graceLog.Add(new GraceHit
            {
                Time = Time.time, Deadline = landed + DefenderGrace.Slack, Hit = hit, Source = source,
                Dealt = Mathf.Max(0f, dealt), RecoverableGain = Mathf.Max(0f, recoverableGain)
            });
        }

        // Server: takes back logged hits that `pressTime` (when the defender really pressed, server clock) beat and that
        // `covers` accepts, oldest first, at most `maxHits` of them. Health and the recoverable (white) health they added
        // are returned, `refunded` is told each hit's source and damage (for the damage credit), and the hits' control
        // effects are returned as a mask for the caller to strip. Returns how many hits were taken back; `lastAttacker`
        // is the source of the last one.
        public int UndoGraceHits(float pressTime, Func<Hit, bool> covers, int maxHits, Action<GameObject, float> refunded,
                                 out int controlMask, out GameObject lastAttacker)
        {
            controlMask = 0;
            lastAttacker = null;
            if (IsDead)
            {
                graceLog.Clear();
                return 0;
            }

            int undone = 0;
            for (int i = 0; i < graceLog.Count && undone < maxHits; i++)
            {
                GraceHit g = graceLog[i];
                if (g.Deadline < pressTime || !covers(g.Hit)) continue;
                graceLog.RemoveAt(i--);

                Current = Mathf.Min(maxHealth, Current + g.Dealt);
                RoundDamageTaken = Mathf.Max(0f, RoundDamageTaken - g.Dealt);
                Recoverable = Mathf.Clamp(Recoverable - g.RecoverableGain, 0f, maxHealth - Current);
                if (g.Dealt > 0f) refunded?.Invoke(g.Source, g.Dealt);

                controlMask |= DefenderGrace.ControlMask(g.Hit);
                lastAttacker = g.Source;
                undone++;
            }

            // A control effect also carried by a hit that stands (a counter takes back only one) stays.
            foreach (GraceHit kept in graceLog)
                if (kept.Deadline >= pressTime) controlMask &= ~DefenderGrace.ControlMask(kept.Hit);
            return undone;
        }

        // A single non-DoT hit that costs at least this share of max health snaps the victim out of panic.
        public const float PanicBreakFraction = 0.05f;

        // Applies damage to this machine's copy (counters and other modifiers run here). Authority only.
        public bool ApplyDamageLocal(float amount, GameObject source, bool aoe = false, float pierce = 0f, float shieldBreak = 1f, bool dot = false)
        {
            // I-frames stop everything except a hit that really landed before the press that raised them.
            if (IsDead || (Invulnerable && !HitBeatsProtection) || Time.time < lastStandUntil || amount <= 0f || NetGame.Frozen) return false;
            if (Structure && (dot || source == null || !source.TryGetComponent(out Health _))) return false;

            if (Structure && FixedHitDamage > 0f)
            {
                // Every hit counts the same: no modifiers, armour or shields.
                if (HitGate != null && !HitGate(source)) return false;
                amount = FixedHitDamage;
            }
            else
            {
                if (!aoe && DamageModifier != null) amount = DamageModifier(amount, source);
                if (amount <= 0f) return false;

                amount *= Irradiated.DamageMultiplier(gameObject); // Rad-Saturation: more damage from every source
                amount *= ExposedMultiplier;                       // RubyVerdict: likewise
                if (DamageScale != null && !DamageAlreadyScaled) amount *= Mathf.Max(0f, DamageScale(source));
                if (amount <= 0f) return false;

                pierce = Mathf.Clamp01(pierce);
                float armour = EffectiveArmor;
                if (armour > 0f) amount *= 1f - armour * (1f - pierce);
                if ((aoe || dot) && areaResistance > 0f) amount *= 1f - areaResistance;
                if (dot && Time.time < dotWardEnd) amount *= 1f - dotWardFraction;

                // Shares of the hit carried by someone else (the Ilyra); each returns what is left for this one.
                for (int i = 0; i < damageSharers.Count && amount > 0f; i++) amount = damageSharers[i](amount, source);
                if (amount <= 0f) return true;

                // A fully absorbed hit still counts as landing (the attacker gets their energy) but doesn't touch health.
                // A shield-breaking hit uses up the shield faster: the shield sees the hit scaled up, and whatever it could
                // not absorb is scaled back down before it reaches health.
                if (StatusAbsorber != null || BarrierAbsorber != null || BonusAbsorber != null || Absorber != null)
                {
                    float breaker = Mathf.Max(1f, shieldBreak);
                    float soak = Mathf.Max(0.01f, ShieldScale);
                    amount *= breaker / soak;
                    if (StatusAbsorber != null) amount = StatusAbsorber(amount, source);
                    if (amount > 0f && BarrierAbsorber != null) amount = BarrierAbsorber(amount, source);
                    if (amount > 0f && BonusAbsorber != null) amount = BonusAbsorber(amount, source);
                    if (amount > 0f && Absorber != null) amount = Absorber(amount, source);
                    amount *= soak / breaker;
                    if (amount <= 0f) return true;
                }
            }

            float dealt = Mathf.Min(amount, Current);
            if (amount >= Current && !lethalSaveUsed && LethalSave != null && LethalSave(source))
            {
                dealt = Mathf.Max(0f, Current - 1f);
                lethalSaveUsed = true;
            }
            else if (LastStand && !lastStandUsed && amount >= Current)
            {
                // Martyr's Resolve: the first lethal hit each round leaves one health and a moment of immunity.
                dealt = Mathf.Max(0f, Current - 1f);
                lastStandUsed = true;
                lastStandUntil = Time.time + LastStandSeconds;
            }
            Current -= dealt;
            RoundDamageTaken += dealt;
            DamageTaken?.Invoke(dealt, source);
            DamageResolved?.Invoke(this, dealt, source);
            // Only so much damage can ever be healed back; anything beyond that is lost for good (orbs only).
            Recoverable = Structure ? 0f : Mathf.Min(Recoverable + dealt, maxHealth - Current, MaxRecoverable);
            lastDamageTime = Time.time;
            if (Current <= 0f) Recoverable = 0f;
            if (!dot && dealt >= maxHealth * PanicBreakFraction) Panicked.Cancel(gameObject);

            LastHitAoe = aoe;
            LastHitDot = dot;
            Damaged?.Invoke(this, amount, source);
            if (Current <= 0f) Died?.Invoke(this, source);
            return true;
        }

        // Every machine but the authority copies the server's health; a drop to zero still raises Died so local hooks
        // (hiding, cancelling abilities) run.
        public void SyncFromNetwork(float value, float recoverable, float damageTaken, float healed)
        {
            bool wasDead = IsDead;
            Current = Mathf.Clamp(value, 0f, maxHealth);
            Recoverable = Mathf.Clamp(recoverable, 0f, maxHealth - Current);
            RoundDamageTaken = damageTaken;
            RoundHealed = healed;
            if (!wasDead && IsDead) Died?.Invoke(this, null);
        }

        // Raised on the authority with the health actually restored, for the damage report's healing credit.
        public event Action<float, GameObject> Healed;

        // Raised on the authority for every heal that reaches a living character: (target, amount asked for, amount
        // actually restored, healer). The difference is overhealing (e.g. Overdose turns it into a barrier).
        public static event Action<Health, float, float, GameObject> HealResolved;

        // Healing abilities: restores recoverable (white) health only. Returns how much was actually healed (0 when
        // the heal had to be sent to the server, which applies and credits it). `source` is the healer, for credit.
        // `share`: the amount is a share of maximum health, or of health already lost or damage already dealt. Whatever
        // HealScale stands for has raised those numbers, so it leaves such a heal alone.
        public float Heal(float amount, GameObject source = null, bool share = false)
        {
            if (IsDead || Structure || amount <= 0f) return 0f;
            if (!IsAuthority)
            {
                net.SendHeal(amount, false, source, share);
                return 0f;
            }

            // A healing cut (WispBurn's burst) sours healing (orbs, below, are unaffected).
            amount *= HealingMultiplier;
            if (HealScale != null && !share) amount *= Mathf.Max(0f, HealScale(source));
            float healed = Mathf.Min(amount, Recoverable);
            Current += healed;
            Recoverable -= healed;
            RoundHealed += healed;
            if (healed > 0f) Healed?.Invoke(healed, source);
            HealResolved?.Invoke(this, amount, healed, source);
            return healed;
        }

        // A character paying for an ability with their own health (Caelith's Lifethread). Not an
        // attack: no counter, shield, armour or sharer sees it, and it can never take them below 1 health. What is paid
        // stays healable (lifesteal can win it back) and the healable part only starts to fade as after a hit.
        // Returns how much was paid here (0 when sent to the server, which applies it).
        public float Sacrifice(float amount)
        {
            if (IsDead || Structure || amount <= 0f) return 0f;
            if (!IsAuthority)
            {
                net.SendSacrifice(amount);
                return 0f;
            }

            float paid = Mathf.Min(amount, Current - 1f);
            if (paid <= 0f) return 0f;
            Current -= paid;
            Recoverable = Mathf.Min(Recoverable + paid, maxHealth - Current, MaxRecoverable);
            lastDamageTime = Time.time;
            return paid;
        }

        // Healing orbs: restore any lost health. Permanently lost health goes first (nothing else can restore it),
        // then the healable (black) part. Returns how much was actually healed (0 when sent to the server).
        public float HealPermanent(float amount, GameObject source = null)
        {
            if (IsDead || Structure || amount <= 0f) return 0f;
            if (!IsAuthority)
            {
                net.SendHeal(amount, true, source);
                return 0f;
            }

            float healed = Mathf.Min(amount, maxHealth - Current);
            float permanent = PermanentLoss;
            Current += healed;
            RoundHealed += healed;
            // Whatever the orb healed beyond the permanent loss came out of the healable part.
            Recoverable = Mathf.Max(0f, Recoverable - Mathf.Max(0f, healed - permanent));
            if (healed > 0f) Healed?.Invoke(healed, source);
            return healed;
        }

        // Training ally only: sets the character to full health minus `healable`, all of it healable (white), as if just
        // hit. Bypasses shields, armour and hit hooks so a barrier you put on it isn't eaten. Authority only.
        public void TrainingWound(float healable)
        {
            if (IsDead || !IsAuthority) return;
            healable = Mathf.Clamp(healable, 0f, Mathf.Min(MaxRecoverable, maxHealth - 1f));
            Current = maxHealth - healable;
            Recoverable = healable;
            lastDamageTime = Time.time;
        }

        public void ResetHealth()
        {
            RoundDamageTaken = 0f;
            RoundHealed = 0f;
            Current = maxHealth;
            Recoverable = 0f;
            lastStandUsed = false;
            lethalSaveUsed = false;
            healCutEnd = float.NegativeInfinity;
            lastStandUntil = float.NegativeInfinity;
            graceLog.Clear();
        }
    }
}
