using System;
using System.Collections.Generic;
using Anathema.Combat;
using Anathema.Net;
using UnityEngine;

namespace Anathema.Siege
{
    // What the bosses have in common: chained and timed blows, extra marked ground, the charge, the volley, the
    // bombardment, the channel, and turning on the shrine. Runs on the server only, like every brain.
    //
    // The numbers in the brains are before the framework's growth over the waves (SiegeTuning.DamageGrowth): they are chosen
    // so that the heaviest single blow takes about a quarter of a hero's health with it: 60 on wave 5, 85 on wave 10 and 125
    // on wave 15. The one exception is Devastate, which takes most of it but leaves clear ground to stand on.
    //
    // What a boss does with the arena itself (rocks, walls of beams, the storm, pools, nests) is in SiegeBossBrain.Arena.
    public abstract partial class SiegeBossBrain : SiegeBrain
    {
        protected const float ShrineEvery = 24f; // seconds between turns on the shrine while players keep it busy
        const float InTheWay = 5f;               // closer than this, a player stops it on its way down a lane

        struct Timed
        {
            public float At;
            public Action Do;
        }

        readonly List<Timed> timed = new List<Timed>();
        readonly List<KeyValuePair<int, float>> extras = new List<KeyValuePair<int, float>>(); // hazard id, when it strikes
        readonly System.Random random = new System.Random();
        Action followUp;
        float followBy, pauseUntil, shrineAt;

        protected Vector3 ShrineAt => Game.Shrine.transform.position;
        // In the finale it turns on the shrine for having struck a player, and not by the clock: players who avoid its blows can
        // take as long as they need, and every mistake costs the shrine something as well.
        protected bool ShrineDue => Game.InFinale ? landed : Time.time >= shrineAt;
        bool landed;
        // Free to begin a marked blow: not mid-blow, not open after one, done walking about, and with no basics to come first.
        protected bool MayAct => Me.Ready && Time.time >= pauseUntil && !holding;

        protected override void Started()
        {
            shrineAt = Time.time + ShrineEvery;
            nextBasic = Time.time + BasicGrace;
            // The framework only calls off the blow the boss itself was winding up.
            Me.Health.Died += (_, __) =>
            {
                DropPlans();
                Health.DamageResolved -= Landed;
            };
            Health.DamageResolved += Landed;
        }

        void Landed(Health victim, float dealt, GameObject source)
        {
            if (Me == null) Health.DamageResolved -= Landed; // the run ended with it still standing
            // Not for a basic attack: the shrine must only pay for what could have been walked out of.
            else if (dealt > 0f && !victim.ResolvingBasic && source == Me.gameObject && victim.TryGetComponent(out NetPlayer _)) landed = true;
        }

        public sealed override void Tick()
        {
            if (Game == null || Game.Shrine == null) return;
            channelling = holding = false;
            if (Me.Disabled) timed.Clear(); // silenced between two volleys: the second never comes
            RunTimed();
            if (Charging()) return;
            if (followUp != null)
            {
                // A stun or silence between two blows breaks the chain, even though the blows themselves can't be stopped.
                if (Me.Disabled || Time.time > followBy) followUp = null;
                else
                {
                    if (!Me.Ready) return;
                    Action next = followUp;
                    followUp = null;
                    next();
                    return;
                }
            }
            Think();
            BasicIfIdle();
        }

        protected abstract void Think();

        public override void TickDuringAttack()
        {
            if (Game == null || Game.Shrine == null) return;
            RunTimed();
            Leap();
            if (swinging) DuringBasic();
            if (!channelling || Time.time < nextBeam) return;
            // The whole floor is filling up: the beam shows who is doing it.
            nextBeam = Time.time + 0.4f;
            Game.Fx(SiegeFxKind.Beam, HazardSpec.Channel, At + Vector3.up * 3f, 0.45f, 0.5f, Game.InFinale ? At + Vector3.up * 14f : ShrineAt + Vector3.up * 2.9f);
        }

        // Staggered, or its attack was stopped: everything else it had going stops as well, so the opening is a real one.
        public override void Interrupted() => DropPlans();

        void DropPlans()
        {
            timed.Clear();
            followUp = null;
            charging = false;
            channelling = false;
            leapEnds = 0f;
            swinging = false;
            marksUntil = 0f;
            if (Game != null)
                foreach (KeyValuePair<int, float> e in extras)
                    if (e.Value > Time.time - 0.1f) Game.CancelHazard(e.Key);
            extras.Clear();
        }

        // --- Building blocks ---------------------------------------------------------------------------------------------

        // Every time a boss takes over a blow goes through here, so a harder run can shorten them all alike (SiegeDifficulty):
        // blows laid down together stay in step.
        float Paced(float seconds) => seconds * Game.BossTime;

        // Begins an attack. `pause`: how long it only walks about once it has recovered.
        protected void Act(SiegeAttack attack, float pause = 0f)
        {
            atShrine = nextAtShrine;
            nextAtShrine = false;
            owed = Basic.Between;
            SpareShrine(attack);
            attack.Spec.Windup = Paced(attack.Spec.Windup);
            attack.Recovery = Paced(attack.Recovery);
            Me.Begin(attack);
            pauseUntil = Time.time + attack.Spec.Windup + attack.Recovery + Paced(pause);
        }

        // More marked ground laid down beside the attack in progress. It doesn't hold the boss in place.
        protected void Extra(SiegeAttack attack)
        {
            SpareShrine(attack);
            attack.Spec.Windup = Paced(attack.Spec.Windup);
            extras.RemoveAll(e => e.Value < Time.time - 0.1f);
            // A wall on its way is called off with everything else it had going, too.
            extras.Add(new KeyValuePair<int, float>(Game.StartHazard(Me, attack), Time.time + attack.Spec.Windup + attack.Spec.Seconds));
            AwaitMark(attack.Spec);
        }

        // Several at once: the first holds the boss in place, and it stands open for `recovery` once that has struck. False if
        // there are none.
        protected bool Together(List<SiegeAttack> attacks, float recovery, float pause = 0f)
        {
            if (attacks.Count == 0) return false;
            attacks[0].Recovery = recovery;
            Act(attacks[0], pause);
            for (int i = 1; i < attacks.Count; i++) Extra(attacks[i]);
            return true;
        }

        protected void After(float seconds, Action action) => timed.Add(new Timed { At = Time.time + Paced(seconds), Do = action });

        void RunTimed()
        {
            for (int i = 0; i < timed.Count; i++)
            {
                Timed t = timed[i];
                if (Time.time < t.At) continue;
                timed.RemoveAt(i--);
                // Long overdue: it was stunned in between.
                if (Time.time < t.At + 0.4f) t.Do();
            }
        }

        // Chains another blow onto the one just begun, as soon as that one's short recovery is over.
        protected void FollowWith(SiegeAttack current, Action next)
        {
            followUp = next;
            followBy = Time.time + current.Spec.Windup + current.Recovery + 0.5f;
        }

        // Marked ground the boss faces as it strikes.
        protected HazardSpec CircleAt(Vector3 at, float radius, float windup)
        {
            HazardSpec spec = HazardSpec.Circle(at, radius, windup);
            spec.Direction = Toward(at);
            return spec;
        }

        protected static Func<Health, Hit, Hit> KnockFrom(Vector3 from, float distance) =>
            (victim, hit) => hit.WithKnockback(victim.transform.position - from, distance, 0.25f);

        // --- The shrine ----------------------------------------------------------------------------------------------------

        // Whoever is near enough to fight. Walls and storms send players a long way, to the one gap there is. In the finale, where
        // whoever makes no mistake loses nothing, having gone there must not leave the shrine to the boss, nor the walk back.
        protected NetPlayer Opponent(float notice)
        {
            if (SiegeHazard.ArenaTaken) sentAwayUntil = Time.time + WalkBack;
            return Nearest(Game.InFinale && Time.time < sentAwayUntil ? 2f * SiegeMap.PlazaRadius : notice);
        }
        const float WalkBack = 4f;
        float sentAwayUntil;

        // Every so often, and whenever nobody is near enough to fight, it goes for the shrine: a boss nobody deals with ends
        // the run in two to three minutes, which leaves a lone player time to fall and come back. Out in a lane the shrine is a
        // long walk away: it sets off, but doesn't let anyone standing next to it hack at its back all the way there.
        protected bool TurnsOnShrine(NetPlayer player) =>
            player == null || ShrineDue && (Flat(At, ShrineAt) < SiegeMap.PlazaRadius || Flat(At, player.transform.position) > InTheWay);

        protected void ShrineStruck()
        {
            shrineAt = Time.time + ShrineEvery;
            landed = false;
            nextAtShrine = true;
        }

        // In the finale only a blow meant for the shrine hurts it. One that a player beside it has stepped out of doesn't: whoever
        // makes no mistake loses nothing.
        bool nextAtShrine, atShrine;
        void SpareShrine(SiegeAttack attack) { if (Game.InFinale && !atShrine) attack.ShrineDamage = 0f; }

        // Rings are left inwards, which takes the slowest champion 1.5 s from the edge of one with a wall behind them. In the finale
        // neither the second phase nor a harder run makes them faster than that and a moment to notice.
        protected float RingWindup(float windup) => Game.InFinale ? Mathf.Max(windup, 1.8f / Game.BossTime) : windup;

        // Close enough to strike the shrine without standing in it.
        protected float ShrineReach => SiegeShrine.Radius + Me.Radius + 0.4f;

        // --- The charge ------------------------------------------------------------------------------------------------------

        bool charging;
        HazardSpec lane;
        float laneRun, laneDone, laneSpeed, laneBy, laneDamage;
        readonly HashSet<NetPlayer> trampled = new HashSet<NetPlayer>();

        // Marks a lane, then runs down it. The blow lands as the boss reaches someone rather than all at once, so a counter
        // is timed on the boss itself, and the staggered boss ends up next to whoever countered it. False if scenery or the
        // shrine is in the way.
        protected bool TryCharge(Vector3 target, float reach, float width, float speed, float damage, float windup, float open, Action then = null)
        {
            if (Rooted.IsRooted(Me.gameObject)) return false;
            Vector3 aim = Toward(target);
            float distance = Flat(target, At), run = ClearRun(aim, Mathf.Min(distance + 3f, reach));
            if (run + Me.Radius < distance) return false;

            HazardSpec marked = LineTo(aim, run + Me.Radius, width, windup).Tinted(HazardSpec.Heavy);
            var attack = new SiegeAttack
            {
                Spec = marked,
                Interruptible = false,
                Recovery = run / speed + open,
                Struck = () =>
                {
                    charging = true;
                    lane = marked;
                    laneRun = run;
                    laneDone = 0f;
                    laneSpeed = speed;
                    laneBy = Time.time + run / speed + 0.5f;
                    laneDamage = damage;
                    trampled.Clear();
                },
            };
            Act(attack);
            if (then != null) FollowWith(attack, then);
            return true;
        }

        bool Charging()
        {
            if (!charging) return false;
            float step = Mathf.Min(laneSpeed * Time.deltaTime, laneRun - laneDone);
            if (step <= 0.001f || Time.time > laneBy || Rooted.IsRooted(Me.gameObject) || Me.Blocked(lane.Direction, step + 0.05f))
            {
                charging = false;
                return false;
            }
            Me.transform.position += lane.Direction * step;
            laneDone += step;
            Trample(step);
            return true;
        }

        void Trample(float step)
        {
            SiegeEnemy me = Me;
            foreach (NetPlayer p in NetPlayer.All.ToArray())
            {
                if (p == null || p.Health.IsDead || trampled.Contains(p) || !lane.Contains(p.transform.position)) continue;
                Vector3 to = p.transform.position - lane.Origin;
                float along = Vector3.Dot(to, lane.Direction);
                if (along > laneDone + me.Radius + 0.3f || along < laneDone - step - me.Radius) continue;
                trampled.Add(p);
                // Thrown out of the lane rather than along it, or the boss would push them ahead of itself.
                Vector3 side = Vector3.Cross(Vector3.up, lane.Direction);
                Vector3 away = lane.Direction * 0.5f + (Vector3.Dot(to, side) < 0f ? -side : side);
                Hit hit = Hit.Direct(laneDamage * Game.DamageScaleOf(Me)).WithKnockback(away, 3f, 0.25f);
                p.Health.Strike(hit, me.gameObject, landed =>
                {
                    if (!landed) me.Stagger(); // the same rule as any heavy blow (see SiegeHazard.Resolve)
                }, true);
                if (!charging) return;
            }
        }

        float ClearRun(Vector3 aim, float want)
        {
            want = SiegeMap.Run(At, aim, want, Me.Radius);
            want = RunBefore(At, aim, want, ShrineAt, SiegeShrine.Radius + Me.Radius + 0.1f);
            for (; want > 0f; want -= 0.5f)
                if (!Me.Blocked(aim, want)) return want;
            return 0f;
        }

        // How far one can go from `from` before coming within `clearance` of `centre`.
        public static float RunBefore(Vector3 from, Vector3 direction, float want, Vector3 centre, float clearance)
        {
            Vector3 to = centre - from;
            to.y = 0f;
            float along = Vector3.Dot(to, direction), offSqr = to.sqrMagnitude - along * along;
            if (along <= 0f || offSqr >= clearance * clearance) return want;
            return Mathf.Clamp(along - Mathf.Sqrt(clearance * clearance - offSqr), 0f, want);
        }

        // --- The volley ------------------------------------------------------------------------------------------------------

        const float LaneSpread = 18f, BoltRadius = 0.3f, BoltRange = 16f, BoltSpeed = 15f;

        // A fan of bolts, each down its own thin marked lane: stand between two lanes. With `second`, another set follows
        // down the gaps, so the safe spot moves over by half a step. Catching, countering or reflecting a bolt works as it
        // does on any projectile.
        protected void Volley(Vector3 target, int bolts, float damage, float windup, float recovery, float pause, bool second)
        {
            Vector3 aim = Toward(target);
            Vector3[] lanes = Lanes(aim, bolts);
            for (int i = 0; i < lanes.Length; i++)
            {
                SiegeAttack bolt = Bolt(lanes[i], damage, windup);
                bolt.Recovery = recovery;
                if (i == lanes.Length / 2) Act(bolt, pause);
                else Extra(bolt);
            }
            if (!second) return;
            After(windup + 0.1f, () =>
            {
                foreach (Vector3 gap in Lanes(aim, bolts - 1)) Extra(Bolt(gap, damage, 0.7f));
            });
        }

        SiegeAttack Bolt(Vector3 direction, float damage, float windup) => new SiegeAttack
        {
            Spec = LineTo(direction, BoltRange, BoltRadius * 2f, windup),
            Struck = () => Game.Shoot(Me, direction, damage, BoltSpeed, BoltRange, BoltRadius),
        };

        // `count` directions evenly either side of `aim`. One fewer falls exactly into the gaps.
        public static Vector3[] Lanes(Vector3 aim, int count)
        {
            var lanes = new Vector3[count];
            for (int i = 0; i < count; i++) lanes[i] = Quaternion.Euler(0f, (i - (count - 1) * 0.5f) * LaneSpread, 0f) * aim;
            return lanes;
        }

        // --- The bombardment ---------------------------------------------------------------------------------------------------

        public const float BlastRadius = 2.2f;
        // Two bodies' reach apart, so nobody is ever caught by two blasts at once.
        public const float BlastSpacing = BlastRadius * 2f + 0.8f;

        // One blast under every living player and `strays` near them: moving is the answer, but not just anywhere. With `aimedAt`,
        // only under the players it holds for.
        protected List<SiegeAttack> Blasts(int strays, float damage, float windup, Func<NetPlayer, bool> aimedAt = null)
        {
            var players = new List<Vector3>();
            foreach (NetPlayer p in NetPlayer.All)
                if (p != null && !p.Health.IsDead && !Stealthed.IsStealthed(p.gameObject) && (aimedAt == null || aimedAt(p))) players.Add(p.transform.position);
            var blasts = new List<SiegeAttack>();
            foreach (Vector3 at in BlastPoints(players, strays, random))
                blasts.Add(new SiegeAttack { Spec = CircleAt(at, BlastRadius, windup), Damage = damage, Interruptible = false });
            return blasts;
        }

        public static List<Vector3> BlastPoints(List<Vector3> players, int strays, System.Random random)
        {
            var points = new List<Vector3>();
            foreach (Vector3 p in players) TryPlace(points, p, true);
            if (points.Count == 0) return points;
            for (int tries = strays * 8; strays > 0 && tries > 0; tries--)
            {
                float angle = (float)random.NextDouble() * 360f, distance = BlastSpacing + (float)random.NextDouble() * 2.5f;
                Vector3 near = players[random.Next(players.Count)];
                if (TryPlace(points, near + Quaternion.Euler(0f, angle, 0f) * Vector3.forward * distance, false)) strays--;
            }
            return points;
        }

        // A stray blast has to land on the floor to count for anything; one aimed at a player goes wherever they are.
        static bool TryPlace(List<Vector3> points, Vector3 at, bool aimed)
        {
            at.y = 0f;
            if (!aimed && !SiegeMap.Inside(at)) return false;
            foreach (Vector3 other in points)
                if (Flat(other, at) < BlastSpacing) return false;
            points.Add(at);
            return true;
        }

        // --- The whole arena -----------------------------------------------------------------------------------------------------

        public const float DevastateShare = 0.7f; // of maximum health: survivable from good health, but never twice
        const float LookAgain = 2f;               // when it can't be used right now

        float devastateAt = float.MaxValue;

        protected void DevastateFrom(float seconds) => devastateAt = Time.time + seconds;

        // Everything goes but one path or one round spot. No counter helps and nothing stops it: get to the clear ground, or be
        // in the air. It spares the shrine, which can't move. The boss stands open afterwards for whoever comes back quickest.
        // False if it isn't due, or if the players are too far apart for one place to be in reach of them all.
        protected bool Devastate(bool path, float warning, float every, string title) =>
            Devastate(at => path ? SiegeRefuge.Path(at, SiegeRefuge.Turned(random), warning) : SiegeRefuge.Spot(at, warning), warning, every, title,
                path ? "Get to the clear path" : "Get to the clear ground");

        // The same with any kind of clear ground (`make`: the blow that spares this place).
        protected bool Devastate(Func<Vector3, HazardSpec?> make, float warning, float every, string title, string line)
        {
            if (!MayAct || Time.time < devastateAt) return false;
            DevastateFrom(LookAgain);
            if (SiegeHazard.ArenaTaken || !SiegeRefuge.TryPlace(make, Standing(), Paced(warning), random, out HazardSpec spec)) return false;

            DevastateFrom(every);
            spec.Windup = warning; // Act sets the pace
            Act(new SiegeAttack
            {
                Spec = spec,
                HealthShare = DevastateShare,
                Aoe = true,
                Interruptible = false,
                Recovery = 2.5f,
            });
            Game.Announce(title, line);
            return true;
        }

        // Where the living players are.
        protected static List<Vector3> Standing()
        {
            var players = new List<Vector3>();
            foreach (NetPlayer p in NetPlayer.All)
                if (p != null && !p.Health.IsDead) players.Add(p.transform.position);
            return players;
        }

        // --- The channel ---------------------------------------------------------------------------------------------------------

        bool channelling;
        float nextBeam;

        // The whole map fills with purple from the shrine outwards, out to the gates: there is no running from it. A stun,
        // silence or panic ends it and staggers the boss; left alone it hurts everyone and the shrine, and no counter helps.
        // Survivable, but not twice in a row.
        //
        // A final boss leaves the ground around itself free, and the shrine alone: that fight has to be possible without a mistake
        // for every champion, and not all of them can stop a channel. It reaches as far as the slowest of them can come back from in
        // time, so nobody is hit for having been elsewhere. And two bosses don't channel at once: they could stand so far apart that
        // no place is free of both.
        public const float ChannelSafe = 5.5f;
        const float ChannelSeconds = 4f, SlowestHero = 4.8f, NoticeSeconds = 0.6f;
        protected bool MayChannel
        {
            get
            {
                if (Game.InFinale)
                    foreach (SiegeEnemy e in SiegeEnemy.All)
                        if (e != null && e != Me && !e.Health.IsDead && e.Brain is SiegeBossBrain other && other.channelling) return false;
                return true;
            }
        }
        protected void Channel(float damage, float shrineDamage, float pause)
        {
            bool final = Game.InFinale;
            HazardSpec all = (final ? HazardSpec.Ring(At, ChannelSafe, ChannelSafe + (Paced(ChannelSeconds) - NoticeSeconds) * SlowestHero, ChannelSeconds)
                : HazardSpec.Circle(ShrineAt, SiegeMap.Reach, ChannelSeconds)).Tinted(HazardSpec.Channel);
            all.Direction = Toward(ShrineAt);
            Act(new SiegeAttack
            {
                Spec = all,
                Damage = damage,
                ShrineDamage = shrineDamage,
                Aoe = true,
                Channel = true,
                Recovery = 1.5f,
            }, pause);
            channelling = true;
            nextBeam = 0f;
            Game.Announce(Me.DisplayName.ToUpperInvariant() + " IS CHANNELLING", final ? "Stand in the free circle around it, or stun or silence it"
                : "Stun or silence it before the light reaches the gates");
        }
    }
}
