using System.Collections.Generic;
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
    // All of them are drawn as one mesh (SiegeCanvas): a crowd strikes and falls by the dozen.
    public static class SiegeFx
    {
        struct Effect
        {
            public SiegeFxKind Kind;
            public Color Color;
            public Vector3 Position, To;
            public float Size, Seconds, Start;
        }

        static readonly List<Effect> playing = new List<Effect>();

        public static int Playing => playing.Count;
        public static int PlayingOf(SiegeFxKind kind) => playing.FindAll(e => e.Kind == kind).Count;

        public static void Play(SiegeFxKind kind, Color color, Vector3 position, float size, float seconds, Vector3 to)
        {
            if (NetGame.IsDedicated) return;
            SiegeCanvas.Ensure();
            playing.Add(new Effect { Kind = kind, Color = color, Position = position, To = to, Size = size, Seconds = Mathf.Max(0.05f, seconds), Start = Time.time });
            if (kind == SiegeFxKind.Critical) Sfx.PlayAt(Sfx.MeleeImpact, position, 0.4f, 1.45f, 1.6f);
        }

        // The moment marked ground goes off. `faint`: one of a crowd's small blows, as its mark was.
        public static void PlayStrike(HazardSpec spec, bool faint = false)
        {
            if (spec.HasRefuge && spec.Tint != HazardSpec.Channel)
            {
                PlayRuin(spec);
                return;
            }
            if (spec.Shape == HazardShape.Line)
                Play(SiegeFxKind.Beam, spec.Tint, spec.Origin + Vector3.up * 0.5f, spec.Width, 0.2f, spec.Origin + spec.Direction.normalized * spec.Length + Vector3.up * 0.5f);
            else if (spec.Shape == HazardShape.Cone)
            {
                Color tint = spec.Tint;
                if (faint) tint.a *= 0.5f;
                Play(SiegeFxKind.Ring, tint, spec.Origin + spec.Direction.normalized * spec.Length * 0.5f, spec.Length * 0.5f, 0.2f, default);
            }
            else if (spec.Shape == HazardShape.Rock)
            {
                // It breaks up: nothing is left to walk round.
                Play(SiegeFxKind.Burst, Stone, spec.Origin, spec.Length * 1.3f, 0.55f, default);
                Sfx.PlayAt(Sfx.Impact, spec.Origin, 0.4f);
                return;
            }
            else
                Play(spec.Length > SiegeMap.PlazaRadius ? SiegeFxKind.Ring : SiegeFxKind.Burst, spec.Tint, spec.Origin, spec.Length, 0.3f, default); // a burst the size of the map hides it
            if (faint && !RoomToHear(blows)) return;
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

        public static void PlayDeath(SiegeEnemy enemy)
        {
            // Whoever has a model shows by its fall that it is dead. Flying shards would hide that wherever a dozen fall together, so
            // a common one gets only a faint ring.
            if (enemy.Figure != null && !enemy.Elite && !enemy.IsBoss)
                Play(SiegeFxKind.Ring, new Color(0.7f, 0.12f, 0.1f, 0.5f), enemy.transform.position, enemy.Radius * 2.2f, 0.3f, default);
            else
                Play(SiegeFxKind.Burst, new Color(0.7f, 0.12f, 0.1f, 1f), enemy.transform.position, enemy.Radius * 3f, 0.45f, default);
            if (RoomToHear(deaths) || enemy.Weight > 0) Sfx.PlayAt(Sfx.MeleeImpact, enemy.transform.position, 0.3f);
        }

        // --- Heard ------------------------------------------------------------------------------------------------------------

        // A crowd that strikes and falls would play dozens of the same sound over each other: noise that drowns the shots and
        // slams worth hearing. This many of each start within half a second, about the length of one.
        const float HeardFor = 0.5f;
        static readonly float[] blows = new float[3], deaths = new float[4];

        static bool RoomToHear(float[] started)
        {
            for (int i = 0; i < started.Length; i++)
            {
                float since = Time.unscaledTime - started[i];
                if (started[i] > 0f && since >= 0f && since < HeardFor) continue;
                started[i] = Time.unscaledTime;
                return true;
            }
            return false;
        }

        // --- Drawn ------------------------------------------------------------------------------------------------------------

        public static void Clear() => playing.Clear();

        // `view`: the camera; null if there is none to draw for.
        public static void Draw(SiegeSheet sheet, Transform view)
        {
            for (int i = playing.Count - 1; i >= 0; i--)
                if (Time.time - playing[i].Start >= playing[i].Seconds) playing.RemoveAt(i);
            if (view == null) return;

            Vector3 ahead = view.forward;
            foreach (Effect e in playing)
            {
                float t = Mathf.Clamp01((Time.time - e.Start) / e.Seconds);
                Color c = e.Color;
                c.a *= 1f - t;
                switch (e.Kind)
                {
                    case SiegeFxKind.Ground:
                        c.a = SiegeSheet.BothSides(0.35f * Mathf.Clamp01((1f - t) * 4f));
                        sheet.Fan(e.Position + Vector3.up * 0.145f, Vector3.forward, 360f, 0f, e.Size, c);
                        break;
                    case SiegeFxKind.Beam:
                        Streak(sheet, e.Position, e.To, Mathf.Max(0.08f, e.Size) * (1f - t), ahead, c);
                        break;
                    case SiegeFxKind.Critical:
                        Star(sheet, e.Position, e.Size, t, view, c);
                        break;
                    default:
                        Ring(sheet, e.Position + Vector3.up * 0.2f, Mathf.Lerp(0.2f, e.Size, 1f - (1f - t) * (1f - t)), 0.25f * (1f - t) + 0.05f, ahead, c);
                        if (e.Kind == SiegeFxKind.Burst) Shards(sheet, e.Position, e.Size, t, ahead, c);
                        break;
                }
            }
        }

        // Its flat side is always to the camera, as a line's is.
        static void Streak(SiegeSheet sheet, Vector3 from, Vector3 to, float width, Vector3 ahead, Color32 color)
        {
            Vector3 aside = Vector3.Cross(to - from, ahead).normalized * (width * 0.5f);
            sheet.Quad(from - aside, from + aside, to + aside, to - aside, color);
        }

        static void Ring(SiegeSheet sheet, Vector3 centre, float radius, float width, Vector3 ahead, Color32 color)
        {
            int corners = Mathf.Clamp(Mathf.CeilToInt(radius * 12f), 12, 32); // a corner every half metre or closer looks round
            int first = 0;
            for (int i = 0; i < corners; i++)
            {
                float a = i * Mathf.PI * 2f / corners;
                var way = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 aside = Vector3.Cross(new Vector3(-way.z, 0f, way.x), ahead).normalized * (width * 0.5f);
                int at = sheet.Point(centre + way * radius - aside, color);
                sheet.Point(centre + way * radius + aside, color);
                if (i == 0) first = at;
                else sheet.Strip(at - 2, at);
                if (i == corners - 1) sheet.Strip(at, first);
            }
        }

        // Out at once, then it lingers and thins, so it reads as an impact among the slower rings. It is drawn in front of the
        // body it is about, which would hide most of it.
        static void Star(SiegeSheet sheet, Vector3 centre, float size, float t, Transform view, Color32 color)
        {
            const int Corners = 8;
            float r = size * Mathf.Lerp(0.5f, 1f, 1f - Mathf.Pow(1f - t, 4f)), width = 0.13f * (1f - t) + 0.02f;
            centre -= view.forward * size;
            Vector3 Corner(int i)
            {
                float a = i * Mathf.PI * 2f / Corners;
                return centre + (view.right * Mathf.Cos(a) + view.up * Mathf.Sin(a)) * (i % 2 == 0 ? r : r * 0.24f);
            }
            for (int i = 0; i < Corners; i++) Streak(sheet, Corner(i), Corner(i + 1), width, view.forward, color);
        }

        const int ShardCount = 8;
        const float ShardSize = 0.18f;

        // Little cubes thrown up and outward. Only the three sides the camera sees are drawn.
        static void Shards(SiegeSheet sheet, Vector3 centre, float size, float t, Vector3 ahead, Color color)
        {
            color.a = SiegeSheet.BothSides(color.a);
            Color32 c = color;
            const float Half = ShardSize * 0.5f;
            float x = ahead.x > 0f ? -Half : Half, z = ahead.z > 0f ? -Half : Half; // the corner nearest to the camera
            for (int i = 0; i < ShardCount; i++)
            {
                float a = (i + 0.5f) * Mathf.PI * 2f / ShardCount;
                Vector3 at = centre + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (size * 0.8f * t) + Vector3.up * (0.4f + 2.2f * t * (1f - t) * 2f);
                int corner = sheet.Point(at + new Vector3(x, Half, z), c);
                sheet.Point(at + new Vector3(-x, Half, z), c);
                sheet.Point(at + new Vector3(-x, Half, -z), c);
                sheet.Point(at + new Vector3(x, Half, -z), c);
                sheet.Point(at + new Vector3(x, -Half, z), c);
                sheet.Point(at + new Vector3(-x, -Half, z), c);
                sheet.Point(at + new Vector3(x, -Half, -z), c);
                sheet.Four(corner, corner + 1, corner + 2, corner + 3);
                sheet.Four(corner, corner + 1, corner + 5, corner + 4);
                sheet.Four(corner, corner + 3, corner + 6, corner + 4);
            }
        }
    }
}
