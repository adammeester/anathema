---
name: add-character
description: Add a new playable champion to Anathema from design through model, abilities, icons, stats, registration, prefab and tests. Use when the user wants a new character, champion or roster entry, or wants to design one. For changes to an existing champion use change-ability.
---

# Add a character

The Ork Nob is the most recent example. `git show --stat fbdc6b6` lists what his first version touched, and searching for
`OrkNob` finds every place he is registered.

`<Key>` below is the short name, such as `OrkNob`. It must be **identical** in the JSON file name, the prefab name
(`Player_<Key>`), the icon folder, `CharacterStats.Identify` and `UpgradeCatalog`. The script folder normally matches it
too (the Grey Knight is the exception: key `GreyKnight`, folder `GreyKnightInterceptor`).

## 1. Design first, then stop

Write `Docs/<Key>.md` following `Docs/OrkNob.md`: role, look, stats, passive, the kit table with numbers, how each role
plays against them, and what isn't built yet. Cover:

- What this character does that nobody on the roster does. Read the other blurbs in `CharacterSelectView.Roster`.
- All seven slots (LMB, RMB, Q, E, R, Space, F) and usually two EX versions.
- A clear weakness that opponents can play around.
- Numbers based on similar characters' JSON files.
- The design rules in `CLAUDE.md`.

**Get the user's approval of the design before building.** Everything after this is expensive to redo.

## 2. Model

Write `Art/<name>.py` using the helpers in `Art/common.py`. Keep the standard bone names (Hips, Spine, Head, UpperArm_L,
Forearm_R, Hand_R, Thigh_L and so on), because `ProceduralWalk` and the pose code find bones by name. Give held weapons
their own bones. Render previews, look at them, and show the user before moving on. Output is `Assets/Models/<Key>.fbx`.

## 3. Abilities

Create `Assets/Scripts/Abilities/<Key>/` with one class per ability and a static `<Name>Kit` for colours, aim helpers and
"is another ability busy" checks. Follow the implementation checks in `.claude/skills/change-ability/SKILL.md`.

- The Space counter subclasses `Counter`.
- A passive can be a plain `MonoBehaviour`. If other players need to see its state, sync it through `NetPlayer`, as with
  `ArdAsNails` and its `PainBar`.
- Build one ability at a time and keep the project compiling.

## 4. Register

Most of these fail quietly when missed.

| File | Add | If missed |
| --- | --- | --- |
| `Assets/Editor/ArenaSceneBuilder.cs` | Model path constant, `Character` enum value, `Rebuild Arena Scene (<Name>)` menu item | Can't be built |
| Same file, `CreatePlayer` | Flag, controller height and radius, health bar and energy bar heights, ability components, model path | Builds as a Grey Knight |
| `Assets/Editor/NetSceneBuilder.cs` | Prefab path constant, the `missing` check, `BuildPlayerPrefab` call in `BuildAll` | No online prefab |
| `Assets/Scripts/Player/CharacterStats.cs` | `Identify`: an ability class only this character has | No JSON stats, icons or tooltips |
| `Assets/Resources/Stats/<Key>.json` | Health, move speed, max energy, and every ability's tuning fields | Warning; built-in values used |
| `Assets/Resources/SiegeRanks/<Key>.json` | `"primary"` attribute (strength, agility or intelligence) and what a rank improves on each ability; `"ultimate"` if it isn't on F. See `Docs/Siege.md` | In Siege, ranks improve nothing and no attribute grows faster |
| `Assets/Scripts/Net/NetGame.cs` | `CharacterNames` **and** `CharacterPrefabs` | Can't be picked, or the wrong champion spawns |
| `Assets/Scripts/Net/CharacterSelectView.cs` | `Roster` entry: name, epithet, role, accent, blurb, passive, abilities, EX entries | Not in champion select |
| `Assets/Scripts/Player/HudArt.cs` | `EmblemFor`, plus a painted emblem for a new faction | Shows the Imperium purity seal |

`CharacterNames`, `CharacterPrefabs` and `Roster` are matched **by index**. Append to the end of all three.

A talent tree is optional while the base kit is being tried out: without one the talent screen is skipped. It needs a
`<Name>Upgrade` class with `All`, registered in `UpgradeCatalog`, and the four rows in `TalentTrees` (rules in
`Docs/Talents.md`). Bit numbers are append-only and below 32.

## 5. Icons

Add `Tools/IconRender/generate/<name>.mjs` using `write("<Key>", accent, { ClassName: body })` from `lib.mjs`, with the
same accent colour family as the roster entry. Name icons after the ability **class**, and EX versions `<Class>_EX`. Run
it with `node`, then `npm run render -- <Key>` in `Tools/IconRender`. Look at the PNGs next to the Khorne Berserker set.

## 6. Build the prefab

This needs the Unity editor. Ask the user to run:

1. **Anathema > Rebuild Online Setup**, which creates `Assets/Resources/Net/Player_<Key>.prefab`. `NetGame` registers it
   with the network at runtime.
2. **Anathema > Rebuild Arena Scene (<Name>)**, which puts the character in the training arena.

The first one also rewrites the Menu and Versus scenes. Mention that before committing (see `CLAUDE.md`).

## 7. Verify

- PlayMode tests for the passive, the counter and the signature ability, loaded from the real prefab. Include one that
  checks the ability bar shows LMB, RMB, Space, Q, E, R and F, as `ItMeTests.cs` does.
- No `CharacterStats` warnings in the log.
- Each `DisplayName` matches its roster entry's name, and every ability on the bar has an icon.
- Tooltip numbers match the JSON.
- Add the character to the table in `README.md`.

Then list what only the user can check: how the kit feels in the training arena, and a host and client match, where the
other player should see every wind-up, effect and charge.
