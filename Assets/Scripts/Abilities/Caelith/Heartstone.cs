using Anathema.Combat;
using UnityEngine;

namespace Anathema.Abilities.Caelith
{
    // Passive: Heartstone, the Blood Chalice. Healing the guard gives (to teammates or himself) fills it, one Heartstone per point
    // of health actually restored (overhealing counts for nothing). Healing given while an enemy stands within
    // `frontlineRadius` of him counts `frontlineBonus` times over. Health he pays for his abilities (Lifethread,
    // Blood Gift) fills it too, `perHealthPaid` per point. Damage he deals only fills it under Last Ember (LastEmber.
    // OnDamageDealt); damage he takes only from enemies right beside him (Spilled Blood, half rate: OnDamageTaken).
    // After `drainDelay` seconds without healing anyone it drains, unless it is full. Full, his next Tithe swing is
    // the Harvest Arc, which empties it (an Arc that cuts nobody gives part of it back: Tithe.arcWhiffRefund).
    //
    // The chalice lives on the owner's machine (heals are given there, through CaelithKit.Heal). Every other copy
    // only knows whether it is full, from the published "empowered" flag (Tithe.ShowReplicaEmpowered).
    public class Heartstone : MonoBehaviour, IPassiveStacks
    {
        [SerializeField] float maxHeartstone = 100f;
        [SerializeField] float frontlineRadius = 3f;
        [SerializeField] float frontlineBonus = 1.5f;
        [SerializeField] float drainDelay = 5f;
        [SerializeField] float drainPerSecond = 4f;
        [SerializeField] float perHealthPaid = 1f;   // Heartstone per point of health he sacrifices
        [SerializeField] float spilledPerDamage = 0.5f;   // Spilled Blood: Heartstone per point of health lost to an enemy close to him
        [SerializeField] float spilledRadius = 4f;

        const int Pips = 5;

        Health health;
        VotiveCrown wings;
        float lastGain = float.NegativeInfinity;
        bool replicaFull;

        // While above zero, heals the guard gives don't fill the stone (the Arc's own healing).
        public int Suppressed { get; set; }

        public float Current { get; private set; }
        // Brimming Heart raises the cap.
        public float Max => GuardUpgrade.Has(gameObject, GuardUpgrade.BrimmingChalice) ? GuardUpgrade.BrimmingCap : maxHeartstone;
        public float Normalized => Max > 0f ? Current / Max : 0f;
        public bool Full => health != null && health.IsReplica ? replicaFull : Current >= Max - 0.01f;

        // 0..3 for the blade glow: faint at a third, glowing at two thirds, blazing when full (or while Wings of the
        // Angel turns every swing into an Arc).
        public int GlowLevel
        {
            get
            {
                if (Full || (wings != null && wings.Ascended)) return 3;
                if (health != null && health.IsReplica) return 0;
                float n = Normalized;
                return n >= 0.66f ? 2 : n >= 0.33f ? 1 : 0;
            }
        }

        public string PassiveName => "Heartstone";
        public int Stacks => Mathf.FloorToInt(Normalized * Pips + 0.0001f);
        public int MaxStacks => Pips;
        public Color StackColor => CaelithKit.Blood;
        public float NextStackProgress => Stacks >= Pips ? 0f : Normalized * Pips - Stacks;

        void Awake()
        {
            health = GetComponent<Health>();
            wings = GetComponent<VotiveCrown>();
        }

        void OnEnable()
        {
            Healing.Applying += OnHealing;
            if (health != null) health.DamageTaken += OnDamageTaken;
        }

        void OnDisable()
        {
            Healing.Applying -= OnHealing;
            if (health != null) health.DamageTaken -= OnDamageTaken;
        }

        // Spilled Blood. Runs where damage is resolved (the server online): health he loses to an enemy standing within
        // `spilledRadius` of him fills the stone, `spilledPerDamage` per point. Hits soaked by shields never reach here,
        // and damage from far away counts for nothing, so only the enemies diving him feed it. The server hands the gain
        // to his own machine, where the stone lives.
        void OnDamageTaken(float dealt, GameObject source)
        {
            if (health == null || !health.IsAuthority || health.IsDead || dealt <= 0f || source == null) return;
            if (!source.TryGetComponent(out Health attacker) || attacker.Team == health.Team) return;
            if (CaelithKit.Flat(source.transform.position - transform.position).sqrMagnitude > spilledRadius * spilledRadius) return;
            float gain = dealt * spilledPerDamage;
            if (!health.IsReplica) Add(gain);
            else if (health.Net != null)
                health.Net.ForwardStatusToOwner(Anathema.Net.NetPlayer.StatusKind.HeartstoneGain, gain, 0f, Vector3.zero, null);
        }

        // Raised just before a heal is applied or sent, while the target's healable health is still the value before it.
        void OnHealing(Health target, float amount, GameObject healer)
        {
            if (healer != gameObject || health == null || health.IsReplica || health.IsDead || Suppressed > 0) return;
            if (target == null || target.IsDead || target.Team != health.Team) return;
            float landed = Mathf.Min(amount, target.Recoverable);
            // Overflowing Heart: overhealing counts too, at a reduced rate.
            if (GuardUpgrade.Has(gameObject, GuardUpgrade.OverflowingChalice))
                landed += Mathf.Max(0f, amount - landed) * GuardUpgrade.OverflowShare;
            if (landed <= 0f) return;
            bool frontline = CaelithKit.EnemiesNear(health, transform.position, frontlineRadius) > 0;
            Add(landed * (frontline ? frontlineBonus : 1f));
        }

        public void Add(float amount)
        {
            if (amount <= 0f) return;
            lastGain = Time.time;
            Current = Mathf.Min(Max, Current + amount);
        }

        // Owner: he paid `paid` of his own health for an ability (CaelithKit.Pay).
        public void OnSacrifice(float paid)
        {
            if (health == null || health.IsReplica || health.IsDead) return;
            Add(paid * perHealthPaid);
            PaidSinceArc += paid;
        }

        // Blood Returns: the health he has paid since his last landed Arc (owner only). The Arc takes it (TakePaidSinceArc)
        // and heals him for a share of it.
        public float PaidSinceArc { get; private set; }

        public float TakePaidSinceArc()
        {
            float paid = PaidSinceArc;
            PaidSinceArc = 0f;
            return paid;
        }

        // The Arc spends the whole chalice.
        public void Spend()
        {
            Current = 0f;
            lastGain = Time.time;
        }

        public void SetReplicaFull(bool on) => replicaFull = on;

        void Update()
        {
            if (health.IsDead)
            {
                Current = 0f;
                PaidSinceArc = 0f;
                return;
            }

            // Enduring Vow: it never drains.
            if (!health.IsReplica && Current > 0f && Current < Max - 0.01f && Time.time - lastGain >= drainDelay
                && !GuardUpgrade.Has(gameObject, GuardUpgrade.SanctifiedBlood))
                Current = Mathf.Max(0f, Current - drainPerSecond * Time.deltaTime);
        }
    }
}
