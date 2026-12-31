using System.Collections.Generic;
using Anathema.Abilities.Vesper;
using Anathema.Combat;
using Anathema.Player;
using UnityEngine;

namespace Anathema.Abilities.Ilyra
{
    // F: Last Light. Costs a full energy bar. She clasps the reliquary and holy fire gathers around her (rooted, 0.9s): embers
    // stream in from all sides and flames climb her body, so everyone can see it coming. Then for 5s she takes on her
    // team's pain:
    //   - every ally within 10m at the moment it lands is bound to her by a burning thread; half of every hit they take
    //     is dealt to her instead (after their armour, before their shields), and she takes 40% less damage herself;
    //   - the shared damage never kills her (it stops at 1 health); direct hits still can;
    //   - she burns the whole time, and the damage she bears feeds Woundkeeper (energy, and once she drops below
    //     40% health, a harder burst).
    // When it ends (time runs out, or she dies) the pain bursts out of her as a ring of holy fire racing outwards:
    // every enemy it reaches is burned for a base amount plus a share of everything she absorbed, and pushed back.
    // A thread snaps if its ally dies or gets too far away. Stuns, silence, panic and knockback during the gathering
    // interrupt it and C cancels it (energy is only spent when it lands); once it lands nothing stops it but death.
    //
    // Online: every machine replays the cast from the cue and builds the threads; the server's copy is where the
    // sharing and her damage reduction actually happen. Her own machine works out how much she absorbed from the
    // allies' synced damage totals (as the tether does) and deals the burst.
    public class LastLight : Ability
    {
        [SerializeField] float energyCost = 100f;
        [SerializeField] float gatherTime = 0.9f;
        [SerializeField] float duration = 5f;
        [SerializeField] float linkRadius = 10f;
        [SerializeField] float leashRange = 14f;
        [SerializeField] float shareFraction = 0.5f;
        [SerializeField] float damageReduction = 0.4f;
        [SerializeField] float burstRadius = 6f;
        [SerializeField] float burstExpandTime = 0.55f;
        [SerializeField] float burstBaseDamage = 10f;
        [SerializeField] float burstPerAbsorbed = 0.8f;
        [SerializeField] float burstMaxDamage = 60f;
        [SerializeField] float burstKnockback = 3f;

        public static readonly PsychicFireRing.Palette HolyFire = PsychicFireRing.Palette.Make(
            new Color(0.85f, 0.04f, 0.12f), new Color(1f, 0.68f, 0.16f), new Color(1f, 0.97f, 0.82f), new Color(1f, 0.5f, 0.12f));

        static readonly Color ThreadColor = new Color(1f, 0.6f, 0.2f, 0.85f);

        class Link
        {
            public Health Ally;
            public LineRenderer Line;
            public float DamageSeen;
        }

        Energy energy;
        readonly List<Link> links = new List<Link>();
        Material threadMaterial;
        PsychicFireRing fire;
        AudioSource fireSound;
        float releaseUntil;
        const float ReleaseTime = 0.3f;
        bool active;
        float until;
        float absorbed;
        bool boundNobody;     // Siege: nobody was near enough to bind, so she burns with her own pain
        float ownDamageSeen;  // her RoundDamageTaken when last checked

        public override string DisplayName => "Last Light";
        public override string KeyLabel => "F";
        public override bool RootsMovement => IsWindingUp;
        public override bool Available => energy != null && energy.Current >= energyCost && !Silenced.IsSilenced(gameObject) && !Panicked.IsPanicked(gameObject);

        protected override float WindupDuration => gatherTime;
        protected override Color WindupColor => new Color(1f, 0.55f, 0.15f, 1f);

        void Reset()
        {
            cooldown = 1f;
        }

        protected override void Awake()
        {
            base.Awake();
            energy = GetComponent<Energy>();
            threadMaterial = VisualUtil.UnlitMaterial(ThreadColor, 3002);
        }

        protected override bool IsTriggered()
        {
            return !active && Input.GetKeyDown(KeyCode.F) && energy != null && energy.Current >= energyCost;
        }

        // ---- Gathering (the wind-up: shown on every machine) ---------------------------------------------------------

        protected override void OnWindupStart()
        {
            releaseUntil = 0f;
            StartFire();
        }

        protected override void OnWindupCancel()
        {
            StopFire();
        }

        // Frame 19 of 36 is the authored opening of the arms. Land it on the binding frame,
        // even when a replica has skipped part of the gathering. Cancel stops sampling at once.
        internal bool SampleGesture(Transform model)
        {
            const float open = 19f / 36f;
            float progress;
            if (IsWindingUp) progress = open * WindupProgress;
            else if (active && Time.time < releaseUntil)
                progress = Mathf.Lerp(open, 1f, 1f - (releaseUntil - Time.time) / ReleaseTime);
            else return false;
            return ArenaIdle.Sample(model, "IlyraMartyrdom", progress);
        }

        void StartFire()
        {
            if (fire == null) fire = PsychicFireRing.CreateChannel(HolyFire);
            if (fireSound == null) fireSound = Sfx.Loop(Sfx.GroundFire, transform, 0.3f, 1.05f, 0.2f);
        }

        void StopFire()
        {
            if (fire != null) fire.EndChannel();
            fire = null;
            Sfx.Stop(fireSound, 0.4f);
            fireSound = null;
        }

        // ---- Landing --------------------------------------------------------------------------------------------------

        protected override void Activate()
        {
            // TrySpend always succeeds on a replica (the owner already paid).
            if (energy == null || !energy.TrySpend(energyCost))
            {
                StopFire();
                RefundCooldown();
                return;
            }

            active = true;
            releaseUntil = Time.time + ReleaseTime;
            until = Time.time + duration;
            absorbed = 0f;
            StartFire();
            Sfx.PlayAt(Sfx.MagicAttack3, transform.position, 0.45f, 0.8f, 0.9f, 1.2f);

            // Where her health is decided (the server online), she hardens for the whole of it.
            if (Health.IsAuthority) Health.GrantTemporaryArmor(damageReduction, duration);

            foreach (Health h in FindObjectsByType<Health>())
            {
                if (h == Health || h.IsDead || h.Structure || h.Team != Health.Team) continue;
                if (FlatDistance(h.transform.position) > linkRadius) continue;
                Bind(h);
            }
            boundNobody = links.Count == 0;
            ownDamageSeen = Health.RoundDamageTaken;
        }

        void Bind(Health ally)
        {
            var go = new GameObject("Martyr Thread");
            go.transform.SetParent(transform, false);
            var line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.positionCount = 10;
            line.numCapVertices = 2;
            line.sharedMaterial = threadMaterial;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            links.Add(new Link { Ally = ally, Line = line, DamageSeen = ally.RoundDamageTaken });
            ally.AddDamageSharer(Share);
        }

        void Unbind(Link link)
        {
            if (link.Ally != null) link.Ally.RemoveDamageSharer(Share);
            if (link.Line != null) Destroy(link.Line.gameObject);
        }

        // Runs where an ally's damage is resolved (the server online): half of it is hers, but it never kills her.
        float Share(float amount, GameObject source)
        {
            if (!active || Health.IsDead) return amount;
            float carried = Mathf.Min(amount * shareFraction, Mathf.Max(0f, Health.Current - 1f));
            if (carried <= 0f) return amount;
            Health.TakeDamage(carried, source);
            return amount - carried;
        }

        // ---- While it burns ---------------------------------------------------------------------------------------

        protected override void Update()
        {
            base.Update();
            Vector3 feet = transform.position;

            if (IsWindingUp && fire != null)
            {
                float progress = WindupProgress;
                fire.UpdateChannel(feet, 4f, progress);
                fire.UpdateWreath(feet, 0.35f, 1.9f, 0.3f + 0.7f * progress);
            }

            if (!active) return;
            TakeOwnPain();

            if (Health.IsDead || Time.time >= until)
            {
                Burst();
                return;
            }

            if (fire != null) fire.UpdateWreath(feet, 0.4f, 2f, 1f);
            UpdateThreads();
        }

        // Siege, her machine: with nobody bound to her, what she suffers herself feeds the burst, in full.
        void TakeOwnPain()
        {
            if (!SiegeRules || !boundNobody || IsReplica) return;
            float taken = Health.RoundDamageTaken;
            absorbed += Mathf.Max(0f, taken - ownDamageSeen);
            ownDamageSeen = taken;
        }

        void UpdateThreads()
        {
            Vector3 chest = IlyraPose.For(gameObject).Heart;
            float t = Time.time;

            for (int i = links.Count - 1; i >= 0; i--)
            {
                Link link = links[i];
                if (link.Ally == null || link.Ally.IsDead || FlatDistance(link.Ally.transform.position) > leashRange)
                {
                    Unbind(link);
                    links.RemoveAt(i);
                    continue;
                }

                // Her machine counts what she carried: the ally kept (1 - f) of each hit, so she took f / (1 - f) of it.
                if (!IsReplica)
                {
                    float taken = link.Ally.RoundDamageTaken;
                    float delta = taken - link.DamageSeen;
                    link.DamageSeen = taken;
                    if (delta > 0f && shareFraction < 1f)
                    {
                        float carried = delta * shareFraction / (1f - shareFraction);
                        absorbed += carried;
                        Woundkeeper.OnShared(gameObject, energy, carried);
                    }
                }

                // A flickering thread of fire from her chest to theirs.
                Vector3 end = link.Ally.transform.position + Vector3.up * 1.2f;
                Vector3 dir = end - chest;
                Vector3 side = Vector3.Cross(dir.normalized, Vector3.up);
                int n = link.Line.positionCount;
                for (int k = 0; k < n; k++)
                {
                    float f = k / (float)(n - 1);
                    float wobble = Mathf.Sin(f * Mathf.PI) * 0.12f * Mathf.Sin(t * 18f + f * 7f + i);
                    link.Line.SetPosition(k, chest + dir * f + side * wobble + Vector3.up * (Mathf.Sin(f * Mathf.PI) * 0.25f));
                }
                float w = 0.07f + 0.03f * Mathf.Sin(t * 25f + i);
                link.Line.startWidth = w;
                link.Line.endWidth = w * 0.6f;
            }
        }

        // ---- The end: the pain bursts out as a ring of fire ----------------------------------------------------------

        void Burst()
        {
            active = false;
            var bound = new List<Health>();
            foreach (Link link in links)
            {
                if (link.Ally != null && !link.Ally.IsDead) bound.Add(link.Ally);
                Unbind(link);
            }
            links.Clear();
            StopFire();

            Vector3 centre = transform.position;
            PsychicFireRing.Spawn(centre, burstRadius, burstExpandTime, HolyFire);
            Sfx.PlayAt(Sfx.SlamExplosion, transform.position, 0.5f, 0.9f, 1f, 1.5f);
            if (IsReplica) return;

            Blessings(bound);

            bool pyre = IlyraUpgrade.Has(gameObject, IlyraUpgrade.HolyPyre);
            float cap = pyre ? IlyraUpgrade.HolyPyreMaxDamage : burstMaxDamage;
            float damage = Mathf.Min(cap, burstBaseDamage + absorbed * burstPerAbsorbed);
            damage = Woundkeeper.Scale(Health, damage);
            Hit hit = Hit.Direct(damage).AsAoe();
            if (pyre) hit = hit.With(HitRider.HealCut(IlyraUpgrade.HolyPyreHealCut, IlyraUpgrade.HolyPyreHealCutSeconds));
            foreach (Health h in FindObjectsByType<Health>())
            {
                if (h.IsDead || h.Team == Health.Team) continue;
                Vector3 to = h.transform.position - centre;
                to.y = 0f;
                if (to.magnitude > burstRadius) continue;
                Vector3 push = to.sqrMagnitude > 0.01f ? to.normalized : transform.forward;
                h.Strike(hit.WithKnockback(push, burstKnockback, 0.3f), gameObject, landed =>
                {
                    if (landed) HitMarkerSound.Play();
                });
            }
        }

        // Her machine, as Last Light ends (even with her death, like the burst): the capstones that mend the allies it
        // bound (only those still alive).
        void Blessings(List<Health> bound)
        {
            // Feather Ward: a share of everything she bore comes back to them as healing.
            if (IlyraUpgrade.Has(gameObject, IlyraUpgrade.SaintsAegis) && absorbed > 0f)
                foreach (Health ally in bound)
                    Healing.Apply(ally, absorbed * IlyraUpgrade.SaintsAegisFraction, gameObject);

            // Rapture: her blessings return to her at once, and each bound ally is healed.
            if (IlyraUpgrade.Has(gameObject, IlyraUpgrade.Rapture))
            {
                if (TryGetComponent(out Dawnwell sanctus)) sanctus.RestoreCharges();
                foreach (Health ally in bound)
                {
                    Healing.Apply(ally, IlyraUpgrade.RaptureHeal, gameObject);
                    IlyraFx.Burst(ally.transform.position, 1.4f, new Color(1f, 0.92f, 0.6f, 0.8f), 0.45f, 1f);
                }
            }
        }

        float FlatDistance(Vector3 p)
        {
            Vector3 d = p - transform.position;
            d.y = 0f;
            return d.magnitude;
        }

        protected override void Cancel()
        {
            // The gathering is cancelled by the base class (refunded). Once it has landed only her death ends it, and
            // that is handled in Update so the burst still goes off.
        }

        void OnDestroy()
        {
            foreach (Link link in links) Unbind(link);
            links.Clear();
            if (fire != null) Destroy(fire.gameObject);
            if (threadMaterial != null) Destroy(threadMaterial);
        }
    }
}
