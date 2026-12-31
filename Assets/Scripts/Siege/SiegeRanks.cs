using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using Anathema.Abilities;
using Anathema.Player;
using UnityEngine;

namespace Anathema.Siege
{
    // The rules for learning abilities during a run: one point per hero level, spent on a key. Ranks belong to the key, so
    // everything on it (its Shift version included) is learned and improved together. The basic attack takes no points.
    // What a rank is worth is data: Resources/SiegeRanks/<Character>.json (SiegeRankTable).
    public static class SiegeRanks
    {
        // In this order everywhere: the ranks a hero holds, what goes over the network, what is written on screen.
        public static readonly string[] Slots = { "RMB", "Q", "E", "R", "SPACE", "F" };
        public const int Count = 6;
        public const int MaxRank = 5, MaxUltimateRank = 3;

        static readonly int[] levels = { 1, 3, 5, 7, 9 }, ultimateLevels = { 6, 12, 18 };

        public static int IndexOf(string slot) => Array.IndexOf(Slots, slot);

        public static string KeyName(int slot) => Slots[slot] == "RMB" ? "right click" : Slots[slot] == "SPACE" ? "Space" : Slots[slot];

        // The counter or escape is known from the start at no cost: a boss's heavy blows are meant to be avoided with it.
        public static int FreeRank(int slot) => slot < Count && Slots[slot] == "SPACE" ? 1 : 0;

        public static int MaxRankOf(bool ultimate) => ultimate ? MaxUltimateRank : MaxRank;

        // The hero level that `rank` (from 1) can be learned at.
        public static int LevelFor(bool ultimate, int rank) => (ultimate ? ultimateLevels : levels)[rank - 1];

        // --- Over the network: all ranks in one number, and one number per request -------------------------------------------

        const int Bits = 3;

        public static int Pack(int[] ranks)
        {
            int packed = 0;
            for (int i = 0; i < Count; i++) packed |= ranks[i] << (i * Bits);
            return packed;
        }

        public static int Unpack(int packed, int slot) => (packed >> (slot * Bits)) & ((1 << Bits) - 1);

        // A request names the rank it is for, not just the key, so one that arrives twice or too late is refused.
        public static int Request(int slot, int rank) => slot | (rank << 8);
        public static int RequestSlot(int request) => request & 0xff;
        public static int RequestRank(int request) => request >> 8;

        // --- Words -----------------------------------------------------------------------------------------------------------

        // A field's name and unit as a player reads them: "bleedDamagePerSecond" is "bleed damage per second", and
        // "snareSeconds" is "snare duration", in seconds.
        public static string Words(string field)
        {
            if (field == "arrivalStun") return "stun on arrival";
            if (field == "falloff") return "damage kept per jump";
            if (field == "minDamage") return "minimum damage";
            if (field == "maxDamage") return "maximum damage";
            if (field == "strength") return "barrier strength";
            if (field == "chargeFraction") return "charge of the return shot";
            if (field.StartsWith("ex") && field.Length > 2 && char.IsUpper(field[2])) field = field.Substring(2);
            if (field.EndsWith("Seconds")) field = field.Substring(0, field.Length - 7) + "Duration";
            else if (field.EndsWith("Fraction")) field = field.Substring(0, field.Length - 8);
            var words = new StringBuilder();
            foreach (char c in field)
            {
                if (char.IsUpper(c) && words.Length > 0) words.Append(' ');
                words.Append(char.ToLowerInvariant(c));
            }
            return words.ToString();
        }

        public static string Value(string field, float value)
        {
            string name = field.ToLowerInvariant();
            if (Ends("fraction", "bonus", "cut", "falloff", "lifesteal", "exposed", "slow")) return Number(value * 100f, "0.#") + "%";
            if (Ends("seconds", "duration", "lifetime", "time", "cooldown", "window", "stun", "panic")) return Number(value, "0.##") + " s";
            if (Ends("range", "radius", "distance", "width")) return Number(value, "0.##") + " m";
            return Number(value, "0.#");

            bool Ends(params string[] ends) => Array.Exists(ends, name.EndsWith);
            static string Number(float v, string format) => v.ToString(format, CultureInfo.InvariantCulture);
        }
    }

    // One champion's gains per rank. Keyed like the stats JSON, by ability class and field name, but each number is a share
    // of the ability's own value, so an arena balance change carries over by itself:
    //
    //   { "abilities": { "DuskLance": { "damage": 0.15, "cooldown": -0.05, "ex": { "flameTotalDamage": 0.15 } } } }
    //
    // Every rank after the first adds the share once more: damage 0.15 is 100% at rank 1 and 160% at rank 5. "ex" holds
    // fields only the Shift version uses; it makes no difference to the values, only to how the text names them.
    // "ultimate" names the key that follows the ultimate's rules, for a champion whose ultimate isn't on F. "primary" is the
    // attribute that grows fastest and raises LMB damage (SiegeAttributes).
    public sealed class SiegeRankTable
    {
        public const string ResourcePath = "SiegeRanks/";

        public readonly struct Gain
        {
            public readonly string Field;
            public readonly float Share;
            public readonly bool Ex;
            public Gain(string field, float share, bool ex) { Field = field; Share = share; Ex = ex; }

            // These are what an ability waits for between uses. They are never written to: Ability.RunCooldownScale already
            // carries what a run makes of them.
            public bool IsCooldown => SiegeRankTable.IsCooldown(Field);
        }

        public static bool IsCooldown(string field) => field == "cooldown" || field == "rechargeTime" || field == "rationCooldown";

        public string Ultimate { get; private set; } = "F";
        public SiegeAttribute Primary { get; private set; } = SiegeAttribute.None;
        public readonly Dictionary<string, List<Gain>> Abilities = new Dictionary<string, List<Gain>>();

        static readonly SiegeRankTable none = new SiegeRankTable();
        static readonly Dictionary<string, SiegeRankTable> loaded = new Dictionary<string, SiegeRankTable>();

        // Never null: a player without data (a bare test player) has ranks that change nothing.
        public static SiegeRankTable For(GameObject player) => For(CharacterStats.Identify(player));

        public static SiegeRankTable For(string key)
        {
            if (key == null) return none;
            if (loaded.TryGetValue(key, out SiegeRankTable table)) return table;
            var asset = Resources.Load<TextAsset>(ResourcePath + key);
            if (asset == null)
            {
                Debug.LogWarning($"SiegeRankTable: no Resources/{ResourcePath}{key}.json, so ranks don't improve this champion.");
                return loaded[key] = none;
            }
            return loaded[key] = Read(MiniJson.Parse(asset.text) as Dictionary<string, object>);
        }

        static SiegeRankTable Read(Dictionary<string, object> root)
        {
            var table = new SiegeRankTable();
            if (root.TryGetValue("ultimate", out object key)) table.Ultimate = (string)key;
            if (root.TryGetValue("primary", out object primary)) table.Primary = SiegeAttributes.Parse((string)primary);
            foreach (var ability in (Dictionary<string, object>)root["abilities"])
            {
                var gains = new List<Gain>();
                Collect((Dictionary<string, object>)ability.Value, false, gains);
                table.Abilities[ability.Key] = gains;
            }
            return table;
        }

        static void Collect(Dictionary<string, object> fields, bool ex, List<Gain> gains)
        {
            foreach (var field in fields)
                if (field.Value is double share) gains.Add(new Gain(field.Key, (float)share, ex));
                else Collect((Dictionary<string, object>)field.Value, true, gains);
        }

        public static FieldInfo FindField(Type type, string name)
        {
            const BindingFlags Own = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            for (Type t = type; t != null && t != typeof(MonoBehaviour); t = t.BaseType)
                if (t.GetField(name, Own) is FieldInfo field) return field;
            return null;
        }
    }
}
