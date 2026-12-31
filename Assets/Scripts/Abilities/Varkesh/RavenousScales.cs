using Anathema.Combat;
using UnityEngine;

namespace Anathema.Abilities.Varkesh
{
    // Passive: Ravenous Scales. A share of every hit the Varkesh takes doesn't land at once: it goes into a Pain pool and ticks
    // out evenly over a few seconds (each new hit restarts the clock for the whole pool). Damage he deals with anything
    // shakes Pain off the pool, and shaken-off Pain is never taken. So a Varkesh who keeps connecting shrugs off what is
    // coming back at him, and a Varkesh who gets kited takes all of it. Not a heal: it never touches healable health.
    //
    // Runs where damage is resolved (the server online, this machine offline): the deferral is a damage sharer on his
    // Health, and the shake-off listens to Health.DamageResolved for damage he dealt. NetPlayer publishes the pool so
    // every screen can draw it (PainBar).
    public class RavenousScales : MonoBehaviour
    {
        [SerializeField] float deferFraction = 0.2f;      // share of every hit that goes into the pool
        [SerializeField] float tickSeconds = 3f;          // the pool ticks out evenly over this long
        [SerializeField] float shakeOffFraction = 0.6f;   // of the damage he deals, taken off the pool
        [SerializeField] float roarShakeOffFraction = 1f;

        Health health;
        float pool;
        float drainRate;          // per second, set when the clock restarts
        float pendingTick;        // drained but not yet applied (applied in whole points)
        GameObject lastSource;
        bool ticking;             // our own tick is going through Health: don't defer it again

        // The Pain waiting to land. On a replica (or the owner's copy online) it follows the server's number.
        public float Pool => pool;
        public float DeferFraction => VarkeshUpgrade.Has(gameObject, VarkeshUpgrade.IronScales) ? VarkeshUpgrade.IronScalesShare : deferFraction;
        // Slow Burn: longer to land means longer to shake it off.
        float TickSeconds => Mathf.Max(0.1f, VarkeshUpgrade.Has(gameObject, VarkeshUpgrade.SlowBurn) ? VarkeshUpgrade.SlowBurnSeconds : tickSeconds);

        void Awake()
        {
            health = GetComponent<Health>();
        }

        void OnEnable()
        {
            if (health == null) health = GetComponent<Health>();
            health.AddDamageSharer(Defer);
            Health.DamageResolved += OnDamageResolved;
        }

        void OnDisable()
        {
            if (health != null) health.RemoveDamageSharer(Defer);
            Health.DamageResolved -= OnDamageResolved;
        }

        // What is still owed is forgotten.
        public void Clear() => pool = pendingTick = 0f;

        // Online: the server's pool, copied onto every other machine.
        public void FollowPool(float value)
        {
            if (!health.IsAuthority) pool = Mathf.Max(0f, value);
        }

        // Damage sharer: runs on the authority for every hit, after armour and before shields. Returns what lands now.
        float Defer(float amount, GameObject source)
        {
            if (ticking || health.IsDead || amount <= 0f || DeferFraction <= 0f) return amount;
            float deferred = amount * DeferFraction;
            pool += deferred;
            if (source != null && source != gameObject) lastSource = source;
            drainRate = pool / TickSeconds;
            return amount - deferred;
        }

        void OnDamageResolved(Health victim, float dealt, GameObject source)
        {
            if (source != gameObject || victim == health || victim == null || dealt <= 0f || pool <= 0f) return;
            if (!health.IsAuthority || victim.Structure || victim.Team == health.Team) return;
            float share = VarkeshKit.DevouringRoaring(gameObject) ? roarShakeOffFraction : shakeOffFraction;
            pool = Mathf.Max(0f, pool - dealt * share);
            drainRate = Mathf.Min(drainRate, pool / TickSeconds);
            if (pool <= 0f) pendingTick = 0f;
        }

        void Update()
        {
            if (!health.IsAuthority) return;

            // Nothing is owed while he's down or the round is over.
            if (health.IsDead || Anathema.Net.NetGame.Frozen)
            {
                pool = 0f;
                pendingTick = 0f;
                return;
            }
            if (pool <= 0f) return;

            float drain = Mathf.Min(pool, drainRate * Time.deltaTime);
            pool -= drain;
            pendingTick += drain;
            // Land it in whole points (and whatever is left once the pool runs dry), so the health bar steps cleanly.
            if (pendingTick < 1f && pool > 0f) return;

            float amount = pendingTick;
            pendingTick = 0f;
            ticking = true;
            health.DamageAlreadyScaled = true; // Siege's modifiers were in the hit this came from
            // Armour already cut this damage when the hit landed: the tick ignores it (pierce 1).
            try { health.TakeDamage(amount, lastSource, pierce: 1f, dot: true); }
            finally { ticking = false; health.DamageAlreadyScaled = false; }
        }
    }
}
