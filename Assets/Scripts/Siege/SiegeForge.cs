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

    // The numbers behind what forged items do; the shop's texts are written from them, and SiegeTrinkets carries them out.
    // Their damage counts as ability damage.
    //
    // An effect that several items share is a ladder: the strongest first, the trinket it began with last. Of the ones a hero
    // wears only the strongest counts, so a recipe always has to stand above whatever went into it.
    public static class SiegeForgeTuning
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
            new HasteEffect(C.SandGlass, T.GlassEvery, T.GlassSeconds),
        };

        public static readonly RiposteEffect[] Ripostes =
        {
            new RiposteEffect(C.RiposteGauntlets, 55f, 25f),
            new RiposteEffect(C.DuellingGauntlets, 42f, 0f),
            new RiposteEffect(C.FencersToken, T.TokenDamage, 0f),
        };
        public const float RiposteRadius = 3f;

        public static readonly BonesEffect[] Bones =
        {
            new BonesEffect(C.BoneKingsCrown, 5f, 8f, 1.5f),
            new BonesEffect(C.CrownOfBone, 3.5f, 8f, 1f),
            new BonesEffect(C.BonesetHelm, 3f, 7f, 0f),
            new BonesEffect(C.BoneCharm, T.CharmBarrier, T.CharmSeconds, 0f),
        };

        public static readonly RebirthEffect[] Rebirths =
        {
            new RebirthEffect(C.Sunheart, 0.6f, 40f, 120f, 7f),
            new RebirthEffect(C.PhoenixHeart, 0.45f, 45f, 60f, 5f),
            new RebirthEffect(C.EmberLocket, 0.4f, 55f, 0f, 2.5f),
            new RebirthEffect(C.EmberFeather, T.FeatherHeal, T.FeatherGap, 0f, 2.5f),
        };

        public static readonly VigilEffect[] Vigils =
        {
            new VigilEffect(C.SanctuaryPlate, 12f, 12f, 6f, true),
            new VigilEffect(C.ShrinewardensPlate, 9f, 8f, 4f, true),
            new VigilEffect(C.VigilHood, 7f, 6f, 3f, false),
            new VigilEffect(C.VotiveMail, 7f, 6f, 3f, false),
            new VigilEffect(C.VotiveCowl, 7f, 6f, 3f, false),
            new VigilEffect(C.KeepersCandle, T.CandleRadius, T.CandleHeal, T.CandleMend, false),
        };

        public static readonly SwiftEffect[] Swifts =
        {
            new SwiftEffect(C.WindrunnersLeathers, 0.35f, 3.5f, 0.25f),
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
            new CoinEffect(C.LuckyCoin, T.CoinShare),
        };

        // --- What only one item does ----------------------------------------------------------------------------------------

        // Vigil Hood
        public const float HoodHeal = 10f, HoodRadius = 8f, HoodGap = 2f;

        // Ring of Two Paths: gated by abilities, so it asks for both halves of a kit.
        public const float PathsBonus = 0.2f, PathsSeconds = 4f;

        // Miser's Signet: gold that is carried protects, gold that is spent doesn't.
        public const float SignetStep = 0.01f, SignetMost = 0.1f;
        public const int SignetGold = 100;

        // Bone King's Crown: every so many kills, a wave of bone around the hero.
        public const int BoneKills = 25;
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

        public static E Of<E>(E[] ladder, int item) where E : struct, ISiegeEffect =>
            Find(ladder, i => i == item, out E effect) ? effect : throw new System.ArgumentException($"Item {item} has no {typeof(E).Name}");

        // Empty for a tier 1 recipe, which only adds numbers.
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

                case C.BonesetHelm:
                case C.CrownOfBone: return Bone(item);
                case C.BoneKingsCrown: return Bone(item) + $" Every {BoneKills} kills, a wave of bone deals {N(BoneDamage)} damage to enemies within {N(BoneRadius)} m.";

                case C.VotiveCowl:
                case C.VotiveMail:
                case C.ShrinewardensPlate: return Vigil(item);
                case C.VigilHood:
                    return $"Q, E and R restore {N(HoodHeal)} healable health to you and allies within {N(HoodRadius)} m. Once every {N(HoodGap)} s. {Vigil(item)}";
                case C.SanctuaryPlate: return Vigil(item) + $" While you are that close, the shrine takes {P(SanctuaryGuard)} less damage.";

                case C.CouriersCoat:
                case C.WindrunnersLeathers: return Swift(item);

                case C.DuellingGauntlets:
                case C.RiposteGauntlets:
                {
                    RiposteEffect e = Of(Ripostes, item);
                    return $"After Q, E or R, your next LMB hit within {N(T.TokenSeconds)} s deals {N(e.Damage)} additional damage"
                        + (e.Splash > 0f ? $", and {N(e.Splash)} to other enemies within {N(RiposteRadius)} m" : "") + $". Once every {N(T.TokenGap)} s.";
                }
                case C.StarweaversWraps:
                    return $"Q, E and R call down a star on the enemy nearest your aim point (within {N(StarReach)} m of it and {SiegeReach.Words}): {N(Of(Stars, item).Damage)} damage to enemies within {N(StarRadius)} m of it. Once every {N(StarGap)} s.";
                case C.CometfallWraps:
                    return $"Q, E and R call down a star on each of the {Of(Stars, item).Stars} enemies nearest your aim point (within {N(StarReach)} m of it and {SiegeReach.Words}): {N(Of(Stars, item).Damage)} damage, once each, to enemies within {N(StarRadius)} m of them. Once every {N(StarGap)} s.";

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

            static string Coin(int item) => $"Enemies award you {P(Of(Coins, item).Share)} more gold.";
        }
    }
}
