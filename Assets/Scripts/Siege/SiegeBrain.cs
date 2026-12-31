using Anathema.Combat;
using Anathema.Net;
using UnityEngine;

namespace Anathema.Siege
{
    // Decides what one enemy does. Runs on the server only, once a frame while the enemy is able to act.
    public abstract class SiegeBrain
    {
        protected SiegeEnemy Me { get; private set; }
        protected SiegeGame Game => SiegeGame.Current;

        public void Attach(SiegeEnemy enemy)
        {
            Me = enemy;
            Started();
        }

        protected virtual void Started() { }
        public abstract void Tick();
        // Called every frame while an attack it began is still winding up (the enemy stands still).
        public virtual void TickDuringAttack() { }
        // The attack in progress was stopped, or the enemy was staggered.
        public virtual void Interrupted() { }
        // Called every frame it is held by a stun, silence, panic or shove while no attack of its own is winding up. A stunned or
        // panicked enemy gets no Tick, so this is where whatever else it had begun has to end.
        public virtual void Held() { }

        protected Vector3 At => Me.transform.position;

        protected static float Flat(Vector3 a, Vector3 b)
        {
            a.y = b.y = 0f;
            return Vector3.Distance(a, b);
        }

        protected Vector3 Toward(Vector3 point)
        {
            Vector3 to = point - At;
            to.y = 0f;
            return to.sqrMagnitude > 0.0001f ? to.normalized : Me.transform.forward;
        }

        // Marked ground in a straight line. It ends where the floor does, as anything fired down it would.
        protected HazardSpec LineTo(Vector3 direction, float reach, float width, float windup) =>
            HazardSpec.Line(At, direction, SiegeMap.Run(At, direction, reach), width, windup);

        // The nearest living player within `range` (null if none). Someone in stealth isn't seen.
        protected NetPlayer Nearest(float range)
        {
            NetPlayer best = null;
            foreach (NetPlayer p in NetPlayer.All)
            {
                if (p == null || p.Health.IsDead || Stealthed.IsStealthed(p.gameObject)) continue;
                float d = Flat(p.transform.position, At);
                if (d > range) continue;
                range = d;
                best = p;
            }
            return best;
        }

        // How a common enemy fights goes by its theme; the brains below are the Ashen Choir's, the ones the players learn first.
        public static SiegeBrain ForGrunt(SiegeTheme theme, SiegeEnemyKind kind, bool elite)
        {
            switch (theme)
            {
                case SiegeTheme.Brood: return SiegeBroodBrains.For(kind, elite);
                case SiegeTheme.Hunt: return SiegeHuntBrains.For(kind, elite);
                case SiegeTheme.Court: return SiegeCourtBrains.For(kind, elite);
            }
            switch (kind)
            {
                case SiegeEnemyKind.Marksman: return new MarksmanBrain();
                case SiegeEnemyKind.Brute: return new BruteBrain();
                default: return new SwarmerBrain();
            }
        }
    }

    // Runs at the shrine and hacks at it. A player who comes close is chased instead, so the shrine can be defended by
    // standing in the way. It comes in crowds, so one blow is a scratch: standing among ten of them is what hurts.
    public class SwarmerBrain : SiegeBrain
    {
        // It lets go a little further away than it notices: one that waits just there would turn to and fro between the player and
        // the shrine otherwise.
        const float NoticeRange = 5f, LetGoRange = 5.6f, Reach = 1.6f;
        bool chasing;

        public override void Tick()
        {
            NetPlayer player = Nearest(chasing ? LetGoRange : NoticeRange);
            chasing = player != null;
            Vector3 target = player != null ? player.transform.position : Game.Shrine.transform.position;
            float reach = player != null ? Reach : SiegeShrine.Radius + 0.9f;
            if (!Me.WalkTo(target, reach) || !Me.Ready) return;
            float blow = 4f * SiegeTuning.SwarmerStrength(Game.StrengthWave);
            Me.Begin(new SiegeAttack
            {
                Spec = HazardSpec.Cone(At, Toward(target), 2.1f, 80f, 0.45f),
                Damage = blow,
                ShrineDamage = SiegeTuning.SwarmerShrineDamage(Game.StrengthWave),
                Recovery = 0.75f,
            });
        }
    }

    // Keeps its distance and lines up a shot: a thin line on the floor, then a bolt down it. Step off the line, or
    // catch, reflect or counter the bolt. With nobody in range it wears the shrine down instead.
    public class MarksmanBrain : SiegeBrain
    {
        const float Range = 11f, TooClose = 5f;

        public override void Tick()
        {
            NetPlayer player = Nearest(Range + 2f);
            if (player == null)
            {
                Vector3 shrine = Game.Shrine.transform.position;
                if (!Me.WalkTo(shrine, Range - 1f) || !Me.Ready) return;
                Me.Begin(new SiegeAttack
                {
                    Spec = LineTo(Toward(shrine), Flat(At, shrine), 0.35f, 1f),
                    Damage = 12f, // anyone who steps into the line of fire is hit too
                    ShrineDamage = 7f,
                    Recovery = 1.8f,
                });
                return;
            }

            Vector3 target = player.transform.position;
            float distance = Flat(target, At);
            // Not round the corner of a lane, and not into the shrine or a fallen drum: from there it would shoot at that for
            // ever, and a wave lasts as long as anyone in it.
            bool clear = SiegeMap.Open(At, target) && !Me.Blocked(Toward(target), distance);
            if (!clear) Me.WalkTo(target, 0f); // until it has a shot, however near they are
            else if (distance > Range) Me.WalkTo(target, Range);
            else if (distance < TooClose && !Me.Recovering) Me.Walk(-Toward(target));
            if (!Me.Ready || distance > Range || !clear) return;

            Vector3 aim = Toward(target);
            Me.Begin(new SiegeAttack
            {
                Spec = LineTo(aim, Range + 3f, 0.3f, 0.9f),
                Recovery = 1.6f,
                Struck = () => Game.Shoot(Me, aim, 12f, 20f, Range + 3f, 0.25f),
            });
        }
    }

    // Slow, tough, and its slam throws people around. Meant to be sidestepped, stunned or turned aside.
    public class BruteBrain : SiegeBrain
    {
        public override void Tick()
        {
            NetPlayer player = Nearest(8f);
            Vector3 target = player != null ? player.transform.position : Game.Shrine.transform.position;
            if (!Me.WalkTo(target, player != null ? 2.4f : SiegeShrine.Radius + 1.4f) || !Me.Ready) return;
            Vector3 from = At, aim = Toward(target);
            Me.Begin(new SiegeAttack
            {
                Spec = HazardSpec.Circle(from + aim * 1.8f, 2.4f, 1.1f).Tinted(HazardSpec.Heavy),
                Damage = 30f,
                ShrineDamage = 20f,
                Heavy = true,
                Recovery = 1.4f,
                Riders = (victim, hit) => hit.WithKnockback(victim.transform.position - from, 3f, 0.25f),
            });
        }
    }
}
