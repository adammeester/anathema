using Anathema.Combat;
using UnityEngine;

namespace Anathema.Net
{
    // Defender's grace: a counter or escape against a hit is decided by which really happened first, not by which
    // message reached the server first.
    //
    // Online, the defender's press (its cue) and the attacker's hit travel to the server separately. The server dates
    // both on its own clock: the hit by when the attacker's machine saw it land (its arrival, backdated by the
    // attacker's one-way trip), the press by when the defender pressed (its cue's arrival, backdated by theirs). Each
    // trip is half that player's round trip, counted up to MaxBackdate, and every comparison allows Slack for jitter.
    // Whoever was first wins, whichever message arrived first:
    //   - pressed first, hit reached the server first: the hit is taken back (below);
    //   - hit landed first, press reached the server first: the hit gets through the guard or i-frames that press
    //     raised (Health.HitBeatsProtection) instead of being caught by a defence that wasn't up yet.
    //
    // Taking a hit back: the server keeps a short log of the hits it resolved on each remote player
    // (Health.LogGraceHit). When the cue for a defensive ability arrives (Ability.GrantsDefenderGrace), every logged hit
    // that landed after the press is taken back: health and damage credit returned, its control effects (stun, root,
    // slow, knockback...) removed on the server's copy and on the owner's. A counter then catches that hit, as if its
    // guard had been up in time.
    //
    // So that defenders react to the real timeline, every machine shows other players' actions as far along as they
    // really are: shots start partway along their flight (Projectile's catch-up, and the other flying shots) and
    // wind-ups are shortened by the same lag (Ability.BeginCast). Only swings with no wind-up still show up late.
    //
    // The owner meanwhile holds any control effect that arrives just after they pressed a defensive ability for a
    // moment instead of applying it, so their escape isn't cut short by a stun the server is about to take back. If the
    // server keeps it, it is applied late, shortened by however long it was held.
    //
    // Not taken back: damage over time, marks and debuffs the hit carried (burn, bleed, poison, curses), a shield the hit
    // used up, the attacker's energy for landing it, and any hit that killed or triggered a last stand.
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
                case NetPlayer.StatusKind.TendonCut:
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
            || kind == NetPlayer.StatusKind.Panic || kind == NetPlayer.StatusKind.Slow || kind == NetPlayer.StatusKind.TendonCut;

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
            if (Has(mask, NetPlayer.StatusKind.TendonCut)) Remove<Hamstrung>(target);
            if (Has(mask, NetPlayer.StatusKind.Knockback)) Knockback.Clear(target);
            if (Has(mask, NetPlayer.StatusKind.Petrify)) Petrified.Break(target);
        }

        static void Remove<T>(GameObject target) where T : Component
        {
            foreach (T c in target.GetComponents<T>()) Object.Destroy(c);
        }
    }
}
