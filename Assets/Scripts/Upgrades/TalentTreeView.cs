using System.Collections.Generic;
using UnityEngine;

namespace Anathema.Upgrades
{
    // Draws a talent tree: row 1's cards, the talents each opens beneath it, then the two shared rows, joined by lines with
    // the chosen build lit in the champion's colour. Everything that shows a tree uses this: the talent screen, the
    // talent library and Inspect.
    //
    // OnGUI, in 1080p pixels (the caller sets GUI.matrix), laid out 1920 wide and centred on whatever width there is.
    public sealed class TalentTreeView
    {
        public static readonly Color Gold = new Color(0.86f, 0.70f, 0.30f);
        public static readonly Color DarkGold = new Color(0.45f, 0.34f, 0.12f);
        public static readonly Color Muted = new Color(0.75f, 0.70f, 0.65f);
        static readonly Color CardFill = new Color(0.055f, 0.055f, 0.075f, 1f);
        static readonly Color LineColor = new Color(0.35f, 0.28f, 0.15f);

        const float Left = 175f, CardW = 500f, Step = 535f;
        const float Row1Y = 150f, Row1H = 142f, Row2Y = 352f, Row2H = 218f, Row3Y = 632f, Row4Y = 822f, RowH = 132f;

        Texture2D pixel;
        GUIStyle title, nameLeft, nameCentre, body, bodyCentre, tipName, tipBody, buttonText, field, fieldHint;
        readonly Dictionary<string, Texture2D> icons = new Dictionary<string, Texture2D>();

        Talent hovered;
        Rect hoveredRect;

        // The card the player clicked this event, and which row it is in (0-3). `Root` is its branch for rows 0 and 1.
        public struct Click
        {
            public bool Any;
            public int Row, Root, Index;
        }

        void Build()
        {
            if (pixel != null) return;
            pixel = new Texture2D(1, 1);
            pixel.SetPixel(0, 0, Color.white);
            pixel.Apply();

            title = Style(46, FontStyle.Bold, TextAnchor.MiddleLeft, Gold);
            nameLeft = Style(23, FontStyle.Bold, TextAnchor.LowerLeft, Color.white, true);
            nameCentre = Style(20, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white, true);
            body = Style(18, FontStyle.Normal, TextAnchor.UpperLeft, new Color(0.86f, 0.84f, 0.79f), true);
            bodyCentre = new GUIStyle(body) { fontSize = 16, alignment = TextAnchor.UpperCenter };
            tipName = Style(22, FontStyle.Bold, TextAnchor.UpperLeft, Color.white, true);
            tipBody = new GUIStyle(body);
        }

        public static GUIStyle Style(int size, FontStyle font, TextAnchor anchor, Color color, bool wrap = false)
        {
            var style = new GUIStyle(GUI.skin.label) { fontSize = size, fontStyle = font, alignment = anchor, wordWrap = wrap };
            style.normal.textColor = color;
            style.hover.textColor = color;
            return style;
        }

        public void Fill(Rect r, Color c)
        {
            Build();
            Color old = GUI.color;
            GUI.color = new Color(c.r, c.g, c.b, c.a * old.a);
            GUI.DrawTexture(r, pixel);
            GUI.color = old;
        }

        public void Frame(Rect r, Color fill, Color border, float thickness = 2f)
        {
            Fill(r, border);
            Fill(new Rect(r.x + thickness, r.y + thickness, r.width - thickness * 2f, r.height - thickness * 2f), fill);
        }

        public static float OffsetX(float w) => (w - 1920f) * 0.5f;

        // The backdrop, title and line under it.
        public void DrawHeader(float w, float h, TalentTree tree, string subtitle, float backdrop)
        {
            Build();
            Fill(new Rect(0, 0, w, h), new Color(0.035f, 0.035f, 0.045f, backdrop));
            float x = OffsetX(w) + Left;
            GUI.Label(new Rect(x, 22, 900, 60), tree.Title, title);
            GUI.Label(new Rect(x, 84, 900, 34), subtitle, Style(21, FontStyle.Normal, TextAnchor.MiddleLeft, Muted));
        }

        public Texture2D Icon(string character, string icon)
        {
            string path = icon[0] == '@' ? "TalentIcons/" + icon.Substring(1) : $"AbilityIcons/{character}/{icon}";
            if (!icons.TryGetValue(path, out Texture2D tex)) icons[path] = tex = Resources.Load<Texture2D>(path);
            return tex;
        }

        // The shared drawings have a rim of their own; ability icons get one here so a row looks alike.
        void DrawIcon(Rect r, string character, string icon)
        {
            Texture2D tex = Icon(character, icon);
            if (tex == null) return;
            GUI.DrawTexture(r, tex, ScaleMode.ScaleToFit, true);
            Texture2D ring = icon[0] == '@' ? null : Icon(character, "@ring");
            if (ring != null) GUI.DrawTexture(r, ring, ScaleMode.ScaleToFit, true);
        }

        // A screen narrower than 16:10 (or so) shrinks to fit rather than run off the sides. Changes `w` to the width to lay
        // out in; the caller puts GUI.matrix back to `outer` afterwards.
        public void BeginFit(ref float w, float h, Matrix4x4 outer)
        {
            float fit = Mathf.Min(1f, w / 1620f);
            if (fit >= 1f) return;
            GUI.matrix = outer * Matrix4x4.TRS(new Vector3(0f, h * (1f - fit) * 0.5f, 0f), Quaternion.identity, new Vector3(fit, fit, 1f));
            w /= fit;
            Fill(new Rect(0f, -h, w, h * 3f), new Color(0.035f, 0.035f, 0.045f, 1f));
        }

        // A button in this screen's style. `accent` marks the main action.
        public bool Button(Rect r, string text, bool enabled = true, Color? accent = null, int size = 20)
        {
            Build();
            if (buttonText == null) buttonText = Style(20, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
            bool hover = enabled && GUI.enabled && r.Contains(Event.current.mousePosition);
            var dark = new Color(0.05f, 0.05f, 0.07f);
            Color fill = accent.HasValue && enabled ? Color.Lerp(dark, accent.Value, hover ? 0.55f : 0.38f)
                : hover ? new Color(0.30f, 0.24f, 0.12f) : dark;
            Frame(r, fill, !enabled ? new Color(0.25f, 0.2f, 0.1f) : accent ?? (hover ? Gold : DarkGold));
            buttonText.fontSize = size;
            buttonText.normal.textColor = buttonText.hover.textColor = enabled ? Color.white : new Color(0.42f, 0.40f, 0.37f);
            GUI.Label(r, text, buttonText);
            return enabled && GUI.Button(r, GUIContent.none, GUIStyle.none);
        }

        // A white symbol from TalentIcons ("load", "check") in `color`.
        public void Symbol(Rect r, string symbol, Color color)
        {
            Texture2D tex = Icon(null, "@" + symbol);
            if (tex == null) return;
            Color old = GUI.color;
            GUI.color = new Color(color.r, color.g, color.b, color.a * old.a);
            GUI.DrawTexture(r, tex, ScaleMode.ScaleToFit, true);
            GUI.color = old;
        }

        public bool SymbolButton(Rect r, string symbol)
        {
            bool clicked = Button(r, "");
            Symbol(new Rect(r.x + 9f, r.y + 9f, r.width - 18f, r.height - 18f), symbol, Color.white);
            return clicked;
        }

        // `hint` shows while the field is empty.
        public string TextField(Rect r, string control, string text, int maxLength, string hint)
        {
            Build();
            if (field == null)
            {
                field = new GUIStyle(GUI.skin.textField) { fontSize = 20, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(12, 12, 0, 0) };
                field.normal.background = field.hover.background = field.focused.background = null;
                field.normal.textColor = field.hover.textColor = field.focused.textColor = Color.white;
                fieldHint = Style(19, FontStyle.Italic, TextAnchor.MiddleLeft, new Color(0.55f, 0.52f, 0.48f));
            }
            Frame(r, new Color(0.02f, 0.02f, 0.03f), GUI.GetNameOfFocusedControl() == control ? Gold : DarkGold);
            if (string.IsNullOrEmpty(text)) GUI.Label(new Rect(r.x + 12f, r.y, r.width - 16f, r.height), hint, fieldHint);
            GUI.SetNextControlName(control);
            return GUI.TextField(r, text, maxLength, field);
        }

        // The build after clicking a card, with every row free. `lastTalent` keeps the talent last chosen on each branch, so
        // looking at another weapon doesn't lose it.
        public static TalentBuild Apply(TalentBuild build, Click click, int[] lastTalent)
        {
            switch (click.Row)
            {
                case 0:
                    if (click.Root == build.Root) return build;
                    build.Root = click.Root;
                    build.Talent = lastTalent[click.Root];
                    break;
                case 1: build.Root = click.Root; build.Talent = click.Index; break;
                case 2: build.Row3 = click.Index; break;
                default: build.Row4 = click.Index; break;
            }
            lastTalent[build.Root] = build.Talent;
            return build;
        }

        // The tree itself. `build` lights one card per row; without one (a build not seen yet, or a plain overview) nothing
        // is lit and every branch shows at full strength. `interactive` makes the cards clickable.
        public Click Draw(float w, float h, string character, TalentTree tree, TalentBuild? build, bool interactive)
        {
            Build();
            hovered = null;
            var click = new Click();
            float ox = OffsetX(w) + Left;
            int roots = tree.Roots.Length;
            // Champions with two weapons get two wider columns; the shared rows always have three.
            float rootW = roots == 2 ? 767f : CardW, rootStep = roots == 2 ? 803f : Step;
            float middle = ox + Step + CardW * 0.5f;

            DrawLines(tree, build, ox, rootW, rootStep, middle);

            for (int r = 0; r < roots; r++)
            {
                TalentRoot root = tree.Roots[r];
                float x = ox + r * rootStep;
                bool open = !build.HasValue || build.Value.Root == r;
                bool rootOn = build.HasValue && build.Value.Root == r;
                if (WideCard(new Rect(x, Row1Y, rootW, Row1H), character, tree, root, rootOn, interactive))
                    click = new Click { Any = true, Row = 0, Root = r };

                float tw = rootW / root.Talents.Length;
                for (int t = 0; t < root.Talents.Length; t++)
                {
                    bool on = rootOn && build.Value.Talent == t;
                    Color old = GUI.color;
                    if (!open) GUI.color = new Color(1f, 1f, 1f, 0.38f);
                    bool clicked = TallCard(new Rect(x + tw * t + 4f, Row2Y, tw - 8f, Row2H), character, tree, root.Talents[t], on, interactive && open);
                    GUI.color = old;
                    if (clicked) click = new Click { Any = true, Row = 1, Root = r, Index = t };
                }
            }

            for (int i = 0; i < tree.Row3.Length; i++)
                if (WideCard(new Rect(ox + i * Step, Row3Y, CardW, RowH), character, tree, tree.Row3[i], build.HasValue && build.Value.Row3 == i, interactive))
                    click = new Click { Any = true, Row = 2, Index = i };
            for (int i = 0; i < tree.Row4.Length; i++)
                if (WideCard(new Rect(ox + i * Step, Row4Y, CardW, RowH), character, tree, tree.Row4[i], build.HasValue && build.Value.Row4 == i, interactive))
                    click = new Click { Any = true, Row = 3, Index = i };

            return click;
        }

        // Dim lines first, then the chosen path over them.
        void DrawLines(TalentTree tree, TalentBuild? build, float ox, float rootW, float rootStep, float middle)
        {
            float Shared(int i) => ox + i * Step + CardW * 0.5f;
            float RootX(int r) => ox + r * rootStep + rootW * 0.5f;
            float TalentX(int r, int t) => ox + r * rootStep + rootW / tree.Roots[r].Talents.Length * (t + 0.5f);
            const float Branch = 322f, Join = 600f, Between = 790f;

            for (int pass = 0; pass < 2; pass++)
            {
                bool lit = pass == 1;
                if (lit && !build.HasValue) break;
                Color c = lit ? tree.Accent : LineColor;
                float th = lit ? 5f : 3f;

                for (int r = 0; r < tree.Roots.Length; r++)
                {
                    if (lit && r != build.Value.Root) continue;
                    V(RootX(r), Row1Y + Row1H, Branch, th, c);
                    for (int t = 0; t < tree.Roots[r].Talents.Length; t++)
                    {
                        if (lit && t != build.Value.Talent) continue;
                        float tx = TalentX(r, t);
                        H(RootX(r), tx, Branch, th, c);
                        V(tx, Branch, Row2Y, th, c);
                        V(tx, Row2Y + Row2H, Join, th, c);
                        H(tx, lit ? Shared(build.Value.Row3) : middle, Join, th, c);
                    }
                }
                for (int i = 0; i < tree.Row3.Length; i++)
                {
                    if (lit && i != build.Value.Row3) continue;
                    if (!lit) H(middle, Shared(i), Join, th, c);
                    V(Shared(i), Join, Row3Y, th, c);
                    V(Shared(i), Row3Y + RowH, Between, th, c);
                }
                for (int i = 0; i < tree.Row4.Length; i++)
                {
                    if (lit && i != build.Value.Row4) continue;
                    H(lit ? Shared(build.Value.Row3) : middle, Shared(i), Between, th, c);
                    V(Shared(i), Between, Row4Y, th, c);
                }
            }
        }

        void H(float x0, float x1, float y, float th, Color c) =>
            Fill(new Rect(Mathf.Min(x0, x1) - th * 0.5f, y - th * 0.5f, Mathf.Abs(x1 - x0) + th, th), c);

        void V(float x, float y0, float y1, float th, Color c) => Fill(new Rect(x - th * 0.5f, y0, th, y1 - y0), c);

        bool CardFrame(Rect r, TalentTree tree, Talent talent, bool on, bool interactive)
        {
            bool hover = r.Contains(Event.current.mousePosition);
            if (hover) { hovered = talent; hoveredRect = r; }
            Color accent = tree.Accent;
            Color border = on ? accent : interactive && hover ? Gold : DarkGold;
            Color fill = on ? Color.Lerp(CardFill, accent, 0.20f) : interactive && hover ? Color.Lerp(CardFill, Color.white, 0.07f) : CardFill;
            fill.a = 1f;
            if (on) Fill(new Rect(r.x - 5f, r.y - 5f, r.width + 10f, r.height + 10f), new Color(accent.r, accent.g, accent.b, 0.22f));
            Frame(r, fill, border, on ? 3f : 2f);
            return interactive && GUI.Button(r, GUIContent.none, GUIStyle.none);
        }

        // Icon on the left, name over text: rows 1, 3 and 4.
        bool WideCard(Rect r, string character, TalentTree tree, Talent talent, bool on, bool interactive)
        {
            bool clicked = CardFrame(r, tree, talent, on, interactive);
            float d = r.height - 34f;
            DrawIcon(new Rect(r.x + 16f, r.y + 17f, d, d), character, talent.Icon);
            float tx = r.x + d + 32f, tw = r.width - d - 46f;
            GUI.Label(new Rect(tx, r.y + 8f, tw, 40f), talent.Name, nameLeft);
            GUI.Label(new Rect(tx, r.y + 50f, tw, r.height - 54f), talent.Text, body);
            return clicked;
        }

        // Icon on top, everything centred: row 2.
        bool TallCard(Rect r, string character, TalentTree tree, Talent talent, bool on, bool interactive)
        {
            bool clicked = CardFrame(r, tree, talent, on, interactive);
            const float D = 78f;
            DrawIcon(new Rect(r.center.x - D * 0.5f, r.y + 10f, D, D), character, talent.Icon);
            nameCentre.fontSize = r.width < 200f ? 17 : 20;
            bodyCentre.fontSize = r.width < 200f ? 15 : 17;
            GUI.Label(new Rect(r.x + 4f, r.y + 90f, r.width - 8f, 44f), talent.Name, nameCentre);
            GUI.Label(new Rect(r.x + 7f, r.y + 134f, r.width - 14f, r.height - 136f), talent.Text, bodyCentre);
            return clicked;
        }

        // The full description of the card under the cursor, where it says more than the card. Call last, so it is on top.
        public void DrawTooltip(float w, float h, string character)
        {
            if (hovered == null) return;
            UpgradeDef[] all = UpgradeCatalog.For(character);
            UpgradeDef def = all != null ? System.Array.Find(all, d => d.Bit == hovered.Bit) : null;
            if (def == null || def.Description.Length <= hovered.Text.Length + 12) return;

            const float TipW = 440f, Pad = 14f;
            float textH = tipBody.CalcHeight(new GUIContent(def.Description), TipW - Pad * 2f);
            float nameH = tipName.CalcHeight(new GUIContent(def.Name), TipW - Pad * 2f);
            float tipH = nameH + textH + Pad * 2f + 6f;
            var tip = new Rect(hoveredRect.center.x - TipW * 0.5f, hoveredRect.yMax + 8f, TipW, tipH);
            if (tip.yMax > h - 10f) tip.y = hoveredRect.y - tipH - 8f;
            tip.x = Mathf.Clamp(tip.x, 10f, w - TipW - 10f);
            Frame(tip, new Color(0.04f, 0.05f, 0.08f, 1f), Gold);
            GUI.Label(new Rect(tip.x + Pad, tip.y + Pad, TipW - Pad * 2f, nameH), def.Name, tipName);
            GUI.Label(new Rect(tip.x + Pad, tip.y + Pad + nameH + 6f, TipW - Pad * 2f, textH), def.Description, tipBody);
        }

        // A build as a row of small icons (the header's player boxes).
        public void DrawBuildIcons(Rect r, string character, TalentTree tree, TalentBuild build)
        {
            float x = r.x;
            foreach (Talent t in tree.Cards(build))
            {
                DrawIcon(new Rect(x, r.y, r.height, r.height), character, t.Icon);
                x += r.height + 5f;
            }
        }
    }
}
