using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace Anathema.Combat
{
    // Something that can snatch enemy projectiles out of the air (the Sorcerer's Kine Shield). Every machine asks the
    // catchers about its own copy of each projectile, the same way reflect domes are checked, so a shot caught on the
    // shooter's machine never sends its hit.
    public interface IProjectileCatcher
    {
        // True if `shot` (an enemy's, at its current position) is caught; it is then destroyed.
        bool TryCatch(ICatchableShot shot);
    }

    // A shot in flight that an IProjectileCatcher can snatch: plain projectiles and the Ranger's Transuranic bolt.
    public interface ICatchableShot
    {
        int OwnerTeam { get; }
        Vector3 Position { get; }
        GameObject Shooter { get; } // whoever its hit would come from (null if unknown)

        // What the shot is, in numbers a server can send to everyone (see ShotSpec).
        ShotSpec Describe();
    }

    public enum ShotKind : byte
    {
        Projectile,
        Transuranic,
    }

    // A caught shot as numbers: what it is, how it flies and what it carries. The server decides what a shield caught
    // and sends this to every machine; each relaunches it the same way (ShotSpec.Launch).
    public struct ShotSpec : INetworkSerializable
    {
        public ShotKind Kind;
        public float Damage;
        public float Speed;
        public float Range;
        public float Radius;
        public float Charge;  // Transuranic: how charged it was (0..1), for its look and sound
        public Hit Carried;   // the effects that ride on its hit (stun, root, bleed...); Damage is filled in on impact

        // Relaunches a caught shot of this kind as `thrower`'s, from `origin` along `dir`. `heldVisual` is this machine's
        // own copy of the shot's look (may be null, and is the launcher's to use or destroy). `onLanded` runs for each
        // target it lands on (only where hits are counted).
        public delegate void Launcher(ShotSpec spec, GameObject heldVisual, GameObject thrower, int team, Vector3 origin,
            Vector3 dir, System.Action<Health> onLanded);

        static readonly Dictionary<ShotKind, Launcher> Launchers = new Dictionary<ShotKind, Launcher>();

        // Kinds other than plain projectiles register how to fire themselves (Projectile is built in).
        public static void Register(ShotKind kind, Launcher launcher) => Launchers[kind] = launcher;

        public void Launch(GameObject heldVisual, GameObject thrower, int team, Vector3 origin, Vector3 dir, System.Action<Health> onLanded)
        {
            dir = dir.normalized;
            if (Kind == ShotKind.Projectile)
            {
                Projectile.Relaunch(this, heldVisual, thrower, team, origin, dir, onLanded);
                return;
            }
            if (Launchers.TryGetValue(Kind, out Launcher launcher)) launcher(this, heldVisual, thrower, team, origin, dir, onLanded);
            else if (heldVisual != null) Object.Destroy(heldVisual);
        }

        // Close enough to be the same shot (used to pair the server's word with this machine's own copy of the catch).
        public bool SameShot(ShotSpec other) =>
            Kind == other.Kind && Mathf.Abs(Damage - other.Damage) < 0.01f && Mathf.Abs(Speed - other.Speed) < 0.01f
            && Mathf.Abs(Radius - other.Radius) < 0.001f;

        // Sanity limits for a spec arriving from the network.
        public bool Plausible =>
            Damage >= 0f && Damage <= 200f && Speed > 0f && Speed <= 200f && Range > 0f && Range <= 80f
            && Radius > 0f && Radius <= 3f && Charge >= 0f && Charge <= 1f;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            byte kind = (byte)Kind;
            serializer.SerializeValue(ref kind);
            Kind = (ShotKind)kind;
            serializer.SerializeValue(ref Damage);
            serializer.SerializeValue(ref Speed);
            serializer.SerializeValue(ref Range);
            serializer.SerializeValue(ref Radius);
            serializer.SerializeValue(ref Charge);
            serializer.SerializeNetworkSerializable(ref Carried);
        }
    }

    // Copies of a shot's look for a catcher to hold: each machine keeps its own copy of the shot it saw caught, since a
    // look (meshes, materials, spinning parts) can't be sent over the network.
    public static class ShotVisual
    {
        // A copy of a shot's visual with its gameplay stripped (it flies nowhere and hits nothing) and its own materials,
        // so it outlives the original (whose materials often go with it). Trails stop drawing until Release.
        public static GameObject Copy(GameObject source)
        {
            GameObject copy = Object.Instantiate(source);
            copy.name = source.name + " (Captured)";
            foreach (MonoBehaviour b in copy.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (!(b is ICatchableShot)) continue;
                b.enabled = false;
                Object.Destroy(b);
            }

            var copies = new Dictionary<Material, Material>();
            foreach (Renderer r in copy.GetComponentsInChildren<Renderer>(true))
            {
                Material[] mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    if (!copies.TryGetValue(mats[i], out Material m)) copies[mats[i]] = m = new Material(mats[i]);
                    mats[i] = m;
                }
                r.sharedMaterials = mats;
                if (r is TrailRenderer trail)
                {
                    trail.emitting = false;
                    trail.Clear();
                }
            }
            copy.AddComponent<OwnedMaterials>().Materials = new List<Material>(copies.Values);
            return copy;
        }

        // The held copy leaves the hand to fly: trails draw again.
        public static void Release(GameObject visual, Vector3 at)
        {
            visual.transform.SetParent(null, true);
            visual.transform.position = at;
            foreach (TrailRenderer trail in visual.GetComponentsInChildren<TrailRenderer>(true))
            {
                trail.Clear();
                trail.emitting = true;
            }
        }

        // A plain glowing orb, for a machine that never saw the shot it is told was caught.
        public static GameObject StandIn(float radius)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "Captured Shot";
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.localScale = Vector3.one * Mathf.Max(0.2f, radius * 1.4f);
            Material m = VisualUtil.UnlitMaterial(new Color(0.9f, 0.95f, 1f, 1f));
            go.GetComponent<Renderer>().sharedMaterial = m;
            go.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.AddComponent<OwnedMaterials>().Materials = new List<Material> { m };
            return go;
        }

        sealed class OwnedMaterials : MonoBehaviour
        {
            [System.NonSerialized] public List<Material> Materials; // not carried into copies

            void OnDestroy()
            {
                if (Materials == null) return;
                foreach (Material m in Materials) if (m != null) Destroy(m);
            }
        }
    }

    public class Projectile : MonoBehaviour, ICatchableShot
    {
        static readonly RaycastHit[] Hits = new RaycastHit[16];

        public static readonly System.Collections.Generic.List<IProjectileCatcher> Catchers =
            new System.Collections.Generic.List<IProjectileCatcher>();

        public int OwnerTeam => ownerTeam;
        public float Damage => damage;
        public float Speed => speed;
        public float Radius => radius;
        public Vector3 Direction => direction;
        public Vector3 Position => transform.position;

        int ownerTeam;
        float damage;
        float speed;
        float radius;
        float fullRange;
        float remainingRange;
        Vector3 direction;
        GameObject owner;
        System.Action<Health> onHit;
        System.Func<Health, float> damageScale;

        // `damageScaleFor` (optional) is asked for a multiplier on the damage when the projectile reaches a target.
        public Projectile Init(GameObject ownerObject, int team, float damageAmount, float moveSpeed, float range, float hitRadius, Vector3 moveDirection, System.Action<Health> onHitCallback = null, System.Func<Health, float> damageScaleFor = null)
        {
            onHit = onHitCallback;
            damageScale = damageScaleFor;
            owner = ownerObject;
            ownerTeam = team;
            damage = damageAmount;
            speed = moveSpeed;
            fullRange = range;
            remainingRange = range;
            radius = hitRadius;
            direction = moveDirection.normalized;
            transform.rotation = Quaternion.LookRotation(direction);
            spawnPoint = transform.position;
            return this;
        }

        Vector3 spawnPoint;

        // Status effects the projectile carries (stun, bleed...). They travel with its damage as one Hit, so they only
        // land if the damage does. Build with Hit.Direct(0).With...(); the damage is filled in on impact.
        Hit riders;
        bool hasRiders;

        public Projectile WithRiders(Hit carried)
        {
            riders = carried;
            hasRiders = true;
            return this;
        }

        // Optional: allies (never the shooter) stop the projectile too, and are handed to this instead of being hit
        // (e.g. Tonic Spit heals them). Without it the projectile passes through allies.
        System.Action<Health> onAllyHit;

        public Projectile WithAllyHit(System.Action<Health> onAlly)
        {
            onAllyHit = onAlly;
            return this;
        }

        public GameObject Shooter => owner;

        public ShotSpec Describe() => new ShotSpec
        {
            Kind = ShotKind.Projectile,
            Damage = damage,
            Speed = speed,
            Range = fullRange,
            Radius = radius,
            Carried = hasRiders ? riders : Hit.Direct(0f),
        };

        // A caught projectile fired again as it was (its look, damage, speed, range, size and carried effects), now
        // `thrower`'s. Knockbacks it carries push along its new direction.
        internal static void Relaunch(ShotSpec spec, GameObject visual, GameObject thrower, int team, Vector3 origin, Vector3 dir,
            System.Action<Health> onLanded)
        {
            if (visual == null) visual = ShotVisual.StandIn(spec.Radius);
            ShotVisual.Release(visual, origin);
            Hit carried = spec.Carried;
            visual.AddComponent<Projectile>()
                  .Init(thrower, team, spec.Damage, spec.Speed, spec.Range, spec.Radius, dir, onLanded)
                  .WithRiders(carried.Redirected(dir));
        }

        // An enemy dome turns the projectile around, back to where it was fired from. It now belongs to the dome's
        // owner, so it can hit the original shooter (and no longer reports hits to the original shooter's ability).
        void TryReflect()
        {
            foreach (ReflectDome dome in ReflectDome.All)
            {
                if (dome.Team == ownerTeam || !dome.Contains(transform.position)) continue;

                Vector3 back = spawnPoint - transform.position;
                direction = back.sqrMagnitude > 0.01f ? back.normalized : -direction;
                transform.rotation = Quaternion.LookRotation(direction);
                remainingRange = Mathf.Max(remainingRange, back.magnitude + 2f);
                owner = dome.Owner;
                ownerTeam = dome.Team;
                onHit = null;
                onAllyHit = null;
                damageScale = null;
                hasRiders = false; // the shooter's effects don't come back at them
                return;
            }
        }

        void Update()
        {
            for (int i = 0; i < Catchers.Count; i++)
            {
                if (!Catchers[i].TryCatch(this)) continue;
                Destroy(gameObject);
                return;
            }
            TryReflect();
            float step = Mathf.Min(speed * Time.deltaTime, remainingRange);

            if (TryFindHit(step, out RaycastHit hit))
            {
                Health target = hit.collider.GetComponentInParent<Health>();
                float scale = target != null && damageScale != null ? damageScale(target) : 1f;
                if (target != null && target.Team == ownerTeam)
                {
                    onAllyHit?.Invoke(target);
                }
                else if (target != null)
                {
                    System.Action<Health> hitCallback = onHit; // the reflect branch above may clear it later
                    Hit strike = hasRiders ? riders : Hit.Direct(0f);
                    strike.Damage = damage * scale;
                    target.Strike(strike, owner, landed => { if (landed) hitCallback?.Invoke(target); });
                }
                else
                {
                    Sfx.Play(Sfx.Impact, 0.25f, 0.9f, 1.15f, 0.6f); // spent against a wall or pillar
                }
                Destroy(gameObject);
                return;
            }

            transform.position += direction * step;
            remainingRange -= step;
            if (remainingRange <= 0f) Destroy(gameObject);
        }

        // Nearest solid hit along this frame's step. Allies (including the shooter) and the dead are skipped;
        // anything else without Health (walls, pillars) stops the projectile.
        bool TryFindHit(float distance, out RaycastHit best)
        {
            best = default;
            int count = Physics.SphereCastNonAlloc(transform.position, radius, direction, Hits, distance, ~0, QueryTriggerInteraction.Ignore);
            float bestDistance = float.MaxValue;
            bool found = false;

            for (int i = 0; i < count; i++)
            {
                RaycastHit h = Hits[i];
                Health health = h.collider.GetComponentInParent<Health>();
                if (health != null && (health.IsDead || (health.Team == ownerTeam && (onAllyHit == null || health.gameObject == owner)))) continue;
                if (h.distance < bestDistance)
                {
                    bestDistance = h.distance;
                    best = h;
                    found = true;
                }
            }

            return found;
        }
    }
}
