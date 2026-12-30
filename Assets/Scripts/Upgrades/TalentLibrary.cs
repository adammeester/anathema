using System;
using System.Collections.Generic;
using UnityEngine;

namespace Anathema.Upgrades
{
    // Every champion's talent tree outside a match, and the player's presets for it. Opened from the menus' Arena page, and
    // from champion select on the champion chosen there.
    //
    // It edits a draft. With a preset selected the draft is that preset's, and nothing is written until Save; moving away
    // from unsaved changes asks first. With none selected the tree can be tried out freely and saved as a new preset.
    public sealed class TalentLibrary
    {
        readonly TalentTreeView view = new TalentTreeView();
        readonly HashSet<string> portraits = new HashSet<string>(); // rendered so far
        string character;
        TalentTree tree;
        TalentBuild draft;
        int[] lastTalent;
        string name = "";
        int picked;             // the build on screen when the preset was selected
        int selected = -1;      // index in this champion's presets, -1 = none
        bool confirmDelete;
        string question;        // unsaved changes: what they belong to, while `proceed` waits for an answer
        Action proceed;
        GUIStyle hint, chipName;

        public bool IsOpen => tree != null;
        public string Character => character;
        public int Selected => selected;
        public int DraftMask => tree != null ? tree.ToMask(draft) : 0;
        public string DraftName { get => name; set => name = value ?? ""; }
        public bool AskingToSave => proceed != null;

        // Null (or an unknown champion) opens on the first one.
        public void Open(string championKey = null)
        {
            if (TalentTrees.For(championKey) == null)
                foreach (string key in Champions()) { championKey = key; break; }
            proceed = null;
            Show(championKey);
        }

        public void Close()
        {
            tree = null;
            proceed = null;
            GUIUtility.keyboardControl = 0;
        }

        // Whether leaving the selected preset now would lose something.
        public bool Dirty
        {
            get
            {
                if (tree == null || selected < 0) return false;
                TalentPresets.Preset p = TalentPresets.For(character)[selected];
                string clean = TalentPresets.CleanName(name);
                return picked != DraftMask || (clean.Length > 0 && clean != p.name);
            }
        }

        public void SelectChampion(string key) { if (key != character) Leave(() => Show(key)); }
        public void SelectPreset(int index) { if (index != selected) Leave(() => Pick(index)); }
        public void RequestClose() => Leave(Close);

        public void Save()
        {
            if (selected >= 0) TalentPresets.Set(character, selected, name, DraftMask);
            else selected = TalentPresets.Add(character, name, DraftMask);
            if (selected >= 0) name = TalentPresets.For(character)[selected].name;
            picked = DraftMask;
        }

        // The draft as another preset, leaving the selected one as it was saved.
        public void SaveCopy()
        {
            int index = TalentPresets.Add(character, "", DraftMask);
            if (index >= 0) Pick(index);
        }

        public void Delete()
        {
            TalentPresets.Delete(character, selected);
            Pick(-1);
        }

        // The answer to "save your changes first?".
        public void Answer(bool save)
        {
            Action next = proceed;
            proceed = null;
            if (save) Save();
            next?.Invoke();
        }

        void Leave(Action next)
        {
            if (!Dirty) { proceed = null; next(); return; }
            question = TalentPresets.For(character)[selected].name;
            proceed = next;
        }

        void Show(string key)
        {
            character = key;
            tree = TalentTrees.For(key);
            if (tree == null) return;
            lastTalent = new int[tree.Roots.Length];
            tree.TryParse(SavedBuilds.Load(key), out draft); // to begin with, the build last played
            Pick(-1);
        }

        // Selecting none keeps the build on screen, so it can be the start of a new preset.
        void Pick(int index)
        {
            confirmDelete = false;
            GUIUtility.keyboardControl = 0; // the name field starts afresh for each preset
            selected = index;
            name = "";
            if (index >= 0)
            {
                TalentPresets.Preset p = TalentPresets.For(character)[index];
                name = p.name;
                if (tree.TryParse(p.mask, out TalentBuild build)) draft = build;
            }
            lastTalent[draft.Root] = draft.Talent;
            picked = DraftMask;
        }

        static IEnumerable<string> Champions() // in roster order
        {
            foreach (var info in Anathema.Net.CharacterSelectView.Roster)
            {
                string key = Anathema.Net.CharacterSelectView.KeyOf(info);
                if (TalentTrees.For(key) != null) yield return key;
            }
        }

        public void Draw(float w, float h)
        {
            if (tree == null) return;
            if (hint == null)
            {
                hint = TalentTreeView.Style(19, FontStyle.Normal, TextAnchor.MiddleLeft, TalentTreeView.Muted);
                chipName = TalentTreeView.Style(18, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
                chipName.clipping = TextClipping.Clip;
            }

            Event e = Event.current;
            if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape)
            {
                e.Use();
                if (proceed != null) proceed = null;
                else RequestClose();
                if (tree == null) return;
            }

            Matrix4x4 saved = GUI.matrix;
            view.BeginFit(ref w, h, saved);

            bool asking = proceed != null;
            view.DrawHeader(w, h, tree, asking ? "" : "Select a preset to edit it, or build one from here", 1f);
            DrawChampions(w, !asking);
            TalentTreeView.Click click = view.Draw(w, h, character, tree, draft, !asking);
            if (click.Any) draft = TalentTreeView.Apply(draft, click, lastTalent);

            float x = TalentTreeView.OffsetX(w) + 175f;
            // One event can change what is shown below; the rest of it waits for the next.
            if (asking) DrawQuestion(x);
            else
            {
                DrawPresets(x);
                if (proceed == null) DrawActions(x);
                if (tree != null) view.DrawTooltip(w, h, character);
            }
            GUI.matrix = saved;
        }

        // Every champion along the top right.
        void DrawChampions(float w, bool interactive)
        {
            const float Size = 74f, Gap = 7f;
            var keys = new List<string>(Champions());
            float x = TalentTreeView.OffsetX(w) + 1745f - keys.Count * (Size + Gap) + Gap;
            bool rendered = false;
            foreach (string key in keys)
            {
                var r = new Rect(x, 32f, Size, Size);
                x += Size + Gap;
                bool on = key == character, hover = interactive && r.Contains(Event.current.mousePosition);
                Color accent = TalentTrees.For(key).Accent;
                view.Frame(r, new Color(0.05f, 0.06f, 0.09f), on ? accent : hover ? TalentTreeView.Gold : TalentTreeView.DarkGold, on ? 4f : 2f);
                // Portraits are drawn from the model the first time: one a frame, so opening the screen doesn't stall.
                if (Event.current.type == EventType.Repaint && (portraits.Contains(key) || !rendered))
                {
                    if (portraits.Add(key)) rendered = true;
                    Texture portrait = Anathema.Net.AllyPortraits.Get(key);
                    float b = on ? 4f : 2f;
                    if (portrait != null) GUI.DrawTexture(new Rect(r.x + b, r.y + b, r.width - b * 2f, r.height - b * 2f), portrait, ScaleMode.ScaleAndCrop, false);
                }
                if (interactive && GUI.Button(r, GUIContent.none, GUIStyle.none)) SelectChampion(key);
            }
        }

        // This champion's presets, and a slot to start a new one.
        void DrawPresets(float x)
        {
            IReadOnlyList<TalentPresets.Preset> list = TalentPresets.For(character);
            const float ChipW = 217f, Gap = 8f, Y = 966f, H = 46f;
            for (int i = 0; i <= TalentPresets.MaxPerChampion; i++)
            {
                bool isNew = i == TalentPresets.MaxPerChampion;
                if (!isNew && i >= list.Count) continue;
                // The new-preset chip follows the last preset.
                var r = new Rect(x + (isNew ? list.Count : i) * (ChipW + Gap), Y, ChipW, H);
                bool on = isNew ? selected < 0 : selected == i;
                bool hover = r.Contains(Event.current.mousePosition);
                view.Frame(r, on ? Color.Lerp(new Color(0.055f, 0.055f, 0.075f), tree.Accent, 0.28f) : new Color(0.055f, 0.055f, 0.075f),
                    on ? tree.Accent : hover ? TalentTreeView.Gold : TalentTreeView.DarkGold, on ? 3f : 2f);
                bool usable = isNew || TalentPresets.IsUsable(character, list[i]);
                chipName.normal.textColor = !usable ? new Color(1f, 0.6f, 0.45f) : isNew && !on ? TalentTreeView.Muted : Color.white;
                string text = isNew ? (on ? "No preset" : "New preset") : list[i].name + (on && Dirty ? " *" : "");
                GUI.Label(new Rect(r.x + 6f, r.y, r.width - 12f, r.height), text, chipName);
                if (GUI.Button(r, GUIContent.none, GUIStyle.none))
                {
                    SelectPreset(isNew ? -1 : i);
                    return;
                }
            }
        }

        void DrawActions(float x)
        {
            const float Y = 1022f, H = 46f;
            bool full = TalentPresets.IsFull(character);
            bool usable = selected < 0 || TalentPresets.IsUsable(character, TalentPresets.For(character)[selected]);
            bool canSave = selected >= 0 ? Dirty || !usable : !full;

            string typed = view.TextField(new Rect(x, Y, 330f, H), "PresetName", name, TalentPresets.MaxNameLength,
                selected < 0 ? "Name: " + TalentPresets.SuggestName(character, DraftMask) : "Name");
            if (typed != name) name = typed;

            if (view.Button(new Rect(x + 342f, Y, 200f, H), selected >= 0 ? "Save changes" : "Save as preset", canSave, tree.Accent)) { Save(); return; }
            if (selected >= 0)
            {
                if (view.Button(new Rect(x + 554f, Y, 200f, H), "Save as new", !full)) { SaveCopy(); return; }
                if (view.Button(new Rect(x + 766f, Y, 200f, H), confirmDelete ? "Confirm delete" : "Delete", true, confirmDelete ? new Color(0.85f, 0.25f, 0.18f) : (Color?)null))
                {
                    if (confirmDelete) Delete(); else confirmDelete = true;
                    return;
                }
            }

            string note = !usable
                    ? "The tree has changed: save a new build here"
                : full ? $"All {TalentPresets.MaxPerChampion} presets used" : "";
            GUI.Label(new Rect(x + (selected >= 0 ? 980f : 556f), Y, 400f, H), note, hint);

            if (view.Button(new Rect(x + 1370f, Y, 200f, H), "Close")) RequestClose();
        }

        void DrawQuestion(float x)
        {
            GUI.Label(new Rect(x, 966f, 1000f, 46f), $"Save your changes to {question}?", TalentTreeView.Style(24, FontStyle.Bold, TextAnchor.MiddleLeft, Color.white));
            if (view.Button(new Rect(x, 1022f, 200f, 46f), "Save", true, tree.Accent)) Answer(true);
            else if (view.Button(new Rect(x + 212f, 1022f, 200f, 46f), "Discard")) Answer(false);
            else if (view.Button(new Rect(x + 424f, 1022f, 200f, 46f), "Keep editing")) proceed = null;
        }
    }
}
