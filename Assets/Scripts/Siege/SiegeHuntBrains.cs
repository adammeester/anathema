using System.Collections.Generic;
using Anathema.Combat;
using Anathema.Net;
using UnityEngine;

namespace Anathema.Siege
{
    // The Wild Hunt: fast and fragile. It tests dodging and reacting. Its attacks go down narrow lines and carry the attacker
    // along, so a step aside is enough, and whoever misses stands open.
    public static class SiegeHuntBrains
    {
        public static SiegeBrain For(SiegeEnemyKind kind, bool elite)
        {
            switch (kind)
            {
                case SiegeEnemyKind.Marksman: return new HuntMarksman();
                case SiegeEnemyKind.Brute: return new HuntBrute(elite);
                default: return new HuntSwarmer();
            }
        }
    }

    // Moving in a straight line as part of an attack. The way is measured before it is marked, and it is never left or
    // overshot, however long a frame takes. A stun or its like ends it (DropPlans), and so does a root.
    public abstract class HuntBrain : SiegePatternBrain
    {
        Vector3 dashFrom, dashWay;
        float dashRun, dashDone, dashSpeed;

        protected bool Dashing { get; private set; }
        protected Vector3 DashEnd => dashFrom + dashWay * dashRun;
        protected float DashDone => dashDone;
        protected bool HeldFast => Rooted.IsRooted(Me.gameObject);

        protected void Dash(Vector3 way, float run, float speed)
        {
            dashFrom = At;
            dashWay = way;
            dashRun = run;
            dashSpeed = speed;
            dashDone = 0f;
            Dashing = run > 0.01f;
        }

        protected void EndDash() => Dashing = false;

        // Whatever has come into the way since it was marked: how much of this step is left.
        protected virtual float StepBefore(Vector3 way, float step) => step;

        // One frame of it. Returns how far it got; the last step ends it.
        protected float DashOn()
        {
            float want = Mathf.Min(dashSpeed * Time.deltaTime, dashRun - dashDone), step = want;
            if (HeldFast || Me.Blocked(dashWay, step + 0.05f)) step = 0f;
            else step = StepBefore(dashWay, step);
            dashDone += step;
            // From where it began, not from where it is: nobody it brushes past turns it aside.
            if (step > 0f) Me.transform.position = dashFrom + dashWay * dashDone;
            if (step < want || dashDone >= dashRun - 0.001f) Dashing = false;
            return step;
        }

        protected override void DropPlans()
        {
            base.DropPlans();
            Dashing = false;
        }
    }

    // Runs at the shrine, or at a player who comes close, as every swarmer does and in the same rings. The last bit of the way it
    // springs: a narrow lane fills, and it lands in front of whoever stood there as the lane strikes. A step aside is enough,
    // and it needs a moment to gather itself, in which a hero who walks on gets further ahead than it catches up in several
    // seconds. That is what keeps something faster than a champion fair. Already in front of its prey it snaps down the same lane.
    public class HuntSwarmer : HuntBrain
    {
        const float NoticeRange = 5f, LetGoRange = 5.6f, Reach = 1.6f; // as the Choir's
        const float Spring = 1.7f, ShortSpring = 0.4f;                // furthest beyond its reach, and what isn't worth it
        const float Within = 0.1f;                                    // it lands this far inside its reach
        const float SpringSpeed = 12f, HeroRoom = 1f;                 // it never gets closer to a hero than that by itself
        const float Windup = 0.55f, Recovery = 0.75f, Damage = 4.3f, Width = 0.9f, Beyond = 1.9f;
        const float LookSeconds = 0.15f;                              // those who wait behind others ask this often for a way through

        bool chasing;
        float nextLook, springAt;

        protected override void Think()
        {
            if (Dashing) Leap();
            NetPlayer player = Nearest(chasing ? LetGoRange : NoticeRange);
            chasing = player != null;
            Vector3 target = player != null ? player.transform.position : Game.Shrine.transform.position;
            float reach = player != null ? Reach : SiegeShrine.Radius + 0.9f;
            // It looks for a spring before it takes the next step, or in a long frame it would walk past the moment for one.
            if (!SpringFrom(target, reach, player != null, out float run) && !Me.WalkTo(target, reach) || !Me.Ready) return;

            Vector3 aim = Toward(target);
            float blow = Damage * SiegeTuning.SwarmerStrength(Game.StrengthWave); // lighter the more of them come
            Me.Begin(new SiegeAttack
            {
                Spec = LineTo(aim, run + Beyond, Width, Windup),
                Damage = blow,
                ShrineDamage = SiegeTuning.SwarmerShrineDamage(Game.StrengthWave, Damage),
                Recovery = Recovery,
            });
            Dash(aim, run, SpringSpeed);
            springAt = Time.time + Windup - run / SpringSpeed; // it arrives with the blow
        }

        // Whether it is as far away as it springs from and has the room for it. `run`: how far.
        bool SpringFrom(Vector3 target, float reach, bool atHero, out float run)
        {
            float distance = Flat(At, target);
            run = 0f;
            if (distance > reach + Spring || distance < reach + ShortSpring || Time.time < nextLook || !Me.Ready || HeldFast) return false;
            nextLook = Time.time + LookSeconds;
            if (!RoomToLand(Toward(target), distance - reach + Within, atHero)) return false;
            run = distance - reach + Within;
            return true;
        }

        public override void TickDuringAttack()
        {
            base.TickDuringAttack();
            if (!Dashing) return;
            // Rooted before it was off the ground: it can't get to where the lane says it will strike.
            if (HeldFast) Me.CallOff();
            else Leap();
        }

        void Leap()
        {
            if (Time.time >= springAt) DashOn();
        }

        // A hero who comes to meet it stops it short.
        protected override float StepBefore(Vector3 way, float step)
        {
            for (int i = 0; i < NetPlayer.All.Count; i++)
            {
                NetPlayer p = NetPlayer.All[i];
                if (p != null && !p.Health.IsDead) step = SiegeBossBrain.RunBefore(At, way, step, p.transform.position, HeroRoom);
            }
            return step;
        }

        // Floor all the way, nobody of its own on it, and a place at the end where nobody else stands or is about to land.
        // Otherwise it walks on, or waits its turn behind the others: a crowd that sprang into itself would never come to rest.
        // Somebody only on their way there loses the place to it, unless it is the very same, and looks for another.
        bool RoomToLand(Vector3 aim, float run, bool atHero)
        {
            Vector3 land = At + aim * run;
            foreach (SiegeEnemy e in SiegeEnemy.All)
            {
                if (e == null || ReferenceEquals(e, Me) || e.Health.IsDead) continue;
                float room = Me.Radius + e.Radius;
                Vector3 at = e.transform.position, to = at - At;
                to.y = 0f;
                if (to.sqrMagnitude > (run + room) * (run + room) && !e.HasPlace) continue;
                float along = Vector3.Dot(to, aim), aside = (to - aim * along).magnitude;
                if (along > 0.1f && along < run && aside < room * 0.8f) return false;
                if (Flat(at, land) < room || e.HasPlace && Flat(e.Place, land) < room * 0.5f) return false;
                if (e.Brain is HuntSwarmer other && other.Dashing && Flat(other.DashEnd, land) < room) return false;
            }
            if (atHero && SiegeBossBrain.RunBefore(At, aim, run, Game.Shrine.transform.position, SiegeShrine.Radius + Me.Radius + 0.1f) < run) return false;
            return SiegeMap.Run(At, aim, run, Me.Radius) >= run && !Me.Blocked(aim, run);
        }
    }

    // Two quick shots, each down a thin line of its own, the second aimed anew: one step aside isn't enough, it takes two. Then
    // it runs to another spot round the hero before it shoots again, so it has to be read afresh every time. It never runs for longer
    // than a moment, and with no better spot to go to it stays and shoots from where it is. With nobody in range it shoots
    // at the shrine in the same way, but stays where it stands.
    public class HuntMarksman : HuntBrain
    {
        const float Range = 11f, Beyond = 3f;
        const float FirstWindup = 0.75f, SecondWindup = 0.6f, Between = 0.1f, Follow = 0.4f;
        const float Damage = 7f, ShrineDamage = 3.5f, BoltSpeed = 20f, BoltRadius = 0.25f, Width = 0.3f;
        const float MoveSeconds = 1f, GiveUpSeconds = 1.6f;   // at least and at most between two volleys, once it is free to move
        const float Way = 3.6f, Closest = 6f, Furthest = 10f; // how far it goes, and how far from the hero to
        const float ShrineRest = 0.95f;

        bool second, moving;
        float restUntil, giveUpAt;
        Vector3 spot;

        protected override void Think()
        {
            NetPlayer player = Nearest(Range + 2f);
            if (second)
            {
                if (!Me.Ready) return;
                second = false;
                // Out of sight since the first: there is nothing to aim the second one at, and it moves on.
                if (player == null ? Flat(At, Game.Shrine.transform.position) <= Range : HasShot(player.transform.position, Flat(At, player.transform.position)))
                    Shoot(player, SecondWindup, Follow);
                MoveOn(player);
                return;
            }
            if (moving)
            {
                if (Me.Recovering) return;
                if (giveUpAt == 0f) giveUpAt = Time.time + GiveUpSeconds;
                if (player != null && Time.time < giveUpAt && !Me.WalkTo(spot, 0.3f)) return;
                moving = false;
            }
            if (Time.time < restUntil) return;

            Vector3 target = player != null ? player.transform.position : Game.Shrine.transform.position;
            float distance = Flat(target, At);
            if (player == null)
            {
                if (!Me.WalkTo(target, Range - 1f)) return;
            }
            else if (!HasShot(target, distance))
            {
                // Until it has a shot, however near they are (see MarksmanBrain).
                Me.WalkTo(target, distance > Range && Clear(target, distance) ? Range : 0f);
                return;
            }
            if (!Me.Ready) return;
            Shoot(player, FirstWindup, Between);
            second = true;
        }

        bool Clear(Vector3 target, float distance) => SiegeMap.Open(At, target) && !Me.Blocked(Toward(target), distance);
        bool HasShot(Vector3 target, float distance) => distance <= Range && Clear(target, distance);

        void Shoot(NetPlayer player, float windup, float recovery)
        {
            if (player == null)
            {
                Vector3 shrine = Game.Shrine.transform.position;
                Me.Begin(new SiegeAttack
                {
                    Spec = LineTo(Toward(shrine), Flat(At, shrine), Width + 0.05f, windup),
                    Damage = Damage, // anyone who steps into the line of fire is hit too
                    ShrineDamage = ShrineDamage,
                    Recovery = recovery,
                });
                return;
            }
            Vector3 aim = Toward(player.transform.position);
            Me.Begin(new SiegeAttack
            {
                Spec = LineTo(aim, Range + Beyond, Width, windup),
                Recovery = recovery,
                Struck = () => Game.Shoot(Me, aim, Damage, BoltSpeed, Range + Beyond, BoltRadius),
            });
        }

        // Sideways round the hero, to either side, and off to a decent distance if they have come close.
        void MoveOn(NetPlayer player)
        {
            float free = Me.Attacking ? SecondWindup + Follow : 0f;
            restUntil = Time.time + free + (player != null ? MoveSeconds : ShrineRest);
            if (player == null) return;
            Vector3 hero = player.transform.position, side = At - hero;
            side.y = hero.y = 0f;
            float distance = side.magnitude, far = Mathf.Clamp(distance, Closest, Furthest), turn = Way / far * Mathf.Rad2Deg;
            side = distance > 0.1f ? side / distance : Vector3.forward;
            if (Random.value < 0.5f) turn = -turn;
            for (int i = 0; i < 4 && !moving; i++)
            {
                spot = hero + Quaternion.Euler(0f, turn * (i < 2 ? 1f : 0.55f) * (i % 2 == 0 ? 1f : -1f), 0f) * side * far;
                moving = Suits(spot, hero);
            }
            // Pressed into a corner, where no such place is left: out past whoever is at its throat.
            for (int i = 0; i < 6 && !moving; i++)
            {
                spot = At + Quaternion.Euler(0f, (50f + i / 2 * 40f) * (i % 2 == 0 ? Mathf.Sign(turn) : -Mathf.Sign(turn)), 0f) * side * Way;
                moving = Suits(spot, hero);
            }
            giveUpAt = 0f; // it isn't free to go yet
        }

        static readonly RaycastHit[] hits = new RaycastHit[16];

        // Open floor, a straight way there, and a clear shot from it.
        bool Suits(Vector3 at, Vector3 hero)
        {
            if (!SiegeMap.Inside(at, Me.Radius) || !SiegeMap.Open(At, at) || Me.Blocked(Toward(at), Flat(At, at)) || !SiegeMap.Open(at, hero)) return false;
            Vector3 way = hero - at;
            int count = Physics.SphereCastNonAlloc(at + Vector3.up, Me.Radius * 0.9f, way.normalized, hits, way.magnitude, ~(1 << SiegeEnemy.Layer), QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (hits[i].collider.GetComponentInParent<Health>() == null) return false;
            return true;
        }

        protected override void DropPlans()
        {
            base.DropPlans();
            second = moving = false;
        }
    }

    // Lowers its head and marks a lane, then runs down it and through whoever is still there. The blow lands as it reaches them,
    // so a counter is timed on the brute itself. A step aside is enough, and it stands open at the far end. Close up, without
    // a clear run, and against the shrine it gores what is in front of it instead.
    //
    // An elite turns round at the end of its charge and comes straight back, aimed anew. Only then does it stand open, for longer.
    public class HuntBrute : HuntBrain
    {
        const float NoticeRange = 9f, TooClose = 3f, GoreFrom = 2.4f, LookSeconds = 0.25f;
        const float Speed = 14f, PastThem = 3f, Margin = 0.1f; // a lane is this much wider than the brute, on either side
        const float Windup = 1f, Open = 1.35f, Damage = 28f;
        // For each of its two charges: the second comes too soon after the first for most to get out of both.
        const float EliteDamage = 18f, TurnRound = 0.1f, SecondWindup = 0.75f, EliteOpen = 2f;
        const float GoreDamage = 30f, GoreWindup = 1.1f, GoreRecovery = 1.4f, GoreReach = 3.4f, GoreAngle = 100f, GoreShrineDamage = 20f;

        readonly bool elite;
        readonly List<NetPlayer> trampled = new List<NetPlayer>();
        HazardSpec lane;
        float laneDamage, nextLook, restUntil;
        bool again; // an elite's second charge is still to come
        bool pawing; // the attack it has begun is a charge

        public HuntBrute(bool elite) => this.elite = elite;

        protected override void Think()
        {
            if (Dashing)
            {
                Trample(DashOn());
                return;
            }
            if (Time.time < restUntil) return;
            NetPlayer player = Nearest(NoticeRange);
            if (again)
            {
                if (!Me.Ready) return;
                again = false;
                if (player == null || !TryCharge(player.transform.position, SecondWindup, EliteOpen, false)) restUntil = Time.time + EliteOpen;
                return;
            }

            Vector3 target = player != null ? player.transform.position : Game.Shrine.transform.position;
            if (player != null && Me.Ready && Time.time >= nextLook && Flat(At, target) >= TooClose)
            {
                nextLook = Time.time + LookSeconds;
                if (TryCharge(target, Windup, elite ? TurnRound : Open, elite)) return;
            }
            if (!Me.WalkTo(target, player != null ? GoreFrom : SiegeShrine.Radius + 1.4f) || !Me.Ready) return;
            pawing = false;
            Vector3 from = At;
            Me.Begin(new SiegeAttack
            {
                Spec = HazardSpec.Cone(from, Toward(target), GoreReach, GoreAngle, GoreWindup).Tinted(HazardSpec.Heavy),
                Damage = GoreDamage,
                ShrineDamage = GoreShrineDamage,
                Heavy = true,
                Recovery = GoreRecovery,
                Riders = (victim, hit) => hit.WithKnockback(victim.transform.position - from, 3f, 0.25f),
            });
        }

        // False if it is rooted, or scenery, the shrine or the end of the floor is in the way.
        bool TryCharge(Vector3 target, float windup, float open, bool andAgain)
        {
            if (HeldFast) return false;
            Vector3 aim = Toward(target);
            float distance = Flat(target, At), run = ClearRun(aim, distance + PastThem);
            if (run + Me.Radius < distance) return false;

            pawing = true;
            HazardSpec marked = LineTo(aim, run + Me.Radius, (Me.Radius + Margin) * 2f, windup).Tinted(HazardSpec.Heavy);
            Me.Begin(new SiegeAttack
            {
                Spec = marked,
                Recovery = run / Speed + open,
                Struck = () =>
                {
                    lane = marked;
                    laneDamage = elite ? EliteDamage * SiegeTuning.EliteDamage : Damage;
                    trampled.Clear();
                    Dash(aim, run, Speed);
                    again = andAgain;
                },
            });
            return true;
        }

        public override void TickDuringAttack()
        {
            base.TickDuringAttack();
            // Rooted while it pawed the ground: no charge will come of it. (A gore needs no feet.)
            if (pawing && HeldFast) Me.CallOff();
        }

        void Trample(float step)
        {
            for (int i = 0; i < NetPlayer.All.Count; i++)
            {
                NetPlayer p = NetPlayer.All[i];
                if (p == null || p.Health.IsDead || trampled.Contains(p) || !lane.Contains(p.transform.position)) continue;
                Vector3 to = p.transform.position - lane.Origin;
                float along = Vector3.Dot(to, lane.Direction);
                if (along > DashDone + Me.Radius + 0.3f || along < DashDone - step - Me.Radius) continue;
                trampled.Add(p);
                // Thrown out of the lane rather than along it, or it would push them ahead of itself.
                Vector3 side = Vector3.Cross(Vector3.up, lane.Direction);
                Vector3 away = lane.Direction * 0.5f + (Vector3.Dot(to, side) < 0f ? -side : side);
                bool saved = p.Health.LastStandRunning, turned = false;
                p.Health.Strike(Hit.Direct(laneDamage * Game.DamageScaleOf(Me)).WithKnockback(away, 3f, 0.25f), Me.gameObject, landed =>
                {
                    if (landed || saved) return;
                    // Turned aside: the same rule as for any heavy blow (see SiegeHazard.Resolve).
                    turned = true;
                    EndDash();
                    again = false;
                    Me.Stagger();
                }, true);
                if (turned || Me.Health.IsDead) return;
            }
        }

        float ClearRun(Vector3 aim, float want)
        {
            want = SiegeMap.Run(At, aim, want, Me.Radius);
            want = SiegeBossBrain.RunBefore(At, aim, want, Game.Shrine.transform.position, SiegeShrine.Radius + Me.Radius + 0.1f);
            for (; want > 0f; want -= 0.5f)
                if (!Me.Blocked(aim, want)) return want;
            return 0f;
        }

        protected override void DropPlans()
        {
            base.DropPlans();
            again = false;
        }
    }
}
