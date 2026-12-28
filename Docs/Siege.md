# Siege

A co-op mode for one to three players: defend a shrine through 15 waves on a map of its own. Heroes gain levels and gold
from every kill, buy equipment at a shop on the map, and earn upgrades to their abilities by killing bosses. A run is meant
to take 20 to 30 minutes.

Champions start a run exactly as they are in the arena. Everything they gain lasts for that run only.

Enemies are nameless placeholders built from primitives. No names or text in this mode refer to the Warhammer setting.

Numbers marked * are being balanced: the constants named beside them are what counts.

## Playing it

- **Alone:** main menu > SIEGE (SOLO) > pick a champion > START RUN. No name, server or connection is needed.
- **Together:** host or join a lobby as usual; the leader picks SIEGE as the game mode and everyone readies up.

## The map

The shrine stands in the middle of a round plaza. Three walled lanes lead out from it, blue, green and gold, each to the
gate its enemies come through; an open gate glows red. Wave 1 uses one gate, the waves up to the first boss two, and every wave from then on all three
(`SiegeTuning.OpenGates`). During the break, arrows point to the gates of the coming wave.

The merchant has a room off the plaza, between the blue and the green lane. Enemies don't pass through it, but they follow a
hero in, so it is no shelter. Nobody can leave the floor: walls stop walking, leaps look for clear ground, and `SiegeMap.HoldInside` catches whatever slips through.

The scene, `Siege.unity`, is generated: **Anathema > Rebuild Siege Map**. It never comes up in the arena rotation.

## A run

A run is 15 waves (`WaveCount`). Every fifth (`BossEvery`) is a boss wave: the Breaker on 5, the Herald on 10 and the
Tyrant on 15. Between two waves:

1. **Upgrades**, only if a boss fell during the wave: two for each player per boss (`BoonPicks`). See Upgrades.
2. **Vote** on the coming wave's risk. It ends as soon as everyone has voted. Boss waves have no vote.
3. **Break** of 20 s* (`BreakSeconds`; `FirstBreakSeconds` before wave 1) to go shopping. `G` readies up, and the wave
   starts at once when every living player has. Alone, that is one press.

Living players recover part of their health when a wave is cleared (`WaveHeal`), and elites and bosses drop orbs that heal
a share of maximum health (`OrbHeal`).

**The run is lost only when the shrine's health reaches 0.** A fallen player returns beside the shrine after 20 s
(`RespawnSeconds`) at full health, on every wave, whether or not the wave ends in the meantime. They keep their level,
gold, equipment and upgrades, and can still choose and vote. Only a curse changes the delay.

## Risks

| Risk | What it adds | What it pays |
| --- | --- | --- |
| Steady | Nothing | Nothing |
| Elite Hunt | An elite brute (`EliteHealth`) | A bounty of gold for every player when it falls (`EliteBounty`), on top of its normal reward |
| Relic | A curse for the rest of the run | More gold and experience from every kill for the rest of the run (`RelicBonus`). Relics add up |
| Hold Ground | Stand on a marked spot for a time (`HoldSeconds`) | The shrine is mended (`HoldReward`), or hurt if the ground isn't held (`HoldPenalty`) |

## Levels, gold and experience

Every kill pays every player in full, whoever landed it. Larger parties face more enemies, so each kill pays less and
heroes grow at the same pace alone and together. What a wave pays is in `SiegeRewards`; what a level costs and gives is in
`SiegeLevels`. Each level adds maximum health, attack damage (LMB), ability damage and attack speed. Ability damage raises
everything that isn't a basic hit, and healing and shields with it.

Experience is the bar under the abilities, with the level at its left end. Gold and all bonuses are in the lower left corner.

A hero should be about level 15* and well equipped by the last wave. Enemies grow to match: their health by
`HealthPerWave`, their damage by `DamagePerWave`, their number by `BudgetPerWave`.

## Ability levels

Each hero level gives one ability point. Click the plus above an ability, or press Ctrl and its key, to spend one; points
can be saved, and nothing is refunded. A higher rank improves two or three of that ability's own numbers.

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

## Upgrades

Upgrades improve the basic attack or an ability, and only killing a boss earns them. Every boss that falls gives each player
two (`BoonPicks`), whichever wave it came in and whoever landed the blow; no other wave gives any. They are chosen when the
wave is over, one after the other, from three cards each. The boss of the last wave ends the run, so it gives none.

- **A champion's own cards** (`SiegeBoonCatalog.Champions.cs`) change numbers of one ability, such as one more jump for the
  Psyker's Chain Lightning. Most can be taken two to four times, and every stack does the same again: an amount is added
  once more, and shares compound. A card shows what the numbers would become, with the ability's rank included.
- **General cards** (`SiegeBoonCatalog.cs`) are tied to a key instead of a champion, such as "Every 3rd hit of LMB".
- Each offer holds at least two of the champion's own cards (`OwnCards`), and ones already taken come up more often
  (`BuildWeight`), so a run can be built around one key. The first offer for each boss holds at least one rare card.

"Abilities" on a card means everything that isn't a basic hit: damage over time and the damage of upgrades as well.

## Shop and equipment

Walk up to the shop (`SiegeShop.Reach`) and press `B` to trade, also during a wave. `I` shows what is worn, anywhere.
Buying equips the item at once; there is no bag. A hero has one place each for a weapon, helmet, armour, gloves and
necklace, and two each for rings and trinkets.

Items come in three tiers. A better tier of an item that is already worn costs the difference, and an item that is sold or
replaced pays back part of its price (`SellShare`). Most items add to a hero's numbers (`SiegeStats`); trinkets have an
effect instead.

## Reading attacks

Every enemy attack marks the ground before it lands.

| Colour | Meaning |
| --- | --- |
| Red | Leave it, or stop the attacker with a stun, silence or knockback |
| Orange | A heavy blow. Can't be interrupted, but a counter or i-frames through it **stagger** a boss |
| Purple | A channel over the whole map. Stun or silence the boss to stop it and stagger it |

A staggered boss can't act for a few seconds (`StaggerSeconds`) and takes more damage (`StaggerDamage`).

## On-kill upgrades

Some general cards answer an enemy's death. The kill belongs to whoever lands the killing blow. Killing Spree and Momentum
count every kill, Grim Harvest only those of LMB, and Volatile Remains only those of abilities. Enemies that fall with their
boss count for nobody. Elsewhere an upgrade's damage never sets off another upgrade; its kills do, so exploding enemies chain.

## Unlocks

Runs unlock more upgrades and curses to be offered, never permanent power, so a new player is not weaker and the arena
modes are unaffected. Progress is kept in this machine's `PlayerPrefs` under `Anathema.Siege.`.

## Code

| File (`Assets/Scripts/`) | What |
| --- | --- |
| `Siege/SiegeTuning.cs` | Waves, enemies, risks, the shrine, bosses' health and all timings |
| `Siege/SiegeGame.cs` | The director: stages, spawning, votes, readiness, returns, win and loss |
| `Siege/SiegeMap.cs` | Where the shrine, shop, lanes and gates are, and where the floor ends |
| `Assets/Editor/SiegeSceneBuilder.cs` | Builds `Siege.unity` from the same numbers |
| `Siege/SiegeEnemy.cs`, `SiegeBrain.cs` | One enemy; how the three ordinary kinds behave |
| `Siege/SiegeBossBrain.cs`, `SiegeBossBrains.cs`, `SiegeBosses.cs` | Moves bosses share; each boss's attacks and numbers; their names and bodies |
| `Siege/SiegeHazard.cs` | Marked ground and the blow that lands on it |
| `Siege/SiegeHero.cs` | One player's experience, level, gold and equipment, and what they add up to |
| `Siege/SiegeRanks.cs`, `SiegeHero.Ranks.cs` | The rules of ability points; the ranks a hero holds, and what they and upgrade cards change |
| `Siege/SiegeStats.cs`, `SiegeLevels.cs`, `SiegeRewards.cs` | The bonuses there are; what levels cost and give; what kills pay |
| `Siege/SiegeItemCatalog.cs`, `SiegeInventory.cs` | Items and prices; the places a hero wears them in |
| `Siege/SiegeShop.cs`, `SiegeStall.cs`, `SiegeTrinkets.cs` | Buying and selling; how the stall looks; what trinkets do |
| `Siege/SiegeBoonCatalog.cs`, `SiegeBoonCatalog.Champions.cs` | General upgrade cards, their numbers and the draw; each champion's own cards |
| `Siege/SiegeBoons.cs` | The upgrades a player has taken, and what the general ones do |
| `Siege/SiegeCurses.cs`, `SiegeProfile.cs` | Curses; unlocks and records |
| `Net/NetGame.Siege.cs` | Starting a run and its messages |
| `Net/NetGame.SiegeUi.cs` | Waves, shrine, break, cards, votes, pointers and the result screen |
| `Net/NetGame.SiegeHeroUi.cs`, `NetGame.SiegeShopUi.cs` | Gold and bonuses; the equipment grid, the inventory and the shop's panel |
| `Player/PlayerHud.Siege.cs` | The experience bar and the level |
| `Player/PlayerHud.Ranks.cs` | Rank pips, padlocks and the plus buttons on the ability bar |
| `Siege/SiegeShrine.cs` | The shrine's health, and how it shows: crystal, votive fires, light |
| `Art/siege_shop.py` | Models of the counter, the shopkeeper and the goods in the room |
| `Art/siege_shrine.py` | Model of the shrine. `SiegeShrine` finds the parts that move by their names |
| `Assets/Resources/Siege/*.prefab` | The shrine, and the counter with the shopkeeper (posed by `SiegeStall`). Generated by `SiegeSceneBuilder` with the map |

- **A solo run is a hosted session** on Netcode's single-player transport, which opens no port. There is no separate
  offline path: the server's side of the code is the same alone and together.
- **Enemies have no NetworkObject.** The server creates and moves them; clients get spawns, snapshots and deaths as named
  messages. A client's hit goes through `Health.StrikeRelay`, its status effects through `Health.StatusRelay`.
- **The server owns a hero's growth.** It sends experience, gold, item ids and ability ranks; every machine works out the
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
  than its own checks `KeyTaken`, or Ctrl and that key would use it as well as spend a point.
- **An ability with charges** must override `ChargeTimers` and time them with `CooldownFactor`, or cooldown upgrades won't
  reach it.
- **On-kill upgrades are allowed here, and only here.** The arena's "no on-kill triggers" rule exists because the first kill
  decides a round. A champion's own kit is played in both, so it still follows that rule; put on-kill effects in
  `SiegeBoons.Killed`, or in a trinket.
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
- **The HUD's lower corners are taken:** levels on the left from y 640, equipment on the right from y 540 (of 1080).
- **Item pictures** are drawn by `Tools/IconRender/generate/siege_items.mjs` and rendered like the ability icons.
- Tests must set `SiegeProfile.Prefix`, or finishing a run writes to the player's own progress.

## Known limits

- A tether click by the Hospitaller that finds no target still counts towards "every 3rd" and "every 5th" LMB upgrades.
- When a remote player's counter takes back a hit through defender's grace, the boss is not staggered.
- The result screen shows only your own deaths.
