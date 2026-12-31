using C = Anathema.Siege.SiegeItemCatalog;
using T = Anathema.Siege.SiegeTrinketTuning;

namespace Anathema.Siege
{
    // One row of an effect's ladder: which item gives it, and how strong it is there.
    public interface ISiegeEffect
    {
        int Item { get; }
    }

    // Lightning on the enemies nearest the aim point, every so many LMB uses.
    public readonly struct StormEffect : ISiegeEffect
    {
        public int Item { get; }
        public readonly int Every, Targets;
        public readonly float Damage;
        public StormEffect(int item, int every, int targets, float damage) { Item = item; Every = every; Targets = targets; Damage = damage; }
    }

    // Shorter cooldowns, every so many ability uses.
    public readonly struct HasteEffect : ISiegeEffect
    {
        public int Item { get; }
        public readonly int Every;
        public readonly float Seconds;
        public HasteEffect(int item, int every, float seconds) { Item = item; Every = every; Seconds = seconds; }
    }

    // A stronger LMB hit after Q, E or R; Splash is what enemies around the target take.
    public readonly struct RiposteEffect : ISiegeEffect
    {
        public int Item { get; }
        public readonly float Damage, Splash;
        public RiposteEffect(int item, float damage, float splash) { Item = item; Damage = damage; Splash = splash; }
    }

    // A barrier and healable health for each kill.
    public readonly struct BonesEffect : ISiegeEffect
    {
        public int Item { get; }
        public readonly float Barrier, Seconds, Heal;
        public BonesEffect(int item, float barrier, float seconds, float heal) { Item = item; Barrier = barrier; Seconds = seconds; Heal = heal; }
    }

    // Health back after a hit that nearly killed, and fire around the hero.
    public readonly struct RebirthEffect : ISiegeEffect
    {
        public int Item { get; }
        public readonly float Heal, Gap, Damage, Radius;
        public RebirthEffect(int item, float heal, float gap, float damage, float radius) { Item = item; Heal = heal; Gap = gap; Damage = damage; Radius = radius; }
    }

    // Healing for standing near the shrine, which is mended by it.
    public readonly struct VigilEffect : ISiegeEffect
    {
        public int Item { get; }
        public readonly float Radius, Heal, Mend;
        public readonly bool Allies;
        public VigilEffect(int item, float radius, float heal, float mend, bool allies) { Item = item; Radius = radius; Heal = heal; Mend = mend; Allies = allies; }
    }

    // Speed after Space, and damage reduction with it.
    public readonly struct SwiftEffect : ISiegeEffect
    {
        public int Item { get; }
        public readonly float Bonus, Seconds, Guard;
        public SwiftEffect(int item, float bonus, float seconds, float guard) { Item = item; Bonus = bonus; Seconds = seconds; Guard = guard; }
    }

    // Stars called down by Q, E and R, each on an enemy of its own.
    public readonly struct StarEffect : ISiegeEffect
    {
        public int Item { get; }
        public readonly int Stars;
        public readonly float Damage;
        public StarEffect(int item, int stars, float damage) { Item = item; Stars = stars; Damage = damage; }
    }

    // More gold from enemies.
    public readonly struct CoinEffect : ISiegeEffect
    {
        public int Item { get; }
        public readonly float Share;
        public CoinEffect(int item, float share) { Item = item; Share = share; }
    }

    // Fire on whoever the hero's abilities hurt: Damage over BurnSeconds. Spread: whoever dies burning passes it on that far, once: fire that was
    // caught from another enemy goes no further, or one spell would burn down a horde by itself.
    public readonly struct BurnEffect : ISiegeEffect
    {
        public int Item { get; }
        public readonly float Damage, Spread;
        public BurnEffect(int item, float damage, float spread = 0f) { Item = item; Damage = damage; Spread = spread; }
    }

    // Bleeding from a critical LMB hit: Damage over BleedSeconds, on the enemy hit and on so many Others beside it.
    public readonly struct BleedEffect : ISiegeEffect
    {
        public int Item { get; }
        public readonly float Damage;
        public readonly int Others;
        public BleedEffect(int item, float damage, int others = 0) { Item = item; Damage = damage; Others = others; }
    }

    // An LMB hit that shakes the ground now and then: a share of the hero's maximum health as damage around the target.
    public readonly struct SlamEffect : ISiegeEffect
    {
        public int Item { get; }
        public readonly float Share, Gap, Radius;
        public SlamEffect(int item, float share, float gap, float radius) { Item = item; Share = share; Gap = gap; Radius = radius; }
    }

    // The same around the hero for being hit.
    public readonly struct ThornEffect : ISiegeEffect
    {
        public int Item { get; }
        public readonly float Share, Radius;
        public ThornEffect(int item, float share, float radius) { Item = item; Share = share; Radius = radius; }
    }

    // A barrier for using Q, E or R, on the hero and, with a Radius, on allies that close.
    public readonly struct WardEffect : ISiegeEffect
    {
        public int Item { get; }
        public readonly float Barrier, Radius;
        public WardEffect(int item, float barrier, float radius = 0f) { Item = item; Barrier = barrier; Radius = radius; }
    }

    // Energy, every so many ability uses.
    public readonly struct ChargeEffect : ISiegeEffect
    {
        public int Item { get; }
        public readonly int Every;
        public readonly float Energy;
        public ChargeEffect(int item, int every, float energy) { Item = item; Every = every; Energy = energy; }
    }

    // More damage to enemies that are nearly dead.
    public readonly struct CullEffect : ISiegeEffect
    {
        public int Item { get; }
        public readonly float Bonus;
        public CullEffect(int item, float bonus) { Item = item; Bonus = bonus; }
    }

    // Shorter cooldowns, every so many kills.
    public readonly struct ReapEffect : ISiegeEffect
    {
        public int Item { get; }
        public readonly int Every;
        public readonly float Seconds;
        public ReapEffect(int item, int every, float seconds) { Item = item; Every = every; Seconds = seconds; }
    }

    // A slow on the enemies Space is used beside.
    public readonly struct FrostEffect : ISiegeEffect
    {
        public int Item { get; }
        public readonly float Slow, Seconds, Radius;
        public FrostEffect(int item, float slow, float seconds, float radius) { Item = item; Slow = slow; Seconds = seconds; Radius = radius; }
    }

    // Healing for the hero and allies nearby from Q, E and R.
    public readonly struct GraceEffect : ISiegeEffect
    {
        public int Item { get; }
        public readonly float Heal;
        public GraceEffect(int item, float heal) { Item = item; Heal = heal; }
    }

    // The numbers behind what finished items do; the shop's texts are written from them, and SiegeTrinkets carries them out.
    // Their damage counts as ability damage.
    //
    // An effect that several items share is a ladder: the strongest first, the trinket it began with last. Of the ones a hero
    // wears only the strongest counts, so an item always has to stand above whatever went into it.
    public static class SiegeEffectTuning
    {
        public static readonly StormEffect[] Storms =
        {
            new StormEffect(C.Worldsplitter, 5, 9, 40f),
            new StormEffect(C.TempestBlade, 5, 7, 34f),
            new StormEffect(C.ThunderstepAnklet, 6, 7, 24f),
            new StormEffect(C.ThunderFalchion, 6, 6, 28f),
            new StormEffect(C.StormChime, T.ChimeEvery, T.ChimeTargets, T.ChimeDamage),
        };

        // Each use brings the next one closer, so this grows faster than it looks: at 0.4 s a use a hero who spends everything
        // at once uses about half again as many abilities. Much more would run away.
        public static readonly HasteEffect[] Hastes =
        {
            new HasteEffect(C.EndlessHour, 4, 1.8f),
            new HasteEffect(C.StaffOfHours, 4, 1.6f),
            new HasteEffect(C.SundialStaff, 5, 1.7f),
            new HasteEffect(C.EverburningLamp, 5, 1.7f),
            new HasteEffect(C.FumingCenser, 5, 1.6f),
            new HasteEffect(C.Stormglass, 5, 1.6f),
            new HasteEffect(C.SandGlass, T.GlassEvery, T.GlassSeconds),
        };

        public static readonly RiposteEffect[] Ripostes =
        {
            new RiposteEffect(C.ThousandCuts, 65f, 30f),
            new RiposteEffect(C.RiposteGauntlets, 55f, 25f),
            new RiposteEffect(C.WindcutterCharm, 48f, 0f),
            new RiposteEffect(C.DuellingGauntlets, 42f, 0f),
            new RiposteEffect(C.AssassinsKit, 40f, 0f),
            new RiposteEffect(C.FencersToken, T.TokenDamage, 0f),
        };
        public const float RiposteRadius = 3f;

        public static readonly BonesEffect[] Bones =
        {
            new BonesEffect(C.BoneKingsCrown, 3f, 8f, 0.9f),
            new BonesEffect(C.CrownOfBone, 2.1f, 8f, 0.6f),
            new BonesEffect(C.BonesetHelm, 1.8f, 7f, 0f),
            new BonesEffect(C.ColossusHeart, 1.8f, 7f, 0f),
            new BonesEffect(C.GravediggersPurse, 1.5f, 7f, 0f),
            new BonesEffect(C.BoneCharm, T.CharmBarrier, T.CharmSeconds, 0f),
        };

        public static readonly RebirthEffect[] Rebirths =
        {
            new RebirthEffect(C.Sunheart, 0.6f, 40f, 120f, 7f),
            new RebirthEffect(C.PhoenixHeart, 0.45f, 45f, 60f, 5f),
            new RebirthEffect(C.EmberLocket, 0.4f, 55f, 0f, 2.5f),
            new RebirthEffect(C.LionheartGorget, 0.4f, 55f, 0f, 2.5f),
            new RebirthEffect(C.PilgrimsLantern, 0.38f, 55f, 0f, 2.5f),
            new RebirthEffect(C.EmberFeather, T.FeatherHeal, T.FeatherGap, 0f, 2.5f),
        };

        public static readonly VigilEffect[] Vigils =
        {
            new VigilEffect(C.SanctuaryPlate, 12f, 12f, 6f, true),
            new VigilEffect(C.ShrinewardensPlate, 9f, 8f, 4f, true),
            new VigilEffect(C.VigilHood, 7f, 6f, 3f, false),
            new VigilEffect(C.RosaryOfMercy, 7f, 6f, 3f, false),
            new VigilEffect(C.VotiveMail, 7f, 6f, 3f, false),
            new VigilEffect(C.VotiveCowl, 7f, 6f, 3f, false),
            new VigilEffect(C.PilgrimsLantern, 7f, 6f, 3f, false),
            new VigilEffect(C.KeepersCandle, T.CandleRadius, T.CandleHeal, T.CandleMend, false),
        };

        public static readonly SwiftEffect[] Swifts =
        {
            new SwiftEffect(C.WindrunnersLeathers, 0.35f, 3.5f, 0.25f),
            new SwiftEffect(C.WindcutterCharm, 0.32f, 3f, 0f),
            new SwiftEffect(C.TalonOfThePack, 0.3f, 3f, 0f),
            new SwiftEffect(C.Worldsplitter, 0.3f, 3f, 0f),
            new SwiftEffect(C.ThunderstepAnklet, 0.3f, 3f, 0f),
            new SwiftEffect(C.CouriersCoat, 0.28f, 3f, 0f),
            new SwiftEffect(C.SwiftAnklet, T.AnkletBonus, T.AnkletSeconds, 0f),
        };

        public static readonly StarEffect[] Stars =
        {
            new StarEffect(C.CometfallWraps, 3, 50f),
            new StarEffect(C.StarweaversWraps, 1, 35f),
        };
        public const float StarRadius = 2.5f, StarReach = 7f, StarGap = 2f;

        public static readonly CoinEffect[] Coins =
        {
            new CoinEffect(C.MisersSignet, 0.2f),
            new CoinEffect(C.GildedRing, 0.15f),
            new CoinEffect(C.GravediggersPurse, 0.14f),
            new CoinEffect(C.LuckyCoin, T.CoinShare),
        };

        public static readonly BurnEffect[] Burns =
        {
            new BurnEffect(C.CometfallWraps, 40f),
            new BurnEffect(C.PyreStaff, 36f, 4f),
            new BurnEffect(C.EverburningLamp, 32f),
            new BurnEffect(C.CinderRod, 26f),
            new BurnEffect(C.EmberweaveGloves, 24f),
            new BurnEffect(C.FumingCenser, 24f),
            new BurnEffect(C.CinderVial, T.VialDamage),
        };
        public const float BurnSeconds = 3f;

        public static readonly BleedEffect[] Bleeds =
        {
            new BleedEffect(C.ThousandCuts, 55f, 3),
            new BleedEffect(C.BloodletterClaws, 45f),
            new BleedEffect(C.WindcutterCharm, 40f),
            new BleedEffect(C.NightstalkersMask, 38f),
            new BleedEffect(C.SerpentFangs, 36f),
            new BleedEffect(C.AssassinsKit, 30f),
            new BleedEffect(C.Whetstone, T.WhetstoneDamage),
        };
        public const float BleedSeconds = 3f, BleedReach = 4f;

        public static readonly SlamEffect[] Slams =
        {
            new SlamEffect(C.Mountainbreaker, 0.22f, 4f, 3.5f),
            new SlamEffect(C.ColossusHeart, 0.17f, 4f, 3f),
            new SlamEffect(C.QuakeMaul, 0.15f, 4f, 3f),
            new SlamEffect(C.BarbedDrum, 0.12f, 5f, 3f),
            new SlamEffect(C.WarDrum, T.DrumShare, T.DrumGap, T.DrumRadius),
        };

        public static readonly ThornEffect[] Thorns =
        {
            new ThornEffect(C.BriarheartPlate, 0.16f, 3.5f),
            new ThornEffect(C.ColossusHeart, 0.12f, 3f),
            new ThornEffect(C.BramblePlate, 0.11f, 3f),
            new ThornEffect(C.BarbedDrum, 0.09f, 3f),
            new ThornEffect(C.ThornIdol, T.IdolShare, T.IdolRadius),
        };

        public static readonly WardEffect[] Wards =
        {
            new WardEffect(C.AstralVestments, 16f, 8f),
            new WardEffect(C.MantleOfNineWards, 12f, 8f),
            new WardEffect(C.EverburningLamp, 10f),
            new WardEffect(C.WardedRobe, 9f),
            new WardEffect(C.WardStone, T.WardBarrier),
        };

        public static readonly ChargeEffect[] Charges =
        {
            new ChargeEffect(C.DeepwellRing, 4, 8f),
            new ChargeEffect(C.Stormglass, 5, 9f),
            new ChargeEffect(C.SeersCirclet, 5, 8f),
            new ChargeEffect(C.ConduitRing, 5, 7f),
            new ChargeEffect(C.Sparkstone, T.SparkstoneEvery, T.SparkstoneEnergy),
        };

        public static readonly CullEffect[] Culls =
        {
            new CullEffect(C.BloodletterClaws, 0.2f),
            new CullEffect(C.NightstalkersMask, 0.18f),
            new CullEffect(C.ButchersGrips, 0.12f),
            new CullEffect(C.HuntersMask, 0.12f),
            new CullEffect(C.HawkeyeRing, 0.08f),
        };
        public const float CullBelow = 0.35f;

        // After that many kills none count for ReapRest seconds: one cast into a horde shortens cooldowns once, however many it fells.
        public const float ReapRest = 2f;
        public static readonly ReapEffect[] Reaps =
        {
            new ReapEffect(C.TalonOfThePack, 10, 1.2f),
            new ReapEffect(C.RavenTalisman, 12, 1f),
        };

        public static readonly FrostEffect[] Frosts =
        {
            new FrostEffect(C.AstralVestments, 0.45f, 2.5f, 6f),
            new FrostEffect(C.FrostweaveRobe, 0.35f, 2f, 5f),
        };

        public static readonly GraceEffect[] Graces =
        {
            new GraceEffect(C.RosaryOfMercy, 14f),
            new GraceEffect(C.VigilHood, 10f),
            new GraceEffect(C.PilgrimsChain, 6f),
        };
        public const float GraceRadius = 8f, GraceGap = 2f;

        // --- What only one item does ----------------------------------------------------------------------------------------

        // Ring of Two Paths: gated by abilities, so it asks for both halves of a kit.
        public const float PathsBonus = 0.2f, PathsSeconds = 4f;

        // Miser's Signet: gold that is carried protects, gold that is spent doesn't.
        public const float SignetStep = 0.01f, SignetMost = 0.1f;
        public const int SignetGold = 100;

        // Bone King's Crown: every so many kills, a wave of bone around the hero. What it kills falls within the rest and doesn't
        // count, or a dense horde would call the next wave by itself.
        public const int BoneKills = 50;
        public const float BoneRest = 1f;
        public const float BoneDamage = 80f, BoneRadius = 6f;

        // Sunheart: what allies near the fire get back, as a share of their own health.
        public const float SunAllies = 0.3f;

        // Sanctuary Plate: share of damage kept off the shrine while the wearer stands by it.
        public const float SanctuaryGuard = 0.3f;

        // The first row of a ladder that `wears` says yes to, which is the strongest.
        public static bool Find<E>(E[] ladder, System.Func<int, bool> wears, out E effect) where E : struct, ISiegeEffect
        {
            foreach (E row in ladder)
            {
                if (!wears(row.Item)) continue;
                effect = row;
                return true;
            }
            effect = default;
            return false;
        }

        // The sentences a trinket shares with what is made from it.
        public static string BurnText(float damage) =>
            $"Your ability damage sets enemies on fire: {SiegeBoonCatalog.N(damage)} damage over {SiegeBoonCatalog.N(BurnSeconds)} s. Damage from items doesn't.";

        public static string BleedText(float damage, int others) =>
            $"A critical LMB hit makes the enemy{(others > 0 ? $" and {others} others within {SiegeBoonCatalog.N(BleedReach)} m" : "")} bleed: {SiegeBoonCatalog.N(damage)} damage over {SiegeBoonCatalog.N(BleedSeconds)} s.";

        public static string SlamText(float share, float gap, float radius) =>
            $"Your LMB hit deals {SiegeBoonCatalog.P(share)} of your maximum health as damage to enemies within {SiegeBoonCatalog.N(radius)} m of the target. Once every {SiegeBoonCatalog.N(gap)} s.";

        public static string ThornText(float share, float radius) =>
            $"A hit on you deals {SiegeBoonCatalog.P(share)} of your maximum health as damage to enemies within {SiegeBoonCatalog.N(radius)} m. Once every {SiegeBoonCatalog.N(T.IdolGap)} s.";

        public static string WardText(float barrier, float radius) =>
            $"Q, E and R grant you{(radius > 0f ? $" and allies within {SiegeBoonCatalog.N(radius)} m" : "")} a barrier of {SiegeBoonCatalog.N(barrier)} health for {SiegeBoonCatalog.N(T.WardSeconds)} s, up to {SiegeBoonCatalog.N(T.CharmCap)} in total. Once every {SiegeBoonCatalog.N(T.WardGap)} s.";

        public static string ChargeText(int every, float energy) =>
            $"Every {every} uses of RMB, Q, E, R or Space restore {SiegeBoonCatalog.N(energy)} energy.";

        public static E Of<E>(E[] ladder, int item) where E : struct, ISiegeEffect =>
            Find(ladder, i => i == item, out E effect) ? effect : throw new System.ArgumentException($"Item {item} has no {typeof(E).Name}");

        // Empty for an item of tier 1, which only adds numbers.
        public static string Describe(int item)
        {
            switch (item)
            {
                case C.ThunderFalchion:
                case C.TempestBlade: return Storm(item);
                case C.ThunderstepAnklet: return Storm(item, " and with each Space") + " " + Swift(item);
                case C.Worldsplitter: return Storm(item, " and with each Space") + " " + Swift(item);

                case C.SundialStaff:
                case C.StaffOfHours: return Haste(item);
                case C.EndlessHour: return Haste(item) + " Your ultimate makes all of them ready at once.";

                case C.CinderRod:
                case C.EmberweaveGloves:
                case C.PyreStaff: return Burn(item);
                case C.FumingCenser: return Burn(item) + " " + Haste(item);
                case C.EverburningLamp: return Burn(item) + " " + Ward(item) + " " + Haste(item);

                case C.SerpentFangs: return Bleed(item);
                case C.AssassinsKit: return Bleed(item) + " " + Riposte(item);
                case C.WindcutterCharm: return Bleed(item) + " " + Riposte(item) + " " + Swift(item);
                case C.ThousandCuts: return Bleed(item) + " " + Riposte(item);
                case C.NightstalkersMask:
                case C.BloodletterClaws: return Cull(item) + " " + Bleed(item);
                case C.HuntersMask:
                case C.ButchersGrips:
                case C.HawkeyeRing: return Cull(item);

                case C.QuakeMaul:
                case C.Mountainbreaker: return Slam(item);
                case C.BarbedDrum: return Slam(item) + " " + Thorn(item);
                case C.ColossusHeart: return Slam(item) + " " + Thorn(item) + " " + Bone(item);
                case C.BramblePlate:
                case C.BriarheartPlate: return Thorn(item);

                case C.WardedRobe:
                case C.MantleOfNineWards: return Ward(item);
                case C.FrostweaveRobe: return Frost(item);
                case C.AstralVestments: return Ward(item) + " " + Frost(item);

                case C.SeersCirclet:
                case C.ConduitRing:
                case C.DeepwellRing: return Charge(item);
                case C.Stormglass: return Charge(item) + " " + Haste(item);

                case C.RavenTalisman: return Reap(item);
                case C.TalonOfThePack: return Reap(item) + " " + Swift(item);

                case C.PilgrimsChain: return Grace(item);
                case C.RosaryOfMercy:
                case C.VigilHood: return Grace(item) + " " + Vigil(item);
                case C.PilgrimsLantern: return Rebirth(item, "") + " " + Vigil(item);
                case C.LionheartGorget: return Rebirth(item, "");
                case C.GravediggersPurse: return Bone(item) + " " + Coin(item);

                case C.BonesetHelm:
                case C.CrownOfBone: return Bone(item);
                case C.BoneKingsCrown: return Bone(item) + $" Every {BoneKills} kills, a wave of bone deals {N(BoneDamage)} damage to enemies within {N(BoneRadius)} m. Kills in the {N(BoneRest)} s after it don't count.";

                case C.VotiveCowl:
                case C.VotiveMail:
                case C.ShrinewardensPlate: return Vigil(item);
                case C.SanctuaryPlate: return Vigil(item) + $" While you are that close, the shrine takes {P(SanctuaryGuard)} less damage.";

                case C.CouriersCoat:
                case C.WindrunnersLeathers: return Swift(item);

                case C.DuellingGauntlets:
                case C.RiposteGauntlets: return Riposte(item);
                case C.StarweaversWraps:
                    return $"Q, E and R call down a star on the enemy nearest your aim point (within {N(StarReach)} m of it and {SiegeReach.Words}): {N(Of(Stars, item).Damage)} damage to enemies within {N(StarRadius)} m of it. Once every {N(StarGap)} s.";
                case C.CometfallWraps:
                    return $"Q, E and R call down a star on each of the {Of(Stars, item).Stars} enemies nearest your aim point (within {N(StarReach)} m of it and {SiegeReach.Words}): {N(Of(Stars, item).Damage)} damage, once each, to enemies within {N(StarRadius)} m of them. Once every {N(StarGap)} s. {Burn(item)}";

                case C.EmberLocket:
                case C.PhoenixHeart: return Rebirth(item, "");
                case C.Sunheart: return Rebirth(item, $", and allies there regain {P(SunAllies)} of theirs");

                case C.GildedRing: return Coin(item);
                case C.MisersSignet: return $"{Coin(item)} Every {SignetGold} gold you carry increases your damage reduction by {P(SignetStep)}, up to {P(SignetMost)}.";
                case C.RingOfTwoPaths: return $"RMB, Q, E and R increase your LMB damage by {P(PathsBonus)} for {N(PathsSeconds)} s.";
                default: return "";
            }

            static string N(float value) => SiegeBoonCatalog.N(value);
            static string P(float share) => SiegeBoonCatalog.P(share);

            static string Storm(int item, string also = "")
            {
                StormEffect e = Of(Storms, item);
                return $"Every {e.Every} LMB uses{also}, lightning strikes the {e.Targets} enemies nearest your aim point (within {N(T.ChimeRadius)} m of it and {SiegeReach.Words}): {N(e.Damage)} damage.";
            }

            static string Riposte(int item)
            {
                RiposteEffect e = Of(Ripostes, item);
                return $"After Q, E or R, your next LMB hit within {N(T.TokenSeconds)} s deals {N(e.Damage)} additional damage"
                    + (e.Splash > 0f ? $", and {N(e.Splash)} to other enemies within {N(RiposteRadius)} m" : "") + $". Once every {N(T.TokenGap)} s.";
            }

            static string Haste(int item)
            {
                HasteEffect e = Of(Hastes, item);
                return $"Every {e.Every} uses of RMB, Q, E, R or Space, the remaining cooldowns of all of them are reduced by {N(e.Seconds)} s.";
            }

            static string Bone(int item)
            {
                BonesEffect e = Of(Bones, item);
                return $"Each kill {(e.Heal > 0f ? $"restores {N(e.Heal)} healable health and " : "")}grants you a barrier of {N(e.Barrier)} health for {N(e.Seconds)} s, up to {N(T.CharmCap)} in total.";
            }

            static string Vigil(int item)
            {
                VigilEffect e = Of(Vigils, item);
                return $"Every {N(T.CandleGap)} s within {N(e.Radius)} m of the shrine restores {N(e.Heal)} healable health to you{(e.Allies ? " and allies in that range," : "")} and mends the shrine by {N(e.Mend)}.";
            }

            static string Swift(int item)
            {
                SwiftEffect e = Of(Swifts, item);
                return $"Space increases your movement speed by {P(e.Bonus)}{(e.Guard > 0f ? $" and your damage reduction by {P(e.Guard)}" : "")} for {N(e.Seconds)} s.";
            }

            static string Rebirth(int item, string allies)
            {
                RebirthEffect e = Of(Rebirths, item);
                return $"A hit that leaves you below {P(T.FeatherBelow)} health restores {P(e.Heal)} of your maximum health"
                    + (e.Damage > 0f ? $" and deals {N(e.Damage)} damage to enemies within {N(e.Radius)} m{allies}" : "") + $". Once every {N(e.Gap)} s.";
            }

            static string Burn(int item)
            {
                BurnEffect e = Of(Burns, item);
                return BurnText(e.Damage) + (e.Spread > 0f ? $" An enemy that dies burning sets fire to those within {N(e.Spread)} m of it and {SiegeReach.Words}. Fire caught this way doesn't spread." : "");
            }

            static string Bleed(int item)
            {
                BleedEffect e = Of(Bleeds, item);
                return BleedText(e.Damage, e.Others);
            }

            static string Slam(int item)
            {
                SlamEffect e = Of(Slams, item);
                return SlamText(e.Share, e.Gap, e.Radius);
            }

            static string Thorn(int item)
            {
                ThornEffect e = Of(Thorns, item);
                return ThornText(e.Share, e.Radius);
            }

            static string Ward(int item)
            {
                WardEffect e = Of(Wards, item);
                return WardText(e.Barrier, e.Radius);
            }

            static string Charge(int item)
            {
                ChargeEffect e = Of(Charges, item);
                return ChargeText(e.Every, e.Energy);
            }

            static string Cull(int item) => $"You deal {P(Of(Culls, item).Bonus)} more damage to enemies below {P(CullBelow)} health.";

            static string Reap(int item)
            {
                ReapEffect e = Of(Reaps, item);
                return $"Every {e.Every} kills, the remaining cooldowns of RMB, Q, E, R and Space are reduced by {N(e.Seconds)} s. Kills in the {N(ReapRest)} s after it don't count.";
            }

            static string Frost(int item)
            {
                FrostEffect e = Of(Frosts, item);
                return $"Space slows enemies within {N(e.Radius)} m by {P(e.Slow)} for {N(e.Seconds)} s.";
            }

            static string Grace(int item) =>
                $"Q, E and R restore {N(Of(Graces, item).Heal)} healable health to you and allies within {N(GraceRadius)} m. Once every {N(GraceGap)} s.";

            static string Coin(int item) => $"Enemies award you {P(Of(Coins, item).Share)} more gold.";
        }
    }
}
