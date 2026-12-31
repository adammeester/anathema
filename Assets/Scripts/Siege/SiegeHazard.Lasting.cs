using System.Collections.Generic;
using Anathema.Combat;
using Anathema.Net;
using UnityEngine;

namespace Anathema.Siege
{
    // What the arena itself does in a boss fight: rocks that fall into their marks, the boulder one can hide behind, and marks
    // that go on after their warning. A wall of beams travels across the floor, the eye of a storm drifts, a pool stays where it
    // is. Every machine moves them by its own clock, from the same HazardSpec; only the server's copy hurts anybody.
    public partial class SiegeHazard
    {
        const float Beat = 0.5f; // seconds between two bites of the storm or a pool

        bool begun;
        float travelled, nextBeat;
        readonly HashSet<NetPlayer> passed = new HashSet<NetPlayer>(); // the wall has reached them: it strikes everyone once

        // Where it is at the moment.
        public HazardSpec Now
        {
            get
            {
                HazardSpec now = Spec;
                now.Origin += Spec.Direction.normalized * travelled;
                return now;
            }
        }

        // A pool lies within `room` of this place, or is about to.
        public static bool Fouled(Vector3 at, float room)
        {
            foreach (SiegeHazard hazard in active.Values)
                if (hazard != null && hazard.Spec.Shape == HazardShape.Pool && hazard.Spec.Contains(at, room)) return true;
            return false;
        }

        public static int Pools
        {
            get
            {
                int n = 0;
                foreach (SiegeHazard hazard in active.Values)
                    if (hazard != null && hazard.Spec.Shape == HazardShape.Pool) n++;
                return n;
            }
        }

        // Every frame once the warning is over. False when it has run its course.
        bool GoOn()
        {
            if (!begun)
            {
                begun = true;
                nextBeat = Time.time;
                if (attack != null) attack.Struck?.Invoke();
                if (owner != null) owner.AttackLanded(id);
                if (!NetGame.IsDedicated) Begins();
            }
            float gone = Time.time - start - Spec.Windup, before = travelled;
            if (Spec.Shape != HazardShape.Pool)
            {
                travelled = Mathf.Min(Spec.Length, gone * (Spec.Shape == HazardShape.Wall ? HazardSpec.WallSpeed : HazardSpec.EyeSpeed));
                Vector3 at = Now.Origin;
                at.y = Height;
                transform.position = at;
            }
            if (attack != null && SiegeGame.Current != null)
            {
                if (Spec.Shape == HazardShape.Wall) Pass(before);
                else if (Time.time >= nextBeat)
                {
                    nextBeat = Time.time + Beat;
                    Bite();
                }
            }
            return gone < Spec.Seconds;
        }

        // The wall strikes whoever it went over since the last frame. Turned aside or passed through on i-frames, it is past them.
        void Pass(float before)
        {
            const float Thick = 0.35f;
            Vector3 forward = Spec.Direction.normalized;
            GameObject source = owner != null ? owner.gameObject : SiegeGame.Current.gameObject;
            foreach (NetPlayer p in NetPlayer.All.ToArray())
            {
                if (p == null || p.Health.IsDead || passed.Contains(p) || !Spec.Contains(p.transform.position)) continue;
                float ahead = Vector3.Dot(p.transform.position - Spec.Origin, forward);
                if (ahead < before - Thick || ahead > travelled + Thick) continue;
                passed.Add(p);
                Hit hit = Hit.Direct(attack.Damage * SiegeGame.Current.EnemyDamageScale);
                if (attack.Aoe) hit = hit.AsAoe();
                if (attack.Riders != null) hit = attack.Riders(p.Health, hit);
                p.Health.Strike(hit, source, null, true);
            }
        }

        // The storm bites whoever is outside its eye, a pool whoever stands in it. Not an attack: there is nothing to counter, and
        // two pools that touch count as one.
        void Bite()
        {
            HazardSpec now = Now;
            GameObject source = owner != null ? owner.gameObject : SiegeGame.Current.gameObject;
            foreach (NetPlayer p in NetPlayer.All.ToArray())
            {
                if (p == null || p.Health.IsDead || !now.Contains(p.transform.position)) continue;
                if (Spec.Shape == HazardShape.Pool && AnotherPool(p.transform.position)) continue;
                p.Health.TakeDamage(attack.Damage * SiegeGame.Current.EnemyDamageScale, source, true, dot: true);
            }
        }

        bool AnotherPool(Vector3 at)
        {
            foreach (SiegeHazard other in active.Values)
                if (other != null && other.id < id && other.begun && other.Spec.Shape == HazardShape.Pool && other.Spec.Contains(at)) return true;
            return false;
        }

        // --- Shown on every machine -----------------------------------------------------------------------------------------------

        const float RockFalls = 0.7f, RockFrom = 15f; // seconds it can be seen falling, and from how high up
        const float LightAhead = 15f;                 // how far ahead of a wall its gap is lit: as far as the wall before it is away

        Transform rock, shade, ahead;
        float landsAt;
        bool landed;
        Material shadeMaterial, beamMaterial, postMaterial;
        Mesh aheadMesh, shadeMesh;
        readonly List<LineRenderer> beams = new List<LineRenderer>();
        LineRenderer drift;
        float nextBolt; // the next flash of the storm, or bubble in a pool

        void BuildArena()
        {
            switch (Spec.Shape)
            {
                case HazardShape.Rock:
                    landsAt = start + Spec.Windup;
                    rock = BuildRock(Spec.Length * 0.8f);
                    // Its shadow, sharper the closer it is.
                    shadeMaterial = VisualUtil.UnlitMaterial(new Color(0f, 0f, 0f, 0f), 2998);
                    shadeMesh = BuildMesh(HazardSpec.Circle(default, Spec.Length * 0.6f, 0f));
                    shade = Layer("Shadow", shadeMaterial, shadeMesh, 0.02f);
                    break;
                case HazardShape.Lee:
                    landsAt = start + RockFalls;
                    rock = BuildRock(Spec.Width * 0.62f);
                    break;
                case HazardShape.Wall:
                    beamMaterial = VisualUtil.UnlitMaterial(new Color(1f, 0.32f, 0.2f, 0.9f), 3000);
                    clearMaterial = VisualUtil.UnlitMaterial(new Color(HazardSpec.Clear.r, HazardSpec.Clear.g, HazardSpec.Clear.b, 0.2f), 2994);
                    postMaterial = VisualUtil.UnlitMaterial(HazardSpec.Clear, 3001);
                    aheadMesh = BuildMesh(HazardSpec.Line(default, Vector3.forward, 1f, Spec.Width, 0f));
                    ahead = Layer("Gap", clearMaterial, aheadMesh, 0.02f);
                    foreach (float side in new[] { -1f, 1f })
                    {
                        Transform post = SiegeBody.Part(transform, PrimitiveType.Cylinder, HazardSpec.Clear, new Vector3(Spec.Width * 0.5f * side, 1f, 0f), new Vector3(0.22f, 1f, 0.22f));
                        post.GetComponent<Renderer>().sharedMaterial = postMaterial;
                    }
                    break;
                case HazardShape.Pool:
                    postMaterial = VisualUtil.UnlitMaterial(Color.clear, 2998); // its rim, once it has landed
                    aheadMesh = BuildMesh(HazardSpec.Ring(default, Spec.Length - 0.2f, Spec.Length, 0f));
                    Layer("Rim", postMaterial, aheadMesh, 0.03f);
                    break;
                case HazardShape.Eye:
                    // Where it is going.
                    postMaterial = VisualUtil.UnlitMaterial(new Color(HazardSpec.Clear.r, HazardSpec.Clear.g, HazardSpec.Clear.b, 0.45f), 2998);
                    drift = Streak(postMaterial, 0.35f);
                    drift.SetPosition(0, Spec.Origin + Vector3.up * 0.2f);
                    drift.SetPosition(1, Spec.Origin + Spec.Direction.normalized * Spec.Length + Vector3.up * 0.2f);
                    break;
            }
        }

        // A few lumps of stone, turned differently each time.
        Transform BuildRock(float size)
        {
            var root = new GameObject("Rock").transform;
            root.SetParent(transform, false);
            var turn = new System.Random(id);
            Color stone = SiegeFx.Stone;
            Vector3 Any() => new Vector3((float)turn.NextDouble(), (float)turn.NextDouble(), (float)turn.NextDouble());
            SiegeBody.Part(root, PrimitiveType.Sphere, stone * 0.8f, Vector3.up * size * 0.4f, Vector3.one * size, Any() * 360f);
            for (int i = 0; i < 4; i++)
                SiegeBody.Part(root, PrimitiveType.Cube, stone * (0.65f + 0.12f * i), Vector3.up * size * 0.45f + (Any() - Vector3.one * 0.5f) * size * 0.6f, Vector3.one * size * (0.5f + 0.08f * i), Any() * 360f);
            root.localPosition = Vector3.up * RockFrom;
            root.gameObject.SetActive(false);
            return root;
        }

        LineRenderer Streak(Material material, float width)
        {
            var go = new GameObject("Beam");
            go.transform.SetParent(transform, false);
            var line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = material;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.positionCount = 2;
            line.widthMultiplier = width;
            return line;
        }

        // `t`: 0 to 1 through the warning, and 1 from then on.
        void ShowArena(float t)
        {
            if (NetGame.IsDedicated) return;
            if (rock != null) Fall();
            switch (Spec.Shape)
            {
                case HazardShape.Rock: shadeMaterial.color = new Color(0f, 0f, 0f, 0.65f * t * t); break;
                case HazardShape.Wall: DrawWall(t); break;
                case HazardShape.Pool:
                    if (t < 1f) break;
                    // Dark with a red rim, so it isn't taken for a blow about to land. It simmers, and dries up over its last second.
                    float left = Mathf.Clamp01(start + Spec.Windup + Spec.Seconds - Time.time);
                    baseMaterial.color = Color.clear;
                    fillMaterial.color = new Color(0.3f, 0.03f, 0.07f, (0.72f + 0.08f * Mathf.Sin(Time.time * 4f + id)) * left);
                    postMaterial.color = new Color(Spec.Tint.r, Spec.Tint.g, Spec.Tint.b, 0.85f * left);
                    if (Time.time < nextBolt || left < 1f) break;
                    nextBolt = Time.time + 0.3f;
                    Vector3 bubble = Spec.Origin + Quaternion.Euler(0f, Random.value * 360f, 0f) * Vector3.forward * (Random.value * (Spec.Length - 0.6f));
                    SiegeFx.Play(SiegeFxKind.Ring, Spec.Tint, bubble, 0.4f, 0.4f, default);
                    break;
                case HazardShape.Eye:
                    if (t >= 1f) Lightning();
                    break;
            }
        }

        void Fall()
        {
            float left = (landsAt - Time.time) / RockFalls;
            if (left > 1f || landed) return;
            rock.gameObject.SetActive(true);
            float down = 1f - Mathf.Clamp01(left);
            rock.localPosition = Vector3.up * (RockFrom * (1f - down * down));
            if (left > 0f) return;
            landed = true;
            if (Spec.Shape != HazardShape.Lee) return; // the strike itself shows the landing
            SiegeFx.Play(SiegeFxKind.Burst, SiegeFx.Stone, Spec.Origin, 2.5f, 0.5f, default);
            Sfx.PlayAt(Sfx.HammerSmash, Spec.Origin, 0.6f);
            CameraRig.TopDownCamera.Shake(0.2f, 0.25f);
        }

        // Beams from the gap to the edge of the floor on both sides, one above the other, and light on the floor ahead of the gap.
        void DrawWall(float t)
        {
            float width = t < 1f ? 0.06f + 0.05f * Mathf.PingPong(Time.time * 8f, 1f) : 0.3f;
            Vector3 middle = Now.Origin, right = Vector3.Cross(Vector3.up, Spec.Direction.normalized);
            int used = 0;
            foreach (float side in new[] { -1f, 1f })
            {
                const float Step = 0.75f;
                float from = -1f; // where the stretch of floor being followed begins; there can be several, lanes among them
                for (float off = Spec.Width * 0.5f; ; off += Step)
                {
                    bool floor = off <= HazardSpec.WallSpan && SiegeMap.Inside(middle + right * (off * side));
                    if (floor && from < 0f) from = off;
                    if (!floor && from >= 0f)
                    {
                        float to = off - Step * 0.5f;
                        for (int i = 0; i < 3; i++, used++)
                        {
                            if (used == beams.Count) beams.Add(Streak(beamMaterial, 0.3f));
                            LineRenderer beam = beams[used];
                            beam.enabled = true;
                            beam.widthMultiplier = width;
                            Vector3 up = Vector3.up * (0.25f + 0.65f * i);
                            beam.SetPosition(0, middle + right * (from * side) + up);
                            beam.SetPosition(1, middle + right * (to * side) + up);
                        }
                        from = -1f;
                    }
                    if (off > HazardSpec.WallSpan) break;
                }
            }
            for (int i = used; i < beams.Count; i++) beams[i].enabled = false;
            ahead.localScale = new Vector3(1f, 1f, Mathf.Max(0.01f, Mathf.Min(LightAhead * t, Spec.Length - travelled)));
        }

        void Begins()
        {
            switch (Spec.Shape)
            {
                case HazardShape.Wall:
                    Sfx.PlayAt(Sfx.ElectricBeam, Spec.Origin, 0.5f);
                    break;
                case HazardShape.Eye:
                    Sfx.PlayAt(Sfx.ElectricShock, Spec.Origin, 0.7f);
                    CameraRig.TopDownCamera.Shake(0.2f, 0.4f);
                    break;
                case HazardShape.Pool:
                    SiegeFx.Play(SiegeFxKind.Burst, Spec.Tint, Spec.Origin, Spec.Length, 0.4f, default);
                    Sfx.PlayAt(Sfx.DiseaseBurst, Spec.Origin, 0.35f);
                    break;
            }
        }

        // Bolts all around the eye. Only for show: the storm hurts everywhere outside it alike.
        void Lightning()
        {
            if (Time.time < nextBolt) return;
            nextBolt = Time.time + 0.12f;
            Vector3 at = Now.Origin + Quaternion.Euler(0f, Random.value * 360f, 0f) * Vector3.forward * (Spec.Width + 1f + Random.value * 12f);
            if (!SiegeMap.Inside(at)) return;
            SiegeFx.Play(SiegeFxKind.Beam, Storm, at + new Vector3(1.5f, 12f, 0f), 0.22f, 0.25f, at);
            SiegeFx.Play(SiegeFxKind.Ring, Storm, at, 1.4f, 0.25f, default);
        }

        static readonly Color Storm = new Color(0.75f, 0.8f, 1f);

        void DropArena()
        {
            foreach (Material material in new[] { shadeMaterial, beamMaterial, postMaterial }) if (material != null) Destroy(material);
            foreach (Mesh shape in new[] { aheadMesh, shadeMesh }) if (shape != null) Destroy(shape);
        }
    }
}
