# Anathema

A Battlerite-style top-down arena brawler (2v2/3v3, best of 3 or 5 rounds) set in Warhammer 40k. Unity 6000.4.2f1,
Netcode for GameObjects, built-in render pipeline, legacy Input Manager, OnGUI HUD and menus.

Use the `add-character` skill for a new champion and the `change-ability` skill for any ability, stat or balance change.

## Where things are

| Path | What |
| --- | --- |
| `Assets/Scripts/Abilities/Ability.cs` | Base class of every ability: input, cooldown, wind-ups, EX, cues to other machines |
| `Assets/Scripts/Abilities/<Character>/` | One component per ability, plus the character's shared `*Kit`, `*Upgrade` and effect classes |
| `Assets/Scripts/Combat/` | `Health`, `Hit` (damage plus riders), `Healing`, status effects, `Projectile` |
| `Assets/Scripts/Player/` | `PlayerMovement`, `MovementSim`, `CharacterStats` (loads the JSON), `PlayerHud`, `HudArt` |
| `Assets/Scripts/Net/` | `NetGame` (session, lobby, rounds), `NetPlayer` (per-character sync), `CharacterSelectView` (roster and tooltip text) |
| `Assets/Scripts/Upgrades/` | Between-round upgrades; each character's list is registered in `UpgradeCatalog` |
| `Assets/Resources/Stats/<Character>.json` | Live tuning values |
| `Assets/Editor/` | `ArenaSceneBuilder` (assembles players and arenas), `NetSceneBuilder` (online prefabs and scenes), `SiegeSceneBuilder` (the Siege map), `BuildTools` |
| `Assets/Tests/PlayMode/` | Tests |
| `Art/*.py`, `Tools/IconRender/` | Blender model scripts; ability icon generator and renderer |
| `Docs/`, `README.md` | Character designs, movement netcode, detailed kit and arena notes |
| `Assets/Scripts/Siege/`, `Net/NetGame.Siege*.cs` | The co-op wave mode, solo or up to three players, with its own map, levels, shop and equipment: `Docs/Siege.md` |

The README is detailed but partly out of date (controls, layout, some ability keys and numbers, and who owns health
online). When it disagrees with the code, trust the code.

## Rules that are easy to break

- **The stats JSON wins.** `CharacterStats` writes `Stats/<Character>.json` over the ability fields at spawn. Changing a
  C# default, or a `Reset()` cooldown, does nothing if the JSON lists that field. Change both together. It is keyed by
  ability class name, then field name; unknown names only log a warning. Only `Ability` components are covered, so a
  passive that is a plain `MonoBehaviour` is tuned in code.
- **Prefabs, player objects and scenes are generated.** Edit `ArenaSceneBuilder` / `NetSceneBuilder`, not the `.prefab`
  or `.unity` files, then rebuild from the Anathema menu. Adding, removing or reordering ability components needs
  **Anathema > Rebuild Online Setup**: network cues identify an ability by its component index.
- **Rebuild Online Setup also rewrites the Menu, the Siege map and every Versus scene**, giving diffs of tens of thousands of lines.
  Those scenes contain no character, so for a character-only change just the prefabs matter. Point this out before
  committing.
- **Tooltips are hand-written** in `CharacterSelectView.Roster`, numbers included. Nothing derives them from the JSON.
- **Every new file under `Assets/` needs its `.meta`** committed with it. Let Unity create them; delete them with the file.
- **Basic attacks grow in Siege.** An LMB marks its hits `Hit.AsBasic()` and divides its timings by `AttackSpeed`. Both do
  nothing in the arena.
- All wind-ups go through `Ability.BeginWindup` (or the simple `WindupDuration` form). Don't write a separate timer.

## Online model

- The **server** owns health, status effects held on its copy, deaths, credit and position. The **owner** runs its own
  input, abilities, cooldowns and energy, and predicts its movement. Everyone else's copy is a **replica**
  (`Health.IsReplica`) that replays visuals.
- An ability's `Activate()` runs on the owner and on replicas. Guard gameplay with `if (IsReplica) return;` after the
  visuals. Replicas never read input, spend energy or deal damage.
- Attacks use `Health.Strike(hit, source, onLanded)` with statuses attached as riders (`Hit.Direct(20f).WithStun(1f)`,
  at most 3), so a countered hit carries no stun. Put energy gain and other payoffs inside `onLanded`.
  `TakeDamage` is only for server-side effects that aren't attacks (bleeds, gas). Heal with `Healing.Apply`.
- An ability that moves its caster must declare `MovementRange`, or the server will correct the player back.
- A dedicated server runs no ClientRpcs. Anything its copy needs must be applied directly as well.
- Offline tests don't cover the network leg. Say so when a change touches it; it needs a host and a joined client.

## Design rules

These are the designer's decisions. Follow them, and raise it if a request seems to conflict.

- **No on-kill triggers in PvP.** Rounds are usually decided by the first kill, so payoffs must land during the fight. This
  covers every champion's kit and their arena upgrades. Siege is exempt: its run upgrades (`SiegeBoons`) and trinkets may trigger on kills.
- **No always-on riders on basic attacks**, such as a slow or an ally barrier on every hit. Tie utility to a combo
  step, an empowered hit, a resource or a cooldown.
- **Leaps are invulnerable while airborne.** Call `SetAirborne(true)` on take-off and `SetAirborne(false)` on landing and
  on cancel. Ground dashes and instant teleports are not leaps.
- **Healable (white) health works the same for everyone.** Its cap and decay are constants in `Health.cs`. Fix a
  struggling character in their own kit. The Hospitaller's Bearer of Burdens and Hallowed Ground are the only exceptions.
- **Each upgrade category builds one playstyle.**
- **Pace and numbers follow Battlerite.** Compare with the rest of the roster's JSON before choosing values.
- **Slots:** LMB basic, RMB, Q, E, R, Space (counter or escape), F ultimate (full energy bar). Hold Shift for EX.

## Icon and HUD style

Icons are hand-authored SVG with a locked frame: riveted iron ring, brass band, gothic spikes, bone skull, and a thin
inner ring in the character's accent colour. Interiors are dark and grimy, with one bold subject, weathered metal and
embers. The Khorne Berserker set is the reference. The faction emblem goes on the health bar frame, never on icons.

## Commands

PlayMode tests (the project must be closed in the Unity editor; don't add `-quit`, which ends the run early):

```powershell
Start-Process -Wait -FilePath "C:\Program Files\Unity\Hub\Editor\6000.4.2f1\Editor\Unity.exe" -ArgumentList '-batchmode','-projectPath','C:\repos\anathema','-runTests','-testPlatform','PlayMode','-testResults','C:\repos\anathema\Logs\playmode-results.xml','-logFile','C:\repos\anathema\Logs\playmode.log'
```

Results are in `Logs/playmode-results.xml`; compile errors are in `Logs/playmode.log` (search for `error CS`). With the
editor open, ask the user to use Window > General > Test Runner instead. Never close their editor. A headless run can add
platform defaults to `ProjectSettings/ProjectSettings.asset`; if the file was clean beforehand, restore it.

Icons, for one character: `npm run render -- <Character>` in `Tools/IconRender` (run `npm install` there first if needed).

Models: `blender -b --python Art/<script>.py -- --render <dir>` writes the FBX and preview PNGs. Blender is not on PATH: use
`C:\Program Files\Blender Foundation\Blender 5.2\blender.exe`.

Windows build: **Anathema > Build Windows Game**. This runs Rebuild Online Setup first.

## Working style

- Comments explain why, and describe the behaviour a player sees. Match the surrounding density.
- Balance changes: say what the old and new values are, and what the change does to the matchup.
- Whether something feels good is for the user to judge in play. Report what was tested and what still needs a playtest.
