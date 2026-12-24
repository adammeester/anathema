# Siege

A co-op mode for one to three players: defend a shrine through 12 waves, choosing an upgrade after each one. Champions
play exactly as they do in the arena. A run is meant to take 20 to 30 minutes.

Enemies are nameless placeholders built from primitives. No names or text in this mode refer to the Warhammer setting.

## Playing it

- **Alone:** main menu > SIEGE (SOLO) > pick a champion > START RUN. No name, server or connection is needed.
- **Together:** host or join a lobby as usual; the leader picks SIEGE as the game mode and everyone readies up.

## A run

1. **Warmup** (5 s): arrows show which breaches the wave will use.
2. **Wave:** the run is lost when the shrine's health reaches 0. A fallen player returns after 8 s on wave 1, and 1 s later on each wave after it.
3. **Upgrade:** each player chooses one of three cards. Players are healed between waves.
4. **Vote:** the players choose the next wave's risk. Boss waves have no vote.

| Risk | What it adds | What it pays |
| --- | --- | --- |
| Steady | Nothing | Nothing |
| Elite Hunt | An elite enemy (2.5x health) | Two upgrades instead of one |
| Relic | A curse for the rest of the run | Rare upgrades only at the next choice |
| Hold Ground | Stand on a marked spot for 18 s in total | Shrine +30% health, or -10% if not held |

Bosses come at waves 4 (the Breaker), 8 (the Herald) and 12 (the Tyrant).

## Reading attacks

Every enemy attack marks the ground before it lands.

| Colour | Meaning |
| --- | --- |
| Red | Leave it, or stop the attacker with a stun, silence or knockback |
| Orange | A heavy blow. Can't be interrupted, but a counter or i-frames through it **stagger** a boss |
| Purple | A channel over the whole arena. Stun or silence the boss to stop it and stagger it |

A staggered boss can't act for 3 s and takes 40% more damage.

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
| `Siege/SiegeTuning.cs` | Waves, enemies, bosses' health and all timings |
| `Siege/SiegeGame.cs` | The director: stages, spawning, votes, returns, win and loss |
| `Siege/SiegeEnemy.cs`, `SiegeBrain.cs` | One enemy; how the three ordinary kinds behave |
| `Siege/SiegeBossBrain.cs`, `SiegeBossBrains.cs` | Moves bosses share; each boss's attacks and numbers |
| `Siege/SiegeHazard.cs` | Marked ground and the blow that lands on it |
| `Siege/SiegeBoonCatalog.cs`, `SiegeBoons.cs` | Upgrade cards and numbers; what a taken upgrade does |
| `Siege/SiegeCurses.cs`, `SiegeProfile.cs` | Curses; unlocks and records |
| `Net/NetGame.Siege.cs`, `NetGame.SiegeUi.cs` | Starting a run and its messages; everything it draws |

- **A solo run is a hosted session** on Netcode's single-player transport, which opens no port. There is no separate
  offline path: the server's side of the code is the same alone and together.
- **Enemies have no NetworkObject.** The server creates and moves them; clients get spawns, snapshots and deaths as named
  messages. A client's hit goes through `Health.StrikeRelay`, its status effects through `Health.StatusRelay`.
- **An ability works on enemies if it only needs a `Health` on another team.** Don't assume a victim has a `NetPlayer`, a
  `CharacterController` or `Energy`.
- **An ability with charges** must override `ChargeTimers` and time them with `CooldownFactor`, or cooldown upgrades won't
  reach it.
- **On-kill upgrades are allowed here, and only here.** The arena's "no on-kill triggers" rule exists because the first kill
  decides a round. A champion's own kit is played in both, so it still follows that rule; put on-kill effects in
  `SiegeBoons.Killed`.
- **Card and curse texts are generated from the numbers.** Upgrade and curse ids travel between machines, and unlock bits
  are saved: add new ones at the end and never renumber them.
- Tests must set `SiegeProfile.Prefix`, or finishing a run writes to the player's own progress.

## Known limits

- Damage over time counts as a hit for Arc Lightning and Blood Rite.
- A tether click by the Hospitaller that finds no target still counts towards "every 3rd" and "every 5th" LMB upgrades.
- When a remote player's counter takes back a hit through defender's grace, the boss is not staggered.
- The result screen shows only your own deaths.
