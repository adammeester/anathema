# Siege

A co-op mode for one to three players: defend a shrine through 15 waves on a map of its own. Heroes gain levels and gold
from every kill, buy equipment at a shop on the map, and choose upgrades after the first two bosses. A run is meant to
take 20 to 30 minutes.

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

1. **Upgrades**, after waves 5 and 10 only. Each player chooses two, one after the other, from three cards each. The first
   three are all rare.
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

A level gives 2 points* of the champion's primary attribute and 1* of each other. An attribute does the same for every
champion: the primary one only grows faster, and raises no damage by itself. All three count from 0 at level 1, where a hero is
exactly the arena's champion. An Agility hero gains a little less LMB damage per level, because it multiplies with attack speed.

Once every ability is at its highest rank, ability points buy ranks of any attribute instead, in any order and without a last
one, so there is always something left to spend points on. Until then attributes only grow with levels. The abilities take 27
points, the Bullgryn's 22, so the first attribute rank comes at hero level 28 (his at 23): around wave 31* (his 25), in endless
waves. Click the plus beside it, or press Alt (or Ctrl) and 1, 2 or 3. A bought rank of Strength raises maximum health without
healing, unlike a new level, so saved points are no heal in a fight.

Attack speed from everything together stops at +125% (`MaxAttackSpeed`), and no more Agility is sold there. The numbers are in
`SiegeAttributes`; a champion's primary attribute is `"primary"` in `Resources/SiegeRanks/<Character>.json`.

A hero should be about level 15* and well equipped by the last wave. Enemies grow to match: their health by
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

## Shop and equipment

Walk up to the shop (`SiegeShop.Reach`) and press `B` to trade, also during a wave. `I` shows what is worn, anywhere.
Buying equips the item at once; there is no bag. A hero has one place each for a weapon, helmet, armour, gloves and
necklace, and two each for rings and trinkets.

Items come in three tiers. A better tier of an item that is already worn costs the difference, and an item that is sold or
replaced pays back part of its price (`SellShare`). Most items add to a hero's numbers (`SiegeStats`); trinkets have an
effect instead.

### Forging

The shop's last tab makes items out of others. Its recipes come in four tiers, and what one tier makes goes into the next. A
forged item gives all its parts' numbers and more, and takes one place where its parts took two.

| Tier | Made of | What it adds | Price* |
| --- | --- | --- | --- |
| 1 | Two shop items of tier 1 | Numbers only | 250 to 310 |
| 2 | A tier 1 recipe and a trinket | The trinket's effect, a little stronger | 630 to 900 |
| 3 | Mostly a tier 2 recipe and an item from another place | More of the effect, or something added to it | 1,480 to 1,760 |
| Unique | A tier 3 recipe and something dear | An effect nothing else has | 2,700 to 2,900 |

- **Whatever is worn of a recipe is used up and counts at its full price**, however deep in the recipe it is: two tier 1 items
  count towards a unique one. The merchant adds the rest, so anything can be built up step by step or bought outright for
  the same gold. A lower tier of a part counts too, and so does a higher one worn in the new item's place, unless that is
  worth more than what is being made.
- If something else is worn in its place, that is traded in like any other item.
- **Unique items open when the second boss falls** (`SiegeItemCatalog.UniqueBosses`), at the end of wave 10. A hero wears one at most.
- The same effect from two worn items never adds up: the stronger one counts. That is why a trinket isn't sold to a hero who
  wears something made with it, and why no forged item can be worn twice.

**Tier 1**

| Item | Made of | Price* |
| --- | --- | --- |
| Tempered Sabre | Militia Sword, Copper Band | 300 |
| Bound Staff | Ashwood Staff, Quartz Ring | 300 |
| Lined Helm | Iron Helm, Woollen Hood | 290 |
| Studded Coat | Iron Plate, Hide Jerkin | 310 |
| Corded Grips | Leather Gloves, Linen Wraps | 290 |
| Twin Locket | Garnet Amulet, Silver Pendant | 290 |
| Braided Ring | Stone Ring, Copper Band | 250 |

**Tier 2**

| Item | Made of | Price* | Effect, in short |
| --- | --- | --- | --- |
| Thunder Falchion | Tempered Sabre, Storm Chime | 780 | Lightning every 6 LMB uses, harder than the chime's |
| Sundial Staff | Bound Staff, Sand Glass | 800 | Ability uses shorten cooldowns more |
| Boneset Helm | Lined Helm, Bone Charm | 730 | Kills give a larger barrier for longer |
| Votive Cowl | Lined Helm, Keeper's Candle | 750 | The candle's healing and mending, more and from further away |
| Votive Mail | Studded Coat, Keeper's Candle | 770 | The same, on armour |
| Courier's Coat | Studded Coat, Swift Anklet | 710 | More speed after Space |
| Duelling Gauntlets | Corded Grips, Fencer's Token | 750 | A harder prepared LMB hit |
| Ember Locket | Twin Locket, Ember Feather | 820 | Restores more health, sooner again |
| Gilded Ring | Braided Ring, Lucky Coin | 630 | More gold from enemies |
| Thunderstep Anklet | Storm Chime, Swift Anklet | 900 | Both effects, and Space calls the lightning too |

**Tier 3**

| Item | Made of | Price* | Effect, in short |
| --- | --- | --- | --- |
| Tempest Blade | Thunder Falchion, Champion's Band | 1,750 | Lightning on more enemies, more often and harder |
| Staff of Hours | Sundial Staff, Heartfire Amulet | 1,760 | Cooldowns shortened more often |
| Crown of Bone | Boneset Helm, Warden's Ring | 1,600 | Kills also restore health |
| Vigil Hood | Votive Cowl, Ruby Amulet | 1,480 | Q, E and R heal the wearer and nearby allies |
| Shrinewarden's Plate | Votive Mail, Guard's Ring | 1,500 | Heals everyone near the shrine and mends it faster |
| Windrunner's Leathers | Courier's Coat, Fencer's Gloves | 1,480 | Space also gives damage reduction |
| Riposte Gauntlets | Duelling Gauntlets, Duelist's Band | 1,500 | The prepared hit also strikes enemies around the target |
| Starweaver's Wraps | Corded Grips, Starlit Pendant | 1,550 | Q, E and R call down a star |
| Phoenix Heart | Ember Locket, Amethyst Ring | 1,600 | Restores more, and burns enemies nearby |
| Ring of Two Paths | Champion's Band, Archmage's Ring | 1,700 | RMB, Q, E and R raise LMB damage for a moment |
| Miser's Signet | Gilded Ring, Warden's Ring | 1,500 | More gold, and damage reduction for gold that is carried |

**Unique**

| Item | Made of | Price* | Effect, in short |
| --- | --- | --- | --- |
| Worldsplitter | Tempest Blade, Thunderstep Anklet | 2,900 | The strongest lightning, also with Space, which gives speed |
| Endless Hour | Staff of Hours, Archmage's Wraps | 2,850 | F makes RMB, Q, E, R and Space ready at once |
| Bone King's Crown | Crown of Bone, Champion's Gloves | 2,700 | Every tenth kill sends out a wave of bone |
| Sanctuary Plate | Shrinewarden's Plate, Champion's Helm | 2,700 | Heals further and more; the shrine takes less damage while the wearer is near |
| Sunheart | Phoenix Heart, Archmage's Ring | 2,700 | Restores the most, burns the hardest, and heals allies nearby |
| Cometfall Wraps | Starweaver's Wraps, Heartfire Amulet | 2,700 | Three stars, each on an enemy of its own |

A run pays about 5,500 gold a hero: one or two tier 1 recipes by wave 3, tier 2 around wave 5, tier 3 from wave 8, and one
unique item with a modest set around it, or two of tier 3.

## Reading attacks

Every enemy attack marks the ground before it lands.

| Colour | Meaning |
| --- | --- |
| Red | Leave it, or stop the attacker with a stun, silence or knockback |
| Orange | A heavy blow. Can't be interrupted, but a counter or i-frames through it **stagger** a boss |
| Purple | A channel over the whole map. Stun or silence the boss to stop it and stagger it |

A staggered boss can't act for a few seconds (`StaggerSeconds`) and takes more damage (`StaggerDamage`).

## On-kill upgrades

Cards marked KILL answer an enemy's death. The kill belongs to whoever lands the killing blow, and any damage of theirs
counts: attacks, damage over time and other upgrades. Enemies that fall with their boss count for nobody. Elsewhere
an upgrade's damage never sets off another upgrade; its kills do, so exploding enemies chain.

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
| `Siege/SiegeRanks.cs`, `SiegeHero.Ranks.cs` | The rules of ability points; the ranks a hero holds and what they change |
| `Siege/SiegeAttributes.cs` | Strength, Agility and Intelligence: growth, worth, and the ranks ability points buy |
| `Siege/SiegeStats.cs`, `SiegeLevels.cs`, `SiegeRewards.cs` | The bonuses there are; what levels cost and give; what kills pay |
| `Siege/SiegeItemCatalog.cs`, `SiegeInventory.cs` | Items and prices; the places a hero wears them in |
| `Siege/SiegeShop.cs`, `SiegeStall.cs` | Buying and selling; how the stall looks |
| `Siege/SiegeForge.cs`, `SiegeTrinkets.cs` | Numbers and texts of forged items' effects; what trinkets and forged items do |
| `Siege/SiegeBoonCatalog.cs`, `SiegeBoons.cs` | Upgrade cards and numbers; what a taken upgrade does |
| `Siege/SiegeCurses.cs`, `SiegeProfile.cs` | Curses; unlocks and records |
| `Net/NetGame.Siege.cs` | Starting a run and its messages |
| `Net/NetGame.SiegeUi.cs` | Waves, shrine, break, cards, votes, pointers and the result screen |
| `Net/NetGame.SiegeHeroUi.cs`, `NetGame.SiegeShopUi.cs`, `NetGame.SiegeForgeUi.cs` | Gold and bonuses; the equipment grid, the inventory and the shop's panel; its forge tab |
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
  `SiegeBoons.Killed`, or in a trinket.
- **What a wave is made of doesn't depend on luck** (`SiegeTuning.Plan`), only the order does, because what it pays follows
  from it.
- **The shrine must survive one respawn.** A lone player who falls leaves it undefended for 20 s, on boss waves too.
  `SiegeBossTests` checks that; run it after changing `ShrineHealth`, the respawn or what enemies do to the shrine.
- **A wave ends with its last enemy, so none may get stuck.** An ordinary enemy that has tried to walk for 10 s without moving
  a metre or attacking is put on the nearest open floor with a clear way on (`SiegeEnemy.FreeIfStuck`). Bosses are left out,
  and so is whoever is stunned, rooted or waiting behind others. An enemy that attacks counts as fine, so an attack that can
  never land needs its own check: a marksman walks on until no scenery is in its line of fire. `SiegeMapTests` covers both.
- **Card and curse texts are generated from the numbers.** Upgrade, item and curse ids travel between machines, and unlock
  bits are saved: add new ones at the end and never renumber them.
- **The HUD's lower corners are taken:** levels on the left from y 604, equipment on the right from y 540 (of 1080).
- **A recipe** is one `Forge` line in `SiegeItemCatalog`, under its tier and after everything it is made of, and a picture named
  after its line. An effect that several items share is a ladder in `SiegeForgeTuning`, the strongest first: a new item has to
  stand above what goes into it. `SiegeShopTests` checks that no recipe is weaker than its parts or loses their effect. The shop
  has twelve keys for a tab (`WareKeys`), so a tier holds twelve recipes at most.
- **Item pictures** are drawn by `Tools/IconRender/generate/siege_items.mjs` and rendered like the ability icons.
- Tests must set `SiegeProfile.Prefix`, or finishing a run writes to the player's own progress.

## Known limits

- Damage over time counts as a hit for Arc Lightning and Blood Rite.
- A tether click by the Hospitaller that finds no target still counts towards "every 3rd" and "every 5th" LMB upgrades.
- When a remote player's counter takes back a hit through defender's grace, the boss is not staggered.
- The result screen shows only your own deaths.
