using Anathema.Combat;
using UnityEngine;

namespace Anathema.Siege
{
    // The health bars of Siege's enemies, bosses aside (theirs is at the top of the screen), as one mesh. Combat.HealthBar is made
    // for a handful of champions: a dozen objects each, and divided into chunks of health nobody counts in a crowd.
    public static class SiegeBars
    {
        // A champion's bar for whoever is worth aiming at; a strip as wide as its body for one of the crowd.
        const float Wide = 1.6f, Thick = 0.16f, Border = 0.03f;
        const float SmallWide = 0.8f, SmallThick = 0.09f, SmallBorder = 0.02f;

        static readonly Color32 Gold = new Color(0.86f, 0.70f, 0.30f), Red = new Color(0.9f, 0.2f, 0.2f), Empty = new Color(0f, 0f, 0f, 0.6f);

        static float[] depths = new float[128];
        static SiegeEnemy[] shown = new SiegeEnemy[128];

        // How many were drawn last.
        public static int Count { get; private set; }

        static bool OfTheCrowd(SiegeEnemy e) => (e.Kind == SiegeEnemyKind.Swarmer || e.Kind == SiegeEnemyKind.Straggler) && !e.Elite;

        // A duel's opponent has its bar at the top of the screen as a boss does, and the giant can't be hurt.
        static bool WithoutBar(SiegeEnemy e) => e.IsBoss || SiegeEventEnemies.Is(e.Kind) && e.Kind != SiegeEnemyKind.Straggler;

        // The share of health its bar shows, or -1 for no bar: an unhurt swarmer has none, there is nothing to tell about it.
        public static float Share(SiegeEnemy e)
        {
            if (e == null || WithoutBar(e) || e.Health.IsDead) return -1f;
            float share = e.Health.Normalized;
            return share >= 1f && OfTheCrowd(e) ? -1f : Mathf.Clamp01(share);
        }

        // `view`: the camera; null if there is none to draw for.
        public static void Draw(SiegeSheet sheet, Transform view)
        {
            int count = 0;
            if (view != null)
                foreach (SiegeEnemy e in SiegeEnemy.All)
                {
                    if (Share(e) < 0f) continue;
                    if (count == shown.Length)
                    {
                        System.Array.Resize(ref shown, count * 2);
                        System.Array.Resize(ref depths, count * 2);
                    }
                    depths[count] = -Vector3.Dot(e.transform.position, view.forward);
                    shown[count++] = e;
                }
            for (int i = count; i < Count; i++) shown[i] = null; // holds on to nobody who is gone
            Count = count;
            if (count == 0) return;

            System.Array.Sort(depths, shown, 0, count); // the furthest first, so that a nearer one lies on top
            Vector3 right = view.right, up = view.up;
            for (int i = 0; i < count; i++)
            {
                SiegeEnemy e = shown[i];
                bool small = OfTheCrowd(e);
                float wide = small ? SmallWide : Wide, thick = small ? SmallThick : Thick, border = small ? SmallBorder : Border;
                Vector3 left = e.transform.position + Vector3.up * e.BarHeight - right * (wide * 0.5f) - up * (thick * 0.5f);
                Box(sheet, left - (right + up) * border, right * (wide + border * 2f), up * (thick + border * 2f), Empty);
                if (!small)
                {
                    Box(sheet, left - (right + up) * border, right * (wide + border * 2f), up * border, Gold);
                    Box(sheet, left + up * thick - right * border, right * (wide + border * 2f), up * border, Gold);
                    Box(sheet, left - right * border, right * border, up * thick, Gold);
                    Box(sheet, left + right * wide, right * border, up * thick, Gold);
                }
                Box(sheet, left, right * (wide * Share(e)), up * thick, Red);
            }
        }

        static void Box(SiegeSheet sheet, Vector3 corner, Vector3 wide, Vector3 high, Color32 color) =>
            sheet.Quad(corner, corner + high, corner + high + wide, corner + wide, color);
    }
}
