using System;
using System.Collections.Generic;
using System.Globalization;
using Anathema.Abilities;
using Anathema.Net;
using Anathema.Siege;
using UnityEngine;

namespace Anathema.Player
{
    // A tooltip text whose numbers are asked for instead of written down.
    public delegate string KitText(KitNumbers n);

    // Where the numbers in ability texts come from (CharacterSelectView.Roster). A text names the field each of its numbers
    // is, and what kind of number that is:
    //
    //   n => $"Damage {n.Damage("damage")}  |  Cooldown {n.Cooldown()}s  |  Range {n["range"]}"
    //
    // Outside a Siege run they are the champion's own values: the stats JSON's, or the prefab's for a field it doesn't list.
    // During a run (Live) they are read from the hero's abilities, where ranks and upgrade cards have changed them, and are
    // scaled by what the hero's attributes, levels and equipment do to that kind: what an enemy without armour takes, what
    // an ally gets back, how long the wait really is. What only holds at times stays out: critical hits, effects that last
    // for a while, bonuses against some enemies.
    public sealed class KitNumbers
    {
        public enum Kind
        {
            Plain,     // ranges, durations, counts, costs, shares: nothing but ranks and cards changes them
            Basic,     // damage of basic attacks
            Damage,    // damage of everything else, over time included
            Heal,
            HealShare, // a share of damage dealt that comes back as health
            Shield,
            Cooldown,
            Recharge,  // a charge's cooldown, which attack speed leaves alone
            Swing      // a time that attack speed divides
        }

        // What one number was read from, for the tests and for KindOf.
        public readonly struct Reading
        {
            public readonly Type Ability;
            public readonly string Field;
            public readonly Kind Kind;
            public readonly float Now;
            public Reading(Type ability, string field, Kind kind, float now) { Ability = ability; Field = field; Kind = kind; Now = now; }
        }

        readonly string character;
        readonly Type ability;
        readonly SiegeHero hero; // null outside a run
        // Puts a number into the text: (as it is now, as the champion has it on its own).
        readonly Func<string, string, string> write;
        readonly Action<Reading> read;
        readonly bool everything; // write what IfChanged leaves out as well

        KitNumbers(string character, Type ability, SiegeHero hero, Func<string, string, string> write, Action<Reading> read, bool everything)
        {
            this.character = character;
            this.ability = ability;
            this.hero = hero;
            this.write = write;
            this.read = read;
            this.everything = everything;
        }

        // The champion as it is everywhere but in a run. `character` as in CharacterStats.Identify.
        public static KitNumbers Own(string character, Type ability, Func<string, string, string> write = null, Action<Reading> read = null, bool everything = false)
            => new KitNumbers(character, ability, null, write ?? ((now, own) => now), read, everything);

        // The champion as this hero plays it at the moment.
        public static KitNumbers Live(SiegeHero hero, string character, Type ability, Func<string, string, string> write, Action<Reading> read = null, bool everything = false)
            => new KitNumbers(character, ability, hero, write, read, everything);

        // --- Asking for a number --------------------------------------------------------------------------------------------

        public Number this[string field] => Get(field, Kind.Plain, "0.##");
        public Number Basic(string field) => Get(field, Kind.Basic, "0.#");
        public Number Damage(string field) => Get(field, Kind.Damage, "0.#");
        public Number Heal(string field) => Get(field, Kind.Heal, "0.#");
        public Number HealShare(string field) => Get(field, Kind.HealShare, "0.#").Percent;
        public Number Shield(string field) => Get(field, Kind.Shield, "0.#");
        public Number Cooldown(string field = "cooldown") => Get(field, Kind.Cooldown, "0.##");
        public Number Recharge(string field) => Get(field, Kind.Recharge, "0.##");
        public Number Swing(string field) => Get(field, Kind.Swing, "0.##");
        // A rule of the game, the same for everyone and always.
        public Number Const(float value) => new Number(this, value, value, "0.##", false);

        // The same for another ability of the champion.
        public KitNumbers Of<T>() where T : Ability => new KitNumbers(character, typeof(T), hero, write, read, everything);

        // For what is only worth a line once an upgrade has changed it.
        public string IfChanged(string field, Func<Number, string> text)
        {
            Number number = this[field];
            return everything || number.Changed ? text(number) : "";
        }

        // Stats in a row, leaving out the empty ones.
        public static string Join(params string[] parts) => string.Join("  |  ", Array.FindAll(parts, p => !string.IsNullOrEmpty(p)));

        Number Get(string field, Kind kind, string format)
        {
            float own = CharacterStats.OwnValue(character, ability, field), now = own;
            if (hero != null && hero.GetComponent(ability) is Ability on)
                now = Convert.ToSingle(SiegeRankTable.FindField(ability, field).GetValue(on)) * Scale(hero, on, kind);
            read?.Invoke(new Reading(ability, field, kind, now));
            return new Number(this, now, own, format, false);
        }

        // --- What a run does to it ------------------------------------------------------------------------------------------

        public static float Scale(SiegeHero hero, Ability on, Kind kind)
        {
            switch (kind)
            {
                case Kind.Basic: return hero.StandingDealtScale(true);
                case Kind.Damage: return hero.StandingDealtScale(false);
                case Kind.Heal: return SiegeHero.HealingScale(hero.gameObject);
                case Kind.HealShare: return SiegeHero.HealingScale(hero.gameObject) / hero.StandingDealtScale(false);
                case Kind.Shield: return hero.GetComponent<Combat.Health>().ShieldScale;
                case Kind.Cooldown: return on.RunCooldownScale / on.RunAttackSpeed;
                case Kind.Recharge: return on.RunCooldownScale;
                case Kind.Swing: return 1f / on.RunAttackSpeed;
                default: return 1f;
            }
        }

        // The same for a field by its name, as the lines about ranks and cards need it: they give the numbers the tooltip does.
        public static float Scale(SiegeHero hero, Ability on, string field) => Scale(hero, on, KindOf(on.GetType(), field));

        static Dictionary<(Type, string), Kind> kinds;

        // What kind of number a field is, according to the texts that use it. The first that says more than "a number" counts.
        public static Kind KindOf(Type ability, string field)
        {
            if (kinds == null)
            {
                var found = new Dictionary<(Type, string), Kind>();
                foreach (CharacterSelectView.CharacterInfo info in CharacterSelectView.Roster)
                    foreach (CharacterSelectView.AbilityInfo a in info.AllAbilities)
                        if (a.ability != null)
                            a.Write(Own(a.character, a.ability, null, r =>
                            {
                                if (!found.TryGetValue((r.Ability, r.Field), out Kind known) || known == Kind.Plain) found[(r.Ability, r.Field)] = r.Kind;
                            }, true), out _, out _);
                kinds = found;
            }
            return kinds.TryGetValue((ability, field), out Kind kind) ? kind : Kind.Plain;
        }

        // --- A number in a text ---------------------------------------------------------------------------------------------

        public readonly struct Number
        {
            readonly KitNumbers from;
            readonly string format;
            readonly bool percent;
            public readonly float Now, Own;

            public Number(KitNumbers from, float now, float own, string format, bool percent)
            {
                this.from = from;
                Now = now;
                Own = own;
                this.format = format;
                this.percent = percent;
            }

            public bool Changed => Text(Now) != Text(Own);

            string Text(float value) => (percent ? value * 100f : value).ToString(percent ? "0.#" : format, CultureInfo.InvariantCulture) + (percent ? "%" : "");
            string Write(Func<float, string> text) => from.write(text(Now), text(Own));

            public override string ToString() => Write(Text);

            public Number Percent => new Number(from, Now, Own, format, true);

            // --- In words ---

            static readonly string[] counts = { "no", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten", "eleven", "twelve" };
            static readonly string[] orders = { "", "first", "second", "third", "fourth", "fifth", "sixth", "seventh", "eighth", "ninth", "tenth", "eleventh", "twelfth" };

            static string InWords(string[] words, float value)
            {
                int whole = Mathf.RoundToInt(value);
                return whole >= 0 && whole < words.Length ? words[whole] : whole.ToString(CultureInfo.InvariantCulture);
            }

            public string Word => Write(v => InWords(counts, v));
            public string WordUp => Write(v => InWords(counts, v) is string w ? char.ToUpperInvariant(w[0]) + w.Substring(1) : "");
            public string Ordinal => Write(v => InWords(orders, v));
            public string Nth => Write(v => Mathf.RoundToInt(v) switch { 1 => "1st", 2 => "2nd", 3 => "3rd", int n => n + "th" });
            // The plural of what the number counts.
            public string S => Mathf.RoundToInt(Now) == 1 ? "" : "s";

            // The words that fit one value of it ("halved" for 0.5), and what to write for any other, with {0} for the number.
            public string Say(float value, string words, string otherwise)
            {
                Number self = this;
                return Write(v => Mathf.Abs(v - value) < 0.0005f ? words : string.Format(CultureInfo.InvariantCulture, otherwise, self.Text(v)));
            }

            // --- Worked out from others: the first one says how it is written ---

            Number With(float now, float own) => new Number(from, now, own, format, percent);
            public static Number operator +(Number a, Number b) => a.With(a.Now + b.Now, a.Own + b.Own);
            public static Number operator -(Number a, Number b) => a.With(a.Now - b.Now, a.Own - b.Own);
            public static Number operator *(Number a, Number b) => a.With(a.Now * b.Now, a.Own * b.Own);
            public static Number operator +(Number a, float b) => a.With(a.Now + b, a.Own + b);
            public static Number operator +(float a, Number b) => b + a;
            public static Number operator -(Number a, float b) => a.With(a.Now - b, a.Own - b);
            public static Number operator -(float a, Number b) => b.With(a - b.Now, a - b.Own);
            public static Number operator *(Number a, float b) => a.With(a.Now * b, a.Own * b);
        }
    }
}
