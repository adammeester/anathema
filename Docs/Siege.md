# Siege

A co-op mode for one to five players: defend a shrine on a map of its own, destroy the gates enemies come through, and beat
the final bosses that follow. Nothing else wins a run. Heroes gain levels and gold from every kill, buy equipment at a shop on the map, and
earn upgrades to their abilities by killing bosses. Two special events take them out of the lanes, and up to twice they can vote for a
duel over an artefact. A run is meant to take 20 to 30 minutes. Five difficulty tiers and waves without an end after a victory are there for more.

Champions start a run as they are in the arena, with up to three passives the player has unlocked for them (Champion passives).
What they gain during a run lasts for that run only. What stays is the player's account: experience and Sigils.

The common enemies have animated models and names (Themes), and so have the bosses of waves 5 and 10 and the Tyrant. The other final
bosses, gate wardens and the enemies of events are still placeholders built from primitives. No names or text in this mode refer to
the Warhammer setting. Two ways of drawing the common enemies are in the game until one is chosen: see Two drawings.

Numbers marked * are being balanced: the constants named beside them are what counts.

## Playing it

- **Alone:** main menu > SIEGE > SOLO > PLAY SOLO > pick a champion > START RUN. No name, server or connection is needed.
- **Together:** main menu > SIEGE > 2, 3, 4 or 5 > HOST LOBBY opens a lobby on the server that is already set to
  Siege and to that party size. The others choose JOIN on the same page, whatever the size. The page remembers the last size.
- **Party size** is the number of players the run is for. The run starts once exactly that many are in the lobby and all are
  ready. The leader changes it in the lobby with PARTY SIZE, never below the players present, and every change un-readies
  everyone. Whoever would be one too many is turned away with the reason. A leader who switches an arena lobby to Siege gets
  the number of players present.
- When someone leaves, their place stays open: during a run the others play on, and back in champion select the leader either
  waits for a player or lowers the size. RETRY plays with whoever is left.

### Playtests

**Anathema > Build Playtest** makes a development build in `Builds/AnathemaPlaytest`. In it, and in the editor, two keys lead
straight to the final bosses. They work alone, during the break before wave 1 (`SiegeGame.TestStart.cs`):

| Key | The last gate fell on wave | What the hero has |
| --- | --- | --- |
| `F5` | 14: Tyrant, Gatemaster | Level 16, about 6,150 gold and 7 upgrades to choose |
| `Shift` + `F5` | 4: all four | Level 7, about 1,550 gold and 3 upgrades to choose |

The gold and experience are what those waves, the gate wardens and the events between them pay. Artefacts are missing, since they are
won in duels, so a hero of a full run is a little stronger. There are five minutes for the upgrades and five for the shop; `G` starts
the fight. Nothing of such a run is saved: no Sigils, records, unlocks or first win.

### Two drawings

The common enemies are the same monsters at the same size in both; one of the two is to be removed once it is decided.

| Drawing | What it is | Files |
| --- | --- | --- |
| `Baked` (the default) | No skeleton: every pose is read from a texture, and all enemies of a model are drawn in one go. A fallen enemy is gone at once | `SiegeModels`, `Resources/Siege/Enemies` |
| `Skeletal` | A skeleton and its own mesh for each enemy. A fallen one collapses for three quarters of a second | `SiegeMonsterVisuals`, `SiegeMonsterAnimator`, `Resources/Siege/Monsters` |

- `F10` switches in the middle of a run, in the editor and in playtest builds, for whoever plays alone or hosts.
- `-siegeDrawing skeletal` on the command line, or `SIEGE_DRAWING=skeletal` in the environment, starts with the other one in any build.
- It is `SiegeFigure.Drawing` in the code, changes only what this machine shows, and touches no hit, size or timing.
- The Breaker, the Herald and the Tyrant have their skeletons in both.

What a frame takes with everybody in sight, the median over the four themes (in brackets: nine frames in ten are quicker than this):

| Enemies alive | `Baked` | `Skeletal` |
| --- | --- | --- |
| None | 2.2 ms (2.5) | the same |
| 60 | 3.0 ms (3.3) | 14.1 ms (15.8) |
| 108 | 3.6 ms (4.0) | 22.5 ms (26.4) |

Measured by `SiegeModelShots` in a development build without a window, every frame drawn at 1920 x 1080 with 4x anti-aliasing, on an
i7-14700KF with an RTX 4080 and no other Unity running. The Hunt is the dearest theme with skeletons: 26.3 ms with 108.

### Game settings

Two choices about the coming run, made by the leader (alone, that is the player). Without a change a run has three lanes and duels.
They are in two places, which always show the same choice:

- **On the Siege page of the main menu**, between the party size and PLAY SOLO or HOST LOBBY, with every option in sight. JOIN shows none:
  the leader of that lobby has set them.
- **In champion select**, as GAME SETTINGS to the left of START RUN or READY. The button says what is set and opens a panel that explains
  it. Whoever joined can read the panel but change nothing. For a party on a screen narrower than 16:9 the button is at the top right
  instead, as the party's places need the room.

Settings that are not the default are marked as such in both places, and named under the title as the run begins ("1 LANE", "NO DUELS").
The menu during a run (Esc) lists the difficulty, the lanes and duels.

| Setting | Choices | What it does |
| --- | --- | --- |
| Lanes | 1, 2 or 3 (the default) | How many lanes the map has. The ones in use are always the first: blue, then green, then gold |
| Duels | On (the default) or off | Off, no vote offers a duel of any kind. Survival and Gold Rush stay |

- **A lane that isn't in use is not on the map at all:** no floor, no walls, no gate, and nothing comes from there. Those in use all
  work alike.
- **Fewer lanes don't mean fewer enemies.** A wave is as large as ever and arrives in the same time, through fewer gates.
- **Without duels there are no artefacts,** as nothing else gives any. Every vote then has two gambles beside Steady.
- **Changing a setting un-readies the party.** The choice is remembered on the leader's machine for the next run or lobby they
  open.
- **The game is balanced for three lanes with duels.** Fewer lanes, and runs without artefacts, have been neither balanced nor
  playtested.

## The map

The shrine stands in the middle of a round plaza. Up to three walled lanes lead out from it, blue, green and gold, each to the
gate its enemies come through; an open gate glows red. Wave 1 uses one gate, the waves up to the first boss two, and every wave from then on all three
(`SiegeTuning.OpenGates`), except those whose gate has been destroyed (Gates), and never more than there are lanes (Game settings). During the break, arrows point to the gates of the
coming wave.

The merchant has a room off the plaza, between the blue and the green lane. Enemies don't pass through it, but they follow a
hero in, so it is no shelter. Nobody can leave the floor: walls stop walking, leaps look for clear ground, and `SiegeMap.HoldInside` catches whatever slips through.

The scene, `Siege.unity`, is generated: **Anathema > Rebuild Siege Map**. It never comes up in the arena rotation.

## A run

Waves go on until the final bosses have fallen or the shrine has. Every fifth (`BossEvery`) is a boss wave: the Breaker on 5, the
Herald on 10, one of five final bosses on 15 (see The boss of wave 15), and then the same three steps again. Enemies grow evenly up to wave 15 (`WaveCount`) and by 8% a wave,
compounding, from there on (`EndlessPerWave`). Between two waves:

1. **Upgrades**, only if a boss fell during the wave: two for each player per boss (`BoonPicks`). See Upgrades.
2. **Event**, after waves 3 and 9. See Events.
3. **Vote** on the coming wave's risk, or for a duel when one is offered. It ends as soon as everyone has voted. Boss waves have
   no vote.
4. **Break** of 12 s* (`BreakSeconds`; `FirstBreakSeconds` before wave 1) to go shopping. `G` readies up, and the wave
   starts at once when every living player has. Alone, that is one press. The walk to the merchant and back takes 10 s, and the
   enemy needs as long to reach the plaza. The shop is open during waves too.

Living players recover part of their health when a wave is cleared (`WaveHeal`), and elites and bosses drop orbs that heal
a share of maximum health (`OrbHeal`).

**The run is won only by beating the final bosses**, who come once every gate is destroyed: see Gates and the final bosses.

**The run is lost only when the shrine's health reaches 0** before the last of them has fallen. A fallen player returns beside the
shrine after 20 s (`RespawnSeconds`) at full health, on every wave, whether or not the wave ends in the meantime. They keep
their level, gold, equipment and upgrades, and can still choose and vote. Only a curse changes the delay.

### Larger parties

Larger parties face more enemies in every wave, and bosses and elites with more health. Each player who joins adds more
than the one before (`SiegeTuning.CountScale`, `BossHealthScale`). Ordinary enemies keep their health.

| Players | Enemies per wave | Boss health | Elite health, in ordinary brutes |
| --- | --- | --- | --- |
| 1 | x1 | x1 | 2.5 |
| 2 | x1.6 | x1.8 | 4.5 |
| 3 | x2.4 | x2.9 | 7.25 |
| 4 | x3.4 | x4.3 | 10.75 |
| 5 | x4.6 | x6 | 15 |

### The crowd

A wave is mostly swarmers: weak melee enemies that fall to one or two hits. Every ordinary wave adds more enemies than the one before
did (`CrowdFirst`, `CrowdPerWave`, `CrowdFaster`): about 9 on wave 2 and 31 on wave 14, which brings 300 for a lone player, seven times
as many as wave 1. Past wave 15 each wave adds about 33 more, without an end. Marksmen and brutes stay
few, so that their marks can still be read. Enemies come in packs, side by side through one gate at a time, spread evenly over the
time the wave takes to arrive, which grows by a second a wave up to wave 15. A pack is 6 on wave 1, 16 on wave 8, 30 on wave 14 and never
more than 36 (`PackSize`), in rows of six at most. How many may
be alive at once (`MaxAlive`) grows with every wave, without an end, and by 35% of a lone player's share for each further player: alone 60 on
wave 1, 164 on wave 14 and 212 on wave 20, for five players 144, 394 and 509. The rest wait at the gates until a whole pack has room. A boss walks in alone, and its crowd
follows over a minute (`EscortSeconds`).

| Ordinary enemies* | Wave 1 | Wave 14 | With the bosses | Whole run | For each player |
| --- | --- | --- | --- | --- | --- |
| Alone | 42 | 300 | 53, 113, 199 | 2,151 | 2,151 |
| Two players | 67 | 480 | 85, 180, 319 | 3,440 | 1,720 |
| Three players | 101 | 719 | 128, 270, 479 | 5,160 | 1,720 |
| Four players | 143 | 1,019 | 181, 383, 678 | 7,310 | 1,828 |
| Five players | 193 | 1,379 | 244, 518, 917 | 9,892 | 1,978 |

Past wave 15, alone: 365 on wave 16, 430 on wave 18, 297 with the boss of wave 20, 493 with that of wave 30.

The size of a crowd is set apart from what a wave is worth. The budget (`BudgetFirst`, `BudgetPerWave`) decides the marksmen, the brutes
and the pay, and the swarmers share what is left of it (`ShareOf`), so more of them pay the same together. They also share their strength:
their health and damage are held back from what growth would give them, to 55% on wave 5, 43% on wave 14 and 41% from wave 15 on
(`SwarmerStrength`). A swarmer has 11 health on wave 1 and about 13 on wave 14, and hits for 4 and about 6.

**Their blows at the shrine don't get lighter; they grow** (`SwarmerShrineDamage`), to 2.6 times the first wave's on wave 14. A late
horde asks a hero to hit many at once. Whoever can't lets some through, and that shows on the shrine (Balance so far).

What stood on the field at once when a late wave was 172 enemies, measured with a stand-in that hits up to three enemies every 0.45 s, for
one player on three lanes, the average of five seeds (`SiegeHordeWaveTests` plays the same waves):

| Wave | 1 | 4 | 6 | 8 | 9 | 11 | 12 | 13 | 14 |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Usually, before → now | 12 → 12 | 13 → 19 | 14 → 25 | 17 → 29 | 17 → 32 | 20 → 37 | 17 → 33 | 17 → 38 | 22 → 42 |
| At most, before → now | 13 → 13 | 18 → 29 | 20 → 35 | 25 → 44 | 24 → 48 | 27 → 53 | 28 → 49 | 27 → 58 | 32 → 62 |

A hero who never steps aside loses about as much health as before up to wave 10. On waves 11 to 14 they lose two to three times as much,
nearly all of it to marksmen and brutes, who live longer behind a larger crowd. The less a hero hits at once, the more they feel it.

Enemies stand round whoever they are after. A blow reaches only so far, so about fifteen swarmers find a place round the shrine and
ten round a hero; the others go round to a free side or wait behind them. Swarmers let a brute through. Enemies never block a
hero, who can walk out of a closed ring. A swarmer's small blows are marked fainter than everybody else's and lie under them, and
an unhurt swarmer shows no health bar.

## Events

Between two waves the players are taken to an arena of their own. No other timer runs meanwhile and the shrine can't be hurt. All
numbers are in `SiegeEventTuning`.

| Event | When | What to do | What it pays |
| --- | --- | --- | --- |
| Survival | After wave 3 (`SurvivalAfter`) | Stay alive for 60 s* against a giant that can't be hurt | 60%* of what the enemies of the wave before paid (`SurvivalPay`), to each player still alive |
| Gold Rush | After wave 9 (`FarmingAfter`) | Kill weak enemies for 45 s*. They never go for the shrine | Up to 90%* of what the wave before paid (`FarmingPay`), to each player for every kill |
| Duel, two players or more | When the party votes for one | Two players drawn at random fight each other for up to 75 s*. The others watch | The artefact the winner chose before it. Everyone else gets 30%* of what the wave before paid (`VersusPay`) |
| Duel, a player alone | When they vote for one | Defeat a champion within 75 s* | The artefact chosen before it |
| Mirror Duel, a player alone | The second one they vote for | Defeat the image of your own champion within 75 s* | The artefact chosen before it |

- **A duel is offered at random and voted on.** Each vote from the one before wave 6 on has a 50%* chance (`DuelChance`) to offer
  one in the place of one of the two gambles. It is held if it wins the vote, and the wave after it is then an ordinary one with no
  risk. One that was voted down can be offered again. There are two in a run at most, and the second, with the stronger artefacts, is
  offered before wave 11 at the earliest (`duelFrom`).
- **Never two in one break.** The votes right after Survival and Gold Rush offer no duel.
- **The leader can switch duels off** (Game settings). No vote offers one then, and the other two events are held as always.
- **How one goes:** 6 s at the shrine with the rules and the reward, or up to 15 s to choose one of three artefacts; 3 s in the arena
  before anything can be hurt; the fight; 4 s for the outcome. All four take five and a half minutes at the very most.
- **Everyone enters and leaves at full health** with every ability ready, and with no less energy than they came with. Whoever fell
  just before an event is back for it.
- **Falling costs what the event would have paid and nothing else.** It isn't counted as a death and there is no wait to return. A
  duel against a champion or an image whose time runs out is lost.
- **The next events are listed** at the right edge from the first break on, with their rules and rewards when pointed at.

**A duel between two players** is fought with their real abilities, as in the arena:

- Both are drawn anew each time, whoever fought in the last one, and each chooses an artefact to fight for.
- Levels, equipment and upgrades count: each hits as hard as they hit anything else, against the other's health and armour. Effects of
  items, upgrades and passives that look for an enemy of the siege find none, so Skybreaker strikes nobody and an Answering Shield only
  blocks.
- They stand on opposite sides of the arena and can't use abilities until the countdown ends.
- The first to fall loses. When the time runs out, whoever has the higher share of their health left wins; the same share wins nobody
  anything.
- Whoever leaves during the fight loses it. If one leaves before it, the duel is drawn again from those who are left.
- The others stand at the shrine, where nothing can happen to them. Their camera follows one of the two, and a click switches to the
  other.
- There are none in endless waves. They pay the account nothing of their own: the wave an event follows was paid as it ended.

**The giant** can't be hurt, moved or held, and answers to nothing but the ground it marks (`GiantBrain`). It never uses the same
attack twice in a row, and each third of the minute shortens its pauses and adds to every attack; in the last, rocks also fall
during the others. A blow takes 20 to 27% of a hero's health on wave 4.

| Attack | Marked | Way out |
| --- | --- | --- |
| Slam | A heavy circle of 5 m on whoever is near, 1.9 s | Walk out, or turn it aside |
| Charge | A heavy lane 5 m wide through whoever is far away, 1.4 s | Step aside |
| Rocks | 2.2 m under every player and some beside them, 1.2 s, two to four rounds | Keep moving |
| Rings | From the middle of the arena: all but the 6.5 m at its feet, then those, or the other way round | In, then out |
| Cracks | Eight lines from its feet to the edge, 1.9 s, then eight through the gaps | Stand between two |

Before it marks anything it works out whether every player can still walk to safety at the slowest champion's pace, 0.3 s after
noticing, whatever else is on the ground (`WayOut`). If somebody can't, it does something else.

**The stragglers** of Gold Rush have at most 60% of a swarmer's health, run at the nearest player from every side and step back after
a blow. There are 134 for one player, whatever the waves around it bring (`FarmingCount`), and more for a larger
party. They arrive over 36 s, and at most 60 stand at once (`FarmingAlive`). Somebody who hits one at a time gets about three quarters
of them, somebody who hits two gets all.

**The champion and the image**, whom a player meets alone, fight one player as another player would (`DuelBrain`): they circle at the edge of their reach, aim ahead of
somebody who runs in a straight line and punish somebody who stands still for 1.5 s. Every blow is marked for at least 0.65 s, and
after a heavy one they stand open. Their health is what a hero deals to one target in 40 s (the champion) or 42 s (the image) on
that wave (`HeroDamage`: 40 a second on wave 7, 70 on wave 13), so a duel takes about as long whenever it is held.

| The champion | Used when | Way out |
| --- | --- | --- |
| Two cuts, every other time a thrust after them | You are within 3.4 m | Step back twice: the second cut is longer and narrower |
| Dash, heavy, 12 m long | You are more than 4.5 m away | Step aside, or turn it aside. It stands open for 1.1 s |
| Turn with the long blade, heavy, 3.8 m around it | You stay close | Back out. It stands open for 1.6 s |
| Three thrown blades | You keep more than 6 m away for 2.5 s | Stand between two |
| Dash, wide cut and turn in one | Below half health | The same, one after the other. It stands open for 2.4 s |

**The image** wears the player's own model, darkened and glowing in the champion's colour. It doesn't use the real abilities: those read
the keyboard and spend energy, and none of them marks the ground. `MirrorKits` gives each champion a basic attack with the reach its
stats file says, and three marked blows that resemble abilities of its own. A new champion needs a line there;
`EveryChampion_HasAnImageOfItsOwn` fails without one.

### Artefacts

A duel's prize, and the only way to get one. Before a duel whoever fights in it chooses one of three; without a choice in time
it is a random one. Numbers and texts are in `SiegeArtefactTuning`, the pictures under `Artefacts` in `siege_items.mjs`.

| Artefact | Duel | Numbers | Effect |
| --- | --- | --- | --- |
| Skybreaker | 1 | +10% LMB damage, +6% ability damage | Every 4 s an LMB hit releases lightning: five strikes of 30 on different enemies, each up to 6 m from the last and within 14 m* of the wearer. A strike that kills doesn't count |
| Ring of Command | 1 | +25 health, +5% LMB and ability damage | You and allies within 10 m deal 10% more damage, take 8% less and move 8% faster. Two don't add up |
| Answering Shield | 1 | +40 health, 4% damage reduction | Every 8 s the next hit on you deals nothing, and whoever dealt it takes three times as much |
| Horn of Echoes | 2 | +16% ability damage | A second after abilities other than LMB deal damage, 40% of the most any enemy took strikes it and everyone within 4 m again. Healing is repeated alike |
| Undying Mask | 2 | +100 health | Once per wave a killing hit leaves you at 50% health and immune for a moment; enemies within 7 m take 150 and are thrown back |
| Wellspring Orb | 2 | +8% ability damage, +8% attack speed | Every 10 energy spent throws a spark: 40 damage to an enemy within 10 m, 4 healable health to you and allies there |

- They have two places of their own (`SiegeItemSlot.Artefact`), so nothing comes off for one, and they are worn
  beside the one unique item.
- They can't be bought, sold or put into the bag, and the merchant's advice leaves them out.
- The first duel's are worth about what a finished item of tier 3 does beside its numbers, the second's about a unique item's.

## Gates and the final bosses

The gates at the ends of the lanes can be destroyed (`SiegeGateTuning`, `SiegeGame.Gates.cs`), from the first wave on. Doing so costs
time away from the shrine, releases a strong enemy and makes the others stronger. Once all of them are down the final bosses follow.

**When to do it is the team's decision.** The final bosses are as strong on wave 2 as on wave 16. Going for them early is allowed and
meant to be extremely hard, but not ruled out: the fight is long and two blows kill, yet players who avoid nearly everything can win it.
Nothing holds the finale back, no level, item or event; whoever goes early misses the events still to come. Waiting doesn't win either:
no wave ends the run, and enemies keep growing. So the players have to judge when they are strong enough. During every break the gate
panel says how much health the final bosses have, how much harder they hit than the coming wave, and that they are meant for heroes of
about level 19 (`FinaleLevel`).

| State | When | What players see |
| --- | --- | --- |
| Open | While a wave comes through this gate | It can be damaged; its health is over it and in the panel |
| Closed | In a lane the wave doesn't use, once the whole wave is on the field, and between waves | It can't be damaged. Damage already done stays |
| Sealed | After a victory | It can't be damaged any more |
| Destroyed | From its fall until the run is won | The lane is closed: see below |

- **Health** is 2,000* (`GateHealth`), times 1.8, 2.9, 4.3 and 6 for two to five players like a boss's, and the same on every wave. When the
  number of players changes, it is fitted at the start of the next wave and keeps its share. Damage over time counts, crowd
  control does nothing. A gate gives no gold.
- **Its lane is closed for the rest of the run.** After the warden, nothing comes out of it again: no wave, no boss, no final boss and
  nobody they call. The enemies still to come use the other lanes, so a wave is as large and pays as much as before. On waves 1 to 4, which don't use every lane, another one takes its place. Ground to hold
  is never marked in a shut lane, and moves to another when its gate falls, with its progress.
- **A closed lane shows as one.** The announcement is "BLUE LANE CLOSED". Its fires go out and its colours turn grey (`SiegeLanes.Darken`),
  crossed bars lie on the floor of its mouth with BLUE LANE CLOSED written on them (`SiegeLaneClosure`), the gate panel says CLOSED, and
  during the break a grey arrow says so beside the arrows to the lanes in use. What breaking a gate does is in the panel from the first
  break on, in short during a wave, and over the gate itself.
- **Enemies are stronger for the rest of the run:** each destroyed gate adds 15%* (`EnemyGrowth`) to their health and damage, about as much
  as the next one or two waves would. Enemies already on the field keep their health, but deal the higher damage at once. It counts for
  gate wardens, ordinary bosses and the enemies of events, not for the final bosses, and not for damage to the shrine, which has to outlast a lone player's
  respawn. Kills pay the same.
- **Another theme of enemies attacks from then on** (`SiegeThemes`); see below. The banner names it.
- **A gate warden comes out.** It heads for the shrine and fights only those in its way. It is a boss with a bar of its own, but leads
  nothing: the wave goes on without it, it doesn't fall with the wave's boss, and the wave lasts until it has fallen. It pays each player 75%* of a boss's gold and experience
  (`WardenReward`) and one upgrade (`WardenPicks`), chosen when the wave is over, and drops an elite's orbs.
- **Wardens don't get easier by coming early.** The first is as strong as on wave 8, the second as on wave 11 and the third as on wave 14
  (`WardenStrength`), or as on the wave it comes out on if that is later. From 1,200* health on wave 1 (`WardenHealth`) that makes about
  2,700, 3,700 and 4,900 for one player, with what the gates add: as much as a boss.
- **The last gate** ends the attack: ordinary enemies still to come are called off and paid for in full, elites and bosses come out at
  once, together with the warden. When everything on the field has fallen, the final bosses follow.

**Themes.** The common enemies belong to one of four themes, by how many gates have been destroyed in the run:

| Gates destroyed | Theme | Swarmers | Marksmen | Brutes | Elites |
| --- | --- | --- | --- | --- | --- |
| 0 | The Ashen Choir | Cinder Knives, Tollguard | Rotshot, Frostwick | Iron Abbot | Veil Mother, Knife Saint, Toll Bastion |
| 1 | The Rift Brood | Briarling, Coalreaver | Riftbloom | Undertow | Tidecrusher, Furnace King, Bloom Regent |
| 2 | The Wild Hunt | Cindermaw, Pitweaver | Spinebile, Veilskate | Goreplough | Rimehart, Ashfang, Broodspire |
| 3 | The Fell Court | Knife Saint, Ashfang, Toll Bastion | Rotwarden, Winter Oracle, Night Sail, Bile Crown | Furnace King, Tidecrusher, Broodspire | Bloom Regent |

- Each theme has its own health and speed (`SiegeThemes.HealthScale`, `SpeedScale`), against the Ashen Choir's: the Rift Brood is slow
  and tough (swarmers 14 health on wave 1 at 3.7 m/s, the others 10% more health and 10% slower), the Wild Hunt fast and fragile
  (swarmers 8 at 5.3 m/s, faster than a champion walks; the others 15% less health and 20% faster), and the Fell Court has tougher
  swarmers (12) at the usual speed.
- How a common enemy fights goes by its theme too (`SiegeBrain.ForGrunt`); see the next table.
- Width, the height attacks hit, how many come and what a kill pays go by the kind alone.
- An enemy keeps the theme it came with. Whatever comes after a gate's fall has the new one, a boss's reinforcements included.
- After the last gate no ordinary wave follows, so the Fell Court is seen as the elites called out by its fall, the final bosses'
  reinforcements and the endless waves after a victory. Its creatures also come as the elites of the other three themes.
- Bosses, gate wardens and the enemies of events belong to no theme.
- Which of a kind's models an enemy has goes by its number, so every machine shows the same. The theme travels with the spawn
  message: a joined machine may not know yet that a gate has fallen.

**How each theme fights.** Each tests something else. One enemy with nobody near wears the shrine down as fast as the Choir's of its kind.
Against a hero they are meant to cost about as much health as the Choir's to somebody who fights and dodges, so not all of them do
as much to somebody who only stands there (see "What a bot lost to each theme" below).

| Theme | Swarmers | Marksmen | Brutes | Elites |
| --- | --- | --- | --- | --- |
| The Ashen Choir: the basics | A short swing | One bolt down a line | A slam that throws people back | The same slam |
| The Rift Brood: holding ground | A slower, wider swing | Lob a blast at the hero's feet, over scenery | One wide claw that drags people up to them | The claw, then a slam all round where it has dragged them |
| The Wild Hunt: dodging and reacting | Spring down a narrow lane | Two quick bolts, the second aimed anew, then on to another spot | Charge down a lane and through whoever is in it; close up they gore | Charge, turn round and charge again |
| The Fell Court: reading patterns | The Choir's swing | A fan of three bolts with room between them | A slam, then a ring round it: out, then back in | The same, then a wider slam: out again |

- **Every attack can be walked out of** at the slowest champion's pace, 4.8 m/s, though not every swing of a whole crowd. After its
  attack a brute stands open for 1.3 s or longer, an elite of the last three themes for 1.5 to 2 s.
- **Lobs never close the way out.** Blasts at heroes lie on the very same spot, three at most, or 5.2 m or more apart (`BroodLobberBrain.Spacing`).
- **A charge strikes as the brute arrives,** not as the lane fills, so a counter is timed on the brute itself. A root before it sets off
  calls off a spring or a charge.
- **A Court slam aimed at the shrine has no ring** while no hero is near.
- **Court brutes and elites take turns.** None begins a slam at a hero while another's slam and rings are still running within 7.9 m of where it
  would strike (`Outer + Slam`), because the safe ground of one would lie under the other's ring. Only the last 0.4 s of a pattern may be shared
  (`Overlap`), so the next slam strikes 0.7 s after the ring: whoever stood in the safe middle still walks out of it. Of those who wait, the one that struck longest ago
  goes first. A pattern cut short by a stun, a shove, a counter or death frees the others at once. Slams at the shrine neither wait nor
  hold anybody up.
- A stun, silence or shove, or the owner's death, ends everything it had begun, the marks that lie apart from it included.

**Damage before growth.** An elite's blows do another 1.3 times as much (`EliteDamage`). Swarmers and shrine damage are left out.

| | Marksman | Brute | Elite |
| --- | --- | --- | --- |
| The Ashen Choir | 12 | 30 | 30 |
| The Rift Brood | 7, every 3.1 s (the Choir's every 2.5 s) | 30 | 15, then 24 |
| The Wild Hunt | 7 and 7 | 28 for a charge, 30 for a gore | 18 for each charge, 30 for a gore |
| The Fell Court | 7 a bolt; 12 for the lines of a fan aimed at the shrine | 28, then 16 for the ring | 26, 14 for the ring, 26 |

**What a bot lost to each theme.** Alone against the same waves with four champions, health lost compared with the Choir:

| | Rift Brood | Wild Hunt | Fell Court |
| --- | --- | --- | --- |
| As the themes were first built (768 waves) | +57% | +27% | +48% |
| With today's numbers, but before the Court's brutes took turns (193 waves) | -12% | -6% | -5% |

- The second row rests on few waves, and its margins for the Hunt and the Court are wide: read it as "about the same", not as an order.
- Waves with the turns weren't compared in this way, and co-op wasn't measured at all.
- **Still open:** the Hospitaller loses clearly more to the Court than to the Choir, and the Brood's waves do about 16 to 25% more damage to the shrine.
- It is a bot. Whether each theme feels fair needs a playtest.

**The final bosses** are the bosses of waves 5, 10 and 15 that the run hasn't met yet (for wave 15 whichever of the five this run has, "Tyrant" in this table), in that order, and then the Gatemaster, who is
only seen here. Breaking the gates early therefore skips no boss.

| Last gate destroyed on wave | Final bosses | The run is won on wave |
| --- | --- | --- |
| 1 to 4 | Breaker, Herald, Tyrant, Gatemaster | 5 to 8 |
| 5 to 9 | Herald, Tyrant, Gatemaster | 8 to 12 |
| 10 to 14 | Tyrant, Gatemaster | 12 to 16 |
| 15 or later | Gatemaster | The one after |

- Each counts as a wave, for the account and for upgrades. They come without other enemies, one after the other, with an ordinary break before the first and 10 s* (`FinalePause`) before each of the others, after the upgrades have been chosen. There is no vote.
- **They don't come out of the lanes, which are closed by then.** Each appears on the plaza, 11 m from the shrine between two lanes
  (`SiegeMap.FinalePlace`), in another one of three places each time; its name marks the place during the break. The swarmers the
  Gatemaster calls climb out of the ground in the same three places. All this is the same on one, two and three lanes.
- **Their strength never depends on the wave** (`FinaleStrength`): health and damage are those of wave 15. Each has 1.5* times the
  health of that wave's boss (`FinaleHealth`), 8,100 for one player. The Gatemaster has 2.5* times as much (`LastBossHealth`), 13,500, and
  deals 25%* more damage than the others (`LastBossDamage`). Against the enemies of wave 3 they hit 2.7 times as hard, against those of wave 10 1.4 times.
- **No single blow kills from full health.** The heaviest takes 157, and the frailest champion starts with 175. Curses that raise damage
  stop at 165 for these bosses (`FinaleMostScale`). Every blow but the basic attacks is marked and can be walked out of: the red ring gives at least 1.8 s on
  every tier. While one of them channels, the ground within 5.5 m of it is free (`ChannelSafe`), and so is everything too far off
  to walk back from, so nobody needs a stun. Two bosses never channel at once.
- **They turn on the shrine for hitting a hero with a marked blow**, not every 24 s as ordinary bosses do, and while nobody is near them. Whoever a wall or a storm has sent away still counts as near, and for 4 s after it (`WalkBack`). Their blows then do
  twice* the usual damage to it (`FinaleShrine`). A blow meant for a hero doesn't hurt the shrine beside them, nor does the channel.
  So whoever leaves every mark can take as long as they need, as long as they keep what the bosses call away from the shrine.
- On tier 5 the boss before it returns beside each of them, except beside the Breaker.
- Beating the last one is the victory, whatever wave it is. If the shrine falls before that, the run is lost.

With fewer lanes (Game settings) all of this counts for the gates there are: on one lane the only gate is also the last one, so breaking it
closes the lane and brings the finale, with one warden as strong as on wave 8 and 15% stronger enemies until then.

After a victory, if the players go on, the gates are rebuilt and sealed for good, and endless waves use every lane again (ALL LANES OPEN AGAIN). What the destroyed gates gave
enemies stays.

## Kits in Siege

Some kits lean on an ally, or on moving an enemy that a boss doesn't allow. In a run these abilities do something more
(`Ability.SiegeRules`, set by `SiegeHero` for the length of a run). The arena is never affected, and the tooltip names the
difference (`SiegeKitText`).

| Champion | Ability | In Siege |
| --- | --- | --- |
| Hospitaller | LMB | When an enemy held by a beam dies, the beam moves to the nearest enemy within 7 m* (`MoveReach`) for the time it has left, Penance included. Burning enemies builds Faith, 1 per 20 damage* (`ZealDamagePerStack`) |
| Hospitaller | F | With no ally bound, the damage she takes herself feeds the burst |
| Sanguinary Guard | E | Also deals 12 damage* (`cutDamage`) to enemies within its radius, and can be used with only enemies in reach. If it heals no teammate, each enemy hit fills 6 Vitae*, for up to 4 |
| Sorcerer | Space | Heals him if it passes through no ally |
| Bullgryn | Q | Stuns a boss as a wall would |
| Bullgryn | E | Stuns a boss for 1 s* (`BossStun`) in place of the haul |

Bosses take 0.35 of any stun. No champion's healing mends the shrine: it would make a healer compulsory. Keeper's Covenant
mends the same amount for everyone.

Enemies aren't networked objects, so whatever names one to another machine sends its id (`NetPlayer.EnemyId`): counters,
the tether's targets and Soul Harvest.

## Risks

| Risk | What it adds | What it pays |
| --- | --- | --- |
| Steady | Nothing | Nothing |
| Elite Hunt | An elite brute (`EliteHealth`) | A bounty of gold for every player when it falls (`EliteBounty`), on top of its normal reward |
| Relic | A curse for the rest of the run | More gold and experience from every kill for the rest of the run (`RelicBonus`). Relics add up |
| Hold Ground | Stand on a marked spot for a time (`HoldSeconds`) | The shrine is mended (`HoldReward`), or hurt if the ground isn't held (`HoldPenalty`) |
| Duel, offered at random | A duel before the wave, which is then an ordinary one | An artefact for the winner. See Events |

## Difficulty

The leader chooses a tier in champion select, and it is kept for a retry. Tier 0, shown as Normal, is the run as described above.
Every tier adds one rule to those of the tiers below it (`SiegeDifficulty`), and the texts are written from the numbers.

| Tier | Adds | Account pay |
| --- | --- | --- |
| 1 | From wave 3, one brute of every wave without a boss is an elite. It replaces an ordinary one, and an Elite Hunt's bounty is never on it | x1.25 |
| 2 | A random curse from the start. It doesn't raise the gold and experience from kills, nor the account's pay for curses: only relics do | x1.5 |
| 3 | Breaks of 8 s* (`ShortBreakSeconds`), and waves arrive in 30% less time (`DenseArrival`) | x1.8 |
| 4 | Everything a boss's attack takes is 20% shorter: warning, recovery, the pause after it (`FastBossTime`) | x2.1 |
| 5 | From wave 10, the boss before it returns beside every boss, and beside every final boss but the Breaker, with 70% of its health (`SecondBossHealth`). The wave breaks only when both have fallen, and each earns its own upgrades | x2.5 |

A tier opens by winning on the one below it. Winning on a higher one a friend had opened counts for those in between. Unlocks
are kept on each player's own machine, so the server takes a leader's word for which tiers they have opened, but checks that
the tier exists and that the sender leads. If the leader changes in the lobby, the tier goes back to Normal.

## Endless

When the last of the final bosses falls, the run is won and recorded. Then everybody votes for 20 s (`GoOnSeconds`): going on
takes more than half of the players, and a tie or no answer ends the run. After that it lasts until the shrine falls. It stays a
won run, and the result screen shows the wave it reached.

- The last boss's upgrades are chosen first, then waves, votes, breaks and a boss every fifth wave go on as before. Past wave 15 the
  Breaker, the Herald and a final boss take turns, each as tough as wave 15's, and all five final bosses come up before one returns. Upgrades keep coming until none are left, then the choice is skipped.
- Every wave past 15 multiplies enemies' health, their damage and what they do to the shrine by 1.08 (`EndlessPerWave`), so they
  double every nine waves, whether or not the run is won yet. Heroes go on gaining levels, but each adds the same amount, so this
  overtakes every build.
- The count beside the wave's number starts at the wave of the victory.
- The horde goes on growing (The crowd), but the time it arrives over stays that of wave 15, or late waves would only take longer.
- The tier's rules still hold, and each further wave pays the account 6 Sigils times the tier.

### Balance so far

Measured with a bot that plays alone, reacts after 0.2 to 0.4 s and gets out of seven blows in ten. "Before" is the game with a third of
the enemies (5fa4a02), "now" the one with crowds. The same bot played both, with the same champions, seeds, cards and risks: 81 runs
each. The bot aims better than a beginner and never loses track of a crowd, so compare the two columns, tiers and champions, and
don't read the wins as a player's chances.
These runs are from before breakable gates, when clearing wave 15 won the run, and before the upgrades from bosses met the events with
their gold and artefacts. They don't have attributes and critical hits either. All of that has to be measured again.

Wins out of three runs each, before → now:

| Tier | Khorne Berserker | Psyker | Hospitaller | All, of 9 | Wave reached, on average |
| --- | --- | --- | --- | --- | --- |
| 0 | 3 → 3 | 2 → 0 | 3 → 3 | 8 → 6 | 15.0 → 15.0 |
| 1 | 3 → 3 | 0 → 0 | 3 → 3 | 6 → 6 | 14.7 → 14.6 |
| 2 | 3 → 3 | 1 → 0 | 3 → 3 | 7 → 6 | 14.9 → 14.4 |
| 3 | 3 → 3 | 0 → 0 | 3 → 3 | 6 → 6 | 14.4 → 14.2 |
| 4 | 3 → 3 | 0 → 0 | 1 → 1 | 4 → 4 | 13.4 → 13.2 |
| 5 | 2 → 3 | 0 → 0 | 2 → 0 | 4 → 3 | 13.4 → 12.6 |

Tier 0 again with six seeds and two more champions, averages of 30 runs:

| | Before | Now |
| --- | --- | --- |
| Won | 26 | 24 |
| Khorne Berserker, Psyker, Hospitaller, Skitarii Ranger, Plague Surgeon (of 6 each) | 6, 4, 6, 6, 4 | 6, 2, 6, 6, 4 |
| Kills, and for each minute of a wave | 294, 17 | 831, 48 |
| Swarmers that fall to one hit, waves 1 and 14 | 4%, 4% | 41%, 63% |
| Minutes, and those outside waves | 23.1, 5.9 | 22.1, 4.0 |
| Health lost in a wave, of the maximum | 39% | 40% |
| The same on waves 5, 10 and 15 | 48%, 89%, 73% | 66%, 114%, 84% |
| Deaths | 1.1 | 1.3 |
| Shrine at the end | 52% | 53% |
| Gold | 6,950 | 6,899 |

- **The run is about as hard as it was.** Over all 81 pairs the share of wins went from 70% to 65%, with an uncertainty of 3 points, and
  heroes lose the same share of their health. Boss waves take more than before, most late ordinary waves less.
- **Champions differ more than tiers do.** The Khorne Berserker gains from crowds. The Psyker dies more often (3.8 → 5.5 times a run).
  The Hospitaller, whose basic attack does the least damage, needs 89 s for an ordinary wave instead of 71 s, and falls earlier on tiers 4 and 5.
- Three runs a champion can't tell neighbouring tiers apart, but tiers 4 and 5 are clearly harder than tier 0.
- Six endless runs on tier 0 ended on waves 15 to 30 (15 to 29 before).

**Late hordes, a strong and a weak hero.** A bot alone on tier 0, started on the wave with the level and gold a run gives by then; averages
of two runs. Strong is a Haldren with all of that gold and upgrades that hit many. Weak is the same hero with a third of the gold and upgrades for one
target, and a Rook who only uses basic attacks.

| Solo wave | Hero | Enemies that reached the shrine | Shrine lost | Before: reached, lost |
| --- | --- | --- | --- | --- |
| 11 | Strong | 23% | 2.1% | 37%, 1.1% |
| 14 | Strong | 11% | 1.7% | 27%, 1.2% |
| 14 | Weak, upgrades for one target | 43% | 12.1% | 45%, 2.8% |
| 14 | Weak, basic attacks only | 55% | 16.3% | 31%, 1.8% |
| 18 | Strong | 18% | 5.4% | 44%, 2.2% |
| 18 | Weak, upgrades for one target | 48% | 16.8% | not measured |
| 18 | Weak, basic attacks only | 56% | 50.3% | not measured |

Nobody died in these runs. "Before" is the same waves at the size and strength they had then. The full balance check is still to come.

**Gates and final bosses**, measured with hordes, events and gates together: one hero alone, tier 0, one seed each for the Hospitaller, Khorne
Berserker, Psyker and Skitarii Ranger, before attributes and critical hits came in. The difficulty is intended and still has to be judged in a playtest. In the first table the bot
is given the fallen gates, without their wardens, to measure the final bosses alone.

| Finale begun after wave | How it plays | Won | Shrine at the end |
| --- | --- | --- | --- |
| 13, 14 and 16 (level 19 to 20) | Gets out of seven blows in ten | 12 of 12 | 25 to 77% |
| 8 (level 13 to 15) | Notices every blow after 0.2 s | 4 of 4 | 15 to 53% |
| 4 (level 7 to 11) | The same | 2 of 4 (Berserker, Hospitaller) | 36 and 48% |
| 4 | Notices every blow after 0.2 to 0.4 s | 1 of 4 (Berserker) | 40% |
| 4 | Gets out of seven blows in ten | 0 of 4 | |
| 4 | Is never hit (damage switched off) | 4 of 4, in 10 to 22 minutes | 95 to 100% |

All of this is from before bosses had basic attacks and has to be measured again.

The first and the fifth row are from just before final bosses stopped hurting the shrine with blows meant for a hero.

- **An early finale can be won, by playing nearly without mistakes.** Every shrine that fell did so after blows that landed.
- **Breaking the gates is the harder part for a lone player.** Of eight runs that attacked the gates themselves, four from wave 8 and four from wave
  12, one broke all three (waves 12, 13 and 22) and won, on wave 23. The others lost the shrine with one gate down. At level 17 to 20 a full
  gate takes 15 to 27 s of attacks, and the wave it falls on costs 10 to 88% of the shrine, half of it on average, with the warden's share.
  The bot attacks whenever the shrine has over 40% and doesn't choose its moment, so a player should do better.
- Co-op hasn't been measured. These runs are from just before brutes learned to slip out from behind a drum (`SiegeEnemy.Steer`), which concerns
  0.3% of the floor.

## Levels, gold and experience

Every kill pays every player in full, whoever landed it. Larger parties face more enemies, so each kill pays less and
heroes grow at the same pace alone and together. What a wave pays is in `SiegeRewards`; what a level costs and gives is in
`SiegeLevels`. Each level adds a little maximum health and attack damage (LMB), and points in three attributes. Ability damage
raises everything that isn't a basic hit, and healing and shields with it.

Experience is the bar under the abilities, with the level at its left end. Gold, attributes and all bonuses are in the lower
left corner. There is no highest level that a run can reach.

### Attributes

| Attribute | A point gives* | Primary attribute of | A bought rank gives* |
| --- | --- | --- | --- |
| Strength | 4 maximum health | Bullgryn, Khorne Berserker, Ork Nob | 4 points |
| Agility | 1.5% attack speed | Mandrake, Skitarii Ranger, Sanguinary Guard | 2 points |
| Intelligence | 1.5% ability damage and healing | Grey Knight, Hospitaller, Plague Surgeon, Psyker, Sorcerer | 4 points |

A level gives 2 points* of the champion's primary attribute and 1* of each other, and equipment adds more from the first wave on
(Attributes on items). A point does the above for every champion, wherever it comes from. All three count from 0 at level 1,
where a hero without equipment is exactly the arena's champion.

Points of the champion's own primary attribute raise LMB damage as well (`SiegeAttributes.PrimaryDamage`):

| Primary attribute | LMB damage per point* | Per bought rank* | Of a level's LMB damage, this makes* |
| --- | --- | --- | --- |
| Strength | 0.3% | 1.2% | 0.6% of 5% |
| Agility | 0.75% | 1.5% | 1.5% of 4.5% |
| Intelligence | 0.3% | 1.2% | 0.6% of 5% |

- It doesn't speed up levels: what the points give is taken out of a level's plain LMB damage, so a hero without equipment is
  as strong at every level as it would be without this. What it adds is equipment and ranks: items with the champion's own
  attribute are worth more to that champion than to others.
- An Agility hero gains a little less LMB damage per level, because it multiplies with attack speed.
- The other two attributes raise no LMB damage. A test player without a primary attribute gets none from any.

Once every ability is at its highest rank, ability points buy ranks of any attribute instead, in any order and without a last
one, so there is always something left to spend points on. Until then attributes only grow with levels and equipment. The abilities take 27
points, the Bullgryn's 22, so the first attribute rank comes at hero level 28 (his at 23): around wave 31* (his 25), in endless
waves. Click the plus beside it, or press Alt (or Ctrl) and 1, 2 or 3. A bought rank of Strength raises maximum health without
healing, unlike a new level, so saved points are no heal in a fight.

Attack speed has two limits:

| What counts | Agility heroes | Everyone else |
| --- | --- | --- |
| Levels and bought ranks (`MaxGrownAttackSpeed`) | +100%* | +60%* |
| Those and equipment together (`MaxAttackSpeed`) | +125%* | +125%* |

- Levels and ranks alone never reach +125%. An Agility hero needs another 25% from items, everyone else 65%, which takes the
  fastest weapon, helmet, armour, gloves, necklace and ring there are.
- Levels bring a hero to the first limit around level 35 to 41, sooner with ranks. In the fifteen waves nobody meets either: at
  level 15 an Agility hero has 42% from levels and everyone else 21%, and the fastest set adds 73%.
- More Agility still counts up beyond a limit, but raises attack speed no further. An Agility hero still gets its LMB damage, so
  ranks stay on sale. For everyone else it would do nothing, so no rank of it is sold. The panel shows MAX, and the tip and the
  shop say which limit it is.
- What a champion's own abilities add for a while comes on top: the Ork Nob's F, Red Thirst, and the Khorne Berserker's rage.

The numbers are in `SiegeAttributes` and `SiegeHero`; a champion's primary attribute is `"primary"` in `Resources/SiegeRanks/<Character>.json`.

A hero should be about level 15* and well equipped by wave 15. Enemies grow to match: their health by
`HealthPerWave`, their damage by `DamagePerWave`, their number by `BudgetPerWave`.

## Ability levels

Each hero level gives one ability point. Click the plus above an ability, or press Alt and its key, to spend one; points
can be saved, and nothing is refunded. A higher rank improves two or three of that ability's own numbers.

Ctrl and the key does the same, for players whose Alt is taken: AMD's and NVIDIA's overlays both open on Alt + R by default,
and Windows opens a window's own menu on Alt + Space. Alt also shows the cursor and holds the aim, so it only spends a point on
an ability that shows its plus; any other key still uses its ability while Alt is held.

| Key | Ranks | Hero level each rank needs |
| --- | --- | --- |
| RMB, Q, E, R | 5, starting unlearned | 1, 3, 5, 7, 9 |
| Space | 5, the first known from the start | 1, 3, 5, 7, 9 |
| Ultimate | 3, starting unlearned | 6, 12, 18 |

LMB is always known and takes no points. A rank belongs to the key, so its Shift version is learned and improved with it.
The Bullgryn has nothing on F: his ultimate is Living Wall, on R. What a rank is worth is in
`Resources/SiegeRanks/<Character>.json`, as a share of the ability's own value: `"damage": 0.15` adds 15% of rank 1 per rank.
A renamed ability field has to be renamed there too; `SiegeRankTests` checks every champion.
Upgrade cards for an ability the hero hasn't learned come last, and appear only if nothing else is left.

### Ultimates and energy

Only in a run; the arena is unchanged. The numbers are constants in `SiegeHero`.

- **Ultimates** have a 75 s cooldown (`UltimateCooldown`) and still need the full energy bar. Cooldown reduction shortens it, to
  45 s at its 40% limit. Effects that take seconds off cooldowns or reset them don't touch it (`Ability.RunCooldown`), which matters
  for Torvald, whose ultimate is on R. Shoving the wall is part of the same use.
- **Energy** from hits, heals, blocks and counters is worth half (`EnergyShare`).
- **Crowds:** one enemy pays that half in full. Any other enemy hit within 0.25 s pays a quarter of it (`ExtraEnemyEnergy`).
- Refunds and Stored Energy are paid whole: they go through `Energy.Restore`, not `Energy.Gain`. A new ability that gives its
  cost back has to do the same.

### What the tooltip shows

Hold Alt and point at an ability. In a run its tooltip gives what the ability does for this hero now: its rank, the upgrade
cards taken, hero levels and equipment, for the Shift version too. A number that differs from the ability's own is green.
An ability that isn't learned shows its first rank and says so. The line for the next rank gives the same kind of numbers.

- Damage is what an enemy without armour takes. Healing, shields and cooldowns are what is really restored, soaked up and
  waited. Critical hits and bonuses that come and go (Faith, Hunting Fury, a card that needs a condition) are left out.
- The texts are in `CharacterSelectView.Roster`, but their numbers are read from the ability's fields through `KitNumbers`:
  `n.Damage("damage")`, `n.Heal(...)`, `n.Cooldown()`. The hero's multipliers come from the functions the hits themselves use.
- Outside a run the same texts are written with the values of the stats file. A line only Siege shows is the text's last part.
- `TooltipNumberTests` fails on a number typed by hand, on a rank or card the tooltip doesn't show, and on any changed arena
  text (`Assets/Tests/PlayMode/Data/RosterTexts.txt` holds them; after a balance change, update the line there).
  `TooltipHitTests` compares the printed numbers with real hits, heals, shields and cooldowns.

## Upgrades

Upgrades improve the basic attack or an ability, and only killing a boss or a gate warden earns them. Every boss that falls gives each player
two (`BoonPicks`), whichever wave it came in and whoever landed the blow, and every gate warden one; no other wave gives any. They are chosen when the
wave is over, one after the other, from three cards each. What the last of the final bosses earned is chosen only if the
players go on (Endless).

- **A champion's own cards** (`SiegeBoonCatalog.Champions.cs`) change numbers of one ability, such as one more jump for the
  Psyker's Chain Lightning. Most can be taken two to four times, and every stack does the same again: an amount is added
  once more, and shares compound. A card shows what the numbers would become, with the ability's rank included.
- **General cards** (`SiegeBoonCatalog.cs`) are tied to a key instead of a champion, such as "Every 3rd hit of LMB".
- Each offer holds at least two of the champion's own cards (`OwnCards`), and ones already taken come up more often
  (`BuildWeight`), so a run can be built around one key. The first offer for each boss holds at least one rare card.

"Abilities" on a card means everything that isn't a basic hit: damage over time and the damage of upgrades as well.

## Shop and equipment

Walk up to the shop (`SiegeShop.Reach`) and press `B` to trade, also during a wave. `I` shows what is worn and carried, anywhere.
A hero has one place each for a weapon, helmet, armour, gloves and necklace, two each for rings and trinkets, and a bag of six.

The merchant sells **basic items** and **recipes**. A recipe and the parts it names make a finished item, which may be a part of
the next one. Most items add to a hero's numbers (`SiegeStats`); basic trinkets have an effect instead, and finished items from
tier 2 on have an effect too.

- **Everything can be bought by itself,** a recipe too, in any order. As soon as a hero owns all parts of an item and its
  recipe, worn or in the bag, they combine by themselves, and the result may complete the next item at once.
- **Picking an item shows what it is built from,** which of that is owned, what the rest costs, and what it builds into. One
  press buys everything that is missing. If the gold doesn't reach, it buys the dearest part that it does reach for.
- **A recipe is always paid in full,** and no part counts for more than it cost. So an item costs the same however it is paid.
- **Only what is worn counts.** A bought item goes on if its place is free and into the bag if not; what is built takes the
  place of its parts. Right click, or WEAR and TAKE OFF, exchanges the two at any time and anywhere. That never heals: only
  health that is bought counts at once.
- With a full bag only what goes on at once or completes something can be bought.
- Everything but artefacts sells for half of what it cost (`SellShare`), from the bag too.
- The tabs (`Q` and `E`) choose the place, the filter (`R`) an attribute; it opens on the champion's own. RECOMMENDED only names
  what is meant for that attribute.

| Place | Basic | Tier 1 | Tier 2 | Tier 3 | Unique |
| --- | --- | --- | --- | --- | --- |
| Weapon | 5 | 4 | 5 | 4 | 2 |
| Helmet | 5 | 3 | 4 | 3 | 1 |
| Armour | 5 | 3 | 5 | 4 | 2 |
| Gloves | 4 | 3 | 3 | 3 | 2 |
| Necklace | 5 | 3 | 4 | 3 | 1 |
| Ring | 5 | 3 | 3 | 3 | - |
| Trinket | 14 | - | 7 | 3 | - |

### Attributes on items

Most items carry points of an attribute beside their other numbers. Every place has basic and finished items for each attribute:
who an item is meant for is marked S, A or I below, and `SiegeItem.For` is what the filter and the merchant's advice go by.

| Attribute | Basic items* | Finished items* |
| --- | --- | --- |
| Strength | 2 to 5 | 4 to 54 |
| Agility | 1 to 2 | 1 to 12 |
| Intelligence | 2 to 5 | 5 to 29 |

- A point is worth the same as one from a level, so 10 Agility is 15% attack speed, and 7.5% LMB damage* besides for an Agility
  hero. That is why Agility comes in smaller numbers: a point of it does about as much for a hero as two of the others.
- They cost no ability points, open no ranks and go when the item does. The panel's tip and the inventory say how many there are.
- Robes are the armour for Intelligence: ability damage and cooldown reduction, and about half the damage reduction of a plate.
- `SiegeAttributes.Effects` turns an item's points into bonuses. Compare items by what comes out of it, not by their fields.

### Critical hits

An LMB hit can be a critical one, which deals 1.5 times its damage (`SiegeHero.CriticalDamage`). The chance comes from
equipment alone, mostly from what is meant for Agility. It adds up over everything worn: 13%* with the best basic items, 59%*
with the best of tier 3.

- Gates and the other player in a duel can be struck critically as well.
- The server rolls once for every enemy a hit strikes, so a swing through a crowd can be critical for some of them, and a beam
  rolls each time it strikes.
- Abilities, damage over time and what trinkets and upgrades add to an LMB hit are never critical.
- A pale star on the enemy and a sharper sound show it to every player.
- It multiplies LMB damage and attack speed. At a run's usual numbers 1% is worth about as much as 0.6% attack speed, which is
  how items are weighed against each other.

### Recipes

| Tier | Built from | What it adds | Recipe* | In all* |
| --- | --- | --- | --- | --- |
| 1 | Two basic items | Numbers only | 200 to 210 | 400 to 490 |
| 2 | Mostly a tier 1 item and a basic trinket | The trinket's effect, a little stronger | 350 to 390 | 830 to 1,170 |
| 3 | A tier 2 item and something smaller | More of the effect, or something added to it | 610 to 690 | 1,410 to 1,930 |
| Unique | A tier 3 item and something more | An effect nothing else has | 900 to 1,000 | 3,090 to 3,780 |

- A finished item has at least each number of each of its parts, and their effects.
- **Unique items open when the second boss falls** (`SiegeItemCatalog.UniqueBosses`), at the end of wave 10 or in an early finale,
  and so do their recipes. A hero wears one at most.
- The same effect from two worn items never adds up: the stronger one counts. No finished item and no trinket can be worn
  twice; basic rings can.
- **Nothing that answers a kill can bring about the next answer,** because hordes come in hundreds. Damage from items sets nothing on
  fire, and fire caught from a dying enemy goes no further. After Bone King's Crown's wave no kill counts for 1 s* (`BoneRest`), which
  is when the wave's own fall, and after the Raven Talisman or the Talon of the Pack none counts for 2 s* (`ReapRest`). Barriers from
  kills stop at 40 in total (`CharmCap`).

**Basic items** (who they are for, price: numbers)

| Place | Basic items* |
| --- | --- |
| Weapon | Militia Sword (S A, 150: +12% LMB damage); Hunting Dagger (A, 140: +2 Agility, +3% critical chance); Iron Mace (S, 140: +5 Strength, +5% LMB damage); Ashwood Staff (I, 150: +5 Intelligence); Willow Wand (I, 140: +5% ability damage, +1% cooldown reduction) |
| Helmet | Iron Helm (S, 120: +5 Strength, +2% attack speed); Archer's Cap (A, 120: +2 Agility, +3% LMB damage); Bronze Circlet (I, 120: +3 Intelligence, +1% ability damage); Woollen Hood (S I, 120: +3 Strength, +2 Intelligence, +2% cooldown reduction); Chain Coif (S, 120: +4 Strength, +3% damage reduction) |
| Armour | Iron Plate (S, 130: +5 Strength, +6% damage reduction); Apprentice's Robe (I, 130: +3 Intelligence, +3% damage reduction, +1% cooldown reduction); Quilted Vest (S, 100: +5 Strength, +2% damage reduction); Hide Jerkin (A, 130: +2 Strength, +2 Agility, +3% damage reduction, +3% movement speed); Travelling Cloak (I, 120: +2 Intelligence, +2% cooldown reduction, +3% movement speed) |
| Gloves | Leather Gloves (A, 120: +2 Agility, +2% critical chance); Iron Gauntlets (S, 120: +4 Strength, +4% LMB damage); Silk Gloves (I, 120: +3% ability damage, +2% cooldown reduction); Linen Wraps (I, 120: +1 Agility, +3 Intelligence) |
| Necklace | Garnet Amulet (I, 120: +4 Intelligence); Fang Necklace (A, 120: +1 Agility, +5% LMB damage); Iron Torc (S, 120: +5 Strength, +3% LMB damage); Silver Pendant (S A I, 120: +4% cooldown reduction); Prayer Beads (S I, 120: +3 Strength, +3% ability damage) |
| Ring | Copper Band (S A, 100: +4% LMB damage, +3% critical chance); Swift Ring (A, 100: +2 Agility, +2% movement speed); Jade Ring (I, 100: +3 Intelligence); Quartz Ring (I, 100: +4% ability damage, +1% cooldown reduction); Stone Ring (S, 100: +3 Strength, +2% damage reduction) |

| Basic trinket | For | Price* | Effect |
| --- | --- | --- | --- |
| Ward Stone | I | 260 | Q, E and R grant you a barrier of 6 health for 5 s, up to 40 in total. Once every 4 s. |
| Sparkstone | I | 270 | Every 5 uses of RMB, Q, E, R or Space restore 6 energy. |
| Cinder Vial | I | 270 | Your ability damage sets enemies on fire: 18 damage over 3 s. Damage from items doesn't. |
| Whetstone | A | 260 | A critical LMB hit makes the enemy bleed: 24 damage over 3 s. |
| War Drum | S | 270 | Your LMB hit deals 10% of your maximum health as damage to enemies within 3 m of the target. Once every 5 s. |
| Thorn Idol | S | 250 | A hit on you deals 8% of your maximum health as damage to enemies within 3 m. Once every 1.5 s. |
| Storm Chime | S A | 280 | Every 6 LMB uses, lightning strikes the 5 enemies nearest your aim point: 24 damage. |
| Fencer's Token | S A | 260 | After Q, E or R, your next LMB hit within 5 s deals 35 additional damage. Once every 2 s. |
| Sand Glass | I | 290 | Every 5 uses of RMB, Q, E, R or Space, the remaining cooldowns of all of them are reduced by 1.5 s. |
| Bone Charm | S A | 260 | Each kill grants you a barrier of 1.2 health for 6 s, up to 40 in total. |
| Ember Feather | S A I | 300 | A hit that leaves you below 30% health restores 35% of your maximum health. Once every 60 s. |
| Keeper's Candle | S I | 260 | Every 2 s within 6 m of the shrine restores 5 healable health to you and mends the shrine by 2. |
| Lucky Coin | S A I | 220 | Enemies award you 12% more gold. |
| Swift Anklet | A | 240 | Space increases your movement speed by 25% for 3 s. |

**Tier 1**

| Item | Place | For | Built from | Recipe* | In all* |
| --- | --- | --- | --- | --- | --- |
| Footman's Hammer | Weapon | S | Iron Mace, Militia Sword | 200 | 490 |
| Twin Daggers | Weapon | A | Hunting Dagger, Hunting Dagger | 200 | 480 |
| Tempered Sabre | Weapon | S A | Militia Sword, Hunting Dagger | 200 | 490 |
| Bound Staff | Weapon | I | Ashwood Staff, Willow Wand | 200 | 490 |
| Scholar's Hood | Helmet | I | Woollen Hood, Bronze Circlet | 200 | 440 |
| Hawk Cap | Helmet | S A | Archer's Cap, Iron Helm | 200 | 440 |
| Lined Helm | Helmet | S | Iron Helm, Chain Coif | 200 | 440 |
| Studded Coat | Armour | S A | Hide Jerkin, Quilted Vest | 210 | 440 |
| Banded Plate | Armour | S | Iron Plate, Quilted Vest | 210 | 440 |
| Runed Robe | Armour | I | Apprentice's Robe, Travelling Cloak | 210 | 460 |
| Corded Grips | Gloves | A | Leather Gloves, Hunting Dagger | 200 | 460 |
| Knuckled Gauntlets | Gloves | S A | Iron Gauntlets, Leather Gloves | 200 | 440 |
| Runed Wraps | Gloves | I | Linen Wraps, Silk Gloves | 200 | 440 |
| Twin Locket | Necklace | I | Garnet Amulet, Silver Pendant | 200 | 440 |
| Hunter's Talisman | Necklace | A | Fang Necklace, Swift Ring | 210 | 430 |
| Soldier's Gorget | Necklace | S | Iron Torc, Stone Ring | 210 | 430 |
| Braided Ring | Ring | S | Stone Ring, Copper Band | 200 | 400 |
| Duelist's Band | Ring | A | Copper Band, Swift Ring | 200 | 400 |
| Amethyst Ring | Ring | I | Quartz Ring, Jade Ring | 200 | 400 |

**Tier 2**

| Item | Place | For | Built from | Recipe* | In all* | Effect, in short |
| --- | --- | --- | --- | --- | --- | --- |
| Thunder Falchion | Weapon | S A | Tempered Sabre, Storm Chime | 390 | 1,160 | Lightning every 6 LMB uses, harder than the chime's |
| Sundial Staff | Weapon | I | Bound Staff, Sand Glass | 390 | 1,170 | Ability uses shorten cooldowns more |
| Cinder Rod | Weapon | I | Bound Staff, Cinder Vial | 380 | 1,140 | Ability damage sets enemies on fire |
| Quake Maul | Weapon | S | Footman's Hammer, War Drum | 380 | 1,140 | LMB hits shake the ground for a share of maximum health |
| Serpent Fangs | Weapon | A | Twin Daggers, Whetstone | 370 | 1,110 | Critical hits make enemies bleed harder |
| Boneset Helm | Helmet | S | Lined Helm, Bone Charm | 370 | 1,070 | Kills give a larger barrier for longer |
| Votive Cowl | Helmet | I | Scholar's Hood, Keeper's Candle | 370 | 1,070 | The candle's healing and mending, more and from further away |
| Hunter's Mask | Helmet | S A | Hawk Cap, Fang Necklace | 380 | 940 | More damage to enemies below 35% health |
| Seer's Circlet | Helmet | I | Scholar's Hood, Sparkstone | 370 | 1,080 | Ability uses restore more energy |
| Votive Mail | Armour | S | Banded Plate, Keeper's Candle | 370 | 1,070 | As the Votive Cowl, on armour |
| Courier's Coat | Armour | A | Studded Coat, Swift Anklet | 370 | 1,050 | More speed after Space |
| Bramble Plate | Armour | S | Banded Plate, Thorn Idol | 370 | 1,060 | Hits on the wearer hurt enemies nearby |
| Warded Robe | Armour | I | Runed Robe, Ward Stone | 370 | 1,090 | Q, E and R raise a barrier |
| Frostweave Robe | Armour | I | Runed Robe, Travelling Cloak | 390 | 970 | Space slows enemies nearby |
| Duelling Gauntlets | Gloves | A | Corded Grips, Fencer's Token | 370 | 1,090 | A harder prepared LMB hit |
| Butcher's Grips | Gloves | S | Knuckled Gauntlets, Iron Gauntlets | 370 | 930 | More damage to enemies below 35% health |
| Emberweave Gloves | Gloves | I | Runed Wraps, Cinder Vial | 370 | 1,080 | Ability damage sets enemies on fire |
| Ember Locket | Necklace | I | Twin Locket, Ember Feather | 370 | 1,110 | Restores more health, sooner again |
| Pilgrim's Chain | Necklace | S I | Twin Locket, Prayer Beads | 380 | 940 | Q, E and R heal the wearer and nearby allies |
| Raven Talisman | Necklace | A | Hunter's Talisman, Silver Pendant | 390 | 940 | Every 18 kills shorten cooldowns |
| Lionheart Gorget | Necklace | S | Soldier's Gorget, Ember Feather | 370 | 1,100 | The same, for Strength |
| Gilded Ring | Ring | S | Braided Ring, Lucky Coin | 350 | 970 | More gold from enemies |
| Conduit Ring | Ring | I | Amethyst Ring, Sparkstone | 360 | 1,030 | Ability uses restore more energy |
| Hawkeye Ring | Ring | A | Duelist's Band, Archer's Cap | 360 | 880 | More damage to enemies below 35% health |
| Thunderstep Anklet | Trinket | S A | Storm Chime, Swift Anklet | 350 | 870 | Lightning and speed, and Space calls the lightning too |
| Fuming Censer | Trinket | I | Cinder Vial, Sand Glass | 360 | 920 | Fire and shorter cooldowns |
| Barbed Drum | Trinket | S | War Drum, Thorn Idol | 350 | 870 | The ground shakes, and hits on the wearer hurt enemies |
| Gravedigger's Purse | Trinket | S A | Bone Charm, Lucky Coin | 350 | 830 | Barriers from kills, and more gold |
| Stormglass | Trinket | I | Sparkstone, Sand Glass | 360 | 920 | Energy and shorter cooldowns |
| Pilgrim's Lantern | Trinket | S I | Keeper's Candle, Ember Feather | 350 | 910 | The feather's rescue and the candle's healing |
| Assassin's Kit | Trinket | A | Whetstone, Fencer's Token | 350 | 870 | Bleeding and the prepared hit |

**Tier 3**

| Item | Place | For | Built from | Recipe* | In all* | Effect, in short |
| --- | --- | --- | --- | --- | --- | --- |
| Tempest Blade | Weapon | S A | Thunder Falchion, Copper Band | 640 | 1,900 | Lightning on more enemies, more often and harder |
| Staff of Hours | Weapon | I | Sundial Staff, Garnet Amulet | 640 | 1,930 | Cooldowns shortened more often |
| Pyre Staff | Weapon | I | Cinder Rod, Garnet Amulet | 640 | 1,900 | Hotter fire, which spreads once from enemies that die burning |
| Mountainbreaker | Weapon | S | Quake Maul, Iron Torc | 640 | 1,900 | The strongest shaking |
| Crown of Bone | Helmet | S | Boneset Helm, Stone Ring | 640 | 1,810 | Kills also restore health |
| Vigil Hood | Helmet | I | Votive Cowl, Prayer Beads | 640 | 1,830 | Q, E and R heal the wearer and nearby allies; the candle's healing |
| Nightstalker's Mask | Helmet | A | Hunter's Mask, Whetstone | 640 | 1,840 | More damage to enemies below 35% health, and bleeding |
| Shrinewarden's Plate | Armour | S | Votive Mail, Stone Ring | 650 | 1,820 | Heals everyone near the shrine and mends it faster |
| Windrunner's Leathers | Armour | A | Courier's Coat, Leather Gloves | 650 | 1,820 | Space also gives damage reduction |
| Mantle of Nine Wards | Armour | I | Warded Robe, Bronze Circlet | 650 | 1,860 | Q, E and R raise a barrier on allies too |
| Briarheart Plate | Armour | S | Bramble Plate, Iron Torc | 650 | 1,830 | The strongest thorns |
| Riposte Gauntlets | Gloves | A | Duelling Gauntlets, Copper Band | 640 | 1,830 | The prepared hit also strikes enemies around the target |
| Starweaver's Wraps | Gloves | I | Runed Wraps, Twin Locket | 690 | 1,570 | Q, E and R call down a star |
| Bloodletter Claws | Gloves | S A | Butcher's Grips, Whetstone | 640 | 1,830 | The most damage to enemies below 35% health, and bleeding |
| Phoenix Heart | Necklace | I | Ember Locket, Quartz Ring | 640 | 1,850 | Restores more, and burns enemies nearby |
| Rosary of Mercy | Necklace | S I | Pilgrim's Chain, Keeper's Candle | 640 | 1,840 | The strongest healing with Q, E and R; the candle's healing |
| Talon of the Pack | Necklace | A | Raven Talisman, Swift Anklet | 640 | 1,820 | Every 15 kills shorten cooldowns more; speed after Space |
| Ring of Two Paths | Ring | A I | Duelist's Band, Amethyst Ring | 610 | 1,410 | RMB, Q, E and R raise LMB damage for a moment |
| Miser's Signet | Ring | S | Gilded Ring, Stone Ring | 610 | 1,680 | More gold, and damage reduction for gold that is carried |
| Deepwell Ring | Ring | I | Conduit Ring, Jade Ring | 610 | 1,740 | Energy more often |
| Everburning Lamp | Trinket | I | Fuming Censer, Ward Stone | 610 | 1,790 | Fire, a barrier and shorter cooldowns |
| Colossus Heart | Trinket | S | Barbed Drum, Bone Charm | 610 | 1,740 | Shaking, thorns and barriers from kills |
| Windcutter Charm | Trinket | A | Assassin's Kit, Swift Anklet | 610 | 1,720 | Bleeding, the prepared hit and speed after Space |

**Unique**

| Item | Place | For | Built from | Recipe* | In all* | Effect, in short |
| --- | --- | --- | --- | --- | --- | --- |
| Worldsplitter | Weapon | S A | Tempest Blade, Thunderstep Anklet | 900 | 3,670 | The strongest lightning, also with Space, which gives speed |
| Endless Hour | Weapon | I | Staff of Hours, Amethyst Ring | 950 | 3,280 | The ultimate makes the other abilities ready at once |
| Bone King's Crown | Helmet | S A | Crown of Bone, Hawk Cap | 950 | 3,200 | Every 80 kills send out a wave of bone |
| Sanctuary Plate | Armour | S | Shrinewarden's Plate, Lined Helm | 950 | 3,210 | Heals further and more; the shrine takes less damage while the wearer is near |
| Astral Vestments | Armour | I | Mantle of Nine Wards, Frostweave Robe | 950 | 3,780 | The strongest barrier, for allies too, and Space slows further |
| Cometfall Wraps | Gloves | I | Starweaver's Wraps, Emberweave Gloves | 950 | 3,600 | Three stars, each on an enemy of its own, and fire |
| Thousand Cuts | Gloves | A | Riposte Gauntlets, Whetstone | 1,000 | 3,090 | Critical hits make four enemies bleed; the strongest prepared hit |
| Sunheart | Necklace | I | Phoenix Heart, Amethyst Ring | 950 | 3,200 | Restores the most, burns the hardest, and heals allies nearby |

A run pays about 5,500 gold a hero: about 530 by wave 3, 1,170 by wave 5 and 3,000 by wave 10. That is the first tier 1 item in
wave 3, tier 2 in wave 5, tier 3 in wave 8 and a unique item from wave 11. A whole run pays for a unique item and two of tier 2, or
two of tier 3 and one of tier 2, with basic items in the other places.

### How far effects strike

Effects that look for enemies by themselves strike no further than 14 m* from the hero (`SiegeReach.Strikes`), measured to the
edge of the enemy's body. A champion whose LMB reaches further has that range instead, which is only the Skitarii Ranger with 22 m.

- **What is called down at the aim point:** the Storm Chime's lightning and that of everything built from it, the stars of
  Starweaver's and Cometfall Wraps, and Skyfall. An aim beyond the range counts as at its edge in that direction, and the enemies
  nearest to there are struck. A star still hurts whoever stands within 2.5 m of the enemy it falls on.
- **What goes on from enemy to enemy without an end of its own:** Skybreaker, the chain of Volatile Remains and Wandering Curse.
  An enemy that an ability itself kills further off still explodes; that explosion's victims don't.
- With nobody to strike, lightning and stars aren't spent. The lightning's count stays full, and the next LMB use with an enemy in
  range releases it. Lightning called by Space and Skyfall have no charge to keep: they strike nobody.
- Everything else has a fixed reach around the hero, or around an enemy the hero hit.

## Reading attacks

Every enemy attack marks the ground before it lands, except the basic attacks of bosses. A common swarmer's mark is drawn fainter, so a crowd
doesn't hide the blows worth dodging.

| Colour | Meaning |
| --- | --- |
| Red | Leave it, or stop the attacker with a stun, silence or knockback |
| Orange | A heavy blow. A boss's can't be interrupted, a brute's can. A counter or i-frames through it **stagger** a boss and stun a brute |
| Purple | A channel over the whole map. Stun or silence the boss to stop it and stagger it |
| Dark red, everywhere | Get to the ground that is left clear and outlined in blue before the red edges close in on it. Nothing stops it, and no counter helps |
| Green | Enemies come out of it |

A staggered boss can't act for a few seconds (`StaggerSeconds`) and takes more damage (`StaggerDamage`).

### The whole arena

Every boss has a blow that takes the whole arena apart from one clear place (`SiegeBossBrain.Devastate`). It costs whoever it
catches 70%* of their maximum health (`DevastateShare`), on every wave and through armour and damage reduction. Shields and
i-frames help as usual, so a leap can pass through it. It spares the shrine, and the boss stands open for 2.5 s after it.

| Boss | What stays clear | First used, then every |
| --- | --- | --- |
| Breaker | A path, 4.5 m wide (`PathWidth`) | 14 s*, 26 s* |
| Herald | A round spot, 3 m in radius (`SpotRadius`) | 28 s*, 30 s* |
| Tyrant | A path and a spot in turn, with 15% less warning below half health | 18 s*, 28 s* |
| Colossus | A strip behind a boulder, 4.2 m wide (`LeeWidth`). It has 5 s* of warning | 17 s*, 28 s* |
| Weaver | A path | 24 s*, 30 s* |
| Tempest | A path | 26 s*, 30 s* |
| Matriarch | A round spot | 22 s*, 30 s* |

The warning is 4.5 s*, and 20% less from tier 4. The clear place is random, but `SiegeRefuge` only takes one that every living
player can walk to in time at the slowest champion's pace, with a second to spare, and where nobody is standing yet if it finds one.
If the players are too far apart for that, the boss does something else and looks again 2 s later. A pointer shows the way until
the player stands on clear ground. Two bosses never do this at the same time.

### Arena effects

Some bosses use the arena itself, and fight on meanwhile (`SiegeBossBrain.Arena`). Staggering or killing the boss ends all of it.
The numbers are before the growth of enemy damage with the wave.

| Effect | What happens | Used by |
| --- | --- | --- |
| Falling rocks | A shadow under every player and more around them, then the rocks land. Never so close together that one player is hit by two | Breaker (below half health), Colossus |
| Walls of beams | A wall crosses the arena at 7 m/s (`WallSpeed`) after 2 s* of warning, with one gap, 4.2 m wide (`GapWidth`). Further walls follow 2.4 s* apart (`WallInterval`), each with its gap elsewhere. A wall hits each player once | Herald (one), Weaver (two, three below half health) |
| Lattice | Strips over half of the plaza, then over the other half: step onto what has just been struck | Weaver |
| Storm | The whole arena but for an eye, 5 m in radius (`EyeRadius`), that drifts at 2.2 m/s (`EyeSpeed`). Outside it a bite every half second | Tempest |
| Pools | Turn dark with a red rim once they have landed, stay for 14 s (`PoolSeconds`) and bite every half second. Overlapping pools count as one, and there are nine at most (`PoolLimit`) | Matriarch |
| Nests | Hatch one after the other, two swarmers each, unless a player stands on it at that moment | Matriarch |

Walls and storms are placed like the clear ground above: only where every living player can walk to the gap or the eye in time.
Only one thing at a time may cover the whole arena (`SiegeHazard.ArenaTaken`).

### The boss of wave 15

One of five, picked at random. If the last gate falls before that wave, it comes in the finale instead (`RunFinalBoss`). It is never the one this player (online, the host) met at the end of their last
run (`SiegeGame.FinalBoss`, `SiegeFinalBosses.Order`). All have the same health, change below half of it, and turn on the shrine
now and then. The break before it says which one is coming. All of them have a basic attack (below).

| Boss | The fight | Its whole-arena blow | Below half health |
| --- | --- | --- | --- |
| Tyrant | A duel: combos, charges, rings and a channel | A path and a spot in turn | Faster |
| Colossus | Slow. Falling rocks, and slams that send rings outwards: step over them onto ground that has just been struck | Only the ground behind a fallen boulder is clear | More rocks, one more ring |
| Weaver | Keeps away and teleports. Walls of beams, the lattice, and beams in every direction. Its orange lance is the chance to stagger it | A path | A third wall, and the lattice crosses itself |
| Tempest | Fast. The storm, three dashes in a row, and lightning under the players' feet | A path | A fourth dash, more lightning, a fiercer storm |
| Matriarch | Pools and nests, and it pounces on whoever is furthest away | A spot | Two pounces in a row, more pools, one more nest |

### Basic attacks of bosses

Marked ground can always be left on foot, so somebody who does that well was never hurt. Between two of its marked blows every boss
therefore uses a quick basic attack that follows its target (`SiegeBossBrain.Basics.cs`). For 0.4 s* (`BasicTell`) a pale light shows at the boss's
feet and a pale streak runs to whoever it is for. Then it lands on them, if they are still in reach.

| Boss | Basic attack | Damage*, before the wave's growth | On its own wave | Used a minute, marked blows beside it |
| --- | --- | --- | --- | --- |
| Breaker | Steps in and strikes, 4.2 m; throws a stone from 6 to 12 m | 3.5 | 6 | 28, 16 (27 before) |
| Herald | A bolt that turns after its target, from up to 13 m | 4 | 11 | 20, 13 (14 before) |
| Tyrant | Steps in and cuts, 4.6 m; throws an ember from 6.5 to 13 m | 3 | 11 | 23, 14 (23 before) |
| Gate warden | Strikes in passing, 4.4 m on any side; nothing from a distance | 3.5 | 8 on wave 8 | 27, 12 (14 before) |
| Colossus | The back of its hand, slow and heavy, 4.8 m; throws a stone from 6.5 to 13 m | 4 | 15 | 18, 12 (16 before) |
| Weaver | A thread of light that turns after its target, from up to 13 m | 4 | 15 | 27, 12 (15 before) |
| Tempest | The quickest: a lash of wind as it darts in, 4.4 m; throws two sparks in a row from 6.5 to 13 m | 3 | 11 | 27, 16 (18 before) |
| Matriarch | Bites, 4.3 m; spits from 6 to 13 m, which leaves no pool | 3.5 | 13 | 23, 14 (21 before) |
| Gatemaster | A lash with a chain, 6.5 m; throws a link from 7 to 14 m | 3 | 2% of maximum health, as all of them in the finale | 16, 17 (22 before) |

- **What answers it:** i-frames, a counter, a shield or a block, being out of its reach as it lands, something solid in a bolt's way, and a stun or
  silence on the boss. Walking doesn't. Turning one aside doesn't stagger the boss.
- **What it costs:** the frailest champion, without equipment, who stands in fighting range, leaves every mark and answers no basic loses 78 to 95% of maximum
  health a minute, and to the final bosses 35 to 55%. What is thrown deals 60%* (`ThrownDamage`) of a swing.
- **Arena effects:** none comes while a wall, a storm or a whole-arena blow is under way; the marked blows go on. Pools only hold one back until they
  have landed. The rates of the last four bosses are for the time in between: 15 to 20 in a whole minute.
- **It never blurs the marked blows.** None begins while the boss recovers or is staggered, nor while anything it has marked is still to strike,
  and it neither slows nor shoves. None comes in the first 2 s (`BasicGrace`) after a boss has appeared. A boss steps in no closer than it would for a marked blow.
- **In the finale** one takes at most 2%* of its target's maximum health (`FinaleBasicShare`), or an early finale would be lost to hits that are hard to
  avoid. It doesn't turn the boss on the shrine either.

## On-kill upgrades

Some general cards answer an enemy's death. The kill belongs to whoever lands the killing blow. Killing Spree and Momentum
count every kill, Grim Harvest only those of LMB, and Volatile Remains only those of abilities. Enemies that fall with their
boss count for nobody. Elsewhere an upgrade's damage never sets off another upgrade; its kills do, so exploding enemies chain, within 14 m* of the player (How far effects strike).

A lone hero kills about 40 enemies on the first wave and 300 near the end, so what one kill gives is small. A Volatile Remains
explosion takes about a fifth of a fresh swarmer's health: one kill doesn't empty a crowd, but a crowd that has been worn
down goes up together.

## Account

What a run did pays the player's account: experience, which only raises the account's level, and Sigils, which unlock
passives. All of it is in `SiegeAccountRewards`, and the account screen (click the badge on the main menu) lists the same
numbers.

| For | Sigils |
| --- | --- |
| Each wave cleared (`Wave`) | 4 |
| Each wave past 15 (`WaveBeyond`) | 6 |
| Each boss (`Boss`) | 10 |
| Each gate destroyed (`Gate`) | 6 |
| Victory (`Victory`) | 10 |
| Each relic curse taken (`CurseShare`) | +10% of the above |
| Difficulty | The above times `SiegeDifficulty.AccountScale` |
| The first win with each champion (`FirstWin`) | 50, on any difficulty |
| Each account level reached (`SiegeAccountLevels.Sigils`) | 10 |

Every Sigil a run pays comes with 10 experience (`XpPerSigil`); those for a level don't. On tier 0 a run won after
breaking the last gate on wave 5 pays 100 and one won after wave 14 pays 134; one lost on wave 8 pays 38 and one lost on wave 3
pays 8. The pay is the same alone and in co-op.

A run pays at every new stage, so each wave's pay is safe as soon as it is cleared. Leaving, losing the connection or closing
the game keeps it.

Level 2 takes 300 experience and each level after it 100 more, up to 2000 a level from level 18 on. There is no last level.

## Champion passives

Sigils unlock passives, for one champion at a time: the same general passive is paid for again on each champion that is to have
it. Every champion has six, two of their own and four general ones, and starts each run with up to three of them equipped. They
are bought and equipped on the CHAMPION PASSIVES screen, from the main menu or from champion select in Siege. An unlock is for
good and asks for a second click. A new unlock is equipped at once if there is a free place.

A champion's set costs 680 Sigils, five to seven won runs on tier 0: two for 60, three for 120 and one for 200. The numbers are in
`SiegePassiveTuning`, as they are at level 1: the damage and healing grow with the hero's ability damage, the barriers and shares
don't.

| Champion | Passive | Price | Effect |
| --- | --- | --- | --- |
| Any | Starting Purse | 60 | Start each run with 120 gold |
| Any | Stored Energy | 60 | 35 energy at the start of each wave (on returning, for a wave that began while fallen) |
| Any | Second Skin | 120 | A 15 health barrier for 8 s after 6 s without taking damage, renewed while none is taken |
| Any | Head Start | 120 | Start each run with 1 additional ability point |
| Grey Knight | Point Blank | 120 | LMB deals 20% more damage to enemies within 5 m |
| Grey Knight | Stunning Reply | 200 | A hit caught by Space stuns enemies within 4 m for 1 s; once every 6 s |
| Khorne Berserker | Blood Trail | 120 | LMB hits on bleeding enemies restore 3 healable health, at most every 0.5 s |
| Khorne Berserker | Open Wounds | 200 | At full Rage, LMB hits cause bleeding: 2 damage per second for 4 s |
| Plague Surgeon | Shared Rot | 120 | LMB hits on an enemy with full Festering add 1 stack to the nearest other enemy within 4 m of it; once every 3 s |
| Plague Surgeon | Parting Gift | 200 | Space adds 2 stacks of Festering to enemies within 4 m of the take-off |
| Psyker | Charged Arrival | 120 | Space leaves enemies within 4 m of the arrival Charged for 6 s |
| Psyker | Living Current | 200 | Each Charged enemy within 8 m reduces damage taken by 2%, up to 16% |
| Skitarii Ranger | Pinning Fire | 120 | Every 6th LMB hit in a row on the same enemy slows it by 40% for 1.5 s |
| Skitarii Ranger | Through Shot | 200 | LMB hits at 10 m or more also deal 25% of their damage to the nearest enemy within 4 m behind the target |
| Hospitaller | Binding Light | 120 | Each enemy held by the LMB tether reduces damage taken by 6%, up to 2 enemies |
| Hospitaller | Faith Rewarded | 200 | A hit caught by Space gives 3 stacks of Faith |
| Mandrake | Venomous Reply | 120 | A hit caught by Space gives enemies within 4 m 2 stacks of poison for 4 s |
| Mandrake | Unseen Recovery | 200 | 5 healable health per second while hidden |
| Bullgryn | Shrine Cover | 120 | The shrine takes 40% less damage while Space is held within 6 m of it |
| Bullgryn | Stored Impact | 200 | 50% of the damage blocked with Space is stored, up to 40; the next LMB hit deals it to every enemy within 3.5 m of the target |
| Sorcerer | Cursed Wake | 120 | Space curses enemies within 4 m of the start (10 damage after 3.5 s, as LMB does) |
| Sorcerer | Wandering Curse | 200 | A curse that bursts moves to the nearest enemy within 4 m without one, no further than 14 m* from the player; once every 3 s |
| Sanguinary Guard | Full Chalice | 120 | Start each wave with a full Blood Chalice |
| Sanguinary Guard | Crowded Arc | 200 | An Exsanguinating Arc that hits 5 or more enemies grants a 15 health barrier for 5 s |
| Ork Nob | Loaded Guard | 120 | 10% less damage taken while LMB is fully charged |
| Ork Nob | Come Closer | 200 | A charged LMB swing taunts enemies within 5 m for 1.5 s, less for elites and bosses |

Two need something else first. Blood Trail needs bleeding enemies: RMB, E or F once learned, or Open Wounds. Living Current needs
Charged enemies: RMB or R once learned, or Charged Arrival. Everything else works with LMB and Space, which are known from the
start.

## Unlocks

Runs also unlock more upgrades and curses to be offered. These add choice, not power. Passives are the only permanent power in
the mode: three together are meant to be worth about a tenth of a hero at level 1, and nothing in them scales with the wave.
The arena modes are unaffected by any of it.

Progress and the account are kept in this machine's `PlayerPrefs` under `Anathema.Siege.`. There is no server that checks them,
so they can be edited and don't follow a player to another machine. Anything of real value (skins that are sold, a leaderboard)
needs one first.

## Code

| File (`Assets/Scripts/`) | What |
| --- | --- |
| `Siege/SiegeTuning.cs` | Waves, enemies, risks, the shrine, bosses' health and all timings |
| `Siege/SiegeGame.cs` | The director: stages, spawning, votes, readiness, returns, win and loss |
| `Siege/SiegeGame.Hordes.cs` | How a wave arrives: packs, gates and the limit of living enemies |
| `Siege/SiegeSnapshot.cs`, `Net/NetGame.SiegeSnapshots.cs` | Where the enemies are, packed for the network; sending and receiving it |
| `Siege/SiegeRules.cs` | The game settings a run is played by: lanes and duels |
| `Siege/SiegeMap.cs` | Where the shrine, shop, lanes and gates are, and where the floor ends |
| `Siege/SiegeLanes.cs` | Switches the scene's lanes on or off as it loads, with the plaza's edge closed where one is missing |
| `Assets/Editor/SiegeSceneBuilder.cs` | Builds `Siege.unity` from the same numbers |
| `Siege/SiegeEventTuning.cs` | When events are held, how long, what they pay, and their texts |
| `Siege/SiegeGame.Events.cs` | An event from beginning to end: who is in it, prizes, wins and losses, and its part of the state message |
| `Siege/SiegeArenas.cs`, `Assets/Editor/SiegeSceneBuilder.Arenas.cs` | Where the arenas are and what holds characters on them; their stonework |
| `Siege/SiegeEventEnemies.cs` | What the enemies of events have in common |
| `Siege/SiegeGiant.cs`, `SiegeStraggler.cs` | The giant of Survival; the weak enemies of Gold Rush |
| `Siege/SiegeDuelist.cs`, `SiegeMirror.cs` | The two opponents of the duels |
| `Siege/SiegeArtefacts.cs` | The artefacts: which duel offers which, their numbers and what they do |
| `Net/NetGame.SiegeEvents.cs`, `NetGame.SiegeEventUi.cs` | The messages of events; everything they draw |
| `Siege/SiegeEnemy.cs`, `SiegeBrain.cs` | One enemy; what all brains share, and how the Ashen Choir fights |
| `Siege/SiegeBroodBrains.cs`, `SiegeHuntBrains.cs`, `SiegeCourtBrains.cs` | How the other three themes fight, with their numbers |
| `Siege/SiegePatternBrain.cs` | For a common enemy whose attack is several marks, at once or one after another |
| `Siege/SiegeCrowd.cs`, `SiegeEnemy.Places.cs` | How enemies keep apart; the places they take round whoever they are after |
| `Siege/SiegeThemes.cs` | The themes of the common enemies: which one attacks, and the model and name each enemy has |
| `Siege/SiegeFigure.cs` | The bodies of the common enemies: which model each wears, which of the two drawings shows it, and the width and height attacks hit |
| `Siege/SiegeModels.cs`, `SiegeModel.cs` | The animated enemy models: `Show` puts one on a body, its handle walks and strikes with it. Baked into `Resources/Siege/Enemies` from `Assets/Art/SiegeEnemies` by **Anathema > Bake Siege Enemy Models** |
| `Siege/SiegeMonsterVisuals.cs`, `SiegeMonsterAnimator.cs` | The same models with their skeletons, and the bosses that have one. From `Resources/Siege/Monsters`; see [Monster animation](SiegeMonsters.md) |
| `Siege/SiegeSheet.cs`, `SiegeBars.cs` | Marked ground, effects and health bars, each drawn as one mesh a frame (`SiegeCanvas`); the health bars |
| `Siege/SiegeBossBrain.cs`, `SiegeBossBrains.cs`, `SiegeBosses.cs` | Moves bosses share; each boss's attacks and numbers; their names and bodies |
| `Siege/SiegeFinalBosses.cs`, `SiegeFinalBossBrains.cs`, `SiegeGame.FinalBoss.cs` | The five a run can end with: names, bodies and order; how four of them fight (the Tyrant is with the other bosses); which one this run gets |
| `Siege/SiegeRefuge.cs` | Where the clear ground goes when a boss strikes the whole arena, and the way there |
| `Siege/SiegeArena.cs`, `SiegeBossBrain.Arena.cs` | Where rocks, walls, the lattice and the storm's eye go; the moves that use them |
| `Siege/SiegeHazard.cs`, `SiegeHazard.Lasting.cs`, `SiegeHazard.Refuge.cs` | Marked ground and the blow that lands on it; marks that move or stay; how a clear place is drawn |
| `Siege/SiegeBossBrain.Basics.cs` | The basic attacks of bosses: when they come, how they follow and what they deal. Each boss names its own numbers |
| `Siege/SiegeGateTuning.cs`, `SiegeGame.Gates.cs` | When gates can be broken, the final bosses and all their numbers; how a run carries it out |
| `Siege/SiegeGame.TestStart.cs` | The shortcut to the final bosses for playtests; see Playtests |
| `Siege/SiegeGate.cs` | One gate: what can be hit, its health and how it looks |
| `Siege/SiegeLaneClosure.cs` | What shows at the mouth of a closed lane |
| `Siege/SiegeGateBosses.cs` | The gate warden and the Gatemaster |
| `Siege/SiegeHero.cs` | One player's experience, level, gold and equipment, and what they add up to |
| `Siege/SiegeRanks.cs`, `SiegeHero.Ranks.cs` | The rules of ability points; the ranks a hero holds, and what they and upgrade cards change |
| `Siege/SiegeAttributes.cs` | Strength, Agility and Intelligence: growth, worth, and the ranks ability points buy |
| `Siege/SiegeStats.cs`, `SiegeStatKind.cs`, `SiegeLevels.cs`, `SiegeRewards.cs` | The bonuses there are, and how they are written; what levels cost and give; what kills pay |
| `Siege/SiegeItemCatalog.cs`, `SiegeInventory.cs` | Items, recipes and prices; what a hero wears and carries, and how parts combine |
| `Siege/SiegeShop.cs`, `SiegeStall.cs` | Buying and selling; how the stall looks |
| `Siege/SiegeReach.cs` | How far from the hero lightning, stars and chains may strike |
| `Siege/SiegeEffects.cs`, `SiegeTrinkets.cs`, `SiegeTrinkets.Wounds.cs` | Numbers and texts of finished items' effects; what trinkets and finished items do; fire, bleeding, shaking and thorns |
| `Siege/SiegeBoonCatalog.cs`, `SiegeBoonCatalog.Champions.cs` | General upgrade cards, their numbers and the draw; each champion's own cards |
| `Siege/SiegeBoons.cs` | The upgrades a player has taken, and what the general ones do |
| `Siege/SiegeCurses.cs`, `SiegeProfile.cs` | Curses; unlocks, and records in all and per tier (`BestWave` counts waves on the way to a victory, the tiers' own also those after it) |
| `Siege/PlayerAccount.cs` | The save: experience, Sigils, and each champion's first win, unlocked and chosen passives |
| `Siege/SiegeAccountRewards.cs` | What a run pays, and paying it exactly once (`SiegeAccountRun`) |
| `Siege/SiegeAccountLevels.cs` | What an account level costs and pays |
| `Net/NetGame.AccountUi.cs` | The badge, the account screen and the pay on the result screen |
| `Siege/SiegePassiveCatalog.cs` | The passives, their prices, numbers and texts; which loadouts are valid |
| `Siege/SiegePassives.cs` | What a champion's passives do during a run, and how every machine learns of them |
| `Net/NetGame.PassivesUi.cs` | The passives screen, the two buttons that open it and the rows on the run's right edge |
| `Siege/SiegeDifficulty.cs` | The tiers: what each does, pays and says |
| `Siege/SiegeGame.Difficulty.cs` | The tiers in a run, the choice to go on, and when a run is recorded |
| `Net/NetGame.DifficultyUi.cs` | The chooser in champion select and its message, the tabs beside the wave number, the go-on cards |
| `Net/NetGame.Siege.cs` | Starting a run and its messages |
| `Net/NetGame.SiegeParty.cs` | The party size: the server's rules, the leader's choice, and what a host sends with the connection |
| `Net/NetGame.SiegeRules.cs`, `NetGame.SiegeRulesUi.cs` | The game settings in the lobby: the server's rules, the leader's choice and its message; their panel |
| `Net/NetGame.SiegeLobbyUi.cs` | The Siege page of the main menu, and the party in champion select |
| `Net/NetGame.SiegeUi.cs` | Waves, shrine, break, cards, votes, pointers and the result screen |
| `Net/NetGame.SiegeGates.cs`, `NetGame.SiegeGateUi.cs` | A joined player's hits on a gate; the gate panel, bars and pointers, and the wording of the finale |
| `Net/NetGame.SiegeHeroUi.cs`, `NetGame.SiegeShopUi.cs`, `NetGame.SiegeBuildUi.cs` | Gold and bonuses; the equipment grid, the inventory and the shop's panel; its shelf, build tree and bag |
| `Player/PlayerHud.Siege.cs` | The experience bar and the level |
| `Player/PlayerHud.Ranks.cs` | Rank pips, padlocks and the plus buttons on the ability bar |
| `Player/KitNumbers.cs` | The numbers in an ability's texts: the field, times what the hero makes of it |
| `Siege/SiegeShrine.cs` | The shrine's health, and how it shows: crystal, votive fires, light |
| `Art/siege_shop.py` | Models of the counter, the shopkeeper and the goods in the room |
| `Art/siege_shrine.py` | Model of the shrine. `SiegeShrine` finds the parts that move by their names |
| `Assets/Resources/Siege/*.prefab` | The shrine, the counter with the shopkeeper (posed by `SiegeStall`), and the two arenas. Generated by `SiegeSceneBuilder` with the map; the arenas also by **Anathema > Rebuild Siege Arenas** |

- **A solo run is a hosted session** on Netcode's single-player transport, which opens no port. There is no separate
  offline path: the server's side of the code is the same alone and together.
- **The rules of a new lobby travel with the host's connection** (`ConnectionPayload`: `[intent][name]`, then
  `[0][mode][size][lanes][duels]` from a host) and hold from the moment the server lets the host in, before anyone has a seat. A payload without them opens a
  free-for-all lobby on the default game settings. Players let in but not seated yet count towards the party (`Approve`).
- **Enemies have no NetworkObject.** The server creates and moves them; clients get spawns, snapshots and deaths as named
  messages. A client's hit goes through `Health.StrikeRelay`, its status effects through `Health.StatusRelay`.
- **Snapshots are split.** An unreliable message can't be larger than about 1,260 bytes, and a crowd is. `SiegeSnapshot` takes 9
  bytes for an unhurt enemy and 11 for a hurt one, and starts another message at `MaxBytes`. Each message stands on its own, so a
  lost one only delays the enemies in it. One holds 108 enemies, everybody hurt included: 15 to 18 kB a second for each player. The largest field
  is sent in several (`SiegeHordeGrowthTests`). Health travels as a share of the maximum that the spawn message gave.
- **A crowd is drawn as a handful of meshes.** Give an enemy no object, material or script of its own for its looks: a common body goes
  through `SiegeFigure`, a mark, effect or bar through `SiegeSheet`. The baked models have no skeleton: the baker writes
  every bone's place in every frame into a texture that their shader reads, so all enemies of a model are drawn in one go. Server code that asks about every other enemy goes through
  `SiegeCrowd`, which holds their positions as plain numbers for the frame. Sixty enemies take 1.8 to 2.5 ms a frame like that, less
  than 26 did before (2.3 to 3.3 ms), and ninety up to 2.8 ms. A full field of 108 takes 1.2 to 1.4 times as long as sixty (tests in batch mode, both in the same run: 3.3 to 3.8 ms against 2.8 to 3.2, drawing included). Measured in a development build without a window, drawing 1920 x 1080
  with 4x anti-aliasing on an i7-14700KF with an RTX 4080. A dedicated server needs 0.5 to 0.7 ms for sixty.
- **The living limit is set by feel, not by frame rate**, a decision of the designer's. With skinned monsters (`SiegeMonsterVisuals`) a built
  player at 1920 x 1080, Ultra, on a PC busy with other Unity runs took about 13 ms a frame with 60 enemies in view round the shrine, 25 ms
  with 108 and 48 ms with 212; 108 mostly out of view took 8 ms. Holding 60 fps would have meant a flat limit of about 65 to 80, fewer than
  before. Most of the time went into drawing. The themes' baked models draw 108 in a sixth of the time theirs took with
  skeletons (the table under the themes); the larger numbers have not been measured with them. To lower the limit, change
  `AliveFirst`, `AlivePerWave` and `AlivePerPlayer` in `SiegeTuning`.
- **`SiegeEnemy.Untouched` skips the questions about status effects** as long as an enemy has only the components it was made with. A
  new effect on enemies must therefore be a component on the enemy itself, or it is overlooked.
- **The server owns a hero's growth.** It sends experience, gold, item ids, ability and attribute ranks; every machine works out the
  bonuses from those by itself.
- **A hero's components outlive a fall.** `SiegeHero` and `SiegeBoons` sit on the player's object, which is moved and
  healed, never replaced, when they return. A retry removes and adds them.
- **An ability works on enemies if it only needs a `Health` on another team.** Don't assume a victim has a `NetPlayer`, a
  `CharacterController` or `Energy`.
- **A champion's LMB** must mark its hits `Hit.AsBasic()` and divide its wind-up and swing by `AttackSpeed`, or levels and
  weapons won't reach it. `SiegeHeroTests` checks every champion.
- **Healing that is a share of something** (maximum health, damage dealt) passes `share: true`, or ability damage raises it
  twice.
- **An ability can be unlearned.** Code that sets off another ability checks its `RunLocked`; an ability that reads a key other
  than its own checks `KeyTaken`, or Alt or Ctrl and that key would use it as well as spend a point.
- **An ability with charges** must override `ChargeTimers` and time them with `CooldownFactor`, or cooldown upgrades won't
  reach it.
- **On-kill upgrades are allowed here, and only here.** The arena's "no on-kill triggers" rule exists because the first kill
  decides a round. A champion's own kit is played in both, so it still follows that rule; put on-kill effects in
  `SiegeBoons.Killed`, or in a trinket. Size them for six kills a second alone, and more in a party.
- **A killed enemy is gone in the same frame.** Whatever counts the enemies an attack has hit must count those it killed too.
- **What a wave is made of doesn't depend on luck** (`SiegeTuning.Plan`), only the order does, because what it pays follows
  from it.
- **The shrine must survive one respawn.** A lone player who falls leaves it undefended for 20 s, on boss waves too.
  `SiegeBossTests` checks that; run it after changing `ShrineHealth`, the respawn or what enemies do to the shrine.
- **A wave ends with its last enemy, so none may get stuck.** An ordinary enemy that has tried to walk for 10 s without moving
  a metre or attacking is put on the nearest open floor with a clear way on (`SiegeEnemy.FreeIfStuck`). Bosses are left out,
  and so is whoever is stunned, rooted or waiting behind others. An enemy that attacks counts as fine, so an attack that can
  never land needs its own check: a marksman walks on until no scenery is in its line of fire. `SiegeMapTests` covers both.
- **Card and curse texts are generated from the numbers.** Unlock bits are saved: add new ones at the end and never renumber
  them. Upgrade, item and curse ids only travel between machines.
- **A champion's own card names an ability class and one of its fields,** as the rank tables do, so a renamed field has to be
  renamed there too. `SiegeAugmentTests` checks every card. A field that is only read in `Awake` can't be used, and an ability
  must read its fields as it is used rather than keep copies.
- **What earns upgrades is the boss's death** (`SiegeGame.ServerEnemyDied`), not the wave, so any boss added to a run pays.
- **Which wave wins a run** is `SiegeGame.WonAt`, and which boss a wave has can depend on the run: ask `SiegeGame` (`InFinale`,
  `FinaleBossOf`, `NextUpgradeWave`, `StrengthWave`) rather than `SiegeTuning` when it is about the run on screen. `BreachMask` never holds a shut lane.
- **A gate is a `Health` that only exists for attacks while it is open.** Many abilities look for every `Health` in the scene, so its
  object is switched off otherwise. It isn't a `SiegeEnemy`, and nothing that counts or rewards enemies sees it.
- **A gate warden is a boss that leads nothing.** Code that asks whether a wave's boss is there uses `SiegeTuning.LeadsWave`, not `IsBoss`.
- **The HUD's lower corners are taken:** levels on the left from y 604, equipment on the right from y 540 (of 1080). The gate panel is in
  the upper left corner, the list of upgrades in the upper right.
- **A finished item** is one line in `SiegeItemCatalog`, after everything it is built from, with the price of its recipe, and a
  picture named after its line. An item's number is what travels, so new ones go at the end; a recipe's is its item's plus
  `RecipeBase`. An effect that several items share is a ladder in `SiegeEffectTuning`, the strongest first: a new item has to stand
  above what goes into it. `SiegeBuildTests` checks that no item is weaker than its parts or loses their effect, that recipes get
  dearer with the tier, and that every place has something for each attribute. The first twelve items of a tab have a key
  (`WareKeys`).
- **An item effect that picks enemies by itself** at the aim point, or goes on from one to the next, takes its range from
  `SiegeReach` and says so (How far effects strike). One that raises all of its wearer's damage at any time belongs in
  `SiegeTrinkets.StandingDealtScale`, or ability tooltips leave it out.
- **Item pictures** are drawn by `Tools/IconRender/generate/siege_items.mjs` and rendered like the ability icons.
- **A run pays the account the difference** between what it is worth by now and what it has paid already (`SiegeAccountRun.Settle`,
  from `SiegeGame.EnterStage`). Nothing may therefore make a run worth less than before: waves, bosses, gates and curses only go up.
- **The account is this machine's.** Each player's own machine pays its own account from the run's state; a dedicated server has
  none. A run pays only the account it began under, so a run left over from a test can't reach the player's own.
- **The owner reports a loadout, the server settles it once.** `SiegePassives` asks until it is answered; the server accepts
  known ids of that champion, three at most and none twice, and repeats the answer to everyone. A second answer in the same run
  is ignored, so nothing can be swapped or paid out again. Which passives are owned, only the player's own machine knows.
- **What a passive pays on the owner's machine** (energy, the chalice, Festering, Faith) runs there. If only the server sees the
  reason for it, it sends a cue (`SiegePassives.Cue`).
- **Passive ids are saved in the account:** add new ones at the end and never renumber them. The rules for champion kits hold for
  passives too: nothing on a kill, and nothing on every basic hit without a condition.
- **The game settings are static** (`SiegeRules`), the same on every machine and fixed during a run. Loop over `SiegeMap.Lanes`, the lanes
  in use, and use `MaxLanes` only for what the scene is built with. Duels are decided in `SiegeEventTuning.CanOffer` alone: none offered, none held. A test
  that changes a setting calls `SiegeRules.Reset` when it is done.
- **An event is a stage** (`SiegeStage.Event`) that `NextWave` slips in before `ToNextWave`. The wave number has moved on by then, so an
  event's opponents are as strong as the coming wave, and what it pays follows from the wave before.
- **The arenas are real places,** 200 m from the shrine, built by every machine as a run begins; `Siege.unity` knows nothing of them.
  `SiegeMap.HoldInside`, `Inside` and `Next` ask `SiegeArenas` first. They are 90 m apart, so whatever looks for the nearest player or enemy in an event needs a range
  below that. A run only uses the first of the duel arenas.
- **Enemies of events** are the kinds from `Giant` on (`SiegeEventEnemies.Is`). They are no bosses (`IsBoss`): they drop, count and
  earn nothing by the rules of a wave. They can't be hurt, and a brain must not act, outside `Game.EventFighting`.
- **Only the owner knows a player's energy and cooldowns,** so the server sends `OpRefit` as they enter and as they leave. They
  can be in the middle of anything then. An ability that carries its caster somewhere over time, or shields them from the server's copy,
  must be ended by `SiegeGame.Refit` (and `Restore` for what the server holds), or it drags them back out of the arena or the shrine.
  `SiegeEventMoveTests` has the cases found so far.
- **A duel between players changes one player's team** (`NetPlayer.ServerSetTeam`) for as long as its fight lasts, and every ability,
  projectile, heal and hit check follows from that. `Reunite` puts it back when the fight ends, when players return, and when a run ends
  in the middle. Whatever remembers a team for longer than that is wrong afterwards, so both hold their fire until the change is made.
- **`SiegeWireTests` checks the network leg of enemy attacks** with two Unity processes, a dedicated server and a joined player. How to
  start them is at the top of the file.
- **Marks of one blow that cross** share `SiegeAttack.Once`, so whoever stands where they meet is struck once.
- `Counter.Caught` and `Brace.HitBlocked` are raised in the arena as well; only `SiegePassives` listens, and it exists only
  during a Siege run.
- **A new difficulty rule:** a tier constant and an effect in `SiegeDifficulty`, its `RuleName` and `Rule`, and an entry in
  `SiegeDifficultyRuleTests.Effects`.
- `SiegeDifficultyRuleTests.TierZero_IsTheRunAsItWas_NumberForNumber` holds the ordinary run's numbers a second time. Whoever
  retunes the ordinary run changes them there too.
- Tests must set `SiegeProfile.Prefix`, or finishing a run writes to the player's own progress.

## Known limits

- Events have been fought by test scripts and never by people. How hard the giant and the duels feel needs a playtest.
- Nobody has played the larger hordes yet. The tables of whole runs under Balance so far are from before them.
- Items, upgrades and passives of Siege were never balanced against each other for a fight between players.
- Two opponents start a duel with the energy they came with, which can be more for one of them.
- Runs on one or two lanes and runs without duels are neither balanced nor playtested. All numbers were set with three lanes and duels.
- The mirror image has blows of its own that resemble the champion's; it doesn't use their real abilities, items or upgrades.
- A tether click by the Hospitaller that finds no target still counts towards "every 3rd" and "every 5th" LMB upgrades.
- When a remote player's counter takes back a hit through defender's grace, the boss is not staggered.
- The result screen shows only your own deaths.
- Charged Arrival uses each machine's own idea of where the Psyker arrived, so an enemy at the edge of its radius can be Charged
  on one machine and not on another.
- Stored Impact shows how much is stored only on the hosting machine, which includes solo runs.
