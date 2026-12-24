---
name: change-ability
description: Change, add, remove, rework or rebalance an ability, passive, EX, upgrade or character stat in Anathema, keeping code, stats JSON, tooltip, icon, docs and tests in sync. Use for any balance request ("nerf the Psyker", "make the Krump hit harder"), kit rework, or ability bug fix that changes behaviour or numbers.
---

# Change an ability

One ability is described in up to seven places, and nothing checks that they agree. Work through the list below and skip
only what the change doesn't touch.

## 1. Understand the current state

Read the ability class, its section in `Assets/Resources/Stats/<Character>.json`, its entry in
`CharacterSelectView.Roster`, and `Docs/<Character>.md` if there is one. The JSON holds the live numbers, not the C#
defaults.

Search for other code that uses the class: the character's `*Kit`, `*Upgrade` and `*UpgradeEffects`, and abilities that
reset, empower or check it. An upgrade that scales a changed value changes with it.

Check the request against the design rules in `CLAUDE.md`. If it conflicts with one, say so before building it.

For balance work, compare with similar abilities in the other characters' JSON files, and give old and new values.

## 2. Make the change

| Place | When |
| --- | --- |
| `Assets/Scripts/Abilities/<Character>/<Ability>.cs` | Behaviour, or a tuning value: keep the default equal to the JSON |
| `Assets/Resources/Stats/<Character>.json` | Any tuning value; add new fields, remove renamed or deleted ones |
| `Assets/Scripts/Net/CharacterSelectView.cs` | Description and stats line, base and EX entries both. Also the tooltip in game |
| `Assets/Scripts/Abilities/<Character>/*Upgrade.cs` | Upgrade cards whose text quotes the old behaviour or number |
| `Docs/<Character>.md` and the character's `README.md` entry | Whenever they describe what changed |
| Icon | A new, renamed or re-themed ability |
| Test | Behaviour changes (step 4) |

A numbers-only change needs no prefab rebuild if the JSON lists the field. If it doesn't, the value baked into the prefab
wins over a new C# default: add the field to the JSON.

`health` and `moveSpeed` are set at the top of the JSON. The health number in `ArenaSceneBuilder.CreatePlayer` is overridden.

### Implementation checks

- Wind-ups use `BeginWindup` or `WindupDuration`. Default rules refund the cooldown when interrupted.
- `Cancel()` must be safe when nothing is active, and must undo poses, effects and movement.
- Gameplay runs only on the owner: visuals first, then `if (IsReplica) return;`.
- Damage and its statuses go out as one `Hit` through `Health.Strike`; energy and payoffs go inside the callback.
- Self-movement declares `MovementRange` (and `MovementWindow` if longer than 3s). Leaps use `SetAirborne`.
- A held charge other players should see uses `ShowsEmpowered` or `ShowsPrimed`.
- An ability that slams the ground may need `CasketField.Slam`/`Cone`/`Sweep` or `DestructibleFloor.Slam` (see
  Arenas in `README.md`).

## 3. Adding, removing or renaming an ability

1. Add or remove the component in the character's branch of `ArenaSceneBuilder.CreatePlayer`. A class used by
   `CharacterStats.Identify` identifies the character: update that too if it goes.
2. The class name is the key for the JSON section and the icon file. Rename all three together.
3. `DisplayName` must match the roster entry's name (`KeyLabel` is the fallback), or the in-game tooltip is empty or wrong.
4. Icon: edit the character's file in `Tools/IconRender/generate/` and run it with `node`, then run
   `npm run render -- <Character>` in `Tools/IconRender`. Look at the PNG. An EX in the same component is `<Class>_EX`.
   The Khorne Berserker's SVGs have no generator; edit those directly in `Art/AbilityIcons/KhorneBerserker/`.
   Generators rewrite every icon they contain, so check `git diff` for unintended changes.
5. When deleting, remove the script, SVG and PNG along with their `.meta` files, then search for the old name.
6. The prefab must be rebuilt with **Anathema > Rebuild Online Setup** before the change works online or in prefab-based
   tests. Ask the user to run it if the editor is open.

## 4. Test

Add or update a PlayMode test in `Assets/Tests/PlayMode/`. `ItMeTests.cs` and `BigChoppaTests.cs` show the pattern: load
the real prefab from `Net/Player_<Character>`, put a `Health` on team 2 in front of it, trigger the ability and check the
result. Test what the ability promises: what it hits, what a counter does to it, what a miss costs and what cancelling
refunds. Loading the prefab also applies the JSON, so those numbers are covered.

Run the tests with the command in `CLAUDE.md`. Search the log for `CharacterStats` warnings, which mean a JSON name
doesn't match the code.

## 5. Report

Give the old and new values, what was tested, and what wasn't. Name anything left for the user: a rebuild, a playtest,
or a host and client check when the network path changed.
