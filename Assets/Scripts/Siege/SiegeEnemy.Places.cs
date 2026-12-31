using Anathema.Combat;
using Anathema.Net;
using UnityEngine;

namespace Anathema.Siege
{
    // Standing round somebody. A blow reaches only so far, so there is room for about fifteen swarmers round the shrine and ten
    // round a hero. Whoever finds no room in front goes round to a free side, or stops behind the others until there is some:
    // a crowd that keeps pushing towards the middle trembles, and shoves its own front row about.
    public partial class SiegeEnemy
    {
        const float RingDepth = 4f;    // looks for a place from this far behind the ring
        const float PlaceSeconds = 0.2f; // and looks again this often: soon enough that a gap never seems overlooked
        const float GiveUpSeconds = 4f; // a place it can't get to by then (half way round takes 3) is left to others

        // For SiegeCrowd, which keeps everybody's.
        public int Slot { get; set; }
        public int Weight { get; private set; } // 0 yields to 1 (a brute) and that to 2 (a boss)
        public bool HasPlace { get; private set; }
        public bool Waiting { get; private set; }
        public Vector3 Place { get; private set; }
        public Vector3 Goal => walkingTo; // whoever it is after

        Vector3 placeSide; // from whoever it wants to stand round to its place there
        float nextPlace, placeSince, yieldedUntil, backUntil;
        bool closedUp;

        void ForgetPlace()
        {
            HasPlace = Waiting = closedUp = false;
        }

        // Which way to walk to stand `stop` away from the goal, which is in plain sight. Zero: nowhere for now.
        Vector3 ToPlace(Vector3 goal, Vector3 to, float distance, float stop)
        {
            Vector3 straight = to / distance;
            if (IsBoss || stop < 1f || distance > stop + RingDepth)
            {
                ForgetPlace();
                return straight;
            }

            goal.y = 0f;
            if (HasPlace) Place = goal + placeSide * stop; // it moves along with whoever it is beside
            if (Time.time >= nextPlace)
            {
                nextPlace = Time.time + PlaceSeconds;
                Choose(goal, -straight, stop);
            }
            if (!HasPlace)
            {
                // As good as there, only nudged by a neighbour: back in, without asking whether there is room.
                Waiting = distance > stop + 0.3f || Time.time < yieldedUntil;
                if (!Waiting) return straight;
                closedUp = SiegeCrowd.Queueing(this, goal, closedUp ? 0.5f : 0.2f);
                return closedUp ? Vector3.zero : straight;
            }

            // Straight there if the way is behind the front row's backs, otherwise round along them.
            float turn = Vector3.SignedAngle(-straight, placeSide, Vector3.up), behind = stop + Radius * 2f + 0.15f;
            if (Mathf.Abs(turn) < 15f || distance * Mathf.Cos(turn * Mathf.Deg2Rad) >= behind)
            {
                Vector3 there = Place - transform.position;
                there.y = 0f;
                probe = Mathf.Min(probe, there.magnitude); // a place beside a wall has the wall right behind it
                return there.sqrMagnitude > 0.0025f ? there.normalized : straight;
            }
            float aside = Mathf.Asin(Mathf.Min(1f, behind / distance)) * Mathf.Rad2Deg;
            return Quaternion.Euler(0f, -Mathf.Sign(turn) * aside, 0f) * straight;
        }

        void Choose(Vector3 goal, Vector3 side, float stop)
        {
            if (HasPlace && Time.time - placeSince > GiveUpSeconds)
            {
                ForgetPlace();
                nextPlace = Time.time + 1f;
                return;
            }
            if (HasPlace && SiegeCrowd.StillFree(this, Place)) return;
            HasPlace = SiegeCrowd.FindPlace(this, goal, stop, usable ??= Usable, out float turn);
            if (!HasPlace) return;
            Waiting = closedUp = false;
            placeSince = Time.time;
            placeSide = Quaternion.Euler(0f, turn, 0f) * side;
            Place = goal + placeSide * stop;
        }

        System.Func<Vector3, bool> usable;

        // Floor, and no scenery on it.
        bool Usable(Vector3 spot)
        {
            if (!SiegeMap.Inside(spot, Radius)) return false;
            int found = Physics.OverlapSphereNonAlloc(spot + Vector3.up, Mathf.Min(Radius, 0.7f) * 0.9f, touching, ~(1 << Layer), QueryTriggerInteraction.Ignore);
            for (int i = 0; i < found; i++)
                if (touching[i].GetComponentInParent<Health>() == null && !touching[i].TryGetComponent(out SiegeShrine _)) return false;
            return true;
        }

        static readonly Collider[] touching = new Collider[16];

        // Whoever stands about makes room when stood on: enemies shoved into a heap come apart, and swarmers let a brute through.
        // Not in the middle of a blow: its mark lies where it stood.
        void MakeRoom()
        {
            if (moved || Attacking || IsBoss || Staggered) return;
            if (!Untouched && (Disabled || Rooted.IsRooted(gameObject))) return;
            Vector3 push = SiegeCrowd.Apart(this, true, out SiegeCrowd.Pressed from);
            if (push.sqrMagnitude < 0.0025f) return;
            if (from != SiegeCrowd.Pressed.No) yieldedUntil = Time.time + 1f; // the place is the other's now: it looks for another
            // Between two neighbours there is no way out to the side, only back, and once it goes back it does until it is clear of
            // them: they would send it to and fro.
            if (from == SiegeCrowd.Pressed.ByEarlier) backUntil = Time.time + 0.5f;
            if (Time.time < backUntil) push += (transform.position - walkingTo).normalized * 0.5f;
            float step = SiegeTuning.SpeedOf(Kind, Theme) * Time.deltaTime;
            Vector3 move = Vector3.ClampMagnitude(push * 1.2f, 1f);
            if (!Blocked(move.normalized, step + 0.05f)) transform.position += move * step;
        }
    }
}
