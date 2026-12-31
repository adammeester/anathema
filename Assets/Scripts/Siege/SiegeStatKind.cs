using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace Anathema.Siege
{
    // One field of SiegeStats as a player reads it: the item cards, the tooltips and the character sheet all take their
    // words from here.
    public sealed class SiegeStatKind
    {
        public readonly string Name;             // short, for a card's narrow lines
        public readonly string Full;             // for descriptions, where the field covers more than its short name says
        public readonly bool Share;              // written as a percentage
        public readonly Func<SiegeStats, float> Of;
        public readonly int Attribute;           // the attribute these are points of, or -1

        SiegeStatKind(string name, string full, bool share, Func<SiegeStats, float> of, int attribute = -1)
        {
            Attribute = attribute;
            Name = name;
            Full = full;
            Share = share;
            Of = of;
        }

        static SiegeStatKind Points(int attribute) => new SiegeStatKind(SiegeAttributes.Names[attribute].ToLowerInvariant(), SiegeAttributes.Names[attribute],
            false, s => SiegeAttributes.PointsIn(s, attribute), attribute);

        // Everything an item can have.
        public static readonly IReadOnlyList<SiegeStatKind> All = new[]
        {
            Points((int)SiegeAttribute.Strength), Points((int)SiegeAttribute.Agility), Points((int)SiegeAttribute.Intelligence),
            new SiegeStatKind("health", "maximum health", false, s => s.Health),
            new SiegeStatKind("LMB damage", "LMB damage", true, s => s.AttackDamage),
            new SiegeStatKind("ability damage", "ability damage and healing", true, s => s.AbilityDamage),
            new SiegeStatKind("attack speed", "attack speed", true, s => s.AttackSpeed),
            new SiegeStatKind("critical chance", $"LMB critical chance (x{SiegeHero.CriticalDamage.ToString("0.##", CultureInfo.InvariantCulture)} damage)", true, s => s.CriticalChance),
            new SiegeStatKind("damage reduction", "damage reduction", true, s => s.Armour),
            new SiegeStatKind("cooldown reduction", "cooldown reduction", true, s => s.CooldownReduction),
            new SiegeStatKind("movement speed", "movement speed", true, s => s.MoveSpeed),
        };

        // What a hero's numbers are made of, once attributes are turned into what they give.
        public static readonly IReadOnlyList<SiegeStatKind> Bonuses = All.Where(k => k.Attribute < 0).ToArray();

        // 0.0525 is "5.25%": a point of an attribute can be worth quarters of a percent. Among hundreds they don't matter, and
        // the columns have no room for them.
        public static string Percentage(float share) =>
            (share * 100f).ToString(Mathf.Abs(share) < 1f ? "0.##" : "0.#", CultureInfo.InvariantCulture) + "%";

        // 25 health or 0.12 of something, without a sign.
        public string Amount(float value) => Share
            ? Percentage(value)
            : Mathf.RoundToInt(value).ToString(CultureInfo.InvariantCulture);

        // With its sign, for a bonus or a difference.
        public string Signed(float value) => (value < 0f ? "-" : "+") + Amount(Mathf.Abs(value));

        // Too small a difference to show, or none at all.
        public static bool Nothing(float value) => Mathf.Abs(value) < 0.0005f;

        // "+10 Strength (+40 maximum health), +11% damage reduction". Briefly "+10 strength, +11% damage reduction". With a
        // primary attribute, its points name the LMB damage they give such a hero as well.
        public static string Describe(SiegeStats stats, bool briefly = false, SiegeAttribute primary = SiegeAttribute.None)
        {
            var parts = new List<string>();
            foreach (SiegeStatKind kind in All)
            {
                float value = kind.Of(stats);
                if (Nothing(value)) continue;
                string gives = kind.Attribute < 0 || briefly ? "" : $" ({Describe(SiegeAttributes.Worth(kind.Attribute, value, primary))})";
                parts.Add($"{kind.Signed(value)} {(briefly ? kind.Name : kind.Full)}{gives}");
            }
            return string.Join(", ", parts);
        }
    }
}
