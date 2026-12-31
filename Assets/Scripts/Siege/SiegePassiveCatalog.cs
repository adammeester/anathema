using System;
using System.Collections.Generic;
using UnityEngine;
using T = Anathema.Siege.SiegePassiveTuning;

namespace Anathema.Siege
{
    // One passive a champion can start every Siege run with, once it has been unlocked for them (PlayerAccount).
    public sealed class SiegePassive
    {
        public readonly int Id;            // saved in the account: never renumbered, new ones go at the end
        public readonly string Champion;   // whose own it is (the roster key), or null for one that any champion can unlock
        public readonly int Price;         // in PlayerAccount.Currency, paid once for each champion that is to have it
        public readonly string Name, Description, Picture; // Picture: under Resources
        public readonly Color Tint;

        internal SiegePassive(int id, string champion, int price, Color tint, string picture, string name, string description)
        {
            Id = id;
            Champion = champion;
            Price = price;
            Tint = tint;
            Picture = picture;
            Name = name;
            Description = description;
        }

        public bool Fits(string champion) => Champion == null ? !string.IsNullOrEmpty(champion) : Champion == champion;
    }

    // The numbers behind every passive; the texts are written from these, so a text and its effect can't disagree.
    //
    // For scale: a hero at level 1 has about 200 health, a basic attack deals 10 to 20 about every 0.7 s, a swarmer has 11
    // health and a brute 180, the first wave pays about 150 gold and tier 1 equipment costs 100 to 150. Three passives
    // together are meant to be worth about a tenth of that hero, so each is small and asks for something: a place to stand,
    // a target to choose, a moment to wait for. None of them scales with the wave: levels and equipment do that.
    public static class SiegePassiveTuning
    {
        // A win pays about 100. Six passives for one champion come to 680, or seven wins.
        public const int Small = 60, Medium = 120, Large = 200;

        // Any champion.
        public const int StartGold = 120;     // one piece of the cheaper tier 1 equipment, a break earlier
        public const float WaveEnergy = 35f;  // an EX ability, or a third of an ultimate
        public const float RestSeconds = 6f, RestBarrier = 15f, RestBarrierSeconds = 8f; // about four hits of a swarmer
        public const int ExtraPoints = 1;

        // Grey Knight.
        public const float CloseRange = 5f, CloseBonus = 0.2f;
        public const float AnswerStun = 1f, AnswerRadius = 4f, AnswerGap = 6f; // his counter can be up every 4 s
        // Khorne Berserker.
        public const float TrailHeal = 3f, TrailGap = 0.5f;
        public const float WoundDamage = 2f, WoundSeconds = 4f;
        // Plague Surgeon.
        public const float SharedRotRadius = 4f, SharedRotGap = 3f; // a stack lasts a little longer than that
        public const int PartingStacks = 2;
        public const float PartingRadius = 4f;
        // Psyker.
        public const float ArrivalRadius = 4f, ArrivalSeconds = 6f; // as long as Chain Lightning leaves them Charged
        public const float CurrentRadius = 8f, CurrentEach = 0.02f;
        public const int CurrentMost = 8;
        // Skitarii Ranger. Three rounds a shot, so six hits are two shots in a row.
        public const int PinningHits = 6;
        public const float PinningSlow = 0.4f, PinningSeconds = 1.5f;
        public const float ThroughFrom = 10f, ThroughReach = 4f, ThroughShare = 0.25f;
        // Hospitaller. Her tether burns every quarter second, so a target not burned for `HeldFor` has been let go.
        public const float HeldEach = 0.06f, HeldFor = 0.6f;
        public const int HeldMost = 2, GraceStacks = 3;
        // Mandrake.
        public const int VenomStacks = 2;
        public const float VenomRadius = 4f, VenomDamage = 1f, VenomSeconds = 4f; // the poison of his third strike
        public const float UnseenHeal = 5f, UnseenTick = 0.5f;
        // Bullgryn.
        public const float CoverRadius = 6f, CoverShare = 0.4f;
        public const float StoredShare = 0.5f, StoredMost = 40f, StoredRadius = 3.5f;
        // Sorcerer. The curse is the one his basic attack lays.
        public const float WakeRadius = 4f, WakeDamage = 10f, WakeSeconds = 3.5f;
        public const float PassOnRadius = 4f, PassOnGap = 3f;
        // Sanguinary Guard.
        public const int CrowdSize = 5;
        public const float CrowdBarrier = 15f, CrowdSeconds = 5f;
        // Ork Nob.
        public const float LoadedCut = 0.1f;
        public const float DareRadius = 5f, DareSeconds = 1.5f;

        // A cap of its own would cut down a bigger barrier already up, since all of them share one pool.
        public const float BarrierCap = SiegeBoonTuning.BarrierCap;
    }

    public static class SiegePassiveCatalog
    {
        public const int MaxEquipped = 3, PerChampion = 6;

        // Ids, as saved. Any champion's first, then two for each champion in roster order.
        public const int Purse = 0, Reserve = 1, SecondSkin = 2, HeadStart = 3,
                         PointBlank = 4, StunningReply = 5,
                         BloodTrail = 6, OpenWounds = 7,
                         SharedRot = 8, PartingGift = 9,
                         ChargedArrival = 10, LivingCurrent = 11,
                         PinningFire = 12, ThroughShot = 13,
                         BindingLight = 14, FaithRewarded = 15,
                         VenomousReply = 16, UnseenRecovery = 17,
                         ShrineCover = 18, StoredImpact = 19,
                         CursedWake = 20, WanderingCurse = 21,
                         FullChalice = 22, CrowdedArc = 23,
                         LoadedGuard = 24, ComeCloser = 25;

        static readonly SiegePassive[] all = Build();
        public static IReadOnlyList<SiegePassive> All => all;

        public static SiegePassive Get(int id) => id >= 0 && id < all.Length ? all[id] : null;

        // What this champion can unlock: their own two first, then the ones any champion can.
        public static List<SiegePassive> For(string champion)
        {
            var found = new List<SiegePassive>();
            foreach (SiegePassive p in all) if (p.Champion != null && p.Fits(champion)) found.Add(p);
            foreach (SiegePassive p in all) if (p.Champion == null && p.Fits(champion)) found.Add(p);
            return found;
        }

        // --- What a run is started with -----------------------------------------------------------------------------------

        // The passives this player has equipped on a champion, as far as this version of the game knows them.
        public static int[] Loadout(string champion)
        {
            var ids = new List<int>();
            foreach (int id in PlayerAccount.Equipped(champion))
                if (ids.Count < MaxEquipped && Get(id) is SiegePassive p && p.Fits(champion) && !ids.Contains(id)) ids.Add(id);
            return ids.ToArray();
        }

        // Whether a champion may start a run with these. What a player owns is only known to their own machine.
        public static bool Accepts(string champion, IReadOnlyList<int> ids)
        {
            if (ids == null || ids.Count > MaxEquipped) return false;
            for (int i = 0; i < ids.Count; i++)
            {
                SiegePassive p = Get(ids[i]);
                if (p == null || !p.Fits(champion)) return false;
                for (int j = 0; j < i; j++) if (ids[j] == ids[i]) return false;
            }
            return true;
        }

        // One number, as they are sent: a byte for each, one above its id. There is room for a fourth, which Accepts refuses.
        public static int Pack(IReadOnlyList<int> ids)
        {
            uint packed = 0;
            for (int i = 0; i < ids.Count && i < 4; i++) packed |= (uint)(ids[i] + 1 & 0xff) << (8 * i);
            return unchecked((int)packed);
        }

        public static int[] Unpack(int packed)
        {
            var ids = new List<int>();
            for (uint rest = unchecked((uint)packed); rest != 0; rest >>= 8)
                if ((rest & 0xff) != 0) ids.Add((int)(rest & 0xff) - 1);
            return ids.ToArray();
        }

        // --- The passives -------------------------------------------------------------------------------------------------

        static string N(float value) => SiegeBoonCatalog.N(value);
        static string P(float share) => SiegeBoonCatalog.P(share);

        static SiegePassive[] Build()
        {
            var list = new List<SiegePassive>();
            string champion = null;
            Color tint = default;

            void Any(int id, int price, Color color, string picture, string name, string text) =>
                Add(new SiegePassive(id, null, price, color, "SiegeItems/" + picture, name, text));
            void Of(string key, Color color)
            {
                champion = key;
                tint = color;
            }
            // Their own are drawn with the icon of the ability they build on.
            void Own(int id, int price, string icon, string name, string text) =>
                Add(new SiegePassive(id, champion, price, tint, $"AbilityIcons/{champion}/{icon}", name, text));
            void Add(SiegePassive passive)
            {
                if (passive.Id != list.Count) throw new InvalidOperationException($"{passive.Name} has the id {passive.Id} in place {list.Count}");
                list.Add(passive);
            }

            Any(Purse, T.Small, new Color(1f, 0.8f, 0.35f), "gold", "Starting Purse",
                $"Start each run with {T.StartGold} gold.");
            Any(Reserve, T.Small, new Color(0.55f, 0.75f, 1f), "chime", "Stored Energy",
                $"At the start of each wave, gain {N(T.WaveEnergy)} energy. Energy pays for EX abilities and your ultimate.");
            Any(SecondSkin, T.Medium, new Color(0.6f, 0.9f, 1f), "plate", "Second Skin",
                $"After {N(T.RestSeconds)} s without taking damage, gain a {N(T.RestBarrier)} health barrier for {N(T.RestBarrierSeconds)} s. It is renewed for as long as you take no damage.");
            Any(HeadStart, T.Medium, new Color(1f, 0.9f, 0.6f), "candle", "Head Start",
                $"Start each run with {T.ExtraPoints} additional ability point.");

            Of("GreyKnight", new Color(0.65f, 0.8f, 1f));
            Own(PointBlank, T.Medium, "BasicAttack", "Point Blank",
                $"LMB deals {P(T.CloseBonus)} more damage to enemies within {N(T.CloseRange)} m of you.");
            Own(StunningReply, T.Large, "InterceptorCounter", "Stunning Reply",
                $"When Space catches a hit, enemies within {N(T.AnswerRadius)} m are stunned for {N(T.AnswerStun)} s. Once every {N(T.AnswerGap)} s.");

            Of("KhorneBerserker", new Color(1f, 0.35f, 0.25f));
            Own(BloodTrail, T.Medium, "AxeToss", "Blood Trail",
                $"LMB hits on bleeding enemies restore {N(T.TrailHeal)} healable health to you, at most once every {N(T.TrailGap)} s. RMB, E and F cause bleeding once you have learned them.");
            Own(OpenWounds, T.Large, "AxeChop", "Open Wounds",
                $"At full Rage, LMB hits cause bleeding: {N(T.WoundDamage)} damage per second for {N(T.WoundSeconds)} s.");

            Of("PlagueSurgeon", new Color(0.65f, 0.9f, 0.3f));
            Own(SharedRot, T.Medium, "PlagueSpit", "Shared Rot",
                $"LMB hits on an enemy with full Festering also add 1 stack to the nearest other enemy within {N(T.SharedRotRadius)} m of it. Once every {N(T.SharedRotGap)} s.");
            Own(PartingGift, T.Large, "WingedEscape", "Parting Gift",
                $"Using Space adds {T.PartingStacks} stacks of Festering to every enemy within {N(T.PartingRadius)} m of where you take off.");

            Of("Psyker", new Color(0.78f, 0.6f, 1f));
            Own(ChargedArrival, T.Medium, "WarpStep", "Charged Arrival",
                $"Space leaves enemies within {N(T.ArrivalRadius)} m of where you arrive Charged for {N(T.ArrivalSeconds)} s.");
            Own(LivingCurrent, T.Large, "Discharge", "Living Current",
                $"Each Charged enemy within {N(T.CurrentRadius)} m of you reduces the damage you take by {P(T.CurrentEach)}, up to {P(T.CurrentEach * T.CurrentMost)}. RMB leaves enemies Charged once you have learned it.");

            Of("SkitariiRanger", new Color(1f, 0.55f, 0.35f));
            Own(PinningFire, T.Medium, "ShrapnelField", "Pinning Fire",
                $"Every {T.PinningHits}th LMB hit in a row on the same enemy slows it by {P(T.PinningSlow)} for {N(T.PinningSeconds)} s. LMB fires 3 rounds, each of them a hit.");
            Own(ThroughShot, T.Large, "GalvanicShot", "Through Shot",
                $"LMB hits on enemies at least {N(T.ThroughFrom)} m away also deal {P(T.ThroughShare)} of their damage to the nearest enemy within {N(T.ThroughReach)} m behind the target.");

            Of("Hospitaller", new Color(1f, 0.88f, 0.5f));
            Own(BindingLight, T.Medium, "SanctifiedTether", "Binding Light",
                $"Each enemy held by your LMB reduces the damage you take by {P(T.HeldEach)}. LMB can hold {T.HeldMost}.");
            Own(FaithRewarded, T.Large, "MartyrsGrace", "Faith Rewarded",
                $"When Space catches a hit, gain {T.GraceStacks} stacks of Faith.");

            Of("Mandrake", new Color(0.45f, 0.9f, 0.55f));
            Own(VenomousReply, T.Medium, "UmbralRiposte", "Venomous Reply",
                $"When Space catches a hit, enemies within {N(T.VenomRadius)} m gain {T.VenomStacks} stacks of poison for {N(T.VenomSeconds)} s.");
            Own(UnseenRecovery, T.Large, "ShadowVeil", "Unseen Recovery",
                $"While enemies can't see you, recover {N(T.UnseenHeal)} healable health per second. Space hides you when it catches a hit, and E once you have learned it.");

            Of("Bullgryn", new Color(1f, 0.75f, 0.3f));
            Own(ShrineCover, T.Medium, "Brace", "Shrine Cover",
                $"While you hold Space within {N(T.CoverRadius)} m of the shrine, the shrine takes {P(T.CoverShare)} less damage.");
            Own(StoredImpact, T.Large, "SlabMaul", "Stored Impact",
                $"{P(T.StoredShare)} of the damage you block with Space is stored, up to {N(T.StoredMost)}. Your next LMB hit deals it to every enemy within {N(T.StoredRadius)} m of the target.");

            Of("Sorcerer", new Color(0.95f, 0.8f, 0.4f));
            Own(CursedWake, T.Medium, "DustForm", "Cursed Wake",
                $"Using Space curses every enemy within {N(T.WakeRadius)} m of where you start, as an LMB hit does.");
            Own(WanderingCurse, T.Large, "SandsOfProspero", "Wandering Curse",
                $"When your curse bursts on an enemy, the nearest enemy without one within {N(T.PassOnRadius)} m of it and {SiegeReach.Words}, is cursed too. Once every {N(T.PassOnGap)} s.");

            Of("SanguinaryGuard", new Color(1f, 0.4f, 0.35f));
            Own(FullChalice, T.Medium, "ChaliceOffering", "Full Chalice",
                "Start each wave with a full Blood Chalice, which makes your next LMB swing an Exsanguinating Arc.");
            Own(CrowdedArc, T.Large, "Chainsword", "Crowded Arc",
                $"An Exsanguinating Arc that hits {T.CrowdSize} or more enemies grants you a {N(T.CrowdBarrier)} health barrier for {N(T.CrowdSeconds)} s.");

            Of("OrkNob", new Color(0.6f, 0.9f, 0.35f));
            Own(LoadedGuard, T.Medium, "ItMe", "Loaded Guard",
                $"While your LMB is fully charged, you take {P(T.LoadedCut)} less damage.");
            Own(ComeCloser, T.Large, "BigChoppa", "Come Closer",
                $"A charged LMB swing forces enemies within {N(T.DareRadius)} m to come at you for {N(T.DareSeconds)} s, less for elites and bosses.");

            return list.ToArray();
        }
    }
}
