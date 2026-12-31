using UnityEngine;

namespace Anathema.Siege
{
    // The bodies of the common enemies: a model of the theme that is attacking (SiegeThemes), and how wide and tall it counts as.
    public static class SiegeFigure
    {
        // Puts the body of a common enemy on `body`. Returns its height. That and the radius are what attacks hit and what keeps
        // a crowd apart, so they go by the kind alone: no theme is easier to hit than another. `figure` is null on a dedicated
        // server, which shows nothing.
        public static float Build(SiegeTheme theme, SiegeEnemyKind kind, bool elite, int id, Transform body, out float radius, out string model, out string displayName, out SiegeModelHandle figure)
        {
            SiegeThemes.Look look = SiegeThemes.LookOf(theme, kind, elite, id);
            model = look.Model;
            displayName = SiegeThemes.NameOf(model);
            figure = SiegeModels.Show(model, body, look.Size);
            switch (kind)
            {
                case SiegeEnemyKind.Marksman:
                    radius = 0.42f;
                    return 2.1f;
                case SiegeEnemyKind.Brute:
                    radius = 0.8f;
                    return 2.6f;
                default:
                    radius = 0.4f;
                    return 1.6f;
            }
        }
    }
}
