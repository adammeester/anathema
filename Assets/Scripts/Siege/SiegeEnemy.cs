using System.Collections.Generic;
using Anathema.Combat;
using Anathema.Net;
using UnityEngine;

namespace Anathema.Siege
{
    // One attacker. The server's copy thinks, moves, takes damage and holds every status effect; other machines show a copy
    // that follows the server's snapshots and passes this player's hits on (the same arrangement as the charge orb).
    // What it does is decided by its SiegeBrain; this class carries it out and handles being stunned, shoved or staggered.
    public partial class SiegeEnemy : MonoBehaviour, IKnockbackImmune
    {
        // Enemies sit on their own collision layer so a crowd can't pin a player in place. Attacks still find them.
        public const int Layer = 29;

        public static readonly List<SiegeEnemy> All = new List<SiegeEnemy>();

        public int Id { get; private set; }
        public SiegeEnemyKind Kind { get; private set; }
        public bool Elite { get; private set; }
        public SiegeTheme Theme { get; private set; } // the one it came with, for good
        public string Model { get; private set; }     // null for gate wardens, the Gatemaster and the enemies of events
        public bool IsBoss => SiegeTuning.IsBoss(Kind);
        public bool LeadsWave => SiegeTuning.LeadsWave(Kind);
        public Health Health { get; private set; }
        public SiegeBrain Brain { get; private set; }
        public int StrengthWave; // server: a gate warden has the strength of this wave, whatever wave it is
        public float Radius { get; private set; } = 0.5f;
        public Vector3 Middle => transform.position + Vector3.up * middle; // of its body, for effects on it
        float middle = 1f;
        public string DisplayName { get; private set; }
        public float BarHeight { get; private set; } // of its health bar, above the floor

        public bool Attacking => attackId != 0;
        public bool Recovering => Time.time < recoverUntil;
        public bool Staggered => simulated ? Time.time < staggerUntil : (shownFlags & FlagStagger) != 0;
        // Free to choose its next move.
        public bool Ready => !Attacking && !Recovering && !Staggered && !Disabled;
        public bool Disabled => !Untouched && (Stunned.IsStunned(gameObject) || Silenced.IsSilenced(gameObject) || Panicked.IsPanicked(gameObject)
                                || Petrified.IsActive(gameObject) || GetComponent<Knockback>() != null);

        // Nothing has been laid on it: every status effect is a component of its own, and most of a crowd has none most of the
        // time. One question instead of ten.
        bool Untouched => gameObject.GetComponentCount() == bareComponents;
        int bareComponents;

        public bool ImmuneToKnockback => IsBoss || Kind == SiegeEnemyKind.Giant;
        // Left open by a stagger as a boss is; anything lesser is only stunned.
        bool Opens => IsBoss || SiegeEventEnemies.IsDuelist(Kind);

        public Transform Body { get; private set; }

        bool simulated; // the server's (or a solo player's) copy
        int attackId;
        SiegeAttack attack;
        float recoverUntil, staggerUntil;

        public static SiegeEnemy Find(int id)
        {
            foreach (SiegeEnemy e in All)
                if (e.Id == id && e != null) return e; // the number first: whether an object is still there is the dearer question
            return null;
        }

        public static SiegeEnemy Create(int id, SiegeEnemyKind kind, bool elite, Vector3 position, float maxHealth, bool simulated, SiegeTheme theme = SiegeTheme.Choir)
        {
            position.y = 0f;
            var go = new GameObject("Siege " + kind) { layer = Layer };
            Vector3 inward = SiegeMap.Next(position, SiegeMap.Shrine) - position;
            go.transform.SetPositionAndRotation(position, inward.sqrMagnitude > 0.01f ? Quaternion.LookRotation(inward) : Quaternion.identity);
            var enemy = go.AddComponent<SiegeEnemy>();
            enemy.Id = id;
            enemy.Kind = kind;
            enemy.Elite = elite;
            enemy.Theme = theme;
            enemy.simulated = simulated;
            enemy.targetPosition = position;
            enemy.targetYaw = go.transform.eulerAngles.y;

            enemy.Body = new GameObject("Body").transform;
            enemy.Body.SetParent(go.transform, false);
            string model = null;
            SiegeModelHandle figure = null;
            float height = enemy.IsBoss ? SiegeBosses.Build(kind, enemy.Body, out float radius, out string bossName, out figure)
                : SiegeEventEnemies.Is(kind) ? SiegeEventEnemies.Build(kind, enemy.Body, SiegeArenas.At(position), out radius, out bossName)
                : SiegeFigure.Build(theme, kind, elite, id, enemy.Body, out radius, out model, out bossName, out figure);
            if (SiegeBosses.TryLook(kind, out SiegeThemes.Look look, out enemy.raised)) model = look.Model;
            enemy.Model = model;
            enemy.Figure = figure;
            enemy.stoodAt = position; // or it would seem to have run here from the middle of the map
            float scale = elite ? 1.35f : 1f;
            enemy.Body.localScale = Vector3.one * scale;
            enemy.Radius = radius * scale;
            enemy.Weight = enemy.IsBoss ? 2 : kind == SiegeEnemyKind.Brute ? 1 : 0;
            // Enemies that arrive together don't all look for their way in the same frame.
            float share = id * 0.618f % 1f;
            enemy.routeUntil = Time.time + RouteSeconds * share;
            enemy.nextPlace = Time.time + PlaceSeconds * share;
            height *= scale;
            enemy.middle = height * 0.6f;
            enemy.DisplayName = elite ? "Hunted " + bossName : bossName;

            var body = go.AddComponent<CapsuleCollider>();
            body.radius = enemy.Radius;
            body.height = Mathf.Max(height, enemy.Radius * 2f);
            body.center = Vector3.up * body.height * 0.5f;

            Health health = go.AddComponent<Health>();
            health.Configure(maxHealth, SiegeTuning.EnemyTeam);
            health.CrowdControlScale = enemy.IsBoss ? 0.35f : SiegeEventEnemies.Is(kind) ? SiegeEventEnemies.ControlScale(kind) : elite ? 0.6f : 1f;
            enemy.Health = health;
            // A boss's bar is drawn across the top of the screen instead, and so is a duel's; everybody else's by the canvas (SiegeBars).
            enemy.BarHeight = height + 0.45f;
            SiegeCanvas.Ensure();

            if (simulated)
            {
                health.DamageScale = enemy.IncomingScale;
                health.DamageTaken += enemy.CreditDamage;
                health.Died += enemy.OnDied;
                enemy.Brain = enemy.IsBoss ? SiegeBosses.Brain(kind) : SiegeEventEnemies.Is(kind) ? SiegeEventEnemies.Brain(kind) : SiegeBrain.ForGrunt(theme, kind, elite);
                enemy.Brain.Attach(enemy);
            }
            else
            {
                health.StrikeRelay = enemy.RelayStrike;
                health.StatusRelay = (statusKind, a, b, direction) => NetGame.Instance.SiegeSendStatus(id, statusKind, a, b, direction);
            }
            enemy.bareComponents = go.GetComponentCount();
            All.Add(enemy);
            return enemy;
        }

        void OnDestroy() => All.Remove(this);

        // --- Being hurt -------------------------------------------------------------------------------------------------

        float IncomingScale(GameObject source) => SiegeEventEnemies.Untouchable(Kind) ? 0f : SiegeBoons.DealtScale(source, this) * SiegeHero.DealtScale(source, Health) * SiegeHero.CriticalScale(source, this) * (Staggered ? SiegeTuning.StaggerDamage : 1f);

        void CreditDamage(float dealt, GameObject source) => NetPlayer.ServerCreditDamage(source, gameObject, dealt);

        void OnDied(Health _, GameObject killer)
        {
            CancelAttack();
            if (SiegeGame.Current != null) SiegeGame.Current.ServerEnemyDied(this, killer);
            if (killer != null && killer.TryGetComponent(out SiegeBoons boons)) boons.Killed(transform.position, Health.ResolvingBasic);
        }

        void RelayStrike(Hit hit, GameObject source, System.Action<bool> onResult)
        {
            // Nothing lands on what can't be hurt, on the server as little as here: no energy for hitting the giant.
            bool legal = !NetGame.Frozen && NetGame.Instance != null && !Health.IsDead && !SiegeEventEnemies.Untouchable(Kind);
            if (legal) NetGame.Instance.SiegeSendHit(Id, hit);
            onResult?.Invoke(legal);
        }

        // Server: a status effect a client's ability laid directly on this enemy.
        public void ApplyStatus(NetPlayer.StatusKind kind, float a, float b, Vector3 direction, GameObject source)
        {
            if (Health.IsDead || SiegeEventEnemies.Untouchable(Kind)) return;
            ApplyStatus(gameObject, kind, a, b, direction, source);
        }

        // The same for anything the server owns that has no NetPlayer (a gate).
        public static void ApplyStatus(GameObject gameObject, NetPlayer.StatusKind kind, float a, float b, Vector3 direction, GameObject source)
        {
            switch (kind)
            {
                case NetPlayer.StatusKind.Stun: Stunned.Apply(gameObject, a); break;
                case NetPlayer.StatusKind.Silence: Silenced.Apply(gameObject, a, b > 0f); break;
                case NetPlayer.StatusKind.TendonCut: Hamstrung.Apply(gameObject, a, b); break;
                case NetPlayer.StatusKind.Knockback: Knockback.Apply(gameObject, direction, a, b); break;
                case NetPlayer.StatusKind.Root: Rooted.Apply(gameObject, a); break;
                case NetPlayer.StatusKind.Slow: Slowed.Apply(gameObject, a, b, direction.x > 0f); break;
                case NetPlayer.StatusKind.Panic: Panicked.Apply(gameObject, source, a, b > 0f); break;
                case NetPlayer.StatusKind.Petrify: Petrified.Apply(gameObject, a, b, direction.x, source); break;
                case NetPlayer.StatusKind.Bleed: Bleeding.Apply(gameObject, source, a, b); break;
                case NetPlayer.StatusKind.Burn: Burning.Apply(gameObject, source, a, b); break;
                case NetPlayer.StatusKind.Poison: Poisoned.Apply(gameObject, source, Mathf.Clamp(Mathf.RoundToInt(direction.x), 1, 20), a, b); break;
                case NetPlayer.StatusKind.WispBurn: WispBurn.Apply(gameObject, source, a, b); break;
                case NetPlayer.StatusKind.HourglassMark: HourglassMark.Apply(gameObject, source, a, b); break;
                case NetPlayer.StatusKind.HourglassBurst: HourglassMark.Detonate(gameObject, source); break;
                case NetPlayer.StatusKind.Leech: Anathema.Abilities.Morcant.LeechMark.Refresh(gameObject, source, a); break;
            }
        }

        // --- Acting (server) --------------------------------------------------------------------------------------------

        // Marks the ground and strikes when it fills. The enemy stands still until then and for the attack's recovery.
        public void Begin(SiegeAttack next)
        {
            if (!simulated || SiegeGame.Current == null) return;
            CancelAttack();
            // A circle without a direction of its own: look at where it lands, or stay put when it is centred here.
            Vector3 face = next.Spec.Direction.sqrMagnitude > 0.0001f ? next.Spec.Origin + next.Spec.Direction : next.Spec.Origin;
            if ((face - transform.position).sqrMagnitude > 0.25f) Face(face);
            attack = next;
            attackId = SiegeGame.Current.StartHazard(this, next, true);
        }

        public void AttackLanded(int id)
        {
            strikePose = Time.time;
            if (id != attackId || attack == null) return;
            recoverUntil = Time.time + attack.Recovery;
            attackId = 0;
            attack = null;
        }

        // Taken off the field without being killed: what it had begun ends with it.
        public void CallOff()
        {
            CancelAttack();
            Brain?.Interrupted();
        }

        void CancelAttack()
        {
            if (attackId != 0 && SiegeGame.Current != null) SiegeGame.Current.CancelHazard(attackId);
            attackId = 0;
            attack = null;
        }

        // A boss is left open: it can't act and takes more damage. Anything lesser is simply stunned.
        public void Stagger()
        {
            if (!simulated || Health.IsDead || Staggered) return;
            if (!Opens)
            {
                Stunned.Apply(gameObject, 1.5f);
                return;
            }
            CancelAttack();
            staggerUntil = Time.time + SiegeTuning.StaggerSeconds;
            SiegeGame.Current.Fx(SiegeFxKind.Ring, new Color(1f, 0.93f, 0.55f), transform.position, 3f, 0.5f);
            SiegeGame.Current.Announce("STAGGERED", DisplayName + " is open to attack");
            Brain.Interrupted();
        }

        public void Face(Vector3 point)
        {
            Vector3 to = point - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(to);
        }

        void Update()
        {
            // The session goes a frame before the scene does, and a blow begun then would have nobody to be told to.
            if (NetGame.Instance == null) return;
            if (simulated) Simulate();
            else Follow();
            if (!NetGame.IsDedicated) Pose();
        }

        void Simulate()
        {
            if (NetGame.Frozen || Health.IsDead) return;

            if (Attacking && Disabled && attack.Interruptible)
            {
                bool channel = attack.Channel;
                CancelAttack();
                recoverUntil = Time.time + 0.5f;
                if (channel) Stagger();
                Brain.Interrupted();
            }
            if (!Attacking && Disabled) Brain.Held();

            moved = headed = false;
            bool clean = Untouched;
            // Panic and taunts take over the feet, exactly as they do for a champion.
            if (!clean && Panicked.TryGetFleeDirection(gameObject, out Vector3 flee))
            {
                if (!Attacking) Walk(flee, Panicked.MoveScale(gameObject));
            }
            else if (!Attacking && !Staggered && (clean || !Stunned.IsStunned(gameObject) && !Petrified.IsActive(gameObject))) Brain.Tick();
            else if (Attacking) Brain.TickDuringAttack();
            if (!headed) ForgetPlace(); // a marksman in range, or anybody stunned, isn't on its way there any more
            MakeRoom();

            // Whatever shoved it, it never leaves the floor.
            Vector3 p = transform.position;
            p.y = 0f;
            transform.position = SiegeMap.Keep(p, Radius);
            if (!IsBoss) FreeIfStuck();
            SiegeCrowd.Moved(this);
        }

        // --- Getting stuck --------------------------------------------------------------------------------------------------

        // A wave lasts until its last enemy is dead, so one that can't get anywhere, maybe where nobody sees it, would hold up
        // the run for good. Counted only while it tries to walk somewhere: not while it shoots, or is stunned or rooted.
        const float StuckSeconds = 10f, StuckDistance = 1f;
        Vector3 stuckAt, walkingTo;
        float stuckFor;
        bool walking, moved, headed;

        void FreeIfStuck()
        {
            if (Attacking || (transform.position - stuckAt).sqrMagnitude > StuckDistance * StuckDistance)
            {
                stuckAt = transform.position;
                stuckFor = 0f;
            }
            else if (walking && !SiegeCrowd.Queueing(this, walkingTo, 0.3f)) stuckFor += Time.deltaTime;
            walking = false;
            if (stuckFor < StuckSeconds) return;
            stuckFor = 0f;
            if (OpenFloor(out Vector3 spot)) transform.position = spot;
        }

        // The nearest spot in plain sight with room for it and a clear way on from there.
        bool OpenFloor(out Vector3 spot)
        {
            Vector3 from = transform.position;
            for (float far = 1.5f; far < 10f; far += 0.75f)
                for (int turn = 0; turn < 360; turn += 30)
                {
                    spot = from + Quaternion.Euler(0f, turn, 0f) * Vector3.forward * far;
                    if (!SiegeMap.Inside(spot, Radius) || !SiegeMap.Open(from, spot)) continue;
                    Vector3 way = SiegeMap.Next(spot, walkingTo) - spot;
                    way.y = 0f;
                    if (!Crowded(spot) && !Blocked(spot, way.normalized, Mathf.Min(way.magnitude, 3f))) return true;
                }
            spot = from;
            return false;
        }

        // Scenery or anybody else within its own width.
        bool Crowded(Vector3 spot)
        {
            foreach (Collider c in Physics.OverlapSphere(spot + Vector3.up, Mathf.Min(Radius + 0.1f, 0.9f), ~0, QueryTriggerInteraction.Ignore))
                if (!c.transform.IsChildOf(transform)) return true;
            return false;
        }

        const float Probe = 1.5f, SlipProbe = 0.5f;
        static readonly float[] Detours = { 0f, 35f, -35f, 70f, -70f, 105f, -105f }, Slips = { 35f, -35f, 70f, -70f, 105f, -105f, 140f, -140f };
        static readonly RaycastHit[] hits = new RaycastHit[16];
        float detourSide = 1f, detourUntil, probe = Probe;
        bool throughShrine, squeezing; // the last step into a ring, shoulder to shoulder

        // Finding the way means feeling along the walls of the lanes, and was half of what a crowd on the march cost. It holds
        // for a moment: the next bend is nowhere else a fifth of a second later. Somebody in plain sight is followed as they move.
        const float RouteSeconds = 0.2f;
        Vector3 routeGoal, routeVia;
        float routeUntil;
        bool routed, inSight;

        Vector3 Via(Vector3 point)
        {
            Vector3 left = routeVia - transform.position;
            left.y = 0f;
            if (!routed || Time.time >= routeUntil || (point - routeGoal).sqrMagnitude > 1f || !inSight && left.sqrMagnitude < 0.5f)
            {
                if (routed) routeUntil = Time.time + RouteSeconds; // the first time it keeps to its own beat (Create)
                routed = true;
                routeVia = SiegeMap.Next(transform.position, point);
                routeGoal = point;
                left = routeVia - point;
                left.y = 0f;
                inSight = left.sqrMagnitude < 0.01f;
            }
            return inSight ? point : routeVia;
        }

        // Walks toward a point, by way of the lanes (SiegeMap.Next), round scenery and without stacking on other enemies.
        // Near its goal it looks for a place to stand in the ring round it (SiegeEnemy.Places). Returns true once within `stop`.
        public bool WalkTo(Vector3 point, float stop, float speedScale = 1f)
        {
            headed = true;
            Vector3 to = point - transform.position;
            to.y = 0f;
            float distance = to.magnitude;
            if (distance <= stop)
            {
                ForgetPlace();
                return true;
            }
            walking = false;
            if (Recovering) return false;
            // Only what stands between it and the target counts: not a wall behind the target, nor the shrine it is after.
            probe = Mathf.Min(Probe, distance);
            throughShrine = SiegeGame.Current != null && SiegeGame.Current.Shrine != null
                            && (SiegeGame.Current.Shrine.transform.position - point).sqrMagnitude < 1f;
            Vector3 way = Via(point) - transform.position;
            way.y = 0f;
            if (inSight) way = ToPlace(point, to, distance, stop);
            else ForgetPlace();
            squeezing = distance < stop + 0.3f;
            if (way.sqrMagnitude > 0f)
            {
                // Hardly further than it takes: in one long frame a whole step could end inside the shrine. A usual frame's step
                // is shorter than this ever allows.
                walking = Walk(way.normalized, speedScale, Mathf.Max(distance - stop, 0.1f));
            }
            else Turn(to);
            squeezing = false;
            walkingTo = point;
            probe = Probe;
            throughShrine = false;
            return false;
        }

        // Returns whether it was free to move, not whether it got anywhere.
        public bool Walk(Vector3 direction, float speedScale = 1f, float furthest = float.MaxValue)
        {
            bool clean = Untouched;
            if (!clean && (Rooted.IsRooted(gameObject) || GetComponent<Knockback>() != null) || Recovering) return false;
            float speed = SiegeTuning.SpeedOf(Kind, Theme) * speedScale * ReflectDome.SlowMultiplier(gameObject)
                          * (clean ? 1f : Slowed.Multiplier(gameObject) * (TryGetComponent(out Hamstrung maimed) ? maimed.SpeedMultiplier : 1f))
                          * (SiegeGame.Current != null ? SiegeGame.Current.Modifiers.EnemySpeed : 1f);
            float step = Mathf.Min(speed * Time.deltaTime, furthest);
            if (step <= 0f) return false;

            Vector3 heading = Steer(direction);
            Vector3 move = Vector3.ClampMagnitude(heading + SiegeCrowd.Apart(this, squeezing, out _) * 1.2f, 1f);
            // Pressed back as hard as it pushes on: it stands, or it would tremble there.
            if (move.sqrMagnitude > 0.04f && !Blocked(move.normalized, step + 0.05f)) transform.position += move * step;
            Turn(heading);
            moved = true;
            return true;
        }

        void Turn(Vector3 heading)
        {
            heading.y = 0f;
            if (heading.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(heading), 540f * Time.deltaTime);
        }

        // Straight on if the way is clear, otherwise the nearest clear angle, keeping to one side so it doesn't dither.
        Vector3 Steer(Vector3 direction)
        {
            if (Clear(direction, Detours, probe, out Vector3 heading)) return heading;
            // Shoved in behind a drum, a brute has that in front of it and the wall at its back, and no way is clear for long.
            // Then it slips out sideways, step by step: turning round would only press it against the wall.
            if (Clear(direction, Slips, Mathf.Min(SlipProbe, probe), out heading)) return heading;
            detourSide = -detourSide;
            detourUntil = 0f;
            return -direction;
        }

        bool Clear(Vector3 direction, float[] angles, float distance, out Vector3 heading)
        {
            foreach (float turn in angles)
            {
                float angle = turn * detourSide;
                if (turn < 0f && Time.time < detourUntil) continue;
                heading = Quaternion.Euler(0f, angle, 0f) * direction;
                if (Blocked(heading, distance)) continue;
                if (turn != 0f)
                {
                    detourSide = Mathf.Sign(angle);
                    detourUntil = Time.time + 0.8f;
                }
                return true;
            }
            heading = direction;
            return false;
        }

        // Scenery only: champions and other enemies don't count.
        public bool Blocked(Vector3 direction, float distance) => Blocked(transform.position, direction, distance);

        bool Blocked(Vector3 from, Vector3 direction, float distance)
        {
            if (direction.sqrMagnitude < 0.0001f) return true;
            float r = Mathf.Min(Radius, 0.7f) * 0.9f;
            from += Vector3.up;
            int count = Physics.SphereCastNonAlloc(from, r, direction, hits, distance, ~(1 << Layer), QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (hits[i].collider.GetComponentInParent<Health>() != null) continue;
                if (throughShrine && hits[i].collider.TryGetComponent(out SiegeShrine _)) continue;
                // A shove can press a wide body closer to scenery than it would walk. Only the ways further in are closed to it
                // then: if all of them were, it would stay there for good.
                if (hits[i].distance <= 0f && Vector3.Dot(direction, hits[i].collider.ClosestPoint(from) - from) <= 0f) continue;
                return true;
            }
            return false;
        }

        // --- Shown on every machine -------------------------------------------------------------------------------------

        float windupStart, windupSeconds, strikePose = -10f;

        // `own`: the blow it stands still for, not one of the marks it lays down beside or after it. A boss lays many of those, at any
        // time, and swings only for its own; a common enemy with several marks swings for each.
        public void ShowWindup(int hazard, float seconds, bool own)
        {
            if (!own && IsBoss && Figure != null) return;
            shownHazard = hazard;
            windupStart = Time.time;
            windupSeconds = seconds;
        }

        // A hazard was called off. Joined machines learn from this that a boss has stopped swinging.
        public void HazardCancelled(int hazard)
        {
            if (hazard == shownHazard && IsBoss) stoppedWindup = windupStart;
        }

        // The model it wears, if it has one (SiegeModels.Show); set by whoever builds the body, and taken off it when it is killed.
        public SiegeModelHandle Figure;
        Vector3 stoodAt;
        float pace, shownWindup, stoppedWindup = -1f, raised;
        int shownHazard;
        // Nobody walks this fast: it is charging.
        const float ChargePace = 8f;

        void PoseFigure()
        {
            Vector3 gone = transform.position - stoodAt;
            stoodAt = transform.position;
            if (Time.deltaTime <= 0f) return;
            gone.y = 0f;
            // What it really covers, evened out: shoulder to shoulder in a crowd it gets on by fits and starts. A leap to where
            // it belongs (a snapshot after a gap, or freed from a corner) isn't walking.
            float now = gone.magnitude / Time.deltaTime;
            pace = now > 20f ? 0f : Mathf.Lerp(pace, now, 1f - Mathf.Exp(-12f * Time.deltaTime));

            // A boss's heavy blow comes down even while it is stunned, and must be seen to.
            bool dazed = !Untouched && (Stunned.HasStun(gameObject) || Petrified.IsActive(gameObject)) && !(IsBoss && SiegeHazard.Pending(shownHazard));
            if (windupStart != shownWindup)
            {
                shownWindup = windupStart;
                Figure.Attack(windupSeconds, raised);
            }
            if (IsBoss) PoseBoss();
            bool calledOff = windupStart == stoppedWindup || simulated && !Attacking && strikePose < windupStart && Time.time < windupStart + windupSeconds;
            if (dazed || calledOff) Figure.Cancel();
            if (pace > 0.35f) Figure.Move(pace);
            else if (pace < 0.2f) Figure.Idle();
            Figure.Advance(Time.deltaTime * (dazed ? 0.15f : 1f));
        }

        // What a boss adds to its clips: it slumps and sways while it is open after a stagger, leans back while its weapon is held up
        // through a long wind-up or a channel, and runs down the lane of a charge instead of finishing the swing that began it.
        void PoseBoss()
        {
            bool charging = pace > ChargePace && !Figure.WindingUp;
            if (Staggered || charging) Figure.Cancel();
            float pitch = Staggered ? 24f + Mathf.Sin(Time.time * 9f) * 5f : charging ? 14f : Figure.Holding ? -5f + Mathf.Sin(Time.time * 6f) * 2f : 0f;
            pitch = Mathf.MoveTowards(posed, pitch, 160f * Time.deltaTime);
            if (pitch == posed) return;
            posed = pitch;
            Body.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        // Placeholder animation: rear back through the wind-up, pitch forward on the strike, slump while staggered.
        void Pose()
        {
            if (Figure != null)
            {
                PoseFigure();
                return;
            }
            float pitch = 0f;
            float since = Time.time - strikePose;
            if (Staggered) pitch = 22f + Mathf.Sin(Time.time * 9f) * 5f;
            else if (since < 0.25f) pitch = Mathf.Lerp(30f, 0f, since / 0.25f);
            else if (Time.time < windupStart + windupSeconds && (!simulated || Attacking)) pitch = -20f * Mathf.Clamp01((Time.time - windupStart) / windupSeconds);
            if (pitch == posed) return;
            posed = pitch;
            Body.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        float posed;

        // --- Snapshots --------------------------------------------------------------------------------------------------

        const int FlagStun = 1, FlagRoot = 2, FlagPanic = 4, FlagBurn = 8, FlagBleed = 16, FlagPoison = 32, FlagWispBurn = 64, FlagHourglass = 128,
                  FlagPetrify = 256, FlagStagger = 512;

        Vector3 targetPosition;
        float targetYaw;
        int shownFlags;

        public int ReadFlags() => (Untouched ? 0 : ReadFlags(gameObject)) | (Staggered ? FlagStagger : 0);

        // What the other machines should draw on something the server owns that has no NetPlayer.
        public static int ReadFlags(GameObject gameObject)
        {
            int f = 0;
            if (Stunned.HasStun(gameObject)) f |= FlagStun;
            if (Rooted.IsRooted(gameObject)) f |= FlagRoot;
            if (Panicked.IsPanicked(gameObject)) f |= FlagPanic;
            if (Burning.IsBurning(gameObject)) f |= FlagBurn;
            if (Bleeding.IsBleedingForReal(gameObject)) f |= FlagBleed;
            if (Poisoned.IsPoisoned(gameObject)) f |= FlagPoison;
            if (WispBurn.IsBurning(gameObject)) f |= FlagWispBurn;
            if (HourglassMark.IsMarked(gameObject)) f |= FlagHourglass;
            if (Petrified.IsActive(gameObject)) f |= FlagPetrify;
            return f;
        }

        public void ReceiveSnapshot(Vector3 position, float yaw, float health, int flags)
        {
            targetPosition = position;
            targetYaw = yaw;
            // A death always comes as its own message, so a snapshot never kills.
            Health.SyncFromNetwork(Mathf.Max(1f, health), 0f, 0f, 0f);
            ShowFlags(gameObject, flags ^ shownFlags, flags);
            shownFlags = flags;
        }

        // Draws what ReadFlags found on the server's copy. Of `changed`, the bits that differ from what is drawn now.
        public static void ShowFlags(GameObject gameObject, int changed, int flags)
        {
            if (changed == 0) return; // as nearly always, and each line below makes a delegate: thousands a second in a crowd
            Toggle<Stunned>(gameObject, changed, flags, FlagStun, Stunned.ShowReplica);
            Toggle<Rooted>(gameObject, changed, flags, FlagRoot, Rooted.ShowReplica);
            Toggle<Panicked>(gameObject, changed, flags, FlagPanic, Panicked.ShowReplica);
            Toggle<Burning>(gameObject, changed, flags, FlagBurn, Burning.ShowReplica);
            Toggle<Bleeding>(gameObject, changed, flags, FlagBleed, Bleeding.ShowReplica);
            Toggle<Poisoned>(gameObject, changed, flags, FlagPoison, Poisoned.ShowReplica);
            Toggle<WispBurn>(gameObject, changed, flags, FlagWispBurn, WispBurn.ShowReplica);
            Toggle<HourglassMark>(gameObject, changed, flags, FlagHourglass, HourglassMark.ShowReplica);
            Toggle<Petrified>(gameObject, changed, flags, FlagPetrify, Petrified.ShowReplica);
            if ((changed & FlagStun) != 0 && (flags & FlagStun) == 0 && gameObject.TryGetComponent(out StunFx stars)) Destroy(stars);
        }

        static void Toggle<T>(GameObject gameObject, int changed, int flags, int bit, System.Action<GameObject> show) where T : Component
        {
            if ((changed & bit) == 0) return;
            if ((flags & bit) != 0) show(gameObject);
            else if (gameObject.TryGetComponent(out T existing)) Destroy(existing);
        }

        void Follow()
        {
            float k = 1f - Mathf.Exp(-14f * Time.deltaTime);
            transform.position = (targetPosition - transform.position).sqrMagnitude > 25f ? targetPosition : Vector3.Lerp(transform.position, targetPosition, k);
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(0f, targetYaw, 0f), k);
        }
    }
}
