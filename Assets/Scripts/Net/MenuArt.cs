using System.Collections.Generic;
using UnityEngine;

namespace Anathema.Net
{
    // The menus' pictures (Resources/Menu, drawn by Tools/IconRender/generate/menu_art.mjs) and how they are cut to fit.
    //
    // Loaded once for the program and held here: every return to the menu makes a new NetGame with new styles, and a texture that
    // only a GUIStyle points at counts as unused, so the next scene load would take it away.
    public static class MenuArt
    {
        static readonly Dictionary<string, Texture2D> loaded = new Dictionary<string, Texture2D>();
        static Texture2D plain;

        // Null when there is no such picture.
        public static Texture2D Get(string name)
        {
            if (loaded.TryGetValue(name, out Texture2D texture) && texture != null) return texture;
            texture = Resources.Load<Texture2D>("Menu/" + name);
            if (texture != null) loaded[name] = texture;
            return texture;
        }

        // A button must never be invisible, so one whose picture is missing is a dark plate.
        static Texture2D Plate(string name)
        {
            Texture2D texture = Get(name);
            if (texture != null) return texture;
            if (plain == null)
            {
                plain = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
                plain.SetPixel(0, 0, new Color(0.16f, 0.15f, 0.14f, 0.95f));
                plain.Apply();
            }
            return plain;
        }

        // Dresses a style in `name`, with `name`_hover and `name`_pressed for those states. `border` is how much of each edge keeps
        // its size when the middle stretches: the corners' notch and rivet.
        public static GUIStyle Dress(GUIStyle style, string name, int border, Color text, Color lit)
        {
            style.normal.background = Plate(name);
            style.hover.background = Plate(name + "_hover");
            style.active.background = Plate(name + "_pressed");
            style.normal.textColor = text;
            style.hover.textColor = lit;
            style.active.textColor = lit;
            style.border = new RectOffset(border, border, border, border);
            return style;
        }

        // One picture whatever the pointer does.
        public static GUIStyle Still(GUIStyle style, string name, int border, Color text)
        {
            style.border = new RectOffset(border, border, border, border);
            foreach (GUIStyleState state in new[] { style.normal, style.hover, style.active, style.focused })
            {
                state.background = Plate(name);
                state.textColor = text;
            }
            return style;
        }

        public static void Draw(Rect r, string name, float brightness = 1f, float alpha = 1f)
        {
            if (Event.current.type != EventType.Repaint) return;
            Texture2D texture = Get(name);
            if (texture == null) return;
            Color old = GUI.color;
            GUI.color = new Color(old.r * brightness, old.g * brightness, old.b * brightness, old.a * alpha);
            GUI.DrawTexture(r, texture, ScaleMode.StretchToFill, true);
            GUI.color = old;
        }
    }
}
