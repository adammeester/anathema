# Talents

Each player builds from a talent tree before round 1, seeing which champions they face, and may change one row between
rounds. Built for all eleven champions, with saved presets; none of the numbers has been playtested.

**Why:** the between-round upgrade picks this replaced began after round 1, so a best of 3 gave at most two and most upgrades were rarely seen. A
full build from the start lets every match use them, and choosing it against known opponents gives a reason to vary it.

## Rules

**The tree**

- Four rows, one talent from each. Everyone has a complete build in every round.
- Row 1 defines the build: a weapon, or a path (vow, cult, gift, doctrine) for champions without one. It opens its own
  talents in row 2, and a path also has a [small effect of its own](#path-effects).
- Rows 3 and 4 are shared by every branch, so a new weapon needs only its own row 2.

**Before round 1**

- Each player sees the enemy champions, but not their builds. Teammates see each other's.
- The last build used on that champion is filled in; otherwise the champion's default build. A saved
  [preset](#presets) can be loaded instead.
- About 40s to choose. When time runs out, the build on screen is locked in.
- Enemy builds are revealed when the round starts. **Inspect**, a button on each unit frame, opens that player's tree with
  their choices lit. Before the reveal an enemy's tree shows no choices.

**Presets**<a id="presets"></a>

- Up to six named builds per champion, kept on the player's machine.
- **Talents**, on the menus' Arena page and in champion select, opens every champion's tree. Presets are created, renamed,
  edited and deleted there. Leaving unsaved changes asks first. The Arena page also says how many are saved.
- **Load preset** and **Save preset** on the talent screen do the same during a match. Between rounds a preset can only be
  loaded if it is one row away from the build being played; the list says how many rows the others would change.

**Between rounds**

- Every player, winner or loser, may change **one row** or keep their build. **Keep Build** is the default, and is what
  happens when time runs out.
- Changing row 1 includes picking its new row 2 talent. Together they count as the one change.
- Changes carry forward, so over a best of 5 a build can be replaced completely.
- Changes stay hidden until the round starts, then each gets a short callout ("Berserker: Eviscerator").
- The prep ends early once everyone has locked in. The 20s limit stays.
- A rematch goes back to the full screen, with the last build filled in.

**Siege** has no talents. A run is played with the base kit and its own upgrades (`Docs/Siege.md`), so it goes straight from
the title card to the countdown, and champion select shows passives where the arena modes show Talents.

## What makes a good talent

- **Options in a row are equally strong, but against different things.** If one is always best, nobody uses their change.
- **They help a matchup without deciding it.** Unstoppable (crowd control 40% shorter) is about the limit.
- **No flat stats.** Plain health or damage is never a matchup choice.
- The existing rules still hold: no on-kill triggers, no always-on riders on basic attacks, and healable health stays
  the same for everyone apart from the Hospitaller's two exceptions.

## Wording

Talent text is technical and brief:

- **Weapons and paths** open with what they reward or enhance: "Rewards uptime by building Rage", "Enhances Festering stacks".
- **Talents** state the mechanical change with its numbers: "Maim's slow is increased to 45% and applies bleed".
- Use the game's terms (stacks, uptime, duration, recharge, wind-up, applies, grants). No slang or figures of speech. Names
  can keep their character, such as the Ork Nob's.

## Khorne Berserker

*New* marks a talent added with the tree.

![Khorne Berserker talent tree](TalentTrees/KhorneBerserker.png)

**Rows 1 and 2: weapon and weapon talent**

| Weapon | Talent | Effect | Good against |
| --- | --- | --- | --- |
| Dual Chainaxes | Chain Frenzy | Axe Toss recharges 30% faster; each axe that lands adds a Rage stack | Ranged enemies |
| | Crimson Momentum | Rage holds 2 more stacks and lasts 3.5s between hits | Sustained melee combat |
| | Relentless Pursuit | +3% movement speed per Rage stack | Kiting |
| Eviscerator | Headsman's Mark | Executioner's Descent recharges 30% faster; its bonus starts at 70% health instead of 50% | High-health targets |
| | Whetted Edge | Ignores 70% of armour (from 40%); double damage to shields (from 1.5x) | Shields and armour |
| | Swift Execution (*new*) | Strikes wind up 20% faster | Mobile targets and counters |
| Heavy Chainaxe | Rending Gouges | Heavy hits and Gorecleave bleed 60% harder and 2s longer | Teams with low healing |
| | Earthshaker | Gorecleave reaches 25% further and throws 50% harder | Grouped enemies, protecting allies |
| | Butcher's Stride (*new*) | Gorecleave hits grant 15% movement speed for 2s | Kiting |

Swift Execution is not a new effect: it was part of Whetted Edge before the tree.

**Row 3: offence**

| Talent | Effect | Good against |
| --- | --- | --- |
| Gore Rush | Axe Rush recharges 35% faster and its sweep causes bleeding | Mobile targets |
| Hamstring | Maim slows by 45% (from 30%) and causes bleeding | Kiting |
| Vengeful Blood | Counter recharges 35% faster and retaliates 50% harder | Melee divers |

**Row 4: defence**

| Talent | Effect | Good against |
| --- | --- | --- |
| Feel No Pain | A hit of 20 or more gives 35% damage reduction for 3s | Burst |
| Blood-Fuelled Regeneration | Melee attacks heal 15% of the damage dealt (recoverable health only) | Steady damage |
| Unstoppable | Stuns, silences, roots, slows and panic last 40% shorter | Crowd control |

**Upgrades that leave the tree**

| Upgrade | What happened |
| --- | --- |
| Ablative Plating, Gorehound's Vigour | Cut: flat stats |
| Keep the Dual Chainaxes | Cut as a choice; its second Axe Toss charge is part of the Dual Chainaxes. This makes the base weapon stronger, so check it alongside Chain Frenzy |
| Berserker's Fury, Skulltaker, Defiant Roar, Skullthrone's Favour | Keep in reserve, to replace a shared talent that isn't working |
| Return to the Dual Chainaxes | Already retired |

## The other champions

Anything tagged NEW in the images was added with the trees; the numbers are in the sections below.

| Champion | Row 1 | New talents |
| --- | --- | --- |
| [Bullgryn](TalentTrees/Bullgryn.png) | Slab Maul, Grenadier Gauntlet | 6 |
| [Grey Knight Interceptor](TalentTrees/GreyKnight.png) | Halberd and Storm Bolter, Daemonhammer, Psycannon | 10 |
| [Hospitaller](TalentTrees/Hospitaller.png) | Vow of Protection, Judgement or Mercy | 0 |
| [Mandrake](TalentTrees/Mandrake.png) | Path of Venom, Balefire or Shadow | 5 |
| [Ork Nob](TalentTrees/OrkNob.png) | Kustom Shoota, Burna (new), Rokkit Launcha (new) | 15, plus 2 guns |
| [Plague Surgeon](TalentTrees/PlagueSurgeon.png) | Gift of Rot, Flies or Mending | 0 |
| [Psyker](TalentTrees/Psyker.png) | Warp Lightning, Force Stave | 8 |
| [Sanguinary Guard](TalentTrees/SanguinaryGuard.png) | Power Sword, Encarmine Axe, Glaive Encarmine | 0 |
| [Skitarii Ranger](TalentTrees/SkitariiRanger.png) | Marksman, Skirmisher or Trapper | 1 |
| [Thousand Sons Sorcerer](TalentTrees/Sorcerer.png) | Cult of Pavoni, Raptora or Corvidae | 5 |

The Paladin Order was +30 health, 25% less damage and surviving a killing blow: far stronger than anything else in its row
now that it is available from round 1. It is now 10% less damage and the once-per-round survival, with no health.

## Path effects

A weapon changes how a champion plays, so a path needs to do something too. Each has one small effect:

- **Smaller than a talent.** The path's real weight is the talents it opens.
- **Useful with any talent in its branch**, and never a copy of one.
- **Tied to a cooldown, never to basic attacks.** The one that touches a basic attack (Skirmisher) is a single burst per Disengage.

| Champion | Path | Effect | Now | What it does for the matchup |
| --- | --- | --- | --- | --- |
| Hospitaller | Vow of Protection | Martyr's Grace also gives everyone it heals a 10 barrier for 3s | No barrier | Mitigates follow-up damage when allies are focused |
| | Vow of Judgement | Blinding Radiance gives 1 Faith for each enemy it hits | No Faith | Generates Faith without requiring shared damage |
| | Vow of Mercy | Absolution also heals everyone it reaches for 10 | No heal | Retains value against teams with low crowd control |
| Sorcerer | Cult of Pavoni | Dust Form heals allies for 18 | 12 | Adds healing to a defensive reposition |
| | Cult of Raptora | Kine Shield lasts 1.5s | 1.2s | Covers delayed and repeated projectiles |
| | Cult of Corvidae | Sinking Sands returns 1s sooner for each curse it sets off, up to 2s | 7s cooldown | Rewards applying the Curse to multiple targets |
| Plague Surgeon | Gift of Rot | Pox Flask holds Festering for 4s | 3s | Maintains stacks when the target breaks line of sight |
| | Gift of Flies | A fly that latches onto nobody refunds half its cooldown | Full 6s | Reduces the cost of a miss against mobile targets |
| | Gift of Mending | Allies in the Restorative Cloud move 15% faster | No speed | Improves ally positioning while they are healed |
| Mandrake | Path of Venom | Shadow Jump's empowered strike adds a stack of poison | Damage only | Applies poison on engage |
| | Path of Balefire | Bursting Balefire takes 1.5s off its cooldown | 8s cooldown | Rewards engaging after a successful hit |
| | Path of Shadow | Shadow Veil lasts 6s | 5s | Extends the engage window against defensive teams |
| Skitarii Ranger | Marksman | A fully charged Transuranic Shot that hits takes 1s off Disengage, once per shot | 7s cooldown | Rewards accuracy with increased mobility |
| | Skirmisher | The first Galvanic burst after Disengage fires 4 rounds | 3 rounds | Increases damage while disengaging (+5) |
| | Trapper | Noospheric Snare can be planted 8m away | 6m | Allows area denial at greater range |

**Combinations to watch**

- **Path of Balefire with Twin Flames:** the refund should shorten one recharging charge only, or bolts could chain.
- **Path of Shadow with Veilwalker:** a full Veil recovers 30 health instead of 25. Fine on its own, but it rewards hiding.
- **Path of Shadow with Unseen Passage** (*new*: Shadow Jump extends an active Shadow Veil by 1.5s): up to 7.5s of stealth.
  Limit it to once per Veil, because the EX's return jump would otherwise extend it twice. Shadow Jump already keeps
  Shadow Veil active for every build, so the talent adds duration instead.
- **Cult of Raptora with Kinetic Ward:** a longer shield negates more attacks, and each one gives a barrier.
- **Recurring Sands with any cult:** it may be stronger than Long Pour and Borrowed Time, since it adds damage, control and a
  Curse. With Shifting Dunes both throws can grant Mending Sands charges; with Shared Fate the first throw spreads Curses
  and the second applies more.
- **Skirmisher with Galvanic Overload:** "lands all its rounds" must count four on the longer burst.
- **Vow of Judgement with Searing Light:** Radiance on two enemies plus one shared hit reaches the 3 Faith it needs.

## New talents

Every talent added with the trees, set against the stats and comparable upgrades at the time. "Now" is the value without
the talent. None has been playtested.
The scale used:

| Change | Usual size |
| --- | --- |
| Faster recharge | 25%, or a fixed refund on a hit |
| Longer crowd control | About +0.5s, less without a setup |
| Barrier | 20 damage for 3s |
| Movement speed | Always 15% for 2s (see build notes) |
| Longer duration or window | About +50% |
| Added damage | 6-8 per use |

**Khorne Berserker**

| Talent | Effect | Now | Basis |
| --- | --- | --- | --- |
| Butcher's Stride | Gorecleave hits grant 15% movement speed for 2s | None | Once per Gorecleave (7s) |

**Bullgryn**

| Talent | Effect | Now | Basis |
| --- | --- | --- | --- |
| Short Fuse | Minimum range 2.5m, detonation time 0.45s | 4m, 0.6s | Covers part of the Gauntlet's close-range weakness |
| Cluster Shell | Krak Shell releases a second explosion for 8 damage | None | Matches Haymaker's +8. One per full Grit |
| Suppression | Krak Shell's slow lasts 2.5s | 1.5s | Matches Bonebreaker's 2.5s |
| Good Catch | Chain Haul hits reduce its cooldown by 3s | 12s | 25%, as Headlong, but requires a hit |
| Get Behind Me | Chain Haul grants pulled allies a 20-damage barrier for 3s | None | The roster's usual barrier |
| Stubborn | Grit begins to decay after 6s | 4s | +50%. Loses value while he is blocking |

**Grey Knight Interceptor**

| Talent | Effect | Now | Basis |
| --- | --- | --- | --- |
| Blade Discipline | Empowered sweep range increased by 0.8m | 3.0m | 3.8m, against the Heavy Chainaxe's 3.5m |
| Closing Fire | Teleport Strike grants 30% bolter attack speed for 3s | None | About one additional shot (11 damage) per 10s |
| Aftershock | Ground slam repeats after 0.5s for 7 damage | 14, once | 50% strength; the repeat does not stun |
| Momentum | Slam hits reduce the next sweep's wind-up by 40% | 0.42s | 0.25s, inside the 0.6s stun |
| Rapid Overcharge | Overcharged Round's charge time reduced to 0.6s | 0.8s | 25%, close to Quickened Capacitors' 30% |
| Shockburst | Overcharged Round knocks enemies back 2m | None | As Shield Bash's 2m |
| Interceptor Order | Teleport Strike gains a second charge, 10s recharge each | 1 charge | As Servo-Leap's second Disengage |
| Binding Sigil | Consecrate's root lasts 1.75s | 1.25s | +0.5s on a 14s cooldown |
| Long Step | Counter teleport range increased to 11m | 9m | +2m |
| Clear Mind | Smite and Purifying Flame recharge 25% faster | 4s | 3s. Replaces a shorter focus, which gave a Purifier nothing |

**Psyker**

| Talent | Effect | Now | Basis |
| --- | --- | --- | --- |
| Lingering Charge | Charged lasts 9s | 6s | +50%. Outlasts Chain Lightning's 5s and Discharge's 7s |
| Heavy Third | Third Stave Sweep knocks back 3m | 1.8m | As Haymaker's 3m, but on a combo step |
| Kine Surge | Kine Slam's cooldown reduced by 1s per enemy hit (max 2s) | 6s | As the Cult of Corvidae |
| Quick Snap | Discharge's wind-up reduced to 0.3s | 0.5s | Still visible to enemies |
| Overload | Cripple stuns Charged enemies for 2s | 1.5s | +0.5s on a 13s cooldown, and needs a setup |
| Scorched Step | Warp Step's fire radius increased to 2.7m | 2.2m | About 50% more area |
| Backlash | Psychic Barrier knocks enemies within 3m back 2.5m when destroyed | None | As Kine Shield's 2.5m. Not on expiry |
| Slip the Chains | Warp Step removes slows and grants 15% movement speed for 2s | None | Alternative to Warp Ward's 35 shield |

**Skitarii Ranger**

| Talent | Effect | Now | Basis |
| --- | --- | --- | --- |
| Fast Arming | Noospheric Snare arms in 0.5s | 1s | Makes it usable against an approaching enemy |

**Mandrake**

| Talent | Effect | Now | Basis |
| --- | --- | --- | --- |
| Unseen Passage | Shadow Jump extends an active Shadow Veil by 1.5s | None | Once per Veil |
| Lingering Shade | Shadow Jump's empowered strike lasts 5s | 3s | Same +10 damage, with more time to land it |
| Deep Rend | Shadow Rend stuns for 1.6s from stealth | 1.25s | +0.35s, less than Overload's because it needs less setup |
| Ghost Step | Leaving Shadow Veil grants 15% movement speed for 2s | None | The same boost as Shadow Veil's EX |
| Slip Free | Umbral Riposte removes slows, bleeds and burns | None | Alternative to Shade's Embrace's 20 barrier |

**Thousand Sons Sorcerer**

| Talent | Effect | Now | Basis |
| --- | --- | --- | --- |
| Cursed Return | Kine Shield's returned projectile applies the Curse | None | The normal Curse: 10 damage after 3.5s |
| Brittle Glass | Dustglass applies the Curse when broken | None | The normal Curse. Not on expiry |
| Shared Fate | Curses triggered by Sinking Sands spread to one uncursed enemy within 4m | None | The normal Curse: 10 damage. Rewards grouped enemies, where Hastened Ruin rewards a single target |
| Long Pour | Dust Form's range increased to 10m | 8m | +25%. Travel time stays the same |
| Borrowed Time | Weaver of Fates on an ally also reduces your cooldowns by 15% | Ally only, 25% | Below the ally's share |

Recurring Sands (formerly Echoing Hourglass) moves from the Cult of Corvidae to the shared Time row, so any cult can take
it. Its effect is unchanged. It replaces Quicksand, which goes into reserve: a longer Sinking Sands snare (1.5s, up from 1s).

**Ork Nob**

| Talent | Effect | Now | Basis |
| --- | --- | --- | --- |
| More Dakka (Shoota) | Spread reduced to 14 degrees | 20 degrees | Same 36 maximum, from further away |
| Runnin' Dakka (Shoota) | Movement speed while firing increased to 85% | 60% | Rewards closing in while firing |
| Get Pinned! (Shoota) | Hitting one enemy with 8 or more of the 12 bullets slows them by 30% for 1.5s | None | Shield Bash slows by 30% for 2s. Applies once per use, and needs close range or good aim |
| Hotter Burna (Burna) | Burning lasts 4.5s | 3s | +6 damage |
| Burny Bombz (Burna) | Stikkbomb burns a 2m area for 3s, 6 damage per second | None | Below the Grey Knight's ground fire (8 for 4s). One area per throw: a Bundle lights it under the middle bomb |
| Extra Crispy (Burna) | Burning also reduces healing received by 30% while it lasts | None | Balefire's 30% for 4s. Needs the full 1s of exposure |
| Fasta Rokkits (Rokkit) | Projectile speed increased by 30% | 13 m/s | 17 m/s, still slower than most projectiles |
| Tank Busta (Rokkit) | 2.5x damage to shields, 50% armour penetration | 2x, none | Whetted Edge has 2x and 70% |
| Danger Close (Rokkit) | 6 additional damage to enemies within 4m of him | None | Rewards firing from melee range |
| Itchin' to Krump | The choppa charges in 6s | 8s | 25%, as Headlong |
| Keep Runnin' | 'Ere We Go! can hit a second enemy, for 12 damage | 1 enemy | Never the same enemy twice |
| Bigger Boomz | Stikkbomb's radius increased to 3m | 2.4m | About 55% more area |
| 'Eavy Armour | 30% of damage taken is deferred to the Pain pool | 20% | Rewards uptime; focused without hitting back, he still takes it all |
| Shrug It Off | The Pain pool lasts 4.5s | 3s | More time to remove it by dealing damage |
| Come On Then! | 'It Me!'s guard lasts 1.5s | 1.2s | As the Cult of Raptora |

In reserve: Proper Krumped (Krumped lasts 4s, up from 2.5s) and Longer Chain (Klaw Grab reaches 7.5m, up from 6m).

**The Ork Nob's guns**

Row 1 chooses the gun bolted to his klaw, on RMB. Big Choppa, the power klaw and the rest of his kit are the same in
every build.

| Gun | Attack | Cooldown | Rewards |
| --- | --- | --- | --- |
| Kustom Shoota (current) | 12 bullets of 3 over 1s in a 20 degree cone, 12m | 5s | Close range against one target |
| Burna (*new*) | A 40 degree cone to 4.5m for 1.5s, moving at 60% speed: 24 damage. 1s of exposure applies burning (4 per second for 3s) | 6s | Melee uptime on several targets. 36 in total, as the Shoota |
| Rokkit Launcha (*new*) | A rocket that explodes on impact or at the end of its range: 28 damage in a 2m radius, 12m range, 13 m/s, 0.35s wind-up, double damage to shields | 7s | Grouped or shielded enemies |

Notes on the Rokkit Launcha:

- **Counterplay:** the rocket is slow and visible (the Psycannon's shell flies at 15.5 m/s, the Psyker's bolt at 23.4), and a
  miss costs the longest cooldown of the three. Klaw Grab's snare is his way to guarantee one.
- **'It Me! readies whichever gun he carries**, as it does the Shoota. A catch then gives a Krump and a rocket: 56 damage if
  both land. If that is too much, the counter should refund half the Rokkit's cooldown instead.
- **What counts as a shield:** anything that soaks damage, such as barriers, Psychic Barrier, Warp Ward and Ward of Plague. The
  Bullgryn's Brace blocks instead of soaking, so it takes no extra damage, but area damage already gets through it.
- **It also breaks Dustglass faster.** That shell soaks damage too, so his rockets free an enemy his own Sorcerer has encased.

## Open questions

1. **What happens to "each upgrade category builds one playstyle"?** Row 1 now carries the playstyle, while rows 3 and 4
   answer the enemy team. The rule in `CLAUDE.md` still has the old wording.
2. **How much does everyone's power rise?** Full builds from round 1 probably mean another pass on health and damage.

## Build notes

- A build is a bit mask in `UpgradeState`: one bit per card, the starting weapon or path included. Mask 0 is the base kit.
  Bits are appended, never renumbered, and must stay below 32.
- **The server decides.** A player's choice goes to the server alone, which checks it with `TalentTree.Resolve` (one card per row,
  a row 2 that matches row 1, one change between rounds) and publishes every build as the round starts. Teammates are told earlier.
- **Speed boosts must be 15%.** `Hasted` syncs only on or off, and the server's copy assumes `DefaultBonus`. Any other value
  makes the server correct the player's position, unless the amount is synced too.
- **Refunds decided by the server** (a Balefire burst, a Curse set off) reach the owner's cooldown through
  `Ability.RefundFromAuthority`. A teammate's speed boost goes through `Hasted.Grant`.
- The last build is saved on the player's machine (`SavedBuilds`). Presets are
  in `TalentPresets`, and the menu screen is `TalentLibrary`. A preset whose tree has changed since is kept but can't be loaded.
- The network parts need a test with a host and a joined client.

## What to watch in play

It works if players change a row in some rounds but not all. Never changing means the options are too alike or one is always
best; always changing means the counters are too strong.
