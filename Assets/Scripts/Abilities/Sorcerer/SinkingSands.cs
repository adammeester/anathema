using System.Collections.Generic;
using Anathema.Abilities.Bullgryn;
using Anathema.Combat;
using UnityEngine;

namespace Anathema.Abilities.Sorcerer
{
    // E: Sinking Sands. The Sorcerer lobs an hourglass of cursed sand in a slow, high arc to the cursor (it flies over
    // characters and cover; a ring on the ground marks where it will land). It shatters for area damage and the ground
    // swallows everyone inside: they are stopped dead and the snare wears off over a second. Any Curse of the Rubricae on
    // them is set off at once.
    // Recurring Sands (talent): for a few seconds after a throw, E again lobs a lesser hourglass: a smaller area and less
    // damage, the same snare, and it lays the curse instead of setting it off. It doesn't touch the main cooldown.
    // Shifting Dunes (talent): every enemy hit gives Mending Sands a bonus charge.
    public class SinkingSands : Ability
    {
        [SerializeField] float damage = 18f;
        [SerializeField] float radius = 2.3f;
        [SerializeField] float minRange = 2f;
        [SerializeField] float maxRange = 10f;
        [SerializeField] float flightTime = 0.95f;
        [SerializeField] float windup = 0.3f;
        [SerializeField] float snareSeconds = 1f;
        [SerializeField] float energyPerHit = 5f;
        [SerializeField] float markDamage = 10f;
        [SerializeField] float markSeconds = 3.5f;

        Energy energy;
        float echoFrom = float.PositiveInfinity;     // the lesser hourglass can be thrown from then... (owner)
        float echoUntil = float.NegativeInfinity;    // ...until then
        float lastMainThrow = float.NegativeInfinity; // replicas tell the lesser throw from the main one by this
        float mainCooldownEnd;

        bool EchoReady => Time.time >= echoFrom && Time.time < echoUntil;

        public override string DisplayName => EchoReady ? "Lesser Sands" : "Sinking Sands";
        public override string KeyLabel => "E";

        // The lesser hourglass is thrown at once, whatever the cooldown says.
        protected override bool HasSpareCharge => EchoReady;
        protected override float WindupDuration => EchoReady || (IsReplica && IsEchoCue) ? 0f : windup;
        protected override Color WindupColor => SorcererFx.Sand;

        // Replica: the main throw can't come round again inside its own cooldown, so a cue soon after one is the echo.
        bool IsEchoCue => Time.time - lastMainThrow < windup + SorcererUpgrade.EchoDelay + SorcererUpgrade.EchoWindow + 0.3f;

        void Reset()
        {
            cooldown = 7f;
        }

        protected override void Awake()
        {
            base.Awake();
            energy = GetComponent<Energy>();
        }

        protected override bool IsTriggered() => Input.GetKeyDown(KeyCode.E);

        // The free (non-staff) hand rises with the hourglass during the wind-up (the echo throw has none and just flings).
        protected override void OnWindupStart() => SorcererPose.For(gameObject).Raise(SorcererPose.Hand.Free, windup);

        protected override void OnWindupCancel() => SorcererPose.For(gameObject).Drop(SorcererPose.Hand.Free);

        protected override void Activate()
        {
            bool echo = IsReplica ? IsEchoCue : EchoReady;

            Vector3 offset = Aim.AimPoint - transform.position;
            offset.y = 0f;
            float distance = Mathf.Clamp(offset.magnitude, minRange, maxRange);
            Vector3 dir = offset.sqrMagnitude < 0.0001f ? transform.forward : offset.normalized;
            Vector3 target = transform.position + dir * distance;
            float area = echo ? SorcererUpgrade.EchoRadius : radius;

            if (echo)
            {
                echoFrom = float.PositiveInfinity;
                echoUntil = float.NegativeInfinity;
                lastMainThrow = float.NegativeInfinity;
                if (!IsReplica) SetCooldownRemaining(mainCooldownEnd - Time.time); // the echo doesn't restart it
            }
            else
            {
                lastMainThrow = Time.time;
                mainCooldownEnd = Time.time + cooldown * CooldownFactor;
                if (!IsReplica && SorcererUpgrade.Has(gameObject, SorcererUpgrade.EchoingHourglass))
                {
                    // A short pause before the second throw is ready.
                    echoFrom = Time.time + SorcererUpgrade.EchoDelay;
                    echoUntil = echoFrom + SorcererUpgrade.EchoWindow;
                }
            }

            SorcererPose pose = SorcererPose.For(gameObject);
            Vector3 hand = transform.position + Vector3.up * 1.7f + pose.SideOffset(SorcererPose.Hand.Free, 0.4f) + dir * 0.5f;
            pose.Strike(SorcererPose.Hand.Free, target, 0f);
            BullgrynKit.GroundCircle(target, area, flightTime, SorcererFx.Sand);
            Sfx.PlayAt(Sfx.MagicAttack2, transform.position, 0.3f, 0.75f, 0.85f, 0.6f);
            bool owner = !IsReplica;
            var go = new GameObject(echo ? "Lesser Hourglass" : "Sinking Sands Hourglass");
            go.AddComponent<Hourglass>().Launch(hand, target, flightTime, echo ? 0.65f : 1f, () => Burst(target, area, echo, owner));
        }

        void Burst(Vector3 centre, float area, bool echo, bool owner)
        {
            Anathema.Abilities.Psyker.PsykerFx.Ring(centre + Vector3.up * 0.1f, 0.3f, area, 0.3f, SorcererFx.Sand, 0.3f);
            Anathema.Abilities.Psyker.PsykerFx.Ring(centre + Vector3.up * 0.12f, area, 0.3f, 0.6f, new Color(0.6f, 0.45f, 0.2f, 0.8f), 0.2f);
            Sfx.PlayAt(Sfx.Impact, transform.position, 0.45f, 0.75f, 0.85f, 0.5f);
            Sfx.PlayAt(Sfx.Fissure, transform.position, 0.35f, 1.15f, 1.3f, 0.7f); // the ground cracking open and swallowing
            if (!owner || this == null || Health == null) return;
            // The hourglass breaks the floor where it lands, like a ground slam (the Crucible's plates, the Hoarfrost ice).
            Anathema.Arena.DestructibleFloor.Crack(gameObject, centre, centre, Mathf.Min(area, 4f));

            bool dunes = SorcererUpgrade.Has(gameObject, SorcererUpgrade.ShiftingDunes);
            var mending = GetComponent<MendingSands>();
            bool marked = false;
            var struck = new List<Health>();
            foreach (Health enemy in FindObjectsByType<Health>())
            {
                if (enemy.IsDead || enemy.Team == Health.Team || struck.Contains(enemy)) continue;
                Vector3 to = enemy.transform.position - centre;
                to.y = 0f;
                if (to.magnitude > area + 0.3f) continue; // a little allowance for the target's body
                struck.Add(enemy);

                // The main hourglass sets the curse off; the lesser one lays it.
                Hit blast = Hit.Direct(echo ? SorcererUpgrade.EchoDamage : damage).AsAoe().With(HitRider.FadingSnare(snareSeconds, 1f))
                    .With(echo ? HitRider.RubricCurse(markDamage, markSeconds) : HitRider.RubricBurst(true));
                enemy.Strike(blast, gameObject, landed =>
                {
                    if (!landed) return;
                    if (energy != null) energy.Gain(energyPerHit);
                    if (dunes && mending != null) mending.AddBonusCharge();
                    if (marked) return;
                    marked = true;
                    HitMarkerSound.Play();
                });
            }
        }

        // Authority (the server's copy online): a curse the main hourglass has just set off on `victim`. The hits of one
        // throw all land together, so anything within a moment of the first belongs to the same throw.
        const float SameThrow = 1f;
        const float SpreadDelay = 0.3f;
        readonly List<Health> triggered = new List<Health>();
        float firstTrigger = float.NegativeInfinity;

        public void OnCurseTriggered(Health victim)
        {
            if (Time.time - firstTrigger > SameThrow)
            {
                firstTrigger = Time.time;
                triggered.Clear();
            }
            triggered.Add(victim);

            // Cult of Corvidae: each one brings the next throw closer, up to a limit.
            if (SorcererUpgrade.Has(gameObject, SorcererUpgrade.CultOfCorvidae)
                && triggered.Count * SorcererUpgrade.CorvidaeRefund <= SorcererUpgrade.CorvidaeMaxRefund)
                RefundFromAuthority(SorcererUpgrade.CorvidaeRefund);

            if (SorcererUpgrade.Has(gameObject, SorcererUpgrade.SharedFate)) StartCoroutine(Spread(victim, victim.transform.position));
        }

        // Shared Fate: the curse leaps to the nearest uncursed enemy near the one it burst on. It waits a moment so the
        // same throw can't set it off again, and skips everyone whose curse that throw has already spent.
        System.Collections.IEnumerator Spread(Health victim, Vector3 at)
        {
            yield return new WaitForSeconds(SpreadDelay);
            if (Health == null) yield break;
            if (victim != null) at = victim.transform.position;
            Health best = null;
            float bestDistance = SorcererUpgrade.SharedFateRadius;
            foreach (Health h in FindObjectsByType<Health>())
            {
                if (h.IsDead || h.Structure || h.Team == Health.Team || triggered.Contains(h) || RubricMark.IsMarkedForReal(h.gameObject)) continue;
                Vector3 to = h.transform.position - at;
                to.y = 0f;
                if (to.magnitude > bestDistance) continue;
                bestDistance = to.magnitude;
                best = h;
            }
            if (best != null) RubricMark.Apply(best.gameObject, gameObject, markDamage, markSeconds);
        }

        // Time taken off the main throw also counts when a lesser hourglass puts the cooldown back.
        public override void ReduceCooldown(float seconds)
        {
            base.ReduceCooldown(seconds);
            if (!IsCasting && seconds > 0f) mainCooldownEnd -= seconds;
        }

        protected override void Cancel()
        {
        }

        // The hourglass in flight: two gold bulbs of sand on a slow, high arc, turning end over end. Purely visual.
        sealed class Hourglass : MonoBehaviour
        {
            const float ApexHeight = 4f;

            Vector3 from, to;
            float start, duration;
            System.Action onLand;
            Material frame, sand;

            public void Launch(Vector3 a, Vector3 b, float seconds, float size, System.Action landed)
            {
                transform.localScale = Vector3.one * size;
                from = a;
                to = b + Vector3.up * 0.2f;
                start = Time.time;
                duration = Mathf.Max(0.05f, seconds);
                onLand = landed;
                frame = VisualUtil.UnlitMaterial(new Color(0.85f, 0.65f, 0.25f, 1f));
                sand = VisualUtil.UnlitMaterial(new Color(0.4f, 0.8f, 1f, 0.8f));
                Part(PrimitiveType.Sphere, sand, new Vector3(0f, 0.18f, 0f), new Vector3(0.3f, 0.22f, 0.3f));
                Part(PrimitiveType.Sphere, sand, new Vector3(0f, -0.18f, 0f), new Vector3(0.3f, 0.22f, 0.3f));
                Part(PrimitiveType.Cylinder, frame, new Vector3(0f, 0.34f, 0f), new Vector3(0.36f, 0.03f, 0.36f));
                Part(PrimitiveType.Cylinder, frame, new Vector3(0f, -0.34f, 0f), new Vector3(0.36f, 0.03f, 0.36f));
                Part(PrimitiveType.Cylinder, frame, new Vector3(0.16f, 0f, 0f), new Vector3(0.03f, 0.34f, 0.03f));
                Part(PrimitiveType.Cylinder, frame, new Vector3(-0.16f, 0f, 0f), new Vector3(0.03f, 0.34f, 0.03f));
                transform.position = from;
            }

            void Part(PrimitiveType type, Material m, Vector3 local, Vector3 scale)
            {
                GameObject p = GameObject.CreatePrimitive(type);
                Destroy(p.GetComponent<Collider>());
                p.GetComponent<Renderer>().sharedMaterial = m;
                p.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                p.transform.SetParent(transform, false);
                p.transform.localPosition = local;
                p.transform.localScale = scale;
            }

            void Update()
            {
                float t = Mathf.Clamp01((Time.time - start) / duration);
                Vector3 p = Vector3.Lerp(from, to, t);
                p.y += ApexHeight * 4f * t * (1f - t);
                transform.position = p;
                transform.Rotate(0f, 0f, 400f * Time.deltaTime, Space.Self);
                if (t < 1f) return;
                onLand?.Invoke();
                Destroy(gameObject);
            }

            void OnDestroy()
            {
                if (frame != null) Destroy(frame);
                if (sand != null) Destroy(sand);
            }
        }
    }
}
