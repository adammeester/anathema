using System;
using System.Collections.Generic;
using System.Globalization;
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

        SiegeStatKind(string name, string full, bool share, Func<SiegeStats, float> of)
        {
            Name = name;
            Full = full;
            Share = share;
            Of = of;
        }

        public static readonly IReadOnlyList<SiegeStatKind> All = new[]
        {
            new SiegeStatKind("health", "maximum health", false, s => s.Health),
            new SiegeStatKind("LMB damage", "LMB damage", true, s => s.AttackDamage),
            new SiegeStatKind("ability damage", "ability damage and healing", true, s => s.AbilityDamage),
            new SiegeStatKind("attack speed", "attack speed", true, s => s.AttackSpeed),
            new SiegeStatKind("critical chance", $"LMB critical chance (x{SiegeHero.CriticalDamage.ToString("0.##", CultureInfo.InvariantCulture)} damage)", true, s => s.CriticalChance),
            new SiegeStatKind("damage reduction", "damage reduction", true, s => s.Armour),
            new SiegeStatKind("cooldown reduction", "cooldown reduction", true, s => s.CooldownReduction),
            new SiegeStatKind("movement speed", "movement speed", true, s => s.MoveSpeed),
        };

        // 25 health or 0.12 of something, without a sign.
        public string Amount(float value) => Share
            ? (value * 100f).ToString("0.#", CultureInfo.InvariantCulture) + "%"
            : Mathf.RoundToInt(value).ToString(CultureInfo.InvariantCulture);

        // With its sign, for a bonus or a difference.
        public string Signed(float value) => (value < 0f ? "-" : "+") + Amount(Mathf.Abs(value));

        // Too small a difference to show, or none at all.
        public static bool Nothing(float value) => Mathf.Abs(value) < 0.0005f;

        // "+40 maximum health, +11% damage reduction".
        public static string Describe(SiegeStats stats)
        {
            var parts = new List<string>();
            foreach (SiegeStatKind kind in All)
                if (!Nothing(kind.Of(stats))) parts.Add($"{kind.Signed(kind.Of(stats))} {kind.Full}");
            return string.Join(", ", parts);
        }
    }
}
