using Anathema.Combat;
using Anathema.Net;
using UnityEngine;

namespace Anathema.Siege
{
    public enum SiegeFxKind : byte
    {
        Ring,   // a shockwave spreading to Size
        Burst,  // a ring plus flying shards
        Beam,   // a streak from Position to To, Size wide
        Ground, // a disc of Size left on the floor for Seconds
        Critical, // a four-pointed star that faces the camera, Size to its points
    }

    // Shared placeholder effects. The server calls SiegeGame.Fx, which plays one here and on every other machine.
    public static class SiegeFx
    {
        public static void Play(SiegeFxKind kind, Color color, Vector3 position, float size, float seconds, Vector3 to)
        {
            if (NetGame.IsDedicated) return;
            var go = new GameObject("Siege Fx " + kind);
            go.transform.position = position;
            go.AddComponent<Runner>().Begin(kind, color, size, Mathf.Max(0.05f, seconds), to);
            if (kind == SiegeFxKind.Critical) Sfx.PlayAt(Sfx.MeleeImpact, position, 0.4f, 1.45f, 1.6f);
        }

        // The moment marked ground goes off.
        public static void PlayStrike(HazardSpec spec)
        {
            if (spec.HasRefuge)
            {
                PlayRuin(spec);
                return;
            }
            if (spec.Shape == HazardShape.Line)
                Play(SiegeFxKind.Beam, spec.Tint, spec.Origin + Vector3.up * 0.5f, spec.Width, 0.2f, spec.Origin + spec.Direction.normalized * spec.Length + Vector3.up * 0.5f);
            else if (spec.Shape == HazardShape.Cone)
                Play(SiegeFxKind.Ring, spec.Tint, spec.Origin + spec.Direction.normalized * spec.Length * 0.5f, spec.Length * 0.5f, 0.2f, default);
            else if (spec.Shape == HazardShape.Rock)
            {
                // It breaks up: nothing is left to walk round.
                Play(SiegeFxKind.Burst, Stone, spec.Origin, spec.Length * 1.3f, 0.55f, default);
                Sfx.PlayAt(Sfx.Impact, spec.Origin, 0.4f);
                return;
            }
            else
                Play(spec.Length > SiegeMap.PlazaRadius ? SiegeFxKind.Ring : SiegeFxKind.Burst, spec.Tint, spec.Origin, spec.Length, 0.3f, default); // a burst the size of the map hides it
            bool big = spec.Length > 3f;
            Sfx.PlayAt(big ? Sfx.HammerSmash : Sfx.MeleeSlash, spec.Origin, big ? 0.5f : 0.25f);
        }

        public static readonly Color Stone = new Color(0.5f, 0.44f, 0.38f);

        // The whole arena at once: the floor bursts everywhere around the clear ground, spiralling out from it.
        static void PlayRuin(HazardSpec spec)
        {
            const int Bursts = 40;
            for (int i = 0; i < Bursts; i++)
            {
                Vector3 at = spec.Origin + Quaternion.Euler(0f, i * 137.5f, 0f) * Vector3.forward * (3f * Mathf.Sqrt(i + 0.5f));
                if (spec.Contains(at, 0f) && SiegeMap.Inside(at)) Play(SiegeFxKind.Burst, spec.Tint, at, 2.4f, 0.5f, default);
            }
            Play(SiegeFxKind.Ring, spec.Tint, spec.Origin, spec.Length, 0.5f, default);
            Sfx.PlayAt(Sfx.HammerSmash, spec.Origin, 0.9f);
            CameraRig.TopDownCamera.Shake(0.35f, 0.5f);
        }

        sealed class Runner : MonoBehaviour
        {
            SiegeFxKind kind;
            Color color;
            float size, seconds, start;
            LineRenderer line;
            Material material;
            Transform disc;
            Transform[] shards;

            public void Begin(SiegeFxKind fxKind, Color fxColor, float fxSize, float fxSeconds, Vector3 to)
            {
                kind = fxKind;
                color = fxColor;
                size = fxSize;
                seconds = fxSeconds;
                start = Time.time;
                material = VisualUtil.UnlitMaterial(color, 3000);

                if (kind == SiegeFxKind.Ground)
                {
                    disc = Primitive(PrimitiveType.Cylinder);
                    disc.localPosition = Vector3.up * 0.14f;
                    disc.localScale = new Vector3(size * 2f, 0.005f, size * 2f);
                }
                else
                {
                    line = gameObject.AddComponent<LineRenderer>();
                    line.sharedMaterial = material;
                    line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    if (kind == SiegeFxKind.Beam)
                    {
                        line.positionCount = 2;
                        line.SetPosition(0, transform.position);
                        line.SetPosition(1, to);
                    }
                    else
                    {
                        line.useWorldSpace = false;
                        line.loop = true;
                        line.positionCount = kind == SiegeFxKind.Critical ? 8 : 32;
                    }
                }
                if (kind == SiegeFxKind.Burst)
                {
                    shards = new Transform[8];
                    for (int i = 0; i < shards.Length; i++)
                    {
                        shards[i] = Primitive(PrimitiveType.Cube);
                        shards[i].localScale = Vector3.one * 0.18f;
                    }
                }
                // In front of the body it is about, which would hide most of it.
                if (kind == SiegeFxKind.Critical && Camera.main != null) transform.position -= Camera.main.transform.forward * size;
                Tick(0f);
            }

            Transform Primitive(PrimitiveType shape)
            {
                Transform t = SiegeBody.Part(transform, shape, color, Vector3.zero, Vector3.one);
                var r = t.GetComponent<Renderer>();
                r.sharedMaterial = material;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                return t;
            }

            void Update()
            {
                float t = (Time.time - start) / seconds;
                if (t >= 1f) Destroy(gameObject);
                else Tick(t);
            }

            void Tick(float t)
            {
                Color c = color;
                c.a = kind == SiegeFxKind.Ground ? 0.35f * Mathf.Clamp01((1f - t) * 4f) : color.a * (1f - t);
                material.color = c;
                if (kind == SiegeFxKind.Beam) line.widthMultiplier = Mathf.Max(0.08f, size) * (1f - t);
                else if (kind == SiegeFxKind.Critical) Star(t);
                else if (line != null)
                {
                    float r = Mathf.Lerp(0.2f, size, 1f - (1f - t) * (1f - t));
                    line.widthMultiplier = 0.25f * (1f - t) + 0.05f;
                    for (int i = 0; i < line.positionCount; i++)
                    {
                        float a = i * Mathf.PI * 2f / line.positionCount;
                        line.SetPosition(i, new Vector3(Mathf.Cos(a) * r, 0.2f, Mathf.Sin(a) * r));
                    }
                }
                if (shards == null) return;
                for (int i = 0; i < shards.Length; i++)
                {
                    float a = (i + 0.5f) * Mathf.PI * 2f / shards.Length;
                    shards[i].localPosition = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (size * 0.8f * t) + Vector3.up * (0.4f + 2.2f * t * (1f - t) * 2f);
                }
            }

            // Out at once, then it lingers and thins, so it reads as an impact among the slower rings.
            void Star(float t)
            {
                if (Camera.main != null) transform.rotation = Camera.main.transform.rotation;
                float r = size * Mathf.Lerp(0.5f, 1f, 1f - Mathf.Pow(1f - t, 4f));
                line.widthMultiplier = 0.13f * (1f - t) + 0.02f;
                for (int i = 0; i < line.positionCount; i++)
                {
                    float a = i * Mathf.PI * 2f / line.positionCount, reach = i % 2 == 0 ? r : r * 0.24f;
                    line.SetPosition(i, new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * reach);
                }
            }

            void OnDestroy()
            {
                if (material != null) Destroy(material);
            }
        }
    }
}
