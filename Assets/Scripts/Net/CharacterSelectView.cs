using System;
using System.Collections.Generic;
using Anathema.Abilities;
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
using Anathema.Combat;
using Anathema.Player;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Anathema.Net
{
    // Everything the character-select screen needs that is not plain OnGUI layout: the roster data, a small 3D stage
    // that shows the full model of the highlighted champion, portrait renders of every champion's head (for the tiles)
    // and procedurally drawn ability icons. The stage lives far from the origin and is torn down when the lobby closes.
    public class CharacterSelectView
    {
        public enum Role { Melee, Ranged, Support }

        public class AbilityInfo
        {
            public string key, name;
            public bool ultimate, ex, passive;
            public Texture2D icon;

            public string character;  // as CharacterStats.Identify names it
            public Type ability;      // the component whose numbers the texts give; null for a passive, whose texts are plain
            // `siege` is a second line of stats, shown only during a Siege run: what ranks and upgrade cards change there and
            // the rest doesn't mention.
            public KitText descriptionText, statsText, siegeText;

            // As they read outside a Siege run.
            string plainDescription, plainStats;
            public string description => plainDescription ??= descriptionText(KitNumbers.Own(character, ability));
            public string stats => plainStats ??= statsText(KitNumbers.Own(character, ability));

            // As they read with these numbers, the Siege line included.
            public void Write(KitNumbers n, out string description, out string stats)
            {
                description = descriptionText(n);
                stats = statsText(n);
                string more = siegeText != null ? siegeText(n) : "";
                if (more.Length > 0) stats += "\n" + more;
            }
        }

        public class CharacterInfo
        {
            public string name, epithet, blurb, prefabPath;
            public Role role;
            public Color accent;
            public AbilityInfo[] abilities;
            // Alternate loadouts and follow-up casts use these tooltips on the HUD.
            public AbilityInfo[] talentAbilities;
            public AbilityInfo passive;   // null when the champion has no passive
            public string footnote;

            public IEnumerable<AbilityInfo> AllAbilities
            {
                get
                {
                    foreach (AbilityInfo a in abilities) yield return a;
                    if (talentAbilities != null) foreach (AbilityInfo a in talentAbilities) yield return a;
                }
            }
        }

        // Every number in an ability's texts is asked for by the field it is (KitNumbers), so that it is what the stats JSON says
        // here and, in a Siege run, what the hero's ranks, cards and equipment have made of it. Passives are plain text.
        public static readonly CharacterInfo[] Roster = Named(new[]
        {
            new CharacterInfo
            {
                name = "Vesper", epithet = "The Twilight Sentinel", prefabPath = "Net/Player_Vesper",
                role = Role.Ranged, accent = new Color(.32f, 1f, .89f),
                blurb = "Vesper channels ghostlight through a silver bracer and the sword Vigil. Catch a strike, slip through the veil and answer with a sweeping cut.",
                footnote = "Hold Shift in game to use EX abilities",
                talentAbilities = new[]
                {
                    A("LMB", "Bell Strike", "Sweep the greathammer across a broad arc in front of you.",
                        "Damage 16  |  Range 3  |  Wind-up 0.42s  |  Cooldown 1.05s"),
                    A("Q", "Toll of Dusk", "Slam the greathammer into the ground ahead of you to stun enemies around the impact.",
                        "Damage 14  |  Radius 2.7  |  Stun 0.6s  |  Cooldown 6s"),
                    A("LMB", "Starfall Orb", "Fire a ball of ghostlight from the battlestaff. It bursts on contact or at maximum range. The closer an enemy is to the centre, the harder it hits.",
                        "Up to 26 damage  |  Radius 2.3  |  Range 15  |  Cooldown 1.5s"),
                    A("Q", "Falling Star", "Gather a larger orb at the head of the battlestaff. Its blast sends enemies fleeing.",
                        "Up to 65 damage  |  Radius 4.6  |  Panic 2.5s  |  Cooldown 7s"),
                    A("RMB", "Ember Torrent", "Sweep a stream of flame across the ground in front of you. Enemies caught in the cone keep burning after the flames pass.",
                        "Damage 20 over 2s  |  Range 7  |  Burn 6/s for 4s")
                },
                abilities = new[]
                {
                    A<VigilBolt>("LMB", "Vigil Bolt", "Hold to fire bolts of ghostlight along your aim. Each hit builds energy.",
                        n => $"Damage {n.Basic("damage")}  |  Cooldown {n.Cooldown()}s  |  Range {n["range"]}  |  +{n["energyPerHit"]} energy per hit"),
                    A<DuskLance>("RMB", "Dusk Lance", "You focus for a moment while a crackling line tracks your cursor, then a lance of ghostlight fires along it, piercing every enemy in its path until it hits a wall. C during the focus cancels it and refunds the cooldown.",
                        n => $"Damage {n.Damage("damage")}  |  Cooldown {n.Cooldown()}s  |  Range {n["range"]}  |  {n["chargeDuration"]}s focus  |  +{n["energyPerHit"]} energy per hit",
                        siege: n => KitNumbers.Join(n.IfChanged("beamRadius", x => $"Beam radius {x}"))),
                    A<VigilArc>("Q", "Vigil Arc", "Hold to sweep your sword across a wide frontal arc. The damage lands when the wind-up ends; C during the wind-up cancels it.",
                        n => $"Damage {n.Damage("damage")}  |  Cooldown {n.Cooldown()}s  |  Range {n["range"]}  |  {n["arcDegrees"]} degree arc  |  +{n["energyPerHit"]} energy per hit",
                        siege: n => KitNumbers.Join($"Empowered by a counter: Damage {n.Damage("damage") * n["empoweredDamageMultiplier"]}, range {n["range"] + n["empoweredRangeBonus"]}")),
                    A<Veilstep>("E", "Veilstep", "Vanish and reappear at the cursor (stopping short of walls) in a crack of ghostlight that damages every enemy around where you land.",
                        n => $"Damage {n.Damage("damage")}  |  Range {n["range"]}  |  Radius {n["burstRadius"]}  |  Cooldown {n.Cooldown()}s  |  +{n["energyPerHit"]} energy per hit"),
                    A<MirrorGuard>("Space", "Mirror Guard", "Raise a shield of ghostlight. A hit it catches is negated and answered with a sword riposte. Afterwards, left-clicking teleports you to the aimed point and empowers your next Vigil Arc.",
                        n => $"Riposte {n.Damage("riposteDamage")}  |  Cooldown {n.Cooldown()}s  |  Guard {n["duration"]}s  |  Teleport range {n["teleportRange"]}  |  Window {n["teleportWindow"]}s",
                        siege: n => KitNumbers.Join(n.IfChanged("empowerDuration", x => $"Empowered sweep ready for {x}s"))),
                    A<TwilightSeal>("R", "Twilight Seal", n => $"Inscribe a warding sigil at the cursor. A ground telegraph fills for {n["delay"]}s, then it detonates, damaging and rooting every enemy inside. C cancels and refunds.",
                        n => $"Damage {n.Damage("damage")}  |  Cooldown {n.Cooldown()}s  |  Range {n["range"]}  |  Radius {n["radius"]}  |  Root {n["rootDuration"]}s"),
                    A<Nightfall>("F", "Nightfall", "Costs a full energy bar. Channel for a moment while a telegraph fills, then release an expanding ring of ghostlight that damages, knocks back and silences everything it sweeps over. C during the channel cancels and refunds.",
                        n => $"Damage {n.Damage("damage")}  |  Radius {n["radius"]}  |  Knockback {n["knockbackDistance"]}  |  Silence {n["silenceDuration"]}s  |  Costs {n["energyCost"]} energy", ultimate: true),
                    EX<TwilightSeal>("Shift+R", "Mirror Dome", "Instead of a detonating sigil, a mirror dome rises at once at the cursor. Enemy projectiles are reflected and enemies inside are slowed.",
                        n => $"Radius {n["domeRadius"]}  |  Lasts {n["domeDuration"]}s  |  {n["domeSlow"].Percent} slow  |  Costs {n["exEnergyCost"]} energy")
                }
            },
            new CharacterInfo
            {
                name = "Haldren", epithet = "The Ember Wolf", prefabPath = "Net/Player_Haldren",
                role = Role.Melee, accent = new Color(1f, .41f, .19f),
                blurb = "Haldren runs down fleeing foes. Every hit with his twin axes quickens the next, and a well-timed counter lets him charge again.",
                footnote = "Hold Shift in game to use EX abilities",
                passive = P("Hunting Fury", "Consecutive hits build Hunting Fury stacks, each speeding up your attacks. All stacks fall away at once if no hit lands within the window; at full Hunting Fury the window is longer. Replaced by the weapon's own passive when you take the Claymore or Greataxe.",
                    "+6% attack speed per stack  |  Max 5 stacks  |  2.2s window (+0.8s at full Hunting Fury)"),
                talentAbilities = new[]
                {
                    A("LMB", "Timber Sweep", "Swing the greataxe in a wide arc. Enemies you hit bleed.",
                        "Damage 22  |  Bleed 3/s for 3s  |  Range 3.5  |  Cooldown 1.3s"),
                    A("RMB", "Ridge Cleaver", "Sweep the greataxe across your front and flanks. Push enemies away and leave them bleeding.",
                        "Damage 20  |  Bleed 5/s for 4s  |  Range 4.2  |  Cooldown 7s"),
                    A("LMB", "Fell Strike", "Bring the claymore down in a narrow arc. The blade pierces armour and hits shields harder.",
                        "Damage 38  |  Range 2.8  |  Wind-up 0.55s  |  Cooldown 1.8s"),
                    A("RMB", "Winter's End", "Raise the claymore for an overhead blow. Wounded enemies take extra damage.",
                        "Base damage 26  |  Range 3.2  |  Wind-up 0.55s  |  Cooldown 6.5s")
                },
                abilities = new[]
                {
                    A<TwinFangs>("LMB", "Twin Fangs", n => $"Hold to hack with the twin axes, left and right in turn. C during the wind-up cancels a chop. After a counter, the next chop hits {n["empoweredDamageMultiplier"].Say(2f, "twice as hard", "{0} times as hard")} and reaches further.",
                        n => $"Damage {n.Basic("damage")}  |  Cooldown {n.Cooldown()}s  |  Range {n["range"]}  |  {n["arcDegrees"]} degree arc  |  +{n["energyPerHit"]} energy per hit"),
                    A<HuntingAxe>("RMB", "Hunting Axe", "Hurl a spinning axe along your aim. The first enemy it hits takes damage and starts bleeding. Walls stop it. C before the throw leaves your hand cancels it.",
                        n => $"Damage {n.Damage("damage")}  |  Bleed {n.Damage("bleedDamagePerSecond")}/s for {n["bleedDuration"]}s  |  Cooldown {n.Cooldown()}s  |  Range {n["range"]}  |  +{n["energyPerHit"]} energy per hit",
                        siege: n => KitNumbers.Join(n.IfChanged("projectileRadius", x => $"Axe radius {x}"))),
                    A<WolfRush>("Q", "Wolf Rush", "Charge forward along your aim with both axes dragged back, then whip them through a wide frontal arc as the dash ends. C during the dash cancels the sweep.",
                        n => $"Damage {n.Damage("damage")}  |  Cooldown {n.Cooldown()}s  |  Dash {n["dashDistance"]}  |  {n["arcDegrees"]} degree arc  |  +{n["energyPerHit"]} energy per hit"),
                    A<TendonCut>("E", "Tendon Cut", "A low, crippling chop in front of you. Anything hit takes damage, is slowed and bleeds a trail as it goes. C during the wind-up cancels it.",
                        n => $"Damage {n.Damage("damage")}  |  Cooldown {n.Cooldown()}s  |  Range {n["range"]}  |  {n["slowFraction"].Percent} slow for {n["maimDuration"]}s  |  +{n["energyPerHit"]} energy per hit"),
                    A<SavageReversal>("Space", "Savage Reversal", "Counter: the hit is negated and answered with a savage axe burst that damages the attacker and heals you. It also resets Wolf Rush and empowers your next chop.",
                        n => $"Damage {n.Damage("retaliationDamage")}  |  Heal {n["healFraction"].Percent} of max health  |  Cooldown {n.Cooldown()}s  |  Guard {n["duration"]}s  |  Burst radius {n["burstRadius"]}"),
                    A<SilencingHowl>("R", "Silencing Howl", "Unleash a howl that breaks spells. After a short wind-up a cone of fury rolls out in front of you: every enemy in it takes a little damage, has whatever they are casting cut off, and is silenced. Shut off their escape, then run them down. C during the wind-up cancels it.",
                        n => $"Damage {n.Damage("damage")}  |  Silence {n["silenceDuration"]}s  |  Cooldown {n.Cooldown()}s  |  Range {n["range"]}  |  {n["arcDegrees"]} degree cone  |  +{n["energyPerHit"]} energy per hit"),
                    A<CinderCharge>("F", "Cinder Charge", "Costs a full energy bar. You roar and brace, rooted, while a lane telegraph builds, then charge a long way forward tearing a burning fissure behind you. Everything you pass through is damaged, stunned and bleeding. C during the wind-up cancels and refunds.",
                        n => $"Damage {n.Damage("damage")}  |  Stun {n["stunDuration"]}s  |  Charge {n["chargeDistance"]}  |  Bleed {n.Damage("bleedDamagePerSecond")}/s for {n["bleedDuration"]}s  |  Costs {n["energyCost"]} energy", ultimate: true,
                        siege: n => KitNumbers.Join(n.IfChanged("hitRadius", x => $"Path radius {x}"))),
                    EX<BladeTempest>("Shift+Q", "Blade Tempest", n => $"Spin on the spot with both axes out, shredding everything around you. Damage ticks {n["ticks"].Word} times during the spin. C ends it early.",
                        n => $"Damage {n.Damage("damagePerTick")} x {n["ticks"]} ticks  |  Range {n["range"]}  |  Cooldown {n.Cooldown()}s  |  Costs {n["exEnergyCost"]} energy"),
                    EX<TendonCut>("Shift+E", "Wolfheart", n => $"Instead of the chop, you become Enraged: immune to crowd control, with {n.Const(Enraged.AttackSpeedBonus).Percent} faster attacks and {n.Const(Enraged.MoveSpeedBonus).Percent} faster movement.",
                        n => $"Lasts {n["nailsDuration"]}s  |  +{n.Const(Enraged.AttackSpeedBonus).Percent} attack speed  |  +{n.Const(Enraged.MoveSpeedBonus).Percent} move speed  |  Costs {n["exEnergyCost"]} energy")
                }
            },
            new CharacterInfo
            {
                name = "Morcant", epithet = "The Hollow Abbot", prefabPath = "Net/Player_Morcant",
                role = Role.Support, accent = new Color(.71f, .91f, .22f),
                blurb = "Morcant carries his congregation beneath his robes. His flies feed on enemies and tend the wounded. In danger, he takes wing among them.",
                footnote = "Hold Shift in game to use EX abilities",
                abilities = new[]
                {
                    A<VenomPsalm>("LMB", "Venom Psalm", n => $"Hold to hurl venom along your aim. Each hit adds a stack of Festering that deals damage over time. Keep landing hits to build the rot before the stacks expire after {n["cooldown"] * VenomPsalm.StackIntervals + VenomPsalm.RotBonusSeconds}s.",
                        n => $"Damage {n.Basic("damage")} + {n.Damage("rotDamagePerSecond")}/s per stack  |  Cooldown {n.Cooldown()}s  |  Range {n["range"]}  |  +{n["energyPerHit"]} energy per hit"),
                    A<SummonKnellfly>("RMB", "Summon Knellfly", "Send a Knellfly along your aim. It clings to the first character it reaches, healing an ally or feeding on an enemy. Its first bite adds one stack of Festering. Walls stop it.",
                        n => $"Enemy {n.Damage("enemyDamagePerSecond")}/s  |  Ally heal {n.Heal("allyHealPerSecond")}/s  |  Lasts {n["attachDuration"]}s  |  Cooldown {n.Cooldown()}s  |  Range {n["range"]}",
                        siege: n => KitNumbers.Join(n.IfChanged("projectileRadius", x => $"Fly radius {x}"))),
                    A<RotVial>("Q", "Rot Vial", n => $"Throw a vial to the cursor. It shatters on landing, damaging nearby enemies and adding {n["stacks"].Word} stacks of Festering. The splash refreshes all their stacks and keeps them active longer.",
                        n => $"Damage {n.Damage("damage")}  |  +{n["stacks"]} Festering stacks  |  Stacks last {n["holdSeconds"]}s longer  |  Radius {n["splashRadius"]}  |  Range {n["range"]}  |  Cooldown {n.Cooldown()}s"),
                    A<MercifulIncense>("E", "Merciful Incense", n => $"Swing the censer to fill the ground around the cursor with amber incense. The cloud heals you and nearby allies while poisoning enemies at {n["healCloudDamageMultiplier"].Say(0.5f, "half", "{0} times the")} strength. Press C during the wind-up to cancel.",
                        n => $"Heal {n.Heal("healPerSecond")}/s  |  Enemy damage {n.Damage("damagePerSecond") * n["healCloudDamageMultiplier"]}/s  |  Cooldown {n.Cooldown()}s  |  Range {n["range"]}  |  Radius {n["radius"]}  |  Lasts {n["lifetime"]}s"),
                    A<HollowFlight>("Space", "Hollow Flight", "Take the form of a Knellfly and fly straight toward the cursor. You are invulnerable in flight and can cross walls. Press C to land early.",
                        n => $"Cooldown {n.Cooldown()}s  |  Range {n["range"]}  |  Invulnerable while flying"),
                    A<DreadToll>("R", "Dread Toll", "Launch a swollen Knellfly. On contact or at maximum range, it bursts and sends nearby enemies fleeing in panic. A solid hit breaks panic. Festering continues to tick. Press C during the wind-up to cancel.",
                        n => $"Damage {n.Damage("burstDamage")}  |  Panic {n["burstPanic"]}s  |  Radius {n["burstRadius"]}  |  Range {n["range"]}  |  Cooldown {n.Cooldown()}s"),
                    A<AmberReliquary>("F", "Amber Reliquary", "Spend a full energy bar to shield the ally nearest the cursor, or yourself if none is close. When the amber shell breaks or expires, nearby enemies gain heavy Festering.",
                        n => $"Shield {n.Shield("wardStrength")}  |  Lasts {n["wardDuration"]}s  |  Range {n["range"]}  |  Costs {n["energyCost"]} energy", ultimate: true),
                    EX<SummonKnellfly>("Shift+RMB", "Twin Tithes", "Your Knellfly splits as it attaches. The second fly jumps to the nearest other character within range. Each fly heals an ally or feeds on an enemy.",
                        n => $"Split range {n["splitRange"]}  |  Same feed and tend as the fly  |  Costs {n["exEnergyCost"]} energy",
                        siege: n => KitNumbers.Join($"Enemy {n.Damage("enemyDamagePerSecond")}/s", $"Ally heal {n.Heal("allyHealPerSecond")}/s", $"Lasts {n["attachDuration"]}s", $"Cooldown {n.Cooldown()}s")),
                    EX<MercifulIncense>("Shift+E", "Bitter Incense", "Flood the area around the cursor with bitter incense that repeatedly poisons enemies at full strength. This cloud offers no healing.",
                        n => $"Damage {n.Damage("damagePerSecond")}/s  |  Cooldown {n.Cooldown()}s  |  Radius {n["radius"]}  |  Lasts {n["lifetime"]}s  |  Costs {n["exEnergyCost"]} energy")
                }
            },
            new CharacterInfo
            {
                name = "Vael", epithet = "The Stormbound", prefabPath = "Net/Player_Vael",
                role = Role.Ranged, accent = new Color(.43f, .82f, 1f),
                blurb = "Vael stores lightning in a crystal staff. Mark enemies in a chain, then call down a strike on each one. A blink leaves blue fire in your wake.",
                footnote = "Hold Shift in game to use EX abilities",
                passive = P("Stormmarked", "Forked Sky, Stormbreak and Cyclone Eye mark their victims. Spark Lance, Gale Sweep, Forked Sky and Stormbreak deal 40% more damage to marked enemies. Thunderclap consumes their marks.",
                    "Stormmarked for 6s  |  +40% damage against Stormmarked enemies"),
                talentAbilities = new[]
                {
                    A("LMB", "Gale Sweep", "Strike with your stormstaff. Chain three sweeps to knock enemies back with the final blow.",
                        "Damage 16  |  Range 3.4  |  Every 0.7s  |  Finisher +30% damage"),
                    A("RMB", "Stormbreak", "Slam the staff into the ground. Knock back nearby enemies and mark them with lightning.",
                        "Damage 18  |  Radius 4  |  Wind-up 0.5s  |  Cooldown 6s"),
                    EX("Shift+RMB", "Siphon Current", "Tether the nearest enemy to your staff. Interrupt and silence them while draining health and energy.",
                        "Lasts 2s  |  Range 11  |  Damage and healing 13/s  |  Costs 40 energy")
                },
                abilities = new[]
                {
                    A<SparkLance>("LMB", "Spark Lance", n => $"Hold to launch bolts of lightning along your aim. Each hit builds energy and deals {n["chargedBonus"].Percent} more damage to a Stormmarked target.",
                        n => $"Damage {n.Basic("damage")} ({n.Basic("damage") * (1f + n["chargedBonus"])} vs Stormmarked)  |  Cooldown {n.Cooldown()}s  |  Range {n["range"]}  |  +{n["energyPerHit"]} energy per hit"),
                    A<ForkedSky>("RMB", "Forked Sky", n => $"Aim along the growing arc. After 0.8s, lightning strikes the first enemy in its path and jumps to nearby enemies, losing power each time. Every hit applies Stormmarked. Previously marked enemies take {n["chargedBonus"].Percent} more damage.",
                        n => $"Damage {n.Damage("damage")} ({n.Damage("damage") * (1f + n["chargedBonus"])} vs Stormmarked, x{n["falloff"]} per jump)  |  Cooldown {n.Cooldown()}s  |  Range {n["range"]}  |  {n["maxJumps"]} jumps  |  +{n["energyPerHit"]} energy per hit",
                        siege: n => KitNumbers.Join($"Jump range {n["jumpRange"]}")),
                    A<Thunderclap>("Q", "Thunderclap", "Link your palm to every visible Stormmarked enemy in range. When the arcs snap, they strike and consume the marks. Escape range or lose the mark to avoid the hit. Press C to cancel. If no targets remain, the cooldown is refunded.",
                        n => $"Damage {n.Damage("damage")} per Stormmarked enemy  |  Wind-up {n["windup"]}s  |  Range {n["range"]}  |  Cooldown {n.Cooldown()}s  |  +{n["energyPerHit"]} energy per hit"),
                    A<GaleWard>("E", "Gale Ward", "Surround yourself with a shell of wind that absorbs direct hits, area damage and damage over time. Recasting replaces the shell. Press C to drop it.",
                        n => $"Absorbs {n.Shield("strength")}  |  Lasts {n["duration"]}s  |  Cooldown {n.Cooldown()}s"),
                    A<Flashstep>("Space", "Flashstep", "Blink toward the cursor, crossing walls but never landing inside one. Blue fire burns enemies at your destination. This is your escape and you have no counter.",
                        n => $"Cooldown {n.Cooldown()}s  |  Range {n["range"]}  |  Fire {n.Damage("fireDamagePerSecond")}/s  |  Radius {n["fireRadius"]}  |  Lasts {n["fireDuration"]}s"),
                    A<FulminatingBind>("R", "Fulminating Bind", "Wind up for 0.4s, then send a dense ball of lightning along your aim. It damages and stuns the first enemy struck. Press C during the wind-up to cancel.",
                        n => $"Damage {n.Damage("damage")}  |  Stun {n["stunDuration"]}s  |  Cooldown {n.Cooldown()}s  |  Range {n["range"]}  |  +{n["energyPerHit"]} energy per hit"),
                    A<TempestRay>("F", "Tempest Ray", "Spend a full energy bar to gather power for 0.4s. Press C during the gather for a refund. Then stand planted and sweep a piercing beam of lightning with the cursor. Turning is limited. Stuns, panic, silence and knockback interrupt the beam.",
                        n => $"Damage {n.Damage("damagePerTick")} per {n["tickInterval"]}s  |  Channel {n["channelDuration"]}s  |  Range {n["range"]}  |  Costs {n["energyCost"]} energy", ultimate: true,
                        siege: n => KitNumbers.Join($"Beam radius {n["beamRadius"]}")),
                    EX<FulminatingBind>("Shift+R", "Cyclone Eye", "Open a vortex at the cursor. It drags enemies inward, then collapses, damaging and marking anyone left inside.",
                        n => $"Detonation {n.Damage("wellDetonationDamage")}  |  Range {n["wellRange"]}  |  Radius {n["wellRadius"]}  |  Lasts {n["wellDuration"]}s  |  Costs {n["exEnergyCost"]} energy",
                        siege: n => KitNumbers.Join($"Cooldown {n.Cooldown()}s")),
                    EX<GaleWard>("Shift+E", "Howling Gale", "Release a burst of wind that sends nearby enemies fleeing in panic. They cannot attack or cast while fleeing. Deals no damage. Unavailable with the Stormstaff.",
                        n => $"Panic {n["screamPanicSeconds"]}s  |  Radius {n["screamRadius"]}  |  Costs {n["exEnergyCost"]} energy",
                        siege: n => KitNumbers.Join($"Cooldown {n.Cooldown()}s"))
                }
            },
            new CharacterInfo
            {
                name = "Rook", epithet = "The Witch Hunter", prefabPath = "Net/Player_Rook",
                role = Role.Ranged, accent = new Color(1f, .52f, .18f),
                blurb = "Rook hunts by ghostlight. Pin a foe with a charged rifle shot, scatter iron thorns across the escape route and leave a hidden trap for pursuers.",
                footnote = "Hold Shift in game to use EX abilities",
                talentAbilities = new[]
                {
                    EX("Shift+LMB", "Forked Flame", "Fire a charged round that jumps from its first victim to another nearby enemy.",
                        "Second hit deals 75% damage  |  Costs 20 energy"),
                    EX("Shift+E", "Thorn Trail", "Leap away and leave a patch of iron thorns where you stood. Enemies moving through it take damage and slow down.",
                        "Radius 3  |  Damage 12/s for 4s  |  Slow 40%  |  Costs 30 energy")
                },
                abilities = new[]
                {
                    A<GhostfireBurst>("LMB", "Ghostfire Burst", "Hold to fire bursts of ghostfire from your long rifle. You can steer between rounds. Each hit builds energy.",
                        n => $"Damage {n.Basic("damage") * n["burstCount"]} ({n["burstCount"]} rounds of {n.Basic("damage")})  |  Cooldown {n.Cooldown()}s  |  Range {n["range"]}  |  +{n["energyPerHit"]} energy per round"),
                    A<Hexpiercer>("RMB", "Hexpiercer", "Hold to steady your rifle, then release to fire a piercing shot. A longer charge deals more damage and roots every foe in its path for longer. You stand still while aiming. Stun, silence, panic or knockback breaks the charge. Press C to cancel.",
                        n => $"Damage {n.Damage("minDamage")}-{n.Damage("maxDamage")}  |  Root {n["minRoot"]}-{n["maxRoot"]}s  |  Charge {n["chargeTime"]}s  |  Cooldown {n.Cooldown()}s  |  Range {n["range"]}  |  +{n["energyPerHit"]} energy per hit",
                        siege: n => KitNumbers.Join(n.IfChanged("shotRadius", x => $"Shot radius {x}"))),
                    A<Thornstorm>("Q", "Thornstorm", "Fire a canister at the cursor. It scatters whirling iron thorns that damage and slow enemies inside the field. Press C during the wind-up to cancel.",
                        n => $"Damage {n.Damage("fieldDamagePerSecond")}/s  |  {n["fieldSlow"].Percent} slow  |  Cooldown {n.Cooldown()}s  |  Range {n["fieldRange"]}  |  Radius {n["fieldRadius"]}  |  Lasts {n["fieldDuration"]}s"),
                    A<RavenVault>("E", "Raven Vault", "Leap away from the cursor, clearing low obstacles and stopping short of walls. You are invulnerable in the air.",
                        n => $"Cooldown {n.Cooldown()}s  |  Distance {n["distance"]}  |  Invulnerable while airborne"),
                    A<HuntersReprisal>("Space", "Hunter's Reprisal", n => $"Guard against the next hit. A successful guard negates the hit, fires a {n["chargeFraction"].Percent.Say(0.5f, "half-charged", "{0} charged")} Hexpiercer back at the attacker and resets Raven Vault.",
                        n => $"Riposte shot at {n["chargeFraction"].Percent} charge  |  Cooldown {n.Cooldown()}s  |  Guard {n["duration"]}s",
                        siege: n => KitNumbers.Join($"Return shot: Damage {ShotDamage(n, n["chargeFraction"])}, root {ShotRoot(n, n["chargeFraction"])}s")),
                    A<BriarTrap>("R", "Briar Trap", n => $"Set a trap at the cursor. Only your team can see it until it snaps shut. Once armed, the first foe to step on it triggers a burst of ghostlight that damages and stuns nearby enemies. A {(n["maxSnares"] + 1f).Ordinal} trap replaces the oldest. Placing traps too close together replaces the previous one.",
                        n => $"Damage {n.Damage("damage")}  |  Stun {n["stunDuration"]}s  |  Blast radius {n["blastRadius"]}  |  Arms in {n["armTime"]}s  |  Lasts {n["lifetime"]}s  |  Max {n["maxSnares"]}, at least {n["minSpacing"]} apart  |  Range {n["range"]}  |  Cooldown {n.Cooldown()}s"),
                    A<FourKnells>("F", "Four Knells", n => $"Spend a full energy bar to brace your rifle and fire {n["shotCount"].Word} piercing shots. Aim each shot with the cursor. A red line warns foes before each blast. Hits slow enemies. Stun, panic, silence or knockback interrupts the volley. Press C during the wind-up to cancel and refund.",
                        n => $"Damage {n.Damage("damage")} x {n["shotCount"]} shots  |  Range {n["range"]}  |  {n["slow"].Percent} slow for {n["slowDuration"]}s  |  Costs {n["energyCost"]} energy", ultimate: true),
                    EX<Thornstorm>("Shift+Q", "Iron Hail", "Fire a cone of iron pellets that damages, knocks back and slows enemies at close range.",
                        n => $"Damage {n.Damage("blastDamage")}  |  Range {n["blastRange"]}  |  Knockback {n["blastKnockback"]}  |  {n["blastSlow"].Percent} slow for {n["blastSlowDuration"]}s  |  +{n["energyPerHit"]} energy per hit  |  Costs {n["exEnergyCost"]} energy",
                        siege: n => KitNumbers.Join($"Cooldown {n.Cooldown()}s")),
                    EX<Hexpiercer>("Shift+RMB", "Quickdraw", n => $"Fire Hexpiercer instantly at {n["overchargeCharge"].Percent} charge without planting your feet.",
                        n => $"Costs {n["exEnergyCost"]} energy",
                        siege: n => KitNumbers.Join($"Damage {ShotDamage(n, n["overchargeCharge"])}", $"Root {ShotRoot(n, n["overchargeCharge"])}s", $"Cooldown {n.Cooldown()}s"))
                }
            },
            new CharacterInfo
            {
                name = "Ilyra", epithet = "Keeper of the Last Light", prefabPath = "Net/Player_Ilyra",
                role = Role.Support, accent = new Color(1f, .77f, .37f),
                blurb = "Ilyra draws her allies' wounds into the ruby at her heart. Her doves pursue foes bound by its light.",
                footnote = "Hold Shift in game to use EX abilities",
                passive = P("Woundkeeper", "Taking damage for allies through Heartstring or Last Light grants energy and builds Faith. Each stack increases your damage and reduces incoming damage, including wounds you share. After five seconds without gaining Faith, stacks fade one by one. Track them above the action bar.",
                    "1 energy per 2 damage shared  |  1 Faith per 8 damage shared, max 5  |  +6% damage and -5% damage taken per stack  |  Fades after 5s"),
                abilities = new[]
                {
                    A<Heartstring>("LMB", "Heartstring", n => $"Fire a thread of light from your ruby. It binds the first character in its path, burning enemies or transferring part of an ally's damage to you. You can maintain {n.Const(Heartstring.MaxCharges).Word} threads while moving and casting. Each breaks when it expires or its target leaves leash range. Press C to release both. A miss costs no charge.",
                        n => $"Lasts {n["duration"]}s  |  {n.Const(Heartstring.MaxCharges)} charges, {n.Recharge("rechargeTime")}s recharge each  |  Enemy {n.Basic("tickDamage")} per {n.Swing("tickInterval")}s  |  Ally: you take {n["shareFraction"].Percent} of their damage  |  Range {n["range"]}  |  Leash {n["leashRange"]}"),
                    A<Dawnwell>("RMB", "Dawnwell", n => $"Place a well of light at the cursor. After a short delay it splits its healing evenly among allies inside, including you. A lone ally receives the full amount. Each of the {n.Const(Dawnwell.MaxCharges).Word} charges recharges separately.",
                        n => $"Heal {n.Heal("totalHeal")} shared  |  Delay {n["delay"]}s  |  Radius {n["radius"]}  |  Range {n["range"]}  |  {n.Const(Dawnwell.MaxCharges)} charges, {n.Recharge("rechargeTime")}s recharge each"),
                    A<Sunflare>("Q", "Sunflare", "Thrust your hand forward to burn and push back every enemy in a short cone. Press C during the wind-up to cancel.",
                        n => $"Damage {n.Damage("damage")}  |  Knockback {n["knockbackDistance"]}  |  Range {n["range"]}  |  {n["arc"]} degree arc  |  Cooldown {n.Cooldown()}s"),
                    A<VesperFlight>("E", "Vesper Flight", "Send a circling dove straight ahead to damage and root the first enemy it hits. If Heartstring binds enemies, one available dove pursues each and cannot miss. Each circling dove represents a ready charge. Repeated dives deal damage during the root lockout.",
                        n => $"Damage {n.Damage("damage")}  |  Root {n["rootSeconds"]}s (once per {n["rootLockout"]}s per target)  |  Range {n["range"]}  |  {n.Const(IlyraDoves.Count)} charges, {n.Recharge("rechargeTime")}s recharge each  |  +{n["energyPerHit"]} energy per hit"),
                    A<ShelteringWings>("Space", "Sheltering Wings", "Counter an incoming hit. Heal yourself and nearby allies, then damage and silence the attacker.",
                        n => $"Heal {n.Heal("heal")}  |  Radius {n["healRadius"]}  |  Damage {n.Damage("smiteDamage")}  |  Silence {n["silenceSeconds"]}s  |  Cooldown {n.Cooldown()}s  |  Guard {n["duration"]}s"),
                    A<ClearSkies>("R", "Clear Skies", "Raise your hand to cleanse yourself and nearby allies of stuns, roots, silences, panic, slows, petrification, bleeds, burns, poisons, marks, healing cuts and increased damage taken. You cannot cast while stunned or silenced.",
                        n => $"Radius {n["radius"]}  |  Cooldown {n.Cooldown()}s"),
                    A<LastLight>("F", "Last Light", n => $"Stand still as your ruby gathers light. Press C to cancel during the gather. Stuns, silence, panic and knockback also interrupt it. Once bound, nearby allies pass {n["shareFraction"].Percent.Say(0.5f, "half", "{0} of")} their damage to you and you take {n["damageReduction"].Percent} less damage. Shared wounds cannot kill you. When the bonds expire or you die, stored light erupts in a ring that damages and pushes back enemies.",
                        n => $"Lasts {n["duration"]}s  |  Bind radius {n["linkRadius"]}  |  Share {n["shareFraction"].Percent}  |  -{n["damageReduction"].Percent} damage taken  |  Burst {n.Damage("burstBaseDamage")} + {n.Damage("burstPerAbsorbed").Percent} of absorbed (max {n.Damage("burstMaxDamage")}), radius {n["burstRadius"]}  |  Costs {n["energyCost"]} energy", ultimate: true),
                    EX<Heartstring>("Shift+LMB", "Ruby Verdict", "Bind an enemy with a crimson Heartstring. They receive less healing and take more damage from all sources while bound. Uses one charge. Targeting an ally instead casts a regular Heartstring without spending energy.",
                        n => $"-{n["penanceHealCut"].Percent} healing received  |  +{n["penanceExposed"].Percent} damage taken  |  Lasts as long as the beam ({n["duration"]}s)  |  Costs {n["exEnergyCost"]} energy",
                        siege: n => KitNumbers.Join($"Enemy {n.Basic("tickDamage")} per {n.Swing("tickInterval")}s")),
                    EX<VesperFlight>("Shift+E", "Gilded Flight", "Send golden doves along the same paths as Vesper Flight. They hit harder and panic enemies instead of rooting them.",
                        n => $"Damage {n.Damage("exDamage")}  |  Panic {n["exPanicSeconds"]}s  |  Uses a dove charge per dove  |  Costs {n["exEnergyCost"]} energy")
                }
            },
            new CharacterInfo
            {
                name = "Neth", epithet = "The Hollow Fang", prefabPath = "Net/Player_Neth",
                role = Role.Melee, accent = new Color(.36f, 1f, .67f),
                blurb = "Neth stalks wounded prey with a crescent blade and a fistful of ghostfire. Vanish, slip behind your mark and cut deep enough for the venom to burst.",
                footnote = "Hold Shift in game to use EX abilities",
                passive = P("Scent of Blood", "Blade hits and poison ticks against enemies below 40% health shorten Night Shroud's cooldown. Your attacks hit poisoned enemies harder. Poison deals damage over time. At six stacks it bursts, dealing all remaining damage at once.",
                    "-1s Night Shroud cooldown per hit or tick on enemies below 40%  |  Up to 3s per target  |  +10% damage to poisoned enemies  |  Poison bursts at 6 stacks"),
                abilities = new[]
                {
                    A<CrescentFang>("LMB", "Crescent Fang", "Click or hold for a forehand slash, a backhand and a wide cleave. The cleave hits harder, reaches farther and poisons every enemy it cuts. There is a longer pause after the cleave. Click just before a strike is ready to queue it. Striking from stealth briefly stuns.",
                        n => $"Damage {n.Basic("damage")} / {n.Basic("damage")} / {n.Basic("finisherDamage")} cleave  |  {n.Cooldown()}s between strikes, {n.Cooldown("finisherCooldown")}s after the cleave  |  Cleave {n["finisherArcDegrees"]} degrees, range {n["finisherRange"]}  |  +{n["finisherPoisonStacks"]} poison stack{n["finisherPoisonStacks"].S}  |  Stun {n.Const(NethKit.StealthStrikeStun)}s from stealth  |  +{n["energyPerHit"]} energy per hit",
                        siege: n => KitNumbers.Join($"Poison {n.Damage("poisonDamagePerSecond")}/s per stack for {n["poisonDuration"]}s")),
                    A<Wispflare>("RMB", "Wispflare", "Hurl green fire from your palm. The first enemy hit burns over time. Your next hit bursts the flames, dealing the remaining burn damage at once and cutting the healing they receive. Press C during the wind-up to cancel.",
                        n => $"Damage {n.Damage("boltDamage")}  |  Burn {n.Damage("burnDamagePerSecond")}/s for {n["burnDuration"]}s ({n.Damage("burnDamagePerSecond") * n["burnDuration"]} total)  |  Range {n["boltRange"]}  |  Bursts on your next hit  |  Burst: -{n.Const(WispBurn.BurstHealingCut).Percent} healing received for {n.Const(WispBurn.BurstHealingCutSeconds)}s  |  Cooldown {n.Cooldown()}s",
                        siege: n => KitNumbers.Join(n.IfChanged("boltRadius", x => $"Bolt radius {x}"))),
                    A<HollowStep>("Q", "Hollow Step", "Slip through walls to the cursor. Your next strike deals bonus damage for a short time. Hollow Step keeps you hidden in Night Shroud.",
                        n => $"Range {n["range"]}  |  +{n.Basic("bonusDamage")} damage on the next strike within {n["bonusWindow"]}s  |  Cooldown {n.Cooldown()}s"),
                    A<NightShroud>("E", "Night Shroud", "Fade from enemy sight and move faster. Allies see your ghostly outline. Abilities that seek targets ignore you, but attacks can still hit you. Attacking breaks stealth. Hollow Step keeps it intact.",
                        n => $"Lasts {n["duration"]}s  |  +{n.Const(Stealthed.MoveSpeedBonus).Percent} move speed  |  Cooldown {n.Cooldown()}s"),
                    A<Blindside>("Space", "Blindside", n => $"Block the next hit, vanish and slip behind the attacker if they are in reach. For {n["shadowStrikeWindow"].Say(2f, "two seconds", "{0} seconds")} your next strike counts as a stealth attack even if you reappear. A guard that catches nothing recovers sooner.",
                        n => $"Guard {n["guardDuration"]}s  |  Vanish {n["vanishDuration"]}s  |  Step behind within {n["stepReach"]}  |  Stealth strike within {n["shadowStrikeWindow"]}s  |  Cooldown {n.Cooldown()}s, {n.Cooldown("successCooldown")}s after a riposte"),
                    A<VenomCut>("R", "Venom Cut", n => $"Cut and stun enemies in a short arc. Strike from stealth or just after Blindside to deal extra damage and apply {n["stealthPoisonStacks"].Word} poison stacks. Press C during the wind-up to cancel.",
                        n => $"Damage {n.Damage("damage")} ({n.Damage("damage") + n.Damage("stealthBonusDamage")} from stealth)  |  Stun {n["stunDuration"]}s  |  +{n["stealthPoisonStacks"]} poison stacks from stealth  |  Range {n["range"]}  |  Cooldown {n.Cooldown()}s",
                        siege: n => KitNumbers.Join($"Poison {n.Damage("poisonDamagePerSecond")}/s per stack for {n["poisonDuration"]}s")),
                    A<CrossedFangs>("F", "Crossed Fangs", "Mark an X at the cursor and dash along both cuts. Each slash poisons enemies in its path. At the crossing, both slashes land and burst any target already carrying two poison stacks. You are invulnerable while slashing. Stun, silence, panic or knockback interrupt the wind-up. Press C during it to cancel and refund the energy.",
                        n => $"Damage {n.Damage("damage")} per slash  |  +{n["poisonStacks"]} poison stacks per slash ({n.Damage("poisonDamagePerSecond")}/s per stack)  |  Each slash {n["slashLength"]} long, {n["slashWidth"]} either side  |  Range {n["castRange"]}  |  Costs {n["energyCost"]} energy", ultimate: true),
                    EX<NightShroud>("Shift+E", "Shed Skin", "Enter Night Shroud, cleanse slows, roots, poisons, burns, marks and healing cuts, and gain a brief burst of speed.",
                        n => $"Haste +{n.Const(Hasted.DefaultBonus).Percent} for {n["exHasteSeconds"]}s  |  Costs {n["exEnergyCost"]} energy",
                        siege: n => KitNumbers.Join($"Veil lasts {n["duration"]}s", $"Cooldown {n.Cooldown()}s")),
                    EX<HollowStep>("Shift+Q", "Echo Step", n => $"Use Hollow Step and leave a mark at your starting point. Press Q again within {n["returnWindow"].Say(3f, "three seconds", "{0} seconds")} to return if the mark is still in range. Returning preserves stealth and grants no second damage bonus. Press C to dismiss the mark.",
                        n => $"Return window {n["returnWindow"]}s  |  Range {n["range"]}  |  Costs {n["exEnergyCost"]} energy",
                        siege: n => KitNumbers.Join($"+{n.Basic("bonusDamage")} damage on the next strike within {n["bonusWindow"]}s", $"Cooldown {n.Cooldown()}s"))
                }
            },
            new CharacterInfo
            {
                name = "Torvald", epithet = "The Oathwall", prefabPath = "Net/Player_Torvald",
                role = Role.Melee, accent = new Color(1f, .67f, .26f),
                blurb = "Torvald holds the line behind his ox shield. He draws strength from each blow he blocks, hooks allies out of danger and drives foes into his wall.",
                footnote = "Hold Shift in game to use EX abilities",
                passive = P("Iron Resolve", "Damage your ox shield blocks builds Iron Resolve. Every stack makes you take less damage and shortens the stuns and slows you suffer. At full Iron Resolve your next basic attack is empowered and spends every stack. Go a few seconds without blocking and the stacks fade one by one.",
                    "1 stack per 15 damage blocked, max 5  |  -4% damage taken and -8% crowd control per stack  |  Fades after 4s"),
                talentAbilities = new[]
                {
                    A("LMB", "Furnace Shot", "Lob an explosive shell at the cursor. Full Iron Resolve empowers the blast and slows enemies.",
                        "Damage 13  |  Radius 2.2  |  Range 4–11  |  Every 1.1s"),
                    A("R", "Drive the Wall", "Shove the planted wall forward. Enemies pinned between the wall and terrain are stunned.",
                        "Damage 10  |  Shove 3  |  Warning 0.25s  |  Stun 1.5s")
                },
                abilities = new[]
                {
                    A<Forgehammer>("LMB", "Forgehammer", "Swing your hammer in a wide arc. Every third consecutive hit shoves enemies back. At full Iron Resolve, Anvil Crash hits harder and stuns. Equip the Furnace Bombard to lob explosive shells at the cursor instead. A charged shell slows enemies in a wider area.",
                        n => $"Hammer: Damage {n.Basic("damage")}  |  Every {n.Cooldown()}s  |  Range {n["range"]}, {n["arcDegrees"]} degrees  |  Anvil Crash +{(n["slamDamageScale"] - 1f).Percent} and {n["slamStun"]}s stun  |  Bombard: Damage {n.Basic("grenadeDamage")} in {n["blastRadius"]} radius  |  Range {n["minRange"]}-{n["maxRange"]}  |  Every {n.Cooldown("gauntletCooldown")}s"),
                    A<HornStrike>("RMB", "Horn Strike", "Slam the shield's rim into everything just in front of you: it interrupts casts and channels, knocks back and slows. Can't be used while Oathwall stands. C during the wind-up cancels it.",
                        n => $"Damage {n.Damage("damage")}  |  Knockback {n["knockbackDistance"]}  |  {n["slow"].Percent} slow for {n["slowDuration"]}s  |  Range {n["range"]}, {n["arcDegrees"]} degrees  |  Cooldown {n.Cooldown()}s"),
                    A<Stampede>("Q", "Stampede", "After a short wind-up, barrel forward. Nothing can stop you while you charge. The first enemy you hit is carried along; drive them into a wall (your Oathwall counts) and they are stunned, otherwise they are dropped with a brief stun.",
                        n => $"Damage {n.Damage("damage")}  |  Distance {n["distance"]}  |  Wall stun {n["wallStun"]}s, otherwise {n["dropStun"]}s  |  Cooldown {n.Cooldown()}s"),
                    A<IronHook>("E", "Iron Hook", "Hurl a hooked chain along your aim. The first character it reaches is dragged to you: an enemy takes a little damage and lands in front of you, an ally is pulled out of trouble. Walls stop it.",
                        n => $"Damage {n.Damage("damage")}  |  Range {n["range"]}  |  Cooldown {n.Cooldown()}s"),
                    A<OxGuard>("Space", "Ox Guard", "Hold to raise your ox shield. Frontal attacks, projectiles and their disabling effects are blocked, even shots aimed at allies behind you. Area damage still gets through. You move and turn slowly and cannot attack. Blocked damage drains stamina. An empty shield breaks and locks you out briefly. Lower it to recover stamina.",
                        n => $"{n["arcDegrees"]} degree arc  |  {n["moveSpeedScale"].Percent} move speed  |  Stamina {n.Shield("maxStamina")} (1 per damage blocked, refills {n.Shield("regenPerSecond")}/s)  |  Guard break: {n["guardBreakLockout"]}s lockout"),
                    A<Oathwall>("R", "Oathwall", "Costs a full energy bar. Slam the ox shield into the ground: a wall that blocks movement and projectiles from both sides. Press R or right-click again (from anywhere) to shove it the way it faces: enemies in its path are pushed along, and anyone pinned against terrain is stunned. You have no shield while it stands.",
                        n => $"Wall {n["width"]} wide for {n["lifetime"]}s  |  Shove {n["shoveDistance"]}m after a {n["shoveWarning"]}s warning  |  Damage {n.Damage("shoveDamage")}  |  Pin stun {n["pinStun"]}s  |  Costs {n["energyCost"]} energy", ultimate: true),
                    EX<OxGuard>("Shift+Space", "Hearth Bread", n => $"Eat a piece of hearth bread to recover health instantly. Each use costs energy. The {n["rationCharges"].Word} charges refill independently.",
                        n => $"Heals {n["healFraction"].Percent} of max health  |  Instant  |  {n["rationCharges"]} charges, {n.Recharge("rationCooldown")}s recharge each  |  Costs {n["exEnergyCost"]} energy per use")
                }
            },
            new CharacterInfo
            {
                name = "Sahar", epithet = "Keeper of the Last Grain", prefabPath = "Net/Player_Sahar",
                role = Role.Support, accent = new Color(.89f, .55f, 1f),
                blurb = "Sahar steals seconds from enemies and returns them to allies. Time a curse to heal a friend, or draw them into the hourglass to escape a killing blow.",
                footnote = "Hold Shift in game to use EX abilities",
                passive = P("Last Grain", "Duskbolt lays the Hourglass Curse. When its last grain falls, the curse bursts and heals the ally closest to the victim, including you. Sunset Lance, Hourglass Fall and Driftwind trigger the burst early.",
                    "Curse bursts for 10 after 3.5s (refreshes, doesn't stack)  |  Each burst heals the nearest ally within 6 for 4"),
                talentAbilities = new[]
                {
                    A("E", "Falling Echo", "Cast a smaller hourglass without a wind-up. The original cooldown keeps ticking.",
                        "Damage 10  |  Radius 1.6  |  Recast window 2s"),
                    A("Q", "Stillglass (throw)", "Return the captured projectile along your aim before the spell fades.",
                        "Range 14  |  +8 energy on hit")
                },
                abilities = new[]
                {
                    A<Duskbolt>("LMB", "Duskbolt", "Hold to fling bolts of sand from your palm. Each hit applies or refreshes the Hourglass Curse.",
                        n => $"Damage {n.Basic("damage")} (+{n.Damage("markDamage")} curse)  |  Range {n["range"]}  |  {n.Swing("windup")}s cast  |  +{n["energyPerHit"]} energy per hit",
                        siege: n => KitNumbers.Join($"Cooldown {n.Cooldown()}s", n.IfChanged("projectileRadius", x => $"Bolt radius {x}"))),
                    A<Dawnfall>("RMB", "Dawnfall", "Raise your staff to scatter healing sand at the cursor. Everyone on your team in the circle recovers health, including you. With Rejuvenate, the sand heals them again after a delay.",
                        n => $"Heal {n.Heal("heal")}  |  Radius {n["radius"]}  |  Range {n["range"]}  |  {n.Const(Dawnfall.MaxCharges)} charges, {n.Recharge("rechargeTime")}s recharge each  |  Rejuvenate: +{n.Heal("mendHeal")} after {n["mendSeconds"]}s"),
                    A<Driftwind>("Space", "Driftwind", "Dissolve into sand and fly through walls and fighters toward the cursor. You are untouchable in transit. Passing through allies heals them and triggers pending Rejuvenate heals. Passing through enemies bursts your curses on them.",
                        n => $"Range {n["range"]}  |  {n["minTravelTime"]}-{n["maxTravelTime"]}s travel  |  Ally heal {n.Heal("allyHeal")}  |  Cooldown {n.Cooldown()}s"),
                    A<Stillglass>("Q", "Stillglass", "Raise a curved shield that stops frontal attacks and knocks melee attackers back. The shield catches the first projectile it blocks. Press Q again to throw it along your aim.",
                        n => $"Lasts {n["shieldDuration"]}s  |  {n["arcDegrees"]} degree arc  |  Throw within {n["recastWindow"]}s  |  Cooldown {n.Cooldown()}s"),
                    A<HourglassFall>("E", "Hourglass Fall", n => $"Lob an hourglass over obstacles to the cursor. It shatters on landing, damages enemies in the circle and bursts your curses on them. The sand stops enemies in their tracks, then releases them gradually over {n["snareSeconds"].Say(1f, "one second", "{0} seconds")}.",
                        n => $"Damage {n.Damage("damage")}  |  Radius {n["radius"]}  |  Range {n["minRange"]}-{n["maxRange"]}  |  {n["flightTime"]}s flight  |  Cooldown {n.Cooldown()}s"),
                    A<CrystalSweep>("R", "Crystal Sweep", n => $"Sweep your staff to push enemies away. {n["petrifyDelay"].Say(1f, "A second", "{0} seconds")} later, a glass shell traps them. They cannot move or act until damage breaks the shell or the spell ends.",
                        n => $"Damage {n.Damage("damage")}  |  Knockback {n["knockback"]}  |  Encased after {n["petrifyDelay"]}s for {n["petrifySeconds"]}s  |  Shell {n["petrifyShield"]}  |  Range {n["range"]}, {n["arcDegrees"]} degrees  |  Cooldown {n.Cooldown()}s"),
                    A<StolenHour>("F", "Stolen Hour", "Spend a full energy bar to pull the teammate nearest the cursor, or yourself, out of time. They disappear, become untouchable and recover part of their cooldowns. They return where they aim, stunning nearby enemies.",
                        n => $"Gone for {n["slipSeconds"]}s  |  -{n["cooldownCut"].Percent} cooldowns  |  Cast range {n["castRange"]}  |  Return within {n["returnRange"]}, over walls  |  Stun {n["arrivalStun"]}s in {n["arrivalRadius"]} radius  |  Costs {n["energyCost"]} energy", ultimate: true),
                    EX<Duskbolt>("Shift+LMB", "Sunset Lance", "Fire a faster, stronger bolt that travels farther, knocks enemies back and instantly bursts your curse on the target.",
                        n => $"Damage {n.Basic("exDamage")}  |  Range {n["exRange"]}  |  Knockback {n["exKnockback"]}  |  Cooldown {n.Swing("exCooldown")}s  |  Costs {n["exEnergyCost"]} energy",
                        siege: n => KitNumbers.Join($"Curse {n.Damage("markDamage")}")),
                    EX<Stillglass>("Shift+Q", "Backflow", "Fold time around the cursor. Enemies inside move more slowly and incoming enemy projectiles turn back.",
                        n => $"Radius {n["riftRadius"]}  |  Lasts {n["riftDuration"]}s  |  {n["riftSlow"].Percent} slow  |  Range {n["riftRange"]}  |  Costs {n["exEnergyCost"]} energy",
                        siege: n => KitNumbers.Join($"Cooldown {n.Cooldown()}s"))
                }
            },
            new CharacterInfo
            {
                name = "Caelith", epithet = "The Crimson Vow", prefabPath = "Net/Player_Caelith",
                role = Role.Support, accent = new Color(1f, .33f, .41f),
                blurb = "Caelith pays for every rescue with his own blood. His heartstone stores the debt until one sweeping strike gives it back to him and the allies at his side.",
                footnote = "Hold Shift in game to use EX abilities",
                passive = P("Heartstone", "Heal allies or spend health to charge the ruby over your heart. Healing charges it faster near enemies. Close enemy hits and damage dealt during Last Ember also charge it. A successful parry fills it instantly. At full charge your blade glows and your next attack becomes Harvest Arc. Spin to cut and slow nearby enemies, steal life, recover half the health spent since your last Arc and heal nearby teammates. A miss returns most of the charge. Strike just after Cinderfall for a faster Arc. Your charge drains after five seconds without healing.",
                    "1 Heartstone per point healed (x1.5 with an enemy within 3), 1 per point of health paid, a parry fills it completely, 0.5 per point of health lost to enemies within 4  |  Full at 100  |  Arc: 28 damage all around, radius 3.3, 30% slow, heals you 80% of each hit (22 per enemy) plus half the health you paid since your last Arc, allies within 6 healed 40% of each hit  |  Wind-up 0.1s within 1s of a Cinderfall landing  |  A missed Arc refunds 60% of the stone  |  Drains 4/s after 5s"),
                talentAbilities = new[]
                {
                    A("LMB", "Tribute", "Chop in a wide arc with the axe. A full Heartstone turns the strike into Executioner's Cleave, a heavy blow in a straight line.",
                        "Damage 20  |  Range 2.8  |  Every 1s  |  Cleave damage 40"),
                    A("RMB", "Ruby Spring", "Spend health to create a pool that heals allies standing in it.",
                        "Health cost 12  |  Heal 7/s for 3s  |  Radius 2.5  |  Range 8  |  Cooldown 7s"),
                    A("LMB", "Penance", "Thrust your spear in a narrow arc. A full Heartstone unleashes Twin Crescent, two spinning attacks in quick succession.",
                        "Damage 13  |  Range 3.4  |  Each spin deals 70% of Harvest Arc damage")
                },
                abilities = new[]
                {
                    A<Tithe>("LMB", "Tithe", "Click or hold to alternate sweeping cuts with Tithe. Only a fully charged Harvest Arc restores health.",
                        n => $"Damage {n.Basic("damage")}  |  Every {n.Cooldown()}s  |  Range {n["range"]}, {n["arcDegrees"]} degrees",
                        siege: n => KitNumbers.Join($"Harvest Arc: Damage {n.Basic("arcDamage")}, radius {n["arcRange"]}, heals you {n.Heal("arcDamage") * n["arcLifesteal"]} per enemy hit and allies within {n["arcHealRadius"]} for {n.Heal("arcDamage") * n["arcHealShare"]}")),
                    A<Lifethread>("RMB", "Lifethread", "Gather a drop of blood in your palm and release it along the marked line. Press C during the wind-up to cancel. The bolt curves toward nearby targets. It heals the first ally it reaches. An enemy can intercept it and bleed instead. Either hit shields you. You pay health on release, even if you miss. Locked during Last Ember.",
                        n => $"Wind-up {n["windup"]}s  |  Costs {n["cost"]} health (paid on throw)  |  Heals {n.Heal("heal")}  |  Blocking enemy bleeds {n.Damage("bleedPerSecond")}/s for {n["bleedSeconds"]}s  |  Landed bolt shields you for {n.Shield("selfShield")} for {n["selfShieldSeconds"]}s (doesn't stack)  |  Curves in on anyone within {n["homingRadius"]} of its path  |  Range {n["range"]}  |  Cooldown {n.Cooldown()}s"),
                    A<Cinderfall>("Q", "Cinderfall", "Plant your feet as embers gather under your wings. Press C to cancel before takeoff. Leap over cover toward the cursor, invulnerable in flight. Landing shatters the ground, damaging and slowing nearby enemies and briefly reducing the damage you take.",
                        n => $"Wind-up {n["spoolDuration"]}s  |  Range {n["range"]}  |  {n["flightDuration"]}s in the air (invulnerable)  |  Damage {n.Damage("damage")} in {n["landingRadius"]} radius  |  {n["slow"].Percent} slow for {n["slowDuration"]}s  |  You take {n["landingArmor"].Percent} less damage for {n["landingArmorSeconds"]}s after landing  |  Cooldown {n.Cooldown()}s"),
                    A<BloodGift>("E", "Blood Gift", "Spend your own health to heal nearby teammates. Each nearby enemy strengthens the gift. You cannot heal yourself this way. Locked during Last Ember.",
                        n => $"Costs {n["cost"]} health  |  Heal {n.Heal("heal")} (+{n["bonusPerEnemy"].Percent} per enemy within {n["bonusRadius"]}, up to +{(n["bonusPerEnemy"] * n["maxBonusEnemies"]).Percent})  |  Radius {n["radius"]}  |  {n.Const(BloodGift.MaxCharges)} charges, {n.Recharge("rechargeTime")}s recharge each",
                        siege: n => KitNumbers.Join($"Damage {n.Damage("cutDamage")} to enemies")),
                    A<ScarletOath>("Space", "Scarlet Oath", "Negate an incoming hit and instantly fill your Heartstone. Your next attack becomes Harvest Arc and your next Blood Gift charge returns sooner. The parry itself heals no one.",
                        n => $"Fills Heartstone  |  Next Blood Gift charge {n["chaliceRefund"].Percent} sooner",
                        siege: n => KitNumbers.Join($"Guard {n["duration"]}s", $"+{n["energyGain"]} energy", $"Cooldown {n.Cooldown()}s")),
                    A<Wingstrike>("R", "Wingstrike", "Mark a lane, then beat your wings and dash forward. Stop at the first enemy, cutting and stunning them. Follow with Harvest Arc while they are stunned. Press C during the wind-up to cancel.",
                        n => $"Damage {n.Damage("damage")}  |  Stun {n["stun"]}s  |  Dash {n["distance"]}  |  Cooldown {n.Cooldown()}s"),
                    A<VotiveCrown>("F", "Votive Crown", n => $"Spend full energy to kindle a crown of light between your wings. Press C during the gather to cancel and refund. Leap to the cursor, invulnerable in flight. On impact, heal allies and damage and repel enemies in the ring. For {n["ascendDuration"].Say(5f, "five", "{0}")} seconds every swing becomes Harvest Arc. Each Arc that lands hastens your next Blood Gift charge.",
                        n => $"Heal {n.Heal("allyHeal")} / Damage {n.Damage("damage")} in {n["radius"]} radius  |  Range {n["range"]}  |  Invulnerable in flight  |  Arcs for {n["ascendDuration"]}s, every {n.Of<Tithe>().Cooldown("ascendedCooldown")}s (each landed: next Blood Gift charge {n.Of<Tithe>()["ascendedChaliceRefund"].Percent} sooner)  |  Costs {n["energyCost"]} energy", ultimate: true),
                    EX<BloodGift>("Shift+E", "Reclamation", "Draw blood from all enemies in the dark ring and heal for most of the damage. A fuller Heartstone deals more damage. No health or Heartstone charge is spent. A miss still costs energy and a Blood Gift charge.",
                        n => $"Damage {n.Damage("exMinDamage")} (empty stone) to {n.Damage("exDamage")} (full) to enemies within {n["exRadius"]}  |  Heals you {n.HealShare("exLifesteal")} of each hit  |  Uses a charge  |  Costs {n["exEnergyCost"]} energy",
                        siege: n => KitNumbers.Join($"{n.Const(BloodGift.MaxCharges)} charges, {n.Recharge("rechargeTime")}s recharge each")),
                    EX<Wingstrike>("Shift+R", "Returning Edge", "Throw your weapon along your aim. It damages and stuns the first enemy it hits, then flies back. Until it returns you cannot swing or use Harvest Arc. Your other healing, movement and counter abilities remain available.",
                        n => $"Damage {n.Damage("exDamage")}  |  Stun {n["exStun"]}s  |  Range {n["exRange"]}  |  Wind-up {n["exWindup"]}s  |  Weapon back ~{n["exReturnTime"]}s after it lands  |  Shares Wingstrike's {n.Cooldown()}s cooldown  |  Costs {n["exEnergyCost"]} energy")
                }
            },
            new CharacterInfo
            {
                name = "Varkesh", epithet = "The Hollow Hunger", prefabPath = "Net/Player_Varkesh",
                role = Role.Melee, accent = new Color(1f, .32f, .12f),
                blurb = "Varkesh drags prey into his claws with living tendrils. Every wound he inflicts burns away a little of his own pain.",
                footnote = "Hold Shift in game to use EX abilities",
                passive = P("Ravenous Scales", "Part of each hit enters your Pain pool and drains your health over time. Each new hit restarts the timer. Dealing damage clears Pain before it can hurt you. Clearing Pain does not restore lost health.",
                    "20% of damage taken is deferred over 3s  |  Shake off 60% of the damage you deal (100% during Devouring Roar)"),
                abilities = new[]
                {
                    A<FangRake>("LMB", "Fang Rake", n => $"Click or hold to slash with your right claw. It charges even between swings. At full charge, your next strike becomes Rend, a heavy blow that silences and marks enemies as Riven. Further strikes against Riven foes deal extra damage and heal you. A missed Rend costs {n["missedCharge"].Percent.Say(0.5f, "half", "{0} of")} the charge.",
                        n => $"Damage {n.Basic("damage")}  |  Every {n.Cooldown()}s  |  Range {n["range"]}, {n["arcDegrees"]} degrees  |  Rend: Damage {n.Basic("rendDamage")}, {n["rendSilence"]}s silence, range {n["rendRange"]}, {n["rendArcDegrees"]} degrees  |  Riven for {n["rivenSeconds"]}s: your swings deal +{n.Basic("rivenBonusDamage")} damage and heal {n.Heal("rivenHeal")}  |  Charges in {n["chargeSeconds"]}s"),
                    A<CinderVolley>("RMB", "Cinder Volley", "Spit a burst of scattering embers along your aim. You can move slowly while firing. Stay close to land more hits.",
                        n => $"{n["bullets"]} embers x {n.Damage("damage")} damage over {n["channelDuration"]}s  |  {n["spreadDegrees"]} degree cone  |  Range {n["range"]}  |  {n["moveSpeedScale"].Percent} move speed while firing  |  Cooldown {n.Cooldown()}s"),
                    A<BaredFangs>("Space", "Bared Fangs", "Negate the next hit, fully charge Rend and reset your breath attack. Nearby attackers also come to a stop, then gradually regain their speed.",
                        n => $"Guard {n["duration"]}s  |  Fills the Rend charge  |  Resets your breath attack  |  Attackers within {n["snareRange"]}: full stop, wearing off over {n["snareSeconds"]}s  |  Cooldown {n.Cooldown()}s",
                        siege: n => KitNumbers.Join($"+{n["energyGain"]} energy")),
                    A<TendrilSnare>("Q", "Tendril Snare", n => $"Lash out with three tendrils and reel in the first enemy hit. They slow sharply but can still act. Your tendrils pass through allies and stop at walls. You can move while they extend, but cannot cast other abilities. A miss {n["missCooldownScale"].Percent.Say(0.5f, "halves the cooldown", "leaves {0} of the cooldown")}. Press C during the wind-up to cancel.",
                        n => $"Damage {n.Damage("grabDamage")}  |  Range {n["range"]}  |  {n["snare"].Percent} slow, wearing off {n["snareSeconds"]}s after they arrive  |  Cooldown {n.Cooldown()}s"),
                    A<MagmaSeed>("E", "Magma Seed", "Spit a molten seed in an arc over walls to the cursor. It bursts on landing, damaging enemies and pushing them away.",
                        n => $"Damage {n.Damage("damage")}  |  Radius {n["radius"]}  |  Range {n["minRange"]}-{n["maxRange"]}  |  {n["flightTime"]}s flight  |  Cooldown {n.Cooldown()}s"),
                    A<HuntingRush>("R", "Hunting Rush", "Break into a sprint, steering as normal. The first enemy you run into is bowled over: knocked aside and briefly stunned. You aren't invulnerable while sprinting.",
                        n => $"+{n["speedBonus"].Percent} move speed for {n["duration"]}s  |  Bowl: Damage {n.Damage("bowlDamage")}, knocked {n["bowlDistance"]} aside, {n["bowlStun"]}s stun  |  Cooldown {n.Cooldown()}s"),
                    A<DevouringRoar>("F", "Devouring Roar", n => $"Spend a full energy bar to unleash an unstoppable roar. Move and attack faster, clear Pain at the full value of your damage and gain a free Rend every {n.Of<FangRake>()["roarRendEvery"].Ordinal} swing. Free Rends deal damage only and preserve your charge.",
                        n => $"Lasts {n["duration"]}s  |  +{n["attackSpeedBonus"].Percent} attack speed  |  Free Rend (Damage {n.Of<FangRake>().Basic("roarRendDamage")}) every {n.Of<FangRake>()["roarRendEvery"].Nth} swing  |  +{n["moveSpeedBonus"].Percent} move speed  |  Costs {n["energyCost"]} energy", ultimate: true),
                    EX<TendrilSnare>("Shift+Q", "Constrict", "Tendril Snare stuns the victim as you pull them in. Hold them in your grip, then crush them for extra damage. A miss refunds the energy.",
                        n => $"Damage {n.Damage("grabDamage")} + {n.Damage("constrictDamage")}  |  Hold {n["constrictHold"]}s  |  Costs {n["exEnergyCost"]} energy",
                        siege: n => KitNumbers.Join($"Range {n["range"]}", $"Cooldown {n.Cooldown()}s")),
                    EX<MagmaSeed>("Shift+E", "Magma Cluster", n => $"Scatter {n["exCount"].Word} magma seeds in a line along your aim. They erupt in sequence.",
                        n => $"{n["exCount"]} x Damage {n.Damage("exDamage")}  |  {n["exSpacing"]} apart, {n["exDelay"]}s apart  |  Costs {n["exEnergyCost"]} energy",
                        siege: n => KitNumbers.Join($"Radius {n["radius"]}", $"Cooldown {n.Cooldown()}s"))
                },
                talentAbilities = new[]
                {
                    A<CinderVolley>("RMB", "Infernal Breath", n => $"Sweep a short cone of flame with your aim while you keep moving, slowed. It hits every enemy inside. An enemy who spends {n["breathExposure"].Say(1f, "a full second", "{0} seconds")} in the flames is set on fire.",
                        n => $"{n.Damage("breathDamage")} damage over {n["breathDuration"]}s  |  {n["breathArcDegrees"]} degree cone  |  Range {n["breathRange"]}  |  Burning: {n.Damage("breathBurnPerSecond")} damage a second for {n["breathBurnSeconds"]}s after {n["breathExposure"]}s in the flames  |  {n["breathMoveSpeedScale"].Percent} move speed while firing  |  Cooldown {n.Cooldown("breathCooldown")}s"),
                    A<CinderVolley>("RMB", "Furnace Spit", n => $"Gather heat, then spit a slow molten orb. It bursts on the first enemy or wall it touches, or at maximum range, dealing {n["globShieldBreak"].Say(2f, "double", "{0} times the")} damage to shields. Press C during the wind-up to cancel.",
                        n => $"Damage {n.Damage("globDamage")}  |  Radius {n["globRadius"]}  |  Range {n["globRange"]}  |  {n["globWindup"]}s wind-up  |  {n["globShieldBreak"]}x damage to shields  |  Cooldown {n.Cooldown("globCooldown")}s")
                }
            }
        });

        static CharacterInfo[] Named(CharacterInfo[] roster)
        {
            foreach (CharacterInfo info in roster)
                foreach (AbilityInfo a in info.AllAbilities) a.character = KeyOf(info);
            return roster;
        }

        static AbilityInfo A<T>(string key, string name, KitText description, KitText stats, bool ultimate = false, KitText siege = null) where T : Ability
            => new AbilityInfo { key = key, name = name, ability = typeof(T), descriptionText = description, statsText = stats, siegeText = siege, ultimate = ultimate };

        static AbilityInfo A<T>(string key, string name, string description, KitText stats, bool ultimate = false, KitText siege = null) where T : Ability
            => A<T>(key, name, n => description, stats, ultimate, siege);

        static AbilityInfo P(string name, string description, string stats)
            => new AbilityInfo { key = "Passive", name = name, descriptionText = n => description, statsText = n => stats, passive = true };

        // A weapon a talent swaps in: its numbers belong to the weapon and are typed out, as neither ranks nor cards raise them.
        static AbilityInfo A(string key, string name, string description, string stats, bool ultimate = false)
            => new AbilityInfo { key = key, name = name, descriptionText = n => description, statsText = n => stats, ultimate = ultimate };

        static AbilityInfo EX(string key, string name, string description, string stats)
            => new AbilityInfo { key = key, name = name, descriptionText = n => description, statsText = n => stats, ex = true };

        static AbilityInfo EX<T>(string key, string name, KitText description, KitText stats, KitText siege = null) where T : Ability
            => new AbilityInfo { key = key, name = name, ability = typeof(T), descriptionText = description, statsText = stats, siegeText = siege, ex = true };

        static AbilityInfo EX<T>(string key, string name, string description, KitText stats, KitText siege = null) where T : Ability
            => EX<T>(key, name, n => description, stats, siege);

        // --- Numbers that take more than one field ---

        // The Hexpiercer at a given charge, as Hexpiercer fires it.
        static KitNumbers.Number ShotDamage(KitNumbers n, KitNumbers.Number charge)
        {
            KitNumbers shot = n.Of<Hexpiercer>();
            return shot.Damage("minDamage") + (shot.Damage("maxDamage") - shot.Damage("minDamage")) * charge;
        }

        static KitNumbers.Number ShotRoot(KitNumbers n, KitNumbers.Number charge)
        {
            KitNumbers shot = n.Of<Hexpiercer>();
            return shot["minRoot"] + (shot["maxRoot"] - shot["minRoot"]) * charge;
        }

        // Both slashes of Crossed Fangs poison. With enough stacks of their own they burst whoever stands in the middle.
        static string CrossBurst(KitNumbers n)
        {
            KitNumbers.Number missing = Poisoned.DetonateStacks - n["poisonStacks"] * 2f, all = n.Const(Poisoned.DetonateStacks);
            return missing.Now > 0.5f ? $"if they already carried {missing} or more poison stacks, the total reaches {all} and bursts"
                : $"that alone reaches {all} poison stacks and bursts";
        }

        const int PortraitSize = 256;
        const int StageSize = 1024;
        static readonly Vector3 StageOrigin = new Vector3(0f, -2000f, 0f);

        GameObject stage;
        Camera stageCamera;
        Light[] stageLights;  // on only while the stage is rendered
        GameObject[] models;
        Vector3[] focus;      // where the full-body camera looks, per character
        float[] distance;     // how far back it sits
        public RenderTexture StageTexture { get; private set; }
        // Stats/talents key for a roster entry, taken from its prefab ("Net/Player_Vesper" -> "Vesper").
        public static string KeyOf(CharacterInfo info)
        {
            int i = info.prefabPath.LastIndexOf("Player_", System.StringComparison.Ordinal);
            return i < 0 ? null : info.prefabPath.Substring(i + "Player_".Length);
        }

        public RenderTexture[] Portraits { get; private set; }

        int shown = -1;
        float yaw = 20f;
        bool alive;

        public bool Alive => alive;

        // --- Lifecycle ---------------------------------------------------------------------------------------------

        public void Show()
        {
            if (alive) return;
            alive = true;

            foreach (var c in Roster)
            {
                foreach (var a in c.abilities)
                    if (a.icon == null) a.icon = MakeIcon(a, c.accent);
                if (c.passive != null && c.passive.icon == null) c.passive.icon = MakeIcon(c.passive, c.accent);
            }

            stage = new GameObject("CharacterSelectStage");
            stage.transform.position = StageOrigin;

            StageTexture = new RenderTexture(StageSize, StageSize, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            Portraits = new RenderTexture[Roster.Length];

            var camGo = new GameObject("StageCamera");
            camGo.transform.SetParent(stage.transform, false);
            stageCamera = camGo.AddComponent<Camera>();
            stageCamera.clearFlags = CameraClearFlags.SolidColor;
            stageCamera.backgroundColor = new Color(0f, 0f, 0f, 0f);
            stageCamera.fieldOfView = 28f;
            stageCamera.nearClipPlane = 0.1f;
            stageCamera.farClipPlane = 60f;
            stageCamera.enabled = false; // rendered by hand
            stageCamera.allowHDR = false;

            stageLights = new[]
            {
                CreateLight("Key", Quaternion.Euler(35f, 150f, 0f), new Color(1f, 0.93f, 0.82f), 1.25f),
                CreateLight("Rim", Quaternion.Euler(20f, -30f, 0f), new Color(0.5f, 0.6f, 1f), 0.7f)
            };

            models = new GameObject[Roster.Length];
            focus = new Vector3[Roster.Length];
            distance = new float[Roster.Length];

            for (int i = 0; i < Roster.Length; i++)
            {
                var prefab = Resources.Load<GameObject>(Roster[i].prefabPath);
                Transform source = prefab != null ? prefab.transform.Find("Model") : null;
                if (source == null) continue;

                // Instantiating just the visual child leaves out every gameplay/network component of the prefab.
                var model = Object.Instantiate(source.gameObject, stage.transform);
                model.name = Roster[i].name;
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = Quaternion.identity;
                models[i] = model;


                Bounds b = Measure(model);
                focus[i] = new Vector3(0f, b.center.y - StageOrigin.y, 0f);
                float radius = Mathf.Max(b.extents.y, b.extents.x * 1.25f, 0.5f);
                distance[i] = radius * 1.15f / Mathf.Tan(stageCamera.fieldOfView * 0.5f * Mathf.Deg2Rad);

                RenderPortrait(i, model);
                model.SetActive(false);
            }

            shown = -1;
        }

        public void Hide()
        {
            if (!alive) return;
            alive = false;
            if (stage != null) Object.Destroy(stage);
            if (StageTexture != null) { StageTexture.Release(); Object.Destroy(StageTexture); }
            if (Portraits != null)
                foreach (var p in Portraits)
                    if (p != null) { p.Release(); Object.Destroy(p); }
            StageTexture = null;
            Portraits = null;
        }

        static Light CreateLight(string name, Quaternion rotation, Color color, float intensity)
        {
            var go = new GameObject(name + " Light");
            go.transform.rotation = rotation;
            var l = go.AddComponent<Light>();
            l.type = LightType.Directional;
            l.color = color;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
            l.enabled = false;
            go.transform.SetParent(GameObject.Find("CharacterSelectStage").transform, true);
            return l;
        }

        // The stage shares its scene with the arena behind the menus (MenuBackdrop), and directional light, ambient light and haze
        // reach everywhere. So each has its own: the stage's are there only while `render` draws it, and the arena's only while
        // it doesn't.
        void OnStage(System.Action render)
        {
            Light sun = MenuBackdrop.Sun;
            bool sunShone = sun != null && sun.enabled, fog = RenderSettings.fog;
            var ambientMode = RenderSettings.ambientMode;
            Color ambient = RenderSettings.ambientLight;
            if (sunShone) sun.enabled = false;
            foreach (Light l in stageLights) l.enabled = true;
            RenderSettings.fog = false;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.45f, 0.45f, 0.5f);
            try { render(); }
            finally
            {
                RenderSettings.ambientMode = ambientMode;
                RenderSettings.ambientLight = ambient;
                RenderSettings.fog = fog;
                foreach (Light l in stageLights) l.enabled = false;
                if (sunShone) sun.enabled = true;
            }
        }

        public static Bounds Measure(GameObject model)
        {
            var renderers = model.GetComponentsInChildren<Renderer>();
            Bounds b = new Bounds(model.transform.position + Vector3.up, Vector3.one);
            bool first = true;
            foreach (var r in renderers)
            {
                if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                if (first) { b = r.bounds; first = false; }
                else b.Encapsulate(r.bounds);
            }
            return b;
        }

        // --- Rendering ---------------------------------------------------------------------------------------------


        void RenderPortrait(int index, GameObject model)
        {
            var rt = new RenderTexture(PortraitSize, PortraitSize, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            Portraits[index] = rt;
            OnStage(() => RenderHeadShot(stageCamera, model, rt));
        }

        // Frames the model's head and renders it into rt with the given (disabled, hand-rendered) camera.
        public static void RenderHeadShot(Camera cam, GameObject model, RenderTexture rt)
        {
            Transform head = FindDeep(model.transform, "Head");
            Vector3 headPos = head != null ? head.position : model.transform.position + Vector3.up * 1.7f;

            model.SetActive(true);
            float oldFov = cam.fieldOfView;
            cam.fieldOfView = 24f;
            cam.targetTexture = rt;
            cam.backgroundColor = new Color(0.10f, 0.12f, 0.18f, 1f);
            // Hide the shield only for this render. It sits between the helmet and the portrait camera.
            Transform shield = FindDeep(model.transform, "Bulwark");
            Vector3 originalScale = shield != null ? shield.localScale : Vector3.one;
            if (shield != null) shield.localScale = Vector3.zero;
            cam.transform.position = headPos + new Vector3(0f, 0.04f, 1.9f);
            cam.transform.LookAt(headPos + new Vector3(0f, 0.02f, 0f));
            cam.Render();
            if (shield != null) shield.localScale = originalScale;
            cam.targetTexture = null;
            cam.fieldOfView = oldFov;
            cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            model.SetActive(false);
        }

        static Transform FindDeep(Transform root, string name)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }

        // Call every frame from OnGUI (Repaint) with the champion to show. dragDelta spins the model.
        public void Render(int index, float dragDelta)
        {
            if (!alive || models == null || index < 0 || index >= models.Length || models[index] == null) return;

            if (index != shown)
            {
                if (shown >= 0 && models[shown] != null) models[shown].SetActive(false);
                models[index].SetActive(true);
                shown = index;
                yaw = 20f;
            }

            if (Mathf.Abs(dragDelta) > 0.01f)
            {
                yaw -= dragDelta * 0.6f;
            }
            else
            {
                // Settle back to a three-quarter view.
                yaw = Mathf.LerpAngle(yaw, 20f, 1f - Mathf.Exp(-1.5f * Time.unscaledDeltaTime));
            }

            models[index].transform.localRotation = Quaternion.Euler(0f, yaw, 0f);

            Vector3 f = StageOrigin + focus[index];
            stageCamera.transform.position = f + new Vector3(0f, 0.15f, distance[index]);
            stageCamera.transform.LookAt(f);
            stageCamera.targetTexture = StageTexture;
            OnStage(stageCamera.Render);
            stageCamera.targetTexture = null;
        }

        // --- Ability icons -----------------------------------------------------------------------------------------

        // No icon art exists yet, so each ability gets a round badge: dark core, accent-coloured glow, a ring (gold for
        // ultimates) and a glyph derived from its name. Swap in real art by assigning AbilityInfo.icon.
        static Texture2D MakeIcon(AbilityInfo ability, Color accent)
        {
            const int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color[n * n];
            Color ring = ability.ex ? new Color(0.75f, 0.5f, 1f) : ability.ultimate ? new Color(1f, 0.82f, 0.35f) : new Color(0.85f, 0.65f, 0.25f);
            int seed = 0;
            foreach (char ch in ability.name) seed = seed * 31 + ch;
            var rng = new System.Random(seed);
            float a1 = (float)rng.NextDouble() * Mathf.PI * 2f;
            int spokes = 3 + rng.Next(0, 5);

            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                Color c = Color.clear;
                if (r <= 1f)
                {
                    float aa = Mathf.Clamp01((1f - r) * n * 0.5f);
                    if (r > 0.88f)
                    {
                        c = ring;
                    }
                    else if (r > 0.80f)
                    {
                        c = new Color(0.05f, 0.04f, 0.04f);
                    }
                    else
                    {
                        float glow = Mathf.Pow(1f - r / 0.8f, 1.6f);
                        Color core = Color.Lerp(new Color(0.07f, 0.05f, 0.06f), accent, glow * 0.75f);
                        // radial spokes give each badge its own silhouette
                        float ang = Mathf.Atan2(dy, dx) + a1;
                        float spoke = Mathf.Pow(Mathf.Abs(Mathf.Cos(ang * spokes * 0.5f)), 6f) * Mathf.Clamp01(r * 1.4f) * (1f - r) * 1.6f;
                        c = Color.Lerp(core, Color.Lerp(accent, Color.white, 0.55f), Mathf.Clamp01(spoke));
                        // bright centre mark
                        if (r < 0.14f) c = Color.Lerp(c, Color.white, (1f - r / 0.14f) * 0.8f);
                    }
                    c.a = aa;
                }
                px[y * n + x] = c;
            }

            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }
    }
}
