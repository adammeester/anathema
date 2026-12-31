using System.Collections.Generic;
using System.Reflection;
using System.Text;
using Anathema.Abilities;
using Anathema.Combat;
using Anathema.Net;
using Anathema.Player;
using UnityEngine;

namespace Anathema.Siege
{
    // The hero's ability ranks (rules in SiegeRanks). The server's copy grants them; every copy applies them to its own
    // abilities, since the owner times cooldowns, the server deals the damage and the others replay ranges and durations.
    // The three attributes (SiegeAttributes) are ranked the same way, on the slots after the abilities'.
    public partial class SiegeHero
    {
        const int Slots = SiegeRanks.Count + SiegeAttributes.Count; // the abilities' keys, then the attributes
        const int BasicBit = 1 << Slots; // the left button in `heldKeys`, next to the slots

        readonly int[] ranks = new int[Slots];
        readonly bool[] present = new bool[Slots]; // the keys this champion has an ability on, and every attribute
        readonly float[] learnedAt = new float[Slots];
        int ultimate; // index of the key that follows the ultimate's rules

        public SiegeAttribute Primary { get; private set; } = SiegeAttribute.None; // the attribute that grows fastest and raises LMB damage
        int heldKeys; // keys and buttons that spent a point (or tried to) and haven't been let go of since

        // One number of one ability that a rank, an upgrade card or both improve.
        sealed class Improved
        {
            public Ability On;
            public int Slot;                 // -1 for the basic attack, which has no ranks
            public SiegeRankTable.Gain Gain; // names no field when only cards improve it
            public FieldInfo Field;
            public float Was;                // without either
            public float Wrote = float.NaN;  // what was left in the field, to notice anything else changing it
            public float CardScale = 1f, CardAdd;

            public bool Ranked => Gain.Field != null;
            public bool IsCooldown => SiegeRankTable.IsCooldown(Field.Name);
        }

        readonly List<Improved> improved = new List<Improved>();

        // --- What is known ----------------------------------------------------------------------------------------------------

        public bool HasSlot(int slot) => present[slot];
        public bool IsUltimate(int slot) => slot == ultimate;
        public int MaxRankOf(int slot) => SiegeAttributes.IsSlot(slot) ? SiegeAttributes.MaxRank : SiegeRanks.MaxRankOf(IsUltimate(slot));
        public int RankOf(int slot) => ranks[slot];
        public int PackedRanks => SiegeRanks.Pack(ranks); // as they are sent
        public int PackedAttributes => SiegeAttributes.Pack(ranks);
        // The basic attack, and anything else that takes no points, is always known.
        public bool Knows(string slot) => SiegeRanks.IndexOf(slot) is int i && (i < 0 || !present[i] || ranks[i] > 0);
        // How long ago the last rank came, for the flash on its icon.
        public float SinceLearned(int slot) => learnedAt[slot] > 0f ? Time.time - learnedAt[slot] : float.PositiveInfinity;

        // The hero level the next rank needs, 0 when there is none left or it needs none, as an attribute's.
        public int NextRankLevel(int slot) => ranks[slot] >= MaxRankOf(slot) || SiegeAttributes.IsSlot(slot) ? 0
            : SiegeRanks.LevelFor(IsUltimate(slot), ranks[slot] + 1);

        // Attributes are what points are for once no ability can take one: until then they only grow with levels.
        public bool AbilitiesMaxed
        {
            get
            {
                for (int i = 0; i < SiegeRanks.Count; i++) if (present[i] && ranks[i] < MaxRankOf(i)) return false;
                return true;
            }
        }

        // An attribute's points: those bought with ranks, those of the equipment, and all of them.
        int BoughtPoints(int attribute) => ranks[SiegeAttributes.SlotOf(attribute)] * SiegeAttributes.RankPoints(attribute);
        public int ItemPoints(int attribute) => Mathf.RoundToInt(SiegeAttributes.PointsIn(Items.Total, attribute));
        public int PointsOf(int attribute) => SiegeAttributes.PerLevel(attribute, Primary) * (Level - 1) + BoughtPoints(attribute) + ItemPoints(attribute);

        // Attack speed has a limit, and what levels and ranks give of it a lower one. Beyond either a rank of Agility does nothing
        // more, except for an Agility hero: its LMB damage still rises.
        bool AtMaxGrownAttackSpeed => Grown.AttackSpeed > SiegeAttributes.MaxGrownAttackSpeed(Primary) - 0.0005f;
        bool FastestByRanks(int slot) => slot == SiegeAttributes.SlotOf((int)SiegeAttribute.Agility) && (AtMaxAttackSpeed || AtMaxGrownAttackSpeed);
        bool Wasted(int slot) => FastestByRanks(slot) && Primary != SiegeAttribute.Agility;

        // What another rank of this attribute gives, with no more attack speed than its limits leave room for.
        SiegeStats NextRankGives(int attribute)
        {
            SiegeStats s = SiegeAttributes.Worth(attribute, SiegeAttributes.RankPoints(attribute), Primary);
            float room = Mathf.Min(SiegeAttributes.MaxGrownAttackSpeed(Primary) - Grown.AttackSpeed, MaxAttackSpeed - Stats.AttackSpeed);
            s.AttackSpeed = Mathf.Min(s.AttackSpeed, Mathf.Max(0f, room));
            return s;
        }

        // Whether a point has been spent yet.
        public bool HasLearned
        {
            get
            {
                for (int i = 0; i < Slots; i++) if (ranks[i] > SiegeRanks.FreeRank(i)) return true;
                return false;
            }
        }

        public int Points
        {
            get
            {
                int spent = 0;
                for (int i = 0; i < Slots; i++) spent += Mathf.Max(0, ranks[i] - SiegeRanks.FreeRank(i));
                return Mathf.Max(0, Level + Passives.ExtraPoints - spent);
            }
        }

        public bool CanLearn(int slot) => present[slot] && Points > 0 && ranks[slot] < MaxRankOf(slot) && Level >= NextRankLevel(slot)
            && (!SiegeAttributes.IsSlot(slot) || (AbilitiesMaxed && !Wasted(slot)))
            && (SiegeGame.Current == null || !SiegeGame.Current.Finished);

        // --- Spending ---------------------------------------------------------------------------------------------------------

        // The owner's machine (or the server for its own player): asks for the next rank on this key.
        public void AskLearn(int slot)
        {
            if (!CanLearn(slot)) return;
            int request = SiegeRanks.Request(slot, ranks[slot] + 1);
            if (health.IsAuthority) ServerLearn(request);
            else if (NetGame.Instance != null) NetGame.Instance.SiegeSendLearn(request);
        }

        // Server: grants a request if it is for exactly the next rank and the hero has the point and the level for it.
        public bool ServerLearn(int request)
        {
            int slot = SiegeRanks.RequestSlot(request);
            if (slot >= Slots || SiegeRanks.RequestRank(request) != ranks[slot] + 1 || !CanLearn(slot)) return false;
            SetRank(slot, ranks[slot] + 1);
            Changed();
            return true;
        }

        // Server: every ability (no attribute) at `rank`, or its highest if lower, whatever the level and points. For tests and
        // probes.
        public void GrantRanks(int rank = SiegeRanks.MaxRank)
        {
            for (int i = 0; i < SiegeRanks.Count; i++)
                if (present[i]) SetRank(i, Mathf.Clamp(rank, SiegeRanks.FreeRank(i), MaxRankOf(i)));
            Changed();
        }

        void SetRank(int slot, int rank)
        {
            if (rank > ranks[slot])
            {
                learnedAt[slot] = Time.time;
                if (player != null && player.IsOwner) Sfx.PlayAt(Sfx.CounterHit, transform.position, 0.4f, 1.6f, 1.7f);
            }
            ranks[slot] = rank;
        }

        // --- Keys and clicks (the owner's machine) ----------------------------------------------------------------------------

        // Alt or Ctrl and an ability's key spend a point on it (1, 2 and 3 are the attributes), and so does a click on its plus.
        // None of these may also use the ability, now or while the key stays down, so whatever is pressed here belongs to this
        // until it is let go of.
        void ReadLearnKeys()
        {
            for (int i = 0; i < Slots; i++)
                if (!Held(i)) heldKeys &= ~(1 << i);
            if (!Input.GetMouseButton(0)) heldKeys &= ~BasicBit;

            if (Clicking(out int clicked))
            {
                heldKeys |= BasicBit;
                AskLearn(clicked);
            }
            for (int i = 0; i < Slots; i++)
            {
                if (!present[i] || !Pressed(i) || !Spending(i)) continue;
                heldKeys |= 1 << i;
                AskLearn(i);
            }
        }

        // Ability.RunKeyTaken. Abilities may read their keys before this component does in a frame, so it answers from the
        // keys themselves as well as from what is remembered.
        bool KeyTaken(string slot)
        {
            if (slot == "LMB") return (heldKeys & BasicBit) != 0 || Clicking(out _);
            int i = SiegeRanks.IndexOf(slot);
            return i >= 0 && KeyTaken(i);
        }

        bool KeyTaken(int slot) => (heldKeys & (1 << slot)) != 0 || Spending(slot);
        // The same for an attribute's number key, which also picks upgrade and vote cards.
        public bool TakesNumber(int attribute) => KeyTaken(SiegeAttributes.SlotOf(attribute));

        bool Spending(int slot) => !NetGame.SiegeKeysBusy
            && SpendsPoint(Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl), MouseAim.AltHeld, Pressed(slot), Points > 0, CanLearn(slot));

        // Ctrl does nothing else, so with a point in hand it never uses an ability. Alt is also held in the middle of a fight,
        // to read tooltips: with it, only a press on an ability that shows its plus goes to the point. Any other key, and one
        // that was already down before Alt, still uses its ability.
        public static bool SpendsPoint(bool ctrl, bool alt, bool pressed, bool hasPoint, bool canLearn) =>
            ctrl ? hasPoint : alt && pressed && canLearn;

        bool Clicking(out int slot)
        {
            slot = -1;
            return Input.GetMouseButtonDown(0) && !NetGame.MenuOpen && TryGetComponent(out PlayerHud hud) && hud.PointerOnLearnButton(out slot);
        }

        static readonly KeyCode[] keys = { KeyCode.Mouse1, KeyCode.Q, KeyCode.E, KeyCode.R, KeyCode.Space, KeyCode.F, KeyCode.Alpha1, KeyCode.Alpha2, KeyCode.Alpha3 };
        static bool Held(int slot) => Input.GetKey(keys[slot]);
        static bool Pressed(int slot) => Input.GetKeyDown(keys[slot]);

        // --- Applying them ----------------------------------------------------------------------------------------------------

        void FindRanked()
        {
            SiegeRankTable table = SiegeRankTable.For(gameObject);
            ultimate = SiegeRanks.IndexOf(table.Ultimate);
            Primary = table.Primary;
            foreach (Ability a in GetComponents<Ability>())
            {
                a.SiegeRules = true;
                int slot = SiegeRanks.IndexOf(SiegeBoons.SlotOf(a));
                if (slot < 0) continue;
                present[slot] = true;
                a.RunKeyTaken = KeyTaken;
                if (!table.Abilities.TryGetValue(a.GetType().Name, out var gains)) continue;
                foreach (SiegeRankTable.Gain gain in gains)
                    if (SiegeRankTable.FindField(a.GetType(), gain.Field) is FieldInfo field)
                        improved.Add(new Improved { On = a, Slot = slot, Gain = gain, Field = field });
            }
            foreach (Ability a in GetComponents<Ability>())
                if (SiegeBoons.SlotOf(a) == "LMB") a.RunKeyTaken = KeyTaken;
            for (int i = 0; i < SiegeRanks.Count; i++) ranks[i] = SiegeRanks.FreeRank(i);
            for (int i = 0; i < SiegeAttributes.Count; i++) present[SiegeAttributes.SlotOf(i)] = true;
        }

        // Ranks and upgrade cards write the same fields, so they are worked out together. Fields are changed by ratio, so
        // anything else that scales the same one combines with them in either order.
        void ApplyRanks()
        {
            foreach (Ability a in GetComponents<Ability>()) a.RunLocked = !Knows(SiegeBoons.SlotOf(a));
            TryGetComponent(out SiegeBoons boons);
            if (boons != null) FindChanged(boons);
            foreach (Improved i in improved)
            {
                if (i.IsCooldown) continue;
                if (boons != null) boons.ChangeTo(i.On.GetType().Name, i.Field.Name, out i.CardScale, out i.CardAdd);
                Rescale(i, ValueAt(i, i.Ranked ? ranks[i.Slot] : 1));
            }
        }

        // The numbers only a card improves are taken up as it is taken.
        void FindChanged(SiegeBoons boons)
        {
            foreach (int id in boons.Taken)
                foreach (SiegeChange change in SiegeBoonCatalog.Get(id).Changes)
                {
                    if (change.IsCooldown || improved.Exists(i => i.Field.Name == change.Field && i.On.GetType().Name == change.Ability)) continue;
                    foreach (Ability a in GetComponents<Ability>())
                        if (a.GetType().Name == change.Ability && SiegeRankTable.FindField(a.GetType(), change.Field) is FieldInfo field)
                            improved.Add(new Improved { On = a, Slot = SiegeRanks.IndexOf(SiegeBoons.SlotOf(a)), Field = field });
                }
        }

        void RemoveRanks()
        {
            foreach (Improved i in improved)
                if (!i.IsCooldown && i.On != null) Rescale(i, Unranked(i));
            foreach (Ability a in GetComponents<Ability>())
            {
                a.RunLocked = false;
                a.SiegeRules = false;
                a.RunKeyTaken = null;
            }
        }

        static void Rescale(Improved i, float value)
        {
            i.Was = Unranked(i);
            i.Field.SetValue(i.On, i.Field.FieldType == typeof(int) ? Mathf.RoundToInt(value) : (object)value);
            i.Wrote = Read(i);
        }

        // The number as it would be without ranks and cards. What anything else has made of the field since stays in it.
        static float Unranked(Improved i)
        {
            float now = Read(i);
            if (float.IsNaN(i.Wrote) || i.Wrote == 0f) return now;
            return now == i.Wrote ? i.Was : i.Was * now / i.Wrote;
        }

        // The number at this rank, with the cards taken.
        static float ValueAt(Improved i, int rank) => Unranked(i) * ScaleAt(i.Gain, rank) * i.CardScale + i.CardAdd;

        static float Read(Improved i) => System.Convert.ToSingle(i.Field.GetValue(i.On));

        static float ScaleAt(SiegeRankTable.Gain gain, int rank) => 1f + gain.Share * Mathf.Max(0, rank - 1);

        float RankCooldown(Ability a)
        {
            foreach (Improved i in improved)
                if (i.On == a && i.IsCooldown) return ScaleAt(i.Gain, ranks[i.Slot]);
            return 1f;
        }

        // --- Words ------------------------------------------------------------------------------------------------------------

        // What the next rank of this key changes: "Rank 2: damage 16 > 18.4, cooldown 5 s > 4.8 s". The numbers are the
        // tooltip's (KitNumbers): with what upgrade cards, attributes, levels and equipment make of them.
        public string DescribeNext(int slot)
        {
            int next = ranks[slot] + 1;
            if (SiegeAttributes.IsSlot(slot))
            {
                int most = Mathf.RoundToInt(MaxAttackSpeed * 100f), own = Mathf.RoundToInt(SiegeAttributes.MaxGrownAttackSpeed(Primary) * 100f);
                if (Wasted(slot))
                    return AtMaxAttackSpeed ? $"Attack speed is at its limit of +{most}%."
                        : $"Levels and ranks give at most +{own}% attack speed. Only equipment raises it further.";
                int attribute = SiegeAttributes.OfSlot(slot), points = SiegeAttributes.RankPoints(attribute);
                string gain = $"Rank {next}: +{points} {SiegeAttributes.Names[attribute]} ({SiegeStatKind.Describe(NextRankGives(attribute))}{(FastestByRanks(slot) ? " only" : "")}).";
                if (FastestByRanks(slot))
                    gain += AtMaxAttackSpeed ? $" Attack speed is at its limit of +{most}%."
                        : $" Levels and ranks give at most +{own}% attack speed.";
                return AbilitiesMaxed ? gain : $"{gain} Requires every ability at its highest rank.";
            }
            if (next > MaxRankOf(slot)) return $"Rank {ranks[slot]}: the highest rank.";
            var text = new StringBuilder($"Rank {next}: ");
            if (next == 1) text.Append(IsUltimate(slot) ? $"unlocks the ultimate ({UltimateCooldown:0} s cooldown, full energy bar)" : "unlocks the ability");
            else
            {
                bool first = true;
                foreach (Improved i in improved)
                {
                    if (i.Slot != slot || !i.Ranked) continue;
                    text.Append(first ? "" : ", ").Append(i.Gain.Ex ? "EX " : "").Append(SiegeRanks.Words(i.Gain.Field)).Append(' ')
                        .Append(SiegeRanks.Value(i.Gain.Field, ShownAt(i, next - 1))).Append(" > ")
                        .Append(SiegeRanks.Value(i.Gain.Field, ShownAt(i, next)));
                    first = false;
                }
            }
            text.Append('.');
            if (Level < NextRankLevel(slot)) text.Append($" Requires hero level {NextRankLevel(slot)}.");
            return text.ToString();
        }

        // The number at this rank as the tooltip would give it. A cooldown isn't written to its field: the run's scale of it has
        // the rank of now in it, along with everything else that shortens it.
        float ShownAt(Improved i, int rank) =>
            (i.IsCooldown ? Read(i) * ScaleAt(i.Gain, rank) / ScaleAt(i.Gain, ranks[i.Slot]) : ValueAt(i, rank)) * KitNumbers.Scale(this, i.On, i.Field.Name);

        // What one more stack of a champion's own card would change, a line for each number: "max jumps 2 > 3". Empty for any
        // other card. The numbers are the tooltip's here too.
        public string DescribeCard(SiegeBoon boon)
        {
            var text = new StringBuilder();
            foreach (SiegeChange change in boon.Changes)
                foreach (Ability a in GetComponents<Ability>())
                {
                    if (a.GetType().Name != change.Ability || !(SiegeRankTable.FindField(a.GetType(), change.Field) is FieldInfo field)) continue;
                    float scale = KitNumbers.Scale(this, a, change.Field), now = System.Convert.ToSingle(field.GetValue(a)) * scale;
                    float then = change.Share ? now * (1f + change.Amount) : now + change.Amount * scale;
                    text.Append(text.Length > 0 ? "\n" : "").Append(SiegeRanks.Words(change.Field)).Append(' ')
                        .Append(SiegeRanks.Value(change.Field, now)).Append(" > ").Append(SiegeRanks.Value(change.Field, then));
                }
            return text.ToString();
        }
    }
}
