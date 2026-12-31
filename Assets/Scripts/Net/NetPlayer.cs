using System.Collections.Generic;
using Anathema.Abilities;
using Anathema.Abilities.Morcant;
using Anathema.CameraRig;
using Anathema.Combat;
using Anathema.Player;
using Anathema.Upgrades;
using Unity.Netcode;
using UnityEngine;

namespace Anathema.Net
{
    // Network side of a player character. Two kinds of authority:
    //   - The owning machine runs input, movement, aim and abilities, enforces control effects (stun, root...) and
    //     publishes position/aim. Every other machine shows a "replica" that follows it and replays its ability visuals.
    //   - The server owns combat state: it resolves every hit and heal against its own copy (counters, shields, armour,
    //     last stand), holds health, wards, bleeds and burns, decides deaths and credit, and publishes the results.
    //     Clients only send what they did (SendHit, SendHeal, SendStatus) and draw what the server says.
    [RequireComponent(typeof(Health))]
    public class NetPlayer : NetworkBehaviour
    {
        public enum StatusKind
        {
            Stun,
            Silence,
            TendonCut,
            Knockback,
            Root,
            Bleed,
            Heal,
            Panic,
            Ward,
            Slow,
            Burn,
            PanicBreak, // server -> owner: a solid hit snapped them out of panic
            Enrage,     // server -> owner: e.g. Defiant Roar, decided where the damage is resolved
            Barrier,    // a short damage-soaking barrier (a = amount, b = seconds, direction.x = cap), held by the server
            Cleanse,    // wash off bleeds and burns, dull other damage over time (a = reduction, b = seconds), on the server
            Poison,     // stacking toxin (a = damage per second per stack, b = seconds, direction.x = stacks), held by the server
            WispBurn,   // Neth's burst-on-hit burn (a = damage per second, b = seconds), held by the server
            Armor,      // short extra armour (a = fraction, b = seconds), e.g. Hive Shell, held by the server
            Leech,      // Leech Draught's mark on a festering enemy (a = seconds), held by the server
            Irradiated, // Rad-Saturation's mark: takes more damage (a = extra fraction, b = seconds); a hit rider, held where damage resolves
            FaithArmor, // Ilyra's Faith reduction on herself (a = fraction, b = seconds), replaced on every refresh, held by the server
            HealCut,    // less healing received (a = share cut, b = seconds), e.g. Holy Pyre; a hit rider, held where damage resolves
            AllyHaul,   // a teammate dragged by Torvald's Iron Hook: a knockback (a = distance, b = seconds) allowed on allies
            HourglassMark,      // Sahar's time bomb (a = damage, b = seconds), held by the server
            HourglassBurst, // sets off a Curse of the Hourglass now, held by the server
            Mending,        // Sahar's delayed heal on a teammate (a = amount, b = seconds), held by the server
            MendingBloom,   // a Mending heals now, held by the server
            Petrify,        // encased in dust-glass (a = seconds, b = shield, direction.x = delay): a control effect like a stun
            PetrifyBreak,   // server -> owner: the dust-glass shell broke
            Timeslip,       // a teammate pulled out of time by Stolen Hour (a = seconds, b = range, direction = Timeslipped.Arrival)
            Purge,          // ClearSkies: strip every crowd control and debuff; held by the server, which tells the owner too
            CasketCarry,    // pinned to a sliding Hoarfrost casket (a = distance, b = seconds, direction); server -> owner only
            HeartstoneGain,      // server -> owner: Caelith's Spilled Blood (a = Heartstone), decided where his damage is resolved
            CooldownRefund, // server -> owner: time off a cooldown (a = seconds, b = ability index), decided where damage is resolved
            Haste           // a teammate moves faster (a = seconds, at Hasted's standard speed); held by the owner, passed on by the server
        }

        public static readonly List<NetPlayer> All = new List<NetPlayer>();
        public static NetPlayer Local { get; private set; }

        const float SnapDistance = 5f;
        const float PositionSharpness = 22f;
        const float AimSharpness = 30f;

        // Health is the server's: it resolves every hit and heal against its own copy and publishes the result here.
        readonly NetworkVariable<float> netHealth = new NetworkVariable<float>(100f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        readonly NetworkVariable<float> netRecoverable = new NetworkVariable<float>(0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        readonly NetworkVariable<float> netDamageTaken = new NetworkVariable<float>(0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        readonly NetworkVariable<float> netHealed = new NetworkVariable<float>(0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        // Credit for the report: written by the server as it resolves damage and healing.
        readonly NetworkVariable<float> netDamageDealt = new NetworkVariable<float>(0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        readonly NetworkVariable<float> netHealingDone = new NetworkVariable<float>(0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        // Position is the server's: it moves every character from its owner's input (see PlayerMovement).
        readonly NetworkVariable<Vector3> netPosition = new NetworkVariable<Vector3>(Vector3.zero, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        readonly NetworkVariable<Vector3> netAim = new NetworkVariable<Vector3>(Vector3.zero, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        readonly NetworkVariable<int> slot = new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        readonly NetworkVariable<int> kills = new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        // Team id (1-based, matches Health.Team). Free-for-all gives every seat its own team.
        readonly NetworkVariable<int> team = new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        // Talents. The mask is the build this fighter is playing, written by the server as a round starts: every client can
        // read it, so a build that is locked in but not yet revealed never goes in here. The flag only says that the player
        // has locked in for the round being prepared.
        readonly NetworkVariable<int> netUpgradeMask = new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        readonly NetworkVariable<bool> netTalentsLocked = new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        // Attack speed bonus from the HuntingFury passive (owner machine). Synced so replicas replay swings at the same speed.
        readonly NetworkVariable<float> netHuntingFuryAttackBonus = new NetworkVariable<float>(0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        // HuntingFury display state (see HuntingFury.NetState), so every client can draw the dots and rune.
        readonly NetworkVariable<int> netHuntingFuryState = new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        // Energy (whole points) so teammates' frames can show it.
        readonly NetworkVariable<float> netEnergy = new NetworkVariable<float>(0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        // Control effects (root, panic, stun...) are enforced on the machine that moves the character, so the owner
        // publishes which ones are up and replicas draw visual-only copies (see SyncStatusFx).
        const int FxRoot = 2, FxPanic = 4, FxCharged = 8, FxEnraged = 16, FxStun = 32, FxEmpowered = 64, FxStealth = 128, FxFaded = 256, FxHasted = 512,
                  FxPetrify = 1024, FxTimeslip = 2048, FxPrimed = 4096;
        readonly NetworkVariable<int> netStatusFx = new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        int appliedStatusFx;

        // Effects that do their work on the server's copy (the ward's absorbing, bleed and burn damage) are published
        // by the server; every other machine, the owner included, draws visual-only copies (see SyncServerFx).
        const int ServerFxWard = 1, ServerFxBleed = 2, ServerFxBurn = 4, ServerFxBarrier = 8, ServerFxPoison = 16, ServerFxWispBurn = 32,
                  ServerFxHourglass = 64, ServerFxMending = 128;
        readonly NetworkVariable<int> netServerFx = new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        int appliedServerFx;

        // The Curse of the Hourglass's countdown (server time it bursts, its full length, who laid it), so the Sahar
        // who laid it can draw its timer bar on their own screen (see HourglassMark).
        readonly NetworkVariable<double> netHourglassBurstAt = new NetworkVariable<double>(0d, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        readonly NetworkVariable<float> netHourglassDuration = new NetworkVariable<float>(0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        readonly NetworkVariable<ulong> netHourglassSource = new NetworkVariable<ulong>(0UL, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        // Varkesh's Pain pool (Ravenous Scales), held where his damage is resolved, so every screen can draw it.
        readonly NetworkVariable<float> netPain = new NetworkVariable<float>(0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        Anathema.Abilities.Varkesh.RavenousScales pain;
        bool painLooked;

        Anathema.Abilities.Varkesh.RavenousScales Pain
        {
            get
            {
                if (!painLooked) { painLooked = true; pain = GetComponent<Anathema.Abilities.Varkesh.RavenousScales>(); }
                return pain;
            }
        }

        void PublishHourglassTimer()
        {
            if (!HourglassMark.TryGetTimer(gameObject, out float left, out float total, out GameObject laidBy)) return;
            double burstAt = NetworkManager.ServerTime.Time + left;
            if (System.Math.Abs(netHourglassBurstAt.Value - burstAt) > 0.05d) netHourglassBurstAt.Value = burstAt;
            if (!Mathf.Approximately(netHourglassDuration.Value, total)) netHourglassDuration.Value = total;
            ulong id = laidBy != null && laidBy.TryGetComponent(out NetworkObject no) && no.IsSpawned ? no.NetworkObjectId : 0UL;
            if (netHourglassSource.Value != id) netHourglassSource.Value = id;
        }

        void FollowHourglassTimer()
        {
            if (!TryGetComponent(out HourglassMark mark) || netHourglassDuration.Value <= 0f) return;
            GameObject laidBy = null;
            if (netHourglassSource.Value != 0UL && NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(netHourglassSource.Value, out NetworkObject no))
                laidBy = no.gameObject;
            float left = Mathf.Max(0f, (float)(netHourglassBurstAt.Value - NetworkManager.ServerTime.Time));
            mark.SetReplicaTimer(left, netHourglassDuration.Value, laidBy);
        }

        int ReadServerFx()
        {
            if (health.IsDead) return 0;
            int m = 0;
            if (PlagueWard.IsWarded(gameObject)) m |= ServerFxWard;
            if (Bleeding.IsBleedingForReal(gameObject)) m |= ServerFxBleed;
            if (Burning.IsBurningForReal(gameObject)) m |= ServerFxBurn;
            if (Barrier.IsForReal(gameObject)) m |= ServerFxBarrier;
            if (Poisoned.IsPoisonedForReal(gameObject)) m |= ServerFxPoison;
            if (WispBurn.IsBurningForReal(gameObject)) m |= ServerFxWispBurn;
            if (HourglassMark.IsMarkedForReal(gameObject)) m |= ServerFxHourglass;
            if (Mending.IsMendingForReal(gameObject)) m |= ServerFxMending;
            return m;
        }

        void SyncServerFx()
        {
            int mask = netServerFx.Value;
            if (mask == appliedServerFx) return;
            int changed = mask ^ appliedServerFx;
            appliedServerFx = mask;

            ToggleFx<PlagueWard>(changed, mask, ServerFxWard, PlagueWard.ShowReplica);
            ToggleFx<Bleeding>(changed, mask, ServerFxBleed, Bleeding.ShowReplica);
            ToggleFx<Burning>(changed, mask, ServerFxBurn, Burning.ShowReplica);
            ToggleFx<Barrier>(changed, mask, ServerFxBarrier, Barrier.ShowReplica);
            ToggleFx<Poisoned>(changed, mask, ServerFxPoison, Poisoned.ShowReplica);
            ToggleFx<WispBurn>(changed, mask, ServerFxWispBurn, WispBurn.ShowReplica);
            ToggleFx<HourglassMark>(changed, mask, ServerFxHourglass, HourglassMark.ShowReplica);
            ToggleFx<Mending>(changed, mask, ServerFxMending, Mending.ShowReplica);
        }

        int ReadStatusFx()
        {
            int m = 0;
            if (Rooted.IsRooted(gameObject)) m |= FxRoot;
            if (Panicked.IsPanicked(gameObject)) m |= FxPanic;
            if (Charged.IsCharged(gameObject)) m |= FxCharged;
            if (Enraged.IsEnraged(gameObject)) m |= FxEnraged;
            if (Stunned.HasStun(gameObject)) m |= FxStun;
            if (Petrified.IsActive(gameObject)) m |= FxPetrify;
            if (Timeslipped.IsActive(gameObject)) m |= FxTimeslip;
            if (Stealthed.IsStealthed(gameObject)) m |= FxStealth;
            if (Faded.IsFaded(gameObject)) m |= FxFaded;
            if (Hasted.IsHasted(gameObject)) m |= FxHasted;
            foreach (Ability a in abilities)
            {
                if (a.ShowsEmpowered) m |= FxEmpowered;
                if (a.ShowsPrimed) m |= FxPrimed;
            }
            return health.IsDead ? 0 : m;
        }

        // Replica: bring the drawn effects in line with what the owner published (only on changes, so an effect that
        // ends locally, such as on death, isn't redrawn).
        void SyncStatusFx()
        {
            int mask = netStatusFx.Value;
            // The server holds the real stun, root and panic on its copy (it moves the character); the owner's report
            // of them must not add or remove those.
            if (IsServer) mask &= ~(FxRoot | FxPanic | FxStun | FxPetrify | FxTimeslip);
            if (mask == appliedStatusFx) return;
            int changed = mask ^ appliedStatusFx;
            appliedStatusFx = mask;

            ToggleFx<Rooted>(changed, mask, FxRoot, Rooted.ShowReplica);
            ToggleFx<Panicked>(changed, mask, FxPanic, Panicked.ShowReplica);
            ToggleFx<Charged>(changed, mask, FxCharged, Charged.ShowReplica);
            ToggleFx<Enraged>(changed, mask, FxEnraged, Enraged.ShowReplica);
            ToggleFx<Stunned>(changed, mask, FxStun, Stunned.ShowReplica);
            ToggleFx<Stealthed>(changed, mask, FxStealth, Stealthed.ShowReplica);
            ToggleFx<Faded>(changed, mask, FxFaded, Faded.ShowReplica);
            ToggleFx<Hasted>(changed, mask, FxHasted, Hasted.ShowReplica);
            ToggleFx<Petrified>(changed, mask, FxPetrify, Petrified.ShowReplica);
            ToggleFx<Timeslipped>(changed, mask, FxTimeslip, Timeslipped.ShowReplica);
            if ((changed & FxStun) != 0 && (mask & FxStun) == 0 && TryGetComponent(out StunFx stunFx)) Destroy(stunFx);
            if ((changed & FxEmpowered) != 0)
                foreach (Ability a in abilities) a.ShowReplicaEmpowered((mask & FxEmpowered) != 0);
            if ((changed & FxPrimed) != 0)
                foreach (Ability a in abilities) a.ShowReplicaPrimed((mask & FxPrimed) != 0);
        }

        void ToggleFx<T>(int changed, int mask, int bit, System.Action<GameObject> show) where T : Component
        {
            if ((changed & bit) == 0) return;
            if ((mask & bit) != 0) show(gameObject);
            else if (TryGetComponent(out T existing)) Destroy(existing);
        }

        Health health;
        UpgradeState upgrades;
        Respawner respawner;
        MouseAim aim;
        Energy energy;
        CharacterController controller;
        CapsuleCollider proxyCollider;
        Ability[] abilities;
        Vector3 targetPosition;
        Vector3 smoothedAim;
        bool hasRemoteState;

        public int Slot => slot.Value;
        public int Kills => kills.Value;
        public Vector3 ReplicaAimPoint => smoothedAim;
        public Health Health => health;
        // This round's damage report numbers; the server's copy is the truth, everyone else reads what it published.
        public float RoundDamageTaken => IsServer ? health.RoundDamageTaken : netDamageTaken.Value;
        public float RoundHealed => IsServer ? health.RoundHealed : netHealed.Value;
        public float RoundDamageDealt => netDamageDealt.Value;
        public float RoundHealingDone => netHealingDone.Value;
        // The build everyone has seen this fighter play (0 = none revealed yet).
        public int UpgradeMask => netUpgradeMask.Value;
        // What they were playing before the current round, so its callout can name only what changed.
        public int PreviousMask { get; private set; }
        // They have locked in for the round being prepared.
        public bool TalentsLocked => netTalentsLocked.Value;
        // The build locked in for the coming round, where this machine is allowed to know it: the player's own, or a
        // teammate's. 0 otherwise.
        public int UpcomingMask { get; private set; }
        public float HuntingFuryAttackBonus => netHuntingFuryAttackBonus.Value;
        public float EnergyMax => energy != null ? energy.Max : 0f;
        public float EnergyCurrent => energy == null ? 0f : IsOwner ? energy.Current : netEnergy.Value;
        // HuntingFury display state published by the owner: stacks | max << 4 | expiring << 8 (0 = none).
        public int HuntingFuryState => netHuntingFuryState.Value;
        // This fighter's upgrade state (cached; null for characters without upgrades).
        public UpgradeState Upgrades => upgrades != null ? upgrades : (upgrades = GetComponent<UpgradeState>());

        // Server only: this fighter has died this round (cleared when the next round starts).
        public bool ServerDead { get; set; }

        public void ServerResetRoundStats()
        {
            ServerDead = false;
            netDamageDealt.Value = 0f;
            netHealingDone.Value = 0f;
        }

        // Server: credit the attacker (damage) or healer (healing) in the report.
        static void ServerCredit(GameObject credited, GameObject victim, float damage, float healing)
        {
            if (credited == null || credited == victim || !credited.TryGetComponent(out NetPlayer np) || !np.IsSpawned) return;
            np.netDamageDealt.Value += damage;
            np.netHealingDone.Value += healing;
        }

        // Server: credit damage dealt to something that isn't a player (a Siege enemy).
        public static void ServerCreditDamage(GameObject source, GameObject victim, float dealt) => ServerCredit(source, victim, dealt, 0f);

        void OnServerDamageTaken(float dealt, GameObject source) => ServerCredit(source, gameObject, dealt, 0f);
        void OnServerHealed(float healed, GameObject source) => ServerCredit(source, gameObject, 0f, healed);
        void OnServerDied(Health _, GameObject killer) => NetGame.Instance?.ServerOnDeath(this);

        // Server, between rounds: full health, no lingering damage over time or ward, ready for the next round.
        public void ServerResetForRound()
        {
            if (!IsServer) return;
            health.ResetHealth();
            foreach (Bleeding b in GetComponents<Bleeding>()) Destroy(b);
            foreach (Burning b in GetComponents<Burning>()) Destroy(b);
            foreach (Poisoned p in GetComponents<Poisoned>()) Destroy(p);
            foreach (WispBurn b in GetComponents<WispBurn>()) Destroy(b);
            foreach (PlagueWard w in GetComponents<PlagueWard>()) Destroy(w);
            foreach (Knockback k in GetComponents<Knockback>()) Destroy(k);
            // Back to the spawn point: the server owns position, so it places everyone and the owners snap there.
            if (movement != null && respawner != null) movement.ServerPlace(respawner.SpawnPosition);
            netPosition.Value = transform.position;
            netHealth.Value = health.Current;
            netRecoverable.Value = health.Recoverable;
            netServerFx.Value = 0;
        }

        // Server only: which lobby seat (0 = host) this character belongs to, and which team it fights for.
        public void ServerSetSlot(int seat, int teamId)
        {
            slot.Value = seat;
            team.Value = teamId;
        }
        // Server only: which side this character is on from now on. Applied here at once, and everywhere else as it arrives.
        public void ServerSetTeam(int teamId)
        {
            if (IsSpawned && team.Value != teamId) team.Value = teamId;
            if (health.Team != teamId) health.SetTeam(teamId);
        }
        public void ServerAddKill() => kills.Value += 1;
        public void ServerResetKills() => kills.Value = 0;

        public static bool IsReplicaObject(GameObject go)
        {
            return go != null && go.TryGetComponent(out NetPlayer np) && np.IsSpawned && !np.IsOwner;
        }

        public static bool TryGetRemote(GameObject target, out NetPlayer player)
        {
            player = null;
            return target != null && target.TryGetComponent(out player) && player.IsSpawned && !player.IsOwner;
        }

        void Awake()
        {
            health = GetComponent<Health>();
            respawner = GetComponent<Respawner>();
            energy = GetComponent<Energy>();
            controller = GetComponent<CharacterController>();
            proxyCollider = GetComponent<CapsuleCollider>();
            movement = GetComponent<PlayerMovement>();
            abilities = GetComponents<Ability>();
        }

        public override void OnNetworkSpawn()
        {
            All.Add(this);
            health.SetTeam(team.Value);
            team.OnValueChanged += OnTeamChanged;
            smoothedAim = transform.position + transform.forward * 3f;

            if (IsServer)
            {
                // The server's copy is the truth for health: deaths, damage and healing credit are decided here.
                netHealth.Value = health.Current;
                netRecoverable.Value = health.Recoverable;
                health.Died += OnServerDied;
                health.DamageTaken += OnServerDamageTaken;
                health.Healed += OnServerHealed;
                netPosition.Value = transform.position;
                if (respawner != null) respawner.SetSpawn(transform.position, transform.rotation);
            }

            if (IsOwner)
            {
                Local = this;
                if (respawner != null) respawner.SetSpawn(transform.position, transform.rotation);
                netAim.Value = smoothedAim;

                TopDownCamera cam = FindAnyObjectByType<TopDownCamera>();
                if (cam != null) cam.SetTarget(transform);

                if (proxyCollider != null) proxyCollider.enabled = false;
            }
            else if (IsServer)
            {
                // The server's copy of another player is the real one: it is moved by the shared movement step and
                // collides with walls and other characters through its CharacterController, like the owner's.
                if (controller != null) controller.enabled = true;
                if (proxyCollider != null) proxyCollider.enabled = false;
                DestroyIfPresent<PlayerHud>();
                DestroyIfPresent<AimIndicator>();
                netAim.OnValueChanged += OnRemoteAim;
                if (netAim.Value != Vector3.zero) smoothedAim = netAim.Value;
            }
            else
            {
                // The CharacterController can't be moved by setting transform.position, so replicas use a plain capsule
                // for hits and for blocking the local player.
                if (controller != null) controller.enabled = false;
                if (proxyCollider != null) proxyCollider.enabled = true;

                // Another player's screen-space UI and aim line aren't ours to show.
                DestroyIfPresent<PlayerHud>();
                DestroyIfPresent<AimIndicator>();

                netPosition.OnValueChanged += OnRemotePosition;
                netAim.OnValueChanged += OnRemoteAim;
                if (netPosition.Value != Vector3.zero)
                {
                    hasRemoteState = true;
                    targetPosition = netPosition.Value;
                    transform.position = targetPosition;
                }
                if (netAim.Value != Vector3.zero) smoothedAim = netAim.Value;
            }
        }

        public override void OnNetworkDespawn()
        {
            All.Remove(this);
            if (Local == this) Local = null;
            if (health != null)
            {
                health.Died -= OnServerDied;
                health.DamageTaken -= OnServerDamageTaken;
                health.Healed -= OnServerHealed;
            }
            netPosition.OnValueChanged -= OnRemotePosition;
            netAim.OnValueChanged -= OnRemoteAim;
            team.OnValueChanged -= OnTeamChanged;
        }

        void OnTeamChanged(int previous, int current)
        {
            health.SetTeam(current);
        }

        void DestroyIfPresent<T>() where T : Component
        {
            T c = GetComponent<T>();
            if (c != null) Destroy(c);
        }

        void OnRemotePosition(Vector3 previous, Vector3 current)
        {
            hasRemoteState = true;
            targetPosition = current;
        }

        void OnRemoteAim(Vector3 previous, Vector3 current)
        {
            netAimReceived = current;
        }

        Vector3 netAimReceived;

        void Update()
        {
            if (!IsSpawned) return;

            // Health and server-held effects: the server publishes, everyone else (the owner included) follows.
            if (IsServer)
            {
                if (!Mathf.Approximately(netHealth.Value, health.Current)) netHealth.Value = health.Current;
                if (!Mathf.Approximately(netRecoverable.Value, health.Recoverable)) netRecoverable.Value = health.Recoverable;
                if (!Mathf.Approximately(netDamageTaken.Value, health.RoundDamageTaken)) netDamageTaken.Value = health.RoundDamageTaken;
                if (!Mathf.Approximately(netHealed.Value, health.RoundHealed)) netHealed.Value = health.RoundHealed;
                int serverFx = ReadServerFx();
                if (netServerFx.Value != serverFx) netServerFx.Value = serverFx;
                PublishHourglassTimer();
                if (Pain != null && Mathf.Abs(netPain.Value - Pain.Pool) > 0.25f) netPain.Value = Pain.Pool;
                if ((netPosition.Value - transform.position).sqrMagnitude > 0.0004f) netPosition.Value = transform.position;
            }
            else
            {
                health.SyncFromNetwork(netHealth.Value, netRecoverable.Value, netDamageTaken.Value, netHealed.Value);
                SyncServerFx();
                FollowHourglassTimer();
                if (Pain != null) Pain.FollowPool(netPain.Value);
            }

            if (IsOwner)
            {
                if (aim == null) aim = GetComponent<MouseAim>();
                if (aim != null && (netAim.Value - aim.AimPoint).sqrMagnitude > 0.0004f) netAim.Value = aim.AimPoint;
                float rageBonus = HuntingFury.AttackSpeedMultiplier(gameObject) - 1f;
                if (!Mathf.Approximately(netHuntingFuryAttackBonus.Value, rageBonus)) netHuntingFuryAttackBonus.Value = rageBonus;
                if (energy != null)
                {
                    float e = Mathf.Floor(energy.Current);
                    if (!Mathf.Approximately(netEnergy.Value, e)) netEnergy.Value = e;
                }
                int rageState = HuntingFury.NetState(gameObject);
                if (netHuntingFuryState.Value != rageState) netHuntingFuryState.Value = rageState;
                int statusFx = ReadStatusFx();
                if (netStatusFx.Value != statusFx) netStatusFx.Value = statusFx;
                if (heldStatuses.Count > 0) ReleaseHeldStatuses();
                FollowTalents();
                return;
            }

            SyncStatusFx();

            if (Upgrades != null) Upgrades.SetMask(netUpgradeMask.Value);

            float dt = Time.deltaTime;
            // Other players' replicas follow the server's position. (The server's own copies are moved by
            // PlayerMovement and are the source of that position.)
            if (hasRemoteState && !IsServer)
            {
                Vector3 pos = transform.position;
                float distance = Vector3.Distance(pos, targetPosition);
                transform.position = distance > SnapDistance
                    ? targetPosition
                    : Vector3.Lerp(pos, targetPosition, 1f - Mathf.Exp(-PositionSharpness * dt));
            }

            if (netAimReceived != Vector3.zero)
                smoothedAim = Vector3.Lerp(smoothedAim, netAimReceived, 1f - Mathf.Exp(-AimSharpness * dt));
        }

        // Back to the spawn point with full health and no energy (rematch).
        public void ResetForRematch()
        {
            if (!IsOwner) return;
            if (abilities != null)
                foreach (Ability a in abilities)
                {
                    a.ReplayCancel();
                    a.ResetCooldown(); // nothing used on the ready-room dummies carries into the round
                }
            if (respawner != null) respawner.ResetNow();
            if (energy != null) energy.Clear();
        }

        // --- Talents ---------------------------------------------------------------------------------------------

        int serverPendingMask;    // server: what this player locked in, until the round starts (0 = nothing yet)
        float roundStartedAt;

        // Everyone, as a prep begins: nobody has locked in, and nobody's next build is known.
        public void BeginTalentChoice(bool newMatch)
        {
            if (IsServer)
            {
                serverPendingMask = 0;
                netTalentsLocked.Value = false;
                if (newMatch) netUpgradeMask.Value = 0;
            }
            UpcomingMask = 0;
            PreviousMask = newMatch ? 0 : netUpgradeMask.Value;
        }

        // Owner: lock this build in. Only the first one counts, and the server has the last word on whether it is allowed.
        public void SubmitTalents(int mask)
        {
            if (!IsOwner || UpcomingMask != 0) return;
            UpcomingMask = mask;
            SubmitTalentsServerRpc(mask);
        }

        [ServerRpc]
        void SubmitTalentsServerRpc(int mask)
        {
            if (netTalentsLocked.Value || NetGame.Instance == null || !NetGame.Instance.TalentsOpen) return;
            serverPendingMask = ServerResolve(mask);
            netTalentsLocked.Value = true;

            // Teammates may see it straight away; nobody else is told anything until the round starts.
            var allies = new List<ulong>();
            foreach (NetPlayer p in All)
                if (p != null && p != this && p.Health.Team == health.Team) allies.Add(p.OwnerClientId);
            if (allies.Count > 0)
                AllyTalentsClientRpc(serverPendingMask, new ClientRpcParams { Send = new ClientRpcSendParams { TargetClientIds = allies } });
        }

        [ClientRpc]
        void AllyTalentsClientRpc(int mask, ClientRpcParams target = default) => UpcomingMask = mask;

        int ServerResolve(int requested)
        {
            TalentTree tree = Upgrades != null ? TalentTrees.For(Upgrades.Character) : null;
            if (tree == null) return 0;
            return tree.Resolve(netUpgradeMask.Value, requested, NetGame.Instance != null && NetGame.Instance.ChoosingWholeBuild);
        }

        // Server, as the round starts and before health is restored (some talents add to it): the locked builds go live and
        // everyone sees them. A player who never answered keeps their build, or gets the default one in round 1.
        public void ServerRevealTalents()
        {
            if (!IsServer) return;
            netUpgradeMask.Value = serverPendingMask != 0 ? serverPendingMask : ServerResolve(0);
            serverPendingMask = 0;
            if (Upgrades != null) Upgrades.SetMask(netUpgradeMask.Value);
        }

        public void OnRoundStarted() => roundStartedAt = Time.time;

        // Owner: play the published build, except that a build just locked in applies on this machine at once, so it can be
        // tried on the ready-room dummies. The published mask can arrive a moment after the round-start message, so the
        // locked build holds until then.
        void FollowTalents()
        {
            if (Upgrades == null) return;
            bool waiting = UpcomingMask != 0 && (NetGame.InPrep || Time.time < roundStartedAt + 1f);
            Upgrades.SetMask(waiting ? UpcomingMask : netUpgradeMask.Value);
        }

        // --- Ability visuals -------------------------------------------------------------------------------------

        public void SendCue(int abilityIndex, Vector3 aimPoint)
        {
            if (IsSpawned && IsOwner) CueServerRpc(abilityIndex, aimPoint);
        }

        [ServerRpc]
        void CueServerRpc(int abilityIndex, Vector3 aimPoint)
        {
            // How long ago the owner pressed it: the trip from their machine to here.
            float age = ServerOneWay(OwnerClientId);
            // A dedicated server runs no ClientRpcs, so it replays the cue on its own copy here: that copy needs the
            // guard, shields and wind-ups to resolve hits and to move the character correctly.
            if (!IsClient) ReplayCue(abilityIndex, aimPoint, age);
            CueClientRpc(abilityIndex, aimPoint, age);
        }

        [ClientRpc]
        void CueClientRpc(int abilityIndex, Vector3 aimPoint, float ageAtServer)
        {
            if (IsOwner) return;
            // Plus the trip from the server to this machine (none on the host).
            ReplayCue(abilityIndex, aimPoint, ageAtServer + (IsServer ? 0f : OwnOneWay()));
        }

        // --- Replay lag --------------------------------------------------------------------------------------------
        // How far behind the owner this machine replays this character: the time between the owner pressing an ability
        // and its cue arriving here. Shots this character fires on this machine start that far along their flight
        // (Projectile), so every machine sees them where they really are.

        public const float MaxReplayLag = 0.25f;

        float replayLag;

        // Seconds a shot from `shooter` should catch up on this machine: 0 for this machine's own character, offline,
        // and for anything that isn't a player.
        public static float ReplayLagOf(GameObject shooter)
        {
            if (shooter == null || !shooter.TryGetComponent(out NetPlayer np) || !np.IsSpawned || np.IsOwner) return 0f;
            return np.replayLag;
        }

        // A wind-up on this (replica) character makes up up to `max` seconds of the lag itself (Ability.BeginCast);
        // returns how much, which no longer applies to what the strike then fires.
        public float TakeReplayLag(float max)
        {
            float taken = Mathf.Clamp(replayLag, 0f, Mathf.Max(0f, max));
            replayLag -= taken;
            return taken;
        }

        // Server: one-way trip from `clientId`'s machine (half its round trip); 0 for the host's own.
        float ServerOneWay(ulong clientId)
        {
            if (clientId == NetworkManager.ServerClientId) return 0f;
            return NetworkManager.NetworkConfig.NetworkTransport.GetCurrentRtt(clientId) * 0.0005f;
        }

        // Client: one-way trip from this machine to the server.
        float OwnOneWay() => NetworkManager.NetworkConfig.NetworkTransport.GetCurrentRtt(NetworkManager.ServerClientId) * 0.0005f;

        void ReplayCue(int abilityIndex, Vector3 aimPoint, float lag)
        {
            replayLag = Mathf.Clamp(lag, 0f, MaxReplayLag);
            smoothedAim = aimPoint;
            netAimReceived = aimPoint;

            if (abilityIndex < 0)
            {
                foreach (Ability a in abilities) a.ReplayCancel();
                return;
            }

            bool ex = abilityIndex >= Ability.ExCueOffset;
            if (ex) abilityIndex -= Ability.ExCueOffset;
            if (abilityIndex >= abilities.Length) return;
            Ability ability = abilities[abilityIndex];

            // Server: defender's grace. Hits this press beat to the server (it just arrived later) are taken back first,
            // so the ability starts on a character that was never stunned; a counter then catches the hit.
            int undone = 0;
            GameObject lateAttacker = null;
            if (IsServer && !IsOwner && ability.GrantsDefenderGrace)
            {
                // When the owner really pressed it, on the server's clock. Shots that land before this get through the
                // guard or i-frames this press raises (Health.HitBeatsProtection); hits judged to come after it are
                // taken back.
                float pressTime = Time.time - DefenderGrace.Backdate(lag);
                health.ProtectedSince = pressTime;
                undone = ServerDefenderGrace(ability, pressTime, out lateAttacker);
            }

            ability.ReplayActivate(ex);
            if (undone > 0 && ability is Counter counter) counter.CatchLate(lateAttacker);

            // Server: an ability that moves its caster (dash, leap, teleport) lets the owner report that movement
            // for a moment, up to the ability's range (see PlayerMovement's ability moves).
            if (IsServer && ability.MovementRange > 0f && movement != null)
                movement.GrantAbilityMove(ability.MovementRange, ability.MovementWindow);
        }

        // --- Defender's grace (see DefenderGrace) -------------------------------------------------------------------

        // Server: takes back the hits on this (remote) character judged to have landed after `pressTime` (when its owner
        // really pressed `ability`), strips their control effects here and tells the owner to do the same.
        int ServerDefenderGrace(Ability ability, float pressTime, out GameObject lastAttacker)
        {
            int undone = health.UndoGraceHits(pressTime, ability.GraceCovers, ability.GraceMaxHits,
                                              (source, dealt) => ServerCredit(source, gameObject, -dealt, 0f),
                                              out int controlMask, out lastAttacker);
            if (undone == 0) return 0;

            Debug.Log($"[DefenderGrace] {name}: {ability.DisplayName} took back {undone} hit(s) (pressed {(Time.time - pressTime) * 1000f:0} ms before its cue arrived)");
            netHealth.Value = health.Current;
            netRecoverable.Value = health.Recoverable;
            DefenderGrace.StripControl(gameObject, controlMask);
            if (controlMask != 0) GraceUndoClientRpc(controlMask, ToOwner);
            return undone;
        }

        [ClientRpc]
        void GraceUndoClientRpc(int controlMask, ClientRpcParams rpcParams = default)
        {
            if (!IsOwner || IsServer) return;
            heldStatuses.RemoveAll(h => DefenderGrace.Has(controlMask, h.Kind));
            DefenderGrace.StripControl(gameObject, controlMask);
        }

        // Owner: when this machine last pressed an ability with defender's grace.
        float lastDefensivePress = float.NegativeInfinity;

        public void NoteDefensivePress()
        {
            if (!IsOwner) return;
            lastDefensivePress = Time.time;
            // The host's own character: this copy is the one that resolves hits, and the press is happening right now.
            if (IsServer) health.ProtectedSince = Time.time;
        }

        // Owner: control effects from the server that arrived just after a defensive press, held for a moment in case
        // the server takes them back.
        struct HeldStatus
        {
            public StatusKind Kind;
            public float A, B;
            public Vector3 Direction;
            public GameObject Source;
            public float Arrived;
        }

        readonly List<HeldStatus> heldStatuses = new List<HeldStatus>();

        bool HoldForGrace(StatusKind kind, float a, float b, Vector3 direction, GameObject source)
        {
            if (IsServer || !DefenderGrace.IsControl(kind) || Time.time - lastDefensivePress > DefenderGrace.HoldAfterPress) return false;
            heldStatuses.Add(new HeldStatus { Kind = kind, A = a, B = b, Direction = direction, Source = source, Arrived = Time.time });
            return true;
        }

        // Owner: the server kept these, so apply them now, shortened by however long they waited.
        void ReleaseHeldStatuses()
        {
            for (int i = 0; i < heldStatuses.Count; i++)
            {
                HeldStatus h = heldStatuses[i];
                float waited = Time.time - h.Arrived;
                if (waited < DefenderGrace.HoldSeconds && !health.IsDead) continue;
                heldStatuses.RemoveAt(i--);
                if (health.IsDead) continue;

                float a = h.A;
                if (DefenderGrace.IsTimed(h.Kind))
                {
                    a -= waited;
                    if (a <= 0f) continue;
                }
                ApplyStatusHere(h.Kind, a, h.B, h.Direction, h.Source);
            }
        }

        // --- Breakable floor (owner -> server -> everyone) ------------------------------------------------------------

        const float MaxFloorBreakRadius = 4f;
        const float MaxFloorBreakLength = 20f;
        const float MaxFloorBreakReach = 22f; // how far from the caster a slam may start

        // Owner: one of this character's ground slams hit the floor (Arena.DestructibleFloor.Slam).
        public void SendFloorBreak(Vector3 from, Vector3 to, float radius)
        {
            if (IsSpawned && IsOwner) FloorBreakServerRpc(from, to, radius);
        }

        [ServerRpc]
        void FloorBreakServerRpc(Vector3 from, Vector3 to, float radius)
        {
            Anathema.Arena.DestructibleFloor floor = Anathema.Arena.DestructibleFloor.Instance;
            if (floor == null || health.IsDead || NetGame.Frozen || NetGame.InPrep) return;
            if (radius <= 0f || radius > MaxFloorBreakRadius) return;
            Vector3 span = to - from;
            span.y = 0f;
            if (span.magnitude > MaxFloorBreakLength) return;
            Vector3 near = from - transform.position;
            near.y = 0f;
            if (near.magnitude > MaxFloorBreakReach) return;

            // The server picks the plates from its own floor, so every machine breaks the same ones.
            int[] plates = floor.TilesIn(from, to, radius);
            if (plates.Length == 0) return;
            ServerBroadcastFloorBreak(plates);
        }

        // Server: break these plates on every machine (a slam above, or a Hoarfrost casket smashing into a wall).
        public void ServerBroadcastFloorBreak(int[] plates)
        {
            if (!IsServer || plates == null || plates.Length == 0) return;
            Anathema.Arena.DestructibleFloor floor = Anathema.Arena.DestructibleFloor.Instance;
            if (floor == null) return;
            if (!IsClient) floor.Break(plates); // a dedicated server runs no ClientRpcs but needs the holes (fire damage, water slow)
            FloorBreakClientRpc(plates);
        }

        [ClientRpc]
        void FloorBreakClientRpc(int[] plates)
        {
            Anathema.Arena.DestructibleFloor floor = Anathema.Arena.DestructibleFloor.Instance;
            if (floor != null) floor.Break(plates);
        }

        // --- Movement (owner -> server inputs; server -> owner authoritative state) ---------------------------------

        PlayerMovement movement;

        public void SendMoveInputs(MoveInput[] inputs) => MoveInputServerRpc(inputs);

        // Unreliable: every message repeats the latest inputs, so a lost one costs nothing.
        [Rpc(SendTo.Server, Delivery = RpcDelivery.Unreliable, InvokePermission = RpcInvokePermission.Owner)]
        void MoveInputServerRpc(MoveInput[] inputs)
        {
            if (movement != null && inputs != null) movement.ServerReceiveInputs(inputs);
        }

        // Server -> owner: where the character really is after input `seq`.
        public void SendMoveState(uint seq, Vector3 position, float verticalVelocity)
        {
            if (IsOwner) return; // the host's own character needs no correction
            MoveStateClientRpc(seq, position, verticalVelocity, ToOwner);
        }

        [ClientRpc(Delivery = RpcDelivery.Unreliable)]
        void MoveStateClientRpc(uint seq, Vector3 position, float verticalVelocity, ClientRpcParams rpcParams = default)
        {
            if (IsOwner && !IsServer && movement != null) movement.OwnerReceiveState(seq, position, verticalVelocity);
        }

        // Server -> owner: the game itself placed the character (spawn, round reset). Reliable; prediction restarts.
        public void SendMoveReset(Vector3 position)
        {
            if (IsOwner) return;
            MoveResetClientRpc(position, ToOwner);
        }

        [ClientRpc]
        void MoveResetClientRpc(Vector3 position, ClientRpcParams rpcParams = default)
        {
            if (IsOwner && !IsServer && movement != null) movement.OwnerReceiveReset(position);
        }

        // --- Hits (attacker -> server, which resolves them -> result back to the attacker) ----------------------------
        // A hit and its status effects travel as one message. The server checks it is legal, resolves it against its
        // own copy of the victim (counters, shields, armour, last stand) and applies the effects only if it landed:
        // damage-over-time and wards stay on the server's copy, control effects (stun, root...) go to the victim's
        // machine, which moves the character. Then the attacker is told whether it landed.

        ClientRpcParams ToOwner => new ClientRpcParams { Send = new ClientRpcSendParams { TargetClientIds = new[] { OwnerClientId } } };

        static NetworkObjectReference Reference(GameObject go, out bool has)
        {
            has = go != null && go.TryGetComponent(out NetworkObject no) && no.IsSpawned;
            return has ? new NetworkObjectReference(go.GetComponent<NetworkObject>()) : default;
        }

        static GameObject Resolve(NetworkObjectReference reference, bool has)
        {
            return has && reference.TryGet(out NetworkObject no) ? no.gameObject : null;
        }

        // Siege's enemies are not networked objects: every machine has its own copy, known by its id. -1 for anything else,
        // which is all there is in the arena.
        static int EnemyId(GameObject go) => go != null && go.TryGetComponent(out Anathema.Siege.SiegeEnemy enemy) ? enemy.Id : -1;

        static GameObject Resolve(NetworkObjectReference reference, bool has, int enemyId)
        {
            if (enemyId < 0) return Resolve(reference, has);
            Anathema.Siege.SiegeEnemy enemy = Anathema.Siege.SiegeEnemy.Find(enemyId);
            return enemy != null ? enemy.gameObject : null;
        }

        // --- Ability targets ---------------------------------------------------------------------------------------
        // An ability that picks its own targets (Ilyra's tether) tells every other machine exactly whom it
        // picked, just before its cue, so their copies latch onto the same characters instead of guessing from the aim.
        // Characters that are not networked (the ready-room dummies, which every machine has its own of) arrive as null.

        public void SendTargets(int abilityIndex, GameObject[] targets)
        {
            if (!IsSpawned || !IsOwner) return;
            var refs = new NetworkObjectReference[targets.Length];
            var has = new bool[targets.Length];
            var enemies = new int[targets.Length];
            for (int i = 0; i < targets.Length; i++)
            {
                refs[i] = Reference(targets[i], out has[i]);
                enemies[i] = EnemyId(targets[i]);
            }
            TargetsServerRpc(abilityIndex, refs, has, enemies);
        }

        [ServerRpc]
        void TargetsServerRpc(int abilityIndex, NetworkObjectReference[] refs, bool[] has, int[] enemies)
        {
            if (!IsClient) ReplayTargets(abilityIndex, refs, has, enemies); // a dedicated server's own copy needs them too
            TargetsClientRpc(abilityIndex, refs, has, enemies);
        }

        [ClientRpc]
        void TargetsClientRpc(int abilityIndex, NetworkObjectReference[] refs, bool[] has, int[] enemies)
        {
            if (IsOwner) return;
            ReplayTargets(abilityIndex, refs, has, enemies);
        }

        // Siege: an ability of this player let go of one enemy and took hold of another by itself, without a new cast.
        public void SendTargetMoved(int abilityIndex, int from, int to, bool ex, float seconds)
        {
            if (IsSpawned && IsOwner) TargetMovedServerRpc(abilityIndex, from, to, ex, seconds);
        }

        [ServerRpc]
        void TargetMovedServerRpc(int abilityIndex, int from, int to, bool ex, float seconds)
        {
            if (!IsClient) ReplayTargetMoved(abilityIndex, from, to, ex, seconds);
            TargetMovedClientRpc(abilityIndex, from, to, ex, seconds);
        }

        [ClientRpc]
        void TargetMovedClientRpc(int abilityIndex, int from, int to, bool ex, float seconds)
        {
            if (!IsOwner) ReplayTargetMoved(abilityIndex, from, to, ex, seconds);
        }

        void ReplayTargetMoved(int abilityIndex, int from, int to, bool ex, float seconds)
        {
            if (abilities != null && abilityIndex >= 0 && abilityIndex < abilities.Length) abilities[abilityIndex].ReceiveTargetMoved(from, to, ex, seconds);
        }

        void ReplayTargets(int abilityIndex, NetworkObjectReference[] refs, bool[] has, int[] enemies)
        {
            if (abilities == null || abilityIndex < 0 || abilityIndex >= abilities.Length || refs == null || has == null || enemies == null) return;
            var targets = new List<Health>(refs.Length);
            for (int i = 0; i < refs.Length && i < has.Length && i < enemies.Length; i++)
            {
                GameObject go = Resolve(refs[i], has[i], enemies[i]);
                targets.Add(go != null ? go.GetComponent<Health>() : null);
            }
            abilities[abilityIndex].ReceiveTargets(targets);
        }

        // Sanity caps on a single hit or heal; anything above them is not a real attack.
        const float MaxHitDamage = 500f;
        const float MaxHeal = 300f;

        static int nextHitId;
        static readonly Dictionary<int, System.Action<bool>> PendingHits = new Dictionary<int, System.Action<bool>>();

        // Attacker's machine: send a hit at this (remote) player.
        public void SendHit(Hit hit, GameObject source, System.Action<bool> onResult)
        {
            int id = 0;
            if (onResult != null)
            {
                id = ++nextHitId;
                PendingHits[id] = onResult;
            }

            NetworkObjectReference reference = Reference(source, out bool hasSource);
            HitServerRpc(hit, reference, hasSource, id);
        }

        static ClientRpcParams ToClient(ulong clientId) => new ClientRpcParams { Send = new ClientRpcSendParams { TargetClientIds = new[] { clientId } } };

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        void HitServerRpc(Hit hit, NetworkObjectReference source, bool hasSource, int hitId, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;

            NetPlayer attacker = null;
            if (hasSource && source.TryGet(out NetworkObject sourceObject)) sourceObject.TryGetComponent(out attacker);

            // The server's say: the sender must really own the attacker, both must be alive and on opposing teams,
            // the round must be live and the numbers must be plausible.
            bool legal = attacker != null
                         && attacker.OwnerClientId == sender
                         && !attacker.health.IsDead && !health.IsDead
                         && attacker.health.Team != health.Team
                         && !NetGame.Frozen
                         && hit.Damage > 0f && hit.Damage <= MaxHitDamage;

            // Timed by when it really landed: when the attacker's machine saw it land, on the server's clock (its message
            // spent the attacker's one-way trip getting here).
            health.IncomingImpact = legal ? Time.time - DefenderGrace.Backdate(ServerOneWay(sender)) : float.NaN;

            // Resolved here, on the server's own copy of the victim.
            bool landed;
            try { landed = legal && health.ApplyHitLocal(hit, attacker.gameObject); }
            finally { health.IncomingImpact = float.NaN; }
            if (hitId != 0) HitResultClientRpc(hitId, landed, ToClient(sender));
        }

        [ClientRpc]
        void HitResultClientRpc(int hitId, bool landed, ClientRpcParams rpcParams = default)
        {
            if (PendingHits.Remove(hitId, out System.Action<bool> callback)) callback(landed);
        }

        // --- Healing (any machine -> server) ------------------------------------------------------------------------

        public void SendHeal(float amount, bool permanent, GameObject source, bool share = false)
        {
            NetworkObjectReference reference = Reference(source, out bool hasSource);
            HealServerRpc(amount, permanent, share, reference, hasSource);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        void HealServerRpc(float amount, bool permanent, bool share, NetworkObjectReference source, bool hasSource, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            GameObject healer = Resolve(source, hasSource);

            // A player may heal themselves (abilities, orbs) or, through their own character, a teammate.
            bool self = OwnerClientId == sender;
            bool ally = healer != null && healer.TryGetComponent(out NetPlayer h) && h.OwnerClientId == sender && h.health.Team == health.Team;
            if (!(self || ally) || amount <= 0f || amount > MaxHeal || health.IsDead) return;

            if (permanent) health.HealPermanent(amount, healer);
            else health.Heal(amount, healer, share);
        }

        // Owner: this character pays `amount` of its own health for an ability (Health.Sacrifice). Only the owner may
        // spend their own health, and never past 1 health (the server's copy enforces that).
        public void SendSacrifice(float amount)
        {
            if (IsSpawned && IsOwner) SacrificeServerRpc(amount);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        void SacrificeServerRpc(float amount, RpcParams rpcParams = default)
        {
            if (OwnerClientId != rpcParams.Receive.SenderClientId || amount <= 0f || amount > MaxHeal || health.IsDead || NetGame.Frozen) return;
            health.Sacrifice(amount);
        }

        // --- Counters and shields resolved by the server ------------------------------------------------------------

        // Server: this character's counter caught a hit. Everyone drops the guard and sees the burst; the owner's
        // machine runs the payoff (riposte, teleport window...), sending its own hits back through the server.
        public void ServerCounterTriggered(GameObject attacker)
        {
            NetworkObjectReference reference = Reference(attacker, out bool has);
            CounterTriggeredClientRpc(reference, has, EnemyId(attacker));
        }

        [ClientRpc]
        void CounterTriggeredClientRpc(NetworkObjectReference attacker, bool hasAttacker, int enemyId)
        {
            var counter = GetComponent<Counter>();
            if (counter != null) counter.ResolveFromServer(Resolve(attacker, hasAttacker, enemyId), IsOwner);
        }

        // Server: this character's Stillglass caught `shot` on the server's copy, so it is his to throw back. Every
        // machine (a dedicated server too, which runs no ClientRpcs) holds the same shot, so the owner's throw and every
        // replay of it fire the same thing.
        public void ServerKineCapture(ShotSpec shot)
        {
            if (!IsClient) ApplyKineCapture(shot);
            KineCaptureClientRpc(shot);
        }

        [ClientRpc]
        void KineCaptureClientRpc(ShotSpec shot) => ApplyKineCapture(shot);

        void ApplyKineCapture(ShotSpec shot)
        {
            if (!shot.Plausible) return;
            if (TryGetComponent(out Anathema.Abilities.Sahar.Stillglass shield)) shield.ConfirmCapture(shot);
        }

        public enum ShieldKind { Kine, CloudMantle }

        // Server: a shield on this character ran out of strength. Every machine removes its copy with the break effect.
        public void ServerShieldBroken(ShieldKind kind) => ShieldBrokenClientRpc((int)kind);

        // Server: this character's poison burst (full stacks, or set off early). Every other machine plays the blast at
        // the same `size` (the server's copy already did).
        public void ServerPoisonBurst(float size)
        {
            if (IsServer) PoisonBurstClientRpc(size);
        }

        // Festering (Morcant's rot) is held on the machine that laid it, usually the surgeon's. That machine
        // reports this character's stack count here and every other machine draws a visual-only copy.
        public void SendRotStacks(int stacks, float seconds)
        {
            if (IsSpawned) RotStacksRpc(stacks, seconds);
        }

        [Rpc(SendTo.NotMe, InvokePermission = RpcInvokePermission.Everyone)]
        void RotStacksRpc(int stacks, float seconds) => Festering.ShowReplica(gameObject, stacks, seconds);

        // Owner: this character stepped back in from Stolen Hour with Fires of Midnight; every other machine draws the
        // warpfire there (the owner's copy deals the damage).
        public void SendVioletFlame(Vector3 at)
        {
            if (IsSpawned && IsOwner) VioletFlameRpc(at);
        }

        [Rpc(SendTo.NotMe, InvokePermission = RpcInvokePermission.Everyone)]
        void VioletFlameRpc(Vector3 at) => Timeslipped.SpawnVioletFlame(gameObject, at, false);

        [ClientRpc]
        void PoisonBurstClientRpc(float size)
        {
            if (IsServer) return;
            Poisoned.PlayBurst(transform.position, size);
        }

        // Server: this (Neth) character's poison ticked on a low-health enemy; its owner refunds Night Shroud
        // (Abilities.Neth.ScentOfBlood), which tracks the per-target allowance.
        public void ServerScentOfBlood(GameObject victim)
        {
            if (!IsServer) return;
            NetworkObjectReference reference = Reference(victim, out bool has);
            int enemyId = EnemyId(victim);
            if (has || enemyId >= 0) ScentOfBloodClientRpc(reference, has, enemyId, ToOwner);
        }

        [ClientRpc]
        void ScentOfBloodClientRpc(NetworkObjectReference victim, bool hasVictim, int enemyId, ClientRpcParams rpcParams = default)
        {
            GameObject victimObject = Resolve(victim, hasVictim, enemyId);
            if (!IsOwner || victimObject == null) return;
            if (TryGetComponent(out Anathema.Abilities.Neth.ScentOfBlood harvest) && victimObject.TryGetComponent(out Health victimHealth))
                harvest.Harvest(victimHealth);
        }

        // Server: this (Torvald) character's ox shield blocked `amount` damage, and whether that broke his guard.
        // The server's copy already counted it; every other machine counts it too (IronResolve stacks, stamina, the owner's
        // energy) and plays the spark, and on a guard break drops the shield.
        public void ServerShieldBlocked(float amount, bool guardBreak)
        {
            if (IsServer) ShieldBlockedClientRpc(amount, guardBreak);
        }

        [ClientRpc]
        void ShieldBlockedClientRpc(float amount, bool guardBreak)
        {
            if (IsServer) return;
            if (TryGetComponent(out Anathema.Abilities.Torvald.OxGuard brace)) brace.BlockedFromServer(amount, guardBreak);
        }

        // Server: this character's Curse of the Hourglass burst (its time ran out, or the Sahar set it off). Every other machine
        // plays the burst.
        public void ServerHourglassBurst()
        {
            if (IsServer) HourglassBurstClientRpc();
        }

        [ClientRpc]
        void HourglassBurstClientRpc()
        {
            if (IsServer) return;
            HourglassMark.PlayBurst(transform.position);
        }

        // Server: Sahar's Last Grain sent sand from this (cursed) character's burst to heal `ally`. Every
        // other machine draws the stream.
        public void ServerHourglassEcho(GameObject ally)
        {
            if (!IsServer || ally == null || !ally.TryGetComponent(out NetworkObject allyObject) || !allyObject.IsSpawned) return;
            HourglassEchoClientRpc(allyObject);
        }

        [ClientRpc]
        void HourglassEchoClientRpc(NetworkObjectReference ally)
        {
            if (IsServer || !ally.TryGet(out NetworkObject allyObject)) return;
            Anathema.Abilities.Sahar.LastGrain.PlayEcho(transform.position, allyObject.transform);
        }

        // Server: this character's wispfire was set off by its caster's hit. Every other machine plays the burst.
        public void ServerWispBurnBurst()
        {
            if (IsServer) WispBurnBurstClientRpc();
        }

        [ClientRpc]
        void WispBurnBurstClientRpc()
        {
            if (IsServer) return;
            WispBurn.PlayBurst(transform.position);
        }

        [ClientRpc]
        void ShieldBrokenClientRpc(int kind)
        {
            if (IsServer) return; // the server's copy broke it already
            switch ((ShieldKind)kind)
            {
                case ShieldKind.Kine:
                    var barrier = GetComponent<Anathema.Abilities.Vael.GaleWard>();
                    if (barrier != null) barrier.BreakFromServer();
                    break;
                case ShieldKind.CloudMantle:
                    Anathema.Abilities.Vael.GaleWardShield.Break(gameObject);
                    break;
            }
        }

        // --- Status effects ---------------------------------------------------------------------------------------
        // Every effect is decided and held on the server's copy. Control effects (stun, root, slow, panic, knockback...)
        // are also sent to the owner, who predicts movement with them and blocks ability use (RouteControl). Effects
        // that only work on the server's copy (ward, bleed, burn) are drawn everywhere else from netServerFx.

        public void SendStatus(StatusKind kind, float a, float b, Vector3 direction, GameObject source = null)
        {
            NetworkObjectReference reference = Reference(source, out bool hasSource);
            StatusServerRpc((int)kind, a, b, direction, reference, hasSource);
        }

        static bool IsSupportive(StatusKind kind) => kind == StatusKind.Ward || kind == StatusKind.Heal || kind == StatusKind.Enrage
                                                     || kind == StatusKind.Barrier || kind == StatusKind.Cleanse
                                                     || kind == StatusKind.Armor || kind == StatusKind.FaithArmor
                                                     || kind == StatusKind.AllyHaul || kind == StatusKind.Mending
                                                     || kind == StatusKind.MendingBloom || kind == StatusKind.Timeslip
                                                     || kind == StatusKind.Purge || kind == StatusKind.Haste;

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        void StatusServerRpc(int kind, float a, float b, Vector3 direction, NetworkObjectReference source, bool hasSource, RpcParams rpcParams = default)
        {
            var status = (StatusKind)kind;
            ulong sender = rpcParams.Receive.SenderClientId;
            GameObject sourceObject = Resolve(source, hasSource);

            // From a client, judged by that client's own character: hostile effects only at an enemy, supportive ones only
            // at a teammate, and nothing while they are down. Panic breaks and enrages are the server's own decisions.
            if (sender != NetworkManager.ServerClientId)
            {
                if (status == StatusKind.PanicBreak || status == StatusKind.Enrage || status == StatusKind.Heal
                    || status == StatusKind.CasketCarry || status == StatusKind.HeartstoneGain || status == StatusKind.CooldownRefund) return;
                NetPlayer from = PlayerOf(sender);
                if (from == null || from.health.IsDead || NetGame.Frozen) return;
                bool sameTeam = from.health.Team == health.Team;
                if (IsSupportive(status) != sameTeam) return;
                // A named source must be the sender's own character (it is credited for bleeds, burns and wards).
                if (sourceObject != null && sourceObject != from.gameObject) sourceObject = from.gameObject;
            }
            if (health.IsDead) return;

            // Applied to the server's copy; control effects also reach the owner through RouteControl.
            ApplyStatusHere(status, a, b, direction, sourceObject);
        }

        // Server -> owner: a control effect the server now holds, for the owner to predict with and enforce.
        public void ForwardStatusToOwner(StatusKind kind, float a, float b, Vector3 direction, GameObject source)
        {
            if (!IsServer || IsOwner) return;
            NetworkObjectReference reference = Reference(source, out bool hasSource);
            StatusClientRpc((int)kind, a, b, direction, reference, hasSource, ToOwner);
        }

        // Where a control effect (stun, root, slow, maim, silence, panic, knockback) is applied. Returns true when the
        // caller must stop (the effect was sent elsewhere), false when it should apply it on this machine:
        //   - offline, or the character is ours: apply here;
        //   - a client aiming at someone else: ask the server, which decides;
        //   - the server: hold it on its own copy (movement is simulated there) and tell the owner too.
        public static bool RouteControl(GameObject target, StatusKind kind, float a, float b, Vector3 direction, GameObject source = null)
        {
            // A client's copy of a server-owned enemy: the server holds the effect.
            if (target != null && target.TryGetComponent(out Health relayed) && relayed.StatusRelay != null)
            {
                relayed.StatusRelay(kind, a, b, direction);
                return true;
            }
            if (!TryGetRemote(target, out NetPlayer remote)) return false;
            if (!remote.IsServer)
            {
                remote.SendStatus(kind, a, b, direction, source);
                return true;
            }
            remote.ForwardStatusToOwner(kind, a, b, direction, source);
            return false;
        }

        // Sends an effect to the server's copy of `target`, whether that is a player or a server-owned enemy.
        public static void SendStatusTo(Health target, StatusKind kind, float a, float b, Vector3 direction, GameObject source)
        {
            if (target.StatusRelay != null) target.StatusRelay(kind, a, b, direction);
            else if (target.Net != null) target.Net.SendStatus(kind, a, b, direction, source);
        }

        // Server: the character a connected client plays (null between matches).
        static NetPlayer PlayerOf(ulong clientId)
        {
            foreach (NetPlayer p in All)
                if (p != null && p.OwnerClientId == clientId) return p;
            return null;
        }

        [ClientRpc]
        void StatusClientRpc(int kind, float a, float b, Vector3 direction, NetworkObjectReference source, bool hasSource, ClientRpcParams rpcParams = default)
        {
            if (!IsOwner || health.IsDead) return;
            GameObject attacker = Resolve(source, hasSource);
            if (HoldForGrace((StatusKind)kind, a, b, direction, attacker)) return;
            ApplyStatusHere((StatusKind)kind, a, b, direction, attacker);
        }

        void ApplyStatusHere(StatusKind kind, float a, float b, Vector3 direction, GameObject attacker)
        {
            switch (kind)
            {
                case StatusKind.Stun: Stunned.Apply(gameObject, a); break;
                case StatusKind.Silence: Silenced.Apply(gameObject, a, b > 0f); break;
                case StatusKind.TendonCut: Hamstrung.Apply(gameObject, a, b); break;
                case StatusKind.Knockback: Knockback.Apply(gameObject, direction, a, b); break;
                case StatusKind.Root: Rooted.Apply(gameObject, a); break;
                case StatusKind.Bleed: Bleeding.Apply(gameObject, attacker, a, b); break;
                case StatusKind.Panic: Panicked.Apply(gameObject, attacker, a, b > 0f); break;
                case StatusKind.Ward: PlagueWard.Apply(gameObject, attacker, a, b); break;
                case StatusKind.Slow: Slowed.Apply(gameObject, a, b, direction.x > 0f); break;
                case StatusKind.Burn: Burning.Apply(gameObject, attacker, a, b); break;
                case StatusKind.PanicBreak: Panicked.Cancel(gameObject); break;
                case StatusKind.Enrage: Enraged.Apply(gameObject, a); break;
                case StatusKind.Barrier: Barrier.Grant(gameObject, a, b, direction.x, attacker); break;
                case StatusKind.Cleanse: Cleanse.Apply(gameObject, a, b, attacker); break;
                case StatusKind.Poison: Poisoned.Apply(gameObject, attacker, Mathf.RoundToInt(direction.x), a, b); break;
                case StatusKind.WispBurn: WispBurn.Apply(gameObject, attacker, a, b); break;
                case StatusKind.Armor: if (health.IsAuthority) health.GrantTemporaryArmor(a, b); break;
                case StatusKind.FaithArmor:
                    if (health.IsAuthority && GetComponent<Anathema.Abilities.Ilyra.Heartstring>() != null)
                        health.HoldArmor(Mathf.Min(a, Anathema.Abilities.Ilyra.Faith.ReductionCeiling), Mathf.Min(b, 1f));
                    break;
                case StatusKind.Leech: LeechMark.Refresh(gameObject, attacker, a); break;
                case StatusKind.AllyHaul: Knockback.Apply(gameObject, direction, a, b); break;
                case StatusKind.HourglassMark: HourglassMark.Apply(gameObject, attacker, a, b); break;
                case StatusKind.HourglassBurst: HourglassMark.Detonate(gameObject, attacker); break;
                case StatusKind.Mending: Mending.Apply(gameObject, attacker, a, b); break;
                case StatusKind.MendingBloom: Mending.Bloom(gameObject, attacker); break;
                case StatusKind.Petrify: Petrified.Apply(gameObject, a, b, direction.x, attacker); break;
                case StatusKind.PetrifyBreak: Petrified.Break(gameObject); break;
                case StatusKind.CasketCarry: CasketCarried.ApplyHere(gameObject, direction, a, b); break;
                case StatusKind.HeartstoneGain:
                    if (!health.IsReplica && TryGetComponent(out Anathema.Abilities.Caelith.Heartstone heartstone)) heartstone.Add(a);
                    break;
                case StatusKind.Haste: Hasted.Grant(gameObject, Mathf.Min(a, 3f)); break;
                case StatusKind.CooldownRefund:
                    if (!health.IsReplica)
                    {
                        Ability[] owned = GetComponents<Ability>();
                        int index = Mathf.RoundToInt(b);
                        if (index >= 0 && index < owned.Length) owned[index].ReduceCooldown(a);
                    }
                    break;
                case StatusKind.Timeslip:
                    // The server holds the untouchable copy and tells the owner, who hides and picks where to come back.
                    Timeslipped.ApplyHere(gameObject, a, b, Timeslipped.Arrival.Unpack(direction), IsServer, IsOwner);
                    if (IsServer && !IsOwner) ForwardStatusToOwner(kind, a, b, direction, attacker);
                    break;
                case StatusKind.Purge:
                    // The server strips its copy (damage over time, marks, the stun/root/panic it holds) and tells the
                    // owner, who holds the control effects it predicts movement and ability use with.
                    // a > 0 removes only some kinds (Purge.Shed).
                    if (a > 0f) Purge.StripKinds(gameObject, Mathf.RoundToInt(a), health.IsAuthority);
                    else Purge.Strip(gameObject, health.IsAuthority);
                    if (IsServer && !IsOwner) ForwardStatusToOwner(kind, a, b, direction, attacker);
                    break;
            }
        }
    }
}
