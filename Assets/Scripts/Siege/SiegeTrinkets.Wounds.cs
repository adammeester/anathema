using System.Collections.Generic;
using Anathema.Combat;
using UnityEngine;
using M = Anathema.Siege.SiegeEffectTuning;
using T = Anathema.Siege.SiegeTrinketTuning;

namespace Anathema.Siege
{
    // Items that burn, bleed, shake the ground or strike back. All of it is the server's: the other machines see the effects and
    // the enemies' health.
    //
    // Fire and bleeding are dealt here a second at a time rather than by the champions' own Burning and Bleeding. So an item never
    // shortens or refreshes what a champion's kit has put on an enemy, and its own damage can't set anything on fire again.
    public partial class SiegeTrinkets
    {
        static readonly Color Blood = new Color(0.8f, 0.12f, 0.12f), Stone = new Color(0.8f, 0.65f, 0.45f), Thorn = new Color(0.6f, 0.75f, 0.35f);

        readonly Dictionary<SiegeEnemy, float> burning = new Dictionary<SiegeEnemy, float>(), bleeding = new Dictionary<SiegeEnemy, float>(); // until when
        readonly HashSet<SiegeEnemy> caught = new HashSet<SiegeEnemy>(); // whose fire came from another enemy: it goes no further

        // Server, in the middle of a hit by this hero being resolved: what answers it waits (OnDamageResolved).
        void WoundsOnDealt(Health victim, float dealt)
        {
            if (!victim.TryGetComponent(out SiegeEnemy enemy) || !Best(M.Burns, out BurnEffect burn)) return;
            if (victim.IsDead)
            {
                if (burn.Spread <= 0f || !Lasting(burning, enemy) || caught.Contains(enemy)) return;
                burning.Remove(enemy);
                Vector3 at = enemy.transform.position;
                pending.Add(() =>
                {
                    Fx(SiegeFxKind.Burst, Fire, at, burn.Spread, 0.35f);
                    foreach (SiegeEnemy e in Near(at, burn.Spread)) if (SiegeReach.Within(gameObject, e) && Wound(burning, e, burn.Damage, M.BurnSeconds, Fire)) caught.Add(e);
                });
                return;
            }
            if (ownDoing || victim.ResolvingBasic || dealt <= 0f) return;
            pending.Add(() => { if (Wound(burning, enemy, burn.Damage, M.BurnSeconds, Fire)) caught.Remove(enemy); });
        }

        // Server: this hero's LMB hit on `victim`, which is being resolved, is a critical one (SiegeHero.CriticalScale).
        public void OnCritical(Health victim)
        {
            if (!Authority || !victim.TryGetComponent(out SiegeEnemy enemy) || !Best(M.Bleeds, out BleedEffect bleed)) return;
            Vector3 at = enemy.transform.position;
            pending.Add(() =>
            {
                Wound(bleeding, enemy, bleed.Damage, M.BleedSeconds, Blood);
                int left = bleed.Others;
                if (left <= 0) return;
                foreach (SiegeEnemy e in Near(at, M.BleedReach))
                    if (e != enemy && !Lasting(bleeding, e) && left-- > 0) Wound(bleeding, e, bleed.Damage, M.BleedSeconds, Blood);
            });
        }

        static bool Lasting(Dictionary<SiegeEnemy, float> wounds, SiegeEnemy enemy) => wounds.TryGetValue(enemy, out float until) && Time.time < until;

        // An equal part of the damage at the end of every second. An enemy has each wound once: a new one waits for the old one to
        // end, so faster hits don't make more of them. False when nothing new came of it.
        bool Wound(Dictionary<SiegeEnemy, float> wounds, SiegeEnemy enemy, float damage, float seconds, Color color)
        {
            if (enemy == null || enemy.Health.IsDead || Lasting(wounds, enemy)) return false;
            var gone = new List<SiegeEnemy>();
            foreach (KeyValuePair<SiegeEnemy, float> old in wounds) if (old.Key == null || Time.time >= old.Value) gone.Add(old.Key);
            foreach (SiegeEnemy e in gone) wounds.Remove(e);
            caught.RemoveWhere(e => e == null);
            wounds[enemy] = Time.time + seconds;
            int parts = Mathf.RoundToInt(seconds);
            for (int i = 1; i <= parts; i++)
                After(i, () =>
                {
                    if (enemy == null || enemy.Health.IsDead) return;
                    Fx(SiegeFxKind.Burst, color, enemy.transform.position, enemy.Radius + 0.3f, 0.2f);
                    Strike(enemy, damage / parts);
                });
            return true;
        }

        // The blow of an LMB hit that shakes the ground.
        void Slam(Health victim)
        {
            if (ownDoing || !victim.ResolvingBasic || Time.time < slamReadyAt || !Best(M.Slams, out SlamEffect slam) || !victim.TryGetComponent(out SiegeEnemy enemy)) return;
            slamReadyAt = Time.time + slam.Gap;
            Vector3 at = enemy.transform.position;
            pending.Add(() =>
            {
                Fx(SiegeFxKind.Burst, Stone, at, slam.Radius, 0.35f);
                foreach (SiegeEnemy e in Near(at, slam.Radius)) Strike(e, health.Max * slam.Share);
            });
        }

        // This hero was hit by an enemy.
        void Prick(float dealt, GameObject source)
        {
            if (dealt <= 0f || Time.time < thornReadyAt || source == null || !source.TryGetComponent(out SiegeEnemy _) || !Best(M.Thorns, out ThornEffect thorn)) return;
            thornReadyAt = Time.time + T.IdolGap;
            pending.Add(() =>
            {
                if (health.IsDead) return;
                Fx(SiegeFxKind.Ring, Thorn, transform.position, thorn.Radius, 0.3f);
                foreach (SiegeEnemy e in Near(transform.position, thorn.Radius)) Strike(e, health.Max * thorn.Share);
            });
        }

        // Server: how much harder this hero's hits are on an enemy that is nearly dead.
        public float CullScale(Health victim) =>
            victim.Normalized < M.CullBelow && victim.TryGetComponent(out SiegeEnemy _) && Best(M.Culls, out CullEffect cull) ? 1f + cull.Bonus : 1f;
    }
}
