using UnityEngine;

namespace Anathema.Upgrades
{
    // Looking at a talent tree during a match: another player's, from the Inspect button on their unit frame, or your own,
    // from the button above your health bar. Another player's shows the build they have been
    // seen playing, so between rounds an enemy's next change stays hidden. The match keeps running underneath: while it is
    // up the cursor shows, aim holds still and abilities don't fire, as with the Esc menu.
    public static class TalentInspect
    {
        static GameObject target;
        static string name, character;
        static int demoMask;
        static int buttonFrame = -10;
        static readonly TalentTreeView view = new TalentTreeView();
        static GUIStyle message, close;

        // `target` turning null (the player left) closes it.
        public static bool IsOpen => target != null;

        // The cursor is on an Inspect button, or the view is up: a click belongs to the interface.
        public static bool BlocksInput => IsOpen || Time.frameCount - buttonFrame <= 1;

        public static void PointerOverButton() => buttonFrame = Time.frameCount;

        // `shownMask` is only for the F9 demo frames, which have no player behind them.
        public static void Open(GameObject player, string playerName, string championKey, int shownMask = 0)
        {
            if (TalentTrees.For(championKey) == null) return;
            target = player;
            name = playerName;
            character = championKey;
            demoMask = shownMask;
        }

        // Your own shows what you are playing now, a build just locked in included.
        public static void OpenOwn(UpgradeState state) => Open(state.gameObject, null, state.Character);

        public static void Close() => target = null;

        static int Mask()
        {
            if (demoMask != 0) return demoMask;
            if (name != null && target.TryGetComponent(out Anathema.Net.NetPlayer net) && net.IsSpawned) return net.UpgradeMask;
            return target.TryGetComponent(out UpgradeState state) ? state.Mask : 0;
        }

        // Drawn by the local player's HUD in 1080p pixels.
        public static void Draw(float w, float h)
        {
            if (!IsOpen) return;
            TalentTree tree = TalentTrees.For(character);
            int mask = Mask();
            bool known = tree.TryParse(mask, out TalentBuild build);

            string subtitle = name == null ? (known ? "Your talents" : "You have no talents yet")
                : known ? $"{name}'s talents" : $"{name}'s talents have not been revealed yet";
            view.DrawHeader(w, h, tree, subtitle, 0.93f);
            view.Draw(w, h, character, tree, known ? build : (TalentBuild?)null, false);

            if (close == null)
            {
                close = TalentTreeView.Style(24, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
                message = TalentTreeView.Style(20, FontStyle.Normal, TextAnchor.MiddleLeft, TalentTreeView.Muted);
            }
            float x = TalentTreeView.OffsetX(w) + 175f;
            GUI.Label(new Rect(x, 990, 700, 56), "Esc to close", message);
            var r = new Rect(x + 1250, 990, 320, 56);
            view.Frame(r, r.Contains(Event.current.mousePosition) ? new Color(0.30f, 0.24f, 0.12f) : new Color(0.12f, 0.11f, 0.10f), TalentTreeView.Gold);
            GUI.Label(r, "CLOSE", close);
            view.DrawTooltip(w, h, character);
            if (GUI.Button(r, GUIContent.none, GUIStyle.none)) Close();
        }
    }
}
