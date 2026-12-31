# Siege attributes: build plan

Status: **proposed, nothing built.** Written 28 December 2026 against `feature/siege-mode` at `81fdc2e`. Delete this file when
the work is done; the rules then belong in `Docs/Siege.md`.

Siege only. A level 1 hero stays exactly the arena champion, and nothing carries over between runs.

## The rules

1. Every champion has a **primary attribute**: Strength, Agility or Intelligence.
2. Each attribute does one thing, for every hero:

   | One point of | Gives |
   | --- | --- |
   | Strength | 4 maximum health |
   | Agility | 1.5% attack speed |
   | Intelligence | 1.5% ability damage and healing |

3. **Each level** gives 2 points of the primary attribute, 1 of each other, 5 maximum health and 5% LMB damage (4.5% for
   Agility heroes). This replaces today's +10 health, +5% LMB damage, +2% ability damage and +2% attack speed.
4. **From level 10**, an ability point can buy an attribute rank instead of an ability rank:

   | Rank of | Points | Worth |
   | --- | --- | --- |
   | Strength | +4 | 16 maximum health |
   | Agility | +2 | 3% attack speed |
   | Intelligence | +4 | 6% ability damage and healing |

5. Each attribute opens one more rank every two levels (10, 12, 14, ...), with no last rank.
6. Attack speed from levels, ranks and equipment together stops at **+125%**. No Agility rank is offered at the limit.
7. The level cap goes from 20 to 99, so in practice there is none.

The primary attribute does not raise LMB damage. With automatic growth it would give every hero the same bonus they have
today, and with bought ranks it would make each hero's own primary the only sensible purchase.

Attributes are counted from 0 at level 1, so "Strength 28" always means 28 x 4 = 112 health.

## Champions

| Strength | Agility | Intelligence |
| --- | --- | --- |
| Bullgryn | Mandrake | Grey Knight |
| Khorne Berserker | Skitarii Ranger | Hospitaller |
| Ork Nob | Sanguinary Guard | Plague Surgeon |
| | | Psyker |
| | | Sorcerer |

- **Grey Knight** is Intelligence because Halberd Sweep, his main melee attack, is on Q and counts as an ability.
- **Sanguinary Guard** needs no change to his kit. His sword heals 5% more per second at level 15 than today, because his Arcs
  come faster. His other healing falls 5%.

## What it does to balance

Calculated, not played. "Power" is damage plus half of the change in effective health. LMB share is how much of a hero's
damage comes from LMB.

**Growth alone, level 15**

| | Health | LMB damage | Ability damage | Attack speed | Power against today, 30 / 50 / 70% LMB share |
| --- | --- | --- | --- | --- | --- |
| Today | +140 | +70% | +28% | +28% | |
| Strength | +182 | +70% | +21% | +21% | -1.1 / -0.9 / -0.8% |
| Agility | +126 | +63% | +21% | +42% | -1.6 / +0.5 / +2.2% |
| Intelligence | +126 | +70% | +42% | +21% | +2.5 / -0.7 / -3.3% |

**One attribute rank, level 12, late equipment:** power gained

| LMB share | Strength | Agility | Intelligence |
| --- | --- | --- | --- |
| 30% | +1.5% | +1.0% | +2.6% |
| 50% | +1.6% | +1.6% | +1.6% |
| 70% | +1.6% | +1.7% | +0.9% |

So the best rank depends on how the hero is played, not on their type. A rank is worth less than one in a favourite ability
and about as much as one in a neglected ability.

**A normal run** has 14 points before the last boss falls. The five from levels 10 to 14 meet this choice, with at most three
ranks in one attribute. Maxing every ability costs 27 (Bullgryn 22), so abilities and attributes compete throughout.

**Endless** (on `siege-difficulty`) multiplies enemies' health and damage by 1.08 per wave and was tuned for heroes who stop at
level 20. With the cap lifted, heroes gain roughly 30% damage and 25% health from wave 15 to 25 while enemies more than double,
so runs still end, roughly three waves later. `EndlessPerWave` may need a small rise.

## On screen

- **Lower left panel:** a row between the gold and the bonuses, `STR 28  AGI 14  INT 14`, primary in gold. The panel grows about 60 px
  upwards; pointers already stay clear of that edge at any height. A plus appears beside each attribute that can be bought.
- **Buying:** click the plus, or Ctrl + 1, 2 or 3. While upgrade cards or a vote are open, Ctrl + a number must not choose a card.
- **Tooltip:** "Strength 28: +112 maximum health. Primary attribute: +2 per level. Next rank: +4 Strength (+16 maximum health)."
- **Level-up:** "+1 ability point, +2 Strength, +1 Agility, +1 Intelligence" and below it "+5 maximum health, +5% LMB damage".
- **Character sheet (I):** the same row, with buttons, above the bonus table. Rows go from 27 to 23 px to make room.
- **Champion select, Siege only:** the attribute beside the role, "RANGED · INTELLIGENCE". The place of VIEW ALL UPGRADES is not free:
  the passives button takes it.

## Build steps

Each step is a commit that works by itself.

### 0. Measure today's run

No game code. Run the balance bot on the current numbers for Khorne Berserker, Ranger, Psyker and Hospitaller, which covers all
three types. Record per champion: share of damage from LMB, time per wave, falls, shrine health left, runs won. The LMB shares used
above are hand estimates (about 10 points either way), so this decides whether the numbers hold. The bot is in another session's
temporary folder, so copy it somewhere lasting first. It can't play the other seven champions.

### 1. Growth by type

| File | Change |
| --- | --- |
| `Siege/SiegeAttributes.cs` (new) | The three attributes, all numbers above, points for a level and primary, conversion to `SiegeStats`, wording |
| `Resources/SiegeRanks/*.json` (11) | `"primary": "strength"` beside `"ultimate"`. Not the Stats JSON: it warns about unknown keys, and the arena reads it |
| `Siege/SiegeRanks.cs` | `SiegeRankTable` reads `primary`. A test player without data gets 1 of each per level |
| `Siege/SiegeLevels.cs` | `PerLevel` keeps only health and LMB damage; `Stats` and `Describe` take the primary |
| `Siege/SiegeHero.cs` | `Refresh` uses the new growth; `MaxAttackSpeed` applied as `MaxArmour` is |
| `Net/NetGame.SiegeHeroUi.cs`, `NetGame.SiegeShopUi.cs` | Level-up text and the sheet's LEVELS column follow |

Everything that reads `SiegeHero.Stats` (damage, healing, shields, attack speed, health) stays as it is. No network change: every
machine works growth out from experience and champion. No Rebuild Online Setup: `SiegeHero` is added when a run starts.

Tests in `SiegeHeroTests` to change: the one that replaces `PerLevel`, the one that reads `SiegeLevels.Stats(11)`, and the text
in `Levels_AreDescribedByTheirNumbers`. New ones:
- every champion's file names a primary
- each attribute raises only what it should
- the primary grows at twice the rate
- a level 1 hero equals the arena champion

### 2. Show it

The panel row, sheet row, tooltip and champion select. Screenshots at 16:9 and 4:3, during a boss wave and with full equipment, for
you to look at before step 3.

### 3. Attribute ranks

| File | Change |
| --- | --- |
| `Siege/SiegeHero.Ranks.cs` | Three rank counts apart from the ability slots; `Points` counts them as spent; `CanLearn`, `ServerLearn` and the Ctrl keys cover them |
| `Siege/SiegeHero.cs` | Ranks added in `Refresh`, sent and received |
| `Net/NetGame.Siege.cs`, `Siege/SiegeGame.cs` | One more number in the hero message (8 bits per attribute). Requests reuse `AskLearn` as slots 6 to 8 |
| `Player/PlayerHud.Ranks.cs` | Clicking a plus must not also fire LMB, as for abilities |
| `Net/NetGame.SiegeUi.cs` | `CardKey` ignores presses with Ctrl held |
| `Siege/SiegeLevels.cs` | `MaxLevel` 99 |

- The server checks level, points, the exact next rank and the attack speed limit, as it does for abilities.
- **A bought Strength rank raises maximum health but heals nothing.** Otherwise saved points would be an instant heal in a fight.
  Levelling up still grants the health it adds, as today.
- Two tests use `MaxLevel` to mean 20 and need the number itself. `AttackSpeed_ShortensEveryBasicAttack` should also run at +125% for
  every champion: today it goes no higher than +38%.
- New tests: refused requests (too early, repeated, skipped, no points, at the limit), ranks survive a fall, a retry clears them,
  another machine's copy ends with the same numbers.

### 4. Balance and docs

Teach the bot to buy attribute ranks, then repeat step 0. Accept if, for each champion measured:
- average wave time is within 10% of step 0, and ordinary waves stay at 50 to 80 s
- falls and runs won show no clear change
- Agility and Strength ranks are both worth buying for someone

If one type drifts, change its value per point before touching enemies. Then update `Docs/Siege.md`, and add `SiegeRanks` data with a
primary to the `add-character` skill, which doesn't mention Siege yet.

## What only you can check

- Whether the types feel different by about wave 8, and whether spending late points is a choice worth having.
- With a host and a joined client: both show the same maximum health, a remote Agility hero's swings look right, and a double click on a
  plus buys one rank.

## Order with the other work

| Work | State on 28 December | Overlap |
| --- | --- | --- |
| Masterworks, now being extended to tiers | Uncommitted in the main folder | `SiegeHero.cs`, `NetGame.SiegeShopUi.cs` |
| Passives | In progress on `siege-passives` | `SiegeHero.cs`, `SiegeHero.Ranks.cs` (one passive grants an extra ability point), hero messages |
| Difficulty and endless | In progress on `siege-difficulty` | `NetGame.Siege.cs`, and the level 20 assumption above |
| Support changes | In progress on `siege-support` | `SiegeHero.Ranks.cs`, and how healing scales |
| Boss rewards that improve abilities | Just started | No known file overlap. It also strengthens abilities, so balance after it |

Step 0 can run at any time. Steps 1 to 3 start when the shop work is committed and passives and difficulty are merged. Step 4 comes
after boss rewards, or it will have to be done twice.

## Left out on purpose

- **Attributes on items.** Items already give the same bonuses directly, and comparing two items would have to be worked out per hero.
- **Refunds.** Ability ranks have none either.
- **Attributes in the arena modes.**
