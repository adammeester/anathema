using Anathema.Combat;
using UnityEngine;

namespace Anathema.Net
{
    // Defender's grace: a counter or escape pressed just before a hit reached the server still counts.
    //
    // Online, the defender's press (its cue) and the attacker's hit travel to the server separately, and the server
    // handles whichever arrives first. A defender with any ping loses that race even when they pressed first: the hit
    // lands on the server's copy (no guard, no i-frames yet), the stun goes back to them, and their dash is refused.
    //
    // So the server keeps a short log of the hits it resolved on each remote player (Health.LogGraceHit). When the
    // cue for a defensive ability arrives (Ability.GrantsDefenderGrace), every logged hit that came in within the
    // defender's one-way lag (half their round trip, plus a little slack, capped) is taken back: health and damage
    // credit returned, its control effects (stun, root, slow, knockback...) removed on the server's copy and on the
    // owner's. A counter then catches that hit, as if its guard had been up in time.
    //
    // The owner meanwhile holds any control effect that arrives just after they pressed a defensive ability for a
    // moment instead of applying it, so their escape isn't cut short by a stun the server is about to take back. If the
    // server keeps it, it is applied late, shortened by however long it was held.
    //
    // Not taken back: damage over time, marks and debuffs the hit carried (burn, bleed, poison, curses), a shield the hit
    // used up, the attacker's energy for landing it, and any hit that killed or triggered a last stand.
    //
    // Shots (projectiles) are judged by exact times instead. A shot's path is known from the moment it is fired, so
    // every machine starts other players' shots as far along as they really are (Projectile's catch-up) and the
    // defender sees each one where it is. The server then compares two times on its own clock: when the shot really
    // landed (when the attacker's machine saw it land, backdated by the attacker's one-way trip) and when the defender
    // really pressed (their cue's arrival, backdated by their one-way trip). Whoever was first wins, whichever message
    // arrived first:
    //   - pressed first, shot arrived at the server first: the shot is taken back, as above;
    //   - shot landed first, press arrived at the server first: the shot gets through the guard or i-frames that press
    //     raised (Health.ShotBeatsProtection) instead of being caught by a defence that wasn't up yet.
    // Instant hits (melee, area) keep the arrival-order rule plus the defender's lag: the defender only sees those
    // swings late, so they keep the benefit of the doubt.
    public static class DefenderGrace
    {
        // Tolerance on every comparison, for jitter.
        public const float Slack = 0.03f;

        // The furthest back a one-way trip is counted (players on a worse connection get no more than this).
        public const float MaxBackdate = 0.12f;

        // How long the server keeps hits in the log (comfortably past MaxBackdate + Slack).
        public const float LogSeconds = 0.4f;

        // A guard or i-frames raised longer ago than this is simply up: only a press this recent can lose to a shot that
        // landed before it.
        public const float RaceSeconds = 0.4f;

        // The owner holds control effects arriving this soon after a defensive press, for at most HoldSeconds.
        public const float HoldAfterPress = 0.4f;
        public const float HoldSeconds = 0.2f;

        // How far to backdate an event that took `oneWaySeconds` to reach the server.
        public static float Backdate(float oneWaySeconds) => Mathf.Clamp(oneWaySeconds, 0f, MaxBackdate);

        public static bool IsControl(NetPlayer.StatusKind kind)
        {
            switch (kind)
            {
                case NetPlayer.StatusKind.Stun:
                case NetPlayer.StatusKind.Root:
                case NetPlayer.StatusKind.Silence:
                case NetPlayer.StatusKind.Panic:
                case NetPlayer.StatusKind.Slow:
                case NetPlayer.StatusKind.Maim:
                case NetPlayer.StatusKind.Knockback:
                case NetPlayer.StatusKind.Petrify:
                    return true;
                default:
                    return false;
            }
        }

        // True for kinds whose `a` is a duration in seconds, so a held effect can be shortened by the time it waited.
        public static bool IsTimed(NetPlayer.StatusKind kind) =>
            kind == NetPlayer.StatusKind.Stun || kind == NetPlayer.StatusKind.Root || kind == NetPlayer.StatusKind.Silence
            || kind == NetPlayer.StatusKind.Panic || kind == NetPlayer.StatusKind.Slow || kind == NetPlayer.StatusKind.Maim;

        public static int Bit(NetPlayer.StatusKind kind) => 1 << (int)kind;

        public static bool Has(int mask, NetPlayer.StatusKind kind) => (mask & Bit(kind)) != 0;

        // The control effects a hit carries, as a mask of StatusKind bits.
        public static int ControlMask(Hit hit) => ControlBit(hit.Rider0) | ControlBit(hit.Rider1) | ControlBit(hit.Rider2);

        static int ControlBit(HitRider rider)
        {
            if (rider.IsNone) return 0;
            var kind = (NetPlayer.StatusKind)rider.Kind;
            return IsControl(kind) ? Bit(kind) : 0;
        }

        // Removes the control effects in `mask` from this machine's copy (the server's, or the owner's).
        public static void StripControl(GameObject target, int mask)
        {
            if (target == null || mask == 0) return;
            if (Has(mask, NetPlayer.StatusKind.Stun)) Remove<Stunned>(target);
            if (Has(mask, NetPlayer.StatusKind.Root)) Remove<Rooted>(target);
            if (Has(mask, NetPlayer.StatusKind.Silence)) Remove<Silenced>(target);
            if (Has(mask, NetPlayer.StatusKind.Panic)) Remove<Panicked>(target);
            if (Has(mask, NetPlayer.StatusKind.Slow)) Remove<Slowed>(target);
            if (Has(mask, NetPlayer.StatusKind.Maim)) Remove<Maimed>(target);
            if (Has(mask, NetPlayer.StatusKind.Knockback)) Knockback.Clear(target);
            if (Has(mask, NetPlayer.StatusKind.Petrify)) Petrified.Break(target);
        }

        static void Remove<T>(GameObject target) where T : Component
        {
            foreach (T c in target.GetComponents<T>()) Object.Destroy(c);
        }
    }
}
