using System.Collections.Generic;
using Anathema.Combat;
using Anathema.Net;
using UnityEngine;

namespace Anathema.Siege
{
    // The first. Walks up and swings: two quick cleaves, then a slow slam that leaves it wide open. Someone who keeps their
    // distance is charged instead. Now and then one cleave takes the whole arena but for a path. Below half health its slams shake
    // rocks loose from above. Between them they teach the rules every later boss relies on: leave the marked ground, turn the
    // orange blows aside, and strike while it recovers.
    public class BreakerBrain : SiegeBossBrain
    {
        public enum Move { Approach, Cleave, Slam, Charge }

        const float Notice = 13f, Melee = 3.2f, ChargeFrom = 5f, ChargeCooldown = 7f;

        // A backhand with a stone fist, or a stone thrown.
        protected override BossBasic Basic => new BossBasic { Damage = 3.5f, Starts = 6f, Reach = 4.2f, Lunge = 2.2f, Every = 1.2f, Between = 2, Throws = 12f };

        int swings;
        float chargeAt;

        protected override void Started()
        {
            base.Started();
            chargeAt = Time.time + 4f;
            DevastateFrom(14f);
        }

        public static Move Choose(float distance, bool chargeReady, int swings)
        {
            if (distance >= ChargeFrom && chargeReady) return Move.Charge;
            if (distance > Melee) return Move.Approach;
            return swings >= 2 ? Move.Slam : Move.Cleave;
        }

        protected override void Think()
        {
            NetPlayer player = Nearest(Notice);
            if (TurnsOnShrine(player))
            {
                if (!Me.WalkTo(ShrineAt, ShrineReach) || !MayAct) return;
                ShrineStruck();
                Slam(ShrineAt, 26f);
                return;
            }

            if (Devastate(true, 4.5f, 26f, "THE BREAKER CLEAVES THE ARENA")) return;
            BasicTurn(player);
            Vector3 target = player.transform.position;
            Move move = Choose(Flat(target, At), Time.time >= chargeAt, swings);
            if (move == Move.Charge && MayAct)
            {
                bool clear = TryCharge(target, 13f, 2.4f, 16f, 28f, 1f, 1.7f);
                chargeAt = Time.time + (clear ? ChargeCooldown : 1.5f); // blocked: walk on and look again shortly
                if (clear) return;
            }
            if (!Me.WalkTo(target, Melee) || !MayAct) return;
            if (move == Move.Slam)
            {
                swings = 0;
                Slam(target, 18f);
                if (Me.Health.Current <= Me.Health.Max * 0.5f) After(1.4f, () => Rockfall(4, 17f, 1.3f));
                return;
            }
            swings++;
            Act(new SiegeAttack
            {
                Spec = HazardSpec.Cone(At, Toward(target), 4.2f, 100f, 0.8f),
                Damage = 18f,
                ShrineDamage = 8f,
                Recovery = 0.8f,
            });
        }

        void Slam(Vector3 target, float shrineDamage)
        {
            Act(new SiegeAttack
            {
                Spec = CircleAt(At + Toward(target) * 2.2f, 3.2f, 1.3f).Tinted(HazardSpec.Heavy),
                Damage = 34f,
                ShrineDamage = shrineDamage,
                Heavy = true,
                Interruptible = false,
                Recovery = 1.8f,
                Riders = KnockFrom(At, 4f),
            });
        }
    }

    // The second. Stays out of reach and fills the floor: a volley to stand between, blasts to walk out of, swarmers to clear,
    // a channel somebody has to stop, a wall of beams that crosses the arena, and a storm over all of it with one clear spot.
    // Closing in on it is rewarded:
    // it is left with a lance and a slow shockwave, both of which can be turned aside.
    public class HeraldBrain : SiegeBossBrain
    {
        public enum Move { Channel, Call, Shockwave, Bombard, Lance, Volley }

        const float Notice = 15f, Close = 5f, Near = 6.5f, Far = 10.5f, LanceReach = 14f, Pause = 1.2f;
        const float ChannelCooldown = 27f, CallCooldown = 24f, ShockwaveCooldown = 9f, BombardCooldown = 10f, WallCooldown = 25f;
        const int CrowdLimit = 24; // no more swarmers are called on top of this many enemies

        // A spark from its staff that turns after its target, at any distance it fights from.
        protected override BossBasic Basic => new BossBasic { Damage = 4f, Starts = 13f, Reach = 15f, Every = 1.1f, Between = 2, Bolt = true };

        float channelAt, callAt, shockwaveAt, bombardAt, wallAt;

        protected override void Started()
        {
            base.Started();
            channelAt = Time.time + 18f;
            callAt = Time.time + 9f;
            bombardAt = Time.time + 4f;
            wallAt = Time.time + 12f;
            DevastateFrom(28f); // between its first channel and its second
        }

        // The volley is never aimed at someone standing next to it: up close the lanes run together and every bolt would hit.
        public static Move Choose(float distance, bool channel, bool call, bool shockwave, bool bombard)
        {
            if (channel) return Move.Channel;
            if (distance < Close && shockwave) return Move.Shockwave;
            if (call) return Move.Call;
            if (bombard) return Move.Bombard;
            return distance < Close ? Move.Lance : Move.Volley;
        }

        protected override void Think()
        {
            NetPlayer player = Opponent(Notice);
            if (TurnsOnShrine(player))
            {
                if (!Me.WalkTo(ShrineAt, LanceReach - 4f) || !MayAct) return;
                ShrineStruck();
                Lance(ShrineAt);
                return;
            }

            Vector3 target = player.transform.position;
            float distance = Flat(target, At);
            if (!SiegeMap.Open(At, target))
            {
                Me.WalkTo(target, Close); // round the corner of a lane: nothing it has would reach them
                return;
            }
            BasicTurn(player);
            if (!MayAct)
            {
                if (!Me.Attacking) KeepAway(target);
                return;
            }
            if (Devastate(false, 4.5f, 30f, "THE HERALD CALLS DOWN THE STORM")) return;
            if (Time.time >= wallAt)
            {
                bool raised = Walls(1, 22f);
                wallAt = Time.time + (raised ? WallCooldown : 2f);
                if (raised)
                {
                    Act(Cast(1.2f, 1f), Pause);
                    Game.Announce("A WALL OF LIGHT CROSSES THE ARENA", "Go through the gap");
                    return;
                }
            }
            switch (Choose(distance, Time.time >= channelAt && MayChannel, Time.time >= callAt && SiegeEnemy.All.Count <= CrowdLimit, Time.time >= shockwaveAt, Time.time >= bombardAt))
            {
                case Move.Channel:
                    channelAt = Time.time + ChannelCooldown;
                    Channel(26f, 26f, Pause);
                    break;
                case Move.Call:
                    callAt = Time.time + CallCooldown;
                    Call();
                    break;
                case Move.Shockwave:
                    shockwaveAt = Time.time + ShockwaveCooldown;
                    Act(new SiegeAttack
                    {
                        Spec = CircleAt(At, 4.2f, 1.1f).Tinted(HazardSpec.Heavy),
                        Damage = 24f,
                        Heavy = true,
                        Interruptible = false,
                        Recovery = 1.5f,
                        Riders = KnockFrom(At, 5f),
                    }, Pause);
                    break;
                case Move.Bombard:
                    bombardAt = Time.time + BombardCooldown;
                    Bombard();
                    break;
                case Move.Lance:
                    Lance(target);
                    break;
                default:
                    Volley(target, 5, 10f, 0.9f, 1.8f, Pause, true);
                    break;
            }
        }

        void KeepAway(Vector3 target)
        {
            if (Flat(target, At) < Near) Me.Walk(Retreat(At, target));
            else Me.WalkTo(target, Far);
        }

        // It goes on keeping its distance while it casts a spark.
        protected override void MoveWithBasic(Vector3 target) => KeepAway(target);

        // Away from the player, along the nearest way that has floor left to back off over, so it can't be pinned to a wall:
        // up and down a lane, round the edge of the plaza, and past the player when there is nothing behind it.
        public static Vector3 Retreat(Vector3 at, Vector3 from)
        {
            const float Behind = 4f;
            at.y = from.y = 0f;
            Vector3 away = (at - from).sqrMagnitude > 0.01f ? (at - from).normalized : Vector3.forward;
            for (float angle = 0f; angle < 180f; angle += 15f)
                foreach (float side in new[] { 1f, -1f })
                {
                    Vector3 way = Quaternion.Euler(0f, angle * side, 0f) * away;
                    if (SiegeMap.Inside(at + way * Behind, 1f)) return way;
                }
            return -away;
        }

        // Its answer to someone in its face, and what it wears the shrine down with. Heavy, so stepping into the line with a
        // counter saves the shrine and staggers it.
        void Lance(Vector3 target)
        {
            Act(new SiegeAttack
            {
                Spec = LineTo(Toward(target), LanceReach, 1.4f, 1.2f).Tinted(HazardSpec.Heavy),
                Damage = 24f,
                ShrineDamage = 17f,
                Heavy = true,
                Interruptible = false,
                Recovery = 1.6f,
            }, Pause);
        }

        // Two rounds, the second under wherever everyone has moved to.
        void Bombard()
        {
            if (!Together(Blasts(3, 20f, 1.2f), 1.8f, Pause)) return;
            After(0.9f, () =>
            {
                foreach (SiegeAttack blast in Blasts(2, 20f, 1.2f)) Extra(blast);
            });
        }

        // Swarmers climb out of the green marks, a few from each. Stopping it in time means none come.
        void Call()
        {
            int count = 2 + NetPlayer.All.Count;
            for (int i = 0; i < count; i++)
            {
                Vector3 spoke = Quaternion.Euler(0f, 360f * i / count, 0f) * Toward(ShrineAt);
                float room = Me.Radius + 1.6f;
                Vector3 at = SiegeMap.Keep(Me.Blocked(spoke, room) ? At + spoke * 0.5f : At + spoke * room, 0.5f);
                var mark = new SiegeAttack
                {
                    Spec = CircleAt(at, 0.8f, 1.2f).Tinted(CallTint),
                    Recovery = 1.2f,
                    Struck = () =>
                    {
                        int many = SiegeTuning.SwarmersCalled(Game.StrengthWave);
                        for (int n = 0; n < many; n++)
                            Game.SpawnEnemy(SiegeEnemyKind.Swarmer, false, SiegeMap.Keep(at + Quaternion.Euler(0f, 360f * n / many, 0f) * spoke * 0.5f, 0.4f));
                    },
                };
                if (i == 0) Act(mark, Pause);
                else Extra(mark);
            }
        }
    }

    // The last. Everything the first two taught, from one enemy: blade work up close, a charge and a volley at range, and a
    // pair of rings that is stepped into and then out of. It strikes the whole arena as well, leaving a path and a spot in turn.
    // Below half health it speeds up, chains its blows and channels.
    public class TyrantBrain : SiegeBossBrain
    {
        public enum Move { Approach, Cleave, Slam, Charge, Rings, Storm, Channel }

        const float Notice = 14f, Melee = 3.4f, RangedFrom = 5.5f, RingsWithin = 9f;
        const float ChargeCooldown = 9f, StormCooldown = 9f, RingsCooldown = 15f, ChannelCooldown = 32f;

        // A quick cut with the point of its sword, or an ember from its core.
        protected override BossBasic Basic => new BossBasic { Damage = 3f, Starts = 6.5f, Reach = 4.6f, Lunge = 2.2f, Every = 1.1f, Between = 2, Throws = 13f };

        bool fury, leavesSpot;
        int swings;
        float chargeAt, stormAt, ringsAt, channelAt;

        // Wind-ups in the second phase. Recovery stays as it was: the openings are what the players have learnt to use.
        float Quick(float windup) => fury ? windup * 0.85f : windup;

        protected override void Started()
        {
            base.Started();
            chargeAt = Time.time + 3f;
            stormAt = Time.time + 6f;
            ringsAt = Time.time + 10f;
            DevastateFrom(18f);
        }

        public static Move Choose(float distance, bool charge, bool storm, bool rings, bool channel, int swings)
        {
            if (channel) return Move.Channel;
            if (rings && distance <= RingsWithin) return Move.Rings;
            if (distance >= RangedFrom && charge) return Move.Charge;
            if (distance >= RangedFrom && storm) return Move.Storm;
            if (distance > Melee) return Move.Approach;
            return swings >= 2 ? Move.Slam : Move.Cleave;
        }

        protected override void Think()
        {
            if (!fury && MayAct && Me.Health.Current <= Me.Health.Max * 0.5f)
            {
                EnterFury();
                return;
            }

            NetPlayer player = Nearest(Notice);
            if (TurnsOnShrine(player))
            {
                if (!Me.WalkTo(ShrineAt, ShrineReach) || !MayAct) return;
                ShrineStruck();
                Slam(ShrineAt, 1.2f, 19f, 2.2f); // no faster in the second phase: the shrine can't dodge
                return;
            }

            if (Devastate(!leavesSpot, Quick(4.5f), 28f, leavesSpot ? "THE TYRANT BURNS THE ARENA" : "THE TYRANT CLEAVES THE ARENA"))
            {
                leavesSpot = !leavesSpot;
                return;
            }
            BasicTurn(player);
            Vector3 target = player.transform.position;
            bool clear = SiegeMap.Open(At, target); // no volley round the corner of a lane
            Move move = Choose(Flat(target, At), Time.time >= chargeAt, clear && Time.time >= stormAt, Time.time >= ringsAt, fury && Time.time >= channelAt && MayChannel, swings);
            if (MayAct)
                switch (move)
                {
                    case Move.Channel:
                        channelAt = Time.time + ChannelCooldown;
                        Channel(30f, 24f, 0f);
                        return;
                    case Move.Rings:
                        ringsAt = Time.time + RingsCooldown;
                        Rings();
                        return;
                    case Move.Storm:
                        stormAt = Time.time + StormCooldown;
                        Storm(target);
                        return;
                    case Move.Charge:
                        // In the second phase it comes out of the charge swinging.
                        bool charged = fury ? TryCharge(target, 14f, 2.6f, 18f, 24f, Quick(1f), 0.25f, SlamNearest)
                            : TryCharge(target, 14f, 2.6f, 18f, 24f, Quick(1f), 1.6f);
                        chargeAt = Time.time + (charged ? ChargeCooldown : 1.5f);
                        if (charged) return;
                        break;
                }
            if (!Me.WalkTo(target, Melee, fury ? 1.2f : 1f) || !MayAct) return;
            if (move == Move.Slam)
            {
                swings = 0;
                Slam(target, Quick(1.2f), 12f, 1.8f);
                return;
            }
            swings++;
            SiegeAttack cleave = Cleave(target, Quick(0.85f), fury ? 0.15f : 0.8f);
            Act(cleave);
            if (fury) FollowWith(cleave, SecondCleave);
        }

        SiegeAttack Cleave(Vector3 target, float windup, float recovery) => new SiegeAttack
        {
            Spec = HazardSpec.Cone(At, Toward(target), 4.6f, 110f, windup),
            Damage = 20f,
            ShrineDamage = 8f,
            Recovery = recovery,
        };

        // Aimed again, so stepping behind it once is not enough. Nobody within reach any more: it lets the chain go.
        void SecondCleave()
        {
            NetPlayer player = Nearest(6f);
            if (player != null) Act(Cleave(player.transform.position, 0.75f, 1.1f));
        }

        void SlamNearest()
        {
            NetPlayer player = Nearest(7f);
            if (player != null) Slam(player.transform.position, 1.1f, 12f, 1.8f);
        }

        void Slam(Vector3 target, float windup, float shrineDamage, float recovery)
        {
            Act(new SiegeAttack
            {
                Spec = CircleAt(At + Toward(target) * 2.4f, 3.4f, windup).Tinted(HazardSpec.Heavy),
                Damage = 33f,
                ShrineDamage = shrineDamage,
                Heavy = true,
                Interruptible = false,
                Recovery = recovery,
                Riders = KnockFrom(At, 4f),
            });
        }

        // Red ring outside, orange circle inside, both marked from the start: come in close while the ring goes off, then get
        // out before the circle does.
        void Rings()
        {
            RingPair(At, RingWindup(Quick(1.6f)), out HazardSpec ring, out HazardSpec circle);
            circle.Direction = Me.transform.forward;
            Act(new SiegeAttack
            {
                Spec = circle,
                Damage = 32f,
                ShrineDamage = 9f,
                Heavy = true,
                Interruptible = false,
                Recovery = 2f,
                Riders = KnockFrom(At, 3f),
            });
            Extra(new SiegeAttack { Spec = ring, Damage = 21f, Interruptible = false });
        }

        public const float RingSafe = 4f, RingOuter = 10.5f;

        // The circle comes 1.3 seconds after the ring, enough for the slowest champion to walk out from the very middle.
        public static void RingPair(Vector3 at, float windup, out HazardSpec ring, out HazardSpec circle)
        {
            ring = HazardSpec.Ring(at, RingSafe, RingOuter, windup);
            circle = HazardSpec.Circle(at, RingSafe, windup + 1.3f).Tinted(HazardSpec.Heavy);
        }

        // A volley; in the second phase with blasts under everyone, so the gap between the lanes has to be a new one.
        void Storm(Vector3 target)
        {
            Volley(target, 5, 11f, Quick(1f), 1.6f, 0f, false);
            if (!fury) return;
            foreach (SiegeAttack blast in Blasts(1, 20f, 1.4f)) Extra(blast);
        }

        // Half its health is gone. A shockwave clears the space around it and announces the change of pace.
        void EnterFury()
        {
            fury = true;
            swings = 0;
            channelAt = Time.time + 12f;
            Game.Announce("THE TYRANT IS ENRAGED", "Its blows come faster, and one after another");
            Game.Fx(SiegeFxKind.Burst, new Color(1f, 0.45f, 0.12f), At, 5f, 0.6f);
            Act(new SiegeAttack
            {
                Spec = CircleAt(At, 5f, 1.5f).Tinted(HazardSpec.Heavy),
                Damage = 20f,
                Heavy = true,
                Interruptible = false,
                Recovery = 0.8f,
                Riders = KnockFrom(At, 5f),
            });
        }
    }
}
