using System.Collections.Generic;
using System.Globalization;
using Anathema.Abilities;
using Anathema.Player;
using UnityEngine;

namespace Anathema.Siege
{
    public enum SiegeRarity : byte { Common, Rare }

    // One number of one ability that a champion's own card changes. Every stack changes it by as much again.
    public readonly struct SiegeChange
    {
        public readonly string Ability, Field; // as in the stats JSON: the ability's class and the field's name
        public readonly float Amount;
        public readonly bool Share;            // a share of what the number is, rather than something added to it

        internal SiegeChange(string ability, string field, float amount, bool share)
        {
            Ability = ability;
            Field = field;
            Amount = amount;
            Share = share;
        }

        public bool IsCooldown => SiegeRankTable.IsCooldown(Field);
        internal string Words => Share ? SiegeBoonCatalog.P(Mathf.Abs(Amount)) : SiegeRanks.Value(Field, Mathf.Abs(Amount));
    }

    // One upgrade a player can be offered. Each of them improves the basic attack or an ability. Most belong to one champion
    // and change that ability's own numbers; the others are tied to a key instead, so every champion can use them.
    public sealed class SiegeBoon
    {
        public const string Abilities = "ABILITIES"; // for a card that works on more than one key

        public readonly int Id;
        public readonly string Name, Description, Slot; // Slot: LMB, RMB, Q, E, R, SPACE, F, EX or ABILITIES
        public readonly SiegeRarity Rarity;
        public readonly Color Tint;
        public readonly int MaxStacks;
        public readonly uint Unlock; // the SiegeProfile.Unlocks bit it needs; 0 = in the pool from the first run
        public readonly string Champion; // the only one it is offered to, as CharacterStats.Identify names them; null = anyone
        public readonly IReadOnlyList<SiegeChange> Changes; // applied by SiegeHero; empty for a card that does something of its own

        internal SiegeBoon(int id, string slot, SiegeRarity rarity, int maxStacks, uint unlock, Color tint, string name, string description,
            string champion = null, SiegeChange[] changes = null)
        {
            Champion = champion;
            Changes = changes ?? System.Array.Empty<SiegeChange>();
            Id = id;
            Slot = slot;
            Rarity = rarity;
            MaxStacks = maxStacks;
            Unlock = unlock;
            Tint = tint;
            Name = name;
            Description = description;
        }
    }

    // The numbers behind every upgrade. The cards are written from these, so card and effect can't disagree.
    // For scale: a champion's basic attack deals 10 to 20 about every 0.7 s, a swarmer has 11 health and a brute 180.
    // These are the numbers of a hero at level 1: ability damage from levels and equipment raises the damage, the healing,
    // the barriers and what the shrine is mended by. Shares (of damage, of cooldowns) stay as they are.
    public static class SiegeBoonTuning
    {
        // Upgrades that answer a key press do so at most this often, so an ability that fires in quick succession (or a
        // recast) sets them off once.
        public const float TriggerGap = 1f;

        public const float ShardDamage = 14f, ShardStack = 10f, ShardRadius = 4f;
        public const float BurnDamage = 5f, BurnStack = 3f, BurnTick = 0.5f, BurnSeconds = 4f, BurnRadius = 3f;
        public const float FrostDamage = 8f, FrostRadius = 5f, FrostSlow = 0.4f, FrostSeconds = 2.5f, FrostStack = 1f;
        public const float QuakeDamage = 30f, QuakeStack = 15f, QuakeLength = 10f, QuakeWidth = 2.4f;
        public const float RepulseDamage = 12f, RepulseRadius = 4f, RepulseDistance = 4f;
        public const float TranceSeconds = 6f, TranceDealt = 0.3f, TranceTaken = 0.2f;
        public const float WardAmount = 15f, WardStack = 10f, WardSeconds = 4f, WardGap = 3f;
        // Barriers share one pool: a grant with a low cap would cut down a bigger barrier already up, so these all use this.
        public const float BarrierCap = 40f;
        public const int WaveEvery = 3;
        public const float WaveDamage = 12f, WaveStack = 6f, WaveLength = 7f, WaveWidth = 2f;
        public const float ArcGap = 4f, ArcDamage = 12f, ArcRadius = 5f;
        public const int ArcTargets = 5, ArcStack = 3; // most of them swarmers, which one arc is more than enough for
        public const float OpportunistBonus = 0.2f, OpportunistStack = 0.1f;
        public const float BreakerStaggered = 0.4f, BreakerElite = 0.2f;
        public const float RiteBelow = 0.5f, RiteShare = 0.15f, RiteStack = 0.1f;
        public const float BastionSeconds = 2.5f, BastionTaken = 0.3f;
        public const float StepBonus = 0.2f, StepSeconds = 2f;
        public const float HandsCut = 0.15f, HandsStack = 0.1f;
        public const float ThornDamage = 18f, ThornRadius = 4f, ThornSlow = 0.3f, ThornSeconds = 2f;
        public const float DreadRadius = 8f, DreadSeconds = 2.5f;

        public const float SkyDamage = 25f, SkyStun = 0.6f, SkyRadius = 8f;
        public const int SkyTargets = 8;
        public const float GraspDamage = 10f, GraspRadius = 5f, GraspSeconds = 1.5f, GraspGap = 5f;
        public const float EchoDelay = 1f, EchoDamage = 35f, EchoRadius = 3f, EchoReach = 12f;
        public const int ReapEvery = 5;
        public const float ReapDamage = 22f, ReapRadius = 4.5f, ReapHeal = 2f, ReapHealMax = 20f;
        public const float CovenantMend = 12f, CovenantBarrier = 15f, CovenantRadius = 10f, CovenantSeconds = 4f, CovenantGap = 4f;
        public const float OathDealt = 0.4f, OathTaken = 0.25f;
        public const int FlowEvery = 3;
        public const float FlowSeconds = 1.2f;

        // Answers to a kill. A lone hero kills about 40 enemies in the first wave, 170 near the end and 50 to 110 beside a boss,
        // three or four in a second when it goes well: what one kill gives has to be small.
        public const float HarvestHeal = 1.5f, HarvestStack = 0.75f;
        public const float SpreeBonus = 0.02f, SpreeSeconds = 3f;
        public const int SpreeMost = 15;
        // The delay is what makes a chain of explosions ripple through a crowd instead of landing as one. It takes four
        // of them to fell a fresh swarmer, or any few kills would empty the field: a crowd has to be worn down first.
        public const float RemainsDamage = 2.5f, RemainsRadius = 2.5f, RemainsDelay = 0.15f;
        public const float MomentumSeconds = 0.1f; // late waves have about 300 kills in them
    }

    // Every upgrade there is, and the drawing of a player's cards.
    public static partial class SiegeBoonCatalog
    {
        // Ids travel between machines and index All. The champions' own cards follow these (SiegeBoonCatalog.Champions.cs).
        public const int ShardRing = 0, BurningGround = 1, FrostWave = 2, Aftershock = 3, Repulse = 4, BattleTrance = 5, SpellWard = 6,
                         RendingWave = 7, ArcLightning = 8, Opportunist = 9, BreakersEye = 10, BloodRite = 11, LastBastion = 12,
                         Quickstep = 13, PractisedHands = 14, ThornBurst = 15, Dread = 16,
                         Overflow = 17, Skyfall = 18, WintersGrasp = 19, EchoingBlast = 20, ReapersCircle = 21, KeepersCovenant = 22,
                         GlassOath = 23, KineticFlow = 24,
                         GrimHarvest = 25, KillingSpree = 26, VolatileRemains = 27, Momentum = 28;

        static readonly Color Steel = new Color(0.8f, 0.86f, 0.95f), Fire = new Color(1f, 0.5f, 0.15f), Frost = new Color(0.5f, 0.85f, 1f),
                              Earth = new Color(0.85f, 0.62f, 0.3f), Wind = new Color(0.7f, 1f, 0.8f), Gold = new Color(1f, 0.85f, 0.4f),
                              Ward = new Color(0.55f, 0.75f, 1f), Storm = new Color(0.65f, 0.6f, 1f), Blood = new Color(0.9f, 0.2f, 0.25f),
                              Thorn = new Color(0.5f, 0.85f, 0.35f);

        static readonly SiegeBoon[] all = Build();

        public static IReadOnlyList<SiegeBoon> All => all; // index == Id
        public static SiegeBoon Get(int id) => id >= 0 && id < all.Length ? all[id] : null;

        internal static string N(float value) => value.ToString("0.##", CultureInfo.InvariantCulture);
        internal static string P(float share) => Mathf.RoundToInt(share * 100f) + "%";

        static SiegeBoon[] Build()
        {
            var list = new List<SiegeBoon>();
            void Common(int id, string slot, int stacks, Color tint, string name, string text, uint unlock = 0u) =>
                Add(new SiegeBoon(id, slot, SiegeRarity.Common, stacks, unlock, tint, name, text));
            void Rare(int id, string slot, Color tint, string name, string text, uint unlock = 0u) =>
                Add(new SiegeBoon(id, slot, SiegeRarity.Rare, 1, unlock, tint, name, text));
            void Add(SiegeBoon boon)
            {
                Debug.Assert(boon.Id == list.Count, "Boon ids must match their order: " + boon.Name);
                list.Add(boon);
            }

            Common(ShardRing, "RMB", 2, Steel, "Shard Ring",
                $"RMB also releases a ring of shards: {N(SiegeBoonTuning.ShardDamage)} damage within {N(SiegeBoonTuning.ShardRadius)} m. Second stack: +{N(SiegeBoonTuning.ShardStack)} damage.");
            Common(BurningGround, "Q", 2, Fire, "Burning Ground",
                $"Q sets the ground under you alight for {N(SiegeBoonTuning.BurnSeconds)} s: {N(SiegeBoonTuning.BurnDamage)} damage every {N(SiegeBoonTuning.BurnTick)} s within {N(SiegeBoonTuning.BurnRadius)} m. Second stack: +{N(SiegeBoonTuning.BurnStack)}.");
            Common(FrostWave, "E", 2, Frost, "Frost Wave",
                $"E deals {N(SiegeBoonTuning.FrostDamage)} damage within {N(SiegeBoonTuning.FrostRadius)} m and slows by {P(SiegeBoonTuning.FrostSlow)} for {N(SiegeBoonTuning.FrostSeconds)} s. Second stack: +{N(SiegeBoonTuning.FrostStack)} s.");
            Common(Aftershock, "R", 2, Earth, "Aftershock",
                $"R sends a {N(SiegeBoonTuning.QuakeLength)} m shockwave along your aim: {N(SiegeBoonTuning.QuakeDamage)} damage. Second stack: +{N(SiegeBoonTuning.QuakeStack)} damage.");
            Common(Repulse, "SPACE", 1, Wind, "Repulse",
                $"Space deals {N(SiegeBoonTuning.RepulseDamage)} damage within {N(SiegeBoonTuning.RepulseRadius)} m and knocks enemies back {N(SiegeBoonTuning.RepulseDistance)} m. Bosses are not moved.");
            Common(BattleTrance, "F", 1, Gold, "Battle Trance",
                $"For {N(SiegeBoonTuning.TranceSeconds)} s after F, you deal {P(SiegeBoonTuning.TranceDealt)} more damage and take {P(SiegeBoonTuning.TranceTaken)} less.");
            Common(SpellWard, "EX", 2, Ward, "Spell Ward",
                $"EX abilities grant you a {N(SiegeBoonTuning.WardAmount)} health barrier for {N(SiegeBoonTuning.WardSeconds)} s, once every {N(SiegeBoonTuning.WardGap)} s. Second stack: +{N(SiegeBoonTuning.WardStack)}.");
            Common(RendingWave, "LMB", 2, Steel, "Rending Wave",
                $"Every {Nth(SiegeBoonTuning.WaveEvery)} LMB sends a {N(SiegeBoonTuning.WaveLength)} m wave along your aim: {N(SiegeBoonTuning.WaveDamage)} damage. Second stack: +{N(SiegeBoonTuning.WaveStack)} damage.");
            Common(ArcLightning, "LMB", 2, Storm, "Arc Lightning",
                $"Every {N(SiegeBoonTuning.ArcGap)} s, an LMB hit arcs to {SiegeBoonTuning.ArcTargets} other enemies within {N(SiegeBoonTuning.ArcRadius)} m for {N(SiegeBoonTuning.ArcDamage)} damage. Second stack: +{SiegeBoonTuning.ArcStack} enemies.");
            Common(Opportunist, "LMB", 2, Earth, "Opportunist",
                $"LMB deals {P(SiegeBoonTuning.OpportunistBonus)} more damage to stunned, rooted or slowed enemies. Second stack: +{P(SiegeBoonTuning.OpportunistStack)}.");
            Common(BreakersEye, SiegeBoon.Abilities, 1, Gold, "Breaker's Eye",
                $"Your abilities deal {P(SiegeBoonTuning.BreakerStaggered)} more damage to staggered bosses and {P(SiegeBoonTuning.BreakerElite)} more to elites.", SiegeProfile.FirstBoss);
            Common(BloodRite, "LMB", 2, Blood, "Blood Rite",
                $"Below {P(SiegeBoonTuning.RiteBelow)} health, LMB hits restore healable health equal to {P(SiegeBoonTuning.RiteShare)} of the damage. Second stack: +{P(SiegeBoonTuning.RiteStack)}.");
            Common(LastBastion, "SPACE", 1, Steel, "Last Bastion",
                $"For {N(SiegeBoonTuning.BastionSeconds)} s after Space, you take {P(SiegeBoonTuning.BastionTaken)} less damage.");
            Common(Quickstep, SiegeBoon.Abilities, 1, Wind, "Quickstep",
                $"Using Q, E or R increases your movement speed by {P(SiegeBoonTuning.StepBonus)} for {N(SiegeBoonTuning.StepSeconds)} s.");
            Common(PractisedHands, SiegeBoon.Abilities, 2, Wind, "Practised Hands",
                $"The cooldowns of Q and E are {P(SiegeBoonTuning.HandsCut)} shorter. Second stack: a further {P(SiegeBoonTuning.HandsStack)}.", SiegeProfile.Champions);
            Common(ThornBurst, "SPACE", 1, Thorn, "Thorn Burst",
                $"Space deals {N(SiegeBoonTuning.ThornDamage)} damage within {N(SiegeBoonTuning.ThornRadius)} m and slows by {P(SiegeBoonTuning.ThornSlow)} for {N(SiegeBoonTuning.ThornSeconds)} s.", SiegeProfile.WaveEight);
            Common(Dread, "F", 1, Storm, "Dread",
                $"F makes enemies within {N(SiegeBoonTuning.DreadRadius)} m flee for {N(SiegeBoonTuning.DreadSeconds)} s. Bosses ignore it.");

            Rare(Overflow, "F", Storm, "Overflow",
                "F resets the cooldowns of RMB, Q, E, R and Space.");
            Rare(Skyfall, "R", Storm, "Skyfall",
                $"R strikes the {SiegeBoonTuning.SkyTargets} enemies nearest your aim (within {N(SiegeBoonTuning.SkyRadius)} m, and {SiegeReach.Words}): {N(SiegeBoonTuning.SkyDamage)} damage and a {N(SiegeBoonTuning.SkyStun)} s stun.", SiegeProfile.Victory);
            Rare(WintersGrasp, "E", Frost, "Winter's Grasp",
                $"E roots enemies within {N(SiegeBoonTuning.GraspRadius)} m for {N(SiegeBoonTuning.GraspSeconds)} s and deals {N(SiegeBoonTuning.GraspDamage)} damage. Once every {N(SiegeBoonTuning.GraspGap)} s.");
            Rare(EchoingBlast, "RMB", Fire, "Echoing Blast",
                $"{N(SiegeBoonTuning.EchoDelay)} s after RMB, the point you aimed at explodes: {N(SiegeBoonTuning.EchoDamage)} damage within {N(SiegeBoonTuning.EchoRadius)} m.");
            Rare(ReapersCircle, "LMB", Blood, "Reaper's Circle",
                $"Every {Nth(SiegeBoonTuning.ReapEvery)} LMB deals {N(SiegeBoonTuning.ReapDamage)} within {N(SiegeBoonTuning.ReapRadius)} m and restores {N(SiegeBoonTuning.ReapHeal)} healable health per enemy hit, up to {N(SiegeBoonTuning.ReapHealMax)}.");
            Rare(KeepersCovenant, "EX", Gold, "Keeper's Covenant",
                $"Every {N(SiegeBoonTuning.CovenantGap)} s, an EX ability mends the shrine by {N(SiegeBoonTuning.CovenantMend)} and gives allies within {N(SiegeBoonTuning.CovenantRadius)} m a {N(SiegeBoonTuning.CovenantBarrier)} health barrier.");
            Rare(GlassOath, SiegeBoon.Abilities, Blood, "Glass Oath",
                $"Your abilities deal {P(SiegeBoonTuning.OathDealt)} more damage, and you take {P(SiegeBoonTuning.OathTaken)} more damage.", SiegeProfile.CursedVictory);
            Rare(KineticFlow, "LMB", Wind, "Kinetic Flow",
                $"Every {Nth(SiegeBoonTuning.FlowEvery)} LMB reduces the remaining cooldowns of Q, E and R by {N(SiegeBoonTuning.FlowSeconds)} s.", SiegeProfile.SoloVictory);

            // On-kill payoffs belong to this mode only. In the arena the first kill usually decides the round.
            Common(GrimHarvest, "LMB", 2, Blood, "Grim Harvest",
                $"Each enemy killed by LMB restores {N(SiegeBoonTuning.HarvestHeal)} healable health. Second stack: +{N(SiegeBoonTuning.HarvestStack)}.");
            Common(KillingSpree, "LMB", 1, Fire, "Killing Spree",
                $"Each kill increases LMB damage by {P(SiegeBoonTuning.SpreeBonus)}, up to {P(SiegeBoonTuning.SpreeBonus * SiegeBoonTuning.SpreeMost)}. The bonus ends {N(SiegeBoonTuning.SpreeSeconds)} s after your last kill.");
            Rare(VolatileRemains, SiegeBoon.Abilities, Fire, "Volatile Remains",
                $"Enemies your abilities kill explode for {N(SiegeBoonTuning.RemainsDamage)} damage within {N(SiegeBoonTuning.RemainsRadius)} m, and chain within {SiegeReach.Words}.");
            Rare(Momentum, SiegeBoon.Abilities, Wind, "Momentum",
                $"Each kill reduces the remaining cooldowns of Q, E and R by {N(SiegeBoonTuning.MomentumSeconds)} s.");

            AddChampions(list);
            return list.ToArray();
        }

        static string Nth(int n) => n + (n == 2 ? "nd" : n == 3 ? "rd" : "th");

        // --- Drawing cards ----------------------------------------------------------------------------------------------

        const float CommonWeight = 4f, RareWeight = 1f;
        const float OwnedWeight = 0.6f;    // a further stack of something already taken...
        const float BuildWeight = 2f;      // ...but a champion's own card comes up more, so a run can be built around it
        const float SameSlotWeight = 0.2f; // a second card for a key that is already on offer
        public const int OwnCards = 2;     // the first so many cards are the champion's own

        // Server: `count` different cards this player can take, fewer only when nothing else is left. Commons come up more
        // often; `withRare` makes sure of at least one rare. A card that only improves abilities the hero hasn't learned comes
        // after all the others. Without a player, only the cards any champion can use are drawn.
        public static int[] Roll(SiegeBoons owned, int count, uint unlocks, bool withRare, System.Random random)
        {
            string champion = owned != null ? CharacterStats.Identify(owned.gameObject) : null;
            List<SiegeBoon> pool = new List<SiegeBoon>(), later = new List<SiegeBoon>();
            foreach (SiegeBoon boon in all)
                if ((boon.Unlock & ~unlocks) == 0 && (boon.Champion == null || boon.Champion == champion)
                    && (owned == null || (owned.Count(boon.Id) < boon.MaxStacks && Usable(owned, boon.Slot))))
                    (owned == null || Learned(owned, boon) ? pool : later).Add(boon);

            var cards = new List<int>();
            var slots = new HashSet<string>();
            bool rareYet = false;
            while (cards.Count < count && pool.Count + later.Count > 0)
            {
                if (pool.Count == 0) (pool, later) = (later, pool);
                List<SiegeBoon> from = pool;
                if (withRare && !rareYet && cards.Count == count - 1) from = Only(b => b.Rarity == SiegeRarity.Rare);
                else if (cards.Count < OwnCards) from = Only(b => b.Champion != null);

                float total = 0f;
                foreach (SiegeBoon boon in from) total += Weight(boon);
                float at = (float)random.NextDouble() * total;
                SiegeBoon chosen = null;
                foreach (SiegeBoon boon in from)
                {
                    chosen = boon; // the last one stands if rounding runs past the end
                    at -= Weight(boon);
                    if (at < 0f) break;
                }
                cards.Add(chosen.Id);
                rareYet |= chosen.Rarity == SiegeRarity.Rare;
                if (chosen.Slot != SiegeBoon.Abilities) slots.Add(chosen.Slot);
                pool.Remove(chosen);
            }
            return cards.ToArray();

            // Those that fit, or everything when none does.
            List<SiegeBoon> Only(System.Predicate<SiegeBoon> fits)
            {
                List<SiegeBoon> some = pool.FindAll(fits);
                return some.Count > 0 ? some : pool;
            }

            float Weight(SiegeBoon boon)
            {
                float weight = boon.Rarity == SiegeRarity.Rare ? RareWeight : CommonWeight;
                if (owned != null && owned.Count(boon.Id) > 0) weight *= boon.Champion != null ? BuildWeight : OwnedWeight;
                if (slots.Contains(boon.Slot)) weight *= SameSlotWeight;
                return weight;
            }
        }

        // A card for a key this champion has nothing on would be a wasted pick.
        static bool Usable(SiegeBoons owned, string slot)
        {
            if (slot == SiegeBoon.Abilities) return true;
            Ability[] abilities = owned.GetComponents<Ability>();
            if (abilities.Length == 0) return true;
            foreach (Ability a in abilities)
                if (slot == "EX" ? a.ExCost > 0f || a.ExSibling != null : SiegeBoons.SlotOf(a) == slot) return true;
            return false;
        }

        // Whether the hero has learned any ability this card does something for.
        static bool Learned(SiegeBoons owned, SiegeBoon boon)
        {
            foreach (Ability a in owned.GetComponents<Ability>())
                if (!a.RunLocked && Improves(boon, a)) return true;
            return owned.GetComponent<Ability>() == null;
        }

        static bool Improves(SiegeBoon boon, Ability ability)
        {
            string slot = SiegeBoons.SlotOf(ability);
            switch (boon.Id)
            {
                case PractisedHands: return slot == "Q" || slot == "E";
                case Quickstep: case KineticFlow: case Momentum: return slot == "Q" || slot == "E" || slot == "R";
            }
            switch (boon.Slot)
            {
                case SiegeBoon.Abilities: return slot != "LMB";
                case "EX": return ability.ExCost > 0f || ability.ExSibling != null;
                default: return boon.Slot == slot;
            }
        }
    }
}
