using UnityEngine;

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
            public string key, name, description, stats;
            public bool ultimate, ex, passive;
            public Texture2D icon;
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
        }

        public static readonly CharacterInfo[] Roster =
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
                    A("LMB", "Vigil Bolt", "Hold to fire bolts of ghostlight along your aim. Each hit builds energy.",
                        "Damage 11  |  Cooldown 0.85s  |  Range 14  |  +8 energy per hit"),
                    A("RMB", "Dusk Lance", "You focus for a moment while a crackling line tracks your cursor, then a lance of ghostlight fires along it, piercing every enemy in its path until it hits a wall. C during the focus cancels it and refunds the cooldown.",
                        "Damage 24  |  Cooldown 4s  |  Range 16  |  0.35s focus  |  +10 energy per hit"),
                    A("Q", "Vigil Arc", "Hold to sweep your sword across a wide frontal arc. The damage lands when the wind-up ends; C during the wind-up cancels it.",
                        "Damage 20  |  Cooldown 0.9s  |  Range 2.5  |  120 degree arc  |  +8 energy per hit"),
                    A("E", "Veilstep", "Vanish and reappear at the cursor (stopping short of walls) in a crack of ghostlight that damages every enemy around where you land.",
                        "Damage 12  |  Range 8  |  Radius 2.5  |  Cooldown 10s  |  +8 energy per hit"),
                    A("Space", "Mirror Guard", "Raise a shield of ghostlight. A hit it catches is negated and answered with a sword riposte. Afterwards, left-clicking teleports you to the aimed point and empowers your next Vigil Arc.",
                        "Riposte 15  |  Cooldown 4s  |  Guard 1.2s  |  Teleport range 9  |  Window 2.5s"),
                    A("R", "Twilight Seal", "Inscribe a warding sigil at the cursor. A ground telegraph fills for 0.6s, then it detonates, damaging and rooting every enemy inside. C cancels and refunds.",
                        "Damage 10  |  Cooldown 14s  |  Range 10  |  Radius 3  |  Root 1.25s"),
                    A("F", "Nightfall", "Costs a full energy bar. Channel for a moment while a telegraph fills, then release an expanding ring of ghostlight that damages, knocks back and silences everything it sweeps over. C during the channel cancels and refunds.",
                        "Damage 38  |  Radius 7  |  Knockback 4  |  Silence 1.5s  |  Costs 100 energy", true),
                    EX("Shift+R", "Mirror Dome", "Instead of a detonating sigil, a mirror dome rises at once at the cursor. Enemy projectiles are reflected and enemies inside are slowed.",
                        "Radius 4  |  Lasts 6s  |  50% slow  |  Costs 35 energy")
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
                    A("LMB", "Twin Fangs", "Hold to hack with the twin axes, left and right in turn. C during the wind-up cancels a chop. After a counter, the next chop hits twice as hard and reaches further.",
                        "Damage 13  |  Cooldown 0.75s  |  Range 2.4  |  100 degree arc  |  +8 energy per hit"),
                    A("RMB", "Hunting Axe", "Hurl a spinning axe along your aim. The first enemy it hits takes damage and starts bleeding. Walls stop it. C before the throw leaves your hand cancels it.",
                        "Damage 12  |  Bleed 3.5/s for 5s  |  Cooldown 6s  |  Range 12  |  +8 energy per hit"),
                    A("Q", "Wolf Rush", "Charge forward along your aim with both axes dragged back, then whip them through a wide frontal arc as the dash ends. C during the dash cancels the sweep.",
                        "Damage 18  |  Cooldown 10s  |  Dash 6  |  170 degree arc  |  +10 energy per hit"),
                    A("E", "Tendon Cut", "A low, crippling chop in front of you. Anything hit takes damage, is slowed and bleeds a trail as it goes. C during the wind-up cancels it.",
                        "Damage 8  |  Cooldown 7s  |  Range 2.6  |  30% slow for 2.5s  |  +8 energy per hit"),
                    A("Space", "Savage Reversal", "Counter: the hit is negated and answered with a savage axe burst that damages the attacker and heals you. It also resets Wolf Rush and empowers your next chop.",
                        "Damage 18  |  Heal 10% of max health  |  Cooldown 4s  |  Guard 1.2s  |  Burst radius 2.2"),
                    A("R", "Silencing Howl", "Unleash a howl that breaks spells. After a short wind-up a cone of fury rolls out in front of you: every enemy in it takes a little damage, has whatever they are casting cut off, and is silenced. Shut off their escape, then run them down. C during the wind-up cancels it.",
                        "Damage 6  |  Silence 1.25s  |  Cooldown 12s  |  Range 5  |  60 degree cone  |  +8 energy per hit"),
                    A("F", "Cinder Charge", "Costs a full energy bar. You roar and brace, rooted, while a lane telegraph builds, then charge a long way forward tearing a burning fissure behind you. Everything you pass through is damaged, stunned and bleeding. C during the wind-up cancels and refunds.",
                        "Damage 38  |  Stun 1.5s  |  Charge 14  |  Bleed 3.5/s for 5s  |  Costs 100 energy", true),
                    EX("Shift+Q", "Blade Tempest", "Spin on the spot with both axes out, shredding everything around you. Damage ticks three times during the spin. C ends it early.",
                        "Damage 11 x 3 ticks  |  Range 3  |  Cooldown 5s  |  Costs 35 energy"),
                    EX("Shift+E", "Wolfheart", "Instead of the chop, you become Enraged: immune to crowd control, with 20% faster attacks and 10% faster movement.",
                        "Lasts 6s  |  +20% attack speed  |  +10% move speed  |  Costs 35 energy")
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
                    A("LMB", "Venom Psalm", "Hold to hurl venom along your aim. Each hit adds a stack of Festering that deals damage over time. Keep landing hits to build the rot before the stacks expire after 3.25s.",
                        "Damage 6 + 2.5/s per stack  |  Cooldown 0.9s  |  Range 13  |  +6 energy per hit"),
                    A("RMB", "Summon Knellfly", "Send a Knellfly along your aim. It clings to the first character it reaches, healing an ally or feeding on an enemy. Its first bite adds one stack of Festering. Walls stop it.",
                        "Enemy 7/s  |  Ally heal 7/s  |  Lasts 4s  |  Cooldown 6s  |  Range 13"),
                    A("Q", "Rot Vial", "Throw a vial to the cursor. It shatters on landing, damaging nearby enemies and adding two stacks of Festering. The splash refreshes all their stacks and keeps them active longer.",
                        "Damage 8  |  +2 Festering stacks  |  Stacks last 3s longer  |  Radius 2.5  |  Range 10  |  Cooldown 9s"),
                    A("E", "Merciful Incense", "Swing the censer to fill the ground around the cursor with amber incense. The cloud heals you and nearby allies while poisoning enemies at half strength. Press C during the wind-up to cancel.",
                        "Heal 10/s  |  Enemy damage 5.5/s  |  Cooldown 7s  |  Range 10  |  Radius 3  |  Lasts 5s"),
                    A("Space", "Hollow Flight", "Take the form of a Knellfly and fly straight toward the cursor. You are invulnerable in flight and can cross walls. Press C to land early.",
                        "Cooldown 8s  |  Range 9  |  Invulnerable while flying"),
                    A("R", "Dread Toll", "Launch a swollen Knellfly. On contact or at maximum range, it bursts and sends nearby enemies fleeing in panic. A solid hit breaks panic. Festering continues to tick. Press C during the wind-up to cancel.",
                        "Damage 12  |  Panic 1.25s  |  Radius 3.5  |  Range 13  |  Cooldown 15s"),
                    A("F", "Amber Reliquary", "Spend a full energy bar to shield the ally nearest the cursor, or yourself if none is close. When the amber shell breaks or expires, nearby enemies gain heavy Festering.",
                        "Shield 60  |  Lasts 8s  |  Range 14  |  Costs 100 energy", true),
                    EX("Shift+RMB", "Twin Tithes", "Your Knellfly splits as it attaches. The second fly jumps to the nearest other character within range. Each fly heals an ally or feeds on an enemy.",
                        "Split range 5  |  Same feed and tend as the fly  |  Costs 35 energy"),
                    EX("Shift+E", "Bitter Incense", "Flood the area around the cursor with bitter incense that repeatedly poisons enemies at full strength. This cloud offers no healing.",
                        "Damage 11/s  |  Cooldown 7s  |  Radius 3  |  Lasts 5s  |  Costs 35 energy")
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
                    A("LMB", "Spark Lance", "Hold to launch bolts of lightning along your aim. Each hit builds energy and deals 40% more damage to a Stormmarked target.",
                        "Damage 13 (18.2 vs Stormmarked)  |  Cooldown 0.8s  |  Range 14  |  +8 energy per hit"),
                    A("RMB", "Forked Sky", "Aim along the growing arc. After 0.8s, lightning strikes the first enemy in its path and jumps to nearby enemies, losing power each time. Every hit applies Stormmarked. Previously marked enemies take 40% more damage.",
                        "Damage 16 (22.4 vs Stormmarked, x0.7 per jump)  |  Cooldown 5s  |  Range 12  |  2 jumps  |  +6 energy per hit"),
                    A("Q", "Thunderclap", "Link your palm to every visible Stormmarked enemy in range. When the arcs snap, they strike and consume the marks. Escape range or lose the mark to avoid the hit. Press C to cancel. If no targets remain, the cooldown is refunded.",
                        "Damage 16 per Stormmarked enemy  |  Wind-up 0.5s  |  Range 12  |  Cooldown 7s  |  +8 energy per hit"),
                    A("E", "Gale Ward", "Surround yourself with a shell of wind that absorbs direct hits, area damage and damage over time. Recasting replaces the shell. Press C to drop it.",
                        "Absorbs 50  |  Lasts 5s  |  Cooldown 10s"),
                    A("Space", "Flashstep", "Blink toward the cursor, crossing walls but never landing inside one. Blue fire burns enemies at your destination. This is your escape and you have no counter.",
                        "Cooldown 6s  |  Range 8  |  Fire 12/s  |  Radius 2.2  |  Lasts 4s"),
                    A("R", "Fulminating Bind", "Wind up for 0.4s, then send a dense ball of lightning along your aim. It damages and stuns the first enemy struck. Press C during the wind-up to cancel.",
                        "Damage 5  |  Stun 1.5s  |  Cooldown 13s  |  Range 14  |  +12 energy per hit"),
                    A("F", "Tempest Ray", "Spend a full energy bar to gather power for 0.4s. Press C during the gather for a refund. Then stand planted and sweep a piercing beam of lightning with the cursor. Turning is limited. Stuns, panic, silence and knockback interrupt the beam.",
                        "Damage 8 per 0.25s  |  Channel 3s  |  Range 15  |  Costs 100 energy", true),
                    EX("Shift+R", "Cyclone Eye", "Open a vortex at the cursor. It drags enemies inward, then collapses, damaging and marking anyone left inside.",
                        "Detonation 25  |  Range 12  |  Radius 4  |  Lasts 1.8s  |  Costs 35 energy"),
                    EX("Shift+E", "Howling Gale", "Release a burst of wind that sends nearby enemies fleeing in panic. They cannot attack or cast while fleeing. Deals no damage. Unavailable with the Stormstaff.",
                        "Panic 2s  |  Radius 4.2  |  Costs 40 energy")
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
                    A("LMB", "Ghostfire Burst", "Hold to fire bursts of ghostfire from your long rifle. You can steer between rounds. Each hit builds energy.",
                        "Damage 15 (3 rounds of 5)  |  Cooldown 0.75s  |  Range 22  |  +3 energy per round"),
                    A("RMB", "Hexpiercer", "Hold to steady your rifle, then release to fire a piercing shot. A longer charge deals more damage and roots every foe in its path for longer. You stand still while aiming. Stun, silence, panic or knockback breaks the charge. Press C to cancel.",
                        "Damage 18-40  |  Root 0.5-1.5s  |  Charge 1.6s  |  Cooldown 6s  |  Range 34  |  +25 energy per hit"),
                    A("Q", "Thornstorm", "Fire a canister at the cursor. It scatters whirling iron thorns that damage and slow enemies inside the field. Press C during the wind-up to cancel.",
                        "Damage 11/s  |  35% slow  |  Cooldown 8s  |  Range 12  |  Radius 3.5  |  Lasts 4.5s"),
                    A("E", "Raven Vault", "Leap away from the cursor, clearing low obstacles and stopping short of walls. You are invulnerable in the air.",
                        "Cooldown 7s  |  Distance 7  |  Invulnerable while airborne"),
                    A("Space", "Hunter's Reprisal", "Guard against the next hit. A successful guard negates the hit, fires a half-charged Hexpiercer back at the attacker and resets Raven Vault.",
                        "Riposte shot at 50% charge  |  Cooldown 4s  |  Guard 1.2s"),
                    A("R", "Briar Trap", "Set a trap at the cursor. Only your team can see it until it snaps shut. Once armed, the first foe to step on it triggers a burst of ghostlight that damages and stuns nearby enemies. A third trap replaces the oldest. Placing traps too close together replaces the previous one.",
                        "Damage 20  |  Stun 1.25s  |  Blast radius 2.2  |  Arms in 1s  |  Lasts 25s  |  Max 2, at least 3 apart  |  Range 6  |  Cooldown 14s"),
                    A("F", "Four Knells", "Spend a full energy bar to brace your rifle and fire four piercing shots. Aim each shot with the cursor. A red line warns foes before each blast. Hits slow enemies. Stun, panic, silence or knockback interrupts the volley. Press C during the wind-up to cancel and refund.",
                        "Damage 30 x 4 shots  |  Range 60  |  20% slow for 2s  |  Costs 100 energy", true),
                    EX("Shift+Q", "Iron Hail", "Fire a cone of iron pellets that damages, knocks back and slows enemies at close range.",
                        "Damage 26  |  Range 7  |  Knockback 5  |  40% slow for 2.5s  |  +10 energy per hit  |  Costs 35 energy"),
                    EX("Shift+RMB", "Quickdraw", "Fire Hexpiercer instantly at 60% charge without planting your feet.",
                        "Costs 40 energy")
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
                    A("LMB", "Heartstring", "Fire a thread of light from your ruby. It binds the first character in its path, burning enemies or transferring part of an ally's damage to you. You can maintain two threads while moving and casting. Each breaks when it expires or its target leaves leash range. Press C to release both. A miss costs no charge.",
                        "Lasts 4s  |  2 charges, 4s recharge each  |  Enemy 3 per 0.25s  |  Ally: you take 35% of their damage  |  Range 10  |  Leash 12"),
                    A("RMB", "Dawnwell", "Place a well of light at the cursor. After a short delay it splits its healing evenly among allies inside, including you. A lone ally receives the full amount. Each of the three charges recharges separately.",
                        "Heal 36 shared  |  Delay 0.5s  |  Radius 2.2  |  Range 10  |  3 charges, 9s recharge each"),
                    A("Q", "Sunflare", "Thrust your hand forward to burn and push back every enemy in a short cone. Press C during the wind-up to cancel.",
                        "Damage 10  |  Knockback 3.5  |  Range 4  |  110 degree arc  |  Cooldown 8s"),
                    A("E", "Vesper Flight", "Send a circling dove straight ahead to damage and root the first enemy it hits. If Heartstring binds enemies, one available dove pursues each and cannot miss. Each circling dove represents a ready charge. Repeated dives deal damage during the root lockout.",
                        "Damage 8  |  Root 0.75s (once per 3s per target)  |  Range 12  |  3 charges, 8s recharge each  |  +6 energy per hit"),
                    A("Space", "Sheltering Wings", "Counter an incoming hit. Heal yourself and nearby allies, then damage and silence the attacker.",
                        "Heal 22  |  Radius 6  |  Damage 6  |  Silence 1.2s  |  Cooldown 4s  |  Guard 1.2s"),
                    A("R", "Clear Skies", "Raise your hand to cleanse yourself and nearby allies of stuns, roots, silences, panic, slows, petrification, bleeds, burns, poisons, marks, healing cuts and increased damage taken. You cannot cast while stunned or silenced.",
                        "Radius 7  |  Cooldown 16s"),
                    A("F", "Last Light", "Stand still as your ruby gathers light. Press C to cancel during the gather. Stuns, silence, panic and knockback also interrupt it. Once bound, nearby allies pass half their damage to you and you take 40% less damage. Shared wounds cannot kill you. When the bonds expire or you die, stored light erupts in a ring that damages and pushes back enemies.",
                        "Lasts 5s  |  Bind radius 10  |  Share 50%  |  -40% damage taken  |  Burst 10 + 80% of absorbed (max 60), radius 6  |  Costs 100 energy", true),
                    EX("Shift+LMB", "Ruby Verdict", "Bind an enemy with a crimson Heartstring. They receive less healing and take more damage from all sources while bound. Uses one charge. Targeting an ally instead casts a regular Heartstring without spending energy.",
                        "-40% healing received  |  +10% damage taken  |  Lasts as long as the beam (4s)  |  Costs 30 energy"),
                    EX("Shift+E", "Gilded Flight", "Send golden doves along the same paths as Vesper Flight. They hit harder and panic enemies instead of rooting them.",
                        "Damage 10  |  Panic 1.25s  |  Uses a dove charge per dove  |  Costs 35 energy")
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
                    A("LMB", "Crescent Fang", "Click or hold for a forehand slash, a backhand and a wide cleave. The cleave hits harder, reaches farther and poisons every enemy it cuts. There is a longer pause after the cleave. Click just before a strike is ready to queue it. Striking from stealth briefly stuns.",
                        "Damage 9 / 9 / 18 cleave  |  0.5s between strikes, 0.8s after the cleave  |  Cleave 200 degrees, range 3.2  |  +1 poison stack  |  Stun 0.5s from stealth  |  +7 energy per hit"),
                    A("RMB", "Wispflare", "Hurl green fire from your palm. The first enemy hit burns over time. Your next hit bursts the flames, dealing the remaining burn damage at once and cutting the healing they receive. Press C during the wind-up to cancel.",
                        "Damage 6  |  Burn 3/s for 4s (12 total)  |  Range 13  |  Bursts on your next hit  |  Burst: -30% healing received for 4s  |  Cooldown 8s"),
                    A("Q", "Hollow Step", "Slip through walls to the cursor. Your next strike deals bonus damage for a short time. Hollow Step keeps you hidden in Night Shroud.",
                        "Range 7  |  +10 damage on the next strike within 3s  |  Cooldown 9s"),
                    A("E", "Night Shroud", "Fade from enemy sight and move faster. Allies see your ghostly outline. Abilities that seek targets ignore you, but attacks can still hit you. Attacking breaks stealth. Hollow Step keeps it intact.",
                        "Lasts 5s  |  +25% move speed  |  Cooldown 12s"),
                    A("Space", "Blindside", "Block the next hit, vanish and slip behind the attacker if they are in reach. For two seconds your next strike counts as a stealth attack even if you reappear. A guard that catches nothing recovers sooner.",
                        "Guard 0.6s  |  Vanish 1s  |  Step behind within 8  |  Stealth strike within 2s  |  Cooldown 6s, 12s after a riposte"),
                    A("R", "Venom Cut", "Cut and stun enemies in a short arc. Strike from stealth or just after Blindside to deal extra damage and apply two poison stacks. Press C during the wind-up to cancel.",
                        "Damage 8 (22 from stealth)  |  Stun 1.25s  |  +2 poison stacks from stealth  |  Range 3  |  Cooldown 13s"),
                    A("F", "Crossed Fangs", "Mark an X at the cursor and dash along both cuts. Each slash poisons enemies in its path. At the crossing, both slashes land and burst any target already carrying two poison stacks. You are invulnerable while slashing. Stun, silence, panic or knockback interrupt the wind-up. Press C during it to cancel and refund the energy.",
                        "Damage 25 per slash  |  +2 poison stacks per slash (2/s per stack)  |  Each slash 9 long, 1.4 either side  |  Range 9  |  Costs 100 energy", true),
                    EX("Shift+E", "Shed Skin", "Enter Night Shroud, cleanse slows, roots, poisons, burns, marks and healing cuts, and gain a brief burst of speed.",
                        "Haste +15% for 2s  |  Costs 35 energy"),
                    EX("Shift+Q", "Echo Step", "Use Hollow Step and leave a mark at your starting point. Press Q again within three seconds to return if the mark is still in range. Returning preserves stealth and grants no second damage bonus. Press C to dismiss the mark.",
                        "Return window 3s  |  Range 7  |  Costs 35 energy")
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
                    A("LMB", "Forgehammer", "Swing your hammer in a wide arc. Every third consecutive hit shoves enemies back. At full Iron Resolve, Anvil Crash hits harder and stuns. Equip the Furnace Bombard to lob explosive shells at the cursor instead. A charged shell slows enemies in a wider area.",
                        "Hammer: Damage 16  |  Every 1s  |  Range 2.6, 110 degrees  |  Anvil Crash +60% and 0.75s stun  |  Bombard: Damage 13 in 2.2 radius  |  Range 4-11  |  Every 1.1s"),
                    A("RMB", "Horn Strike", "Slam the shield's rim into everything just in front of you: it interrupts casts and channels, knocks back and slows. Can't be used while Oathwall stands. C during the wind-up cancels it.",
                        "Damage 8  |  Knockback 2  |  30% slow for 2s  |  Range 3, 90 degrees  |  Cooldown 7s"),
                    A("Q", "Stampede", "After a short wind-up, barrel forward. Nothing can stop you while you charge. The first enemy you hit is carried along; drive them into a wall (your Oathwall counts) and they are stunned, otherwise they are dropped with a brief stun.",
                        "Damage 12  |  Distance 8  |  Wall stun 1.25s, otherwise 0.4s  |  Cooldown 9s"),
                    A("E", "Iron Hook", "Hurl a hooked chain along your aim. The first character it reaches is dragged to you: an enemy takes a little damage and lands in front of you, an ally is pulled out of trouble. Walls stop it.",
                        "Damage 6  |  Range 9  |  Cooldown 12s"),
                    A("Space", "Ox Guard", "Hold to raise your ox shield. Frontal attacks, projectiles and their disabling effects are blocked, even shots aimed at allies behind you. Area damage still gets through. You move and turn slowly and cannot attack. Blocked damage drains stamina. An empty shield breaks and locks you out briefly. Lower it to recover stamina.",
                        "140 degree arc  |  45% move speed  |  Stamina 100 (1 per damage blocked, refills 20/s)  |  Guard break: 3s lockout"),
                    A("R", "Oathwall", "Costs a full energy bar. Slam the ox shield into the ground: a wall that blocks movement and projectiles from both sides. Press R or right-click again (from anywhere) to shove it the way it faces: enemies in its path are pushed along, and anyone pinned against terrain is stunned. You have no shield while it stands.",
                        "Wall 4 wide for 6s  |  Shove 3m after a 0.25s warning  |  Damage 10  |  Pin stun 1.5s  |  Costs 100 energy", true),
                    EX("Shift+Space", "Hearth Bread", "Eat a piece of hearth bread to recover health instantly. Each use costs energy. The two charges refill independently.",
                        "Heals 15% of max health  |  Instant  |  2 charges, 15s recharge each  |  Costs 50 energy per use")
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
                    A("LMB", "Duskbolt", "Hold to fling bolts of sand from your palm. Each hit applies or refreshes the Hourglass Curse.",
                        "Damage 10 (+10 curse)  |  Range 13  |  0.4s cast  |  +7 energy per hit"),
                    A("RMB", "Dawnfall", "Raise your staff to scatter healing sand at the cursor. Everyone on your team in the circle recovers health, including you. With Rejuvenate, the sand heals them again after a delay.",
                        "Heal 12  |  Radius 2.2  |  Range 11  |  3 charges, 6s recharge each  |  Rejuvenate: +6 after 3.5s"),
                    A("Space", "Driftwind", "Dissolve into sand and fly through walls and fighters toward the cursor. You are untouchable in transit. Passing through allies heals them and triggers pending Rejuvenate heals. Passing through enemies bursts your curses on them.",
                        "Range 8  |  0.5-0.65s travel  |  Ally heal 12  |  Cooldown 10s"),
                    A("Q", "Stillglass", "Raise a curved shield that stops frontal attacks and knocks melee attackers back. The shield catches the first projectile it blocks. Press Q again to throw it along your aim.",
                        "Lasts 1.2s  |  180 degree arc  |  Throw within 4.5s  |  Cooldown 8s"),
                    A("E", "Hourglass Fall", "Lob an hourglass over obstacles to the cursor. It shatters on landing, damages enemies in the circle and bursts your curses on them. The sand stops enemies in their tracks, then releases them gradually over one second.",
                        "Damage 18  |  Radius 2.3  |  Range 2-10  |  0.95s flight  |  Cooldown 7s"),
                    A("R", "Crystal Sweep", "Sweep your staff to push enemies away. A second later, a glass shell traps them. They cannot move or act until damage breaks the shell or the spell ends.",
                        "Damage 4  |  Knockback 2.5  |  Encased after 1s for 2.7s  |  Shell 20  |  Range 3.2, 140 degrees  |  Cooldown 15s"),
                    A("F", "Stolen Hour", "Spend a full energy bar to pull the teammate nearest the cursor, or yourself, out of time. They disappear, become untouchable and recover part of their cooldowns. They return where they aim, stunning nearby enemies.",
                        "Gone for 2s  |  -25% cooldowns  |  Cast range 18  |  Return within 13, over walls  |  Stun 2s in 2.5 radius  |  Costs 100 energy", true),
                    EX("Shift+LMB", "Sunset Lance", "Fire a faster, stronger bolt that travels farther, knocks enemies back and instantly bursts your curse on the target.",
                        "Damage 18  |  Range 17  |  Knockback 2.5  |  Cooldown 0.6s  |  Costs 25 energy"),
                    EX("Shift+Q", "Backflow", "Fold time around the cursor. Enemies inside move more slowly and incoming enemy projectiles turn back.",
                        "Radius 2.6  |  Lasts 2s  |  40% slow  |  Range 9  |  Costs 25 energy")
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
                    P("Last Ember", "At 20% health or below, your eyes, blade and wings glow red. You move and attack faster, Cinderfall hits harder, and Tithe and Wingstrike charge your Heartstone on hit. Lifethread and Blood Gift are locked until you recover above 20%. Spending health can trigger Last Ember.",
                        "At 20% health or less  |  +20% move speed  |  +30% attack speed  |  Cinderfall slam +50% damage (18)  |  2 Heartstone per point of damage from Tithe and Wingstrike"),
                    A("LMB", "Tithe", "Click or hold to alternate sweeping cuts with Tithe. Only a fully charged Harvest Arc restores health.",
                        "Damage 12  |  Every 0.7s  |  Range 2.6, 100 degrees"),
                    A("RMB", "Lifethread", "Gather a drop of blood in your palm and release it along the marked line. Press C during the wind-up to cancel. The bolt curves toward nearby targets. It heals the first ally it reaches. An enemy can intercept it and bleed instead. Either hit shields you. You pay health on release, even if you miss. Locked during Last Ember.",
                        "Wind-up 0.3s  |  Costs 12 health (paid on throw)  |  Heals 22  |  Blocking enemy bleeds 3/s for 3s  |  Landed bolt shields you for 18 for 5s (doesn't stack)  |  Curves in on anyone within 2 of its path  |  Range 14  |  Cooldown 4s"),
                    A("Q", "Cinderfall", "Plant your feet as embers gather under your wings. Press C to cancel before takeoff. Leap over cover toward the cursor, invulnerable in flight. Landing shatters the ground, damaging and slowing nearby enemies and briefly reducing the damage you take.",
                        "Wind-up 0.55s  |  Range 12  |  0.7s in the air (invulnerable)  |  Damage 12 in 2.8 radius  |  40% slow for 1.5s  |  You take 30% less damage for 1.5s after landing  |  Cooldown 10s"),
                    A("E", "Blood Gift", "Spend your own health to heal nearby teammates. Each nearby enemy strengthens the gift. You cannot heal yourself this way. Locked during Last Ember.",
                        "Costs 15 health  |  Heal 20 (+50% per enemy within 5, up to +100%)  |  Radius 4  |  3 charges, 12s recharge each"),
                    A("Space", "Scarlet Oath", "Negate an incoming hit and instantly fill your Heartstone. Your next attack becomes Harvest Arc and your next Blood Gift charge returns sooner. The parry itself heals no one.",
                        "Fills Heartstone  |  Next Blood Gift charge 50% sooner"),
                    A("R", "Wingstrike", "Mark a lane, then beat your wings and dash forward. Stop at the first enemy, cutting and stunning them. Follow with Harvest Arc while they are stunned. Press C during the wind-up to cancel.",
                        "Damage 14  |  Stun 1.2s  |  Dash 6  |  Cooldown 13s"),
                    A("F", "Votive Crown", "Spend full energy to kindle a crown of light between your wings. Press C during the gather to cancel and refund. Leap to the cursor, invulnerable in flight. On impact, heal allies and damage and repel enemies in the ring. For five seconds every swing becomes Harvest Arc. Each Arc that lands hastens your next Blood Gift charge.",
                        "Heal 30 / Damage 20 in 6 radius  |  Range 9  |  Invulnerable in flight  |  Arcs for 5s, every 0.9s (each landed: next Blood Gift charge 25% sooner)  |  Costs 100 energy", true),
                    EX("Shift+E", "Reclamation", "Draw blood from all enemies in the dark ring and heal for most of the damage. A fuller Heartstone deals more damage. No health or Heartstone charge is spent. A miss still costs energy and a Blood Gift charge.",
                        "Damage 6 (empty stone) to 18 (full) to enemies within 4  |  Heals you 80% of each hit  |  Uses a charge  |  Costs 35 energy"),
                    EX("Shift+R", "Returning Edge", "Throw your weapon along your aim. It damages and stuns the first enemy it hits, then flies back. Until it returns you cannot swing or use Harvest Arc. Your other healing, movement and counter abilities remain available.",
                        "Damage 10  |  Stun 1.5s  |  Range 10  |  Wind-up 0.25s  |  Weapon back ~0.6s after it lands  |  Shares Wingstrike's 13s cooldown  |  Costs 50 energy")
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
                    A("LMB", "Fang Rake", "Click or hold to slash with your right claw. It charges even between swings. At full charge, your next strike becomes Rend, a heavy blow that silences and marks enemies as Riven. Further strikes against Riven foes deal extra damage and heal you. A missed Rend costs half the charge.",
                        "Damage 14  |  Every 0.75s  |  Range 2.6, 110 degrees  |  Rend: Damage 28, 1s silence, range 2.9, 90 degrees  |  Riven for 2.5s: your swings deal +2 damage and heal 6  |  Charges in 8s"),
                    A("RMB", "Cinder Volley", "Spit a burst of scattering embers along your aim. You can move slowly while firing. Stay close to land more hits.",
                        "12 embers x 3 damage over 1s  |  20 degree cone  |  Range 12  |  60% move speed while firing  |  Cooldown 5s"),
                    A("Space", "Bared Fangs", "Negate the next hit, fully charge Rend and reset your breath attack. Nearby attackers also come to a stop, then gradually regain their speed.",
                        "Guard 1.2s  |  Fills the Rend charge  |  Resets your breath attack  |  Attackers within 4: full stop, wearing off over 1.5s  |  Cooldown 8s"),
                    A("Q", "Tendril Snare", "Lash out with three tendrils and reel in the first enemy hit. They slow sharply but can still act. Your tendrils pass through allies and stop at walls. You can move while they extend, but cannot cast other abilities. A miss halves the cooldown. Press C during the wind-up to cancel.",
                        "Damage 10  |  Range 6  |  70% slow, wearing off 1.2s after they arrive  |  Cooldown 10s"),
                    A("E", "Magma Seed", "Spit a molten seed in an arc over walls to the cursor. It bursts on landing, damaging enemies and pushing them away.",
                        "Damage 18  |  Radius 2.4  |  Range 3-10  |  0.7s flight  |  Cooldown 7s"),
                    A("R", "Hunting Rush", "Break into a sprint, steering as normal. The first enemy you run into is bowled over: knocked aside and briefly stunned. You aren't invulnerable while sprinting.",
                        "+70% move speed for 1.5s  |  Bowl: Damage 12, knocked 2 aside, 0.3s stun  |  Cooldown 9s"),
                    A("F", "Devouring Roar", "Spend a full energy bar to unleash an unstoppable roar. Move and attack faster, clear Pain at the full value of your damage and gain a free Rend every second swing. Free Rends deal damage only and preserve your charge.",
                        "Lasts 5s  |  +30% attack speed  |  Free Rend (Damage 22) every 2nd swing  |  +20% move speed  |  Costs 100 energy", true),
                    EX("Shift+Q", "Constrict", "Tendril Snare stuns the victim as you pull them in. Hold them in your grip, then crush them for extra damage. A miss refunds the energy.",
                        "Damage 10 + 30  |  Hold 1s  |  Costs 35 energy"),
                    EX("Shift+E", "Magma Cluster", "Scatter three magma seeds in a line along your aim. They erupt in sequence.",
                        "3 x Damage 14  |  1.8 apart, 0.2s apart  |  Costs 30 energy")
                },
                talentAbilities = new[]
                {
                    A("RMB", "Infernal Breath", "Sweep a short cone of flame with your aim while you keep moving, slowed. It hits every enemy inside. An enemy who spends a full second in the flames is set on fire.",
                        "24 damage over 1.5s  |  40 degree cone  |  Range 4.5  |  Burning: 4 damage a second for 3s after 1s in the flames  |  60% move speed while firing  |  Cooldown 6s"),
                    A("RMB", "Furnace Spit", "Gather heat, then spit a slow molten orb. It bursts on the first enemy or wall it touches, or at maximum range, dealing double damage to shields. Press C during the wind-up to cancel.",
                        "Damage 28  |  Radius 2  |  Range 12  |  0.35s wind-up  |  2x damage to shields  |  Cooldown 7s")
                }
            }
        };

        static AbilityInfo A(string key, string name, string description, string stats, bool ultimate = false)
            => new AbilityInfo { key = key, name = name, description = description, stats = stats, ultimate = ultimate };

        static AbilityInfo P(string name, string description, string stats)
            => new AbilityInfo { key = "Passive", name = name, description = description, stats = stats, passive = true };

        static AbilityInfo EX(string key, string name, string description, string stats)
            => new AbilityInfo { key = key, name = name, description = description, stats = stats, ex = true };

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
