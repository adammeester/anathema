using System.Collections.Generic;
using UnityEngine;

namespace Anathema.Upgrades
{
    // One card on a talent tree. `Bit` is its place in the player's upgrade mask, so the ability code reads it with
    // UpgradeState.Has like any other upgrade.
    public class Talent
    {
        public readonly int Bit;
        public readonly string Name;
        public readonly string Icon;
        public readonly string Text;

        public int Mask => 1 << Bit;

        public Talent(int bit, string name, string icon, string text)
        {
            Bit = bit;
            Name = name;
            Icon = icon;
            Text = text;
        }
    }

    // A row 1 card (a weapon or a path) and the row 2 talents it opens.
    public sealed class TalentRoot : Talent
    {
        public readonly Talent[] Talents;

        public TalentRoot(int bit, string name, string icon, string text, Talent[] talents) : base(bit, name, icon, text)
        {
            Talents = talents;
        }
    }

    // One choice from each row, as indices into the tree.
    public struct TalentBuild
    {
        public int Root, Talent, Row3, Row4;

        public TalentBuild(int root, int talent, int row3, int row4)
        {
            Root = root;
            Talent = talent;
            Row3 = row3;
            Row4 = row4;
        }
    }

    // A champion's talent tree (Docs/Talents.md has the rules). Every card has a bit of its own, the starting weapon
    // included, so a mask describes a whole build and mask 0 means "no build yet". The server checks what players submit
    // with IsValid and AllowedChange, so nothing here may depend on the machine it runs on.
    public sealed class TalentTree
    {
        public readonly string Title;
        public readonly Color Accent;
        public readonly string[] RowNames;
        public readonly TalentRoot[] Roots;
        public readonly Talent[] Row3;
        public readonly Talent[] Row4;
        public readonly TalentBuild Default;

        readonly int allBits;

        public TalentTree(string title, Color accent, string[] rowNames, TalentRoot[] roots, Talent[] row3, Talent[] row4,
            int root, int talent, int third, int fourth)
        {
            Title = title;
            Accent = accent;
            RowNames = rowNames;
            Roots = roots;
            Row3 = row3;
            Row4 = row4;
            Default = new TalentBuild(root, talent, third, fourth);
            foreach (Talent t in AllTalents()) allBits |= t.Mask;
        }

        public IEnumerable<Talent> AllTalents()
        {
            foreach (TalentRoot root in Roots)
            {
                yield return root;
                foreach (Talent t in root.Talents) yield return t;
            }
            foreach (Talent t in Row3) yield return t;
            foreach (Talent t in Row4) yield return t;
        }

        public int DefaultMask => ToMask(Default);

        public int ToMask(TalentBuild build)
        {
            TalentRoot root = Roots[build.Root];
            return root.Mask | root.Talents[build.Talent].Mask | Row3[build.Row3].Mask | Row4[build.Row4].Mask;
        }

        // The four cards of a build, in row order.
        public Talent[] Cards(TalentBuild build)
        {
            TalentRoot root = Roots[build.Root];
            return new[] { root, root.Talents[build.Talent], Row3[build.Row3], Row4[build.Row4] };
        }

        // Reads a mask back into a build. False unless it is exactly one card from each row, with a row 2 talent that
        // belongs to its row 1 card, and nothing else.
        public bool TryParse(int mask, out TalentBuild build)
        {
            build = default;
            if (mask == 0 || (mask & ~allBits) != 0) return false;

            int root = Only(Roots, mask);
            if (root < 0) return false;
            int talent = Only(Roots[root].Talents, mask), row3 = Only(Row3, mask), row4 = Only(Row4, mask);
            if (talent < 0 || row3 < 0 || row4 < 0) return false;

            build = new TalentBuild(root, talent, row3, row4);
            return ToMask(build) == mask; // a row 2 talent of another branch would leave a bit over
        }

        public bool IsValid(int mask) => TryParse(mask, out _);

        // The index of the one card in `row` the mask holds, or -1 for none or several.
        static int Only(Talent[] row, int mask)
        {
            int found = -1;
            for (int i = 0; i < row.Length; i++)
            {
                if ((mask & row[i].Mask) == 0) continue;
                if (found >= 0) return -1;
                found = i;
            }
            return found;
        }

        // How many rows differ between two builds. Rows 1 and 2 count as one: a new weapon always brings a new talent.
        public static int ChangedRows(TalentBuild a, TalentBuild b)
        {
            int changed = 0;
            if (a.Root != b.Root || a.Talent != b.Talent) changed++;
            if (a.Row3 != b.Row3) changed++;
            if (a.Row4 != b.Row4) changed++;
            return changed;
        }

        // Whether a player holding `current` may move to `next`. Anything goes when choosing a whole build (`free`, or no
        // build yet); between rounds only one row may change.
        public bool AllowedChange(int current, int next, bool free)
        {
            if (!TryParse(next, out TalentBuild to)) return false;
            if (free || !TryParse(current, out TalentBuild from)) return true;
            return ChangedRows(from, to) <= 1;
        }

        // What a player ends up with for `requested`: that build if it is allowed, else the one they have, else the default.
        public int Resolve(int current, int requested, bool free)
        {
            if (AllowedChange(current, requested, free)) return requested;
            return IsValid(current) ? current : DefaultMask;
        }

        // The cards in `next` that weren't in `previous`, for the round-start callout.
        public List<Talent> NewCards(int previous, int next)
        {
            var cards = new List<Talent>();
            if (!TryParse(next, out TalentBuild build)) return cards;
            foreach (Talent t in Cards(build)) if ((previous & t.Mask) == 0) cards.Add(t);
            return cards;
        }
    }

    // The build a player last locked in on each champion, kept on their machine and filled in at the next match.
    public static class SavedBuilds
    {
        const string Prefix = "Anathema.Talents.";

        // Talent bits and roster slots survived the change of names. Read old saves only when
        // this champion has no new entry, including when the new preset list is intentionally empty.
        internal static string ReadKey(string prefix, string character)
        {
            string current = prefix + character;
            if (PlayerPrefs.HasKey(current)) return current;
            return prefix + PreviousName(character);
        }

        internal static string PreviousName(string character) => character switch
            {
                "Vesper" => "GreyKnight",
                "Haldren" => "KhorneBerserker",
                "Morcant" => "PlagueSurgeon",
                "Vael" => "Psyker",
                "Rook" => "SkitariiRanger",
                "Ilyra" => "Hospitaller",
                "Neth" => "Mandrake",
                "Torvald" => "Bullgryn",
                "Sahar" => "Sorcerer",
                "Caelith" => "SanguinaryGuard",
                "Varkesh" => "OrkNob",
                _ => character
            };

        // Siege stores champions together in a single account, keyed by their old roster names.
        internal static string CurrentName(string key)
        {
            foreach (var hero in Net.CharacterSelectView.Roster)
            {
                string current = Net.CharacterSelectView.KeyOf(hero);
                if (key == PreviousName(current)) return current;
            }
            return key;
        }

        public static int Load(string character)
        {
            TalentTree tree = TalentTrees.For(character);
            if (tree == null) return 0;
            int mask = PlayerPrefs.GetInt(ReadKey(Prefix, character), 0);
            return tree.IsValid(mask) ? mask : tree.DefaultMask;
        }

        public static void Save(string character, int mask)
        {
            TalentTree tree = TalentTrees.For(character);
            if (tree == null || !tree.IsValid(mask)) return;
            PlayerPrefs.SetInt(Prefix + character, mask);
            PlayerPrefs.Save();
        }
    }
}
