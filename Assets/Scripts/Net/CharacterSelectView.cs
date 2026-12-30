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
            // Abilities a talent swaps in (the Ork Nob's other guns): only shown in the in-game tooltip.
            public AbilityInfo[] talentAbilities;
            public AbilityInfo passive;   // null when the champion has no passive
            public string footnote;
        }

        public static readonly CharacterInfo[] Roster =
        {
            new CharacterInfo
            {
                name = "Grey Knight Interceptor", epithet = "The Psychic Warrior-Monk", prefabPath = "Net/Player_GreyKnight",
                role = Role.Ranged, accent = new Color(0.45f, 0.75f, 1f),
                blurb = "Psychic warrior-monk. Ranged and precise, with a counter that turns into a teleport.",
                footnote = "Hold Shift in game to use EX abilities",
                abilities = new[]
                {
                    A("LMB", "Storm Bolter", "Hold to fire bolter rounds along your aim. Each hit builds energy.",
                        "Damage 11  |  Cooldown 0.85s  |  Range 14  |  +8 energy per hit"),
                    A("RMB", "Smite", "You focus for a moment while a crackling line tracks your cursor, then a psychic lance fires along it, piercing every enemy in its path until it hits a wall. C during the focus cancels it and refunds the cooldown.",
                        "Damage 24  |  Cooldown 4s  |  Range 16  |  0.35s focus  |  +10 energy per hit"),
                    A("Q", "Halberd Sweep", "Hold to sweep your halberd across a wide frontal arc. The damage lands when the wind-up ends; C during the wind-up cancels it.",
                        "Damage 20  |  Cooldown 0.9s  |  Range 2.5  |  120 degree arc  |  +8 energy per hit"),
                    A("E", "Teleport Strike", "Your teleporter flares: vanish and reappear at the cursor (stopping short of walls) in a crack of psychic force that damages every enemy around where you land.",
                        "Damage 12  |  Range 8  |  Radius 2.5  |  Cooldown 10s  |  +8 energy per hit"),
                    A("Space", "Counter", "Raise a psychic guard. A hit it catches is negated and answered with a halberd riposte. Afterwards, left-clicking teleports you to the aimed point and empowers your next halberd sweep.",
                        "Riposte 15  |  Cooldown 4s  |  Guard 1.2s  |  Teleport range 9  |  Window 2.5s"),
                    A("R", "Consecrate", "Inscribe a warding sigil at the cursor. A ground telegraph fills for 0.6s, then it detonates, damaging and rooting every enemy inside. C cancels and refunds.",
                        "Damage 10  |  Cooldown 14s  |  Range 10  |  Radius 3  |  Root 1.25s"),
                    A("F", "Purgatus", "Costs a full energy bar. Channel for a moment while a telegraph fills, then release an expanding ring of warp-fire that damages, knocks back and silences everything it sweeps over. C during the channel cancels and refunds.",
                        "Damage 38  |  Radius 7  |  Knockback 4  |  Silence 1.5s  |  Costs 100 energy", true),
                    EX("Shift+R", "Sanctum", "Instead of a detonating sigil, a psychic dome rises at once at the cursor. Enemy projectiles are reflected and enemies inside are slowed.",
                        "Radius 4  |  Lasts 6s  |  50% slow  |  Costs 35 energy")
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
                    A("LMB", "Chain-Axe Chops", "Hold to hack with the chain axes, left and right in turn. C during the wind-up cancels a chop. After a counter, the next chop hits twice as hard and reaches further.",
                        "Damage 13  |  Cooldown 0.75s  |  Range 2.4  |  100 degree arc  |  +8 energy per hit"),
                    A("RMB", "Axe Toss", "Hurl a spinning chain axe along your aim. The first enemy it hits takes damage and starts bleeding. Walls stop it. C before the throw leaves your hand cancels it.",
                        "Damage 12  |  Bleed 3.5/s for 5s  |  Cooldown 6s  |  Range 12  |  +8 energy per hit"),
                    A("Q", "Axe Rush", "Charge forward along your aim with both axes dragged back, then whip them through a wide frontal arc as the dash ends. C during the dash cancels the sweep.",
                        "Damage 18  |  Cooldown 10s  |  Dash 6  |  170 degree arc  |  +10 energy per hit"),
                    A("E", "Maim", "A low, crippling chop in front of you. Anything hit takes damage, is slowed and bleeds a trail as it goes. C during the wind-up cancels it.",
                        "Damage 8  |  Cooldown 7s  |  Range 2.6  |  30% slow for 2.5s  |  +8 energy per hit"),
                    A("Space", "Blood Rage", "Counter: the hit is negated and answered with a savage axe burst that damages the attacker and heals you. It also resets Axe Rush and empowers your next chop.",
                        "Damage 18  |  Heal 10% of max health  |  Cooldown 4s  |  Guard 1.2s  |  Burst radius 2.2"),
                    A("R", "Khorne's Contempt", "Bellow the Blood God's hatred of sorcery. After a short wind-up a cone of fury rolls out in front of you: every enemy in it takes a little damage, has whatever they are casting cut off, and is silenced. Shut off their escape, then run them down. C during the wind-up cancels it.",
                        "Damage 6  |  Silence 1.25s  |  Cooldown 12s  |  Range 5  |  60 degree cone  |  +8 energy per hit"),
                    A("F", "Blood for the Blood God","Costs a full energy bar. You roar and brace, rooted, while a lane telegraph builds, then charge a long way forward tearing a blood fissure behind you. Everything you pass through is damaged, stunned and bleeding. C during the wind-up cancels and refunds.",
                        "Damage 38  |  Stun 1.5s  |  Charge 14  |  Bleed 3.5/s for 5s  |  Costs 100 energy", true),
                    EX("Shift+Q", "Whirling Carnage", "Spin on the spot with both chain axes out, shredding everything around you. Damage ticks three times during the spin. C ends it early.",
                        "Damage 11 x 3 ticks  |  Range 3  |  Cooldown 5s  |  Costs 35 energy"),
                    EX("Shift+E", "Butcher's Nails", "Instead of the chop, you become Enraged: immune to crowd control, with 20% faster attacks and 10% faster movement.",
                        "Lasts 6s  |  +20% attack speed  |  +10% move speed  |  Costs 35 energy")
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
                    A("LMB", "Plague Spit", "Hold to spit globs of plague along your aim. Each adds a stack of Festering to the target: a weak damage over time. Stacks last only 3.25s, so the rot builds only while your hits keep landing.",
                        "Damage 6 + 2.5/s per stack  |  Cooldown 0.9s  |  Range 13  |  +6 energy per hit"),
                    A("RMB", "Pestilent Fly", "Loose a plague fly along your aim. It latches onto the first character it meets: an enemy is fed on and damaged (its bite also adds a stack of Festering), an ally is tended and healed. Walls stop it.",
                        "Enemy 7/s  |  Ally heal 7/s  |  Lasts 4s  |  Cooldown 6s  |  Range 13"),
                    A("Q", "Pox Flask", "Lob a flask of concentrated rot to the cursor. It shatters in a splash: every enemy inside takes a little damage, gains two stacks of Festering, and has all its Festering held, refreshed and lasting longer than usual, so the rot stays on while you heal or reposition.",
                        "Damage 8  |  +2 Festering stacks  |  Stacks last 3s longer  |  Radius 2.5  |  Range 10  |  Cooldown 9s"),
                    A("E", "Restorative Cloud", "Vent a cloud at the cursor that lingers on the ground and heals every ally standing in it, you included. The poison is halved, so enemies still suffer. C during the wind-up cancels it.",
                        "Heal 10/s  |  Enemy damage 5.5/s  |  Cooldown 7s  |  Range 10  |  Radius 3  |  Lasts 5s"),
                    A("Space", "Winged Escape", "You have no counter. Wings tear out of your back: you become invulnerable and fly in a straight line to the cursor, then drop back to the ground. You fly over walls; C ends it early.",
                        "Cooldown 8s  |  Range 9  |  Invulnerable while flying"),
                    A("R", "Pestilent Burst", "Loose a bloated fly along your aim that never latches on. It bursts the moment it touches anything or reaches maximum range, biting and panicking every enemy around that spot. Panic breaks on a solid hit, but your Festering keeps ticking on whoever runs. C during the wind-up cancels it.",
                        "Damage 12  |  Panic 1.25s  |  Radius 3.5  |  Range 13  |  Cooldown 15s"),
                    A("F", "Ward of Plague", "Costs a full energy bar. Wrap the ally nearest your cursor (or yourself, if none) in a shield of plague-light. When its strength or time runs out it ruptures and infects every enemy near the holder with heavy Festering.",
                        "Shield 60  |  Lasts 8s  |  Range 14  |  Costs 100 energy", true),
                    EX("Shift+RMB", "Brood Fly", "A bloated fly that splits as it latches on: a second fly leaps to the nearest other character close by, friend or foe, and latches there too. Feed on two enemies at once, or tend an ally while feeding on the enemy beside them.",
                        "Split range 5  |  Same feed and tend as the fly  |  Costs 35 energy"),
                    EX("Shift+E", "Virulent Cloud", "A full-strength plague cloud that poisons every enemy standing in it, tick by tick.",
                        "Damage 11/s  |  Cooldown 7s  |  Radius 3  |  Lasts 5s  |  Costs 35 energy")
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
                    A("LMB", "Warp Bolt", "Hold to hurl crackling bolts of warp energy along your aim. Fast and accurate. Each hit builds energy. Deals 40% more damage to Charged enemies.",
                        "Damage 13 (18.2 vs Charged)  |  Cooldown 0.8s  |  Range 14  |  +8 energy per hit"),
                    A("RMB", "Chain Lightning", "An instant bolt of white lightning strikes the first enemy along your aim, then leaps to the nearest other enemies, each jump weaker than the last. Everything it strikes is left Charged for 6s, and enemies that are already Charged take 40% more damage.",
                        "Damage 16 (22.4 vs Charged, x0.7 per jump)  |  Cooldown 5s  |  Range 12  |  2 jumps  |  +6 energy per hit"),
                    A("Q", "Discharge", "Snap your fingers: every Charged enemy within range is struck by an arc of lightning from your hand, taking damage and losing its Charge. Only usable while something Charged is in range. A wind-up comes first, and everyone sees it coming: a crackling line runs from your hand to each target. Getting out of range or losing the Charge in time dodges it; C cancels, and if nothing is left to strike the cooldown is refunded.",
                        "Damage 16 per Charged enemy  |  Wind-up 0.5s  |  Range 12  |  Cooldown 7s  |  +8 energy per hit"),
                    A("E", "Psychic Barrier", "Wrap yourself in a telekinetic shield that soaks damage, area and over-time damage included. It fades if unused, and recasting replaces it. C drops it.",
                        "Absorbs 50  |  Lasts 5s  |  Cooldown 10s"),
                    A("Space", "Warp Step", "You have no counter. Step through the warp, vanishing and reappearing at the cursor (over walls, but never into one). A pool of warp-fire is left where you land, burning enemies inside it.",
                        "Cooldown 6s  |  Range 8  |  Fire 12/s  |  Radius 2.2  |  Lasts 4s"),
                    A("R", "Cripple", "Fire a slow, heavy bolt of crippling warp force at the first enemy in its path. It does a little damage and stuns the target. C during the wind-up cancels it.",
                        "Damage 5  |  Stun 1.5s  |  Cooldown 13s  |  Range 14  |  +12 energy per hit"),
                    A("F", "Psychic Blast", "Costs a full energy bar. After a brief gather you stand planted and channel a beam of white lightning that pierces everything in its path. The beam follows your cursor at a limited turn rate, so sweep it across enemies. Stuns, panic, silence and knockback interrupt it; C during the gather cancels and refunds.",
                        "Damage 8 per 0.25s  |  Channel 3s  |  Range 15  |  Costs 100 energy", true),
                    EX("Shift+R", "Gravity Well", "Instead of the bolt, a singularity opens at the cursor and drags every enemy inside to its centre, then collapses in a burst that damages and Charges whoever is left near it.",
                        "Detonation 25  |  Range 12  |  Radius 4  |  Lasts 1.8s  |  Costs 35 energy"),
                    EX("Shift+E", "Psychic Scream", "Lost if you take the Force Stave. Instead of the shield, a wail of fear rolls out from you. Every enemy in range is gripped by panic and runs from you, unable to attack or use abilities. It does no damage.",
                        "Panic 2s  |  Radius 4.2  |  Costs 40 energy")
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
                    A("LMB", "Galvanic Shot", "Hold to fire fast galvanic rounds from the arquebus. Modest damage, long reach. Each hit builds energy.",
                        "Damage 15 (3 rounds of 5)  |  Cooldown 0.75s  |  Range 22  |  +3 energy per round"),
                    A("RMB", "Transuranic Shot", "Hold to charge the arquebus (you are planted while it builds), release to fire one huge piercing shot. The longer the charge, the harder it hits and the longer it roots everything in the line. Stuns, silence, panic and knockback break the charge; C cancels it.",
                        "Damage 18-40  |  Root 0.5-1.5s  |  Charge 1.6s  |  Cooldown 6s  |  Range 34  |  +25 energy per hit"),
                    A("Q", "Shrapnel Canister", "Lob a canister to the cursor. It bursts into a field of whirling metal that damages enemies over time and slows anyone standing in it. C during the wind-up cancels it.",
                        "Damage 11/s  |  35% slow  |  Cooldown 8s  |  Range 12  |  Radius 3.5  |  Lasts 4.5s"),
                    A("E", "Disengage", "A quick servo-assisted leap straight away from the cursor, vaulting low obstacles and stopping short of walls. Gets you out of melee and back to sniping range. Nothing can hit you while you're in the air.",
                        "Cooldown 7s  |  Distance 7  |  Invulnerable while airborne"),
                    A("Space", "Counter", "Raise a guard. A hit it catches is negated and answered with a half-charged Transuranic shot fired straight back at the attacker, and Disengage is ready again.",
                        "Riposte shot at 50% charge  |  Cooldown 4s  |  Guard 1.2s"),
                    A("R", "Noospheric Snare", "Plant a sanctified cog-mine of the Adeptus Mechanicus at the cursor. It is woven into the noosphere: you and your allies see it through your data-links, but enemies can't see it at all. Once armed, the first enemy to step on it sets off a galvanic arc-discharge that damages and stuns every enemy close by. Up to two snares at a time: a third replaces the oldest, and one planted close to another replaces that one.",
                        "Damage 20  |  Stun 1.25s  |  Blast radius 2.2  |  Arms in 1s  |  Lasts 25s  |  Max 2, at least 3 apart  |  Range 6  |  Cooldown 14s"),
                    A("F", "Culling Volley", "Costs a full energy bar. After a short gather you plant yourself and fire four enormous shots at fixed intervals, each along your cursor's direction at that moment. Each pierces everything in its line, hits hard and slows. A laser sight shows where the next shot goes. Stuns, panic, silence and knockback interrupt it; C during the gather cancels and refunds.",
                        "Damage 30 x 4 shots  |  Range 60  |  20% slow for 2s  |  Costs 100 energy", true),
                    EX("Shift+Q", "Scattershot", "Instead of the canister, fire a short-range shotgun blast in a cone that hurts, knocks back and slows everything in it.",
                        "Damage 26  |  Range 7  |  Knockback 5  |  40% slow for 2.5s  |  +10 energy per hit  |  Costs 35 energy"),
                    EX("Shift+RMB", "Overcharge Round", "Instead of charging, fire an instant Transuranic shot at 60% of a full charge, with no planted wind-up.",
                        "Costs 40 energy")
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
                    A("LMB", "Sanctified Tether", "Click to cast a beam of light that latches onto the first character along your aim and stays on by itself while you move and cast. An enemy is burned every quarter second. An ally has part of every hit they take dealt to you instead. Two charges, so you can hold two characters at once, such as shielding an ally while burning an enemy; each beam has its own timer. Ends when its time runs out, if the target gets out of range, or if you press C (releases both). A click that hits nothing costs no charge.",
                        "Lasts 4s  |  2 charges, 4s recharge each  |  Enemy 3 per 0.25s  |  Ally: you take 35% of their damage  |  Range 10  |  Leash 12"),
                    A("RMB", "Sanctus Pulse", "Bless the ground at the cursor. After a short delay it pulses once, and its healing is split evenly between every ally inside, you included. One ally alone receives it all. Holds three charges that recharge separately, so you can place them back to back.",
                        "Heal 36 shared  |  Delay 0.5s  |  Radius 2.2  |  Range 10  |  3 charges, 9s recharge each"),
                    A("Q", "Blinding Radiance", "Thrust the icon forward: it flares, burning every enemy in a short frontal cone and hurling them back. C during the wind-up cancels it.",
                        "Damage 10  |  Knockback 3.5  |  Range 4  |  110 degree arc  |  Cooldown 8s"),
                    A("E", "Dove Strike", "Your circling doves dive at your enemies, damaging and rooting them. If your tether holds enemies, one dove homes in on each of them and cannot miss. Otherwise it is a skillshot: one dove flies straight along your aim and strikes the first enemy in its path. Three charges, one per dove; the doves around your head show how many are left. A target rooted by a dove can't be rooted by another for a few seconds, but later dives still hit.",
                        "Damage 8  |  Root 0.75s (once per 3s per target)  |  Range 12  |  3 charges, 8s recharge each  |  +6 energy per hit"),
                    A("Space", "Martyr's Grace", "Counter: the hit is negated. You and every ally near you are healed, and the attacker is struck and silenced.",
                        "Heal 22  |  Radius 6  |  Damage 6  |  Silence 1.2s  |  Cooldown 4s  |  Guard 1.2s"),
                    A("R", "Absolution", "Raise the icon and a wave of light washes over you and every ally near you, stripping off every stun, root, silence, panic, slow, petrify, bleed, burn, poison and mark, and lifting any healing cut or extra damage taken. Instant. Like any ability, it can't be cast while you yourself are stunned or silenced.",
                        "Radius 7  |  Cooldown 16s"),
                    A("F", "Martyrdom", "Costs a full energy bar. Holy fire gathers around you (rooted), then for 5s every ally near you is bound to you by a burning thread: half of every hit they take is dealt to you instead, and you take 40% less damage. Shared damage can't kill you. When it ends, the pain you bore bursts out as a ring of holy fire that burns and pushes back nearby enemies; the more you absorbed, the harder it hits. Stuns, silence, panic and knockback during the gathering interrupt it; C cancels.",
                        "Lasts 5s  |  Bind radius 10  |  Share 50%  |  -40% damage taken  |  Burst 10 + 80% of absorbed (max 60), radius 6  |  Costs 100 energy", true),
                    EX("Shift+LMB", "Penance", "Tether an enemy with a darker beam of judgement. While it holds, they receive less healing and take more damage from everyone, so your team knows who to kill. Uses a tether charge. Shift+click on an ally is an ordinary tether and costs nothing.",
                        "-40% healing received  |  +10% damage taken  |  Lasts as long as the beam (4s)  |  Costs 30 energy"),
                    EX("Shift+E", "Golden Dove", "Your doves turn gold: they hit a little harder and panic their targets instead of rooting them. With two enemies tethered, both are sent running.",
                        "Damage 10  |  Panic 1.25s  |  Uses a dove charge per dove  |  Costs 35 energy")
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
                    A("LMB", "Glimmersteel Blade", "Click or hold to cut in a three-strike chain: a forehand, a backhand, then a wide spinning cleave that hits harder, reaches further and poisons everything it cuts. The first two strikes come quickly; after the cleave there is a longer pause before the chain starts again. Each strike is its own attack, and a click made just before the next strike is ready is remembered. A strike thrown from Shadow Veil also briefly stuns.",
                        "Damage 9 / 9 / 18 cleave  |  0.5s between strikes, 0.8s after the cleave  |  Cleave 200 degrees, range 3.2  |  +1 poison stack  |  Stun 0.5s from stealth  |  +7 energy per hit"),
                    A("RMB", "Balefire", "Hurl a bolt of green witch-fire along your aim. The first enemy it strikes is set alight and burns over time. Land any hit of your own on them while it burns and the balefire bursts, dealing all of its remaining burn damage at once and cutting the healing they receive for a few seconds. C during the wind-up cancels it.",
                        "Damage 6  |  Burn 3/s for 4s (12 total)  |  Range 13  |  Bursts on your next hit  |  Burst: -30% healing received for 4s  |  Cooldown 8s"),
                    A("Q", "Shadow Jump", "Step into one shadow and out of another at the cursor, passing over walls. Arriving charges your blade: your next strike within a few seconds deals bonus damage. Doesn't break Shadow Veil.",
                        "Range 7  |  +10 damage on the next strike within 3s  |  Cooldown 9s"),
                    A("E", "Shadow Veil", "Melt into the shadows. Enemies can't see you at all (you and your allies see a translucent blue ghost), abilities that pick their own targets ignore you, and you move faster. Any attack breaks the veil; Shadow Jump doesn't. Enemy attacks still hit you if they happen to connect.",
                        "Lasts 5s  |  +25% move speed  |  Cooldown 12s"),
                    A("Space", "Umbral Riposte", "Counter: raise a brief guard. If an enemy hits you during it, the hit is negated, you vanish into stealth and step out of the attacker's shadow, right behind them. Your next strike within 2s counts as a strike from stealth, even once you reappear: Shadow Rend gets its bonus damage and poison. A guard that catches nothing comes back quickly.",
                        "Guard 0.6s  |  Vanish 1s  |  Step behind within 8  |  Stealth strike within 2s  |  Cooldown 6s, 12s after a riposte"),
                    A("R", "Shadow Rend", "A short, vicious cut in front of you that stuns everything it hits. Thrown from stealth (out of Shadow Veil or an Umbral Riposte) it also deals bonus damage and adds two stacks of poison. C during the wind-up cancels it.",
                        "Damage 8 (22 from stealth)  |  Stun 1.25s  |  +2 poison stacks from stealth  |  Range 3  |  Cooldown 13s"),
                    A("F", "Shadow Cross", "Costs a full energy bar. A ghostly X is marked at the cursor; then you blink to one end of the first diagonal and tear along it in one huge slash, blink to the other diagonal and tear across it, carving an X. Everyone along either line is cut and poisoned; anyone where the lines cross is hit twice, and if they already carried 2 or more poison stacks, the total reaches 6 and bursts. You are invulnerable while slashing. Stuns, silence, panic and knockback during the wind-up interrupt it; C cancels and refunds.",
                        "Damage 25 per slash  |  +2 poison stacks per slash (2/s per stack)  |  Each slash 9 long, 1.4 either side  |  Range 9  |  Costs 100 energy", true),
                    EX("Shift+E", "Shed the Light", "Shadow Veil as normal, but as you fade you shed every slow, root, poison, burn, mark and healing cut on you and surge away faster for a moment.",
                        "Haste +15% for 2s  |  Costs 35 energy"),
                    EX("Shift+Q", "Umbral Return", "Shadow Jump as normal, but you leave a shadow mark where you stood. Press Q again within 3s to snap back to it, as long as it is still within jump range. The return doesn't break Shadow Veil or charge your blade again. C lets the mark fade.",
                        "Return window 3s  |  Range 7  |  Costs 35 energy")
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
                    A("LMB", "Slab Maul", "Click or hold to swing the maul in a wide arc in front of you. Every third swing in a row that connects also shoves. At full Grit the swing becomes a Slab Slam: much harder, and it stuns. Taking the Grenadier Gauntlet (an Armament pick after round 1) turns this into a lobbed grenade that bursts at the cursor; at full Grit it fires a wider Krak Shell that slows.",
                        "Maul: Damage 16  |  Every 1s  |  Range 2.6, 110 degrees  |  Slam +60% and 0.75s stun  |  Gauntlet: Damage 13 in 2.2 radius  |  Range 4-11  |  Every 1.1s"),
                    A("RMB", "Shield Bash", "Slam the shield's rim into everything just in front of you: it interrupts casts and channels, knocks back and slows. Can't be used while Living Wall stands. C during the wind-up cancels it.",
                        "Damage 8  |  Knockback 2  |  30% slow for 2s  |  Range 3, 90 degrees  |  Cooldown 7s"),
                    A("Q", "Bull Charge", "After a short wind-up, barrel forward. Nothing can stop you while you charge. The first enemy you hit is carried along; drive them into a wall (your Living Wall counts) and they are stunned, otherwise they are dropped with a brief stun.",
                        "Damage 12  |  Distance 8  |  Wall stun 1.25s, otherwise 0.4s  |  Cooldown 9s"),
                    A("E", "Chain Haul", "Hurl a hooked chain along your aim. The first character it reaches is dragged to you: an enemy takes a little damage and lands in front of you, an ally is pulled out of trouble. Walls stop it.",
                        "Damage 6  |  Range 9  |  Cooldown 12s"),
                    A("Space", "Brace", "You have no counter. Hold to raise the slabshield. Hits and projectiles from the front are blocked, stuns and slows with them; the shield also stops shots aimed at allies behind you. Area damage still gets through. You move slowly, turn slowly and can't attack. Every hit you block wears down the shield's stamina; if it runs out your guard breaks and you can't brace for a few seconds. It recovers while the shield is down.",
                        "140 degree arc  |  45% move speed  |  Stamina 100 (1 per damage blocked, refills 20/s)  |  Guard break: 3s lockout"),
                    A("R", "Living Wall", "Costs a full energy bar. Slam the slabshield into the ground: a wall that blocks movement and projectiles from both sides. Press R or right-click again (from anywhere) to shove it the way it faces: enemies in its path are pushed along, and anyone pinned against terrain is stunned. You have no shield while it stands.",
                        "Wall 4 wide for 6s  |  Shove 3m after a 0.25s warning  |  Damage 10  |  Pin stun 1.5s  |  Costs 100 energy", true),
                    EX("Shift+Space", "Ration Break", "Wolf down a ration and recover a chunk of health on the spot. No cast time. Two charges, each recharging on its own; every use costs energy.",
                        "Heals 15% of max health  |  Instant  |  2 charges, 15s recharge each  |  Costs 50 energy per use")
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
                    A("LMB", "Sands of Prospero", "Hold to hurl bolts of enchanted sand. Every hit lays the Curse of the Rubricae.",
                        "Damage 10 (+10 curse)  |  Range 13  |  0.4s cast  |  +7 energy per hit"),
                    A("RMB", "Mending Sands", "Channel a short cast, then healing dust bursts on the ground at the cursor. Every teammate inside the circle, you included, is healed. The Rejuvenate upgrade also leaves a second, delayed heal on them.",
                        "Heal 12  |  Radius 2.2  |  Range 11  |  3 charges, 6s recharge each  |  Rejuvenate: +6 after 3.5s"),
                    A("Space", "Dust Form", "Come apart into sand and pour to the cursor, through walls and characters, untouchable on the way. Teammates you pass through are healed (and a Rejuvenate heal on them lands at once); enemies you pass through have their curse set off.",
                        "Range 8  |  0.5-0.65s travel  |  Ally heal 12  |  Cooldown 10s"),
                    A("Q", "Kine Shield", "Hold a half-circle of telekinetic force in front of you. Attacks and projectiles from the front are negated and melee attackers are hurled back. The first bolt it stops is caught: press Q again to fling it back along your aim.",
                        "Lasts 1.2s  |  180 degree arc  |  Throw within 4.5s  |  Cooldown 8s"),
                    A("E", "Sinking Sands", "Lob an hourglass in a slow, high arc to the cursor. It shatters for area damage and the ground swallows everyone inside: they stop dead and the snare wears off over a second. Sets off the Curse of the Rubricae at once.",
                        "Damage 18  |  Radius 2.3  |  Range 2-10  |  0.95s flight  |  Cooldown 7s"),
                    A("R", "Dustglass Touch", "Sweep your staff in front of you: enemies are hurled back and, a second later, encased in dust-glass. They can't move or act until the shell is broken or the effect ends.",
                        "Damage 4  |  Knockback 2.5  |  Encased after 1s for 2.7s  |  Shell 20  |  Range 3.2, 140 degrees  |  Cooldown 15s"),
                    A("F", "Weaver of Fates", "Costs a full energy bar. Pull the teammate nearest the cursor (or yourself) out of time. They vanish, untouchable, and their cooldowns are cut; then they step back in wherever they are aiming, stunning every enemy around the spot.",
                        "Gone for 2s  |  -25% cooldowns  |  Cast range 18  |  Return within 13, over walls  |  Stun 2s in 2.5 radius  |  Costs 100 energy", true),
                    EX("Shift+LMB", "Bolt of Change", "A faster, longer bolt that hits harder, knocks back and sets off the Curse of the Rubricae at once.",
                        "Damage 18  |  Range 17  |  Knockback 2.5  |  Cooldown 0.6s  |  Costs 25 energy"),
                    EX("Shift+Q", "Warp Rift", "Instead of the shield, tear open a rift at the cursor: enemies inside are slowed and enemy projectiles that enter are turned back.",
                        "Radius 2.6  |  Lasts 2s  |  40% slow  |  Range 9  |  Costs 25 energy")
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
                    A("LMB", "Power Sword", "Click or hold to cut in alternating arcs in front of you with your crackling power sword. Plain cuts don't heal: your blood comes back on the Exsanguinating Arc.",
                        "Damage 12  |  Every 0.7s  |  Range 2.6, 100 degrees"),
                    A("RMB", "Blood Transfusion", "Draw your arm back as blood wells in your palm (a short wind-up with your aim marked on the ground; C cancels it), then hurl the bolt along that aim: the first teammate it touches is healed for more than you paid. Enemies in the way soak it up: they take a token hit their counter can catch and bleed for a few seconds, but the heal is lost; the bolt leaves along your aim, then curves in toward whoever is nearest its path, so a near miss still lands, but a wide one is blood wasted: lead your allies and throw around the melee. A bolt that lands, on a teammate or a blocking enemy, shields you for a few seconds: throw one, then dive. The health you spend fills the chalice and is won back by the Exsanguinating Arc's lifesteal. Locked while Red Thirst has you; otherwise usable at any health.",
                        "Wind-up 0.3s  |  Costs 12 health (paid on throw)  |  Heals 22  |  Blocking enemy bleeds 3/s for 3s  |  Landed bolt shields you for 18 for 5s (doesn't stack)  |  Curves in on anyone within 2 of its path  |  Range 14  |  Cooldown 4s"),
                    A("Q", "Jump Pack", "Plant your feet while the twin engines spool up, then launch high into the air toward the cursor on blue flame, over walls and cover, and slam down. Nothing can hit you while you're in the air. Enemies around the impact take damage and are slowed, and the ground cracks. You land braced, taking less damage for a moment, so it doubles as your escape. C during the spool-up cancels it.",
                        "Spool-up 0.55s  |  Range 12  |  0.7s in the air (invulnerable)  |  Damage 12 in 2.8 radius  |  40% slow for 1.5s  |  You take 30% less damage for 1.5s after landing  |  Cooldown 10s"),
                    A("E", "Chalice Offering", "Fill the chalice from your own veins and raise it: every teammate around you is healed (not you). The heal is stronger for each enemy close to you. Locked while Red Thirst has you; otherwise usable at any health.",
                        "Costs 15 health  |  Heal 20 (+50% per enemy within 5, up to +100%)  |  Radius 4  |  3 charges, 12s recharge each"),
                    A("Space", "Sanguine Parry", "Your counter. The hit is negated and your chalice fills to the brim, so your next swing is the Exsanguinating Arc: retaliate yourself. Your next Chalice Offering charge also comes back sooner. The parry heals no one itself: the Arc does.",
                        "Fills Vitae  |  Next Chalice charge 50% sooner"),
                    A("R", "Crimson Rush", "After a short wind-up with a lane marked on the ground, the jump pack hurls you forward. The first enemy you reach stops you: a slash that stuns them. Only that one enemy is hit. With a full chalice, the stun is your window to land the Exsanguinating Arc on them. C during the wind-up cancels it.",
                        "Damage 14  |  Stun 1.2s  |  Dash 6  |  Cooldown 13s"),
                    A("F", "Wings of the Angel","Costs a full energy bar. Your wings spread and blaze gold; then you leap to the cursor (untouchable in the air) and crash down. Teammates in the ring are healed, enemies take damage and are pushed back. For 5 seconds every Power Sword swing is an Exsanguinating Arc, and each one that lands brings your next Chalice Offering charge back sooner. C during the gather cancels and refunds.",
                        "Heal 30 / Damage 20 in 6 radius  |  Range 9  |  Invulnerable in flight  |  Arcs for 5s, every 0.9s (each landed: next Chalice charge 25% sooner)  |  Costs 100 energy", true),
                    EX("Shift+E", "Chalice of Wrath", "Drink from the chalice instead of pouring it: every enemy around you is drained, harder the fuller your chalice (it spends no Vitae), and each one you hit heals you for most of the damage. Costs no health. A dark ring marks its reach as you raise the cup, and blood bursts across the ground when it lands. Casts even with no one in reach: a miss wastes the charge and energy.",
                        "Damage 6 (empty chalice) to 18 (full) to enemies within 4  |  Heals you 80% of each hit  |  Uses a charge  |  Costs 35 energy"),
                    EX("Shift+R", "Blade Hurl", "Wind back and hurl your sword along your aim. It spins through the air and the first enemy it hits takes damage and is stunned; then it flies back to your hand. Until it returns you are disarmed: no Power Sword and no Exsanguinating Arc. You can still heal, counter, Jump Pack and use the chalice. A miss leaves you empty-handed for a moment.",
                        "Damage 10  |  Stun 1.5s  |  Range 10  |  Wind-up 0.25s  |  Sword back ~0.6s after it lands  |  Shares Crimson Rush's 13s cooldown  |  Costs 50 energy")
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
                    A("LMB", "Big Choppa", "Click or hold to cleave in front of you, forehand then backhand. The choppa charges up by itself over time, swinging or not. When it glows, your next swing is a Krump: a slower overhead slam that hits much harder, silences and leaves them Krumped: for a moment your Big Choppa hits on them deal extra damage and heal you. Hold the charge as long as you like: haul someone in with the Klaw, then Krump them. A Krump that hits nobody loses half the charge.",
                        "Damage 14  |  Every 0.75s  |  Range 2.6, 110 degrees  |  Krump: Damage 28, 1s silence, range 2.9, 90 degrees  |  Krumped for 2.5s: your swings deal +2 damage and heal 6  |  Charges in 8s"),
                    A("RMB", "Kustom Shoota", "Spray a burst of dakka along your aim while you keep lumbering forward, slowed. The slugs scatter: up close most of them land, at range most of them miss.",
                        "12 slugs x 3 damage over 1s  |  20 degree cone  |  Range 12  |  60% move speed while firing  |  Cooldown 5s"),
                    A("Space", "'It Me!", "Your counter: throw your arms wide and dare them to have a go. The first hit you take is negated, your choppa charges up on the spot so your next swing is a Krump, and your gun is ready again. If they hit you from up close, they're stopped dead for a moment.",
                        "Guard 1.2s  |  Fills the Krump charge  |  Resets your gun  |  Attackers within 4: full stop, wearing off over 1.5s  |  Cooldown 8s"),
                    A("Q", "Klaw Grab", "Fire your power klaw out on its chain along your aim. The first enemy it reaches is reeled in to you, badly slowed; they can still act. It passes through allies and walls stop it. You can move throughout, but can't use other abilities while the klaw is out. A miss puts it on half its cooldown. C during the wind-up cancels it.",
                        "Damage 10  |  Range 6  |  70% slow, wearing off 1.2s after they arrive  |  Cooldown 10s"),
                    A("E", "Stikkbomb", "Lob a stick grenade to the cursor. It arcs over walls and bursts, hurting everyone inside and shoving them outward.",
                        "Damage 18  |  Radius 2.4  |  Range 3-10  |  0.7s flight  |  Cooldown 7s"),
                    A("R", "'Ere We Go!", "Break into a sprint, steering as normal. The first enemy you run into is bowled over: knocked aside and briefly stunned. You aren't invulnerable while sprinting.",
                        "+70% move speed for 1.5s  |  Bowl: Damage 12, knocked 2 aside, 0.3s stun  |  Cooldown 9s"),
                    A("F", "WAAAGH!", "Costs a full energy bar. Roar (nothing can stop you while you do): for a few seconds you swing faster, every second swing is a free Krump (damage only; your charge is kept), you move faster, and you shake off Pain at the full value of the damage you deal.",
                        "Lasts 5s  |  +30% attack speed  |  Free Krump (Damage 22) every 2nd swing  |  +20% move speed  |  Costs 100 energy", true),
                    EX("Shift+Q", "Klaw Krush", "Klaw Grab, but you keep hold of them: stunned while they're reeled in and held, then crushed. A miss gives the energy back.",
                        "Damage 10 + 30  |  Hold 1s  |  Costs 35 energy"),
                    EX("Shift+E", "Stikkbomb Bundle", "Three stikkbombs in a short line along your aim, landing one after another.",
                        "3 x Damage 14  |  1.8 apart, 0.2s apart  |  Costs 30 energy")
                },
                talentAbilities = new[]
                {
                    A("RMB", "Burna", "Sweep a short cone of flame with your aim while you keep moving, slowed. It hits every enemy inside. An enemy who spends a full second in the flames is set on fire.",
                        "24 damage over 1.5s  |  40 degree cone  |  Range 4.5  |  Burning: 4 damage a second for 3s after 1s in the flames  |  60% move speed while firing  |  Cooldown 6s"),
                    A("RMB", "Rokkit Launcha", "After a short wind-up, fire a slow rocket along your aim. It bursts on the first enemy or wall it touches, or at the end of its range, and does double damage to shields. C during the wind-up cancels it.",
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
