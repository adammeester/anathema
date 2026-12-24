#if UNITY_EDITOR || DEVELOPMENT_BUILD
using UnityEngine;

namespace Anathema.Upgrades
{
    // Offline testing aid (editor and development builds only; never present online). Press F1 in the training arena
    // to open it:
    //   - "Talent tree" opens the real talent screen, with the whole build open to change;
    //   - click any talent to turn it on or off on its own, tree or no tree (weapons and paths replace each other);
    //   - "Clear all" goes back to the base kit.
    // Fight the training dummies to try them. F6/F7/F8 are shortcuts for the Berserker's two weapons and clear.
    // Added by UpgradeState.
    public class UpgradeTestPanel : MonoBehaviour
    {
        UpgradeState state;
        readonly TalentScreen talents = new TalentScreen();
        bool open;
        Texture2D pixel;
        GUIStyle header, row, rowOn, button, hint;

        void Awake()
        {
            state = GetComponent<UpgradeState>();
        }

        // True while this panel or its talent screen is up, so the cursor stays visible for clicking it.
        public static bool Showing { get; private set; }

        void OnDestroy() => Showing = false;

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.Escape)) talents.CloseMenu();
            if (Input.GetKeyDown(KeyCode.F1)) open = !open;
            Showing = !Anathema.Net.NetGame.Online && (open || talents.IsOpen);
            if (Input.GetKeyDown(KeyCode.F2)) Anathema.Net.OfflinePrep.Begin(gameObject);
        }

        void Build()
        {
            if (pixel != null) return;
            pixel = new Texture2D(1, 1);
            pixel.SetPixel(0, 0, Color.white);
            pixel.Apply();

            header = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold };
            header.normal.textColor = new Color(0.86f, 0.70f, 0.30f);
            hint = new GUIStyle(GUI.skin.label) { fontSize = 15, wordWrap = true };
            hint.normal.textColor = new Color(0.8f, 0.8f, 0.8f);
            row = new GUIStyle(GUI.skin.button) { fontSize = 16, alignment = TextAnchor.MiddleLeft };
            rowOn = new GUIStyle(row) { fontStyle = FontStyle.Bold };
            rowOn.normal.textColor = Color.white;
            rowOn.hover.textColor = Color.white;
            button = new GUIStyle(GUI.skin.button) { fontSize = 18, fontStyle = FontStyle.Bold };
        }

        void OnGUI()
        {
            if (state == null || Anathema.Net.NetGame.Online) return;
            Build();

            float scale = Screen.height / 1080f;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float w = Screen.width / scale, h = 1080f;

            // The offline prep phase draws its own screens (including the picker).
            if (Anathema.Net.OfflinePrep.Active)
            {
                GUI.matrix = Matrix4x4.identity;
                return;
            }

            if (talents.IsOpen)
            {
                if (talents.Draw(w, h, "Choose one talent from each row", -1f, null, "Confirm")) state.SetMask(talents.LockIn());
                GUI.matrix = Matrix4x4.identity;
                return;
            }

            if (!open)
            {
                GUI.Label(new Rect(20, 16, 520, 26), "F1: upgrade test panel   F2: restart round into prep", hint);
                GUI.matrix = Matrix4x4.identity;
                return;
            }

            UpgradeDef[] all = UpgradeCatalog.For(state.Character);
            if (all == null)
            {
                GUI.matrix = Matrix4x4.identity;
                return;
            }

            const float rowH = 30f;
            var panel = new Rect(20, 16, 640, 200 + (all.Length + 1) / 2 * (rowH + 4f) + 60f);
            Color old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.8f);
            GUI.DrawTexture(panel, pixel);
            GUI.color = old;

            GUI.Label(new Rect(panel.x + 14, panel.y + 8, panel.width - 28, 28), "UPGRADE TEST  (F1 to close)", header);
            GUI.Label(new Rect(panel.x + 14, panel.y + 38, panel.width - 28, 54),
                "Click to toggle a talent on its own, then hit the dummies. Weapons and paths replace each other. 'Talent tree' opens the real screen.", hint);

            float y = panel.y + 96;
            if (GUI.Button(new Rect(panel.x + 14, y, panel.width - 28, 36), "Restart round into PREP  (F2)", button))
                Anathema.Net.OfflinePrep.Begin(gameObject);
            y += 42;
            if (GUI.Button(new Rect(panel.x + 14, y, 222, 34), "Talent tree", button)) talents.Open(state.Character, state.Mask, true);
            if (GUI.Button(new Rect(panel.x + 248, y, 208, 34), "Clear all", button)) state.ResetAll();
            y += 46;

            for (int i = 0; i < all.Length; i++)
            {
                UpgradeDef def = all[i];
                bool on = state.Has(def.Bit);
                Color tint = def.Accent;
                GUIStyle style = on ? rowOn : row;

                Color previous = GUI.backgroundColor;
                GUI.backgroundColor = on ? tint : new Color(0.25f, 0.25f, 0.28f);
                string label = (on ? "[x] " : "[  ] ") + def.CategoryName.Substring(0, 3) + "  " + def.Name;
                if (GUI.Button(new Rect(panel.x + 14 + (i % 2) * (panel.width * 0.5f - 10f), y, panel.width * 0.5f - 18f, rowH), new GUIContent(label, def.Description), style))
                    state.DebugToggle(def.Bit);
                GUI.backgroundColor = previous;
                if (i % 2 == 1 || i == all.Length - 1) y += rowH + 4f;
            }

            // Description of the row under the mouse.
            string tip = GUI.tooltip;
            if (!string.IsNullOrEmpty(tip))
                GUI.Label(new Rect(panel.x + 14, y + 4, panel.width - 28, 70), tip, hint);

            GUI.matrix = Matrix4x4.identity;
        }
    }
}
#endif
