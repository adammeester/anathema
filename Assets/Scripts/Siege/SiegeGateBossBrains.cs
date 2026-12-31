using System.Collections.Generic;
using Anathema.Combat;
using Anathema.Net;
using UnityEngine;

namespace Anathema.Siege
{
    // What comes out of a gate as it is destroyed. It wants the shrine: it walks there, strikes whoever is in its way, and leaves
    // everybody else alone. After every blow it walks on for a while, so it can't be held at the gate, and it never turns back for
    // anyone, so it can't be led around. Whoever broke the gate has until it arrives, and then pays with the shrine's health.
    public class GateWardenBrain : SiegeBossBrain
    {
        public enum Move { Walk, Blow, Special }

        // The one attack that differs, by the lane it comes from.
        public enum Special { Charge, Volley, Blasts }

        // Metres, and degrees off its way. Someone beside it counts whatever the side; further off only what is ahead does.
        const float Beside = 3f, Front = 4.4f, FrontAngle = 35f, Far = 13f, FarAngle = 40f;
        const float Wakes = 1.2f;            // seconds before its first blow: whoever broke the gate is right in front of it
        public const float Stride = 2.6f;    // seconds it walks on for after each attack on a player
        const float SpecialCooldown = 8f;
        const float LastCharge = 9f;         // metres from the shrine: any closer, somebody past it could draw the charge on its way beyond it

        // For the shrine: about 70 seconds to bring it down alone on wave 6, and 60 on wave 14.
        const float ShrineBlow = 54f;

        // A cuff in passing, at whoever is next to it on any side. It doesn't turn or stop for it, so it is held up no longer than before.
        protected override BossBasic Basic => new BossBasic { Damage = 3.5f, Starts = 3.8f, Reach = 4.4f, Every = 1.1f, Between = 1 };
        protected override bool FacesBasics => false;
        protected override void MoveWithBasic(Vector3 target) => Me.WalkTo(ShrineAt, ShrineReach);

        Special special;
        float wakesAt, walksUntil, specialAt;
        bool fought;
        int shrineBlows; // since it last turned on a player there

        public static Special SpecialOf(int lane) => (Special)(lane % 3);

        // `angle`: how far off its way the player stands. The special is never used on somebody right in front of it.
        public static Move Choose(float distance, float angle, bool specialReady)
        {
            if (distance <= Beside || distance <= Front && angle <= FrontAngle) return Move.Blow;
            return specialReady && Ahead(distance, angle) ? Move.Special : Move.Walk;
        }

        static bool Ahead(float distance, float angle) => distance > Front && distance <= Far && angle <= FarAngle;

        protected override void Started()
        {
            base.Started();
            special = SpecialOf(SiegeGateBosses.LaneOf(At));
            wakesAt = Time.time + Wakes;
            specialAt = Time.time + 3f;
        }

        protected override void Think()
        {
            bool there = Me.WalkTo(ShrineAt, ShrineReach);
            if (Time.time < wakesAt) return;
            // On its way they fill the time between two blows; at the shrine one comes before the next.
            if (fought && MayAct)
            {
                fought = false;
                walksUntil = Time.time + Stride;
            }
            BasicTurn(Nearest(Basic.Starts), there);
            if (!MayAct) return;
            if (there)
            {
                AtTheShrine();
                return;
            }
            if (Time.time < walksUntil) return;

            NetPlayer player = InTheWay(out Move move);
            if (move == Move.Blow) Blow(player.transform.position);
            else if (move == Move.Special)
            {
                fought = UseSpecial(player.transform.position, p => Ahead(Flat(p.transform.position, At), OffItsWay(p)));
                specialAt = Time.time + (fought ? SpecialCooldown : 1.5f); // no room for it: walk on and look again shortly
            }
        }

        // The nearest player it has an answer to.
        NetPlayer InTheWay(out Move move)
        {
            NetPlayer found = null;
            float nearest = float.MaxValue;
            move = Move.Walk;
            foreach (NetPlayer p in NetPlayer.All)
            {
                if (p == null || p.Health.IsDead || Stealthed.IsStealthed(p.gameObject)) continue;
                float distance = Flat(p.transform.position, At);
                if (distance >= nearest) continue;
                bool ready = Time.time >= specialAt && (special != Special.Charge || Flat(At, ShrineAt) > LastCharge);
                Move answer = Choose(distance, OffItsWay(p), ready && SiegeMap.Open(At, p.transform.position));
                if (answer == Move.Walk) continue;
                found = p;
                nearest = distance;
                move = answer;
            }
            return found;
        }

        float OffItsWay(NetPlayer player) => Vector3.Angle(SiegeMap.Next(At, ShrineAt) - At, Toward(player.transform.position));

        // `aimedAt`: whom the blasts are for.
        bool UseSpecial(Vector3 target, System.Func<NetPlayer, bool> aimedAt)
        {
            switch (special)
            {
                case Special.Charge: return TryCharge(target, 12f, 2.6f, 15f, 26f, 1.1f, 1.4f);
                case Special.Volley:
                    Volley(target, 5, 10f, 1f, 1.4f, 0f, false);
                    return true;
                default:
                    return Together(Blasts(3, 18f, 1.3f, aimedAt), 1.4f);
            }
        }

        void Blow(Vector3 target)
        {
            fought = true;
            Act(new SiegeAttack
            {
                Spec = HazardSpec.Cone(At, Toward(target), 4.6f, 100f, 1.2f).Tinted(HazardSpec.Heavy),
                Damage = 30f,
                Heavy = true,
                Interruptible = false,
                Recovery = 1.4f,
            });
        }

        // The shrine and whoever is about are struck in turn: being there is what buys the shrine time, up close and from a distance.
        void AtTheShrine()
        {
            NetPlayer player = shrineBlows > 0 ? Nearest(Far) : null;
            if (player != null && TurnOn(player))
            {
                shrineBlows = 0;
                return;
            }
            shrineBlows++;
            Act(new SiegeAttack
            {
                Spec = CircleAt(At + Toward(ShrineAt) * 2.2f, 3.2f, 1.5f).Tinted(HazardSpec.Heavy),
                Damage = 30f,
                ShrineDamage = ShrineBlow,
                Heavy = true,
                Interruptible = false,
                Recovery = 2f,
                Riders = KnockFrom(At, 3f),
            });
        }

        bool TurnOn(NetPlayer player)
        {
            Vector3 at = player.transform.position;
            if (Flat(at, At) <= Front)
            {
                Blow(at);
                return true;
            }
            // A charge takes it off the shrine for a while, so that comes after every second blow only.
            if (special == Special.Charge && shrineBlows < 2 || !UseSpecial(at, p => Flat(p.transform.position, At) <= Far)) return false;
            fought = true;
            specialAt = Time.time + SpecialCooldown;
            return true;
        }
    }

    // The last of the final bosses, alone on the field. It uses what the other three have taught: sweeps and a slam up close,
    // rings, blasts, swarmers and the channel. Its own are the hook, which fetches whoever keeps away, and the lanes: a blow runs
    // from each ruined gate down its lane and on across the plaza, so the middle of every lane is where nobody should be. Below
    // half health it speeds up, and both sides of each lane follow the middle.
    public class GatemasterBrain : SiegeBossBrain
    {
        public enum Move { Approach, Blows, Rings, Hook, Lanes, Blasts, Call, Channel }

        const float Notice = 16f, Melee = 3.6f, RingsWithin = 9f, HookFrom = 5.5f, HookReach = 15f;
        const float LanesCooldown = 15f, RingsCooldown = 18f, HookCooldown = 8f, BlastsCooldown = 10f, CallCooldown = 26f, ChannelCooldown = 36f;
        const int CrowdLimit = 8; // no more swarmers are called on top of this many enemies

        static readonly Color CallTint = new Color(0.3f, 0.85f, 0.5f); // as the Herald's

        // A lash with a length of chain: slower to close in than the others, but it reaches much further. A link of it is thrown beyond that.
        protected override BossBasic Basic => new BossBasic { Damage = 3f, Starts = 7f, Reach = 6.5f, Lunge = 1.2f, Every = 1.1f, Between = 2, Throws = 14f };

        bool met, fury, called;
        int firstLane;
        float lanesAt, ringsAt, hookAt, blastsAt, callAt, channelAt;

        // Wind-ups in the second phase. Recovery stays as it was, as with the Tyrant.
        float Quick(float windup) => fury ? windup * 0.85f : windup;

        // `hook` and `blasts`: ready, and there is somebody to use it on.
        public static Move Choose(float distance, bool channel, bool lanes, bool call, bool rings, bool hook, bool blasts)
        {
            if (channel) return Move.Channel;
            if (lanes) return Move.Lanes;
            if (call) return Move.Call;
            if (rings && distance <= RingsWithin) return Move.Rings;
            if (hook) return Move.Hook;
            if (blasts) return Move.Blasts;
            return distance > Melee ? Move.Approach : Move.Blows;
        }

        protected override void Think()
        {
            if (!fury && MayAct && Me.Health.Current <= Me.Health.Max * 0.5f)
            {
                EnterFury();
                return;
            }

            NetPlayer player = Nearest(Notice);
            if (player != null && !met) Meet();
            if (TurnsOnShrine(player))
            {
                if (!Me.WalkTo(ShrineAt, ShrineReach) || !MayAct) return;
                ShrineStruck();
                Slam(ShrineAt, 1.2f, 21f, 2.2f); // no faster in the second phase: the shrine can't dodge
                return;
            }

            BasicTurn(player);
            Vector3 target = player.transform.position;
            if (MayAct)
            {
                NetPlayer away = Time.time >= hookAt ? Hookable() : null;
                switch (Choose(Flat(target, At), Time.time >= channelAt && MayChannel, Time.time >= lanesAt, Time.time >= callAt && SiegeEnemy.All.Count <= CrowdLimit,
                    Time.time >= ringsAt, away != null, Time.time >= blastsAt && AnyoneFurtherThan(HookFrom)))
                {
                    case Move.Channel:
                        channelAt = Time.time + ChannelCooldown;
                        Channel(30f, 24f, 0f);
                        return;
                    case Move.Lanes:
                        lanesAt = Time.time + LanesCooldown;
                        Lanes();
                        return;
                    case Move.Call:
                        callAt = Time.time + CallCooldown;
                        Call();
                        return;
                    case Move.Rings:
                        ringsAt = Time.time + RingsCooldown;
                        Rings();
                        return;
                    case Move.Hook:
                        hookAt = Time.time + HookCooldown;
                        Hook(away.transform.position);
                        return;
                    case Move.Blasts:
                        blastsAt = Time.time + BlastsCooldown;
                        Bombard();
                        return;
                }
            }
            if (Me.WalkTo(target, Melee, fury ? 1.2f : 1f) && MayAct) Blows(target);
        }

        // The clocks start with the fight and not with the walk to it, or everything would be ready at once.
        void Meet()
        {
            met = true;
            hookAt = Time.time + 3f;
            lanesAt = Time.time + 6f;
            blastsAt = Time.time + 9f;
            ringsAt = Time.time + 12f;
            callAt = Time.time + 15f;
            channelAt = Time.time + 24f;
        }

        // Its clocks stand still for the basics it puts first. It has so many attacks that one or other would always be ready by the
        // time those are done, and the last in line, its sweeps up close, would hardly ever come.
        protected override void HeldBack(float seconds)
        {
            hookAt += seconds;
            lanesAt += seconds;
            blastsAt += seconds;
            ringsAt += seconds;
            callAt += seconds;
            channelAt += seconds;
        }

        // --- Up close --------------------------------------------------------------------------------------------------------

        // Two sweeps and a slam, each aimed anew, so stepping behind it once is not enough. The slam leaves it open. Nobody within
        // reach any more: it lets the rest go.
        void Blows(Vector3 target)
        {
            SiegeAttack first = Sweep(target, Quick(0.9f));
            Act(first);
            FollowWith(first, () =>
            {
                NetPlayer player = Nearest(6.5f);
                if (player == null) return;
                SiegeAttack second = Sweep(player.transform.position, 0.75f);
                Act(second);
                FollowWith(second, () =>
                {
                    NetPlayer last = Nearest(6.5f);
                    if (last != null) Slam(last.transform.position, Quick(1.2f), 12f, 1.9f);
                });
            });
        }

        SiegeAttack Sweep(Vector3 target, float windup) => new SiegeAttack
        {
            Spec = HazardSpec.Cone(At, Toward(target), 4.8f, 120f, windup),
            Damage = 19f,
            ShrineDamage = 6f,
            Recovery = 0.2f,
        };

        void Slam(Vector3 target, float windup, float shrineDamage, float recovery)
        {
            Act(new SiegeAttack
            {
                Spec = CircleAt(At + Toward(target) * 2.4f, 3.3f, windup).Tinted(HazardSpec.Heavy),
                Damage = 33f,
                ShrineDamage = shrineDamage,
                Heavy = true,
                Interruptible = false,
                Recovery = recovery,
                Riders = KnockFrom(At, 4f),
            });
        }

        // The Tyrant's: in close while the red ring goes off, then out before the orange circle does.
        void Rings()
        {
            TyrantBrain.RingPair(At, RingWindup(Quick(1.6f)), out HazardSpec ring, out HazardSpec circle);
            circle.Direction = Me.transform.forward;
            Act(new SiegeAttack
            {
                Spec = circle,
                Damage = 31f,
                ShrineDamage = 8f,
                Heavy = true,
                Interruptible = false,
                Recovery = 2f,
                Riders = KnockFrom(At, 3f),
            });
            Extra(new SiegeAttack { Spec = ring, Damage = 20f, Interruptible = false });
        }

        // --- The hook --------------------------------------------------------------------------------------------------------

        // The furthest one in reach, with nothing in between: while others fight it up close, whoever keeps away is fetched.
        NetPlayer Hookable()
        {
            NetPlayer best = null;
            float furthest = HookFrom;
            foreach (NetPlayer p in NetPlayer.All)
            {
                if (p == null || p.Health.IsDead || Stealthed.IsStealthed(p.gameObject)) continue;
                Vector3 at = p.transform.position;
                float distance = Flat(at, At);
                if (distance < furthest || distance > HookReach - 1f || !SiegeMap.Open(At, at) || Me.Blocked(Toward(at), distance)) continue;
                furthest = distance;
                best = p;
            }
            return best;
        }

        // Whoever it catches is pulled in front of it. In the second phase the slam follows at once, with time enough to get out
        // from the middle of it; before that the hook leaves it open.
        void Hook(Vector3 target)
        {
            Vector3 aim = Toward(target);
            var hook = new SiegeAttack
            {
                Spec = LineTo(aim, HookReach, 1.6f, Quick(1.1f)).Tinted(HazardSpec.Heavy),
                Damage = 22f,
                Heavy = true,
                Interruptible = false,
                Recovery = fury ? 0.2f : 1.6f,
                Riders = PullIn,
            };
            Act(hook);
            if (fury) FollowWith(hook, () => Slam(At + aim, 1.4f, 12f, 1.9f));
        }

        Hit PullIn(Health victim, Hit hit)
        {
            Vector3 to = At - victim.transform.position;
            to.y = 0f;
            float pull = to.magnitude - Me.Radius - 1.4f;
            return pull > 0.1f ? hit.WithKnockback(to, pull, Mathf.Max(0.15f, pull / 32f)) : hit;
        }

        // --- The lanes ---------------------------------------------------------------------------------------------------------

        public const float MiddleWidth = 4.4f, SideWidth = 4f, SideOffset = 4.6f; // metres; the offset is from a lane's middle line
        public const float LaneWarning = 1.5f, LaneStep = 0.4f; // seconds; one lane goes off after the other
        const float LaneDamage = 20f;

        // Down the middle of the lane, from the ruin to the bend and from there across the plaza to its far edge.
        public static List<HazardSpec> Middle(int lane, float windup)
        {
            const float Short = 1.5f; // of the bend, so nobody standing in it is struck by both parts
            Vector3 bend = SiegeMap.Path(lane)[1], gate = SiegeMap.Path(lane)[2];
            return new List<HazardSpec>
            {
                HazardSpec.Line(bend, -bend.normalized, bend.magnitude + SiegeMap.PlazaRadius, MiddleWidth, windup),
                HazardSpec.Line(gate, SiegeMap.GateFacing(lane), Vector3.Distance(gate, bend) - Short, MiddleWidth, windup),
            };
        }

        // Both sides of the same way, on the plaza only: a lane has no room left beside its middle to step to.
        public static List<HazardSpec> Sides(int lane, float windup)
        {
            Vector3 along = -SiegeMap.Path(lane)[1].normalized, across = Vector3.Cross(Vector3.up, along) * SideOffset;
            float half = Mathf.Sqrt(SiegeMap.PlazaRadius * SiegeMap.PlazaRadius - SideOffset * SideOffset);
            return new List<HazardSpec>
            {
                HazardSpec.Line(across - along * half, along, half * 2f, SideWidth, windup),
                HazardSpec.Line(-across - along * half, along, half * 2f, SideWidth, windup),
            };
        }

        // It stands still until the last of them has struck, and a stun or silence calls off all that are left. They cross near the
        // shrine, so somebody there is hurt by one of the middles and one of the sides at most, not by all three in turn.
        void Lanes()
        {
            var byMiddles = new HashSet<Health>();
            var bySides = new HashSet<Health>();
            for (int i = 0; i < SiegeMap.Lanes; i++)
            {
                int lane = (firstLane + i) % SiegeMap.Lanes;
                float windup = LaneWarning + i * LaneStep;
                List<SiegeAttack> middle = Down(Middle(lane, windup), byMiddles);
                if (i < SiegeMap.Lanes - 1)
                {
                    foreach (SiegeAttack part in middle) Extra(part);
                    if (fury) After(windup, () => { foreach (SiegeAttack side in Down(Sides(lane, LaneWarning), bySides)) Extra(side); });
                    continue;
                }
                Together(middle, fury ? 0f : 1.8f);
                if (fury) FollowWith(middle[0], () => Together(Down(Sides(lane, LaneWarning), bySides), 1.8f));
            }
            firstLane++;
        }

        // `struck`: whoever one of them has struck already. A hit without damage doesn't land.
        static List<SiegeAttack> Down(List<HazardSpec> lines, HashSet<Health> struck) => lines.ConvertAll(spec => new SiegeAttack
        {
            Spec = spec,
            Damage = LaneDamage,
            Riders = (victim, hit) =>
            {
                if (!struck.Add(victim)) hit.Damage = 0f;
                return hit;
            },
        });

        // --- From a distance -----------------------------------------------------------------------------------------------------

        bool AnyoneFurtherThan(float distance)
        {
            foreach (NetPlayer p in NetPlayer.All)
                if (p != null && !p.Health.IsDead && !Stealthed.IsStealthed(p.gameObject) && Flat(p.transform.position, At) > distance) return true;
            return false;
        }

        // Under every player, wherever they are; in the second phase again under where they have gone.
        void Bombard()
        {
            if (!Together(Blasts(2, 19f, 1.3f), 1.8f) || !fury) return;
            After(1f, () => { foreach (SiegeAttack blast in Blasts(1, 19f, 1.3f)) Extra(blast); });
        }

        // Swarmers climb out of the ground of the plaza, a few in each place, and run for the shrine. Not out of the lanes, which
        // are closed by now. Stopping it in time means none come.
        void Call()
        {
            if (!called) Game.Announce("THE GATEMASTER CALLS", "Swarmers climb out of the green marks on the plaza");
            called = true;
            HazardSpec here = CircleAt(At, 2f, 1.4f).Tinted(CallTint);
            here.Direction = Me.transform.forward;
            Act(new SiegeAttack { Spec = here, Recovery = 1.2f });
            int each = NetPlayer.All.Count > 1 ? 2 : 1;
            for (int place = 0; place < SiegeMap.FinalePlaces; place++)
                for (int i = 0; i < each; i++)
                {
                    Vector3 facing = -SiegeMap.FinalePlace(place).normalized, at = SiegeMap.FinalePlace(place) + facing * (i * 1.8f);
                    Extra(new SiegeAttack
                    {
                        Spec = CircleAt(at, 0.8f, 1.4f).Tinted(CallTint),
                        Struck = () =>
                        {
                            Vector3 across = Vector3.Cross(Vector3.up, facing);
                            int many = SiegeTuning.SwarmersCalled(Game.StrengthWave);
                            for (int n = 0; n < many; n++)
                                Game.SpawnEnemy(SiegeEnemyKind.Swarmer, false, at + across * ((n - (many - 1) * 0.5f) * SiegeTuning.PackSpacing));
                        },
                    });
                }
        }

        // Half its health is gone. A shockwave clears the space around it and announces the change of pace.
        void EnterFury()
        {
            fury = true;
            lanesAt = Time.time; // the first thing it does is show what has changed
            channelAt = Mathf.Max(channelAt, Time.time + 12f);
            Game.Announce("THE GATEMASTER IS ENRAGED", "Its blows come faster, and both sides of each lane are struck after the middle");
            Game.Fx(SiegeFxKind.Burst, new Color(1f, 0.8f, 0.3f), At, 5f, 0.6f);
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
