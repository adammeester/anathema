using System;
using System.Collections.Generic;
using Anathema.Combat;
using Anathema.Net;
using UnityEngine;

namespace Anathema.Siege
{
    // The survival event's giant: it can't be hurt, moved or held.
    public static class SiegeGiant
    {
        public const float Speed = 3f;

        // Weathered stone, twice as tall as a boss: fists down to the ground, slabs standing out of its back, and a cold light
        // in its chest and eyes that nothing marked on the ground could be mistaken for.
        public static float Build(Transform root, out float radius, out string displayName)
        {
            var stone = new Color(0.66f, 0.63f, 0.55f);
            var moss = new Color(0.3f, 0.42f, 0.2f);
            var glow = new Color(0.35f, 0.95f, 1f);
            foreach (float side in new[] { -1f, 1f })
            {
                SiegeBody.Part(root, PrimitiveType.Cube, stone * 0.55f, new Vector3(0.85f * side, 0.3f, 0.2f), new Vector3(1.35f, 0.6f, 1.9f));
                SiegeBody.Part(root, PrimitiveType.Cube, stone * 0.7f, new Vector3(0.85f * side, 1.3f, 0f), new Vector3(1.05f, 1.8f, 1.2f));
                SiegeBody.Part(root, PrimitiveType.Sphere, stone * 1.1f, new Vector3(1.75f * side, 4.75f, 0f), Vector3.one * 1.8f);
                SiegeBody.Part(root, PrimitiveType.Sphere, moss, new Vector3(1.8f * side, 5.3f, -0.15f), new Vector3(1.45f, 0.9f, 1.4f));
                SiegeBody.Part(root, PrimitiveType.Capsule, stone * 0.8f, new Vector3(2f * side, 3.3f, 0.35f), new Vector3(0.85f, 1.1f, 0.85f), new Vector3(-14f, 0f, 0f));
                SiegeBody.Part(root, PrimitiveType.Cube, stone * 0.6f, new Vector3(2.05f * side, 1.6f, 0.95f), new Vector3(1.3f, 1.5f, 1.5f), new Vector3(-8f, 0f, 0f));
                SiegeBody.Part(root, PrimitiveType.Cube, glow, new Vector3(0.28f * side, 5.55f, 1.27f), new Vector3(0.3f, 0.2f, 0.12f));
                SiegeBody.Part(root, PrimitiveType.Cube, stone * 0.75f, new Vector3(0.8f * side, 5.2f, -0.95f), new Vector3(0.65f, 1.8f, 0.4f), new Vector3(-24f, 0f, -14f * side));
            }
            SiegeBody.Part(root, PrimitiveType.Cube, stone * 0.65f, new Vector3(0f, 2.35f, 0f), new Vector3(2.3f, 0.8f, 1.4f));
            SiegeBody.Part(root, PrimitiveType.Cube, stone, new Vector3(0f, 3.8f, 0.05f), new Vector3(2.9f, 2.3f, 1.9f), new Vector3(8f, 0f, 0f));
            SiegeBody.Part(root, PrimitiveType.Cube, glow, new Vector3(0f, 4f, 1.02f), new Vector3(0.75f, 0.75f, 0.2f), new Vector3(8f, 0f, 45f));
            SiegeBody.Part(root, PrimitiveType.Cube, stone * 0.75f, new Vector3(0f, 5.5f, -0.9f), new Vector3(0.8f, 2.2f, 0.45f), new Vector3(-24f, 0f, 0f));
            SiegeBody.Part(root, PrimitiveType.Cube, stone * 1.2f, new Vector3(0f, 5.5f, 0.65f), new Vector3(1.15f, 1.1f, 1.15f));
            SiegeBody.Part(root, PrimitiveType.Cube, stone * 0.6f, new Vector3(0f, 5.95f, 1.15f), new Vector3(1.3f, 0.3f, 0.35f));
            radius = 2f;
            displayName = "The Giant";
            return 6.5f;
        }

        // Without this a stun of no length would still hold it for the frame it is there. On a duel's opponent it keeps
        // whatever is thrown at it before the fight from holding it once the fight begins.
        internal sealed class Unmoved : MonoBehaviour, IUnstoppable
        {
            public bool Unstoppable => !TryGetComponent(out SiegeEnemy me) || SiegeEventEnemies.Untouchable(me.Kind);
        }
    }

    // One minute of reading the ground. It has five attacks, and each is answered in its own way:
    //   Slam:   an orange circle on whoever is near. Walk out of it.
    //   Charge: an orange lane through whoever is far away. Step aside.
    //   Rocks:  a red circle under everybody and some beside them, round after round. Keep moving.
    //   Rings:  from the middle of the arena, by turns everything but the ground at its feet and only the ground at its feet.
    //           Go in, then out, or the other way round.
    //   Cracks: red lines out from its feet to the edge. Stand between two; the next set runs through the gaps.
    // It never uses the same one twice in a row. Each third of the fight shortens the pauses and brings more of everything, and
    // in the last, rocks fall during its other attacks as well.
    //
    // Nothing is marked unless everybody can still walk to a safe place in time, whatever else is on the ground already
    // (WayOut), so any of them can be survived without a leap or a counter, on the fastest difficulty tier too.
    public class GiantBrain : SiegeBossBrain
    {
        public enum Move { Slam, Charge, Rocks, Rings, Cracks }

        // Before growth over the waves, like every boss's: on wave 4 a hero has about 270 health and this is multiplied by 1.6,
        // so a blow takes 20 to 27% of it and the fourth or fifth mistake is the last.
        public const float SlamDamage = 46f, ChargeDamage = 42f, RockDamage = 34f, RingDamage = 38f, CrackDamage = 36f;

        // Every wind-up is long enough to walk out of the mark from its very middle, at the slowest champion's pace, with time
        // to notice it first, and 20% shorter than this on the highest tiers (SiegeDifficulty.FastBossTime).
        public const float SlamWindup = 1.9f, ChargeWindup = 1.4f, RockWindup = 1.2f, FeetWindup = 2.2f, CrackWindup = 1.9f, NextCrackWindup = 1.6f;
        const float WalkSpeed = 4.8f, Notice = 0.3f;

        const float SlamRadius = 5f, SlamReach = 10f;
        public const float ChargeSpeed = 20f, ChargeWidth = 5f;
        const float ChargeFrom = 5f;
        public const float FeetRadius = 6.5f; // rings: what is safe in one half and struck in the other
        // Cracks start where they no longer run into each other, and the ground inside is struck as one, so nobody is ever
        // caught by two at once.
        const int CrackCount = 8;
        const float CrackWidth = 2.4f, CrackCentre = 3.7f, CracksFrom = CrackCentre + 0.6f;

        // Per third of the fight.
        static readonly float[] Pauses = { 1.1f, 0.6f, 0.2f }, Open = { 0.9f, 0.7f, 0.5f }, RoundGap = { 1.5f, 1.2f, 1f };
        static readonly int[] Slams = { 1, 2, 2 }, Charges = { 1, 1, 2 }, RingHalves = { 2, 2, 3 }, CrackSets = { 2, 2, 3 }, Rounds = { 2, 3, 4 }, Strays = { 1, 3, 4 };
        const float HailGap = 1.6f; // seconds between the rocks that fall during everything else in the last third

        const float Leash = 5f;    // it stays this near the middle by itself; only a charge takes it further
        const float Apart = 0.3f;  // two marks that strike closer together than this never share any ground

        struct Mark
        {
            public HazardSpec Spec;
            public float Strikes;
        }

        readonly List<Mark> laid = new List<Mark>();
        readonly List<Move> bag = new List<Move>();
        readonly System.Random random = new System.Random();
        Move? last;
        Func<bool> then;     // the next link of the attack it is in the middle of; false when it can't be marked yet
        float thenBy, restUntil = -1f, nextRound;
        int step, turn, rounds;
        bool toCentre, feetFirst;
        Vector3 centre;

        protected override void Started()
        {
            base.Started();
            centre = SiegeArenas.Centre(SiegeArenas.At(At));
            Me.gameObject.AddComponent<SiegeGiant.Unmoved>();
        }

        // --- What it does next -----------------------------------------------------------------------------------------------

        protected override void Think()
        {
            if (!Game.EventFighting) return;
            if (restUntil < 0f) restUntil = Time.time + 0.8f;
            Harden();
            Hail();
            if (then != null)
            {
                if (!Me.Ready) return;
                Func<bool> next = then;
                then = null; // it may ask for one more after it
                if (next()) return;
                if (Time.time < thenBy) then = next;
                else toCentre = false;
            }
            else if (Me.Ready && rounds == 0 && Time.time >= restUntil && BeginNext()) return;
            Prowl();
        }

        public override void TickDuringAttack()
        {
            base.TickDuringAttack();
            if (Game != null && Game.EventFighting) Hail();
        }

        void Harden()
        {
            int now = StepAt(Game.StageRemaining);
            if (now <= step) return;
            step = now;
            Game.Fx(SiegeFxKind.Ring, new Color(0.35f, 0.95f, 1f), At, 6f, 0.6f);
            Game.Announce("THE GIANT SPEEDS UP", step == 1 ? "Shorter pauses between its attacks, and more falling rocks" : "Rocks now fall during its other attacks as well");
        }

        // Which third of the fight it is, 0 to 2.
        public static int StepAt(float remaining) => Mathf.Clamp((int)((1f - remaining / SiegeEventTuning.SurvivalSeconds) * 3f), 0, 2);

        // One of each before any comes round again, in a new order each time. What doesn't suit where everybody stands is kept
        // for as soon as it does.
        bool BeginNext()
        {
            for (int i = 0; i < bag.Count; i++)
                if (Begins(bag[i], i)) return true;
            var missing = new List<Move>();
            foreach (Move move in new[] { Move.Slam, Move.Charge, Move.Rocks, Move.Rings, Move.Cracks })
                if (move != last && !bag.Contains(move)) missing.Insert(random.Next(missing.Count + 1), move);
            int from = bag.Count;
            bag.AddRange(missing);
            for (int i = from; i < bag.Count; i++)
                if (Begins(bag[i], i)) return true;
            return false;
        }

        bool Begins(Move move, int place)
        {
            if (!Begin(move)) return false;
            bag.RemoveAt(place);
            last = move;
            return true;
        }

        bool Begin(Move move)
        {
            switch (move)
            {
                case Move.Slam: return Slam(Slams[step] - 1);
                case Move.Charge: return Charge(Charges[step] - 1);
                case Move.Rocks:
                    rounds = Rounds[step];
                    nextRound = Time.time;
                    Game.Fx(SiegeFxKind.Ring, Dust, At, 4f, 0.4f);
                    return true;
                case Move.Rings:
                    toCentre = true;
                    feetFirst = !feetFirst;
                    Chain(5f, () => Ring(RingHalves[step] - 1, feetFirst));
                    return true;
                default:
                    NetPlayer player = InTurn();
                    return Crack(CrackSets[step] - 1, player != null ? Toward(player.transform.position) : RandomWay(), CrackWindup);
            }
        }

        // Between two attacks it walks at the nearest player, or to the middle when that is where the next one starts.
        void Prowl()
        {
            NetPlayer player = Nearest(SiegeArenas.CommonRadius * 2f);
            if (toCentre || player == null) Me.WalkTo(centre, 0.4f, toCentre ? 1.6f : 1f);
            else if (Flat(player.transform.position, At) > 3f)
                Me.WalkTo(centre + Vector3.ClampMagnitude(player.transform.position - centre, Leash), 0.5f);
        }

        // Asks for another link after `seconds`, and lets go of the chain if it still can't be marked a while later.
        void Chain(float seconds, Func<bool> next)
        {
            then = next;
            thenBy = Time.time + seconds + 0.8f;
        }

        // Begins an attack once everybody has somewhere to go from it, and rests for the length of the pause after it.
        bool Strike(SiegeAttack attack, params HazardSpec[] beside)
        {
            var marks = new List<HazardSpec> { attack.Spec };
            marks.AddRange(beside);
            if (!Allowed(marks)) return false;
            foreach (HazardSpec spec in marks) Note(spec);
            attack.Interruptible = false;
            Act(attack);
            foreach (HazardSpec spec in beside) Extra(new SiegeAttack { Spec = spec, Damage = attack.Damage, Interruptible = false });
            Rest(attack.Spec.Windup + attack.Recovery);
            return true;
        }

        void Rest(float seconds) => restUntil = Time.time + seconds + Pauses[step] * Game.BossTime;

        // --- Its attacks -----------------------------------------------------------------------------------------------------

        static readonly Color Dust = new Color(0.75f, 0.68f, 0.55f);

        // Turning it aside is worth it for the blow alone: unlike a boss, the giant isn't left open.
        bool Slam(int more)
        {
            NetPlayer player = Nearest(SlamReach);
            if (player == null && InTurn() != null) return false; // too far away; when nobody can be seen it hits anywhere
            Vector3 aim = player != null ? Toward(player.transform.position) : RandomWay();
            float reach = player != null ? Mathf.Clamp(Flat(player.transform.position, At), 3f, 6.5f) : 5f;
            HazardSpec spec = CircleAt(SiegeMap.Keep(At + aim * reach, 1f), SlamRadius, SlamWindup).Tinted(HazardSpec.Heavy);
            var slam = new SiegeAttack { Spec = spec, Damage = SlamDamage, Recovery = Open[step], Riders = KnockFrom(At, 3f) };
            if (!Strike(slam)) return false;
            if (more > 0) Chain(slam.Spec.Windup + slam.Recovery, () => Slam(more - 1));
            return true;
        }

        bool Charge(int more)
        {
            NetPlayer player = InTurn();
            if (player == null || Flat(player.transform.position, At) < ChargeFrom) return false;
            Vector3 target = player.transform.position;
            HazardSpec lane = LineTo(Toward(target), SiegeArenas.CommonRadius * 2f, ChargeWidth, ChargeWindup);
            // Dangerous from when it begins to run until it has come to the end of it.
            float running = lane.Length / ChargeSpeed;
            var marks = new List<HazardSpec>();
            for (float after = 0f; after < running + Apart; after += Apart)
            {
                HazardSpec mark = lane;
                mark.Windup += after / Game.BossTime;
                marks.Add(mark);
            }
            if (!Allowed(marks)) return false;
            if (!TryCharge(target, SiegeArenas.CommonRadius * 2f, ChargeWidth, ChargeSpeed, ChargeDamage, ChargeWindup, Open[step])) return false;
            foreach (HazardSpec mark in marks) Note(mark);
            float seconds = (ChargeWindup + Open[step]) * Game.BossTime + running;
            Rest(seconds);
            if (more > 0) Chain(seconds, () => Charge(more - 1));
            return true;
        }

        // `feet`: strikes the ground at its feet; otherwise all the rest. Only ever one half at a time is marked, so there is
        // always a place that is safe for now.
        bool Ring(int more, bool feet)
        {
            if (Flat(At, centre) > 0.5f) return false;
            HazardSpec spec = feet ? HazardSpec.Circle(centre, FeetRadius, FeetWindup)
                : HazardSpec.Ring(centre, FeetRadius, SiegeArenas.CommonRadius, WayInWindup());
            var ring = new SiegeAttack { Spec = spec, Damage = RingDamage, Recovery = more > 0 ? 0.05f : Open[step] };
            if (!Strike(ring)) return false;
            if (more > 0) Chain(ring.Spec.Windup + ring.Recovery, () => Ring(more - 1, !feet));
            else toCentre = false;
            return true;
        }

        // As long as whoever is furthest out needs to come in.
        float WayInWindup()
        {
            float furthest = 0f;
            foreach (NetPlayer p in Here()) furthest = Mathf.Max(furthest, Flat(p.transform.position, centre));
            return Mathf.Max(1.8f, ((furthest - FeetRadius + 0.5f) / WalkSpeed + Notice + 0.1f) / SiegeDifficulty.FastBossTime);
        }

        bool Crack(int more, Vector3 aim, float windup)
        {
            var lines = new List<HazardSpec>();
            for (int i = 0; i < CrackCount; i++)
            {
                Vector3 way = Quaternion.Euler(0f, 360f * i / CrackCount, 0f) * aim;
                float room = SiegeMap.Run(At, way, SiegeArenas.CommonRadius * 2f) - CracksFrom;
                if (room > 1f) lines.Add(HazardSpec.Line(At + way * CracksFrom, way, room, CrackWidth, windup));
            }
            var crack = new SiegeAttack { Spec = HazardSpec.Circle(At, CrackCentre, windup), Damage = CrackDamage, Recovery = more > 0 ? 0.05f : Open[step] };
            if (!Strike(crack, lines.ToArray())) return false;
            Vector3 between = Quaternion.Euler(0f, 180f / CrackCount, 0f) * aim;
            if (more > 0) Chain(crack.Spec.Windup + crack.Recovery, () => Crack(more - 1, between, NextCrackWindup));
            return true;
        }

        // --- Falling rocks -----------------------------------------------------------------------------------------------------

        void Hail()
        {
            if (Time.time < nextRound || SomebodyFlies()) return;
            if (rounds > 0)
            {
                Round(Strays[step]);
                nextRound = Time.time + RoundGap[step] * Game.BossTime;
                if (--rounds == 0) Rest(step < 2 ? RockWindup * Game.BossTime : 0f);
            }
            else if (step == 2)
            {
                Round(1);
                nextRound = Time.time + HailGap * Game.BossTime;
            }
        }

        // One under every player it can see and `strays` near them. With nobody to be seen they fall anywhere.
        void Round(int strays)
        {
            var under = new List<Vector3>();
            foreach (NetPlayer p in Here())
                if (!Stealthed.IsStealthed(p.gameObject)) under.Add(p.transform.position);
            if (under.Count == 0) under.Add(centre + RandomWay() * (float)random.NextDouble() * (SiegeArenas.CommonRadius - 3f));
            foreach (Vector3 at in BlastPoints(under, strays, random))
            {
                HazardSpec rock = HazardSpec.Circle(at, BlastRadius, RockWindup);
                if (StruckAlready(rock) || !EverybodyGetsOut(new List<HazardSpec> { rock })) continue;
                Note(rock);
                Extra(new SiegeAttack
                {
                    Spec = rock,
                    Damage = RockDamage,
                    Interruptible = false,
                    Struck = () => Game.Fx(SiegeFxKind.Beam, Dust, at + Vector3.up * 9f, 1.6f, 0.25f, at),
                });
            }
        }

        // --- Fairness ------------------------------------------------------------------------------------------------------------

        void Note(HazardSpec spec) => laid.Add(new Mark { Spec = spec, Strikes = StrikesAt(spec) });

        float StrikesAt(HazardSpec spec) => Time.time + spec.Windup * Game.BossTime;

        // Not at the same moment as something that is on the ground already, and with a way out for everybody.
        bool Allowed(List<HazardSpec> next)
        {
            laid.RemoveAll(m => m.Strikes < Time.time);
            foreach (Mark m in laid)
                foreach (HazardSpec spec in next)
                    if (Mathf.Abs(m.Strikes - StrikesAt(spec)) < Apart) return false;
            return EverybodyGetsOut(next);
        }

        // Whether some of this rock's ground is struck by something else at the same moment.
        bool StruckAlready(HazardSpec rock)
        {
            laid.RemoveAll(m => m.Strikes < Time.time);
            foreach (Mark m in laid)
            {
                if (Mathf.Abs(m.Strikes - StrikesAt(rock)) >= Apart) continue;
                if (m.Spec.Contains(rock.Origin)) return true;
                for (int i = 0; i < 12; i++)
                    if (m.Spec.Contains(rock.Origin + Quaternion.Euler(0f, i * 30f, 0f) * Vector3.forward * (rock.Length + 0.3f))) return true;
            }
            return false;
        }

        // Whoever its slam has thrown can't steer until they land, 3 m from where they stood. It marks nothing until then, because
        // the way out from here may not be one from there.
        bool SomebodyFlies()
        {
            foreach (NetPlayer p in Here()) if (Knockback.TryGetVelocity(p.gameObject, out _)) return true;
            return false;
        }

        bool EverybodyGetsOut(List<HazardSpec> next)
        {
            if (SomebodyFlies()) return false;
            foreach (NetPlayer p in Here()) if (!WayOut(p.transform.position, next)) return false;
            return true;
        }

        // Whether somebody who walks straight for a place, once they have noticed, is outside every mark as it strikes.
        bool WayOut(Vector3 from, List<HazardSpec> next)
        {
            var marks = new List<Mark>();
            float latest = 0f;
            // What strikes before they can react hits them or doesn't, wherever they go next.
            foreach (Mark m in laid) if (m.Strikes > Time.time + Notice) marks.Add(m);
            foreach (HazardSpec spec in next) marks.Add(new Mark { Spec = spec, Strikes = StrikesAt(spec) });
            foreach (Mark m in marks) latest = Mathf.Max(latest, m.Strikes);
            float furthest = Walked(latest);
            for (float far = 0f; far <= furthest; far += 0.6f)
                for (int turn = 0; turn < (far > 0f ? 360 : 1); turn += 15)
                {
                    Vector3 to = from + Quaternion.Euler(0f, turn, 0f) * Vector3.forward * far;
                    if (far > 0f && !SiegeMap.Inside(to, 0.5f)) continue;
                    bool safe = true;
                    foreach (Mark m in marks)
                        if (m.Spec.Contains(Vector3.MoveTowards(from, to, Walked(m.Strikes)))) { safe = false; break; }
                    if (safe) return true;
                }
            return false;
        }

        static float Walked(float by) => WalkSpeed * Mathf.Max(0f, by - Time.time - Notice);

        // --- Whom it looks at -------------------------------------------------------------------------------------------------------

        // Everybody still standing in its arena.
        List<NetPlayer> Here()
        {
            var here = new List<NetPlayer>();
            foreach (NetPlayer p in NetPlayer.All)
                if (p != null && !p.Health.IsDead && Flat(p.transform.position, centre) < SiegeArenas.CommonRadius * 2f) here.Add(p);
            return here;
        }

        // Aimed attacks go round the players it can see, so nobody can stay out of it. Null when there is nobody to be seen.
        NetPlayer InTurn()
        {
            List<NetPlayer> seen = Here();
            seen.RemoveAll(p => Stealthed.IsStealthed(p.gameObject));
            return seen.Count > 0 ? seen[turn++ % seen.Count] : null;
        }

        Vector3 RandomWay() => Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f) * Vector3.forward;
    }
}
