using System.Collections.Generic;
using UnityEngine;

namespace Anathema.Upgrades
{
    // The screen a player builds on. Before round 1 any card may be chosen; between rounds the current build is filled in
    // and one row may change (a weapon and its talent count as one), so choosing in another row puts the first one back.
    // It only edits a draft: whoever opened it decides what locking in means (NetGame, OfflinePrep, the F1 panel).
    public sealed class TalentScreen
    {
        // Someone else in the match, for the header. Mask 0 = nothing to show (hidden, or not chosen yet).
        public struct Other
        {
            public string Character, Name, Status;
            public bool Ally;
            public int Mask;
        }

        readonly TalentTreeView view = new TalentTreeView();
        string character;
        TalentTree tree;
        TalentBuild start, draft;
        int[] lastTalent;   // the talent last chosen on each branch, so looking at another weapon doesn't lose it
        bool free;
        GUIStyle small, smallBold, timer, lockButton, presetName;
        static int drawnFrame = -10, typingFrame = -10;

        static readonly Color SelectedGreen = new Color(0.35f, 0.85f, 0.37f);

        enum Menu { None, Load, Save }
        Menu menu;
        string presetText = "";  // the name typed for a new preset
        int confirmReplace = -1;
        int lastLoaded = -1;     // which preset was loaded or saved last, to tell apart two with the same build
        float savedUntil;        // the Save button reads "Saved" until then

        public bool IsOpen => tree != null;
        public int DraftMask => tree != null ? tree.ToMask(draft) : 0;

        // The screen covers the whole view, so the HUD under it stands aside.
        public static bool Covering => Time.frameCount - drawnFrame <= 1;

        // A preset's name may be being typed: its letters are not movement or ability keys.
        public static bool Typing => Time.frameCount - typingFrame <= 1;

        // `current` is the build being played (0 = none). `wholeBuild` allows every row to change, starting from the build
        // last locked in on this champion.
        public void Open(string championKey, int current, bool wholeBuild)
        {
            character = championKey;
            tree = TalentTrees.For(championKey);
            menu = Menu.None;
            savedUntil = 0f;
            lastLoaded = -1;
            if (tree == null) return;
            free = wholeBuild || !tree.IsValid(current);
            int mask = free ? SavedBuilds.Load(championKey) : current;
            tree.TryParse(mask, out start);
            draft = start;
            lastTalent = new int[tree.Roots.Length];
            lastTalent[draft.Root] = draft.Talent;
        }

        public void Close() { tree = null; menu = Menu.None; }

        // Esc closes the preset list first. False when it wasn't open.
        public bool CloseMenu()
        {
            if (!IsOpen || menu == Menu.None) return false;
            menu = Menu.None;
            return true;
        }

        // Whether a preset may be loaded now: before round 1 any, between rounds only one row away from the build being
        // played, as with any other change.
        public bool CanLoad(int mask) => tree != null && tree.AllowedChange(tree.ToMask(start), mask, free);

        // The preset whose build is on screen, or -1.
        public int SelectedPreset
        {
            get
            {
                if (tree == null) return -1;
                IReadOnlyList<TalentPresets.Preset> list = TalentPresets.For(character);
                if (lastLoaded >= 0 && lastLoaded < list.Count && list[lastLoaded].mask == DraftMask) return lastLoaded;
                return TalentPresets.IndexOf(character, DraftMask);
            }
        }

        public bool LoadPreset(int mask)
        {
            if (!CanLoad(mask)) return false;
            tree.TryParse(mask, out draft);
            lastTalent[draft.Root] = draft.Talent;
            return true;
        }

        // Close the screen on the build shown and remember it for the next match.
        public int LockIn()
        {
            int mask = DraftMask;
            SavedBuilds.Save(character, mask);
            Close();
            return mask;
        }

        // Draws the screen; true when the player presses the lock-in button. secondsLeft < 0 means no time limit.
        public bool Draw(float w, float h, string subtitle, float secondsLeft, List<Other> others, string lockLabel = null)
        {
            if (tree == null) return false;
            drawnFrame = Time.frameCount;
            Styles();

            Matrix4x4 saved = GUI.matrix;
            view.BeginFit(ref w, h, saved);
            bool menuUp = menu != Menu.None;
            if (menu == Menu.Save) typingFrame = Time.frameCount;

            view.DrawHeader(w, h, tree, subtitle, 0.97f);
            if (others != null) DrawOthers(w, others);

            TalentTreeView.Click click = view.Draw(w, h, character, tree, draft, !menuUp); // the preset list lies over the cards
            if (click.Any) Choose(click);

            float x = TalentTreeView.OffsetX(w) + 175f;
            if (view.Button(new Rect(x, 990, 220, 56), "Load preset", TalentPresets.For(character).Count > 0)) Toggle(Menu.Load);
            if (view.Button(new Rect(x + 236, 990, 220, 56), Time.unscaledTime < savedUntil ? "Saved" : "Save preset")) Toggle(Menu.Save);

            bool changed = tree.ToMask(draft) != tree.ToMask(start);
            if (secondsLeft >= 0f)
            {
                int s = Mathf.Max(0, Mathf.CeilToInt(secondsLeft));
                timer.normal.textColor = s <= 5 ? new Color(1f, 0.45f, 0.3f) : TalentTreeView.Muted;
                GUI.Label(new Rect(x + 470, 990, 750, 56), $"Locks in automatically in {s}s", timer);
            }

            var lockRect = new Rect(x + 1250, 990, 320, 56);
            bool hover = lockRect.Contains(Event.current.mousePosition);
            Color accent = tree.Accent;
            view.Frame(lockRect, Color.Lerp(new Color(0.05f, 0.05f, 0.07f), accent, hover ? 0.55f : 0.38f), accent);
            string label = lockLabel ?? (free ? "LOCK IN BUILD" : changed ? "LOCK IN CHANGE" : "KEEP BUILD");
            GUI.Label(lockRect, label, lockButton);
            bool locked = GUI.Button(lockRect, GUIContent.none, GUIStyle.none);

            if (menuUp) DrawPresets(x);
            else view.DrawTooltip(w, h, character);
            GUI.matrix = saved;
            return locked;
        }

        void Choose(TalentTreeView.Click click)
        {
            if (click.Row == 0 && click.Root == draft.Root) return;
            TalentBuild next = TalentTreeView.Apply(draft, click, lastTalent);
            draft = free ? next : OneChange(start, next, click.Row);
            lastTalent[draft.Root] = draft.Talent;
        }

        void Toggle(Menu which)
        {
            menu = menu == which ? Menu.None : which;
            presetText = "";
            confirmReplace = -1;
        }

        // The presets above the two buttons. Loading: click one. Saving: name a new one, or replace one of them.
        void DrawPresets(float x)
        {
            IReadOnlyList<TalentPresets.Preset> list = TalentPresets.For(character);
            const float W = 700f, RowH = 56f, Pad = 14f;
            bool saving = menu == Menu.Save;
            float height = Pad * 2f + 40f + list.Count * RowH + (saving ? 60f : 0f);
            var panel = new Rect(x, 978f - height, W, height);
            view.Frame(panel, new Color(0.04f, 0.045f, 0.065f, 1f), TalentTreeView.Gold);

            float y = panel.y + Pad;
            smallBold.normal.textColor = TalentTreeView.Gold;
            GUI.Label(new Rect(panel.x + Pad, y, W - 60f, 30f), saving ? "Save this build" : "Load a preset", smallBold);
            y += 40f;

            if (saving)
            {
                bool full = TalentPresets.IsFull(character);
                if (full) GUI.Label(new Rect(panel.x + Pad, y, W - Pad * 2f, 46f), $"All {TalentPresets.MaxPerChampion} presets are used. Replace one of them.", small);
                else
                {
                    presetText = view.TextField(new Rect(panel.x + Pad, y, 440f, 46f), "MatchPresetName", presetText, TalentPresets.MaxNameLength,
                        "Name: " + TalentPresets.SuggestName(character, DraftMask));
                    if (view.Button(new Rect(panel.xMax - Pad - 216f, y, 216f, 46f), "Save as new", true, tree.Accent))
                    {
                        lastLoaded = TalentPresets.Add(character, presetText, DraftMask);
                        Saved();
                        return;
                    }
                }
                y += 60f;
            }

            int current = SelectedPreset;
            for (int i = 0; i < list.Count; i++, y += RowH)
            {
                if (i == current)
                    view.Frame(new Rect(panel.x + 6f, y - 3f, W - 12f, RowH - 2f), Color.Lerp(new Color(0.04f, 0.045f, 0.065f), SelectedGreen, 0.12f), SelectedGreen);
                TalentPresets.Preset p = list[i];
                bool usable = tree.TryParse(p.mask, out TalentBuild build);
                bool can = saving || CanLoad(p.mask);
                presetName.normal.textColor = can ? Color.white : new Color(0.5f, 0.48f, 0.45f);
                GUI.Label(new Rect(panel.x + Pad, y, 230f, RowH - 8f), p.name, presetName);
                if (usable) view.DrawBuildIcons(new Rect(panel.x + 250f, y + 4f, 180f, 40f), character, tree, build);

                var action = new Rect(panel.xMax - Pad - 216f, y, 216f, RowH - 8f);
                if (!can)
                {
                    GUI.Label(action, usable ? $"Changes {TalentTree.ChangedRows(start, build)} rows; 1 allowed" : "Out of date", small);
                    continue;
                }
                if (!saving)
                {
                    var icon = new Rect(action.xMax - action.height, action.y, action.height, action.height);
                    if (i == current) view.Symbol(new Rect(icon.x + 7f, icon.y + 7f, icon.width - 14f, icon.height - 14f), "check", SelectedGreen);
                    else if (view.SymbolButton(icon, "load"))
                    {
                        LoadPreset(p.mask);
                        lastLoaded = i;
                        menu = Menu.None;
                        return;
                    }
                    continue;
                }
                bool confirming = confirmReplace == i;
                if (!view.Button(action, confirming ? "Confirm replace" : "Replace", true, confirming ? new Color(0.85f, 0.25f, 0.18f) : (Color?)null, 18)) continue;
                if (confirmReplace != i) confirmReplace = i;
                else
                {
                    TalentPresets.Set(character, i, "", DraftMask);
                    lastLoaded = i;
                    Saved();
                }
                return;
            }
        }

        void Saved()
        {
            menu = Menu.None;
            savedUntil = Time.unscaledTime + 2f;
        }

        // Between rounds only the row just clicked keeps its change; the others go back to the build being played.
        public static TalentBuild OneChange(TalentBuild start, TalentBuild next, int row)
        {
            if (row >= 2) { next.Root = start.Root; next.Talent = start.Talent; }
            if (row != 2) next.Row3 = start.Row3;
            if (row != 3) next.Row4 = start.Row4;
            return next;
        }

        // Teammates and enemies along the top right: who they are playing, and their build where it may be seen.
        void DrawOthers(float w, List<Other> others)
        {
            const float BoxW = 158f, BoxH = 100f, Gap = 8f;
            float right = Mathf.Min(TalentTreeView.OffsetX(w) + 1745f, w - 210f); // clear of the MENU button
            float x = right - others.Count * (BoxW + Gap) + Gap;
            foreach (Other o in others)
            {
                Color side = o.Ally ? new Color(0.45f, 0.75f, 1f) : new Color(1f, 0.45f, 0.38f);
                var r = new Rect(x, 24, BoxW, BoxH);
                view.Frame(r, new Color(0.06f, 0.06f, 0.08f, 1f), new Color(side.r * 0.6f, side.g * 0.6f, side.b * 0.6f));
                Texture portrait = Anathema.Net.AllyPortraits.Get(o.Character);
                if (portrait != null) GUI.DrawTexture(new Rect(r.x + 6, r.y + 6, 48, 48), portrait, ScaleMode.ScaleAndCrop, false);
                smallBold.normal.textColor = side;
                GUI.Label(new Rect(r.x + 60, r.y + 6, BoxW - 64, 22), o.Name, smallBold);
                GUI.Label(new Rect(r.x + 60, r.y + 28, BoxW - 64, 22), o.Ally ? "Teammate" : "Enemy", small);

                TalentTree theirs = TalentTrees.For(o.Character);
                if (theirs != null && theirs.TryParse(o.Mask, out TalentBuild build))
                    view.DrawBuildIcons(new Rect(r.x + 8, r.y + 61, BoxW - 16, 32), o.Character, theirs, build);
                else
                    GUI.Label(new Rect(r.x + 8, r.y + 64, BoxW - 16, 24), o.Status ?? "", small);
                x += BoxW + Gap;
            }
        }

        void Styles()
        {
            if (small != null) return;
            small = TalentTreeView.Style(15, FontStyle.Normal, TextAnchor.MiddleLeft, TalentTreeView.Muted);
            small.clipping = TextClipping.Clip;
            smallBold = TalentTreeView.Style(16, FontStyle.Bold, TextAnchor.MiddleLeft, Color.white);
            smallBold.clipping = TextClipping.Clip;
            timer = TalentTreeView.Style(22, FontStyle.Normal, TextAnchor.MiddleCenter, TalentTreeView.Muted);
            presetName = TalentTreeView.Style(20, FontStyle.Bold, TextAnchor.MiddleLeft, Color.white);
            presetName.clipping = TextClipping.Clip;
            lockButton = TalentTreeView.Style(24, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
        }
    }
}
