using System.Collections.Generic;
using Anathema.Abilities.Rook;
using Anathema.Combat;
using UnityEngine;

namespace Anathema.Abilities.Vael
{
    // RMB: a bolt of white lightning that strikes the first enemy along the aim line, then leaps to the nearest other
    // enemies, each jump weaker than the last. Instant. Hits feed the energy bar.
    // Passive: everyone it strikes is left Stormmarked (a rune above their head that other abilities can react to).
    //
    // Stormstaff (weapon talent): this becomes Stormbreak, a shockwave around the Vael that damages, shoves and
    // Charges every enemy in its radius. The stave also unlocks the EX version of this key, Siphon Current (Shift+RMB).
    public class ForkedSky : Ability
    {
        [SerializeField] float damage = 16f;
        [SerializeField] float range = 12f;
        [SerializeField] float aimRadius = 0.6f;
        [SerializeField] int maxJumps = 2;
        [SerializeField] float jumpRange = 5f;
        [SerializeField] float falloff = 0.7f;
        [SerializeField] float energyPerHit = 6f;
        [SerializeField] float originHeight = 1.25f;
        [SerializeField] float chargedDuration = Charged.DefaultDuration;
        [SerializeField] float chargedBonus = 0.4f;   // extra damage against enemies that are already Stormmarked

        [Header("Stormbreak (Stormstaff)")]
        [SerializeField] float slamDamage = 18f;
        [SerializeField] float slamRadius = 4f;
        [SerializeField] float slamWindup = 0.5f;
        [SerializeField] float slamCooldown = 6f;
        [SerializeField] float slamKnockback = 2.5f;
        [SerializeField] float slamKnockbackDuration = 0.25f;
        [SerializeField] float slamEnergyPerHit = 6f;

        [Header("EX: Siphon Current (Stormstaff only)")]
        [SerializeField] float exEnergyCost = 40f;
        [SerializeField] float leechRange = 11f;
        [SerializeField] float leechDuration = 2f;
        [SerializeField] float silenceDuration = 2f;
        [SerializeField] float leechDamagePerSecond = 13f;
        [SerializeField] float leechHealPerSecond = 13f;
        [SerializeField] float leechEnergyPerSecond = 12f;

        Energy energy;
        TelegraphBeam telegraph;

        bool Stave => VaelUpgrade.HoldsStave(gameObject);

        protected override float WindupDuration => Stave ? slamWindup : 0.8f;
        protected override Color WindupColor => new Color(0.7f, 0.85f, 1f, 1f);

        public override string DisplayName => Stave ? "Stormbreak" : "Forked Sky";
        internal float CastProgress => WindupProgress;
        public override string KeyLabel => "RMB";

        // Siphon Current exists only for a Vael holding the Stormstaff; without it this key has no EX version.
        public override float ExCost => Stave ? exEnergyCost : 0f;
        public override string ExDescription => "Siphon Current";
        public override string ExName => "Siphon Current";

        // Applied only when added in the editor.
        void Reset()
        {
            cooldown = 5f;
        }

        protected override void Awake()
        {
            base.Awake();
            energy = GetComponent<Energy>();
        }

        // The stave's slam has its own recharge; `cooldown` itself stays Forked Sky's.
        protected override void Update()
        {
            CooldownScale = Stave && cooldown > 0f ? slamCooldown / cooldown : 1f;
            base.Update();
        }

        protected override bool IsTriggered()
        {
            return Input.GetMouseButtonDown(1);
        }

        // Forked Sky draws a beam through the wind-up, swelling and brightening until the bolt fires along it.
        // With the stave there is no beam; the EX energy for Siphon Current is spent here and given back if cancelled.
        protected override void OnWindupStart()
        {
            if (Stave)
            {
                if (!IsReplica) ExActivation = TrySpendEx(energy, exEnergyCost);
                return;
            }

            ClearTelegraph();
            telegraph = new GameObject("Forked Sky Telegraph").AddComponent<TelegraphBeam>();
            telegraph.Init(this);
            Sfx.Loop(Sfx.ElectricBeam, telegraph.transform, 0.25f, 1.3f, 0.3f); // crackles until the bolt fires
        }

        protected override void OnWindupCancel()
        {
            ClearTelegraph();
            if (ExActivation && !IsReplica && energy != null) energy.Restore(exEnergyCost);
        }

        void ClearTelegraph()
        {
            if (telegraph != null) Destroy(telegraph.gameObject);
            telegraph = null;
        }

        void AimLine(out Vector3 start, out Vector3 dir)
        {
            dir = Aim.AimDirection;
            dir.y = 0f;
            dir = dir.sqrMagnitude < 0.0001f ? transform.forward : dir.normalized;
            start = transform.position + Vector3.up * originHeight + dir * 0.6f;
        }

        protected override void Activate()
        {
            ClearTelegraph();

            if (Stave)
            {
                if (ExActivation)
                {
                    // EX: Siphon Current on the enemy nearest the cursor. If there is nobody in range the energy is given back.
                    bool started = SiphonCurrent.Begin(gameObject, Health, energy, Aim.AimPoint, !IsReplica, leechRange, leechDuration,
                        silenceDuration, leechDamagePerSecond, leechHealPerSecond, leechEnergyPerSecond);
                    if (!started && !IsReplica && energy != null) energy.Restore(exEnergyCost);
                }
                else
                {
                    Slam();
                }
                return;
            }

            AimLine(out Vector3 start, out Vector3 dir);

            // First strike: nearest enemy along the line, unless a wall is nearer.
            Health first = null;
            float firstDistance = range;
            float wallDistance = range;
            foreach (RaycastHit hit in Physics.SphereCastAll(start, aimRadius, dir, range, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.transform.IsChildOf(transform)) continue;
                Health h = hit.collider.GetComponentInParent<Health>();
                if (h == null)
                {
                    if (hit.distance > 0f) wallDistance = Mathf.Min(wallDistance, hit.distance);
                    continue;
                }
                if (h.Team == Health.Team || h.IsDead || hit.distance >= firstDistance) continue;
                first = h;
                firstDistance = hit.distance;
            }

            if (first == null || firstDistance > wallDistance)
            {
                // Nothing struck: the bolt fizzles out at the end of its range or at the wall.
                VaelFx.Bolt(new List<Vector3> { VaelPose.Socket(transform, start, true), start, start + dir * Mathf.Min(wallDistance, range * 0.75f) }, 0.2f);
                return;
            }

            Strike(start, first);
        }

        // The bolt struck `first` at `from`: the lightning leaps through up to maxJumps more enemies.
        void Strike(Vector3 from, Health first)
        {
            var points = new List<Vector3> { VaelPose.Socket(transform, from, true) };
            var struck = new List<Health>();
            Health current = first;
            for (int jump = 0; jump <= maxJumps && current != null; jump++)
            {
                struck.Add(current);
                points.Add(ChestOf(current));

                // Passive: every victim is left charged. Applied on replicas too, so everyone sees the rune.
                // The bonus is read first, so only a victim that was already Stormmarked takes it (a follow-up hit).
                float bonus = ChargedScale(current);
                Charged.Apply(current.gameObject, VaelUpgrade.ChargedSeconds(gameObject, chargedDuration));

                if (!IsReplica)
                {
                    float dealt = damage * Mathf.Pow(falloff, jump) * bonus;
                    current.Strike(Hit.Direct(dealt).AsAoe(), gameObject, OnLanded(energyPerHit));
                }

                current = NextTarget(current, struck);
            }

            // Arc Conduit upgrade: the bolt then runs on to every other Stormmarked enemy on the map (anyone already struck
            // by the bolt is skipped, so nobody is hit twice) and finally returns to the original target.
            if (Anathema.Upgrades.UpgradeState.Has(gameObject, VaelUpgrade.ArcConduit))
            {
                var remaining = new List<Health>();
                foreach (Health h in FindObjectsByType<Health>())
                    if (!struck.Contains(h) && !h.IsDead && h.Team != Health.Team && Charged.IsCharged(h.gameObject)
                        && !Stealthed.HiddenFrom(h.gameObject, Health.Team)) remaining.Add(h);

                Vector3 at = points[points.Count - 1];
                while (remaining.Count > 0)
                {
                    // Nearest charged enemy to where the bolt has got to.
                    Health next = remaining[0];
                    float best = float.MaxValue;
                    foreach (Health h in remaining)
                    {
                        float d = Vector3.SqrMagnitude(ChestOf(h) - at);
                        if (d < best) { best = d; next = h; }
                    }
                    remaining.Remove(next);

                    at = ChestOf(next);
                    points.Add(at);
                    ConduitHit(next);
                }

                // The bolt returns to where it started (visual only: the first target was already struck).
                if (first != null && !first.IsDead && points.Count > struck.Count + 1) points.Add(ChestOf(first));
            }

            VaelFx.Bolt(points, 0.3f);
        }

        void ConduitHit(Health target)
        {
            float bonus = ChargedScale(target);
            Charged.Apply(target.gameObject, VaelUpgrade.ChargedSeconds(gameObject, chargedDuration)); // the bolt keeps them charged
            if (IsReplica) return;
            target.Strike(Hit.Direct(damage * VaelUpgrade.ConduitDamageScale * bonus).AsAoe(), gameObject, OnLanded(energyPerHit));
        }

        // Hit marker and energy for a hit that landed.
        System.Action<bool> OnLanded(float energyGain)
        {
            return landed =>
            {
                if (!landed) return;
                HitMarkerSound.Play();
                if (energy != null) energy.Gain(energyGain);
            };
        }

        Health NextTarget(Health from, List<Health> struck)
        {
            Health best = null;
            float bestDistance = jumpRange;
            foreach (Health h in FindObjectsByType<Health>())
            {
                if (h.IsDead || h.Team == Health.Team || struck.Contains(h) || Stealthed.HiddenFrom(h.gameObject, Health.Team)) continue;
                float d = Vector3.Distance(h.transform.position, from.transform.position);
                if (d >= bestDistance) continue;
                best = h;
                bestDistance = d;
            }
            return best;
        }

        // Passive: Forked Sky (and Stormbreak) hit already-Stormmarked enemies harder, like Spark Lance.
        float ChargedScale(Health target)
        {
            return Charged.IsCharged(target.gameObject) ? 1f + chargedBonus : 1f;
        }

        static Vector3 ChestOf(Health h)
        {
            return h.transform.position + Vector3.up * 1.1f;
        }

        // Stormbreak: a telekinetic shockwave rolls out from the Vael. Every machine shows it and the Stormmarked rune;
        // only the owner's copy deals the damage and the shove.
        void Slam()
        {
            Vector3 centre = transform.position;
            VaelFx.Ring(centre, 0.4f, slamRadius, 0.35f, VaelFx.Cyan, 0.3f);
            VaelFx.Ring(centre, 0.2f, slamRadius * 0.7f, 0.3f, new Color(1f, 1f, 1f, 0.8f), 0.16f);
            Sfx.PlayAt(Sfx.SlamExplosion, transform.position, 0.45f, 1.1f, 1.2f);
            if (!IsReplica) Anathema.Arena.CasketField.Slam(gameObject, centre, centre, slamRadius);

            // Rolling Thunder: every enemy the slam lands on brings the next one closer, up to a limit.
            float refundLeft = VaelUpgrade.Has(gameObject, VaelUpgrade.RollingThunder) ? VaelUpgrade.RollingThunderMaxRefund : 0f;
            System.Action<bool> onLanded = OnLanded(slamEnergyPerHit);

            foreach (Health h in FindObjectsByType<Health>())
            {
                if (h.IsDead || h.Team == Health.Team) continue;

                Vector3 offset = h.transform.position - centre;
                offset.y = 0f;
                if (offset.magnitude > slamRadius) continue;

                float bonus = ChargedScale(h);
                Charged.Apply(h.gameObject, VaelUpgrade.ChargedSeconds(gameObject, chargedDuration));
                if (IsReplica) continue;

                h.Strike(Hit.Direct(slamDamage * bonus).AsAoe().WithKnockback(offset, slamKnockback, slamKnockbackDuration), gameObject, landed =>
                {
                    onLanded(landed);
                    if (!landed || refundLeft <= 0f) return;
                    float refund = Mathf.Min(refundLeft, VaelUpgrade.RollingThunderRefund);
                    refundLeft -= refund;
                    ReduceCooldown(refund);
                });
            }
        }

        protected override void Cancel()
        {
            ClearTelegraph();
            var leech = GetComponent<SiphonCurrent>();
            if (leech != null) leech.Stop();
        }

        // A thin beam that tracks the aim line during the wind-up and builds in width and brightness.
        sealed class TelegraphBeam : MonoBehaviour
        {
            ForkedSky owner;
            LineRenderer glow, core;
            Material glowMaterial, coreMaterial;

            public void Init(ForkedSky o)
            {
                owner = o;
                glowMaterial = VisualUtil.UnlitMaterial(new Color(0.6f, 0.8f, 1f, 0.1f), 3000);
                coreMaterial = VisualUtil.UnlitMaterial(new Color(1f, 1f, 1f, 0.1f), 3001);
                glow = Layer("Glow", glowMaterial);
                core = Layer("Core", coreMaterial);
                Update();
            }

            LineRenderer Layer(string name, Material m)
            {
                var child = new GameObject(name);
                child.transform.SetParent(transform, false);
                var line = child.AddComponent<LineRenderer>();
                line.useWorldSpace = true;
                line.positionCount = 3;
                line.numCapVertices = 3;
                line.sharedMaterial = m;
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                return line;
            }

            void Update()
            {
                if (owner == null) { Destroy(gameObject); return; }

                owner.AimLine(out Vector3 start, out Vector3 dir);
                Vector3 end = RangerFx.Trace(owner.transform, owner.Health.Team, start, dir, owner.range, owner.aimRadius, null);
                float t = owner.CastProgress;
                float flicker = 0.85f + 0.15f * Mathf.Sin(Time.time * 60f);

                foreach (LineRenderer l in new[] { glow, core })
                {
                    l.SetPosition(0, VaelPose.Socket(owner.transform, start, true));
                    l.SetPosition(1, start);
                    l.SetPosition(2, end);
                }
                glow.startWidth = glow.endWidth = Mathf.Lerp(0.05f, 0.5f, t * t);
                core.startWidth = core.endWidth = Mathf.Lerp(0.02f, 0.15f, t * t);
                glowMaterial.color = new Color(0.6f, 0.8f, 1f, Mathf.Lerp(0.1f, 0.55f, t) * flicker);
                coreMaterial.color = new Color(1f, 1f, 1f, Mathf.Lerp(0.15f, 1f, t) * flicker);
            }

            void OnDestroy()
            {
                if (glowMaterial != null) Destroy(glowMaterial);
                if (coreMaterial != null) Destroy(coreMaterial);
            }
        }
    }
}
