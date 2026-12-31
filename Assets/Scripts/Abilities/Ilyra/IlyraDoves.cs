using System.Collections.Generic;
using Anathema.Combat;
using UnityEngine;

namespace Anathema.Abilities.Ilyra
{
    // Each Vesper dove keeps its own wingbeat phase. The loaned root still follows the original
    // trajectory so no animation can move the point where a dive hits.
    // The flock doubles as Vesper Flight's charge display: only as many birds circle as there are charges ready. Dove
    // Strike borrows a circling bird (Take) and flies it at the target itself, then hands it back (Return); the bird
    // stays hidden until its charge comes back, then pops back into the circle.
    public class IlyraDoves : MonoBehaviour
    {
        public const int Count = 3;
        const float FollowSharpness = 4f;
        const float PopTime = 0.25f;
        const float BirdScale = 0.85f;

        class Bird
        {
            public Transform Root;
            public GameObject Visual;
            public Renderer[] Skins;
            public float Angle;
            public float Speed;
            public float Radius;
            public float Height;
            public float Phase;
            public bool Busy;   // being flown by Vesper Flight
            public bool Shown;  // circling (a charge is ready for it)
            public float ShownAt;
        }

        readonly List<Bird> birds = new List<Bird>();
        AnimationClip flight;
        Transform flock;
        Vector3 centre;
        Health health;
        VesperFlight strike;
        readonly List<(Material slot, bool heart)> luminous = new List<(Material, bool)>();
        float lastCharge = -1f;
        MaterialPropertyBlock gold;
        Faith faith;

        public static IlyraDoves Ensure(GameObject character)
        {
            var doves = character.GetComponent<IlyraDoves>();
            if (doves == null) doves = character.AddComponent<IlyraDoves>();
            return doves;
        }

        void Awake()
        {
            health = GetComponent<Health>();
            strike = GetComponent<VesperFlight>();
            // Not parented to the character, so the flock can lag behind her as she moves.
            flock = new GameObject("Ilyra Doves").transform;
            centre = transform.position;

            const string path = "HeroEffects/VesperDove";
            var asset = Resources.Load<GameObject>(path);
            foreach (var take in Resources.LoadAll<AnimationClip>(path))
                if (take.name.EndsWith("Flight", System.StringComparison.OrdinalIgnoreCase)) flight = take;

            gold = new MaterialPropertyBlock();
            gold.SetColor("_Color", new Color(1f, 0.75f, 0.12f));
            gold.SetColor("_EmissionColor", new Color(2f, 0.85f, 0.1f));
            var model = transform.Find("Model");
            if (model != null) LightSeams(model);

            for (int i = 0; i < Count; i++)
            {
                var b = new Bird
                {
                    Angle = i * 360f / Count,
                    Speed = 55f + 12f * i,
                    Radius = 0.9f + 0.25f * (i % 2),
                    Height = 2.05f + 0.2f * i,
                    Phase = i * 1.7f,
                    Shown = true
                };
                b.Root = new GameObject("Dove").transform;
                b.Root.SetParent(flock, false);
                b.Root.localScale = Vector3.one * BirdScale;

                b.Visual = Instantiate(asset, b.Root, false);
                Anathema.Player.ArenaIdle.Prepare(b.Visual);
                // Body.up points along the bird's beak. Preserve the asset's imported axis correction.
                Transform body = Anathema.Player.ArenaRig.Find(b.Visual.transform, "Body");
                if (body != null)
                {
                    Vector3 beak = Vector3.ProjectOnPlane(body.up, Vector3.up);
                    if (beak.sqrMagnitude > 0.01f)
                        b.Visual.transform.rotation = Quaternion.Inverse(Quaternion.LookRotation(beak)) * b.Visual.transform.rotation;
                }
                b.Skins = b.Visual.GetComponentsInChildren<Renderer>();
                LightSeams(b.Visual.transform);
                birds.Add(b);
            }
        }

        // Lends a circling bird to Vesper Flight, which moves it from now on. Returns -1 (and null) if none is circling.
        public Transform Take(out int id)
        {
            for (int i = 0; i < birds.Count; i++)
            {
                Bird b = birds[i];
                if (b.Busy || !b.Shown || !b.Root.gameObject.activeSelf) continue;
                b.Busy = true;
                id = i;
                return b.Root;
            }

            id = -1;
            return null;
        }

        // Turns a borrowed bird gold (Vesper Flight's EX) or back to white.
        public void SetGolden(int id, bool golden)
        {
            if (id < 0 || id >= birds.Count) return;
            foreach (Renderer r in birds[id].Skins)
                if (r != null) r.SetPropertyBlock(golden ? gold : null);
        }

        // The bird is back from its strike: it hides until its charge is ready again.
        public void Return(int id)
        {
            if (id < 0 || id >= birds.Count) return;
            SetGolden(id, false);
            Bird b = birds[id];
            b.Busy = false;
            b.Shown = false;
            b.Root.gameObject.SetActive(false);
        }

        // Per-player materials keep the ruby and gold seams independent between two healers.
        void LightSeams(Transform root)
        {
            foreach (var skin in root.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var slots = skin.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                {
                    var source = slots[i];
                    if (source == null || !source.HasProperty("_EmissionColor")) continue;
                    if (!source.name.StartsWith("Charge") && !source.name.StartsWith("Heartfire")) continue;
                    var material = new Material(source);
                    material.EnableKeyword("_EMISSION");
                    luminous.Add((material, source.name.StartsWith("Heartfire")));
                    slots[i] = material;
                }
                skin.sharedMaterials = slots;
            }
        }

        // Shows as many idle birds as there are charges ready (all of them without Vesper Flight, none before it is learned).
        void UpdateVisibility()
        {
            // A bird in flight has already spent its charge, so the ready count is exactly how many idle birds circle.
            int want = strike == null ? Count : strike.RunLocked ? 0 : strike.ChargesReady;
            int shown = 0;
            foreach (Bird b in birds)
            {
                if (b.Busy) continue;
                bool show = shown < want;
                if (show) shown++;
                if (show && !b.Shown) b.ShownAt = Time.time;
                b.Shown = show;
                if (b.Root.gameObject.activeSelf != show) b.Root.gameObject.SetActive(show);
            }
        }

        void LateUpdate()
        {
            if (flock == null) return;
            bool alive = health == null || !health.IsDead;
            if (flock.gameObject.activeSelf != alive)
            {
                flock.gameObject.SetActive(alive);
                centre = transform.position; // reappear around her, not where she died
            }
            if (!alive) return;

            UpdateVisibility();
            centre = Vector3.Lerp(centre, transform.position, 1f - Mathf.Exp(-FollowSharpness * Time.deltaTime));
            float t = Time.time;

            if (faith == null) faith = GetComponent<Faith>();
            float charge = faith != null ? (faith.Stacks + faith.NextStackProgress) / faith.MaxStacks : 0f;
            if (charge != lastCharge)
            {
                lastCharge = charge;
                foreach (var (slot, heart) in luminous)
                {
                    Color glow = heart
                        ? new Color(1f, 0.02f, 0.06f) * (0.55f + charge * 2f)
                        : new Color(1f, 0.6f, 0.13f) * (0.18f + charge * 2f);
                    slot.SetColor("_EmissionColor", glow);
                }
            }

            foreach (Bird b in birds)
            {
                if (!b.Root.gameObject.activeSelf) continue;

                if (!b.Busy)
                {
                    b.Angle += b.Speed * Time.deltaTime;
                    float a = b.Angle * Mathf.Deg2Rad;
                    float r = b.Radius + 0.12f * Mathf.Sin(t * 0.9f + b.Phase);
                    Vector3 offset = new Vector3(Mathf.Cos(a) * r, b.Height + 0.15f * Mathf.Sin(t * 1.6f + b.Phase), Mathf.Sin(a) * r);
                    // Facing along the circle (counter-clockwise when seen from above), banked into the turn.
                    Vector3 tangent = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a));
                    b.Root.SetPositionAndRotation(centre + offset, Quaternion.LookRotation(tangent) * Quaternion.Euler(0f, 0f, 18f));
                    // A bird whose charge just came back pops in.
                    float pop = Mathf.Clamp01((t - b.ShownAt) / PopTime);
                    b.Root.localScale = Vector3.one * (BirdScale * Mathf.SmoothStep(0f, 1f, pop));
                }

                if (flight != null && flight.length > 0f)
                {
                    var visual = b.Visual.transform;
                    visual.GetLocalPositionAndRotation(out var position, out var rotation);
                    flight.SampleAnimation(b.Visual, Mathf.Repeat(t + b.Phase, flight.length));
                    visual.SetLocalPositionAndRotation(position, rotation);
                }
            }
        }

        void OnDestroy()
        {
            if (flock != null) Destroy(flock.gameObject);
            foreach (var seam in luminous)
                if (seam.slot != null) Destroy(seam.slot);
        }
    }
}
