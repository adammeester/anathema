using System.Collections.Generic;
using Anathema.Abilities.Torvald;
using Anathema.Abilities.Vesper;
using Anathema.Abilities.Ilyra;
using Anathema.Abilities.Haldren;
using Anathema.Abilities.Neth;
using Anathema.Abilities.Varkesh;
using Anathema.Abilities.Morcant;
using Anathema.Abilities.Vael;
using Anathema.Abilities.Caelith;
using Anathema.Abilities.Rook;
using Anathema.Abilities.Sahar;
using UnityEngine;

namespace Anathema.Upgrades
{
    // Every champion's talent tree, keyed like Resources/Stats/<Character>.json. The rules are in Docs/Talents.md.
    // An icon is an ability icon's file name for that champion, or "@name" for a shared drawing in Resources/TalentIcons.
    // The last four numbers are the default build: root, its talent, row 3, row 4.
    public static class TalentTrees
    {
        public static TalentTree For(string character) =>
            character != null && ByCharacter.TryGetValue(character, out TalentTree tree) ? tree : null;

        public static IEnumerable<string> Characters => ByCharacter.Keys;

        static Talent T(int bit, string name, string icon, string text) => new Talent(bit, name, icon, text);
        static TalentRoot R(int bit, string name, string icon, string text, params Talent[] talents) =>
            new TalentRoot(bit, name, icon, text, talents);

        static readonly Dictionary<string, TalentTree> ByCharacter = new Dictionary<string, TalentTree>
        {
            { "Haldren", new TalentTree("HALDREN", new Color(1f, .41f, .19f),
                new[] { "Weapon", "Weapon talent", "Offence", "Defence" },
                new[]
                {
                    R(HaldrenUpgrade.TwinAxes, "Twin Axes", "TwinFangs", "Consecutive hits build Hunting Fury and increase attack speed",
                        T(HaldrenUpgrade.ChainFrenzy, "Hunting Frenzy", "HuntingAxe", "Hunting Axe recharges 30% faster and hits grant Hunting Fury"),
                        T(HaldrenUpgrade.CrimsonMomentum, "Crimson Momentum", "@up", "Hunting Fury gains 2 maximum stacks and lasts 3.5s"),
                        T(HaldrenUpgrade.RelentlessPursuit, "Relentless Pursuit", "@boot", "+3% movement speed per Hunting Fury stack")),
                    R(HaldrenUpgrade.Claymore, "Claymore", "@evis", "High single-target burst with bonus damage to wounded targets",
                        T(HaldrenUpgrade.HeadsmansMark, "Headsman's Mark", "@mark", "Winter's End recharges 30% faster. Bonus damage starts at 70% health"),
                        T(HaldrenUpgrade.WhettedEdge, "Whetted Edge", "@edge", "70% armour penetration, double damage to shields"),
                        T(HaldrenUpgrade.SwiftExecution, "Swift Execution", "@up", "Fell Strike winds up 20% faster")),
                    R(HaldrenUpgrade.Greataxe, "Greataxe", "@axe", "Area damage with bleed and knockback",
                        T(HaldrenUpgrade.RendingGouges, "Rending Gouges", "@claw", "Bleeds: 60% more damage, +2s duration"),
                        T(HaldrenUpgrade.Earthshaker, "Earthshaker", "@quake", "Ridge Cleaver: +25% range, +50% knockback"),
                        T(HaldrenUpgrade.ButchersStride, "Butcher's Stride", "@boot", "Ridge Cleaver hits grant 15% movement speed for 2s")),
                },
                new[]
                {
                    T(HaldrenUpgrade.GoreRush, "Gore Rush", "WolfRush", "Wolf Rush recharges 35% faster and applies bleed"),
                    T(HaldrenUpgrade.Hamstring, "Hamstring", "TendonCut", "Tendon Cut's slow is increased to 45% and applies bleed"),
                    T(HaldrenUpgrade.VengefulBlood, "Vengeful Blood", "SavageReversal", "Savage Reversal recharges 35% faster and retaliates for 50% more damage"),
                },
                new[]
                {
                    T(HaldrenUpgrade.FeelNoPain, "Iron Hide", "@shield", "Hits of 20+ damage grant 35% damage reduction for 3s"),
                    T(HaldrenUpgrade.CrimsonCommunion, "Blood-Fuelled Regeneration", "@drop", "Melee attacks heal for 15% of damage dealt"),
                    T(HaldrenUpgrade.Unstoppable, "Unstoppable", "@chain", "Reduces crowd control duration by 40%"),
                },
                1, 1, 1, 2) },

            { "Torvald", new TalentTree("TORVALD", new Color(1f, .67f, .26f),
                new[] { "Weapon", "Weapon talent", "Offence", "Defence" },
                new[]
                {
                    R(TorvaldUpgrade.Forgehammer, "Forgehammer", "Forgehammer", "Periodic knockback. Full Iron Resolve unlocks Anvil Crash, a stunning slam",
                        T(TorvaldUpgrade.Haymaker, "Haymaker", "Forgehammer", "Every 10s, hit for 50% more and push foes 3m. Wall hits stun"),
                        T(TorvaldUpgrade.BigSwings, "Big Swings", "@up", "Sweep 150 degrees over 3.1m. Every second hit knocks back"),
                        T(TorvaldUpgrade.GroundPounder, "Ground Pounder", "@quake", "Anvil Crash hits all enemies within 3.6m and stuns for 1s")),
                    R(TorvaldUpgrade.FurnaceBombard, "Furnace Bombard", "@gun", "Furnace Shot hits an area 4-11m away. Full Iron Resolve unlocks Cinder Shell",
                        T(TorvaldUpgrade.ShortFuse, "Short Fuse", "@fire", "Minimum range 2.5m, detonation time 0.45s"),
                        T(TorvaldUpgrade.ClusterShell, "Cluster Shell", "@quake", "Cinder Shell releases a second explosion for 8 damage"),
                        T(TorvaldUpgrade.Suppression, "Suppression", "@boot", "Cinder Shell's slow lasts 2.5s")),
                },
                new[]
                {
                    T(TorvaldUpgrade.Bonebreaker, "Bonebreaker", "HornStrike", "Horn Strike's slow is increased to 45% for 2.5s"),
                    T(TorvaldUpgrade.Headlong, "Headlong", "Stampede", "Stampede recharges 25% faster"),
                    T(TorvaldUpgrade.GoodCatch, "Good Catch", "IronHook", "Hooking an enemy reduces Iron Hook's cooldown by 3s"),
                },
                new[]
                {
                    T(TorvaldUpgrade.ReinforcedSlab, "Tempered Horns", "OxGuard", "Increases Ox Guard stamina by 40%"),
                    T(TorvaldUpgrade.GetBehindMe, "Get Behind Me", "IronHook", "Iron Hook grants pulled allies a 20-damage barrier for 3s"),
                    T(TorvaldUpgrade.Stubborn, "Stubborn", "@shield", "Iron Resolve begins to decay after 6s"),
                },
                0, 0, 0, 1) },

            { "Vesper", new TalentTree("VESPER", new Color(.32f, 1f, .89f),
                new[] { "Weapon", "Weapon talent", "Oath", "Technique" },
                new[]
                {
                    R(VesperUpgrade.VigilStormBracer, "Vigil & Bracer", "VigilArc", "Sustained ranged damage with a melee area attack",
                        T(VesperUpgrade.BladeDiscipline, "Blade Discipline", "VigilArc", "Empowered Vigil Arc range increased by 0.8m"),
                        T(VesperUpgrade.ClosingFire, "Fading Light", "VigilBolt", "Veilstep grants 30% Vigil Bolt attack speed for 3s")),
                    R(VesperUpgrade.Greathammer, "Greathammer", "@hammer", "Bell Strike has extra reach. Toll of Dusk stuns nearby enemies",
                        T(VesperUpgrade.Aftershock, "Aftershock", "@quake", "Toll of Dusk repeats after 0.5s for 7 damage"),
                        T(VesperUpgrade.Momentum, "Momentum", "@up", "Toll of Dusk hits reduce the next Bell Strike wind-up by 40%")),
                    R(VesperUpgrade.Battlestaff, "Battlestaff", "@gun", "Starfall Orb explodes on impact. Falling Star panics nearby enemies",
                        T(VesperUpgrade.RapidOvercharge, "Rapid Overcharge", "@up", "Falling Star's charge time reduced to 0.6s"),
                        T(VesperUpgrade.Shockburst, "Shockburst", "@fire", "Falling Star knocks enemies back 2m")),
                },
                new[]
                {
                    T(VesperUpgrade.EmberOath, "Oath of Embers", "@fire", "Ember Torrent replaces Dusk Lance. Attacks can ignite enemies"),
                    T(VesperUpgrade.GoldOath, "Oath of Gold", "@shield", "10% damage reduction, survive one lethal hit per round"),
                    T(VesperUpgrade.PathOath, "Oath of Paths", "Veilstep", "Veilstep gains a second charge, 10s recharge each"),
                },
                new[]
                {
                    T(VesperUpgrade.BindingSigil, "Binding Sigil", "TwilightSeal", "Twilight Seal's root lasts 1.75s"),
                    T(VesperUpgrade.LongStep, "Long Step", "MirrorGuard", "Mirror Guard teleport range increased to 11m"),
                    T(VesperUpgrade.ClearMind, "Clear Mind", "DuskLance", "Dusk Lance and Ember Torrent recharge 25% faster"),
                },
                2, 0, 2, 1) },

            { "Vael", new TalentTree("VAEL", new Color(.43f, .82f, 1f),
                new[] { "Focus", "Focus talent", "Offence", "Defence" },
                new[]
                {
                    R(VaelUpgrade.Skycaller, "Skycaller", "SparkLance", "Ranged attacks deal extra damage against Stormmarked enemies",
                        T(VaelUpgrade.ArcConduit, "Arc Conduit", "ForkedSky", "Forked Sky bounces to all Stormmarked enemies for 60% damage"),
                        T(VaelUpgrade.LingeringCharge, "Lingering Storm", "@up", "Stormmarked lasts 9s")),
                    R(VaelUpgrade.ForceStave, "Stormstaff", "@stave", "Gale Sweep replaces Spark Lance. Stormbreak marks nearby enemies",
                        T(VaelUpgrade.HeavyThird, "Third Squall", "@quake", "Third Gale Sweep knocks back 3m"),
                        T(VaelUpgrade.RollingThunder, "Rolling Thunder", "@up", "Stormbreak's cooldown reduced by 1s per enemy hit (max 2s)")),
                },
                new[]
                {
                    T(VaelUpgrade.QuickSnap, "Sudden Thunder", "Thunderclap", "Thunderclap's wind-up reduced to 0.3s"),
                    T(VaelUpgrade.Overload, "Overload", "FulminatingBind", "Fulminating Bind stuns Stormmarked enemies for 2s"),
                    T(VaelUpgrade.ScorchedStep, "Blue Cinders", "@fire", "Flashstep's fire radius increased to 2.7m"),
                },
                new[]
                {
                    T(VaelUpgrade.CloudMantle, "Cloud Mantle", "Flashstep", "Flashstep grants a 35-damage shield for 4s"),
                    T(VaelUpgrade.Backlash, "Backlash", "GaleWard", "Gale Ward knocks enemies within 3m back 2.5m when destroyed"),
                    T(VaelUpgrade.SlipTheChains, "Slip the Chains", "@chain", "Flashstep removes slows and grants 15% movement speed for 2s"),
                },
                0, 0, 1, 0) },

            { "Rook", new TalentTree("ROOK", new Color(1f, .52f, .18f),
                new[] { "Hunting style", "Hunting talent", "Offence", "Defence" },
                new[]
                {
                    R(RangerUpgrade.Marksman, "Marksman", "Hexpiercer", "Enhances Hexpiercer. Fully charged hits reduce Raven Vault's cooldown by 1s",
                        T(RangerUpgrade.QuickenedCapacitors, "Hair Trigger", "@up", "30% faster charge"),
                        T(RangerUpgrade.Overpenetration, "Overpenetration", "Hexpiercer", "+15% damage per enemy pierced"),
                        T(RangerUpgrade.Witchmark, "Witchmark", "@mark", "Fully charged hits make victims take 15% more damage for 4s")),
                    R(RangerUpgrade.Skirmisher, "Skirmisher", "GhostfireBurst", "Enhances Ghostfire Burst. The first burst after Raven Vault fires 4 rounds, up from 3",
                        T(RangerUpgrade.ForkedFlame, "Forked Flame", "GhostfireBurst_EX", "New EX (20 energy). Rounds arc to a second enemy for 75% damage"),
                        T(RangerUpgrade.GhostfireOverload, "Kindled Powder", "GhostfireBurst", "Bursts that land every round grant 4 energy")),
                    R(RangerUpgrade.Trapper, "Trapper", "BriarTrap", "Enhances area control. Briar Trap range increased to 8m, up from 6m",
                        T(RangerUpgrade.LingeringShrapnel, "Iron Thicket", "Thornstorm", "Thornstorm lasts 50% longer and reaches 25% farther"),
                        T(RangerUpgrade.ThornTrail, "Thorn Trail", "RavenVault_EX", "New EX (30 energy). Raven Vault leaves slowing caltrops")),
                },
                new[]
                {
                    T(RangerUpgrade.ExecutionersRound, "Executioner's Round", "@mark", "Fully charged shots deal 25% more to enemies below 50% health"),
                    T(RangerUpgrade.PointBlankDoctrine, "Tight Choke", "Thornstorm_EX", "Iron Hail costs 25 energy, with 50% more knockback"),
                    T(RangerUpgrade.FastArming, "Fast Arming", "BriarTrap", "Briar Trap arms in 0.5s"),
                },
                new[]
                {
                    T(RangerUpgrade.RavensFlight, "Raven's Flight", "RavenVault", "Raven Vault gains a second charge"),
                    T(RangerUpgrade.RefractorField, "Ember Ward", "@shield", "Raven Vault grants a 20-damage barrier for 2s on landing"),
                    T(RangerUpgrade.HuntersResolve, "Hunter's Resolve", "@chain", "Knockback immunity during Hexpiercer and Four Knells"),
                },
                0, 2, 0, 1) },

            { "Neth", new TalentTree("NETH", new Color(.36f, 1f, .67f),
                new[] { "Path", "Path talent", "Offence", "Defence" },
                new[]
                {
                    R(NethUpgrade.PathOfVenom, "Path of Venom", "CrescentFang", "Enhances poison. Hollow Step's empowered strike applies 1 stack",
                        T(NethUpgrade.EnvenomedEdge, "Envenomed Edge", "CrescentFang", "Crescent Fang's cleave applies 2 poison stacks, up from 1"),
                        T(NethUpgrade.CripplingToxin, "Crippling Toxin", "@boot", "Poison slows by 5% per stack, up to 15%"),
                        T(NethUpgrade.HuntersPatience, "Hunter's Patience", "@mark", "+20% damage to poisoned enemies, up from 10%")),
                    R(NethUpgrade.PathOfWispBurn, "Path of Wispflare", "Wispflare", "Enhances Wispflare. Bursts reduce its cooldown by 1.5s",
                        T(NethUpgrade.TwinFlames, "Twin Flames", "Wispflare", "Wispflare gains a second charge"),
                        T(NethUpgrade.SpreadingFlame, "Spreading Flame", "@fire", "Bursts spread a half-strength burn to enemies within 3m"),
                        T(NethUpgrade.SmotheringFire, "Smothering Fire", "@drop", "Bursts reduce healing by 40%, up from 30%")),
                    R(NethUpgrade.PathOfShadow, "Path of Shadow", "NightShroud", "Enhances stealth. Night Shroud duration increased to 6s, up from 5s",
                        T(NethUpgrade.ReapingShadows, "Reaping Shadows", "HollowStep", "Scent of Blood also reduces Hollow Step's cooldown"),
                        T(NethUpgrade.Veilwalker, "Veilwalker", "NightShroud", "Restores 5 health per second in stealth"),
                        T(NethUpgrade.UnseenPassage, "Unseen Passage", "HollowStep_EX", "Hollow Step extends an active Night Shroud by 1.5s")),
                },
                new[]
                {
                    T(NethUpgrade.WitchfireVenom, "Smouldering Venom", "Wispflare", "Wispflare bursts also detonate poison"),
                    T(NethUpgrade.LingeringShade, "Lingering Shade", "HollowStep_EX", "Hollow Step's empowered strike lasts 5s"),
                    T(NethUpgrade.DeepRend, "Deep Rend", "VenomCut", "Venom Cut stuns for 1.6s from stealth"),
                },
                new[]
                {
                    T(NethUpgrade.ShadesEmbrace, "Shade's Embrace", "Blindside", "Blindside grants a 20-damage barrier for 3s"),
                    T(NethUpgrade.GhostStep, "Ghost Step", "@boot", "Leaving Night Shroud grants 15% movement speed for 2s"),
                    T(NethUpgrade.SlipFree, "Slip Free", "@chain", "Blindside removes slows, bleeds and burns"),
                },
                2, 2, 0, 1) },

            { "Ilyra", new TalentTree("ILYRA", new Color(1f, .77f, .37f),
                new[] { "Vow", "Vow talent", "Prayer", "Last Light" },
                new[]
                {
                    R(IlyraUpgrade.VowOfProtection, "Vow of Protection", "ShelteringWings", "Enhances damage sharing. Sheltering Wings grants healed allies a 10-damage barrier for 3s",
                        T(IlyraUpgrade.SharedBurden, "Shared Burden", "Heartstring", "Ally tether redirects 45% of damage, up from 35%"),
                        T(IlyraUpgrade.Sanctuary, "Sanctuary", "ShelteringWings", "Sheltering Wings grants 2 Faith on success"),
                        T(IlyraUpgrade.ClearSkies, "Mending Thread", "ClearSkies", "When Heartstring ends, heal the ally for 30% of the damage you carried")),
                    R(IlyraUpgrade.VowOfJudgement, "Vow of Judgement", "Heartstring_EX", "Enhances offensive Faith. Sunflare grants 1 Faith per enemy hit",
                        T(IlyraUpgrade.ZealousFervour, "Zealous Fervour", "Heartstring", "Enemy tether grants 1 Faith per 20 damage"),
                        T(IlyraUpgrade.SearingLight, "Searing Light", "@fire", "At 3+ Faith, Heartstring deals 50% more damage"),
                        T(IlyraUpgrade.Judgement, "Judgement", "@mark", "Ruby Verdict lasts 6s and makes its target take 15% more damage")),
                    R(IlyraUpgrade.VowOfMercy, "Vow of Mercy", "Dawnwell", "Enhances direct healing. Clear Skies also heals for 10",
                        T(IlyraUpgrade.OverflowingGrace, "Overflowing Grace", "@shield", "Overhealing grants a barrier (up to 15)"),
                        T(IlyraUpgrade.Communion, "Communion", "Dawnwell", "Dawnwell heals each ally for at least 70%"),
                        T(IlyraUpgrade.SwiftPrayers, "Swift Prayers", "@up", "Dawnwell recharge reduced to 6.75s from 9s")),
                },
                new[]
                {
                    T(IlyraUpgrade.WrathfulDoves, "Wrathful Doves", "VesperFlight", "Vesper Flight gains 1.5 damage per Faith. Hits on Ruby Verdict targets recharge Heartstring"),
                    T(IlyraUpgrade.SteadfastFaith, "Steadfast Faith", "@up", "Increases maximum Faith to 7, up from 5"),
                    T(IlyraUpgrade.LingeringBlessing, "Lingering Blessing", "Dawnwell", "Dawnwell repeats after 1s at 50% strength"),
                },
                new[]
                {
                    T(IlyraUpgrade.SaintsAegis, "Feather Ward", "LastLight", "On expiry, heals bound allies for 25% of damage absorbed"),
                    T(IlyraUpgrade.HolyPyre, "Ruby Pyre", "@fire", "Burst deals up to 90 damage and reduces healing by 40% for 3s"),
                    T(IlyraUpgrade.Rapture, "Rapture", "@drop", "On expiry, restores all Dawnwell charges and heals allies for 36"),
                },
                2, 1, 2, 0) },

            { "Morcant", new TalentTree("MORCANT", new Color(.71f, .91f, .22f),
                new[] { "Litany", "Litany talent", "Craft", "Defence" },
                new[]
                {
                    R(MorcantUpgrade.GiftOfRot, "Litany of Rot", "VenomPsalm", "Enhances Festering stacks. Rot Vial holds them for 4s, up from 3s",
                        T(MorcantUpgrade.Virulence, "Virulence", "VenomPsalm", "Maximum Festering increased to 5; +1s duration"),
                        T(MorcantUpgrade.BurstingPustules, "Last Rites", "@fire", "Detonates maximum Festering for 6 per stack"),
                        T(MorcantUpgrade.RotHarvest, "Rot Harvest", "@up", "Increases energy gained per Festering stack")),
                    R(MorcantUpgrade.GiftOfFlies, "Litany of Flies", "SummonKnellfly", "Enhances Summon Knellfly. A miss refunds 50% of its cooldown",
                        T(MorcantUpgrade.Swarm, "Swarm", "SummonKnellfly", "Summon Knellfly gains a second charge"),
                        T(MorcantUpgrade.CarrierFly, "Blight Courier", "SummonKnellfly_EX", "Flies apply 1 Festering per second"),
                        T(MorcantUpgrade.HungryBrood, "Hungry Brood", "DreadToll", "Expiring flies transfer once within 6m")),
                    R(MorcantUpgrade.GiftOfMending, "Litany of Mercy", "MercifulIncense", "Enhances ally support. Merciful Incense grants 15% movement speed",
                        T(MorcantUpgrade.FieldTriage, "Cleansing Smoke", "MercifulIncense", "Merciful Incense removes bleeding and burning"),
                        T(MorcantUpgrade.LeechDraught, "Leech Draught", "@drop", "Allies heal for 15% of damage to Festering targets"),
                        T(MorcantUpgrade.GratefulPatients, "Grateful Pilgrims", "@up", "Ally healing grants 1 energy per 4 health")),
                },
                new[]
                {
                    T(MorcantUpgrade.LingeringMiasma, "Lingering Miasma", "MercifulIncense_EX", "Incense clouds last 50% longer and spread 30% wider"),
                    T(MorcantUpgrade.FecundWard, "Gilded Reliquary", "AmberReliquary", "Amber Reliquary is 25% stronger and heals nearby allies for 20 when it breaks"),
                    T(MorcantUpgrade.Overdose, "Overflowing Grace", "@shield", "Overhealing grants a barrier (up to 15, for 3s)"),
                },
                new[]
                {
                    T(MorcantUpgrade.ChitinousWings, "Shell of Amber", "HollowFlight", "Hollow Flight recharges 25% faster and grants a 20-damage barrier"),
                    T(MorcantUpgrade.DisgustinglyResilient, "Vow of Endurance", "@drop", "30% less damage from area attacks and damage over time"),
                    T(MorcantUpgrade.RottingHide, "Thorned Cassock", "@claw", "Melee attackers gain 1 Festering"),
                },
                0, 1, 0, 1) },

            { "Sahar", new TalentTree("SAHAR", new Color(.89f, .55f, 1f),
                new[] { "Path", "Path talent", "Sorcery", "Time" },
                new[]
                {
                    R(SaharUpgrade.PathOfDawn, "Path of Dawn", "Dawnfall", "Enhances healing. Driftwind's ally heal increased to 18, up from 12",
                        T(SaharUpgrade.Rejuvenate, "Rejuvenate", "Dawnfall", "Dawnfall heals for a further 6 after 3.5s"),
                        T(SaharUpgrade.ShiftingDunes, "Shifting Dunes", "HourglassFall", "Hourglass Fall grants 1 Dawnfall charge per enemy hit")),
                    R(SaharUpgrade.PathOfNoon, "Path of Noon", "Stillglass", "Enhances defence. Stillglass duration increased to 1.5s, up from 1.2s",
                        T(SaharUpgrade.Sandshell, "Sandshell", "Driftwind", "Driftwind through an ally grants both a 14-damage barrier"),
                        T(SaharUpgrade.KineticWard, "Kinetic Ward", "Stillglass", "Stillglass grants a barrier per attack negated")),
                    R(SaharUpgrade.PathOfDusk, "Path of Dusk", "Duskbolt", "Hourglass Fall recharges 1s faster per curse it triggers (max 2s)",
                        T(SaharUpgrade.HastenedRuin, "Hastened Ruin", "Duskbolt", "Curses triggered early deal 4 additional damage"),
                        T(SaharUpgrade.SharedFate, "Shared Fate", "Duskbolt_EX", "Curses triggered by Hourglass Fall spread to one enemy within 4m")),
                },
                new[]
                {
                    T(SaharUpgrade.MidnightPyre, "Midnight Pyre", "@fire", "Stolen Hour leaves flames that deal 10 damage per second for 4s"),
                    T(SaharUpgrade.CursedReturn, "Cursed Return", "Stillglass_EX", "Projectiles returned by Stillglass apply the Hourglass Curse"),
                    T(SaharUpgrade.BrittleGlass, "Brittle Glass", "CrystalSweep", "Breaking Crystal Sweep applies the Hourglass Curse"),
                },
                new[]
                {
                    T(SaharUpgrade.EchoingHourglass, "Recurring Sands", "HourglassFall", "Recast Hourglass Fall within 2s for 10 damage and an Hourglass Curse"),
                    T(SaharUpgrade.LongPour, "Long Pour", "Driftwind", "Driftwind's range increased to 10m"),
                    T(SaharUpgrade.BorrowedTime, "Borrowed Time", "StolenHour", "Stolen Hour on an ally also reduces your cooldowns by 15%"),
                },
                2, 1, 0, 0) },

            { "Caelith", new TalentTree("CAELITH", new Color(1f, .33f, .41f),
                new[] { "Weapon", "Weapon talent", "Offence", "Blood" },
                new[]
                {
                    R(GuardUpgrade.Tithe, "Tithe", "Tithe", "Melee strikes with Harvest Arc for area damage and lifesteal",
                        T(GuardUpgrade.DeathFromAbove, "Shattering Descent", "Cinderfall", "Cinderfall stuns for 0.5s on impact"),
                        T(GuardUpgrade.SeraphicAscension, "Everlasting Crown", "VotiveCrown", "Votive Crown duration increased to 7s, up from 5s")),
                    R(GuardUpgrade.Tribute, "Tribute", "@axe", "High damage per hit with an area heal over time",
                        T(GuardUpgrade.HeadsmansDue, "Headsman's Due", "@axe", "Executioner's Cleave slows by 50%, up from 30%"),
                        T(GuardUpgrade.Wellspring, "Wellspring", "@drop", "Ruby Spring lasts 5s and heals for 2s after leaving")),
                    R(GuardUpgrade.Penance, "Penance", "@glaive", "Extended melee range with a bouncing heal",
                        T(GuardUpgrade.DancingBlade, "Dancing Blade", "@glaive", "Both Twin Crescent spins hitting the same enemy grant 20 energy"),
                        T(GuardUpgrade.BloodRicochet, "Blood Ricochet", "Lifethread", "Lifethread's bounce heals for 18, up from 10")),
                },
                new[]
                {
                    T(GuardUpgrade.CrimsonMomentum, "Tailwind", "Wingstrike", "Wingstrike and Returning Edge cooldown reduced to 9s from 13s"),
                    T(GuardUpgrade.BladeOfVow, "Echoing Edge", "Wingstrike_EX", "Returning Edge bounces to 2 further targets at 50% effect"),
                    T(GuardUpgrade.DeathMask, "Votive Terror", "BloodGift_EX", "Reclamation applies panic for 0.8s"),
                },
                new[]
                {
                    T(GuardUpgrade.BloodWard, "Blood Ward", "@shield", "Health costs grant a shield for 50% of the amount for 2s"),
                    T(GuardUpgrade.DeepVeins, "Deep Veins", "@drop", "+25 health. Last Ember no longer disables healing abilities"),
                    T(GuardUpgrade.IronHalo, "Gilded Ward", "@up", "Once per round, reaching 20% health grants a 40-damage shield"),
                },
                2, 1, 0, 0) },

            { "Varkesh", new TalentTree("VARKESH", new Color(1f, .32f, .12f),
                new[] { "Breath", "Breath talent", "Offence", "Defence" },
                new[]
                {
                    R(VarkeshUpgrade.CinderVolley, "Cinder Volley", "CinderVolley", "Sustained fire that rewards close range. Up to 36 damage, 5s cooldown",
                        T(VarkeshUpgrade.FocusedHeat, "Focused Heat", "CinderVolley", "Spread reduced to 14 degrees"),
                        T(VarkeshUpgrade.StalkingFire, "Stalking Fire", "@boot", "Movement speed while firing increased to 85%"),
                        T(VarkeshUpgrade.SearingBind, "Searing Bind", "@chain", "8+ hits on one enemy slow by 30% for 1.5s")),
                    R(VarkeshUpgrade.InfernalBreath, "Infernal Breath", "CinderVolley_InfernalBreath", "Close-range cone. 24 damage over 1.5s and burning, 6s cooldown",
                        T(VarkeshUpgrade.LingeringHeat, "Lingering Heat", "@fire", "Burning lasts 4.5s"),
                        T(VarkeshUpgrade.SmoulderingGround, "Smouldering Ground", "MagmaSeed", "Magma Seed burns a 2m area for 3s, 6 damage per second"),
                        T(VarkeshUpgrade.ScorchedFlesh, "Scorched Flesh", "@drop", "Burning reduces healing by 30%")),
                    R(VarkeshUpgrade.FurnaceSpit, "Furnace Spit", "CinderVolley_FurnaceGlob", "Slow area projectile. 28 damage, 7s cooldown, double damage to shields",
                        T(VarkeshUpgrade.Flashpoint, "Flashpoint", "@up", "Projectile speed increased by 30%"),
                        T(VarkeshUpgrade.ScaleBreaker, "Scale Breaker", "@edge", "2.5x shield damage, 50% armour penetration"),
                        T(VarkeshUpgrade.PointBlank, "Point Blank", "@mark", "6 additional damage within 4m")),
                },
                new[]
                {
                    T(VarkeshUpgrade.SharpenedTalons, "Sharpened Talons", "FangRake", "The claw charges in 6s"),
                    T(VarkeshUpgrade.EndlessHunt, "Endless Hunt", "HuntingRush", "Hunting Rush can hit a second enemy, for 12 damage"),
                    T(VarkeshUpgrade.DeepEruption, "Deep Eruption", "MagmaSeed_EX", "Magma Seed's radius increased to 3m"),
                },
                new[]
                {
                    T(VarkeshUpgrade.IronScales, "Iron Scales", "@shield", "30% of damage taken is deferred to the Pain pool"),
                    T(VarkeshUpgrade.SlowBurn, "Slow Burn", "@drop", "The Pain pool lasts 4.5s"),
                    T(VarkeshUpgrade.PatientPredator, "Patient Predator", "BaredFangs", "Bared Fangs guards you for 1.5s"),
                },
                1, 2, 1, 0) },
        };
    }
}
