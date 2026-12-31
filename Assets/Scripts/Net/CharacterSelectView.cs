using System;
using System.Collections.Generic;
using Anathema.Abilities;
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
            // Abilities a talent swaps in (the Ork Nob's other guns): only shown in the in-game tooltip.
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
                name = "Grey Knight Interceptor", epithet = "The Psychic Warrior-Monk", prefabPath = "Net/Player_GreyKnight",
                role = Role.Ranged, accent = new Color(0.45f, 0.75f, 1f),
                blurb = "Psychic warrior-monk. Ranged and precise, with a counter that turns into a teleport.",
                footnote = "Hold Shift in game to use EX abilities",
                abilities = new[]
                {
                    A<BasicAttack>("LMB", "Storm Bolter", "Hold to fire bolter rounds along your aim. Each hit builds energy.",
                        n => $"Damage {n.Basic("damage")}  |  Cooldown {n.Cooldown()}s  |  Range {n["range"]}  |  +{n["energyPerHit"]} energy per hit"),
                    A<Smite>("RMB", "Smite", "You focus for a moment while a crackling line tracks your cursor, then a psychic lance fires along it, piercing every enemy in its path until it hits a wall. C during the focus cancels it and refunds the cooldown.",
                        n => $"Damage {n.Damage("damage")}  |  Cooldown {n.Cooldown()}s  |  Range {n["range"]}  |  {n["chargeDuration"]}s focus  |  +{n["energyPerHit"]} energy per hit",
                        siege: n => KitNumbers.Join(n.IfChanged("beamRadius", x => $"Beam radius {x}"))),
                    A<HalberdSweep>("Q", "Halberd Sweep", "Hold to sweep your halberd across a wide frontal arc. The damage lands when the wind-up ends; C during the wind-up cancels it.",
                        n => $"Damage {n.Damage("damage")}  |  Cooldown {n.Cooldown()}s  |  Range {n["range"]}  |  {n["arcDegrees"]} degree arc  |  +{n["energyPerHit"]} energy per hit",
                        siege: n => KitNumbers.Join($"Empowered by a counter: Damage {n.Damage("damage") * n["empoweredDamageMultiplier"]}, range {n["range"] + n["empoweredRangeBonus"]}")),
                    A<TeleportStrike>("E", "Teleport Strike", "Your teleporter flares: vanish and reappear at the cursor (stopping short of walls) in a crack of psychic force that damages every enemy around where you land.",
                        n => $"Damage {n.Damage("damage")}  |  Range {n["range"]}  |  Radius {n["burstRadius"]}  |  Cooldown {n.Cooldown()}s  |  +{n["energyPerHit"]} energy per hit"),
                    A<InterceptorCounter>("Space", "Counter", "Raise a psychic guard. A hit it catches is negated and answered with a halberd riposte. Afterwards, left-clicking teleports you to the aimed point and empowers your next halberd sweep.",
                        n => $"Riposte {n.Damage("riposteDamage")}  |  Cooldown {n.Cooldown()}s  |  Guard {n["duration"]}s  |  Teleport range {n["teleportRange"]}  |  Window {n["teleportWindow"]}s",
                        siege: n => KitNumbers.Join(n.IfChanged("empowerDuration", x => $"Empowered sweep ready for {x}s"))),
                    A<Consecrate>("R", "Consecrate", n => $"Inscribe a warding sigil at the cursor. A ground telegraph fills for {n["delay"]}s, then it detonates, damaging and rooting every enemy inside. C cancels and refunds.",
                        n => $"Damage {n.Damage("damage")}  |  Cooldown {n.Cooldown()}s  |  Range {n["range"]}  |  Radius {n["radius"]}  |  Root {n["rootDuration"]}s"),
                    A<Purgatus>("F", "Purgatus", "Costs a full energy bar. Channel for a moment while a telegraph fills, then release an expanding ring of warp-fire that damages, knocks back and silences everything it sweeps over. C during the channel cancels and refunds.",
                        n => $"Damage {n.Damage("damage")}  |  Radius {n["radius"]}  |  Knockback {n["knockbackDistance"]}  |  Silence {n["silenceDuration"]}s  |  Costs {n["energyCost"]} energy", ultimate: true),
                    EX<Consecrate>("Shift+R", "Sanctum", "Instead of a detonating sigil, a psychic dome rises at once at the cursor. Enemy projectiles are reflected and enemies inside are slowed.",
                        n => $"Radius {n["domeRadius"]}  |  Lasts {n["domeDuration"]}s  |  {n["domeSlow"].Percent} slow  |  Costs {n["exEnergyCost"]} energy")
                }
            },
            new CharacterInfo
            {
                name = "Khorne Berserker", epithet = "The Frenzied Brawler", prefabPath = "Net/Player_KhorneBerserker",
                role = Role.Melee, accent = new Color(1f, 0.32f, 0.22f),
                blurb = "Frenzied melee brawler. Closes the gap fast and wins by staying on top of you.",
                footnote = "Hold Shift in game to use EX abilities",
                passive = P("Rage", "Consecutive hits build Rage stacks, each speeding up your attacks. All stacks fall away at once if no hit lands within the window; at full Rage the window is longer. Replaced by the weapon's own passive when you take the Eviscerator or Heavy Chainaxe.",
                    "+6% attack speed per stack  |  Max 5 stacks  |  2.2s window (+0.8s at full Rage)"),
                abilities = new[]
                {
                    A<AxeChop>("LMB", "Chain-Axe Chops", n => $"Hold to hack with the chain axes, left and right in turn. C during the wind-up cancels a chop. After a counter, the next chop hits {n["empoweredDamageMultiplier"].Say(2f, "twice as hard", "{0} times as hard")} and reaches further.",
                        n => $"Damage {n.Basic("damage")}  |  Cooldown {n.Cooldown()}s  |  Range {n["range"]}  |  {n["arcDegrees"]} degree arc  |  +{n["energyPerHit"]} energy per hit"),
                    A<AxeToss>("RMB", "Axe Toss", "Hurl a spinning chain axe along your aim. The first enemy it hits takes damage and starts bleeding. Walls stop it. C before the throw leaves your hand cancels it.",
                        n => $"Damage {n.Damage("damage")}  |  Bleed {n.Damage("bleedDamagePerSecond")}/s for {n["bleedDuration"]}s  |  Cooldown {n.Cooldown()}s  |  Range {n["range"]}  |  +{n["energyPerHit"]} energy per hit",
                        siege: n => KitNumbers.Join(n.IfChanged("projectileRadius", x => $"Axe radius {x}"))),
                    A<AxeRush>("Q", "Axe Rush", "Charge forward along your aim with both axes dragged back, then whip them through a wide frontal arc as the dash ends. C during the dash cancels the sweep.",
                        n => $"Damage {n.Damage("damage")}  |  Cooldown {n.Cooldown()}s  |  Dash {n["dashDistance"]}  |  {n["arcDegrees"]} degree arc  |  +{n["energyPerHit"]} energy per hit"),
                    A<Maim>("E", "Maim", "A low, crippling chop in front of you. Anything hit takes damage, is slowed and bleeds a trail as it goes. C during the wind-up cancels it.",
                        n => $"Damage {n.Damage("damage")}  |  Cooldown {n.Cooldown()}s  |  Range {n["range"]}  |  {n["slowFraction"].Percent} slow for {n["maimDuration"]}s  |  +{n["energyPerHit"]} energy per hit"),
                    A<BerserkerCounter>("Space", "Blood Rage", "Counter: the hit is negated and answered with a savage axe burst that damages the attacker and heals you. It also resets Axe Rush and empowers your next chop.",
                        n => $"Damage {n.Damage("retaliationDamage")}  |  Heal {n["healFraction"].Percent} of max health  |  Cooldown {n.Cooldown()}s  |  Guard {n["duration"]}s  |  Burst radius {n["burstRadius"]}"),
                    A<KhornesContempt>("R", "Khorne's Contempt", "Bellow the Blood God's hatred of sorcery. After a short wind-up a cone of fury rolls out in front of you: every enemy in it takes a little damage, has whatever they are casting cut off, and is silenced. Shut off their escape, then run them down. C during the wind-up cancels it.",
                        n => $"Damage {n.Damage("damage")}  |  Silence {n["silenceDuration"]}s  |  Cooldown {n.Cooldown()}s  |  Range {n["range"]}  |  {n["arcDegrees"]} degree cone  |  +{n["energyPerHit"]} energy per hit"),
                    A<BloodForTheBloodGod>("F", "Blood for the Blood God", "Costs a full energy bar. You roar and brace, rooted, while a lane telegraph builds, then charge a long way forward tearing a blood fissure behind you. Everything you pass through is damaged, stunned and bleeding. C during the wind-up cancels and refunds.",
                        n => $"Damage {n.Damage("damage")}  |  Stun {n["stunDuration"]}s  |  Charge {n["chargeDistance"]}  |  Bleed {n.Damage("bleedDamagePerSecond")}/s for {n["bleedDuration"]}s  |  Costs {n["energyCost"]} energy", ultimate: true,
                        siege: n => KitNumbers.Join(n.IfChanged("hitRadius", x => $"Path radius {x}"))),
                    EX<WhirlingCarnage>("Shift+Q", "Whirling Carnage", n => $"Spin on the spot with both chain axes out, shredding everything around you. Damage ticks {n["ticks"].Word} times during the spin. C ends it early.",
                        n => $"Damage {n.Damage("damagePerTick")} x {n["ticks"]} ticks  |  Range {n["range"]}  |  Cooldown {n.Cooldown()}s  |  Costs {n["exEnergyCost"]} energy"),
                    EX<Maim>("Shift+E", "Butcher's Nails", n => $"Instead of the chop, you become Enraged: immune to crowd control, with {n.Const(Enraged.AttackSpeedBonus).Percent} faster attacks and {n.Const(Enraged.MoveSpeedBonus).Percent} faster movement.",
                        n => $"Lasts {n["nailsDuration"]}s  |  +{n.Const(Enraged.AttackSpeedBonus).Percent} attack speed  |  +{n.Const(Enraged.MoveSpeedBonus).Percent} move speed  |  Costs {n["exEnergyCost"]} energy")
                }
            },
            new CharacterInfo
            {
                name = "Plague Surgeon", epithet = "The Contagion Caster", prefabPath = "Net/Player_PlagueSurgeon",
                role = Role.Support, accent = new Color(0.55f, 0.85f, 0.2f),
                blurb = "Support caster. Poison clouds and plague flies that hurt foes and mend allies. No counter, just wings.",
                footnote = "Hold Shift in game to use EX abilities",
                abilities = new[]
                {
                    A<PlagueSpit>("LMB", "Plague Spit", n => $"Hold to spit globs of plague along your aim. Each adds a stack of Festering to the target: a weak damage over time. Stacks last only {n["cooldown"] * PlagueSpit.StackIntervals + PlagueSpit.RotBonusSeconds}s, so the rot builds only while your hits keep landing.",
                        n => $"Damage {n.Basic("damage")} + {n.Damage("rotDamagePerSecond")}/s per stack  |  Cooldown {n.Cooldown()}s  |  Range {n["range"]}  |  +{n["energyPerHit"]} energy per hit"),
                    A<PestilentFly>("RMB", "Pestilent Fly", "Loose a plague fly along your aim. It latches onto the first character it meets: an enemy is fed on and damaged (its bite also adds a stack of Festering), an ally is tended and healed. Walls stop it.",
                        n => $"Enemy {n.Damage("enemyDamagePerSecond")}/s  |  Ally heal {n.Heal("allyHealPerSecond")}/s  |  Lasts {n["attachDuration"]}s  |  Cooldown {n.Cooldown()}s  |  Range {n["range"]}",
                        siege: n => KitNumbers.Join(n.IfChanged("projectileRadius", x => $"Fly radius {x}"))),
                    A<PoxFlask>("Q", "Pox Flask", n => $"Lob a flask of concentrated rot to the cursor. It shatters in a splash: every enemy inside takes a little damage, gains {n["stacks"].Word} stacks of Festering, and has all its Festering held, refreshed and lasting longer than usual, so the rot stays on while you heal or reposition.",
                        n => $"Damage {n.Damage("damage")}  |  +{n["stacks"]} Festering stacks  |  Stacks last {n["holdSeconds"]}s longer  |  Radius {n["splashRadius"]}  |  Range {n["range"]}  |  Cooldown {n.Cooldown()}s"),
                    A<PlagueCloud>("E", "Restorative Cloud", n => $"Vent a cloud at the cursor that lingers on the ground and heals every ally standing in it, you included. The poison is {n["healCloudDamageMultiplier"].Say(0.5f, "halved", "{0} times as strong")}, so enemies still suffer. C during the wind-up cancels it.",
                        n => $"Heal {n.Heal("healPerSecond")}/s  |  Enemy damage {n.Damage("damagePerSecond") * n["healCloudDamageMultiplier"]}/s  |  Cooldown {n.Cooldown()}s  |  Range {n["range"]}  |  Radius {n["radius"]}  |  Lasts {n["lifetime"]}s"),
                    A<WingedEscape>("Space", "Winged Escape", "You have no counter. Wings tear out of your back: you become invulnerable and fly in a straight line to the cursor, then drop back to the ground. You fly over walls; C ends it early.",
                        n => $"Cooldown {n.Cooldown()}s  |  Range {n["range"]}  |  Invulnerable while flying"),
                    A<PestilentBurst>("R", "Pestilent Burst", "Loose a bloated fly along your aim that never latches on. It bursts the moment it touches anything or reaches maximum range, biting and panicking every enemy around that spot. Panic breaks on a solid hit, but your Festering keeps ticking on whoever runs. C during the wind-up cancels it.",
                        n => $"Damage {n.Damage("burstDamage")}  |  Panic {n["burstPanic"]}s  |  Radius {n["burstRadius"]}  |  Range {n["range"]}  |  Cooldown {n.Cooldown()}s"),
                    A<WardOfPlague>("F", "Ward of Plague", "Costs a full energy bar. Wrap the ally nearest your cursor (or yourself, if none) in a shield of plague-light. When its strength or time runs out it ruptures and infects every enemy near the holder with heavy Festering.",
                        n => $"Shield {n.Shield("wardStrength")}  |  Lasts {n["wardDuration"]}s  |  Range {n["range"]}  |  Costs {n["energyCost"]} energy", ultimate: true),
                    EX<PestilentFly>("Shift+RMB", "Brood Fly", "A bloated fly that splits as it latches on: a second fly leaps to the nearest other character close by, friend or foe, and latches there too. Feed on two enemies at once, or tend an ally while feeding on the enemy beside them.",
                        n => $"Split range {n["splitRange"]}  |  Same feed and tend as the fly  |  Costs {n["exEnergyCost"]} energy",
                        siege: n => KitNumbers.Join($"Enemy {n.Damage("enemyDamagePerSecond")}/s", $"Ally heal {n.Heal("allyHealPerSecond")}/s", $"Lasts {n["attachDuration"]}s", $"Cooldown {n.Cooldown()}s")),
                    EX<PlagueCloud>("Shift+E", "Virulent Cloud", "A full-strength plague cloud that poisons every enemy standing in it, tick by tick.",
                        n => $"Damage {n.Damage("damagePerSecond")}/s  |  Cooldown {n.Cooldown()}s  |  Radius {n["radius"]}  |  Lasts {n["lifetime"]}s  |  Costs {n["exEnergyCost"]} energy")
                }
            },
            new CharacterInfo
            {
                name = "Psyker", epithet = "The Warp Channeler", prefabPath = "Net/Player_Psyker",
                role = Role.Ranged, accent = new Color(0.7f, 0.5f, 1f),
                blurb = "Fragile warp caster. Fast bolts, chain lightning and crowd control, with a blink that leaves fire behind. No counter.",
                footnote = "Hold Shift in game to use EX abilities",
                passive = P("Charged", "Chain Lightning leaves everything it strikes Charged. Warp Bolt, Chain Lightning and Kine Slam all hit Charged enemies harder, and Gravity Well Charges whoever it catches.",
                    "Charged for 6s  |  +40% damage against Charged enemies"),
                abilities = new[]
                {
                    A<WarpBolt>("LMB", "Warp Bolt", n => $"Hold to hurl crackling bolts of warp energy along your aim. Fast and accurate. Each hit builds energy. Deals {n["chargedBonus"].Percent} more damage to Charged enemies.",
                        n => $"Damage {n.Basic("damage")} ({n.Basic("damage") * (1f + n["chargedBonus"])} vs Charged)  |  Cooldown {n.Cooldown()}s  |  Range {n["range"]}  |  +{n["energyPerHit"]} energy per hit"),
                    A<ChainLightning>("RMB", "Chain Lightning", n => $"An instant bolt of white lightning strikes the first enemy along your aim, then leaps to the nearest other enemies, each jump weaker than the last. Everything it strikes is left Charged for {n["chargedDuration"]}s, and enemies that are already Charged take {n["chargedBonus"].Percent} more damage.",
                        n => $"Damage {n.Damage("damage")} ({n.Damage("damage") * (1f + n["chargedBonus"])} vs Charged, x{n["falloff"]} per jump)  |  Cooldown {n.Cooldown()}s  |  Range {n["range"]}  |  {n["maxJumps"]} jumps  |  +{n["energyPerHit"]} energy per hit",
                        siege: n => KitNumbers.Join($"Jump range {n["jumpRange"]}")),
                    A<Discharge>("Q", "Discharge", "Snap your fingers: every Charged enemy within range is struck by an arc of lightning from your hand, taking damage and losing its Charge. Only usable while something Charged is in range. A wind-up comes first, and everyone sees it coming: a crackling line runs from your hand to each target. Getting out of range or losing the Charge in time dodges it; C cancels, and if nothing is left to strike the cooldown is refunded.",
                        n => $"Damage {n.Damage("damage")} per Charged enemy  |  Wind-up {n["windup"]}s  |  Range {n["range"]}  |  Cooldown {n.Cooldown()}s  |  +{n["energyPerHit"]} energy per hit"),
                    A<PsychicBarrier>("E", "Psychic Barrier", "Wrap yourself in a telekinetic shield that soaks damage, area and over-time damage included. It fades if unused, and recasting replaces it. C drops it.",
                        n => $"Absorbs {n.Shield("strength")}  |  Lasts {n["duration"]}s  |  Cooldown {n.Cooldown()}s"),
                    A<WarpStep>("Space", "Warp Step", "You have no counter. Step through the warp, vanishing and reappearing at the cursor (over walls, but never into one). A pool of warp-fire is left where you land, burning enemies inside it.",
                        n => $"Cooldown {n.Cooldown()}s  |  Range {n["range"]}  |  Fire {n.Damage("fireDamagePerSecond")}/s  |  Radius {n["fireRadius"]}  |  Lasts {n["fireDuration"]}s"),
                    A<Cripple>("R", "Cripple", "Fire a slow, heavy bolt of crippling warp force at the first enemy in its path. It does a little damage and stuns the target. C during the wind-up cancels it.",
                        n => $"Damage {n.Damage("damage")}  |  Stun {n["stunDuration"]}s  |  Cooldown {n.Cooldown()}s  |  Range {n["range"]}  |  +{n["energyPerHit"]} energy per hit"),
                    A<PsychicBlast>("F", "Psychic Blast", "Costs a full energy bar. After a brief gather you stand planted and channel a beam of white lightning that pierces everything in its path. The beam follows your cursor at a limited turn rate, so sweep it across enemies. Stuns, panic, silence and knockback interrupt it; C during the gather cancels and refunds.",
                        n => $"Damage {n.Damage("damagePerTick")} per {n["tickInterval"]}s  |  Channel {n["channelDuration"]}s  |  Range {n["range"]}  |  Costs {n["energyCost"]} energy", ultimate: true,
                        siege: n => KitNumbers.Join($"Beam radius {n["beamRadius"]}")),
                    EX<Cripple>("Shift+R", "Gravity Well", "Instead of the bolt, a singularity opens at the cursor and drags every enemy inside to its centre, then collapses in a burst that damages and Charges whoever is left near it.",
                        n => $"Detonation {n.Damage("wellDetonationDamage")}  |  Range {n["wellRange"]}  |  Radius {n["wellRadius"]}  |  Lasts {n["wellDuration"]}s  |  Costs {n["exEnergyCost"]} energy",
                        siege: n => KitNumbers.Join($"Cooldown {n.Cooldown()}s")),
                    EX<PsychicBarrier>("Shift+E", "Psychic Scream", "Lost if you take the Force Stave. Instead of the shield, a wail of fear rolls out from you. Every enemy in range is gripped by panic and runs from you, unable to attack or use abilities. It does no damage.",
                        n => $"Panic {n["screamPanicSeconds"]}s  |  Radius {n["screamRadius"]}  |  Costs {n["exEnergyCost"]} energy",
                        siege: n => KitNumbers.Join($"Cooldown {n.Cooldown()}s"))
                }
            },
            new CharacterInfo
            {
                name = "Skitarii Ranger", epithet = "The Arquebus Marksman", prefabPath = "Net/Player_SkitariiRanger",
                role = Role.Ranged, accent = new Color(0.35f, 0.9f, 0.95f),
                blurb = "Long-range marksman. Piercing charged shots and a servo leap to keep distance, with a counter that answers in kind.",
                footnote = "Hold Shift in game to use EX abilities",
                abilities = new[]
                {
                    A<GalvanicShot>("LMB", "Galvanic Shot", "Hold to fire fast galvanic rounds from the arquebus. Modest damage, long reach. Each hit builds energy.",
                        n => $"Damage {n.Basic("damage") * n["burstCount"]} ({n["burstCount"]} rounds of {n.Basic("damage")})  |  Cooldown {n.Cooldown()}s  |  Range {n["range"]}  |  +{n["energyPerHit"]} energy per round"),
                    A<TransuranicShot>("RMB", "Transuranic Shot", "Hold to charge the arquebus (you are planted while it builds), release to fire one huge piercing shot. The longer the charge, the harder it hits and the longer it roots everything in the line. Stuns, silence, panic and knockback break the charge; C cancels it.",
                        n => $"Damage {n.Damage("minDamage")}-{n.Damage("maxDamage")}  |  Root {n["minRoot"]}-{n["maxRoot"]}s  |  Charge {n["chargeTime"]}s  |  Cooldown {n.Cooldown()}s  |  Range {n["range"]}  |  +{n["energyPerHit"]} energy per hit",
                        siege: n => KitNumbers.Join(n.IfChanged("shotRadius", x => $"Shot radius {x}"))),
                    A<ShrapnelField>("Q", "Shrapnel Canister", "Lob a canister to the cursor. It bursts into a field of whirling metal that damages enemies over time and slows anyone standing in it. C during the wind-up cancels it.",
                        n => $"Damage {n.Damage("fieldDamagePerSecond")}/s  |  {n["fieldSlow"].Percent} slow  |  Cooldown {n.Cooldown()}s  |  Range {n["fieldRange"]}  |  Radius {n["fieldRadius"]}  |  Lasts {n["fieldDuration"]}s"),
                    A<Disengage>("E", "Disengage", "A quick servo-assisted leap straight away from the cursor, vaulting low obstacles and stopping short of walls. Gets you out of melee and back to sniping range. Nothing can hit you while you're in the air.",
                        n => $"Cooldown {n.Cooldown()}s  |  Distance {n["distance"]}  |  Invulnerable while airborne"),
                    A<RangerCounter>("Space", "Counter", n => $"Raise a guard. A hit it catches is negated and answered with a {n["chargeFraction"].Percent.Say(0.5f, "half-charged", "{0} charged")} Transuranic shot fired straight back at the attacker, and Disengage is ready again.",
                        n => $"Riposte shot at {n["chargeFraction"].Percent} charge  |  Cooldown {n.Cooldown()}s  |  Guard {n["duration"]}s",
                        siege: n => KitNumbers.Join($"Return shot: Damage {ShotDamage(n, n["chargeFraction"])}, root {ShotRoot(n, n["chargeFraction"])}s")),
                    A<NoosphericSnare>("R", "Noospheric Snare", n => $"Plant a sanctified cog-mine of the Adeptus Mechanicus at the cursor. It is woven into the noosphere: you and your allies see it through your data-links, but enemies can't see it at all. Once armed, the first enemy to step on it sets off a galvanic arc-discharge that damages and stuns every enemy close by. Up to {n["maxSnares"].Word} snares at a time: a {(n["maxSnares"] + 1f).Ordinal} replaces the oldest, and one planted close to another replaces that one.",
                        n => $"Damage {n.Damage("damage")}  |  Stun {n["stunDuration"]}s  |  Blast radius {n["blastRadius"]}  |  Arms in {n["armTime"]}s  |  Lasts {n["lifetime"]}s  |  Max {n["maxSnares"]}, at least {n["minSpacing"]} apart  |  Range {n["range"]}  |  Cooldown {n.Cooldown()}s"),
                    A<CullingVolley>("F", "Culling Volley", n => $"Costs a full energy bar. After a short gather you plant yourself and fire {n["shotCount"].Word} enormous shots at fixed intervals, each along your cursor's direction at that moment. Each pierces everything in its line, hits hard and slows. A laser sight shows where the next shot goes. Stuns, panic, silence and knockback interrupt it; C during the gather cancels and refunds.",
                        n => $"Damage {n.Damage("damage")} x {n["shotCount"]} shots  |  Range {n["range"]}  |  {n["slow"].Percent} slow for {n["slowDuration"]}s  |  Costs {n["energyCost"]} energy", ultimate: true),
                    EX<ShrapnelField>("Shift+Q", "Scattershot", "Instead of the canister, fire a short-range shotgun blast in a cone that hurts, knocks back and slows everything in it.",
                        n => $"Damage {n.Damage("blastDamage")}  |  Range {n["blastRange"]}  |  Knockback {n["blastKnockback"]}  |  {n["blastSlow"].Percent} slow for {n["blastSlowDuration"]}s  |  +{n["energyPerHit"]} energy per hit  |  Costs {n["exEnergyCost"]} energy",
                        siege: n => KitNumbers.Join($"Cooldown {n.Cooldown()}s")),
                    EX<TransuranicShot>("Shift+RMB", "Overcharge Round", n => $"Instead of charging, fire an instant Transuranic shot at {n["overchargeCharge"].Percent} of a full charge, with no planted wind-up.",
                        n => $"Costs {n["exEnergyCost"]} energy",
                        siege: n => KitNumbers.Join($"Damage {ShotDamage(n, n["overchargeCharge"])}", $"Root {ShotRoot(n, n["overchargeCharge"])}s", $"Cooldown {n.Cooldown()}s"))
                }
            },
            new CharacterInfo
            {
                name = "Hospitaller", epithet = "The Sister of Mercy", prefabPath = "Net/Player_Hospitaller",
                role = Role.Support, accent = new Color(1f, 0.85f, 0.45f),
                blurb = "Battle-sister healer. Tethers foes to burn them or allies to share their pain, and blesses the ground to mend.",
                footnote = "Hold Shift in game to use EX abilities",
                passive = P("Blessed Suffering", "Damage you take for an ally (through your tether or Martyrdom) gives you energy and builds Faith. Every stack of Faith makes all your damage stronger and makes you take less damage, including the damage you carry for allies. Go a few seconds without sharing any damage and the stacks fade one by one. Your Faith shows above your action bar.",
                    "1 energy per 2 damage shared  |  1 Faith per 8 damage shared, max 5  |  +6% damage and -5% damage taken per stack  |  Fades after 5s"),
                abilities = new[]
                {
                    A<SanctifiedTether>("LMB", "Sanctified Tether", n => $"Click to cast a beam of light that latches onto the first character along your aim and stays on by itself while you move and cast. An enemy is burned every {n.Swing("tickInterval").Say(0.25f, "quarter second", "{0} seconds")}. An ally has part of every hit they take dealt to you instead. {n.Const(SanctifiedTether.MaxCharges).WordUp} charges, so you can hold two characters at once, such as shielding an ally while burning an enemy; each beam has its own timer. Ends when its time runs out, if the target gets out of range, or if you press C (releases both). A click that hits nothing costs no charge.",
                        n => $"Lasts {n["duration"]}s  |  {n.Const(SanctifiedTether.MaxCharges)} charges, {n.Recharge("rechargeTime")}s recharge each  |  Enemy {n.Basic("tickDamage")} per {n.Swing("tickInterval")}s  |  Ally: you take {n["shareFraction"].Percent} of their damage  |  Range {n["range"]}  |  Leash {n["leashRange"]}"),
                    A<SanctusPulse>("RMB", "Sanctus Pulse", n => $"Bless the ground at the cursor. After a short delay it pulses once, and its healing is split evenly between every ally inside, you included. One ally alone receives it all. Holds {n.Const(SanctusPulse.MaxCharges).Word} charges that recharge separately, so you can place them back to back.",
                        n => $"Heal {n.Heal("totalHeal")} shared  |  Delay {n["delay"]}s  |  Radius {n["radius"]}  |  Range {n["range"]}  |  {n.Const(SanctusPulse.MaxCharges)} charges, {n.Recharge("rechargeTime")}s recharge each"),
                    A<BlindingRadiance>("Q", "Blinding Radiance", "Thrust the icon forward: it flares, burning every enemy in a short frontal cone and hurling them back. C during the wind-up cancels it.",
                        n => $"Damage {n.Damage("damage")}  |  Knockback {n["knockbackDistance"]}  |  Range {n["range"]}  |  {n["arc"]} degree arc  |  Cooldown {n.Cooldown()}s"),
                    A<DoveStrike>("E", "Dove Strike", n => $"Your circling doves dive at your enemies, damaging and rooting them. If your tether holds enemies, one dove homes in on each of them and cannot miss. Otherwise it is a skillshot: one dove flies straight along your aim and strikes the first enemy in its path. {n.Const(HospitallerDoves.Count).WordUp} charges, one per dove; the doves around your head show how many are left. A target rooted by a dove can't be rooted by another for a few seconds, but later dives still hit.",
                        n => $"Damage {n.Damage("damage")}  |  Root {n["rootSeconds"]}s (once per {n["rootLockout"]}s per target)  |  Range {n["range"]}  |  {n.Const(HospitallerDoves.Count)} charges, {n.Recharge("rechargeTime")}s recharge each  |  +{n["energyPerHit"]} energy per hit"),
                    A<MartyrsGrace>("Space", "Martyr's Grace", "Counter: the hit is negated. You and every ally near you are healed, and the attacker is struck and silenced.",
                        n => $"Heal {n.Heal("heal")}  |  Radius {n["healRadius"]}  |  Damage {n.Damage("smiteDamage")}  |  Silence {n["silenceSeconds"]}s  |  Cooldown {n.Cooldown()}s  |  Guard {n["duration"]}s"),
                    A<Absolution>("R", "Absolution", "Raise the icon and a wave of light washes over you and every ally near you, stripping off every stun, root, silence, panic, slow, petrify, bleed, burn, poison and mark, and lifting any healing cut or extra damage taken. Instant. Like any ability, it can't be cast while you yourself are stunned or silenced.",
                        n => $"Radius {n["radius"]}  |  Cooldown {n.Cooldown()}s"),
                    A<Martyrdom>("F", "Martyrdom", n => $"Costs a full energy bar. Holy fire gathers around you (rooted), then for {n["duration"]}s every ally near you is bound to you by a burning thread: {n["shareFraction"].Percent.Say(0.5f, "half", "{0}")} of every hit they take is dealt to you instead, and you take {n["damageReduction"].Percent} less damage. Shared damage can't kill you. When it ends, the pain you bore bursts out as a ring of holy fire that burns and pushes back nearby enemies; the more you absorbed, the harder it hits. Stuns, silence, panic and knockback during the gathering interrupt it; C cancels.",
                        n => $"Lasts {n["duration"]}s  |  Bind radius {n["linkRadius"]}  |  Share {n["shareFraction"].Percent}  |  -{n["damageReduction"].Percent} damage taken  |  Burst {n.Damage("burstBaseDamage")} + {n.Damage("burstPerAbsorbed").Percent} of absorbed (max {n.Damage("burstMaxDamage")}), radius {n["burstRadius"]}  |  Costs {n["energyCost"]} energy", ultimate: true),
                    EX<SanctifiedTether>("Shift+LMB", "Penance", "Tether an enemy with a darker beam of judgement. While it holds, they receive less healing and take more damage from everyone, so your team knows who to kill. Uses a tether charge. Shift+click on an ally is an ordinary tether and costs nothing.",
                        n => $"-{n["penanceHealCut"].Percent} healing received  |  +{n["penanceExposed"].Percent} damage taken  |  Lasts as long as the beam ({n["duration"]}s)  |  Costs {n["exEnergyCost"]} energy",
                        siege: n => KitNumbers.Join($"Enemy {n.Basic("tickDamage")} per {n.Swing("tickInterval")}s")),
                    EX<DoveStrike>("Shift+E", "Golden Dove", "Your doves turn gold: they hit a little harder and panic their targets instead of rooting them. With two enemies tethered, both are sent running.",
                        n => $"Damage {n.Damage("exDamage")}  |  Panic {n["exPanicSeconds"]}s  |  Uses a dove charge per dove  |  Costs {n["exEnergyCost"]} energy")
                }
            },
            new CharacterInfo
            {
                name = "Mandrake", epithet = "The Shadow Assassin", prefabPath = "Net/Player_Mandrake",
                role = Role.Melee, accent = new Color(0.45f, 1f, 0.3f),
                blurb = "Drukhari stealth assassin. Vanishes into the shadows, steps between them and strikes with poisoned glimmersteel.",
                footnote = "Hold Shift in game to use EX abilities",
                passive = P("Soul Harvest", "Every poison tick or blade hit that lands on an enemy below 40% health takes time off Shadow Veil's cooldown, so you can vanish again to finish them. Your blades also hit poisoned enemies harder. Poison stacks deal damage over time; at 6 stacks the poison bursts, dealing all its remaining damage at once.",
                    "-1s Shadow Veil cooldown per hit or tick on enemies below 40%  |  Up to 3s per target  |  +10% damage to poisoned enemies  |  Poison bursts at 6 stacks"),
                abilities = new[]
                {
                    A<GlimmersteelBlade>("LMB", "Glimmersteel Blade", "Click or hold to cut in a three-strike chain: a forehand, a backhand, then a wide spinning cleave that hits harder, reaches further and poisons everything it cuts. The first two strikes come quickly; after the cleave there is a longer pause before the chain starts again. Each strike is its own attack, and a click made just before the next strike is ready is remembered. A strike thrown from Shadow Veil also briefly stuns.",
                        n => $"Damage {n.Basic("damage")} / {n.Basic("damage")} / {n.Basic("finisherDamage")} cleave  |  {n.Cooldown()}s between strikes, {n.Cooldown("finisherCooldown")}s after the cleave  |  Cleave {n["finisherArcDegrees"]} degrees, range {n["finisherRange"]}  |  +{n["finisherPoisonStacks"]} poison stack{n["finisherPoisonStacks"].S}  |  Stun {n.Const(MandrakeKit.StealthStrikeStun)}s from stealth  |  +{n["energyPerHit"]} energy per hit",
                        siege: n => KitNumbers.Join($"Poison {n.Damage("poisonDamagePerSecond")}/s per stack for {n["poisonDuration"]}s")),
                    A<BalefireBolt>("RMB", "Balefire", "Hurl a bolt of green witch-fire along your aim. The first enemy it strikes is set alight and burns over time. Land any hit of your own on them while it burns and the balefire bursts, dealing all of its remaining burn damage at once and cutting the healing they receive for a few seconds. C during the wind-up cancels it.",
                        n => $"Damage {n.Damage("boltDamage")}  |  Burn {n.Damage("burnDamagePerSecond")}/s for {n["burnDuration"]}s ({n.Damage("burnDamagePerSecond") * n["burnDuration"]} total)  |  Range {n["boltRange"]}  |  Bursts on your next hit  |  Burst: -{n.Const(Balefire.BurstHealingCut).Percent} healing received for {n.Const(Balefire.BurstHealingCutSeconds)}s  |  Cooldown {n.Cooldown()}s",
                        siege: n => KitNumbers.Join(n.IfChanged("boltRadius", x => $"Bolt radius {x}"))),
                    A<ShadowJump>("Q", "Shadow Jump", "Step into one shadow and out of another at the cursor, passing over walls. Arriving charges your blade: your next strike within a few seconds deals bonus damage. Doesn't break Shadow Veil.",
                        n => $"Range {n["range"]}  |  +{n.Basic("bonusDamage")} damage on the next strike within {n["bonusWindow"]}s  |  Cooldown {n.Cooldown()}s"),
                    A<ShadowVeil>("E", "Shadow Veil", "Melt into the shadows. Enemies can't see you at all (you and your allies see a translucent blue ghost), abilities that pick their own targets ignore you, and you move faster. Any attack breaks the veil; Shadow Jump doesn't. Enemy attacks still hit you if they happen to connect.",
                        n => $"Lasts {n["duration"]}s  |  +{n.Const(Stealthed.MoveSpeedBonus).Percent} move speed  |  Cooldown {n.Cooldown()}s"),
                    A<UmbralRiposte>("Space", "Umbral Riposte", n => $"Counter: raise a brief guard. If an enemy hits you during it, the hit is negated, you vanish into stealth and step out of the attacker's shadow, right behind them. Your next strike within {n["shadowStrikeWindow"]}s counts as a strike from stealth, even once you reappear: Shadow Rend gets its bonus damage and poison. A guard that catches nothing comes back quickly.",
                        n => $"Guard {n["guardDuration"]}s  |  Vanish {n["vanishDuration"]}s  |  Step behind within {n["stepReach"]}  |  Stealth strike within {n["shadowStrikeWindow"]}s  |  Cooldown {n.Cooldown()}s, {n.Cooldown("successCooldown")}s after a riposte"),
                    A<ShadowRend>("R", "Shadow Rend", n => $"A short, vicious cut in front of you that stuns everything it hits. Thrown from stealth (out of Shadow Veil or an Umbral Riposte) it also deals bonus damage and adds {n["stealthPoisonStacks"].Word} stacks of poison. C during the wind-up cancels it.",
                        n => $"Damage {n.Damage("damage")} ({n.Damage("damage") + n.Damage("stealthBonusDamage")} from stealth)  |  Stun {n["stunDuration"]}s  |  +{n["stealthPoisonStacks"]} poison stacks from stealth  |  Range {n["range"]}  |  Cooldown {n.Cooldown()}s",
                        siege: n => KitNumbers.Join($"Poison {n.Damage("poisonDamagePerSecond")}/s per stack for {n["poisonDuration"]}s")),
                    A<ShadowCross>("F", "Shadow Cross", n => $"Costs a full energy bar. A ghostly X is marked at the cursor; then you blink to one end of the first diagonal and tear along it in one huge slash, blink to the other diagonal and tear across it, carving an X. Everyone along either line is cut and poisoned; anyone where the lines cross is hit twice, and {CrossBurst(n)}. You are invulnerable while slashing. Stuns, silence, panic and knockback during the wind-up interrupt it; C cancels and refunds.",
                        n => $"Damage {n.Damage("damage")} per slash  |  +{n["poisonStacks"]} poison stacks per slash ({n.Damage("poisonDamagePerSecond")}/s per stack)  |  Each slash {n["slashLength"]} long, {n["slashWidth"]} either side  |  Range {n["castRange"]}  |  Costs {n["energyCost"]} energy", ultimate: true),
                    EX<ShadowVeil>("Shift+E", "Shed the Light", "Shadow Veil as normal, but as you fade you shed every slow, root, poison, burn, mark and healing cut on you and surge away faster for a moment.",
                        n => $"Haste +{n.Const(Hasted.DefaultBonus).Percent} for {n["exHasteSeconds"]}s  |  Costs {n["exEnergyCost"]} energy",
                        siege: n => KitNumbers.Join($"Veil lasts {n["duration"]}s", $"Cooldown {n.Cooldown()}s")),
                    EX<ShadowJump>("Shift+Q", "Umbral Return", n => $"Shadow Jump as normal, but you leave a shadow mark where you stood. Press Q again within {n["returnWindow"]}s to snap back to it, as long as it is still within jump range. The return doesn't break Shadow Veil or charge your blade again. C lets the mark fade.",
                        n => $"Return window {n["returnWindow"]}s  |  Range {n["range"]}  |  Costs {n["exEnergyCost"]} energy",
                        siege: n => KitNumbers.Join($"+{n.Basic("bonusDamage")} damage on the next strike within {n["bonusWindow"]}s", $"Cooldown {n.Cooldown()}s"))
                }
            },
            new CharacterInfo
            {
                name = "Bullgryn", epithet = "The Living Bulwark", prefabPath = "Net/Player_Bullgryn",
                role = Role.Melee, accent = new Color(0.95f, 0.65f, 0.1f),
                blurb = "Ogryn shield-wall. The toughest body on the field: blocks for his team, hauls enemies in and walls them off.",
                footnote = "Hold Shift in game to use EX abilities",
                passive = P("Grit", "Damage your slabshield blocks builds Grit. Every stack makes you take less damage and shortens the stuns and slows you suffer. At full Grit your next basic attack is empowered and spends every stack. Go a few seconds without blocking and the stacks fade one by one.",
                    "1 stack per 15 damage blocked, max 5  |  -4% damage taken and -8% crowd control per stack  |  Fades after 4s"),
                abilities = new[]
                {
                    A<SlabMaul>("LMB", "Slab Maul", "Click or hold to swing the maul in a wide arc in front of you. Every third swing in a row that connects also shoves. At full Grit the swing becomes a Slab Slam: much harder, and it stuns. Taking the Grenadier Gauntlet (an Armament pick after round 1) turns this into a lobbed grenade that bursts at the cursor; at full Grit it fires a wider Krak Shell that slows.",
                        n => $"Maul: Damage {n.Basic("damage")}  |  Every {n.Cooldown()}s  |  Range {n["range"]}, {n["arcDegrees"]} degrees  |  Slam +{(n["slamDamageScale"] - 1f).Percent} and {n["slamStun"]}s stun  |  Gauntlet: Damage {n.Basic("grenadeDamage")} in {n["blastRadius"]} radius  |  Range {n["minRange"]}-{n["maxRange"]}  |  Every {n.Cooldown("gauntletCooldown")}s"),
                    A<ShieldBash>("RMB", "Shield Bash", "Slam the shield's rim into everything just in front of you: it interrupts casts and channels, knocks back and slows. Can't be used while Living Wall stands. C during the wind-up cancels it.",
                        n => $"Damage {n.Damage("damage")}  |  Knockback {n["knockbackDistance"]}  |  {n["slow"].Percent} slow for {n["slowDuration"]}s  |  Range {n["range"]}, {n["arcDegrees"]} degrees  |  Cooldown {n.Cooldown()}s"),
                    A<BullCharge>("Q", "Bull Charge", "After a short wind-up, barrel forward. Nothing can stop you while you charge. The first enemy you hit is carried along; drive them into a wall (your Living Wall counts) and they are stunned, otherwise they are dropped with a brief stun.",
                        n => $"Damage {n.Damage("damage")}  |  Distance {n["distance"]}  |  Wall stun {n["wallStun"]}s, otherwise {n["dropStun"]}s  |  Cooldown {n.Cooldown()}s"),
                    A<ChainHaul>("E", "Chain Haul", "Hurl a hooked chain along your aim. The first character it reaches is dragged to you: an enemy takes a little damage and lands in front of you, an ally is pulled out of trouble. Walls stop it.",
                        n => $"Damage {n.Damage("damage")}  |  Range {n["range"]}  |  Cooldown {n.Cooldown()}s"),
                    A<Brace>("Space", "Brace", "You have no counter. Hold to raise the slabshield. Hits and projectiles from the front are blocked, stuns and slows with them; the shield also stops shots aimed at allies behind you. Area damage still gets through. You move slowly, turn slowly and can't attack. Every hit you block wears down the shield's stamina; if it runs out your guard breaks and you can't brace for a few seconds. It recovers while the shield is down.",
                        n => $"{n["arcDegrees"]} degree arc  |  {n["moveSpeedScale"].Percent} move speed  |  Stamina {n.Shield("maxStamina")} (1 per damage blocked, refills {n.Shield("regenPerSecond")}/s)  |  Guard break: {n["guardBreakLockout"]}s lockout"),
                    A<LivingWall>("R", "Living Wall", "Costs a full energy bar. Slam the slabshield into the ground: a wall that blocks movement and projectiles from both sides. Press R or right-click again (from anywhere) to shove it the way it faces: enemies in its path are pushed along, and anyone pinned against terrain is stunned. You have no shield while it stands.",
                        n => $"Wall {n["width"]} wide for {n["lifetime"]}s  |  Shove {n["shoveDistance"]}m after a {n["shoveWarning"]}s warning  |  Damage {n.Damage("shoveDamage")}  |  Pin stun {n["pinStun"]}s  |  Costs {n["energyCost"]} energy", ultimate: true),
                    EX<Brace>("Shift+Space", "Ration Break", n => $"Wolf down a ration and recover a chunk of health on the spot. No cast time. {n["rationCharges"].WordUp} charges, each recharging on its own; every use costs energy.",
                        n => $"Heals {n["healFraction"].Percent} of max health  |  Instant  |  {n["rationCharges"]} charges, {n.Recharge("rationCooldown")}s recharge each  |  Costs {n["exEnergyCost"]} energy per use")
                }
            },
            new CharacterInfo
            {
                name = "Thousand Sons Sorcerer", epithet = "The Weaver of Sands", prefabPath = "Net/Player_Sorcerer",
                role = Role.Support, accent = new Color(0.3f, 0.75f, 1f),
                blurb = "Sorcerer of Prospero. Lays the Curse of the Rubricae on his foes, mends allies with enchanted sand and bends time itself.",
                footnote = "Hold Shift in game to use EX abilities",
                passive = P("Echoes of Prospero", "Sands of Prospero lays the Curse of the Rubricae, an echo of the spell that turned his brothers to dust: a few seconds later it bursts for extra damage. Bolt of Change, Sinking Sands and Dust Form set it off at once. Whenever one of your curses bursts, its sand streams to the ally nearest the victim (you included) and heals them.",
                    "Curse bursts for 10 after 3.5s (refreshes, doesn't stack)  |  Each burst heals the nearest ally within 6 for 4"),
                abilities = new[]
                {
                    A<SandsOfProspero>("LMB", "Sands of Prospero", "Hold to hurl bolts of enchanted sand. Every hit lays the Curse of the Rubricae.",
                        n => $"Damage {n.Basic("damage")} (+{n.Damage("markDamage")} curse)  |  Range {n["range"]}  |  {n.Swing("windup")}s cast  |  +{n["energyPerHit"]} energy per hit",
                        siege: n => KitNumbers.Join($"Cooldown {n.Cooldown()}s", n.IfChanged("projectileRadius", x => $"Bolt radius {x}"))),
                    A<MendingSands>("RMB", "Mending Sands", "Channel a short cast, then healing dust bursts on the ground at the cursor. Every teammate inside the circle, you included, is healed. The Rejuvenate upgrade also leaves a second, delayed heal on them.",
                        n => $"Heal {n.Heal("heal")}  |  Radius {n["radius"]}  |  Range {n["range"]}  |  {n.Const(MendingSands.MaxCharges)} charges, {n.Recharge("rechargeTime")}s recharge each  |  Rejuvenate: +{n.Heal("mendHeal")} after {n["mendSeconds"]}s"),
                    A<DustForm>("Space", "Dust Form", "Come apart into sand and pour to the cursor, through walls and characters, untouchable on the way. Teammates you pass through are healed (and a Rejuvenate heal on them lands at once); enemies you pass through have their curse set off.",
                        n => $"Range {n["range"]}  |  {n["minTravelTime"]}-{n["maxTravelTime"]}s travel  |  Ally heal {n.Heal("allyHeal")}  |  Cooldown {n.Cooldown()}s"),
                    A<KineShield>("Q", "Kine Shield", "Hold a half-circle of telekinetic force in front of you. Attacks and projectiles from the front are negated and melee attackers are hurled back. The first bolt it stops is caught: press Q again to fling it back along your aim.",
                        n => $"Lasts {n["shieldDuration"]}s  |  {n["arcDegrees"]} degree arc  |  Throw within {n["recastWindow"]}s  |  Cooldown {n.Cooldown()}s"),
                    A<SinkingSands>("E", "Sinking Sands", n => $"Lob an hourglass in a slow, high arc to the cursor. It shatters for area damage and the ground swallows everyone inside: they stop dead and the snare wears off over {n["snareSeconds"].Say(1f, "a second", "{0} seconds")}. Sets off the Curse of the Rubricae at once.",
                        n => $"Damage {n.Damage("damage")}  |  Radius {n["radius"]}  |  Range {n["minRange"]}-{n["maxRange"]}  |  {n["flightTime"]}s flight  |  Cooldown {n.Cooldown()}s"),
                    A<DustglassTouch>("R", "Dustglass Touch", n => $"Sweep your staff in front of you: enemies are hurled back and, {n["petrifyDelay"].Say(1f, "a second", "{0} seconds")} later, encased in dust-glass. They can't move or act until the shell is broken or the effect ends.",
                        n => $"Damage {n.Damage("damage")}  |  Knockback {n["knockback"]}  |  Encased after {n["petrifyDelay"]}s for {n["petrifySeconds"]}s  |  Shell {n["petrifyShield"]}  |  Range {n["range"]}, {n["arcDegrees"]} degrees  |  Cooldown {n.Cooldown()}s"),
                    A<WeaverOfFates>("F", "Weaver of Fates", "Costs a full energy bar. Pull the teammate nearest the cursor (or yourself) out of time. They vanish, untouchable, and their cooldowns are cut; then they step back in wherever they are aiming, stunning every enemy around the spot.",
                        n => $"Gone for {n["slipSeconds"]}s  |  -{n["cooldownCut"].Percent} cooldowns  |  Cast range {n["castRange"]}  |  Return within {n["returnRange"]}, over walls  |  Stun {n["arrivalStun"]}s in {n["arrivalRadius"]} radius  |  Costs {n["energyCost"]} energy", ultimate: true),
                    EX<SandsOfProspero>("Shift+LMB", "Bolt of Change", "A faster, longer bolt that hits harder, knocks back and sets off the Curse of the Rubricae at once.",
                        n => $"Damage {n.Basic("exDamage")}  |  Range {n["exRange"]}  |  Knockback {n["exKnockback"]}  |  Cooldown {n.Swing("exCooldown")}s  |  Costs {n["exEnergyCost"]} energy",
                        siege: n => KitNumbers.Join($"Curse {n.Damage("markDamage")}")),
                    EX<KineShield>("Shift+Q", "Warp Rift", "Instead of the shield, tear open a rift at the cursor: enemies inside are slowed and enemy projectiles that enter are turned back.",
                        n => $"Radius {n["riftRadius"]}  |  Lasts {n["riftDuration"]}s  |  {n["riftSlow"].Percent} slow  |  Range {n["riftRange"]}  |  Costs {n["exEnergyCost"]} energy",
                        siege: n => KitNumbers.Join($"Cooldown {n.Cooldown()}s"))
                }
            },
            new CharacterInfo
            {
                name = "Sanguinary Guard", epithet = "The Blood Chalice", prefabPath = "Net/Player_SanguinaryGuard",
                role = Role.Support, accent = new Color(0.9f, 0.12f, 0.12f),
                blurb = "Blood Angels battle-medic. Bleeds himself to heal his brothers, then cuts the health back out of the enemy; when the chalice brims, he spins through their line in a storm of blood.",
                footnote = "Hold Shift in game to use EX abilities",
                passive = P("Vitae", "Healing you give your teammates fills the Blood Chalice, and fills it half again as fast while an enemy is right beside you. The health you pay for your abilities fills it too, and a blow you parry fills it to the brim at once. Damage only does in two ways: health you lose to an enemy right beside you (at half rate), and your hits under Red Thirst. Full, your next Power Sword swing is the Exsanguinating Arc: a full spin slash that cuts everything around you, draws most of the damage back into you as health, pays back half the health you have spent since your last Arc, heals every teammate near you for part of it. Land Crimson Rush first and the stunned enemy can't escape the spin, or swing straight out of a Jump Pack landing and the Arc comes out almost at once. An Arc that cuts nobody gives back most of the chalice. While the chalice is full your blade blazes. Stop healing for a few seconds and it drains.",
                    "1 Vitae per point healed (x1.5 with an enemy within 3), 1 per point of health paid, a parry fills it completely, 0.5 per point of health lost to enemies within 4  |  Full at 100  |  Arc: 28 damage all around, radius 3.3, 30% slow, heals you 80% of each hit (22 per enemy) plus half the health you paid since your last Arc, allies within 6 healed 40% of each hit  |  Wind-up 0.1s within 1s of a Jump Pack landing  |  A missed Arc refunds 60% of the chalice  |  Drains 4/s after 5s"),
                abilities = new[]
                {
                    P("Red Thirst", "The curse in your blood. At 20% health or less the thirst takes you: your eyes, blade and wing tips burn red, you move and swing faster, and your Jump Pack slam hits much harder. Your Power Sword cuts and Crimson Rush also fill the chalice with the damage they deal, so you can fight your way to an Exsanguinating Arc. Your lifesteal is unchanged. It lifts as soon as you climb back above 20%. Your own health costs can push you into it, but while it has you Blood Transfusion and Chalice Offering are locked.",
                        "At 20% health or less  |  +20% move speed  |  +30% attack speed  |  Jump Pack slam +50% damage (18)  |  2 Vitae per point of damage from Power Sword and Crimson Rush"),
                    A<Chainsword>("LMB", "Power Sword", "Click or hold to cut in alternating arcs in front of you with your crackling power sword. Plain cuts don't heal: your blood comes back on the Exsanguinating Arc.",
                        n => $"Damage {n.Basic("damage")}  |  Every {n.Cooldown()}s  |  Range {n["range"]}, {n["arcDegrees"]} degrees",
                        siege: n => KitNumbers.Join($"Exsanguinating Arc: Damage {n.Basic("arcDamage")}, radius {n["arcRange"]}, heals you {n.Heal("arcDamage") * n["arcLifesteal"]} per enemy hit and allies within {n["arcHealRadius"]} for {n.Heal("arcDamage") * n["arcHealShare"]}")),
                    A<BloodTransfusion>("RMB", "Blood Transfusion", "Draw your arm back as blood wells in your palm (a short wind-up with your aim marked on the ground; C cancels it), then hurl the bolt along that aim: the first teammate it touches is healed for more than you paid. Enemies in the way soak it up: they take a token hit their counter can catch and bleed for a few seconds, but the heal is lost; the bolt leaves along your aim, then curves in toward whoever is nearest its path, so a near miss still lands, but a wide one is blood wasted: lead your allies and throw around the melee. A bolt that lands, on a teammate or a blocking enemy, shields you for a few seconds: throw one, then dive. The health you spend fills the chalice and is won back by the Exsanguinating Arc's lifesteal. Locked while Red Thirst has you; otherwise usable at any health.",
                        n => $"Wind-up {n["windup"]}s  |  Costs {n["cost"]} health (paid on throw)  |  Heals {n.Heal("heal")}  |  Blocking enemy bleeds {n.Damage("bleedPerSecond")}/s for {n["bleedSeconds"]}s  |  Landed bolt shields you for {n.Shield("selfShield")} for {n["selfShieldSeconds"]}s (doesn't stack)  |  Curves in on anyone within {n["homingRadius"]} of its path  |  Range {n["range"]}  |  Cooldown {n.Cooldown()}s"),
                    A<JumpPackDescent>("Q", "Jump Pack", "Plant your feet while the twin engines spool up, then launch high into the air toward the cursor on blue flame, over walls and cover, and slam down. Nothing can hit you while you're in the air. Enemies around the impact take damage and are slowed, and the ground cracks. You land braced, taking less damage for a moment, so it doubles as your escape. C during the spool-up cancels it.",
                        n => $"Spool-up {n["spoolDuration"]}s  |  Range {n["range"]}  |  {n["flightDuration"]}s in the air (invulnerable)  |  Damage {n.Damage("damage")} in {n["landingRadius"]} radius  |  {n["slow"].Percent} slow for {n["slowDuration"]}s  |  You take {n["landingArmor"].Percent} less damage for {n["landingArmorSeconds"]}s after landing  |  Cooldown {n.Cooldown()}s"),
                    A<ChaliceOffering>("E", "Chalice Offering", "Fill the chalice from your own veins and raise it: every teammate around you is healed (not you). The heal is stronger for each enemy close to you. Locked while Red Thirst has you; otherwise usable at any health.",
                        n => $"Costs {n["cost"]} health  |  Heal {n.Heal("heal")} (+{n["bonusPerEnemy"].Percent} per enemy within {n["bonusRadius"]}, up to +{(n["bonusPerEnemy"] * n["maxBonusEnemies"]).Percent})  |  Radius {n["radius"]}  |  {n.Const(ChaliceOffering.MaxCharges)} charges, {n.Recharge("rechargeTime")}s recharge each",
                        siege: n => KitNumbers.Join($"Damage {n.Damage("cutDamage")} to enemies")),
                    A<SanguineParry>("Space", "Sanguine Parry", "Your counter. The hit is negated and your chalice fills to the brim, so your next swing is the Exsanguinating Arc: retaliate yourself. Your next Chalice Offering charge also comes back sooner. The parry heals no one itself: the Arc does.",
                        n => $"Fills Vitae  |  Next Chalice charge {n["chaliceRefund"].Percent} sooner",
                        siege: n => KitNumbers.Join($"Guard {n["duration"]}s", $"+{n["energyGain"]} energy", $"Cooldown {n.Cooldown()}s")),
                    A<CrimsonRush>("R", "Crimson Rush", "After a short wind-up with a lane marked on the ground, the jump pack hurls you forward. The first enemy you reach stops you: a slash that stuns them. Only that one enemy is hit. With a full chalice, the stun is your window to land the Exsanguinating Arc on them. C during the wind-up cancels it.",
                        n => $"Damage {n.Damage("damage")}  |  Stun {n["stun"]}s  |  Dash {n["distance"]}  |  Cooldown {n.Cooldown()}s"),
                    A<WingsOfTheAngel>("F", "Wings of the Angel", n => $"Costs a full energy bar. Your wings spread and blaze gold; then you leap to the cursor (untouchable in the air) and crash down. Teammates in the ring are healed, enemies take damage and are pushed back. For {n["ascendDuration"]} seconds every Power Sword swing is an Exsanguinating Arc, and each one that lands brings your next Chalice Offering charge back sooner. C during the gather cancels and refunds.",
                        n => $"Heal {n.Heal("allyHeal")} / Damage {n.Damage("damage")} in {n["radius"]} radius  |  Range {n["range"]}  |  Invulnerable in flight  |  Arcs for {n["ascendDuration"]}s, every {n.Of<Chainsword>().Cooldown("ascendedCooldown")}s (each landed: next Chalice charge {n.Of<Chainsword>()["ascendedChaliceRefund"].Percent} sooner)  |  Costs {n["energyCost"]} energy", ultimate: true),
                    EX<ChaliceOffering>("Shift+E", "Chalice of Wrath", "Drink from the chalice instead of pouring it: every enemy around you is drained, harder the fuller your chalice (it spends no Vitae), and each one you hit heals you for most of the damage. Costs no health. A dark ring marks its reach as you raise the cup, and blood bursts across the ground when it lands. Casts even with no one in reach: a miss wastes the charge and energy.",
                        n => $"Damage {n.Damage("exMinDamage")} (empty chalice) to {n.Damage("exDamage")} (full) to enemies within {n["exRadius"]}  |  Heals you {n.HealShare("exLifesteal")} of each hit  |  Uses a charge  |  Costs {n["exEnergyCost"]} energy",
                        siege: n => KitNumbers.Join($"{n.Const(ChaliceOffering.MaxCharges)} charges, {n.Recharge("rechargeTime")}s recharge each")),
                    EX<CrimsonRush>("Shift+R", "Blade Hurl", "Wind back and hurl your sword along your aim. It spins through the air and the first enemy it hits takes damage and is stunned; then it flies back to your hand. Until it returns you are disarmed: no Power Sword and no Exsanguinating Arc. You can still heal, counter, Jump Pack and use the chalice. A miss leaves you empty-handed for a moment.",
                        n => $"Damage {n.Damage("exDamage")}  |  Stun {n["exStun"]}s  |  Range {n["exRange"]}  |  Wind-up {n["exWindup"]}s  |  Sword back ~{n["exReturnTime"]}s after it lands  |  Shares Crimson Rush's {n.Cooldown()}s cooldown  |  Costs {n["exEnergyCost"]} energy")
                }
            },
            new CharacterInfo
            {
                name = "Ork Nob", epithet = "Da Biggest Boy", prefabPath = "Net/Player_OrkNob",
                role = Role.Melee, accent = new Color(0.45f, 0.85f, 0.2f),
                blurb = "Ork brawler. Less of a wall than the Bullgryn, more of a fist: he wades in, trades blows, and the more he hits, the less the hits coming back hurt.",
                footnote = "Hold Shift in game to use EX abilities",
                passive = P("'Ard as Nails", "Part of every hit you take doesn't land at once: it goes into a Pain pool (the red bar over your health) and ticks into you over the next few seconds; every new hit restarts the clock. Damage you deal with anything shakes Pain off the pool, and Pain you shake off is never taken. Keep hitting and you shrug it off; get kited and it all lands. It isn't healing.",
                    "20% of damage taken is deferred over 3s  |  Shake off 60% of the damage you deal (100% during WAAAGH!)"),
                abilities = new[]
                {
                    A<BigChoppa>("LMB", "Big Choppa", n => $"Click or hold to cleave in front of you, forehand then backhand. The choppa charges up by itself over time, swinging or not. When it glows, your next swing is a Krump: a slower overhead slam that hits much harder, silences and leaves them Krumped: for a moment your Big Choppa hits on them deal extra damage and heal you. Hold the charge as long as you like: haul someone in with the Klaw, then Krump them. A Krump that hits nobody loses {n["missedCharge"].Percent.Say(0.5f, "half", "{0} of")} the charge.",
                        n => $"Damage {n.Basic("damage")}  |  Every {n.Cooldown()}s  |  Range {n["range"]}, {n["arcDegrees"]} degrees  |  Krump: Damage {n.Basic("krumpDamage")}, {n["krumpSilence"]}s silence, range {n["krumpRange"]}, {n["krumpArcDegrees"]} degrees  |  Krumped for {n["krumpedSeconds"]}s: your swings deal +{n.Basic("krumpedBonusDamage")} damage and heal {n.Heal("krumpedHeal")}  |  Charges in {n["chargeSeconds"]}s"),
                    A<KustomShoota>("RMB", "Kustom Shoota", "Spray a burst of dakka along your aim while you keep lumbering forward, slowed. The slugs scatter: up close most of them land, at range most of them miss.",
                        n => $"{n["bullets"]} slugs x {n.Damage("damage")} damage over {n["channelDuration"]}s  |  {n["spreadDegrees"]} degree cone  |  Range {n["range"]}  |  {n["moveSpeedScale"].Percent} move speed while firing  |  Cooldown {n.Cooldown()}s"),
                    A<ItMe>("Space", "'It Me!", "Your counter: throw your arms wide and dare them to have a go. The first hit you take is negated, your choppa charges up on the spot so your next swing is a Krump, and your gun is ready again. If they hit you from up close, they're stopped dead for a moment.",
                        n => $"Guard {n["duration"]}s  |  Fills the Krump charge  |  Resets your gun  |  Attackers within {n["snareRange"]}: full stop, wearing off over {n["snareSeconds"]}s  |  Cooldown {n.Cooldown()}s",
                        siege: n => KitNumbers.Join($"+{n["energyGain"]} energy")),
                    A<KlawGrab>("Q", "Klaw Grab", n => $"Fire your power klaw out on its chain along your aim. The first enemy it reaches is reeled in to you, badly slowed; they can still act. It passes through allies and walls stop it. You can move throughout, but can't use other abilities while the klaw is out. A miss puts it on {n["missCooldownScale"].Percent.Say(0.5f, "half", "{0} of")} its cooldown. C during the wind-up cancels it.",
                        n => $"Damage {n.Damage("grabDamage")}  |  Range {n["range"]}  |  {n["snare"].Percent} slow, wearing off {n["snareSeconds"]}s after they arrive  |  Cooldown {n.Cooldown()}s"),
                    A<Stikkbomb>("E", "Stikkbomb", "Lob a stick grenade to the cursor. It arcs over walls and bursts, hurting everyone inside and shoving them outward.",
                        n => $"Damage {n.Damage("damage")}  |  Radius {n["radius"]}  |  Range {n["minRange"]}-{n["maxRange"]}  |  {n["flightTime"]}s flight  |  Cooldown {n.Cooldown()}s"),
                    A<ErWeGo>("R", "'Ere We Go!", "Break into a sprint, steering as normal. The first enemy you run into is bowled over: knocked aside and briefly stunned. You aren't invulnerable while sprinting.",
                        n => $"+{n["speedBonus"].Percent} move speed for {n["duration"]}s  |  Bowl: Damage {n.Damage("bowlDamage")}, knocked {n["bowlDistance"]} aside, {n["bowlStun"]}s stun  |  Cooldown {n.Cooldown()}s"),
                    A<Waaagh>("F", "WAAAGH!", n => $"Costs a full energy bar. Roar (nothing can stop you while you do): for a few seconds you swing faster, every {n.Of<BigChoppa>()["waaaghKrumpEvery"].Ordinal} swing is a free Krump (damage only; your charge is kept), you move faster, and you shake off Pain at the full value of the damage you deal.",
                        n => $"Lasts {n["duration"]}s  |  +{n["attackSpeedBonus"].Percent} attack speed  |  Free Krump (Damage {n.Of<BigChoppa>().Basic("waaaghKrumpDamage")}) every {n.Of<BigChoppa>()["waaaghKrumpEvery"].Nth} swing  |  +{n["moveSpeedBonus"].Percent} move speed  |  Costs {n["energyCost"]} energy", ultimate: true),
                    EX<KlawGrab>("Shift+Q", "Klaw Krush", "Klaw Grab, but you keep hold of them: stunned while they're reeled in and held, then crushed. A miss gives the energy back.",
                        n => $"Damage {n.Damage("grabDamage")} + {n.Damage("krushDamage")}  |  Hold {n["krushHold"]}s  |  Costs {n["exEnergyCost"]} energy",
                        siege: n => KitNumbers.Join($"Range {n["range"]}", $"Cooldown {n.Cooldown()}s")),
                    EX<Stikkbomb>("Shift+E", "Stikkbomb Bundle", n => $"{n["exCount"].WordUp} stikkbombs in a short line along your aim, landing one after another.",
                        n => $"{n["exCount"]} x Damage {n.Damage("exDamage")}  |  {n["exSpacing"]} apart, {n["exDelay"]}s apart  |  Costs {n["exEnergyCost"]} energy",
                        siege: n => KitNumbers.Join($"Radius {n["radius"]}", $"Cooldown {n.Cooldown()}s"))
                },
                talentAbilities = new[]
                {
                    A<KustomShoota>("RMB", "Burna", n => $"Sweep a short cone of flame with your aim while you keep moving, slowed. It hits every enemy inside. An enemy who spends {n["burnaExposure"].Say(1f, "a full second", "{0} seconds")} in the flames is set on fire.",
                        n => $"{n.Damage("burnaDamage")} damage over {n["burnaDuration"]}s  |  {n["burnaArcDegrees"]} degree cone  |  Range {n["burnaRange"]}  |  Burning: {n.Damage("burnaBurnPerSecond")} damage a second for {n["burnaBurnSeconds"]}s after {n["burnaExposure"]}s in the flames  |  {n["burnaMoveSpeedScale"].Percent} move speed while firing  |  Cooldown {n.Cooldown("burnaCooldown")}s"),
                    A<KustomShoota>("RMB", "Rokkit Launcha", n => $"After a short wind-up, fire a slow rocket along your aim. It bursts on the first enemy or wall it touches, or at the end of its range, and does {n["rokkitShieldBreak"].Say(2f, "double", "{0} times the")} damage to shields. C during the wind-up cancels it.",
                        n => $"Damage {n.Damage("rokkitDamage")}  |  Radius {n["rokkitRadius"]}  |  Range {n["rokkitRange"]}  |  {n["rokkitWindup"]}s wind-up  |  {n["rokkitShieldBreak"]}x damage to shields  |  Cooldown {n.Cooldown("rokkitCooldown")}s")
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

        static AbilityInfo EX<T>(string key, string name, KitText description, KitText stats, KitText siege = null) where T : Ability
            => new AbilityInfo { key = key, name = name, ability = typeof(T), descriptionText = description, statsText = stats, siegeText = siege, ex = true };

        static AbilityInfo EX<T>(string key, string name, string description, KitText stats, KitText siege = null) where T : Ability
            => EX<T>(key, name, n => description, stats, siege);

        // --- Numbers that take more than one field ---

        // The Transuranic Shot at a given charge, as TransuranicShot fires it.
        static KitNumbers.Number ShotDamage(KitNumbers n, KitNumbers.Number charge)
        {
            KitNumbers shot = n.Of<TransuranicShot>();
            return shot.Damage("minDamage") + (shot.Damage("maxDamage") - shot.Damage("minDamage")) * charge;
        }

        static KitNumbers.Number ShotRoot(KitNumbers n, KitNumbers.Number charge)
        {
            KitNumbers shot = n.Of<TransuranicShot>();
            return shot["minRoot"] + (shot["maxRoot"] - shot["minRoot"]) * charge;
        }

        // Both slashes of the Shadow Cross poison. With enough stacks of their own they burst whoever stands in the middle.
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
        // Stats/talents key for a roster entry, taken from its prefab ("Net/Player_GreyKnight" -> "GreyKnight").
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

                HideExtraGear(model);

                Bounds b = Measure(model);
                focus[i] = new Vector3(0f, b.center.y - StageOrigin.y, 0f);
                float radius = Mathf.Max(b.extents.y, b.extents.x * 0.9f, 0.5f);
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

        // The Berserker mesh carries every weapon, each on its own bone; in-game BerserkerWeaponVisual hides the ones
        // not wielded. Here only the starting dual chainaxes should show.
        // Likewise the Grey Knight mesh carries every order's gear and every weapon; show only the starting kit
        // (halberd + bolter), not the Purifier/Paladin helms and pauldrons or the unlocked weapons.
        public static void HideExtraGear(GameObject model)
        {
            foreach (Transform t in model.GetComponentsInChildren<Transform>(true))
                switch (t.name)
                {
                    case "Heavy_Chainaxe": case "Eviscerator":
                    case "Helm_White": case "Pauldron_White_L": case "Pauldron_White_R":
                    case "Helm_Gold": case "Pauldron_Gold_L": case "Pauldron_Gold_R":
                    case "Daemonhammer": case "Psycannon":
                        t.localScale = Vector3.zero;
                        break;
                }
        }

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
            cam.transform.position = headPos + new Vector3(0f, 0.04f, 1.9f);
            cam.transform.LookAt(headPos + new Vector3(0f, 0.02f, 0f));
            cam.Render();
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
