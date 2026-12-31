using System.Collections.Generic;
using Anathema.Combat;
using Anathema.Net;
using UnityEngine;

namespace Anathema.Siege
{
    // What the final bosses other than the Tyrant have in common: below half health they speed up and do more at once, and like
    // every boss they turn on the shrine now and then. Everything they do with the arena is a building block of SiegeBossBrain.Arena;
    // here is who uses what, when, and how hard it hits.
    public abstract class FinalBossBrain : SiegeBossBrain
    {
        const float Notice = 14f;

        protected bool Fury { get; private set; }
        protected NetPlayer Foe { get; private set; } // whoever it fights at the moment

        // Wind-ups in the second phase. Recovery stays as it was: the openings are what the players have learnt to use.
        protected float Quick(float windup) => Fury ? windup * 0.85f : windup;

        protected abstract void Fight(Vector3 target);
        protected abstract void StrikeShrine();
        protected abstract void Enraged(out string title, out string line);
        protected virtual float ShrineFrom => ShrineReach; // how close it goes to strike the shrine
        protected virtual float Speed => 1f;

        protected sealed override void Think()
        {
            if (!Fury && MayAct && Me.Health.Current <= Me.Health.Max * 0.5f)
            {
                // Half its health is gone. A shockwave clears the space around it and announces the change of pace.
                Fury = true;
                Enraged(out string title, out string line);
                Game.Announce(title, line);
                Game.Fx(SiegeFxKind.Burst, new Color(1f, 0.45f, 0.12f), At, 5f, 0.6f);
                Shockwave(5f, 1.5f, 20f, 0.8f, 5f);
                return;
            }
            NetPlayer player = Opponent(Notice);
            if (!TurnsOnShrine(player))
            {
                Foe = player;
                Fight(player.transform.position);
                return;
            }
            if (!Me.WalkTo(ShrineAt, ShrineFrom, Speed) || !MayAct) return;
            ShrineStruck();
            StrikeShrine();
        }

        // The orange circle round itself.
        protected void Shockwave(float radius, float windup, float damage, float recovery, float knock, float shrineDamage = 0f)
        {
            Act(new SiegeAttack
            {
                Spec = CircleAt(At, radius, windup).Tinted(HazardSpec.Heavy),
                Damage = damage,
                ShrineDamage = shrineDamage,
                Heavy = true,
                Interruptible = false,
                Recovery = recovery,
                Riders = KnockFrom(At, knock),
            });
        }

        protected void Sweep(Vector3 target, float reach, float degrees, float damage, float windup, float recovery)
        {
            Act(new SiegeAttack
            {
                Spec = HazardSpec.Cone(At, Toward(target), reach, degrees, windup),
                Damage = damage,
                ShrineDamage = 8f,
                Recovery = recovery,
            });
        }

        // The first time it does something new, it says what to do about it.
        readonly HashSet<string> told = new HashSet<string>();
        protected void Tell(string title, string line)
        {
            if (told.Add(title)) Game.Announce(title, line);
        }
    }

    // Slow, and the ground is its weapon. Rocks rain down all over the arena; its slams send shockwaves rolling outwards, to be
    // met by stepping over the ground that has just been struck; and when it roars, only the ground behind a fallen boulder is safe.
    public class ColossusBrain : FinalBossBrain
    {
        public enum Move { Approach, Sweep, Quake, Rockfall }

        const float Melee = 3.7f, RocksCooldown = 12f;

        // The back of its hand, slower and heavier than anybody else's, or a stone it breaks out of itself.
        protected override BossBasic Basic => new BossBasic { Damage = 4f, Starts = 6.5f, Reach = 4.8f, Lunge = 2f, Every = 1.4f, Between = 2, Throws = 13f };

        float rocksAt;
        int swings;

        protected override float Speed => 0.85f;

        protected override void Started()
        {
            base.Started();
            rocksAt = Time.time + 5f;
            DevastateFrom(17f);
        }

        public static Move Choose(float distance, bool rocks, int swings)
        {
            if (rocks) return Move.Rockfall;
            if (distance > Melee) return Move.Approach;
            return swings >= 2 ? Move.Quake : Move.Sweep;
        }

        protected override void Fight(Vector3 target)
        {
            if (Devastate(Shelter, Quick(5f), 28f, "THE COLOSSUS IS ABOUT TO ROAR", "Get behind the boulder")) return;
            BasicTurn(Foe);
            switch (Choose(Flat(target, At), Time.time >= rocksAt, swings))
            {
                case Move.Rockfall when MayAct:
                    rocksAt = Time.time + RocksCooldown;
                    Rocks();
                    return;
                case Move.Quake when MayAct:
                    swings = 0;
                    Quake(target);
                    return;
            }
            if (!Me.WalkTo(target, Melee, Speed) || !MayAct) return;
            swings++;
            Sweep(target, 4.8f, 120f, 21f, Quick(1f), 0.9f);
        }

        // The boulder needs room to land between it and the shelter.
        HazardSpec? Shelter(Vector3 clear)
        {
            if (Flat(clear, At) < 6.5f) return null;
            HazardSpec lee = SiegeRefuge.Lee(clear, At, 0f);
            return SiegeRefuge.Roomy(lee.Origin, 1.2f) ? lee : (HazardSpec?)null;
        }

        // Two showers, three in the second phase, each over wherever everybody has got to.
        void Rocks()
        {
            Tell("THE COLOSSUS SHAKES THE MOUNTAIN", "Watch the shadows of the falling rocks");
            Act(Cast(1.4f, 1.8f));
            Rockfall(7, 20f, 1.4f);
            for (int i = 1; i <= (Fury ? 2 : 1); i++) After(1.1f * i, () => Rockfall(6, 20f, 1.4f));
        }

        public const float QuakeStep = 3.5f, QuakeInterval = 0.8f;

        // Circle, then ring after ring around it.
        public static HazardSpec Ripple(Vector3 at, int ring, float windup) =>
            ring == 0 ? HazardSpec.Circle(at, QuakeStep, windup).Tinted(HazardSpec.Heavy) : HazardSpec.Ring(at, QuakeStep * ring, QuakeStep * (ring + 1), windup);

        // No shove: it would throw people into the next ring.
        void Quake(Vector3 target)
        {
            const float Warning = 1.4f;
            Vector3 at = At + Toward(target) * 1.6f;
            int rings = Fury ? 4 : 3;
            HazardSpec slam = Ripple(at, 0, Warning);
            slam.Direction = Toward(at);
            Act(new SiegeAttack { Spec = slam, Damage = 33f, ShrineDamage = 12f, Heavy = true, Interruptible = false, Recovery = QuakeInterval * rings + 0.6f });
            for (int i = 1; i <= rings; i++)
            {
                int ring = i;
                After(QuakeInterval * i, () => Extra(new SiegeAttack { Spec = Ripple(at, ring, Warning), Damage = 19f, Interruptible = false }));
            }
        }

        protected override void StrikeShrine()
        {
            Act(new SiegeAttack
            {
                Spec = CircleAt(At + Toward(ShrineAt) * 2.4f, 3.4f, 1.3f).Tinted(HazardSpec.Heavy),
                Damage = 33f,
                ShrineDamage = 20f,
                Heavy = true,
                Interruptible = false,
                Recovery = 2.3f,
                Riders = KnockFrom(At, 4f),
            });
        }

        protected override void Enraged(out string title, out string line)
        {
            title = "THE COLOSSUS CRACKS OPEN";
            line = "More rocks fall, and its shockwaves roll further";
        }
    }

    // Never stands still for long and never lets anybody else. Walls of beams cross the arena with a gap to go through, the
    // lattice strikes one half of the floor and then the other, and it is gone as soon as somebody gets close. Its lance is the
    // moment to turn a blow aside.
    public class WeaverBrain : FinalBossBrain
    {
        public enum Move { Walls, Lattice, Blink, Spokes, Lance, Volley }

        const float Near = 6f, Far = 9.5f, Close = 4.5f, LanceReach = 15f, Pause = 0.9f;
        const float WallCooldown = 21f, LatticeCooldown = 15f, SpokesCooldown = 9f, BlinkCooldown = 10f;

        static readonly Color Light = new Color(0.55f, 1f, 0.95f);

        // A thread of light that turns after its target, at any distance it fights from.
        protected override BossBasic Basic => new BossBasic { Damage = 4f, Starts = 13f, Reach = 15f, Every = 1.1f, Between = 3, Bolt = true };

        float wallsAt, latticeAt, spokesAt, blinkAt;

        protected override void Started()
        {
            base.Started();
            wallsAt = Time.time + 4f;
            latticeAt = Time.time + 13f;
            blinkAt = Time.time + 6f;
            DevastateFrom(24f);
        }

        // `crossing`: walls are on their way. Whoever watches for the gap has only the lance to look out for besides.
        public static Move Choose(float distance, bool crossing, bool walls, bool lattice, bool blink, bool spokes)
        {
            if (distance < Close && blink) return Move.Blink;
            if (crossing) return Move.Lance;
            if (walls) return Move.Walls;
            if (lattice) return Move.Lattice;
            if (spokes) return Move.Spokes;
            return distance < Close ? Move.Lance : Move.Volley;
        }

        protected override void Fight(Vector3 target)
        {
            float distance = Flat(target, At);
            if (!SiegeMap.Open(At, target))
            {
                Me.WalkTo(target, Close); // round the corner of a lane: nothing it has would reach them
                return;
            }
            BasicTurn(Foe);
            if (!MayAct)
            {
                if (!Me.Attacking) KeepAway(target);
                return;
            }
            if (Devastate(true, Quick(4.5f), 30f, "THE WEAVER CLOSES ITS WEB")) return;
            switch (Choose(distance, SiegeHazard.ArenaTaken, Time.time >= wallsAt, Time.time >= latticeAt, Time.time >= blinkAt, Time.time >= spokesAt))
            {
                case Move.Walls:
                    bool raised = Walls(Fury ? 3 : 2, 22f);
                    wallsAt = Time.time + (raised ? WallCooldown : 2f);
                    if (!raised) break;
                    Tell("THE WEAVER SENDS WALLS OF LIGHT", "Go through the gap in each");
                    Act(Cast(1.2f, 1f), Pause);
                    break;
                case Move.Lattice:
                    latticeAt = Time.time + LatticeCooldown;
                    Tell("THE WEAVER LAYS A LATTICE", "Step onto the strips that have just been struck");
                    Lattice(20f, Quick(1.7f), Fury);
                    break;
                case Move.Blink:
                    blinkAt = Time.time + (Blink(Light) ? Quick(BlinkCooldown) : 2f);
                    break;
                case Move.Spokes:
                    spokesAt = Time.time + SpokesCooldown;
                    Spokes(target);
                    break;
                case Move.Lance:
                    Lance(target);
                    break;
                default:
                    Volley(target, 5, 10f, Quick(1f), 1.7f, Pause, true);
                    break;
            }
        }

        void KeepAway(Vector3 target)
        {
            if (Flat(target, At) < Near) Me.Walk(HeraldBrain.Retreat(At, target));
            else Me.WalkTo(target, Far);
        }

        // It never stands still for one either.
        protected override void MoveWithBasic(Vector3 target) => KeepAway(target);

        // Beams from itself in all directions, then again in between.
        void Spokes(Vector3 target)
        {
            const int Count = 6;
            Vector3 aim = Toward(target);
            float windup = Quick(1.2f);
            for (int i = 0; i < Count; i++)
            {
                SiegeAttack spoke = Spoke(Quaternion.Euler(0f, 360f * i / Count, 0f) * aim, windup);
                if (i == 0) Act(spoke, Pause);
                else Extra(spoke);
            }
            After(windup + 0.1f, () =>
            {
                for (int i = 0; i < Count; i++) Extra(Spoke(Quaternion.Euler(0f, 360f * (i + 0.5f) / Count, 0f) * aim, 0.9f));
            });
        }

        SiegeAttack Spoke(Vector3 direction, float windup) =>
            new SiegeAttack { Spec = LineTo(direction, 13f, 1.5f, windup), Damage = 19f, Recovery = 2.2f };

        void Lance(Vector3 target)
        {
            Act(new SiegeAttack
            {
                Spec = LineTo(Toward(target), LanceReach, 1.4f, 1.2f).Tinted(HazardSpec.Heavy),
                Damage = 27f,
                ShrineDamage = 19f,
                Heavy = true,
                Interruptible = false,
                Recovery = 1.6f,
            }, Pause);
        }

        protected override float ShrineFrom => LanceReach - 5f;
        protected override void StrikeShrine() => Lance(ShrineAt);

        protected override void Enraged(out string title, out string line)
        {
            title = "THE WEAVER PULLS THE THREADS TIGHT";
            line = "One more wall in every volley, and the lattice crosses itself";
        }
    }

    // A storm with a body. It covers the arena but for an eye that drifts, dashes through people three times in a row, and calls
    // lightning down on wherever they have just been: keep moving, and know where the eye is.
    public class TempestBrain : FinalBossBrain
    {
        public enum Move { Approach, Swipe, Gust, Dash, Chase, Storm }

        const float Melee = 3.3f, DashFrom = 5f;
        const float StormCooldown = 27f, DashCooldown = 11f, ChaseCooldown = 9f, GustCooldown = 9f;

        static readonly Color Bolt = new Color(1f, 0.95f, 0.55f);

        // The quickest of them: a lash of wind as it darts in, or a pair of sparks. No basic comes while its storm rages, which is a
        // quarter of the time and more, so it makes up for that in between.
        protected override BossBasic Basic => new BossBasic { Damage = 3f, Starts = 6.5f, Reach = 4.4f, Lunge = 2.4f, Every = 1f, Between = 3, Throws = 13f, Twice = true };

        float stormAt, dashAt, chaseAt, gustAt;

        protected override float Speed => Fury ? 1.25f : 1.15f;

        protected override void Started()
        {
            base.Started();
            dashAt = Time.time + 3f;
            stormAt = Time.time + 9f;
            chaseAt = Time.time + 6f;
            DevastateFrom(26f);
        }

        // `raging`: the storm is out. It stays with people then, but neither shoves them out of the eye nor crosses it.
        public static Move Choose(float distance, bool raging, bool storm, bool dash, bool chase, bool gust)
        {
            if (raging) return distance > Melee ? Move.Approach : Move.Swipe;
            if (storm) return Move.Storm;
            if (dash && distance >= DashFrom) return Move.Dash;
            if (chase) return Move.Chase;
            if (distance > Melee) return Move.Approach;
            return gust ? Move.Gust : Move.Swipe;
        }

        protected override void Fight(Vector3 target)
        {
            if (Devastate(true, Quick(4.5f), 30f, "THE TEMPEST SPLITS THE SKY")) return;
            // Darting in for a basic would leave it too near to dash, and it never would. A spark doesn't.
            float distance = Flat(target, At);
            if (Time.time < dashAt || distance < DashFrom || distance > Basic.Starts) BasicTurn(Foe);
            if (MayAct)
                switch (Choose(distance, SiegeHazard.ArenaTaken, Time.time >= stormAt, Time.time >= dashAt, Time.time >= chaseAt, Time.time >= gustAt))
                {
                    case Move.Storm:
                        bool broke = Storm(Fury ? 5.5f : 4.5f, Quick(3.5f));
                        stormAt = Time.time + (broke ? StormCooldown : 2f);
                        if (!broke) break;
                        Game.Announce("THE STORM CLOSES IN", "Stay inside its eye as it drifts");
                        Act(Cast(1.5f, 1f));
                        return;
                    case Move.Dash:
                        dashAt = Time.time + (Dash(Fury ? 4 : 3, Quick(1f)) ? DashCooldown : 1.5f);
                        if (dashAt > Time.time + 2f) return;
                        break;
                    case Move.Chase:
                        chaseAt = Time.time + ChaseCooldown;
                        Chase();
                        return;
                    case Move.Gust:
                        gustAt = Time.time + GustCooldown;
                        Shockwave(4.4f, Quick(1.2f), 24f, 1.7f, 6f);
                        return;
                }
            if (!Me.WalkTo(target, Melee, Speed) || !MayAct) return;
            Sweep(target, 4.3f, 100f, 18f, Quick(0.85f), 0.8f);
        }

        // One charge after another, each aimed anew. Turning any of them aside ends it. Only the last leaves it open.
        bool Dash(int left, float windup)
        {
            NetPlayer player = Nearest(16f);
            if (player == null) return false;
            if (left > 1) return TryCharge(player.transform.position, 14f, 2.2f, 22f, 22f, windup, 0.15f, () => Dash(left - 1, 0.8f));
            return TryCharge(player.transform.position, 14f, 2.2f, 22f, 22f, windup, 1.9f);
        }

        // Bolt after bolt under everybody's feet.
        void Chase()
        {
            int rounds = Fury ? 4 : 3;
            List<SiegeAttack> first = Bolts(1.1f);
            if (first.Count == 0) return;
            first[0].Recovery = 0.7f * rounds + 1f;
            Act(first[0]);
            for (int i = 1; i < first.Count; i++) Extra(first[i]);
            for (int i = 1; i < rounds; i++)
                After(0.7f * i, () =>
                {
                    foreach (SiegeAttack bolt in Bolts(1.1f)) Extra(bolt);
                });
        }

        List<SiegeAttack> Bolts(float windup)
        {
            List<SiegeAttack> bolts = Blasts(1, 17f, windup);
            foreach (SiegeAttack bolt in bolts) bolt.Struck = () => Flash(bolt.Spec.Origin);
            return bolts;
        }

        void Flash(Vector3 at) => Game.Fx(SiegeFxKind.Beam, Bolt, at + new Vector3(1.5f, 12f, 0f), 0.5f, 0.3f, at);

        protected override float ShrineFrom => 7f;

        protected override void StrikeShrine()
        {
            Act(new SiegeAttack
            {
                Spec = CircleAt(ShrineAt, 3f, 1.3f).Tinted(HazardSpec.Heavy),
                Damage = 30f,
                ShrineDamage = 20f,
                Heavy = true,
                Interruptible = false,
                Recovery = 2.4f,
                Struck = () => Flash(ShrineAt),
            });
        }

        protected override void Enraged(out string title, out string line)
        {
            title = "THE TEMPEST BREAKS LOOSE";
            line = "One more dash, one more bolt, and a fiercer storm";
        }
    }

    // It wants the floor. Its pools stay and add up, so where to fight has to be chosen; its nests hatch unless somebody stands on
    // them at the right moment; and it comes down on whoever keeps the furthest away.
    public class MatriarchBrain : FinalBossBrain
    {
        public enum Move { Approach, Bite, Thrash, Pounce, Spit, Nests }

        const float Melee = 3.4f, PounceFrom = 5.5f, PounceReach = 14f;
        const float NestCooldown = 24f, SpitCooldown = 8.5f, PounceCooldown = 9f;
        const int CrowdLimit = 8; // no more nests on top of this many enemies

        // A snap of its jaws, or a gob of venom. That one leaves no pool.
        protected override BossBasic Basic => new BossBasic { Damage = 3.5f, Starts = 6f, Reach = 4.3f, Lunge = 2.2f, Every = 1.2f, Between = 2, Throws = 13f };

        float nestsAt, spitAt, pounceAt;
        int bites;

        protected override void Started()
        {
            base.Started();
            spitAt = Time.time + 3f;
            nestsAt = Time.time + 9f;
            pounceAt = Time.time + 5f;
            DevastateFrom(22f);
        }

        // `furthest`: the distance of whoever is furthest away but still in reach.
        public static Move Choose(float distance, float furthest, bool nests, bool spit, bool pounce, int bites)
        {
            if (nests) return Move.Nests;
            if (pounce && furthest >= PounceFrom) return Move.Pounce;
            if (spit) return Move.Spit;
            if (distance > Melee) return Move.Approach;
            return bites >= 2 ? Move.Thrash : Move.Bite;
        }

        protected override void Fight(Vector3 target)
        {
            if (Devastate(false, Quick(4.5f), 30f, "THE MATRIARCH FLOODS THE ARENA")) return;
            BasicTurn(Foe);
            Vector3 far = Furthest(target);
            Move move = Choose(Flat(target, At), Flat(far, At), Time.time >= nestsAt && SiegeEnemy.All.Count <= CrowdLimit, Time.time >= spitAt, Time.time >= pounceAt, bites);
            if (MayAct)
                switch (move)
                {
                    case Move.Nests:
                        nestsAt = Time.time + NestCooldown;
                        Game.Announce("THE MATRIARCH LAYS HER NESTS", "Stand on each as it hatches to crush it");
                        Act(Cast(1.2f, 0.8f));
                        Nests((Fury ? 2 : 1) + NetPlayer.All.Count, 2);
                        return;
                    case Move.Spit:
                        spitAt = Time.time + Quick(SpitCooldown);
                        if (!Spit()) break;
                        Tell("THE GROUND TURNS FOUL", "Her pools stay for a while: mind where you leave them");
                        return;
                    case Move.Pounce:
                        pounceAt = Time.time + PounceCooldown;
                        Come(far, Fury ? 2 : 1);
                        return;
                }
            if (!Me.WalkTo(target, Melee) || !MayAct) return;
            if (move == Move.Thrash)
            {
                bites = 0;
                Shockwave(4.3f, Quick(1.25f), 30f, 1.9f, 4f, 12f);
                return;
            }
            bites++;
            Sweep(target, 4.2f, 90f, 18f, Quick(0.85f), 0.75f);
        }

        Vector3 Furthest(Vector3 otherwise)
        {
            float best = 0f;
            foreach (NetPlayer p in NetPlayer.All)
            {
                if (p == null || p.Health.IsDead || Stealthed.IsStealthed(p.gameObject)) continue;
                float distance = Flat(p.transform.position, At);
                if (distance <= best || distance > PounceReach || !SiegeMap.Open(At, p.transform.position)) continue;
                best = distance;
                otherwise = p.transform.position;
            }
            return otherwise;
        }

        bool Spit()
        {
            List<SiegeAttack> pools = Pools(Fury ? 3 : 2, 4.5f, Quick(1.2f));
            if (pools.Count == 0) return false;
            pools[0].Recovery = 1.6f;
            Act(pools[0]);
            for (int i = 1; i < pools.Count; i++) Extra(pools[i]);
            return true;
        }

        void Come(Vector3 target, int times)
        {
            var landing = new SiegeAttack
            {
                Spec = CircleAt(Landing(target), 3.2f, Quick(1.2f)).Tinted(HazardSpec.Heavy),
                Damage = 31f,
                Heavy = true,
                Interruptible = false,
                Recovery = times > 1 ? 0.2f : 1.9f,
            };
            Pounce(landing);
            if (times > 1) FollowWith(landing, () => Come(Furthest(target), times - 1));
        }

        protected override void StrikeShrine() => Shockwave(4.3f, 1.25f, 30f, 2.3f, 4f, 20f);

        protected override void Enraged(out string title, out string line)
        {
            title = "THE MATRIARCH IS ENRAGED";
            line = "She pounces twice, spits more and lays another nest";
        }
    }
}
