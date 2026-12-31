using System;
using Anathema.Combat;
using Anathema.Net;
using UnityEngine;

namespace Anathema.Siege
{
    // The first duel's opponent.
    public static class SiegeDuelist
    {
        public const float Speed = 4.6f;

        // What a hero of that wave deals to a single target every second, measured with a bot: 40 on wave 7, 70 on wave 13. An
        // opponent's health is so many seconds of that, so a duel takes as long whenever it is held. Alone with one enemy most
        // champions deal half as much again; the weakest healer deals two thirds and still wins before the time is up.
        public static float HeroDamage(int wave) => Mathf.Max(15f, 40f + 5f * (wave - 7));

        const float Seconds = 40f;
        public static float HealthOn(int wave) => Seconds * HeroDamage(wave);

        // A tall fighter in teal and ivory with a crest, half a cape and a blade in each hand, one of them as long as it is tall:
        // slender where the bosses are massive, and a head above anything that comes through the gates.
        public static float Build(Transform root, out float radius, out string displayName)
        {
            var coat = new Color(0.1f, 0.3f, 0.34f);
            var plate = new Color(0.8f, 0.78f, 0.7f);
            var brass = new Color(0.78f, 0.58f, 0.24f);
            var steel = new Color(0.72f, 0.8f, 0.86f);
            var cape = new Color(0.42f, 0.1f, 0.3f);
            foreach (float side in new[] { -1f, 1f })
            {
                SiegeBody.Part(root, PrimitiveType.Capsule, coat * 0.7f, new Vector3(0.2f * side, 0.5f, 0.02f * side), new Vector3(0.26f, 0.5f, 0.3f));
                SiegeBody.Part(root, PrimitiveType.Cube, plate, new Vector3(0.2f * side, 0.32f, 0.12f), new Vector3(0.22f, 0.5f, 0.16f));
                SiegeBody.Part(root, PrimitiveType.Cube, coat, new Vector3(0.24f * side, 0.86f, 0f), new Vector3(0.36f, 0.5f, 0.52f), new Vector3(0f, 0f, 9f * side));
                SiegeBody.Part(root, PrimitiveType.Sphere, plate, new Vector3(0.44f * side, 1.74f, 0f), new Vector3(0.44f, 0.34f, 0.5f));
                SiegeBody.Part(root, PrimitiveType.Capsule, coat, new Vector3(0.52f * side, 1.42f, 0.16f), new Vector3(0.2f, 0.34f, 0.2f), new Vector3(-38f, 0f, 8f * side));
                SiegeBody.Part(root, PrimitiveType.Sphere, brass, new Vector3(0.56f * side, 1.2f, 0.42f), Vector3.one * 0.2f);
            }
            SiegeBody.Part(root, PrimitiveType.Cube, plate, new Vector3(0f, 1.5f, 0f), new Vector3(0.66f, 0.6f, 0.42f), new Vector3(6f, 0f, 0f));
            SiegeBody.Part(root, PrimitiveType.Cube, brass, new Vector3(0f, 1.14f, 0f), new Vector3(0.56f, 0.12f, 0.44f));
            SiegeBody.Part(root, PrimitiveType.Sphere, plate, new Vector3(0f, 2.05f, 0.03f), new Vector3(0.36f, 0.42f, 0.4f));
            SiegeBody.Part(root, PrimitiveType.Cube, coat * 0.4f, new Vector3(0f, 2.06f, 0.2f), new Vector3(0.26f, 0.06f, 0.1f));
            SiegeBody.Part(root, PrimitiveType.Cube, cape, new Vector3(0f, 2.36f, -0.06f), new Vector3(0.08f, 0.36f, 0.62f), new Vector3(-12f, 0f, 0f));
            SiegeBody.Part(root, PrimitiveType.Cube, cape, new Vector3(-0.24f, 1.18f, -0.32f), new Vector3(0.62f, 1.3f, 0.06f), new Vector3(12f, 0f, 4f));
            // The long blade out to its right, the short one across its front on the left.
            SiegeBody.Part(root, PrimitiveType.Cube, steel, new Vector3(0.62f, 1.38f, 1.5f), new Vector3(0.06f, 0.2f, 2f), new Vector3(-8f, 6f, 0f));
            SiegeBody.Part(root, PrimitiveType.Cube, brass, new Vector3(0.57f, 1.22f, 0.52f), new Vector3(0.36f, 0.1f, 0.1f));
            SiegeBody.Part(root, PrimitiveType.Cube, steel, new Vector3(-0.42f, 1.26f, 0.86f), new Vector3(0.05f, 0.14f, 0.84f), new Vector3(-6f, 24f, 0f));
            radius = 0.6f;
            displayName = "The Champion";
            return 2.6f;
        }
    }

    // What both duels' opponents have in common: they fight one player, the one in their own arena, as another player would.
    // They circle at the edge of their reach, aim ahead of somebody who runs in a straight line and make somebody who stands
    // still pay for it, but never strike without marking the ground, and always stand open after a heavy blow. The blows
    // themselves are SiegeBossBrain's.
    public abstract class DuelBrain : SiegeBossBrain
    {
        const float Sight = 40f;     // all of its own arena and nothing beyond: the next one's floor begins 64 m away
        const float StandsStill = 1.5f, StillWithin = 1.2f; // seconds within so many metres
        const float Leaping = 0.45f; // the end of a leap's warning, spent in the air
        static readonly Color Dust = new Color(0.8f, 0.8f, 0.85f);

        protected readonly System.Random Dice = new System.Random();
        protected Vector3 Target { get; private set; } // where the player is, or was last seen
        bool found;
        Vector3 pace, stoodAt;
        float watchedAt, stoodSince;

        protected bool Lingering => found && Time.time - stoodSince >= StandsStill;
        protected bool Held => Rooted.IsRooted(Me.gameObject);

        protected override void Started()
        {
            base.Started();
            Me.gameObject.AddComponent<SiegeGiant.Unmoved>();
        }

        protected sealed override void Think()
        {
            if (!Game.EventFighting || Gliding()) return;
            NetPlayer player = Nearest(Sight);
            if (player == null)
            {
                if (found) Me.WalkTo(Target, 1f); // out of sight: it looks where it last saw them
                return;
            }
            Watch(player);
            if (Time.time < whirlUntil) Me.transform.Rotate(0f, 1100f * Time.deltaTime, 0f);
            Fight(Flat(Target, At));
        }

        // Called while it is free to do something and while it only walks about (MayAct tells which).
        protected abstract void Fight(float distance);

        public override void TickDuringAttack()
        {
            base.TickDuringAttack();
            NetPlayer player = Nearest(Sight);
            if (player != null) Watch(player);
            if (leap == null) return;
            if (Held) Me.CallOff(); // rooted, it can't jump
            else if (!leapBlinks) Fly();
        }

        public override void Interrupted()
        {
            base.Interrupted();
            glideLeft = whirlUntil = 0f;
            Land();
        }

        void Watch(NetPlayer player)
        {
            Vector3 now = player.transform.position;
            now.y = 0f;
            float since = Time.time - watchedAt;
            if (!found || Flat(now, stoodAt) > StillWithin)
            {
                stoodAt = now;
                stoodSince = Time.time;
            }
            if (since > 0f)
            {
                Vector3 went = found ? Vector3.ClampMagnitude((now - Target) / since, 7f) : Vector3.zero;
                pace = Vector3.Lerp(pace, went, 1f - Mathf.Exp(-8f * since));
            }
            Target = now;
            watchedAt = Time.time;
            found = true;
        }

        // Where the player will be if they keep going as they are.
        protected Vector3 Ahead(float seconds) => SiegeMap.Keep(Target + pace * seconds, 0.4f);

        // --- Footwork ----------------------------------------------------------------------------------------------------------

        float side = 1f, turnAt;

        // Keeps about `want` metres away and goes round the player there, changing sides now and then, always facing them.
        // From further off it comes in on a curve.
        protected void Circle(float distance, float want, float speed = 1f)
        {
            if (Me.Recovering) return; // open: it doesn't even turn round
            Vector3 to = Toward(Target);
            float off = distance - want;
            if (Time.time >= turnAt) Turn();
            Vector3 way = off < -1.5f ? HeraldBrain.Retreat(At, Target) : Around(to, off);
            if (!SiegeMap.Inside(At + way * 1.2f, Me.Radius))
            {
                Turn();
                way = Around(to, off);
                if (!SiegeMap.Inside(At + way * 1.2f, Me.Radius)) way = to;
            }
            Me.Walk(way, speed);
            Me.Face(Target);
        }

        Vector3 Around(Vector3 to, float off) =>
            (to * Mathf.Clamp(off, -1f, 1f) + Vector3.Cross(Vector3.up, to) * (side * (off > 2.5f ? 0.4f : 1f))).normalized;

        void Turn()
        {
            side = -side;
            turnAt = Time.time + 1.1f + 1.4f * (float)Dice.NextDouble();
        }

        // --- Moving fast -------------------------------------------------------------------------------------------------------

        Vector3 glideWay;
        float glideLeft, glideSpeed, whirlUntil;
        Action glideThen;

        // A quick step along the floor that hurts nobody: into reach between two cuts, or away after a blow.
        protected void Glide(Vector3 way, float distance, float speed, Action then = null)
        {
            glideWay = way;
            glideLeft = Held ? 0f : SiegeMap.Run(At, way, distance, Me.Radius);
            glideSpeed = speed;
            glideThen = then;
            if (glideLeft <= 0f) FinishGlide();
        }

        bool Gliding()
        {
            if (glideLeft <= 0f) return false;
            float step = Mathf.Min(glideLeft, glideSpeed * Time.deltaTime);
            if (Me.Disabled) glideThen = null;
            if (Me.Disabled || Me.Blocked(glideWay, step + 0.05f)) glideLeft = 0f;
            else
            {
                Me.transform.position += glideWay * step;
                glideLeft -= step;
            }
            if (glideLeft <= 0.001f) FinishGlide();
            return true;
        }

        void FinishGlide()
        {
            glideLeft = 0f;
            Action then = glideThen;
            glideThen = null;
            then?.Invoke();
        }

        SiegeAttack leap;
        Vector3 leapFrom, leapTo;
        float leapLands;
        bool leapBlinks;

        // A heavy blow on a marked circle that it arrives with: through the air at the end of the warning, or, `blink`, all at
        // once. `behind`: it ends up that far past the middle of the circle.
        protected SiegeAttack Leap(Vector3 at, float radius, float damage, float windup, float open, bool blink, float behind, Func<Health, Hit, Hit> riders = null, Action then = null)
        {
            at = SiegeMap.Keep(at, Me.Radius);
            Vector3 land = SiegeMap.Keep(at + Toward(at) * behind, Me.Radius);
            var blow = new SiegeAttack
            {
                Spec = CircleAt(at, radius, windup).Tinted(HazardSpec.Heavy),
                Damage = damage,
                Heavy = true,
                Interruptible = false,
                Recovery = open,
                Riders = riders,
                Struck = () =>
                {
                    if (blink) Game.Fx(SiegeFxKind.Beam, HazardSpec.Channel, At + Vector3.up, 0.5f, 0.35f, land + Vector3.up);
                    Me.transform.position = land;
                    Me.Face(at);
                    Land();
                },
            };
            Act(blow);
            if (then != null) FollowWith(blow, then);
            leap = blow;
            leapBlinks = blink;
            leapFrom = At;
            leapTo = land;
            leapLands = Time.time + blow.Spec.Windup;
            return blow;
        }

        // How high it is only shows on the machine that runs it; the others see it cross the floor at the same speed.
        void Fly()
        {
            float t = 1f - (leapLands - Time.time) / Leaping;
            if (t <= 0f) return;
            t = Mathf.Clamp01(t);
            if (Me.Body.localPosition.y <= 0f) Game.Fx(SiegeFxKind.Ring, Dust, leapFrom, 1.6f, 0.3f);
            Me.transform.position = Vector3.Lerp(leapFrom, leapTo, t);
            Me.Body.localPosition = Vector3.up * Mathf.Max(0.01f, 2.6f * 4f * t * (1f - t));
        }

        void Land()
        {
            leap = null;
            Me.Body.localPosition = Vector3.zero;
        }

        // --- Blows both use ----------------------------------------------------------------------------------------------------

        // One cut of a chain, aimed as it begins. With `then`, the next one follows at once.
        protected void Cut(float reach, float degrees, float damage, float windup, float open, float pause, Action then = null)
        {
            var cut = new SiegeAttack
            {
                Spec = HazardSpec.Cone(At, Toward(Target), reach, degrees, windup),
                Damage = damage,
                Recovery = then != null ? 0.08f : open,
            };
            Act(cut, pause);
            if (then != null) FollowWith(cut, then);
        }

        // Steps after a player who has backed out of reach, no further than a stride, and goes on from there. Someone who is
        // well away by now is let go.
        protected void Press(float reach, float stride, Action then)
        {
            float distance = Flat(Target, At);
            if (distance > reach + stride + 1f) return;
            if (distance <= reach - 0.6f) then();
            else Glide(Toward(Target), Mathf.Min(stride, distance - reach + 0.6f), 14f, then);
        }

        // A turn with the blade out, all the way round.
        protected SiegeAttack Spin(float radius, float damage, float windup, float open, float knock)
        {
            var spin = new SiegeAttack
            {
                Spec = CircleAt(At, radius, windup).Tinted(HazardSpec.Heavy),
                Damage = damage,
                Heavy = true,
                Interruptible = false,
                Recovery = open,
                Riders = KnockFrom(At, knock),
                Struck = Whirl,
            };
            Act(spin);
            return spin;
        }

        protected void Whirl() => whirlUntil = Time.time + 0.33f;
    }

    // A master of arms who fights like a good player. Two cuts, and every other time a thrust after them, from the edge of its
    // reach; a dash through anyone who keeps away; a turn with the long blade for whoever stays close; thrown blades for
    // whoever keeps running. Below half health it strings them together. The dash and the turn are heavy: both can be turned
    // aside, and it stands open after either.
    public class DuelistBrain : DuelBrain
    {
        public enum Move { Approach, Cuts, Dash, Spin, Throw, Flurry }

        const float Reach = 3.4f, LongReach = 4.8f;
        const float DashFrom = 4.5f, FlurryWithin = 9f, Away = 6f, Patience = 2.5f; // seconds further than Away before it throws
        const float Stride = 2.2f; // how far it springs forward to begin a chain
        const float DashCooldown = 6f, SpinCooldown = 7f, ThrowCooldown = 4f, FlurryCooldown = 12f, StrideCooldown = 3f;

        int chains;
        float dashAt, spinAt, throwAt, flurryAt, strideAt, nearAt;

        bool Angry => Me.Health.Normalized <= 0.5f;

        protected override void Started()
        {
            base.Started();
            nearAt = Time.time + SiegeEventTuning.ReadySeconds;
            dashAt = nearAt + 2f;
        }

        // `away`: the player has kept their distance for a while. `still`: they haven't moved for a while.
        public static Move Choose(float distance, bool flurry, bool dash, bool spin, bool away, bool still, int chains)
        {
            if (flurry && distance <= FlurryWithin) return Move.Flurry;
            if (away) return Move.Throw;
            if (dash && distance >= DashFrom) return Move.Dash;
            if (distance > Reach) return Move.Approach;
            return spin && (still || chains >= 2) ? Move.Spin : Move.Cuts;
        }

        protected override void Fight(float distance)
        {
            if (distance <= Away) nearAt = Time.time;
            bool away = Time.time >= throwAt && (Time.time - nearAt >= Patience || Lingering && distance > Away);
            Move move = Choose(distance, Angry && Time.time >= flurryAt && !Held, Time.time >= dashAt && !Held, Time.time >= spinAt, away, Lingering, chains);
            if (MayAct && move == Move.Approach && distance <= Reach + Stride && Time.time >= strideAt && !Held)
            {
                strideAt = Time.time + StrideCooldown;
                Press(Reach, Stride, FirstCut);
                return;
            }
            if (!MayAct || move == Move.Approach)
            {
                // Waiting for its next chance it stays just out of reach; seeing one it comes in quicker.
                Circle(distance, MayAct ? Reach - 0.6f : Reach + 0.8f, MayAct ? 1.1f : 0.85f);
                return;
            }
            switch (move)
            {
                case Move.Flurry:
                    if (TryCharge(Target, 12f, 1.8f, 20f, 35f, 1f, 0.12f, FlurryCut))
                    {
                        flurryAt = Time.time + FlurryCooldown;
                        dashAt = Time.time + DashCooldown;
                        Game.Fx(SiegeFxKind.Burst, HazardSpec.Heavy, At, 2.5f, 0.5f);
                    }
                    else flurryAt = Time.time + 1.5f;
                    break;
                case Move.Dash:
                    dashAt = Time.time + (TryCharge(Target, 12f, 1.8f, 20f, 35f, 1f, 1.1f) ? DashCooldown : 1.5f);
                    break;
                case Move.Throw:
                    throwAt = Time.time + ThrowCooldown;
                    nearAt = Time.time;
                    Volley(Ahead(0.4f), 3, 16f, 0.8f, 0.6f, 0.2f, Angry);
                    break;
                case Move.Spin:
                    spinAt = Time.time + SpinCooldown;
                    chains = 0;
                    Spin(3.8f, 38f, 1.1f, 1.6f, 3f);
                    break;
                default:
                    FirstCut();
                    break;
            }
        }

        void FirstCut()
        {
            chains++;
            Cut(Reach, 110f, 17f, 0.7f, 0f, 0f, () => Press(LongReach, 1.4f, SecondCut));
        }

        // Longer than the first, so one step back isn't enough, but narrower.
        void SecondCut()
        {
            if (chains % 2 == 1) Cut(LongReach, 75f, 18f, 0.65f, 0.8f, 0.25f);
            else Cut(LongReach, 75f, 18f, 0.65f, 0f, 0f, Thrust);
        }

        void Thrust() => Act(new SiegeAttack { Spec = LineTo(Toward(Target), 6.5f, 1.3f, 0.7f), Damage = 19f, Recovery = 1.1f }, 0.25f);

        // Out of the dash into a wide cut and then the turn. Whoever has seen it through finds it open for longer than ever.
        void FlurryCut() => Press(Reach + 1f, 3f, () => Cut(Reach + 1f, 150f, 17f, 0.7f, 0f, 0f, () => Spin(4.2f, 38f, 1f, 2.4f, 3f)));
    }
}
