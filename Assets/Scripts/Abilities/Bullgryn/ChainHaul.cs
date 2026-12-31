using Anathema.Combat;
using UnityEngine;

namespace Anathema.Abilities.Bullgryn
{
    // E: Chain Haul. After a short wind-up he hurls a hooked chain along his aim. The first character it reaches is
    // dragged to him: an enemy takes a little damage and is hauled in front of him; an ally takes none and is hauled to
    // him out of trouble. Walls stop the chain. C during the wind-up cancels it.
    public class ChainHaul : Ability, IChainHookOwner
    {
        [SerializeField] float windup = 0.3f;
        [SerializeField] float range = 9f;
        [SerializeField] float speed = 30f;
        [SerializeField] float hookRadius = 0.45f;
        [SerializeField] float damage = 6f;
        [SerializeField] float stopDistance = 1.5f;     // hauled characters end up this far from him
        [SerializeField] float haulSpeed = 16f;         // metres per second of the drag
        [SerializeField] float energyPerHit = 10f;

        // Bosses take 0.35 of any control (SiegeEnemy), so this is about a third of a second.
        public const float BossStun = 1f;

        Energy energy;

        public override string DisplayName => "Chain Haul";
        public override string KeyLabel => "E";

        protected override float WindupDuration => windup;
        protected override Color WindupColor => BullgrynKit.Steel;

        void Reset()
        {
            cooldown = 12f;
        }

        protected override void Awake()
        {
            base.Awake();
            energy = GetComponent<Energy>();
        }

        protected override bool IsTriggered()
        {
            if (!Input.GetKeyDown(KeyCode.E) || BullgrynKit.Busy(gameObject)) return false;
            return !(TryGetComponent(out BullCharge charge) && charge.IsCharging);
        }

        protected override void Activate()
        {
            Vector3 aim = IsReplica && Health.Net != null ? Health.Net.ReplicaAimPoint - transform.position : Aim.AimDirection;
            Vector3 dir = BullgrynKit.FlatAim(aim, transform);
            Sfx.PlayAt(Sfx.AxeToss, transform.position, 0.4f, 0.7f, 0.8f, 0.5f);
            ChainHook.Throw(this, transform.position + Vector3.up * 1.3f + dir * 0.8f, dir, range, speed, hookRadius, ChainHook.Look.Hook);
        }

        protected override void Cancel()
        {
        }

        // Anyone stops the hook: enemies are hauled in, allies hauled out of trouble.
        public bool Catches(Health target) => true;

        public void OnMissed()
        {
        }

        // The hook reached a character. Every copy draws the haul; only the owner's machine acts on it.
        public float OnHooked(Health target)
        {
            Vector3 to = transform.position - target.transform.position;
            to.y = 0f;
            float pull = Mathf.Max(0f, to.magnitude - stopDistance);
            float seconds = Mathf.Max(0.1f, pull / haulSpeed);
            if (IsReplica) return seconds;
            // Get Behind Me: a teammate he reaches is shielded, even one already at his side.
            if (target.Team == Health.Team && BullgrynUpgrade.Has(gameObject, BullgrynUpgrade.GetBehindMe))
                Barrier.Grant(target.gameObject, BullgrynUpgrade.GetBehindMeBarrier, BullgrynUpgrade.GetBehindMeSeconds,
                    BullgrynUpgrade.GetBehindMeBarrier, gameObject);
            if (pull <= 0.05f) return seconds;

            Vector3 dir = to.normalized;
            if (target.Team == Health.Team)
            {
                BullgrynKit.HaulAlly(target.gameObject, dir, pull, seconds, gameObject);
                return seconds;
            }

            Hit hit = Hit.Direct(damage).WithKnockback(dir, pull, seconds);
            // A Siege boss can't be hauled: the jerk of the chain stuns it instead, which also stops what it is doing.
            if (BullgrynKit.IsSiegeBoss(target)) hit = Hit.Direct(damage).WithStun(BossStun);
            target.Strike(hit, gameObject, landed =>
            {
                if (!landed) return;
                if (energy != null) energy.Gain(energyPerHit);
                if (BullgrynUpgrade.Has(gameObject, BullgrynUpgrade.GoodCatch)) ReduceCooldown(BullgrynUpgrade.GoodCatchRefund);
                HitMarkerSound.Play();
            });
            return seconds;
        }
    }

    // Whatever throws a ChainHook: the Bullgryn's Chain Haul, the Ork Nob's Klaw.
    public interface IChainHookOwner
    {
        Transform transform { get; }
        GameObject gameObject { get; }
        // Whether the hook stops on this character (anyone else it passes through).
        bool Catches(Health target);
        // The hook reached a character it catches; returns how long the reel back in takes. Called on every copy.
        float OnHooked(Health target);
        // The hook came back empty (scenery or out of range). Called on every copy.
        void OnMissed();
    }

    // The flying hook and its chain back to the thrower's hand. Flies straight until it reaches a character the owner
    // catches (never the thrower, never the dead) or solid scenery or runs out of range, then reels back in (with whoever
    // it caught).
    public class ChainHook : MonoBehaviour
    {
        public enum Look { Hook, Klaw }

        IChainHookOwner owner;
        MonoBehaviour ownerBehaviour; // for Unity's destroyed-object check, which an interface reference skips
        Vector3 dir;
        float remaining, speed, radius;
        // Another player's hook starts as far along as it really is on this machine (see Projectile's catch-up).
        float catchUp;
        Health caught;
        float reelEnd, reelStart;
        bool reeling;
        LineRenderer chain;
        Transform hand;
        readonly System.Collections.Generic.List<Material> materials = new System.Collections.Generic.List<Material>();

        public static ChainHook Throw(IChainHookOwner owner, Vector3 from, Vector3 dir, float range, float speed, float radius, Look look)
        {
            var hook = new GameObject(look == Look.Klaw ? "Power Klaw" : "Chain Hook");
            hook.transform.position = from;
            hook.transform.rotation = Quaternion.LookRotation(dir);
            var h = hook.AddComponent<ChainHook>();
            h.owner = owner;
            h.ownerBehaviour = owner as MonoBehaviour;
            h.dir = dir;
            h.remaining = range;
            h.speed = speed;
            h.radius = radius;
            h.catchUp = Anathema.Net.NetPlayer.ReplayLagOf(owner.gameObject);

            string handBone;
            if (look == Look.Klaw)
            {
                // The front of his klaw (Art/ork_nob.py): the blue-black slab, two hooked talons curling down over a short
                // jaw, and the brass knuckle on top. Set back, so the talons close around whoever it catches.
                Color slab = new Color(0.13f, 0.14f, 0.21f, 1f), iron = new Color(0.36f, 0.35f, 0.33f, 1f);
                Color steel = new Color(0.62f, 0.62f, 0.62f, 1f), brass = new Color(0.62f, 0.45f, 0.16f, 1f);
                h.Part(PrimitiveType.Cube, slab, new Vector3(0f, 0f, -0.4f), new Vector3(0.6f, 0.6f, 0.6f), Quaternion.identity);
                h.Part(PrimitiveType.Cube, brass, new Vector3(0f, 0.36f, -0.16f), new Vector3(0.22f, 0.18f, 0.14f), Quaternion.identity);
                foreach (float x in new[] { -0.18f, 0.18f })
                {
                    h.Part(PrimitiveType.Cube, iron, new Vector3(x, 0.22f, 0.08f), new Vector3(0.2f, 0.24f, 0.45f), Quaternion.identity);
                    h.Part(PrimitiveType.Cube, iron, new Vector3(x, 0.12f, 0.42f), new Vector3(0.16f, 0.2f, 0.42f), Quaternion.Euler(35f, 0f, 0f));
                    h.Part(PrimitiveType.Cube, steel, new Vector3(x, -0.15f, 0.61f), new Vector3(0.1f, 0.12f, 0.4f), Quaternion.Euler(75f, 0f, 0f));
                }
                h.Part(PrimitiveType.Cube, iron, new Vector3(0f, -0.4f, -0.08f), new Vector3(0.26f, 0.2f, 0.5f), Quaternion.Euler(10f, 0f, 0f));
                h.Part(PrimitiveType.Cube, steel, new Vector3(0f, -0.38f, 0.27f), new Vector3(0.16f, 0.12f, 0.34f), Quaternion.Euler(-40f, 0f, 0f));
                h.chain = BullgrynKit.NewLine(hook.transform, new Color(0.35f, 0.34f, 0.32f, 1f), 0.09f, 2, false);
                handBone = "Hand_L";
            }
            else
            {
                h.Part(PrimitiveType.Cube, new Color(0.55f, 0.57f, 0.6f, 1f), Vector3.zero, new Vector3(0.3f, 0.12f, 0.4f), Quaternion.identity);
                h.chain = BullgrynKit.NewLine(hook.transform, new Color(0.45f, 0.47f, 0.5f, 1f), 0.07f, 2, false);
                handBone = "Hand_R";
            }

            Transform model = owner.transform.Find("Model");
            if (model != null)
                foreach (Transform t in model.GetComponentsInChildren<Transform>(true))
                    if (t.name == handBone) { h.hand = t; break; }
            return h;
        }

        void Part(PrimitiveType shape, Color color, Vector3 localPosition, Vector3 scale, Quaternion localRotation)
        {
            GameObject part = GameObject.CreatePrimitive(shape);
            Destroy(part.GetComponent<Collider>());
            part.transform.SetParent(transform, false);
            part.transform.localPosition = localPosition;
            part.transform.localRotation = localRotation;
            part.transform.localScale = scale;
            Material material = VisualUtil.UnlitMaterial(color);
            materials.Add(material);
            part.GetComponent<Renderer>().sharedMaterial = material;
        }

        Vector3 HandPosition => hand != null ? hand.position : owner.transform.position + Vector3.up * 1.3f;

        void Update()
        {
            if (ownerBehaviour == null)
            {
                Destroy(gameObject);
                return;
            }

            if (!reeling) Fly();
            else Reel();

            if (this == null || chain == null) return;
            chain.SetPosition(0, HandPosition);
            chain.SetPosition(1, transform.position);
        }

        void Fly()
        {
            float step = Mathf.Min(speed * (Time.deltaTime + catchUp), remaining);
            catchUp = 0f;
            if (FindHit(step, out RaycastHit hit, out Health target))
            {
                transform.position = hit.point;
                if (target != null)
                {
                    caught = target;
                    StartReel(owner.OnHooked(target));
                    Sfx.PlayAt(Sfx.ChainswordImpact, transform.position, 0.35f, 0.8f, 0.9f, 0.3f);
                }
                else Missed();
                return;
            }
            transform.position += dir * step;
            remaining -= step;
            if (remaining <= 0f) Missed();
        }

        void Missed()
        {
            owner.OnMissed();
            StartReel(0.2f);
        }

        void StartReel(float seconds)
        {
            reeling = true;
            reelStart = Time.time;
            reelEnd = Time.time + seconds;
        }

        void Reel()
        {
            if (caught != null)
                transform.position = caught.transform.position + Vector3.up * 1.2f;
            else
            {
                float t = Mathf.Clamp01((Time.time - reelStart) / Mathf.Max(0.01f, reelEnd - reelStart));
                transform.position = Vector3.Lerp(transform.position, HandPosition, t);
            }
            if (Time.time >= reelEnd) Destroy(gameObject);
        }

        bool FindHit(float step, out RaycastHit best, out Health target)
        {
            best = default;
            target = null;
            float bestDistance = float.MaxValue;
            bool found = false;
            foreach (RaycastHit h in Physics.SphereCastAll(transform.position, radius, dir, step, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.transform.IsChildOf(owner.transform)) continue;
                Health health = h.collider.GetComponentInParent<Health>();
                if (health != null && (health.IsDead || health.Structure || !owner.Catches(health))) continue;
                if (h.distance >= bestDistance) continue;
                bestDistance = h.distance;
                best = h;
                target = health;
                found = true;
            }
            return found;
        }

        void OnDestroy()
        {
            foreach (Material m in materials) if (m != null) Destroy(m);
            if (chain != null) Destroy(chain.sharedMaterial);
        }
    }
}
