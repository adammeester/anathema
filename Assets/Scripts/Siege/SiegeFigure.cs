using System;
using UnityEngine;

namespace Anathema.Siege
{
    // The two ways of drawing the same common enemies, until one of them is chosen.
    public enum SiegeDrawing : byte
    {
        Baked,    // SiegeModels: no skeleton, so a crowd is drawn in a few goes. A fallen enemy is gone at once
        Skeletal, // SiegeMonsterVisuals: the models with their bones, which also collapse as they die
    }

    // The bodies of the common enemies: a model of the theme that is attacking (SiegeThemes), and how wide and tall it counts as.
    public static class SiegeFigure
    {
        // For development: -siegeDrawing skeletal (or SIEGE_DRAWING in the environment), and F10 in a run played on this machine
        // (SiegeGame.TestKeys). It changes only what this machine shows, so two players may each have their own.
        public static SiegeDrawing Drawing = Asked();

        static SiegeDrawing Asked()
        {
            string[] args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "-siegeDrawing");
            string asked = at >= 0 && at + 1 < args.Length ? args[at + 1] : Environment.GetEnvironmentVariable("SIEGE_DRAWING");
            return Enum.TryParse(asked, true, out SiegeDrawing drawing) ? drawing : SiegeDrawing.Baked;
        }

        // The other drawing, for everybody on the field as well.
        public static void Switch()
        {
            Drawing = Drawing == SiegeDrawing.Baked ? SiegeDrawing.Skeletal : SiegeDrawing.Baked;
            foreach (SiegeEnemy enemy in SiegeEnemy.All)
                if (enemy != null) enemy.Redraw();
        }

        // Puts the body of a common enemy on `body`. Returns its height. That and the radius are what attacks hit and what keeps
        // a crowd apart, so they go by the kind alone: no theme is easier to hit than another. `figure` is null on a dedicated
        // server, which shows nothing, and for the skeletal drawing, which leaves a SiegeMonsterAnimator on the body instead.
        public static float Build(SiegeTheme theme, SiegeEnemyKind kind, bool elite, int id, Transform body, out float radius, out string model, out string displayName, out SiegeModelHandle figure)
        {
            SiegeThemes.Look look = SiegeThemes.LookOf(theme, kind, elite, id);
            model = look.Model;
            displayName = SiegeThemes.NameOf(model);
            figure = Draw(look, elite, body);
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

        public static SiegeModelHandle Draw(SiegeThemes.Look look, bool elite, Transform body)
        {
            if (Drawing == SiegeDrawing.Baked) return SiegeModels.Show(look.Model, body, look.Size);
            SiegeMonsterVisuals.Show(look.Model, look.Size, elite, body);
            return null;
        }
    }
}
