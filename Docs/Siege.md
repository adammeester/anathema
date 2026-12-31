# Siege

A co-op mode for one to five players: defend a shrine through 15 waves on a map of its own. Heroes gain levels and gold
from every kill, buy equipment at a shop on the map, and earn upgrades to their abilities by killing bosses. A run is meant
to take 20 to 30 minutes. Five difficulty tiers and waves without an end after a victory are there for more.

Champions start a run as they are in the arena, with up to three passives the player has unlocked for them (Champion passives).
What they gain during a run lasts for that run only. What stays is the player's account: experience and Sigils.

Enemies use 27 animated models. Their combat roles, attack warnings and collision sizes are independent of their appearance.
See [Monster animation](SiegeMonsters.md) for the roster, playback timing and death previews.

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

## The map

The shrine stands in the middle of a round plaza. Three walled lanes lead out from it, blue, green and gold, each to the
gate its enemies come through; an open gate glows red. Wave 1 uses one gate, the waves up to the first boss two, and every wave from then on all three
(`SiegeTuning.OpenGates`). During the break, arrows point to the gates of the coming wave.

The merchant has a room off the plaza, between the blue and the green lane. Enemies don't pass through it, but they follow a
hero in, so it is no shelter. Nobody can leave the floor: walls stop walking, leaps look for clear ground, and `SiegeMap.HoldInside` catches whatever slips through.

The scene, `Siege.unity`, is generated: **Anathema > Rebuild Siege Map**. It never comes up in the arena rotation.

## A run

A run is 15 waves (`WaveCount`); after the last of them the players may play on (Endless). Every fifth (`BossEvery`) is a
boss wave: the Breaker on 5, the Herald on 10 and one of five final bosses on 15 (see The final bosses). Between two waves:

1. **Upgrades**, only if a boss fell during the wave: two for each player per boss (`BoonPicks`). See Upgrades.
2. **Vote** on the coming wave's risk. It ends as soon as everyone has voted. Boss waves have no vote.
3. **Break** of 20 s* (`BreakSeconds`; `FirstBreakSeconds` before wave 1) to go shopping. `G` readies up, and the wave
   starts at once when every living player has. Alone, that is one press.

Living players recover part of their health when a wave is cleared (`WaveHeal`), and elites and bosses drop orbs that heal
a share of maximum health (`OrbHeal`).

**The run is lost only when the shrine's health reaches 0** before the last boss has fallen. A fallen player returns beside the
shrine after 20 s (`RespawnSeconds`) at full health, on every wave, whether or not the wave ends in the meantime. They keep
their level, gold, equipment and upgrades, and can still choose and vote. Only a curse changes the delay.

**Larger parties** face more enemies in every wave, and bosses and elites with more health. Each player who joins adds more
than the one before (`SiegeTuning.CountScale`, `BossHealthScale`). Ordinary enemies keep their health.

**How many can be alive at once** (`SiegeTuning.MaxAlive`) grows too: 26 on wave 1, one more every wave, and a quarter more for
each player after the first. The rest of a wave waits at the gates. It goes on rising past the last wave.

| Players | Wave 1 | Wave 8 | Wave 15 |
| --- | --- | --- | --- |
| 1 | 26 | 33 | 40 |
| 2 | 32 | 41 | 50 |
| 3 | 39 | 50 | 60 |
| 4 | 46 | 58 | 70 |
| 5 | 52 | 66 | 80 |

| Players | Enemies per wave | Boss health | Elite health, in ordinary brutes |
| --- | --- | --- | --- |
| 1 | x1 | x1 | 2.5 |
| 2 | x1.6 | x1.8 | 4.5 |
| 3 | x2.4 | x2.9 | 7.25 |
| 4 | x3.4 | x4.3 | 10.75 |
| 5 | x4.6 | x6 | 15 |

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

## Difficulty

The leader chooses a tier in champion select, and it is kept for a retry. Tier 0, shown as Normal, is the run as described above.
Every tier adds one rule to those of the tiers below it (`SiegeDifficulty`), and the texts are written from the numbers.

| Tier | Adds | Account pay |
| --- | --- | --- |
| 1 | From wave 3, one brute of every wave without a boss is an elite. It replaces an ordinary one, and an Elite Hunt's bounty is never on it | x1.25 |
| 2 | A random curse from the start. It doesn't raise the gold and experience from kills, nor the account's pay for curses: only relics do | x1.5 |
| 3 | Breaks of 12 s* (`ShortBreakSeconds`), and waves arrive in 30% less time (`DenseArrival`) | x1.8 |
| 4 | Everything a boss's attack takes is 20% shorter: warning, recovery, the pause after it (`FastBossTime`) | x2.1 |
| 5 | From wave 10, the boss before it returns beside every boss, with 70% of its health (`SecondBossHealth`). The wave breaks only when both have fallen, and each earns its own upgrades | x2.5 |

A tier opens by winning on the one below it. Winning on a higher one a friend had opened counts for those in between. Unlocks
are kept on each player's own machine, so the server takes a leader's word for which tiers they have opened, but checks that
the tier exists and that the sender leads. If the leader changes in the lobby, the tier goes back to Normal.

## Endless

When the boss of the last wave falls, the run is won and recorded. Then everybody votes for 30 s (`GoOnSeconds`): going on
takes more than half of the players, and a tie or no answer ends the run. After that it lasts until the shrine falls. It stays a
won run, and the result screen shows the wave it reached.

- The last boss's upgrades are chosen first, then waves, votes, breaks and a boss every fifth wave go on as before. The
  Breaker, the Herald and a final boss take turns, each as tough as the last wave's, and all five final bosses come up before
  one returns. Upgrades keep coming until none are left, then the choice is skipped.
- Every wave multiplies enemies' health, their damage and what they do to the shrine by 1.08 (`EndlessPerWave`), so they double
  every nine waves. Heroes go on gaining levels, but each adds the same amount, so this overtakes every build.
- The number of enemies and the time they arrive over stay those of the last wave, or late waves would only take longer.
- The tier's rules still hold, and each further wave pays the account 6 Sigils times the tier.

### Balance so far

These runs are from before the forge, the upgrades from bosses, attributes and critical hits. They have to be measured again.

Measured with a bot that plays alone, reacts after 0.2 to 0.4 s and gets out of seven blows in ten. Wins out of three runs each, the same
three seeds on every tier:

| Tier | Khorne Berserker | Psyker | Hospitaller | All | Wave reached, on average |
| --- | --- | --- | --- | --- | --- |
| 0 | 3 | 1 | 3 | 7 of 9 | 15.0 |
| 1 | 3 | 0 | 0 | 3 of 9 | 14.3 |
| 2 | 3 | 1 | 1 | 5 of 9 | 14.3 |
| 3 | 3 | 0 | 1 | 4 of 9 | 13.1 |
| 4 | 3 | 0 | 1 | 4 of 9 | 13.2 |
| 5 | 2 | 0 | 0 | 2 of 9 | 11.7 |

So the highest tier is clearly harder than tier 0, but nine runs can't tell neighbouring tiers apart, and champions differ more than
tiers do. Six endless runs on tier 0 ended on waves 17 to 24. Co-op hasn't been measured.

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
  fastest weapon, helmet, armour and gloves there are, all four.
- Levels bring a hero to the first limit around level 35 to 41, sooner with ranks. In the fifteen waves nobody meets either: at
  level 15 an Agility hero has 42% from levels and everyone else 21%, and the fastest set adds 66%.
- More Agility still counts up beyond a limit, but raises attack speed no further. An Agility hero still gets its LMB damage, so
  ranks stay on sale. For everyone else it would do nothing, so no rank of it is sold. The panel shows MAX, and the tip and the
  shop say which limit it is.
- What a champion's own abilities add for a while comes on top: the Ork Nob's F, Red Thirst, and the Khorne Berserker's rage.

The numbers are in `SiegeAttributes` and `SiegeHero`; a champion's primary attribute is `"primary"` in `Resources/SiegeRanks/<Character>.json`.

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

### Ultimates and energy

Only in a run; the arena is unchanged. The numbers are constants in `SiegeHero`.

- **Ultimates** have a 75 s cooldown (`UltimateCooldown`) and still need the full energy bar. Cooldown reduction shortens it, to
  45 s at its 40% limit. Effects that take seconds off cooldowns or reset them don't touch it (`Ability.RunCooldown`), which matters
  for the Bullgryn, whose ultimate is on R. Shoving his wall is part of the same use.
- **Energy** from hits, heals, blocks and counters is worth half (`EnergyShare`).
- **Crowds:** one enemy pays that half in full. Any other enemy hit within 0.25 s pays a quarter of it (`ExtraEnemyEnergy`).
- Refunds and Stored Energy are paid whole: they go through `Energy.Restore`, not `Energy.Gain`. A new ability that gives its
  cost back has to do the same.

## Upgrades

Upgrades improve the basic attack or an ability, and only killing a boss earns them. Every boss that falls gives each player
two (`BoonPicks`), whichever wave it came in and whoever landed the blow; no other wave gives any. They are chosen when the
wave is over, one after the other, from three cards each. What the boss of the last wave earned is chosen only if the players
go on (Endless).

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

### Attributes on items

Most items carry points of an attribute beside their other numbers: Strength on helmets, armour and stone rings, Agility on
gloves, Intelligence on staves and amulets, Agility and Intelligence on wraps, and whatever is forged from them.

| Attribute | Shop items, tier 1 to 3* | Forged items* |
| --- | --- | --- |
| Strength | 3 to 21 | 4 to 52 |
| Agility | 2 to 10 | 2 to 14 |
| Intelligence | 2 to 19 | 3 to 30 |

- A point is worth the same as one from a level, so 10 Agility on a pair of gloves is 15% attack speed, and 7.5% LMB damage*
  besides for an Agility hero. That is why Agility comes in smaller numbers: a point of it does about as much for a hero as two
  of the others.
- With the pointer on an item, the shop's bottom line gives what its points come to for the hero who is looking, LMB damage
  included.
- They cost no ability points, open no ranks and go when the item does. The panel's tip and the inventory say how many there are.
- They stand in for most of the plain health, attack speed and ability damage items used to have. Helmets keep plain attack
  speed, and the Quartz Ring's line plain ability damage, and so does what is forged from them.
- `SiegeAttributes.Effects` turns an item's points into bonuses. Compare items by what comes out of it, not by their fields.

### Critical hits

An LMB hit can be a critical one, which deals 1.5 times its damage (`SiegeHero.CriticalDamage`). The chance comes from
equipment alone: the Copper Band's line of rings, the Leather Gloves' line, and whatever is forged from them. It adds up over
everything worn: 23%* with the best of each the shop sells, 53%* with everything forged for it.

- The server rolls once for every enemy a hit strikes, so a swing through a crowd can be critical for some of them, and a beam
  rolls each time it strikes.
- Abilities, damage over time and what trinkets and upgrades add to an LMB hit are never critical.
- A pale star on the enemy and a sharper sound show it to every player.
- It multiplies LMB damage and attack speed. At a run's usual numbers 1% is worth about as much as 0.6% attack speed, which is
  how items are weighed against each other.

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
| Endless Hour | Staff of Hours, Archmage's Wraps | 2,850 | The ultimate makes the other abilities ready at once |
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

### The final bosses

A run ends with one of five, picked at random, and never with the one this player (online, the host) met at the end of their last
run (`SiegeGame.FinalBoss`, `SiegeFinalBosses.Order`). All have the same health, change below half of it, and turn on the shrine
now and then. The break before the last wave says which one is coming.

| Boss | The fight | Its whole-arena blow | Below half health |
| --- | --- | --- | --- |
| Tyrant | A duel: combos, charges, rings and a channel | A path and a spot in turn | Faster |
| Colossus | Slow. Falling rocks, and slams that send rings outwards: step over them onto ground that has just been struck | Only the ground behind a fallen boulder is clear | More rocks, one more ring |
| Weaver | Keeps away and teleports. Walls of beams, the lattice, and beams in every direction. Its orange lance is the chance to stagger it | A path | A third wall, and the lattice crosses itself |
| Tempest | Fast. The storm, three dashes in a row, and lightning under the players' feet | A path | A fourth dash, more lightning, a fiercer storm |
| Matriarch | Pools and nests, and it pounces on whoever is furthest away | A spot | Two pounces in a row, more pools, one more nest |

## On-kill upgrades

Some general cards answer an enemy's death. The kill belongs to whoever lands the killing blow. Killing Spree and Momentum
count every kill, Grim Harvest only those of LMB, and Volatile Remains only those of abilities. Enemies that fall with their
boss count for nobody. Elsewhere an upgrade's damage never sets off another upgrade; its kills do, so exploding enemies chain.

## Account

What a run did pays the player's account: experience, which only raises the account's level, and Sigils, which unlock
passives. All of it is in `SiegeAccountRewards`, and the account screen (click the badge on the main menu) lists the same
numbers.

| For | Sigils |
| --- | --- |
| Each wave cleared (`Wave`) | 4 |
| Each wave past 15 (`WaveBeyond`) | 6 |
| Each boss (`Boss`) | 10 |
| Victory (`Victory`) | 10 |
| Each relic curse taken (`CurseShare`) | +10% of the above |
| Difficulty | The above times `SiegeDifficulty.AccountScale` |
| The first win with each champion (`FirstWin`) | 50, on any difficulty |
| Each account level reached (`SiegeAccountLevels.Sigils`) | 10 |

Every Sigil a run pays comes with 10 experience (`XpPerSigil`); those for a level don't. On tier 0 a won run pays 100, one lost
on wave 8 pays 38 and one lost on wave 3 pays 8. The pay is the same alone and in co-op.

A run pays at every new stage, so each wave's pay is safe as soon as it is cleared. Leaving, losing the connection or closing
the game keeps it.

Level 2 takes 300 experience and each level after it 100 more, up to 2000 a level from level 18 on. There is no last level.

## Champion passives

Sigils unlock passives, for one champion at a time: the same general passive is paid for again on each champion that is to have
it. Every champion has six, two of their own and four general ones, and starts each run with up to three of them equipped. They
are bought and equipped on the CHAMPION PASSIVES screen, from the main menu or from champion select in Siege. An unlock is for
good and asks for a second click. A new unlock is equipped at once if there is a free place.

A champion's set costs 680 Sigils, about seven won runs on tier 0: two for 60, three for 120 and one for 200. The numbers are in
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
| Psyker | Living Current | 200 | Each Charged enemy within 8 m reduces damage taken by 4%, up to 16% |
| Skitarii Ranger | Pinning Fire | 120 | Every 6th LMB hit in a row on the same enemy slows it by 40% for 1.5 s |
| Skitarii Ranger | Through Shot | 200 | LMB hits at 10 m or more also deal 25% of their damage to the nearest enemy within 4 m behind the target |
| Hospitaller | Binding Light | 120 | Each enemy held by the LMB tether reduces damage taken by 6%, up to 2 enemies |
| Hospitaller | Faith Rewarded | 200 | A hit caught by Space gives 3 stacks of Faith |
| Mandrake | Venomous Reply | 120 | A hit caught by Space gives enemies within 4 m 2 stacks of poison for 4 s |
| Mandrake | Unseen Recovery | 200 | 5 healable health per second while hidden |
| Bullgryn | Shrine Cover | 120 | The shrine takes 40% less damage while Space is held within 6 m of it |
| Bullgryn | Stored Impact | 200 | 50% of the damage blocked with Space is stored, up to 40; the next LMB hit deals it to every enemy within 3.5 m of the target |
| Sorcerer | Cursed Wake | 120 | Space curses enemies within 4 m of the start (10 damage after 3.5 s, as LMB does) |
| Sorcerer | Wandering Curse | 200 | A curse that bursts moves to the nearest enemy within 4 m without one; once every 3 s |
| Sanguinary Guard | Full Chalice | 120 | Start each wave with a full Blood Chalice |
| Sanguinary Guard | Crowded Arc | 200 | An Exsanguinating Arc that hits 3 or more enemies grants a 15 health barrier for 5 s |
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
| `Siege/SiegeMap.cs` | Where the shrine, shop, lanes and gates are, and where the floor ends |
| `Assets/Editor/SiegeSceneBuilder.cs` | Builds `Siege.unity` from the same numbers |
| `Siege/SiegeMonsterVisuals.cs`, `SiegeMonsterAnimator.cs` | Monster models, clip playback and detached death visuals |
| `Siege/SiegeEnemy.cs`, `SiegeBrain.cs` | One enemy; how the three ordinary kinds behave |
| `Siege/SiegeBossBrain.cs`, `SiegeBossBrains.cs`, `SiegeBosses.cs` | Moves bosses share; each boss's attacks and numbers; their names and bodies |
| `Siege/SiegeFinalBosses.cs`, `SiegeFinalBossBrains.cs`, `SiegeGame.FinalBoss.cs` | The five a run can end with: names, bodies and order; how four of them fight (the Tyrant is with the other bosses); which one this run gets |
| `Siege/SiegeRefuge.cs` | Where the clear ground goes when a boss strikes the whole arena, and the way there |
| `Siege/SiegeArena.cs`, `SiegeBossBrain.Arena.cs` | Where rocks, walls, the lattice and the storm's eye go; the moves that use them |
| `Siege/SiegeHazard.cs`, `SiegeHazard.Lasting.cs` | Marked ground and the blow that lands on it; marks that move or stay |
| `Siege/SiegeHero.cs` | One player's experience, level, gold and equipment, and what they add up to |
| `Siege/SiegeRanks.cs`, `SiegeHero.Ranks.cs` | The rules of ability points; the ranks a hero holds, and what they and upgrade cards change |
| `Siege/SiegeAttributes.cs` | Strength, Agility and Intelligence: growth, worth, and the ranks ability points buy |
| `Siege/SiegeStats.cs`, `SiegeStatKind.cs`, `SiegeLevels.cs`, `SiegeRewards.cs` | The bonuses there are, and how they are written; what levels cost and give; what kills pay |
| `Siege/SiegeItemCatalog.cs`, `SiegeInventory.cs` | Items and prices; the places a hero wears them in |
| `Siege/SiegeShop.cs`, `SiegeStall.cs` | Buying and selling; how the stall looks |
| `Siege/SiegeForge.cs`, `SiegeTrinkets.cs` | Numbers and texts of forged items' effects; what trinkets and forged items do |
| `Siege/SiegeBoonCatalog.cs`, `SiegeBoonCatalog.Champions.cs` | General upgrade cards, their numbers and the draw; each champion's own cards |
| `Siege/SiegeBoons.cs` | The upgrades a player has taken, and what the general ones do |
| `Siege/SiegeCurses.cs`, `SiegeProfile.cs` | Curses; unlocks, and records in all and per tier (`BestWave` ends at the last wave of an ordinary run) |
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
| `Net/NetGame.SiegeLobbyUi.cs` | The Siege page of the main menu, and the party in champion select |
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
- **The rules of a new lobby travel with the host's connection** (`ConnectionPayload`: `[intent][name]`, then `[0][mode][size]`
  from a host) and hold from the moment the server lets the host in, before anyone has a seat. A payload without them opens a
  free-for-all lobby. Players let in but not seated yet count towards the party (`Approve`).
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
- **Card and curse texts are generated from the numbers.** Unlock bits are saved: add new ones at the end and never renumber
  them. Upgrade, item and curse ids only travel between machines.
- **A champion's own card names an ability class and one of its fields,** as the rank tables do, so a renamed field has to be
  renamed there too. `SiegeAugmentTests` checks every card. A field that is only read in `Awake` can't be used, and an ability
  must read its fields as it is used rather than keep copies.
- **What earns upgrades is the boss's death** (`SiegeGame.ServerEnemyDied`), not the wave, so any boss added to a run pays.
- **The HUD's lower corners are taken:** levels on the left from y 604, equipment on the right from y 540 (of 1080).
- **A recipe** is one `Forge` line in `SiegeItemCatalog`, under its tier and after everything it is made of, and a picture named
  after its line. An effect that several items share is a ladder in `SiegeForgeTuning`, the strongest first: a new item has to
  stand above what goes into it. `SiegeShopTests` checks that no recipe is weaker than its parts or loses their effect. The shop
  has twelve keys for a tab (`WareKeys`), so a tier holds twelve recipes at most.
- **Item pictures** are drawn by `Tools/IconRender/generate/siege_items.mjs` and rendered like the ability icons.
- **A run pays the account the difference** between what it is worth by now and what it has paid already (`SiegeAccountRun.Settle`,
  from `SiegeGame.EnterStage`). Nothing may therefore make a run worth less than before: waves, bosses and curses only go up.
- **The account is this machine's.** Each player's own machine pays its own account from the run's state; a dedicated server has
  none. A run pays only the account it began under, so a run left over from a test can't reach the player's own.
- **The owner reports a loadout, the server settles it once.** `SiegePassives` asks until it is answered; the server accepts
  known ids of that champion, three at most and none twice, and repeats the answer to everyone. A second answer in the same run
  is ignored, so nothing can be swapped or paid out again. Which passives are owned, only the player's own machine knows.
- **What a passive pays on the owner's machine** (energy, the chalice, Festering, Faith) runs there. If only the server sees the
  reason for it, it sends a cue (`SiegePassives.Cue`).
- **Passive ids are saved in the account:** add new ones at the end and never renumber them. The rules for champion kits hold for
  passives too: nothing on a kill, and nothing on every basic hit without a condition.
- `Counter.Caught` and `Brace.HitBlocked` are raised in the arena as well; only `SiegePassives` listens, and it exists only
  during a Siege run.
- **A new difficulty rule:** a tier constant and an effect in `SiegeDifficulty`, its `RuleName` and `Rule`, and an entry in
  `SiegeDifficultyRuleTests.Effects`.
- `SiegeDifficultyRuleTests.TierZero_IsTheRunAsItWas_NumberForNumber` holds the ordinary run's numbers a second time. Whoever
  retunes the ordinary run changes them there too.
- Tests must set `SiegeProfile.Prefix`, or finishing a run writes to the player's own progress.

## Known limits

- A tether click by the Hospitaller that finds no target still counts towards "every 3rd" and "every 5th" LMB upgrades.
- When a remote player's counter takes back a hit through defender's grace, the boss is not staggered.
- The result screen shows only your own deaths.
- Charged Arrival uses each machine's own idea of where the Psyker arrived, so an enemy at the edge of its radius can be Charged
  on one machine and not on another.
- Stored Impact shows how much is stored only on the hosting machine, which includes solo runs.
