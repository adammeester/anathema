# Anathema

A multiplayer arena brawler built with Unity 6 (6000.4.2f1).


## Getting started

1. Open this folder in Unity Hub (Add > Add project from disk) with 6000.4.2f1.
2. On first load `Assets/Editor/ArenaSceneBuilder.cs` generates `Assets/Scenes/Arena.unity`
   (arena, player, camera, four training dummies). Rebuild any time via **Anathema > Rebuild Arena Scene**.
3. Open the scene and press Play.

## Siege

A co-op wave mode for one to five players: defend a shrine at the meeting of three lanes, with a boss every fifth wave, and
destroy the gates at the lanes' ends to bring on the final bosses, the only way to win. Kills pay gold and experience, a shop on the map sells equipment, and bosses bring upgrades. Play it alone or host it for two to five from SIEGE on the main menu, or pick it as the game mode in a lobby. See `Docs/Siege.md`.

## Controls

| Input | Action |
| --- | --- |
| WASD | Move (screen-relative, independent of facing) |
| Mouse | Aim; character always faces the cursor |
| Hold LMB | Basic attack |

## Layout

- `Scripts/Player` - `PlayerMovement`, `ProceduralWalk` (walk cycle driven off the model's bones), `MouseAim`, `BasicAttack`, `AimIndicator`, `PlayerHud`
- `Scripts/Combat` - `Health` (with team id), `Projectile`, `HealthBar`, `Respawner`
- `Scripts/Camera` - `TopDownCamera` (fixed pitch/yaw/distance, locked to the target)
- `Editor` - scene builder

## Tuning

Tune the camera on `TopDownCamera` and movement on `PlayerMovement`. The hero files under
`Assets/Resources/Stats` override the serialized ability settings when the player spawns.

Uses the legacy Input Manager (`Input.GetAxis`), so keep Active Input Handling on "Input Manager (Old)" or "Both".

## Fog of war

Line-of-sight fog (`Scripts/Combat/FogOfWar.cs`, shader `Resources/Shaders/FogOfWar.shader`). Your team shares one
sight: you and every living teammate see 45m out until solid scenery (colliders without `Health`, at 1.3m eye height)
blocks the line. It covers every character (anything with `Health` that isn't a structure), so in the practice arena the
enemy dummies are fogged and training allies share their sight. Enemy characters nobody on your team can see aren't drawn
at all (bars, effects and name tag included; `Renderer.forceRenderingOff`, so it doesn't fight Stealthed or the
Respawner); projectiles and ground effects they leave stay visible. Enemies within 1.5m are always seen. The floor your
team can't see is shaded with soft edges: the far rim fades over 1.4m and shadow sides get a penumbra that widens with
distance from the corner. The shading follows the smoothed model, not the 60Hz movement steps. It works through the
framebuffer's alpha channel, so the camera target needs one (the default LDR and HDR formats have it). When your character
is dead you see through living teammates; with none left the fog lifts. Abilities that pick their own targets from the
caster (Thunderclap, Siphon Current, the training shooter) skip enemies no living member of the caster's team can see, through
`FogOfWar.HiddenFrom` (which also covers stealth); it is worked out from positions, so every machine, the server
included, agrees closely. Bounces ignore the fog and only skip stealth: Forked Sky's jumps and Arc Conduit, and the Twin Tithes split, still reach enemies nobody on the caster's team can see. Hits themselves are unchanged: a skillshot fired
into the fog still connects. Toggle with `FogOfWar.Enabled`.

## Arena heroes

| Hero | Title | Selected abilities |
| --- | --- | --- |
| [Vesper](Assets/Scripts/Abilities/Vesper) | The Twilight Sentinel | Vigil Bolt, Dusk Lance, Vigil Arc |
| [Haldren](Assets/Scripts/Abilities/Haldren) | The Ember Wolf | Twin Fangs, Hunting Axe, Wolf Rush |
| [Morcant](Assets/Scripts/Abilities/Morcant) | The Hollow Abbot | Venom Psalm, Summon Knellfly, Rot Vial |
| [Vael](Assets/Scripts/Abilities/Vael) | The Stormbound | Spark Lance, Forked Sky, Thunderclap |
| [Rook](Assets/Scripts/Abilities/Rook) | The Witch Hunter | Ghostfire Burst, Hexpiercer, Thornstorm |
| [Ilyra](Assets/Scripts/Abilities/Ilyra) | Keeper of the Last Light | Heartstring, Dawnwell, Sunflare |
| [Neth](Assets/Scripts/Abilities/Neth) | The Hollow Fang | Crescent Fang, Wispflare, Hollow Step |
| [Torvald](Assets/Scripts/Abilities/Torvald) | The Oathwall | Forgehammer, Horn Strike, Stampede |
| [Sahar](Assets/Scripts/Abilities/Sahar) | Keeper of the Last Grain | Duskbolt, Dawnfall, Driftwind |
| [Caelith](Assets/Scripts/Abilities/Caelith) | The Crimson Vow | Last Ember, Tithe, Lifethread |
| [Varkesh](Assets/Scripts/Abilities/Varkesh) | The Hollow Hunger | Fang Rake, Cinder Volley, Bared Fangs |

**Anathema > Rebuild Arena Heroes** regenerates all eleven network prefabs. For training, choose
**Anathema > Rebuild Arena Scene** for Vesper or the corresponding named option for another hero.
The FBX files in `Assets/Models/Heroes` include the alternate weapon loadouts. Keep each loadout
under the player's `Model` transform. `ArenaRig` resolves sockets on the active skeleton and
`ArenaIdle` samples its clip. Movement and ability poses run on top of that base pose. The ability
code owns the cast, hit and cancel windows.

To review tooltips on Windows, run Unity in batch mode with `-quit -executeMethod Anathema.EditorTools.HeroReview.Build`.
Launch `Builds/Review/ArenaReview.exe -reviewHeroes` to save full-size lobby images under
`Builds/Tooltips/<hero>`. This review build contains only the menu scene.

## Talents

Every champion has a four-row talent tree, one talent per row. The rules, every talent and its numbers are in
`Docs/Talents.md`, with a picture of each tree in `Docs/TalentTrees/`. In short:

1. **Before round 1** (and on a rematch) everyone gets the **talent screen** for up to 40s and picks a whole build. Enemy
   champions are shown but not their builds; teammates see each other's. The last build used on that champion is filled in.
   Running out of time locks in the build on screen.
2. **Between rounds**, after the 5s report, everyone is put back at their spawn at full health inside a glowing barrier ring
   (`NetGame.PrepRadius`, 4.5m), where they can't be hurt or fight. For up to 20s each player may change **one row**, or keep
   their build. Row 1 (the weapon or path) and row 2 count as one row.
3. Once everyone has locked in, a 3s countdown runs and the round begins. Enemy builds are revealed then, with a short
   callout for each change. The **Inspect** button on a player's unit frame opens their tree,
   and the button above your own health bar opens yours (hold Alt for the cursor).

**Presets:** up to six named builds per champion, saved on the player's machine (`TalentPresets`). **Talents** on the Arena page
of the menu and in champion select opens every champion's tree to create and edit them (`TalentLibrary`). The talent screen loads and saves
them in a match; between rounds only a preset one row away from the current build can be loaded.

**Match start** (and every rematch): clients wait on the loading screen until everyone has loaded, then everyone is held at their spawn
as in a locked prep (ready-room gates shut, no fighting). The arena's name (`NetGame.ArenaDisplayName`) shows alone for
`NetGame.ArenaTitleTime` (2.5s), then a 3s "ROUND 1 BEGINS IN" countdown runs. Every round opens with a "FIGHT!" banner.

Haldren’s weapons

| | Twin Axes (default) | Greataxe | Claymore |
| --- | --- | --- | --- |
| LMB | alternating chops | slow heavy sweep, greater reach, 150 degree arc | slow strike with a 0.55s wind-up, big single-target hit |
| RMB | Hunting Axe | Ridge Cleaver: wide frontal sweep, knockback + bleed | Winter's End: overhead blow, up to +100% damage on low-health targets |
| Passive | Hunting Fury: consecutive hits stack attack speed (5 stacks, 3s window) | heavy hits inflict Bleed | attacks ignore 40% of armour and deal 1.5x damage to shields |

Row 1 picks the weapon; row 2 holds that weapon's talents.

- Code: `Scripts/Upgrades`. `TalentTrees` holds every champion's rows and card text, `TalentTree` the rules, `TalentScreen` and
  `TalentTreeView` the screen, `TalentInspect` the Inspect window, `UpgradeState` the build a character is playing. The bit numbers and
  tuning constants are in each champion's `*Upgrade.cs`, and each talent is applied inside the ability it changes.
- Weapon variants live inside one component (`TwinFangs`, `HuntingAxe`, `CinderVolley`...), so the HUD slots, network cues and prefabs are unchanged.
- Online, a player's choice goes to the server alone, which checks it (one card per row, one change between rounds) and publishes it to
  everyone as a `NetPlayer` network variable when the round starts. Teammates get it earlier. Damage is still resolved by the owner's machine.
  `Health` gained armour, bonus max health and armour-piercing and shield-breaking multipliers on `TakeDamage`. Both machines must run the same build.
- To add a tree: give the character an `*Upgrade` class with `All`, register it in `UpgradeCatalog`, and add its rows to `TalentTrees`. Bit
  numbers are append-only and must stay below 32. `TalentTreeTests` checks every tree.
- **Testing offline (editor / dev builds):** build the training arena with **Anathema > Rebuild Arena Scene (Haldren)**, press Play, and press
  **F1** for the talent test panel: click any talent to toggle it, in combinations the tree wouldn't allow; **Clear all** resets.
  Hit the dummies to try weapons, Hunting Fury (shown above the ability bar), bleed, armour, etc. F6 / F7 equip the Greataxe / Claymore, F8 clears.
  **F2** (or the panel's button) restarts the "round" into the **prep phase** right in the training arena: you're put back at your spawn inside the
  barrier ring, the talent screen opens, and after you lock in a 3s countdown drops the barrier.
  The network sync and the multi-player lock-in need a real online match (host + join `127.0.0.1`, see Online).

## Online (2-6 players)

Menu flow: **Menu scene → PLAY → ARENA → Host Game / Join Game → character select → Versus scene** (best of 3 or 5 rounds, then Rematch or Main Menu).
SIEGE, the other mode on the home page, is described in `Docs/Siege.md`. The title screen the game opens on also has SETTINGS (volume,
fullscreen or windowed, V-Sync) and QUIT.

- The arena page asks for a player name and the server's address and marks whichever is missing. Enter in a field hosts, Esc goes back.
  TALENTS at the bottom of the page opens the talent trees and presets; that needs neither a name nor a server.
  Leaving a session returns to the page it was started from. The mode a host chooses on the main menu is what the lobby opens on.

- Up to 6 players (`NetGame.MaxSeats`). The host picks the **game mode** in the lobby: **Free for all** (every player is their own team: 1v1, 1v1v1, ...)
  or **Teams** (everyone picks Team A or B: 2v2, 3v3, ...). A match starts once at least two teams exist and everyone is ready.
- A round ends when only one team has anyone alive; that team wins the round (a round everyone dies in goes to the team of the last death).
  Dead players stay down until the round resets. If players leave mid-match it carries on while two teams remain.
- Teams are `Health.Team` ids (1-based; synced via `NetPlayer`). Spawns are computed in `NetGame.SpawnPosition` (ring for FFA, two lines for Teams) rather than read from the scene's `SpawnPoint_*` markers.

- `Assets/Scenes/Menu.unity` is the entry point; `Versus.unity` is the online arena; `Arena.unity` stays the offline training ground (dummies).
- Netcode for GameObjects with direct IP (UDP **7777**). The host clicks Host Game, the friend types the host's IP and clicks Join Game.
  Over the internet the host needs to forward UDP 7777, or both players use a VPN such as Tailscale / Radmin / ZeroTier.
- Each machine is authoritative for its own character (input, movement, abilities, health). Hits are detected by the attacker and
  forwarded to the victim's machine (`Health.TakeDamage` → `NetPlayer.SendDamage`); status effects (`Stunned/Silenced/Maimed/Rooted/Knockback.Apply`)
  are forwarded the same way. The other player's character is a "replica" (`Health.IsReplica`): it follows synced position/aim/health and replays the
  owner's ability visuals but never reads input, spends energy or deals damage. Ability code that moves the character or reads input must check `IsReplica`.
- Behind the menus and champion select is a real arena, the Crucible, with a camera that circles it slowly (one lap is four minutes, and it
  goes on where it was after a match). It is part of the Menu scene, but only its look: merged into a few meshes, with no colliders, gas, orbs,
  gates or hazards. A dedicated server throws it away as soon as the scene has loaded.
- Scripts: `Scripts/Net/NetGame.cs` (session, lobby, match flow, champion select, result screen), `NetGame.MenuUi.cs` (home and arena pages, and
  the look every menu button shares), `MenuArt.cs` (its pictures), `NetPlayer.cs` (per-character sync + RPCs), `MenuBootstrap.cs`,
  `MenuBackdrop.cs` (the arena behind the menus).
- **After adding or removing an ability, run Anathema > Rebuild Online Setup** so the networked player prefabs in `Assets/Resources/Net` pick it up
  (both machines must run the same build).
- **After changing the Crucible, run Anathema > Rebuild Menu Scene** (seconds; Rebuild Online Setup does it too), or the menus go on showing
  the old one. To show another arena, change the `Arena` constant in `MenuSceneBuilder`, rebuild and run `MenuBackdropTests`, which check
  that the pan clears everything; then look at the menus, because the pan and the dimming were chosen for the Crucible.
- Testing alone: build a Windows player (File > Build Profiles, scenes Menu/Versus/Arena are already listed), run it next to the editor,
  host in one and join `127.0.0.1` in the other.

### Drawing a menu

- Every page starts with `DrawBackdrop(w, h, dim)`: `MenuDim` where little is on it, `LobbyDim` where there is much text. The arena moves
  behind it, so text stands on a `MenuPanel(rect)` (at least 100 high) and never on the arena itself.
- `MenuButton(rect, text, kind)`: `Primary` (red, the one thing a page is for), `Normal` or `Quiet`. `MenuChoice(rect, text, selected)` is one of
  a row of options, the chosen one a brass plate. Both shrink their text to fit and show when `GUI.enabled` is false. `GUI.Button(.., button)`
  has the same look but does neither.
- `DrawMenuPageHeader` draws title, line and BACK (also Esc) and ends at y 206 of 1080; `DrawNotice` starts at y 874, `DrawKeyHints` at 1004.
- `GoToPage(page)` instead of setting `menuPage`: it also clears the notice and the keyboard focus.
- A copy of `title`, `subtitle` or `headline` in another colour sets `hover.textColor` too, or Unity turns it white under the pointer.
- Anything that renders a champion in the menus goes through `CharacterSelectView.OnStage`, or the arena's sun and haze fall on it.
- The pictures in `Assets/Resources/Menu` are drawn by `npm run menu` in `Tools/IconRender` (`npm run menu -- button logo` for only those).
- **A build has haze only because `Menu.unity` is saved with fog on** (`MenuSceneBuilder` does it). `ArenaAtmosphere` switches fog on at run
  time, and a build leaves out the fog shaders when no scene is saved with it. The editor always has them, so it doesn't show there.

## Arenas

The host picks one of the online arenas at random each match (`NetGame.ArenaScenes`). All share the 28m round footprint, the two
ready rooms and the gas; they differ in cover and dressing. Built by `ArenaSceneBuilder.CreateArena(map)`; open or rebuild them from **Anathema > Arenas**.

| Arena | Scene | Layout |
| --- | --- | --- |
| The Fighting Pits | `Versus.unity` | Four barricades around the centre, four chevron bunkers on the diagonals |
| Shrine | `Versus_Shrine.unity` | Same layout as the Fighting Pits, dressed as a ruined chapel |
| Crucible | `Versus_Crucible.unity` | Forge temple with a **breakable floor** (below) |
| Hoarfrost Basilica | `Versus_Hoarfrost.unity` | Frozen cathedral with **slam-launched reliquary caskets** (below) |

**Atmosphere** (`Scripts/Arena/ArenaAtmosphere.cs`, shader `Resources/Shaders/AtmosphereParticle.shader`): installs itself in every
arena scene by name, so no rebuild is needed. Per map it adds a linear distance haze that starts past the floor the camera sees, low
ground smoke (thick at the wall, thin in the middle; drawn before the fog-of-war shade and telegraphs so those stay on top), a faint
haze over the stands, floating motes (ash / green spores / embers / snow) and flicker on the builder's brazier, forge, altar and sigil
lights. Purely local visuals; tune the per-map `Mood` values in `MoodFor`.

**Crucible layout** (mirror-symmetric on both axes): an unbreakable dais in the centre (where the charge orb appears) ringed by four
anvils; a forge wall north and south of the centre, each split by a gap in the middle; a bulwark in front of each doorway; an L-shaped
bunker in each corner, open towards the centre; and an unbreakable steel walkway ring at the spawn radius plus steel approaches to the doorways.

**Breakable floor** (`Scripts/Arena/DestructibleFloor.cs`): the dark stone plates (with glowing seams) can be smashed; the light, seamless
steel deck can't. Ground slams break every plate under the impact, which drops into a pit of lava:

- Slams: Vesper’s **Toll of Dusk** (2.7m radius), Haldren's **Cinder Charge** (along the whole charge, 1.2m either side),
  Sahar's **Hourglass Fall** (where the hourglass lands) and Vael's **Cyclone Eye** (where it collapses).
  Call `DestructibleFloor.Slam(caster, from, to, radius)` from an ability's owner-side impact to add more.
- A pit flashes white-hot for 0.4s, then burns anyone standing in it (either team) for 10 damage/s (AoE, damage over time) for the rest
  of the round: the arena gets more dangerous as the fight goes on. The whole floor resets with the gas every round. (Tick `regenerate`
  on the component to have plates crust over and re-form 18s after breaking instead.)
- Online the caster's machine reports the slam (`NetPlayer.SendFloorBreak`); the server picks the plates from its own copy of the floor and
  tells every machine which ones broke, so everyone sees the same holes. Fire damage is server-side, like the gas.
- Testing offline: **Anathema > Arenas > Rebuild Crucible Training (Haldren / Vesper)** builds `Arena_Crucible.unity` with the
  usual dummies (Vesper needs the Greathammer from the F1 upgrade panel to slam).

**Hoarfrost Basilica layout** (`Versus_Hoarfrost.unity`, mirror-symmetric on both axes): a frozen cathedral with an ice floor, tighter
than the other maps (25m radius instead of 28m). Four **frozen reliquaries** stand on gold plinths on the diagonals at (±6.5, ±6.5);
four screen walls on the axes 10.5m out form an inner ring of hard cover between them; eight ice-clad pillars ring the middle at 16m
(30 degrees either side of each axis); a broken altar wall stands north and south; and a bulwark in front of each doorway stops any
slide leaving through a doorway into a ready room.

**Reliquary caskets** (`Scripts/Arena/CasketField.cs`, `ReliquaryCasket.cs`, `Combat/CasketCarried.cs`): at rest a casket is solid cover
(it blocks movement and shots, and wall-slam abilities like Stampede treat it as a wall). A slam that lands on one launches it:

- Slams: Torvald's **Anvil Crash** (empowered hammer), **Horn Strike** and **Oathwall** shove, Haldren's **Ridge Cleaver** and
  **Cinder Charge**, Vael's **Stormbreak** and Vesper's **Toll of Dusk**. A radial slam pushes the casket away
  from the impact, a swing pushes it away from the attacker, Oathwall pushes it along the wall's path. Call `CasketField.Slam`, `Cone` or
  `Sweep` from an ability's owner-side impact to add more (every `DestructibleFloor.Slam` already counts).
- It slides at 20 m/s in a straight line until solid scenery stops it (up to 42m: across the whole map), leaving a frost trail.
- The first enemy of the slammer in its path is pinned to its front and carried: no walking or steering. When they reach the wall
  (or a pillar, or another casket) they take **50 damage** and are **stunned for 2.5s** (Iron Resolve shortens it like any stun).
- **Escaping:** a carried enemy who casts a dedicated movement ability breaks free with no stun, and the casket slides on. That is any
  ability with a `MovementRange` (`Ability.EscapesCasket`): Veilstep, Wolf Rush, Flashstep, Raven Vault, Hollow Step, Driftwind,
  Hollow Flight and Stampede. Ultimates don't count (Cinder Charge and Crossed Fangs opt out), and Ilyra has none.
  A stun, silence or panic on the carried enemy shuts the escape off.
- Enemies who can't be shoved (Unstoppable, Enraged, Hunter's Resolve) stop the casket dead: 50 damage, no carry, no stun.
- A casket shatters when its slide ends and is back on its plinth 10s later (and at every round reset), the ice visibly re-forming; it waits while anyone stands on the plinth. A free slide that ends against
  another resting casket knocks that one on in the same direction.
- Online the caster's machine reports the slam to the server (named message `casketSlam`); the server picks the caskets, works out each
  slide and tells every machine (`casket`). Catches, escapes (`casketEscape`, sent before the movement ability's cue) and impacts are decided
  on the server only; the impact is resolved 0.12s after the casket stops, so an escape sent just before impact still counts.
- **Breakable ice** (`DestructibleFloor` in frozen-water mode): the clear ice plates break like the Crucible's, the packed snow (the centre,
  under cover, the plinths, the doorway approaches) doesn't. A hole is open water with floes in it: no damage, but **25% slower** while
  standing in it (`DestructibleFloor.SpeedMultiplierAt`, read by `MovementSim` on the server and the owner alike). It freezes over again
  20s later. Every casket-launching slam above cracks the ice where it lands (`CasketField.Slam`/`Cone`/`Sweep` call
  `DestructibleFloor.Crack`), so do Hourglass Fall and Cyclone Eye, and so does a casket smashing into the wall.
- Testing offline: **Anathema > Arenas > Rebuild Hoarfrost Training (Torvald / Haldren)** builds `Arena_Hoarfrost.unity` with the
  usual dummies.
