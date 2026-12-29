using System.Collections.Generic;
using Anathema.Abilities.Bullgryn;
using Anathema.Abilities.GreyKnightInterceptor;
using Anathema.Abilities.Hospitaller;
using Anathema.Abilities.KhorneBerserker;
using Anathema.Abilities.Mandrake;
using Anathema.Abilities.OrkNob;
using Anathema.Abilities.PlagueSurgeon;
using Anathema.Abilities.Psyker;
using Anathema.Abilities.SanguinaryGuard;
using Anathema.Abilities.SkitariiRanger;
using Anathema.Abilities.Sorcerer;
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
            { "KhorneBerserker", new TalentTree("KHORNE BERSERKER", new Color(1.00f, 0.35f, 0.24f),
                new[] { "Weapon", "Weapon talent", "Offence", "Defence" },
                new[]
                {
                    R(BerserkerUpgrade.TwinAxes, "Dual Chainaxes", "AxeChop", "Rewards uptime by building Rage, which increases attack speed",
                        T(BerserkerUpgrade.ChainFrenzy, "Chain Frenzy", "AxeToss", "Axe Toss: 30% faster recharge, hits grant Rage"),
                        T(BerserkerUpgrade.CrimsonMomentum, "Crimson Momentum", "@up", "Rage: +2 maximum stacks, 3.5s duration"),
                        T(BerserkerUpgrade.RelentlessPursuit, "Relentless Pursuit", "@boot", "+3% movement speed per Rage stack")),
                    R(BerserkerUpgrade.Eviscerator, "Eviscerator", "@evis", "High single-target burst with bonus damage to wounded targets",
                        T(BerserkerUpgrade.HeadsmansMark, "Headsman's Mark", "@mark", "Descent: 30% faster recharge, bonus from 70% health"),
                        T(BerserkerUpgrade.WhettedEdge, "Whetted Edge", "@edge", "70% armour penetration, double damage to shields"),
                        T(BerserkerUpgrade.SwiftExecution, "Swift Execution", "@up", "20% faster strike wind-up")),
                    R(BerserkerUpgrade.HeavyChainaxe, "Heavy Chainaxe", "@axe", "Area damage with bleed and knockback",
                        T(BerserkerUpgrade.RendingGouges, "Rending Gouges", "@claw", "Bleeds: 60% more damage, +2s duration"),
                        T(BerserkerUpgrade.Earthshaker, "Earthshaker", "@quake", "Gorecleave: +25% range, +50% knockback"),
                        T(BerserkerUpgrade.ButchersStride, "Butcher's Stride", "@boot", "Gorecleave hits grant 15% movement speed for 2s")),
                },
                new[]
                {
                    T(BerserkerUpgrade.GoreRush, "Gore Rush", "AxeRush", "Axe Rush recharges 35% faster and applies bleed"),
                    T(BerserkerUpgrade.Hamstring, "Hamstring", "Maim", "Maim's slow is increased to 45% and applies bleed"),
                    T(BerserkerUpgrade.VengefulBlood, "Vengeful Blood", "BerserkerCounter", "Counter recharges 35% faster and retaliates for 50% more damage"),
                },
                new[]
                {
                    T(BerserkerUpgrade.FeelNoPain, "Feel No Pain", "@shield", "Hits of 20+ damage grant 35% damage reduction for 3s"),
                    T(BerserkerUpgrade.CrimsonCommunion, "Blood-Fuelled Regeneration", "@drop", "Melee attacks heal for 15% of damage dealt"),
                    T(BerserkerUpgrade.Unstoppable, "Unstoppable", "@chain", "Reduces crowd control duration by 40%"),
                },
                1, 1, 1, 2) },

            { "Bullgryn", new TalentTree("BULLGRYN", new Color(0.95f, 0.65f, 0.10f),
                new[] { "Weapon", "Weapon talent", "Offence", "Defence" },
                new[]
                {
                    R(BullgrynUpgrade.SlabMaul, "Slab Maul", "SlabMaul", "Melee area damage with periodic knockback; full Grit empowers a stunning slam",
                        T(BullgrynUpgrade.Haymaker, "Haymaker", "SlabMaul", "Every 10s, a hit deals 50% more and knocks back 3m; wall hits stun"),
                        T(BullgrynUpgrade.BigSwings, "Big Swings", "@up", "150 degree arc, 3.1m range; knocks back every second hit"),
                        T(BullgrynUpgrade.GroundPounder, "Ground Pounder", "@quake", "Slab Slam hits all enemies within 3.6m and stuns for 1s")),
                    R(BullgrynUpgrade.GrenadierGauntlet, "Grenadier Gauntlet", "@gun", "Ranged area damage at 4-11m; full Grit empowers a slowing shell",
                        T(BullgrynUpgrade.ShortFuse, "Short Fuse", "@fire", "Minimum range 2.5m, detonation time 0.45s"),
                        T(BullgrynUpgrade.ClusterShell, "Cluster Shell", "@quake", "Krak Shell releases a second explosion for 8 damage"),
                        T(BullgrynUpgrade.Suppression, "Suppression", "@boot", "Krak Shell's slow lasts 2.5s")),
                },
                new[]
                {
                    T(BullgrynUpgrade.Bonebreaker, "Bonebreaker", "ShieldBash", "Shield Bash's slow is increased to 45% for 2.5s"),
                    T(BullgrynUpgrade.Headlong, "Headlong", "BullCharge", "Bull Charge recharges 25% faster"),
                    T(BullgrynUpgrade.GoodCatch, "Good Catch", "ChainHaul", "Chain Haul hits reduce its cooldown by 3s"),
                },
                new[]
                {
                    T(BullgrynUpgrade.ReinforcedSlab, "Reinforced Slab", "Brace", "Increases Brace stamina by 40%"),
                    T(BullgrynUpgrade.GetBehindMe, "Get Behind Me", "ChainHaul", "Chain Haul grants pulled allies a 20-damage barrier for 3s"),
                    T(BullgrynUpgrade.Stubborn, "Stubborn", "@shield", "Grit begins to decay after 6s"),
                },
                0, 0, 0, 1) },

            { "GreyKnight", new TalentTree("GREY KNIGHT INTERCEPTOR", new Color(0.45f, 0.75f, 1.00f),
                new[] { "Weapon", "Weapon talent", "Order", "Technique" },
                new[]
                {
                    R(GreyKnightUpgrade.HalberdStormBolter, "Halberd & Storm Bolter", "HalberdSweep", "Sustained ranged damage with a melee area attack",
                        T(GreyKnightUpgrade.BladeDiscipline, "Blade Discipline", "HalberdSweep", "Empowered sweep range increased by 0.8m"),
                        T(GreyKnightUpgrade.ClosingFire, "Closing Fire", "BasicAttack", "Teleport Strike grants 30% bolter attack speed for 3s")),
                    R(GreyKnightUpgrade.Daemonhammer, "Daemonhammer", "@hammer", "Melee control with extended reach and an area stun",
                        T(GreyKnightUpgrade.Aftershock, "Aftershock", "@quake", "Ground slam repeats after 0.5s for 7 damage"),
                        T(GreyKnightUpgrade.Momentum, "Momentum", "@up", "Slam hits reduce the next sweep's wind-up by 40%")),
                    R(GreyKnightUpgrade.Psycannon, "Psycannon", "@gun", "Ranged area damage with an area panic",
                        T(GreyKnightUpgrade.RapidOvercharge, "Rapid Overcharge", "@up", "Overcharged Round's charge time reduced to 0.6s"),
                        T(GreyKnightUpgrade.Shockburst, "Shockburst", "@fire", "Overcharged Round knocks enemies back 2m")),
                },
                new[]
                {
                    T(GreyKnightUpgrade.PurifierOrder, "Purifier Order", "@fire", "Purifying Flame replaces Smite; abilities apply burning"),
                    T(GreyKnightUpgrade.PaladinOrder, "Paladin Order", "@shield", "10% damage reduction, survive one lethal hit per round"),
                    T(GreyKnightUpgrade.InterceptorOrder, "Interceptor Order", "TeleportStrike", "Teleport Strike gains a second charge, 10s recharge each"),
                },
                new[]
                {
                    T(GreyKnightUpgrade.BindingSigil, "Binding Sigil", "Consecrate", "Consecrate's root lasts 1.75s"),
                    T(GreyKnightUpgrade.LongStep, "Long Step", "InterceptorCounter", "Counter teleport range increased to 11m"),
                    T(GreyKnightUpgrade.ClearMind, "Clear Mind", "Smite", "Smite and Purifying Flame recharge 25% faster"),
                },
                2, 0, 2, 1) },

            { "Psyker", new TalentTree("PSYKER", new Color(0.70f, 0.50f, 1.00f),
                new[] { "Focus", "Focus talent", "Offence", "Defence" },
                new[]
                {
                    R(PsykerUpgrade.WarpLightning, "Warp Lightning", "WarpBolt", "Ranged damage that rewards applying Charged",
                        T(PsykerUpgrade.ArcConduit, "Arc Conduit", "ChainLightning", "Chain Lightning bounces to all Charged enemies for 60% damage"),
                        T(PsykerUpgrade.LingeringCharge, "Lingering Charge", "@up", "Charged lasts 9s")),
                    R(PsykerUpgrade.ForceStave, "Force Stave", "@stave", "Melee control; Kine Slam applies Charged in an area",
                        T(PsykerUpgrade.HeavyThird, "Heavy Third", "@quake", "Third Stave Sweep knocks back 3m"),
                        T(PsykerUpgrade.KineSurge, "Kine Surge", "@up", "Kine Slam's cooldown reduced by 1s per enemy hit (max 2s)")),
                },
                new[]
                {
                    T(PsykerUpgrade.QuickSnap, "Quick Snap", "Discharge", "Discharge's wind-up reduced to 0.3s"),
                    T(PsykerUpgrade.Overload, "Overload", "Cripple", "Cripple stuns Charged enemies for 2s"),
                    T(PsykerUpgrade.ScorchedStep, "Scorched Step", "@fire", "Warp Step's fire radius increased to 2.7m"),
                },
                new[]
                {
                    T(PsykerUpgrade.WarpWard, "Warp Ward", "WarpStep", "Warp Step grants a 35-damage shield for 4s"),
                    T(PsykerUpgrade.Backlash, "Backlash", "PsychicBarrier", "Psychic Barrier knocks enemies within 3m back 2.5m when destroyed"),
                    T(PsykerUpgrade.SlipTheChains, "Slip the Chains", "@chain", "Warp Step removes slows and grants 15% movement speed for 2s"),
                },
                0, 0, 1, 0) },

            { "SkitariiRanger", new TalentTree("SKITARII RANGER", new Color(0.35f, 0.90f, 0.95f),
                new[] { "Doctrine", "Doctrine talent", "Offence", "Defence" },
                new[]
                {
                    R(RangerUpgrade.Marksman, "Marksman", "TransuranicShot", "Enhances Transuranic Shot. Fully charged hits reduce Disengage's cooldown by 1s",
                        T(RangerUpgrade.QuickenedCapacitors, "Quickened Capacitors", "@up", "30% faster charge"),
                        T(RangerUpgrade.Overpenetration, "Overpenetration", "TransuranicShot", "+15% damage per enemy pierced"),
                        T(RangerUpgrade.RadSaturation, "Rad-Saturation", "@mark", "Full charge: +15% damage taken for 4s")),
                    R(RangerUpgrade.Skirmisher, "Skirmisher", "GalvanicShot", "Enhances Galvanic Shot. The first burst after Disengage fires 4 rounds, up from 3",
                        T(RangerUpgrade.ArcRound, "Arc Round", "GalvanicShot_EX", "New EX (20 energy): rounds arc to a second enemy for 75%"),
                        T(RangerUpgrade.GalvanicOverload, "Galvanic Overload", "GalvanicShot", "Bursts that land every round grant 4 energy")),
                    R(RangerUpgrade.Trapper, "Trapper", "NoosphericSnare", "Enhances area control. Noospheric Snare range increased to 8m, up from 6m",
                        T(RangerUpgrade.LingeringShrapnel, "Lingering Shrapnel", "ShrapnelField", "Shrapnel Field: +50% duration, +25% radius"),
                        T(RangerUpgrade.CaltropBurst, "Caltrop Burst", "Disengage_EX", "New EX (30 energy): Disengage leaves slowing caltrops")),
                },
                new[]
                {
                    T(RangerUpgrade.ExecutionersRound, "Executioner's Round", "@mark", "Fully charged shots deal 25% more to enemies below 50% health"),
                    T(RangerUpgrade.PointBlankDoctrine, "Point-Blank Doctrine", "ShrapnelField_EX", "Scattershot costs 25 energy, with 50% more knockback"),
                    T(RangerUpgrade.FastArming, "Fast Arming", "NoosphericSnare", "Noospheric Snare arms in 0.5s"),
                },
                new[]
                {
                    T(RangerUpgrade.ServoLeap, "Servo-Leap", "Disengage", "Disengage gains a second charge"),
                    T(RangerUpgrade.RefractorField, "Refractor Field", "@shield", "Disengage grants a 20-damage barrier for 2s on landing"),
                    T(RangerUpgrade.AugmeticBracing, "Augmetic Bracing", "@chain", "Knockback immunity during Transuranic Shot and Culling Volley"),
                },
                0, 2, 0, 1) },

            { "Mandrake", new TalentTree("MANDRAKE", new Color(0.45f, 1.00f, 0.30f),
                new[] { "Path", "Path talent", "Offence", "Defence" },
                new[]
                {
                    R(MandrakeUpgrade.PathOfVenom, "Path of Venom", "GlimmersteelBlade", "Enhances poison. Shadow Jump's empowered strike applies 1 stack",
                        T(MandrakeUpgrade.EnvenomedEdge, "Envenomed Edge", "GlimmersteelBlade", "Cleave applies 2 poison stacks, up from 1"),
                        T(MandrakeUpgrade.CripplingToxin, "Crippling Toxin", "@boot", "Poison slows by 5% per stack, up to 15%"),
                        T(MandrakeUpgrade.HuntersPatience, "Hunter's Patience", "@mark", "+20% damage to poisoned enemies, up from 10%")),
                    R(MandrakeUpgrade.PathOfBalefire, "Path of Balefire", "BalefireBolt", "Enhances Balefire. Bursts reduce its cooldown by 1.5s",
                        T(MandrakeUpgrade.TwinFlames, "Twin Flames", "BalefireBolt", "Balefire gains a second charge"),
                        T(MandrakeUpgrade.SpreadingFlame, "Spreading Flame", "@fire", "Bursts apply 50% Balefire within 3m"),
                        T(MandrakeUpgrade.SmotheringFire, "Smothering Fire", "@drop", "Bursts reduce healing by 40%, up from 30%")),
                    R(MandrakeUpgrade.PathOfShadow, "Path of Shadow", "ShadowVeil", "Enhances stealth. Shadow Veil duration increased to 6s, up from 5s",
                        T(MandrakeUpgrade.ReapingShadows, "Reaping Shadows", "ShadowJump", "Soul Harvest also reduces Shadow Jump's cooldown"),
                        T(MandrakeUpgrade.Veilwalker, "Veilwalker", "ShadowVeil", "Restores 5 health per second in stealth"),
                        T(MandrakeUpgrade.UnseenPassage, "Unseen Passage", "ShadowJump_EX", "Shadow Jump extends an active Shadow Veil by 1.5s")),
                },
                new[]
                {
                    T(MandrakeUpgrade.WitchfireVenom, "Witchfire Venom", "BalefireBolt", "Balefire bursts also detonate poison"),
                    T(MandrakeUpgrade.LingeringShade, "Lingering Shade", "ShadowJump_EX", "Shadow Jump's empowered strike lasts 5s"),
                    T(MandrakeUpgrade.DeepRend, "Deep Rend", "ShadowRend", "Shadow Rend stuns for 1.6s from stealth"),
                },
                new[]
                {
                    T(MandrakeUpgrade.ShadesEmbrace, "Shade's Embrace", "UmbralRiposte", "Umbral Riposte grants a 20-damage barrier for 3s"),
                    T(MandrakeUpgrade.GhostStep, "Ghost Step", "@boot", "Leaving Shadow Veil grants 15% movement speed for 2s"),
                    T(MandrakeUpgrade.SlipFree, "Slip Free", "@chain", "Umbral Riposte removes slows, bleeds and burns"),
                },
                2, 2, 0, 1) },

            { "Hospitaller", new TalentTree("HOSPITALLER", new Color(1.00f, 0.85f, 0.45f),
                new[] { "Vow", "Vow talent", "Prayer", "Martyrdom" },
                new[]
                {
                    R(HospitallerUpgrade.VowOfProtection, "Vow of Protection", "MartyrsGrace", "Enhances damage sharing. Martyr's Grace grants healed allies a 10-damage barrier for 3s",
                        T(HospitallerUpgrade.SharedBurden, "Shared Burden", "SanctifiedTether", "Ally tether redirects 45% of damage, up from 35%"),
                        T(HospitallerUpgrade.Sanctuary, "Sanctuary", "MartyrsGrace", "Martyr's Grace grants 2 Faith on success"),
                        T(HospitallerUpgrade.Absolution, "Absolution", "Absolution", "Ending an ally tether heals 30% of damage taken")),
                    R(HospitallerUpgrade.VowOfJudgement, "Vow of Judgement", "SanctifiedTether_EX", "Enhances offensive Faith. Blinding Radiance grants 1 Faith per enemy hit",
                        T(HospitallerUpgrade.ZealousFervour, "Zealous Fervour", "SanctifiedTether", "Enemy tether grants 1 Faith per 20 damage"),
                        T(HospitallerUpgrade.SearingLight, "Searing Light", "@fire", "3+ Faith: +50% tether damage"),
                        T(HospitallerUpgrade.Judgement, "Judgement", "@mark", "Penance: 6s duration, +15% damage taken")),
                    R(HospitallerUpgrade.VowOfMercy, "Vow of Mercy", "SanctusPulse", "Enhances direct healing. Absolution also heals for 10",
                        T(HospitallerUpgrade.OverflowingGrace, "Overflowing Grace", "@shield", "Overhealing grants a barrier (up to 15)"),
                        T(HospitallerUpgrade.Communion, "Communion", "SanctusPulse", "Pulse heals each ally for at least 70%"),
                        T(HospitallerUpgrade.SwiftPrayers, "Swift Prayers", "@up", "Pulse recharge reduced to 6.75s from 9s")),
                },
                new[]
                {
                    T(HospitallerUpgrade.WrathfulDoves, "Wrathful Doves", "DoveStrike", "+1.5 damage per Faith; hits on Penance targets recharge tether"),
                    T(HospitallerUpgrade.SteadfastFaith, "Steadfast Faith", "@up", "Increases maximum Faith to 7, up from 5"),
                    T(HospitallerUpgrade.LingeringBlessing, "Lingering Blessing", "SanctusPulse", "Sanctus Pulse repeats after 1s at 50% strength"),
                },
                new[]
                {
                    T(HospitallerUpgrade.SaintsAegis, "Saint's Aegis", "Martyrdom", "On expiry, heals bound allies for 25% of damage absorbed"),
                    T(HospitallerUpgrade.HolyPyre, "Holy Pyre", "@fire", "Maximum burst damage 90; reduces healing by 40% for 3s"),
                    T(HospitallerUpgrade.Rapture, "Rapture", "@drop", "On expiry, restores all Pulse charges and heals allies for 36"),
                },
                2, 1, 2, 0) },

            { "PlagueSurgeon", new TalentTree("PLAGUE SURGEON", new Color(0.55f, 0.85f, 0.20f),
                new[] { "Gift", "Gift talent", "Craft", "Defence" },
                new[]
                {
                    R(PlagueSurgeonUpgrade.GiftOfRot, "Gift of Rot", "PlagueSpit", "Enhances Festering stacks. Pox Flask holds them for 4s, up from 3s",
                        T(PlagueSurgeonUpgrade.Virulence, "Virulence", "PlagueSpit", "Maximum Festering increased to 5; +1s duration"),
                        T(PlagueSurgeonUpgrade.BurstingPustules, "Bursting Pustules", "@fire", "Detonates maximum Festering for 6 per stack"),
                        T(PlagueSurgeonUpgrade.RotHarvest, "Rot Harvest", "@up", "Increases energy gained per Festering stack")),
                    R(PlagueSurgeonUpgrade.GiftOfFlies, "Gift of Flies", "PestilentFly", "Enhances Pestilent Fly. A miss refunds 50% of its cooldown",
                        T(PlagueSurgeonUpgrade.Swarm, "Swarm", "PestilentFly", "Pestilent Fly gains a second charge"),
                        T(PlagueSurgeonUpgrade.CarrierFly, "Carrier Fly", "PestilentFly_EX", "Flies apply 1 Festering per second"),
                        T(PlagueSurgeonUpgrade.HungryBrood, "Hungry Brood", "PestilentBurst", "Expiring flies transfer once within 6m")),
                    R(PlagueSurgeonUpgrade.GiftOfMending, "Gift of Mending", "PlagueCloud", "Enhances ally support. Restorative Cloud grants 15% movement speed",
                        T(PlagueSurgeonUpgrade.FieldTriage, "Field Triage", "PlagueCloud", "Cloud removes bleed and burn"),
                        T(PlagueSurgeonUpgrade.LeechDraught, "Leech Draught", "@drop", "Allies heal for 15% of damage to Festering targets"),
                        T(PlagueSurgeonUpgrade.GratefulPatients, "Grateful Patients", "@up", "Ally healing grants 1 energy per 4 health")),
                },
                new[]
                {
                    T(PlagueSurgeonUpgrade.LingeringMiasma, "Lingering Miasma", "PlagueCloud_EX", "Plague Clouds: +50% duration, +30% radius"),
                    T(PlagueSurgeonUpgrade.FecundWard, "Fecund Ward", "WardOfPlague", "Ward of Plague: +25% strength; rupture heals allies for 20"),
                    T(PlagueSurgeonUpgrade.Overdose, "Overdose", "@shield", "Overhealing grants a barrier (up to 15, for 3s)"),
                },
                new[]
                {
                    T(PlagueSurgeonUpgrade.ChitinousWings, "Chitinous Wings", "WingedEscape", "Winged Escape recharges 25% faster and grants a 20-damage barrier"),
                    T(PlagueSurgeonUpgrade.DisgustinglyResilient, "Disgustingly Resilient", "@drop", "30% less damage from area attacks and damage over time"),
                    T(PlagueSurgeonUpgrade.RottingHide, "Rotting Hide", "@claw", "Melee attackers gain 1 Festering"),
                },
                0, 1, 0, 1) },

            { "Sorcerer", new TalentTree("THOUSAND SONS SORCERER", new Color(0.30f, 0.75f, 1.00f),
                new[] { "Cult", "Cult talent", "Sorcery", "Time" },
                new[]
                {
                    R(SorcererUpgrade.CultOfPavoni, "Cult of Pavoni", "MendingSands", "Enhances healing. Dust Form's ally heal increased to 18, up from 12",
                        T(SorcererUpgrade.Rejuvenate, "Rejuvenate", "MendingSands", "Mending Sands heals for a further 6 after 3.5s"),
                        T(SorcererUpgrade.ShiftingDunes, "Shifting Dunes", "SinkingSands", "Sinking Sands grants 1 Mending Sands charge per enemy hit")),
                    R(SorcererUpgrade.CultOfRaptora, "Cult of Raptora", "KineShield", "Enhances defence. Kine Shield duration increased to 1.5s, up from 1.2s",
                        T(SorcererUpgrade.Sandshell, "Sandshell", "DustForm", "Dust Form through an ally grants both a 14-damage barrier"),
                        T(SorcererUpgrade.KineticWard, "Kinetic Ward", "KineShield", "Kine Shield grants a barrier per attack negated")),
                    R(SorcererUpgrade.CultOfCorvidae, "Cult of Corvidae", "SandsOfProspero", "Enhances curses. Each one Sinking Sands triggers reduces its cooldown by 1s (max 2s)",
                        T(SorcererUpgrade.HastenedRuin, "Hastened Ruin", "SandsOfProspero", "Curses triggered early deal 4 additional damage"),
                        T(SorcererUpgrade.SharedFate, "Shared Fate", "SandsOfProspero_EX", "Curses triggered by Sinking Sands spread to one enemy within 4m")),
                },
                new[]
                {
                    T(SorcererUpgrade.FiresOfTzeentch, "Fires of Tzeentch", "@fire", "Weaver of Fates creates warpfire: 10 damage per second for 4s"),
                    T(SorcererUpgrade.CursedReturn, "Cursed Return", "KineShield_EX", "Kine Shield's returned projectile applies the Curse"),
                    T(SorcererUpgrade.BrittleGlass, "Brittle Glass", "DustglassTouch", "Dustglass applies the Curse when broken"),
                },
                new[]
                {
                    T(SorcererUpgrade.EchoingHourglass, "Recurring Sands", "SinkingSands", "Sinking Sands can be recast within 2s for 10 damage, applying the Curse"),
                    T(SorcererUpgrade.LongPour, "Long Pour", "DustForm", "Dust Form's range increased to 10m"),
                    T(SorcererUpgrade.BorrowedTime, "Borrowed Time", "WeaverOfFates", "Weaver of Fates on an ally also reduces your cooldowns by 15%"),
                },
                2, 1, 0, 0) },

            { "SanguinaryGuard", new TalentTree("SANGUINARY GUARD", new Color(1.00f, 0.25f, 0.25f),
                new[] { "Weapon", "Weapon talent", "Offence", "Blood" },
                new[]
                {
                    R(GuardUpgrade.PowerSword, "Power Sword", "Chainsword", "Balanced melee damage with an area lifesteal",
                        T(GuardUpgrade.DeathFromAbove, "Death from Above", "JumpPackDescent", "Jump Pack stuns for 0.5s on impact"),
                        T(GuardUpgrade.SeraphicAscension, "Seraphic Ascension", "WingsOfTheAngel", "Wings of the Angel duration increased to 7s, up from 5s")),
                    R(GuardUpgrade.EncarmineAxe, "Encarmine Axe", "@axe", "High damage per hit with an area heal over time",
                        T(GuardUpgrade.HeadsmansDue, "Headsman's Due", "@axe", "Executioner's Cleave's slow increased to 50%, up from 30%"),
                        T(GuardUpgrade.Wellspring, "Wellspring", "@drop", "Sanguine Font: 5s duration, healing persists for 2s")),
                    R(GuardUpgrade.GlaiveEncarmine, "Glaive Encarmine", "@glaive", "Extended melee range with a bouncing heal",
                        T(GuardUpgrade.DancingBlade, "Dancing Blade", "@glaive", "Hitting one enemy with both Crescent spins grants 20 energy"),
                        T(GuardUpgrade.BloodRicochet, "Blood Ricochet", "BloodTransfusion", "Transfusion's bounce heals for 18, up from 10")),
                },
                new[]
                {
                    T(GuardUpgrade.CrimsonMomentum, "Crimson Momentum", "CrimsonRush", "Crimson Rush and Blade Hurl cooldown reduced to 9s from 13s"),
                    T(GuardUpgrade.BladeOfSanguinius, "Blade of Sanguinius", "CrimsonRush_EX", "Blade Hurl bounces to 2 further targets at 50% effect"),
                    T(GuardUpgrade.DeathMask, "Death Mask", "ChaliceOffering_EX", "Chalice of Wrath applies panic for 0.8s"),
                },
                new[]
                {
                    T(GuardUpgrade.BloodWard, "Blood Ward", "@shield", "Health costs grant a shield for 50% of the amount for 2s"),
                    T(GuardUpgrade.DeepVeins, "Deep Veins", "@drop", "+25 health; Red Thirst no longer disables healing abilities"),
                    T(GuardUpgrade.IronHalo, "Iron Halo", "@up", "Once per round, reaching 20% health grants a 40-damage shield"),
                },
                2, 1, 0, 0) },

            { "OrkNob", new TalentTree("ORK NOB", new Color(0.45f, 0.85f, 0.20f),
                new[] { "Gun", "Gun talent", "Offence", "Defence" },
                new[]
                {
                    R(NobUpgrade.KustomShoota, "Kustom Shoota", "KustomShoota", "Sustained fire that rewards close range. Up to 36 damage, 5s cooldown",
                        T(NobUpgrade.MoreDakka, "More Dakka", "KustomShoota", "Spread reduced to 14 degrees"),
                        T(NobUpgrade.RunninDakka, "Runnin' Dakka", "@boot", "Movement speed while firing increased to 85%"),
                        T(NobUpgrade.GetPinned, "Get Pinned!", "@chain", "8+ hits on one enemy slow by 30% for 1.5s")),
                    R(NobUpgrade.Burna, "Burna", "KustomShoota_Burna", "Close-range cone. 24 damage over 1.5s and burning, 6s cooldown",
                        T(NobUpgrade.HotterBurna, "Hotter Burna", "@fire", "Burning lasts 4.5s"),
                        T(NobUpgrade.BurnyBombz, "Burny Bombz", "Stikkbomb", "Stikkbomb burns a 2m area for 3s, 6 damage per second"),
                        T(NobUpgrade.ExtraCrispy, "Extra Crispy", "@drop", "Burning reduces healing by 30%")),
                    R(NobUpgrade.RokkitLauncha, "Rokkit Launcha", "KustomShoota_Rokkit", "Slow area projectile. 28 damage, 7s cooldown, double damage to shields",
                        T(NobUpgrade.FastaRokkits, "Fasta Rokkits", "@up", "Projectile speed increased by 30%"),
                        T(NobUpgrade.TankBusta, "Tank Busta", "@edge", "2.5x shield damage, 50% armour penetration"),
                        T(NobUpgrade.DangerClose, "Danger Close", "@mark", "6 additional damage within 4m")),
                },
                new[]
                {
                    T(NobUpgrade.ItchinToKrump, "Itchin' to Krump", "BigChoppa", "The choppa charges in 6s"),
                    T(NobUpgrade.KeepRunnin, "Keep Runnin'", "ErWeGo", "'Ere We Go! can hit a second enemy, for 12 damage"),
                    T(NobUpgrade.BiggerBoomz, "Bigger Boomz", "Stikkbomb_EX", "Stikkbomb's radius increased to 3m"),
                },
                new[]
                {
                    T(NobUpgrade.EavyArmour, "'Eavy Armour", "@shield", "30% of damage taken is deferred to the Pain pool"),
                    T(NobUpgrade.ShrugItOff, "Shrug It Off", "@drop", "The Pain pool lasts 4.5s"),
                    T(NobUpgrade.ComeOnThen, "Come On Then!", "ItMe", "'It Me!'s guard lasts 1.5s"),
                },
                1, 2, 1, 0) },
        };
    }
}
