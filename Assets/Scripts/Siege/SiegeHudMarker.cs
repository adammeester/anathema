using Anathema.Combat;
using UnityEngine;

namespace Anathema.Siege
{
    // The spot to hold during a hold-ground wave: a ring on the floor at the exact radius that counts, and a brighter arc on
    // it that closes as the hold fills. Every machine draws its own from the run's state, so nothing is sent for it.
    public class SiegeHudMarker : MonoBehaviour
    {
        const int Points = 64;
        const float Height = 0.18f; // just above the floor, under everyone's feet

        static readonly Color RingColor = new Color(0.35f, 0.75f, 1f, 0.55f);
        static readonly Color ArcColor = new Color(0.75f, 0.95f, 1f, 1f);

        SiegeGame game;
        LineRenderer ring, arc;
        Material ringMaterial, arcMaterial;

        // Parented to the run, so it goes when the run does.
        public static void Attach(SiegeGame game)
        {
            var go = new GameObject("Siege Hold Marker");
            go.transform.SetParent(game.transform, false);
            go.AddComponent<SiegeHudMarker>().Build(game);
        }

        void Build(SiegeGame run)
        {
            game = run;
            ringMaterial = VisualUtil.UnlitMaterial(RingColor, 3000);
            arcMaterial = VisualUtil.UnlitMaterial(ArcColor, 3001);
            ring = Line("Ring", ringMaterial, 0.14f);
            ring.loop = true;
            ring.positionCount = Points;
            for (int i = 0; i < Points; i++) ring.SetPosition(i, OnRing(i));
            arc = Line("Progress", arcMaterial, 0.3f);
            Show(false);
        }

        LineRenderer Line(string lineName, Material material, float width)
        {
            var go = new GameObject(lineName);
            go.transform.SetParent(transform, false);
            var line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = material;
            line.widthMultiplier = width;
            line.useWorldSpace = false;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return line;
        }

        static Vector3 OnRing(int point)
        {
            float a = point * Mathf.PI * 2f / Points;
            return new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * SiegeTuning.HoldRadius;
        }

        void Show(bool on)
        {
            ring.enabled = on;
            arc.enabled = on;
        }

        void Update()
        {
            bool on = game != null && game.HoldActive;
            Show(on);
            if (!on) return;

            transform.position = game.HoldPoint + Vector3.up * Height;
            int filled = Mathf.RoundToInt(Mathf.Clamp01(game.HoldProgress) * Points);
            arc.positionCount = filled > 0 ? filled + 1 : 0;
            for (int i = 0; i < arc.positionCount; i++) arc.SetPosition(i, OnRing(i));
            Color c = RingColor;
            c.a = 0.4f + 0.25f * Mathf.Sin(Time.time * 4f);
            ringMaterial.color = c;
        }

        void OnDestroy()
        {
            if (ringMaterial != null) Destroy(ringMaterial);
            if (arcMaterial != null) Destroy(arcMaterial);
        }
    }
}
