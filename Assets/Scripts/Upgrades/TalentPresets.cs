using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Anathema.Upgrades
{
    // Named builds a player saves for each champion, kept on their machine beside the last build used (SavedBuilds).
    // The menu's talent library manages them; the talent screen loads and saves them during a match.
    public static class TalentPresets
    {
        [Serializable]
        public class Preset
        {
            public string name;
            public int mask;
        }

        [Serializable]
        class Stored { public List<Preset> presets = new List<Preset>(); }

        public const int MaxPerChampion = 6;
        public const int MaxNameLength = 18;
        const string Prefix = "Anathema.Presets.";

        static readonly Dictionary<string, Stored> loaded = new Dictionary<string, Stored>();

        public static IReadOnlyList<Preset> For(string character) => Load(character).presets;

        public static bool IsFull(string character) => For(character).Count >= MaxPerChampion;

        // A preset saved before its champion's tree changed may no longer be a build. It is kept, so the player can fix it,
        // but it can't be loaded.
        public static bool IsUsable(string character, Preset preset)
        {
            TalentTree tree = TalentTrees.For(character);
            return tree != null && tree.IsValid(preset.mask);
        }

        // The index of the first preset with exactly this build, or -1.
        public static int IndexOf(string character, int mask) => Load(character).presets.FindIndex(p => p.mask == mask);

        // Adds a preset and returns its index, or -1 when there is no room or the build isn't one.
        public static int Add(string character, string name, int mask)
        {
            TalentTree tree = TalentTrees.For(character);
            if (tree == null || !tree.IsValid(mask) || IsFull(character)) return -1;
            List<Preset> list = Load(character).presets;
            list.Add(new Preset { name = NameOr(name, () => SuggestName(character, mask)), mask = mask });
            Store(character);
            return list.Count - 1;
        }

        // Replaces a preset's build and name. A blank name keeps the old one.
        public static bool Set(string character, int index, string name, int mask)
        {
            TalentTree tree = TalentTrees.For(character);
            List<Preset> list = Load(character).presets;
            if (tree == null || !tree.IsValid(mask) || index < 0 || index >= list.Count) return false;
            list[index].name = NameOr(name, () => list[index].name);
            list[index].mask = mask;
            Store(character);
            return true;
        }

        public static void Delete(string character, int index)
        {
            List<Preset> list = Load(character).presets;
            if (index < 0 || index >= list.Count) return;
            list.RemoveAt(index);
            Store(character);
        }

        // The weapon or path the build is made around, numbered when that name is taken.
        public static string SuggestName(string character, int mask)
        {
            TalentTree tree = TalentTrees.For(character);
            if (tree == null || !tree.TryParse(mask, out TalentBuild build)) return "Preset";
            string root = CleanName(tree.Roots[build.Root].Name);
            string name = root;
            for (int n = 2; Load(character).presets.Exists(p => p.name == name); n++)
            {
                string number = " " + n;
                name = root.Substring(0, Mathf.Min(root.Length, MaxNameLength - number.Length)).TrimEnd() + number;
            }
            return name;
        }

        // One line, no doubled spaces, at most MaxNameLength.
        public static string CleanName(string raw)
        {
            var sb = new StringBuilder();
            foreach (char c in raw ?? "")
            {
                if (sb.Length >= MaxNameLength) break;
                if (char.IsWhiteSpace(c)) { if (sb.Length > 0 && sb[sb.Length - 1] != ' ') sb.Append(' '); }
                else if (!char.IsControl(c)) sb.Append(c);
            }
            return sb.ToString().TrimEnd();
        }

        static string NameOr(string name, Func<string> fallback)
        {
            string clean = CleanName(name);
            return clean.Length > 0 ? clean : fallback();
        }

        static Stored Load(string character)
        {
            if (loaded.TryGetValue(character, out Stored s)) return s;
            try { s = JsonUtility.FromJson<Stored>(PlayerPrefs.GetString(SavedBuilds.ReadKey(Prefix, character), "")); }
            catch (ArgumentException) { s = null; } // unreadable: start again rather than break the screen
            if (s == null || s.presets == null) s = new Stored();
            return loaded[character] = s;
        }

        static void Store(string character)
        {
            PlayerPrefs.SetString(Prefix + character, JsonUtility.ToJson(Load(character)));
            PlayerPrefs.Save();
        }

        // Tests: forget what is in memory, so the next call reads from disk.
        public static void Reload() => loaded.Clear();
    }
}
