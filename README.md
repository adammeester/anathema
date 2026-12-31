# Anathema

A Battlerite-style arena brawler set in the Warhammer 40k universe. Unity 6 (6000.4.2f1).


## Getting started

1. Open this folder in Unity Hub (Add > Add project from disk) with 6000.4.2f1.
2. On first load `Assets/Editor/ArenaSceneBuilder.cs` generates `Assets/Scenes/Arena.unity`
   (arena, player, camera, four training dummies). Rebuild any time via **Anathema > Rebuild Arena Scene**.
3. Open the scene and press Play.

## Siege

A co-op wave mode for one to five players: defend a shrine at the meeting of three lanes for 15 waves, with a boss every
fifth. Kills pay gold and experience, a shop on the map sells equipment, and bosses bring upgrades. Play it alone or host it for two or three from SIEGE on the main menu, or pick it as the game mode in a lobby. See `Docs/Siege.md`.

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

Everything is serialized on the components: camera pitch/distance/FOV on `TopDownCamera`, speed on
`PlayerMovement`, damage/interval/range/projectile speed on `BasicAttack` (switch `Kind` to `Melee` for a cone swing).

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
caster (Discharge, Mind Leech, the training shooter) skip enemies no living member of the caster's team can see, through
`FogOfWar.HiddenFrom` (which also covers stealth); it is worked out from positions, so every machine, the server
included, agrees closely. Bounces ignore the fog and only skip stealth: Chain Lightning's jumps and Arc Conduit, and Brood
Fly's split, still reach enemies nobody on the caster's team can see. Hits themselves are unchanged: a skillshot fired
into the fog still connects. Toggle with `FogOfWar.Enabled`.

## Characters

| Character | Menu item | Kit |
| --- | --- | --- |
| Grey Knight Interceptor | **Anathema > Rebuild Arena Scene** | LMB storm bolter, Q halberd sweep, RMB Smite (piercing psychic lance after a short telegraphed focus), E Consecrate (inscribe a warding sigil at the cursor: a ground telegraph fills for 0.6s, then it detonates, dealing a little damage and rooting enemies inside for 1.5s; C cancels and refunds), Space counter (riposte), R Purgatus ultimate (costs a full energy bar: 1s channel, then an expanding warp-fire ring that damages, knocks back and silences) |
| Khorne Berserker | **Anathema > Rebuild Arena Scene (Khorne Berserker)** | LMB alternating chain-axe chops, Shift whirling carnage (360 degree spin, 3 damage ticks), Q axe rush (dash forward, then a dual-axe sweep as it ends), E maim (low chop: 30% slow for 2.5s and a blood trail), Space counter (blood rage: damages the attacker, heals, resets Q and empowers the next chop), R Khorne's Contempt (0.25s wind-up, then a 5m, 60 degree cone: 6 damage, cuts off casts and silences for 1.25s), F Blood for the Blood God ultimate (costs a full energy bar: 0.75s rooted wind-up with a lane telegraph (C cancels and refunds), then a long charge that tears a blood fissure, damaging and stunning everything it passes through for 1.5s) |
| Psyker | **Anathema > Rebuild Arena Scene (Psyker)** | Human-sized glass-cannon caster (~1.75 m vs the marines' ~2.5 m+, 100 HP, smaller hitbox). LMB warp bolt, RMB chain lightning (leaps between up to 3 enemies), Q cripple (a bolt that stuns for 1.5s; EX gravity well drags enemies to a point, then detonates for 25 damage), E psychic barrier (a personal shield that absorbs 50 damage or fades after 5s; EX mind leech: a 2s tether that interrupts and silences the nearest enemy and drains health and energy into her), Space warp step (blink toward the cursor, stops short of walls, leaves a burning fire pool where she lands), R psychic blast ultimate (costs a full energy bar: 0.4s gather, then a 3s channelled white lightning beam that pierces enemies and follows the cursor at a limited turn rate; planted while channelling; stuns, panic, silence and knockback interrupt it; C during the gather refunds). Model: `blender -b --python Art/psyker.py` |
| Skitarii Ranger | **Anathema > Rebuild Arena Scene (Skitarii Ranger)** | Long-range sniper (~1.9 m, 105 HP). LMB galvanic shot (fast round, hits feed energy), RMB transuranic shot (hold to charge up to 1.6s, release for a piercing line shot: 30-95 damage and a 0.25-1.5s stun on everything hit; you are planted while charging), Q shrapnel field (a canister lobbed to the cursor that bursts into a 4.5s field: damage over time and a 35% slow while standing in it; EX scattershot, a short-range shotgun cone that damages, knocks back and slows), E disengage (a leap straight away from the cursor, stops short of walls), Space counter (the hit is negated and answered with an instant half-charged transuranic shot at the attacker, and disengage is reset), R culling volley (costs a full energy bar: 0.6s gather with a laser sight, then 4 huge piercing shots 0.95s apart along the cursor, 55 damage each and a slight slow; planted while firing; stuns, panic, silence and knockback interrupt it). New `Slowed` status (no blood trail). Model: `blender -b --python Art/skitarii_ranger.py` |
| Hospitaller | **Anathema > Rebuild Arena Scene (Hospitaller)** | Battle-sister healer (~1.85 m, 160 HP) carrying an open book, with three doves circling her head. LMB sanctified tether (click: a beam latches onto the first character along the aim and stays on by itself for 4s, 6s cooldown; on an enemy it burns every 0.25s, on an ally 35% of every hit they take is dealt to her instead; ends early past 14 m, on death or with C; a miss is refunded; EX Forked Tether, its own 8s cooldown shown while Shift is held: a second beam from her (two characters at most, 70% burn each); while she holds one it latches onto the next character along the aim and ends with the first, and with none held one cast grabs the character along the aim plus the one nearest the cursor within 5 m of them), RMB sanctus pulse (a blessing placed at the cursor pulses after 0.5s and splits 26 healing evenly between every ally inside a 2.2 m radius; 3 charges, each recharging separately over 6s), Q blinding radiance (frontal cone flare: damage and knockback), E dove strike (one dove homes in on each enemy the tether holds and cannot miss; with nothing tethered it is a skillshot straight along the aim that hits the first enemy; 8 damage and a 0.75s root, rooting the same target at most once per 3s; 3 charges, 8s recharge each, shown by how many doves are circling; EX Golden Dove: 10 damage and a 1.25s panic instead of the root, one per tethered enemy), Space Martyr's Grace counter (heals her and nearby allies, silences the attacker), R martyrdom (costs a full energy bar: 0.9s rooted gathering with holy fire streaming in and climbing her body, then for 5s half of every hit taken by allies who were within 10 m is dealt to her instead, she takes 40% less damage and shared damage cannot kill her; when it ends the absorbed pain bursts out as an expanding ring of holy fire: 10 + 80% of what she absorbed (max 80) and a push to enemies within 6 m). Passive Blessed Suffering: damage she takes for an ally (tether or Martyrdom) gives energy (1 per 2 damage) and builds Faith, 1 stack per 15 damage up to 5, each +6% damage; after 4s without sharing, stacks fade one per second. Faith shows as pips above her action bar (`IPassiveStacks`, drawn by `PlayerHud`). Her machine sends the tether's chosen targets to everyone (`NetPlayer.SendTargets`), so all machines link the same characters. `Health.AddDamageSharer` carries the tether's and Martyrdom's damage shares; `PsychicFireRing` takes a colour palette (her fire is gold-orange). Model: `blender -b --python Art/hospitaller.py` |

| Mandrake | **Anathema > Rebuild Arena Scene (Mandrake)** | Drukhari stealth assassin (~1.9 m, 155 HP). LMB glimmersteel blade (click or hold; a three-strike chain: forehand, backhand, then a 200 degree spinning cleave for double damage that adds a poison stack; 0.5s between the first strikes, 1.1s after the cleave; a click just before the next strike is ready is buffered; from stealth a strike also stuns for 0.5s), RMB balefire (after a 0.2s wind-up a 13m skillshot bolt of green witch-fire that deals 6 damage and sets the first enemy hit alight with a server-held `Balefire` status (5/s for 6s, `Hit.WithBalefire`); the next hit the Mandrake lands on them bursts it for all its remaining burn damage at once and cuts their healing received by 30% for 4s (`Health.CutHealing`); 8s cooldown), Q shadow jump (teleport up to 7m over walls; the next strike within 3s deals +10 damage; doesn't break stealth), E shadow veil (5s stealth: fully invisible to enemies, including bars, effects and the ENEMY tag, and skipped by auto-targeting abilities; a translucent blue ghost to you and allies; +25% move speed; any attack breaks it; EX shadow rend, 35 energy: after a 0.15s wind-up a short 80 degree cut (range 3, 14 damage) that stuns everything it hits for 1.25s; as a strike from stealth it deals +14 damage and adds 2 poison stacks), Space umbral riposte (his counter; a `Counter` subclass with a 0.6s guard: a negated hit gives 1s of stealth, a step to just behind the attacker if within 8m, and makes his next strike within 2s count as from stealth; 6s cooldown, 12s after a successful riposte). R shadow cross ultimate (costs a full energy bar: an X telegraphed at the cursor, then two invulnerable blink-dash slashes along its diagonals, 25 damage and 2 poison stacks (2/s) each; the crossing point is hit twice and detonates if the target was already poisoned). Passive Soul Harvest: each poison tick or glimmersteel blade hit that lands on an enemy below 40% health takes 1s off Shadow Veil's cooldown, up to 3s per target (the allowance starts over once that target is back above 40%); poison ticks run on the server, which tells the Mandrake's owner (`Poisoned.Ticked`, `NetPlayer.ServerSoulHarvest`). His attacks deal +10% to poisoned enemies. New `Poisoned` status (stacking damage over time, at 6 stacks it bursts for all its remaining damage; `Hit.WithPoison`) and `Stealthed` status (owner-held, published in `NetPlayer`'s status mask; hides every renderer on enemy screens). Model: `blender -b --python Art/mandrake.py` |
| Bullgryn | **Anathema > Rebuild Arena Scene (Bullgryn)** | Ogryn tank (~2.9 m model, 240 HP, the most on the roster; 4.8 move speed). LMB slab maul (click or hold; a 110 degree, 2.6m swing for 13 every 1s; every third connecting swing in a row shoves 1.5m), or with the weapon talent the Grenadier Gauntlet (a grenade lobbed to the cursor, clamped to 4-11m; keeping the maul gives Haymaker (a passive charge on a 10s cooldown: while ready the maul glows green for everyone, and the next maul swing that connects deals 50% more and knocks 3m, stunning anyone knocked into terrain for 0.75s; a whiff keeps the charge, a Slab Slam doesn't use it; published as `FxPrimed` / `Ability.ShowsPrimed`), and the maul has talents of its own: Big Swings (150 degrees, 3.1m, shove every second connecting swing) and Ground Pounder (Slab Slam hits everyone within 3.6m around him, 1s stun); owning any of them removes the gauntlet from offers. The gauntlet: 0.6s flight with a filling ring at the landing spot, 11 area damage in 2.2m every 1.1s; arcs over cover). RMB shield bash (0.15s wind-up, 90 degrees, 3m: 8 damage, interrupts, 2m knockback, 30% slow for 2s; 7s cooldown; unusable while Living Wall stands). Q bull charge (0.25s planted wind-up with a lane telegraph, then 7m in 0.35s, immune to crowd control (`IUnstoppable`); the first enemy met takes 12 and is carried along; into a wall (his Living Wall counts) they are stunned 1.25s on impact, otherwise 0.4s when dropped; 9s cooldown). E chain haul (0.3s wind-up, a 9m hook; an enemy takes 6 and is dragged to 1.5m in front of him, an ally is dragged to him through the supportive `AllyHaul` status; 12s cooldown). Space brace (no counter: hold to raise the slabshield; he drops into a crouch behind the shield and a translucent arc shows the area it covers; a 140 degree frontal arc, centred 0.5m in front of him, negates direct hits and projectiles and their riders on the server's copy (`Health.DamageModifier`), area damage gets through; a solid plate in front of him stops enemy projectiles aimed at allies behind; 45% move speed (`IMoveSpeedModifier`), 240 degrees/s turning, no attacking; 100 stamina, -1 per damage blocked (holding costs nothing), refills 20/s after 1s down; at 0 the guard breaks: the shield drops and he can't brace for 3s; a yellow `ShieldBar` above his health bar shows the stamina on every screen (red while locked out); blocked damage gives 1 energy per 3; EX ration break, 50 energy per use: instant, heals 20% of max health; 2 charges, 15s recharge each (pips on the slot while Shift is held, `Ability.ExChargeCapacity`)). R living wall ultimate (costs a full energy bar: a 0.4s planted wind-up, then he plants his slabshield 2m ahead (`Assets/Models/BullgrynShield.fbx`, exported by the same script) inside a 4m-wide arc of force bowed toward the aim (a larger copy of Brace's translucent `BlockArc`), for 6s, blocking movement and projectiles both ways; his held shield is hidden while it stands; press R or right-click again from anywhere to shove it: after a 0.25s warning it launches 3m the way it was facing in 0.16s, enemies in its path take 10 and are pushed along, and anyone pinned against terrain is stunned 1.5s; no Brace or Shield Bash while it stands). Passive Grit: 1 stack per 15 damage blocked, max 5; each stack is 4% armour and 8% shorter crowd control; at 5 stacks the next LMB is empowered and spends them (maul: Slab Slam, +60% damage, 0.75s stun; gauntlet: Krak Shell, 3.2m and a 40% slow for 1.5s); after 4s without blocking stacks fade one per 1.5s. Every copy counts the same blocks (`NetPlayer.ServerShieldBlocked`). Model: `blender -b --python Art/bullgryn.py` |
| Thousand Sons Sorcerer | **Anathema > Rebuild Arena Scene (Thousand Sons Sorcerer)** | Time-and-sand support (~2.9 m with the crest, 165 HP, no counter; seven slots, Battlerite style: R is a basic ability and the ultimate is on F). LMB Sands of Prospero (0.3s cast, 10 damage; every hit lays the **Curse of the Rubricae**, a server-held time bomb (`Combat/RubricMark.cs`) that bursts for 10 after 3.5s and is set off early by Bolt of Change, Sinking Sands and Dust Form; EX Bolt of Change, 25 energy, its own 5s cooldown (`Ability.ExReady`): a faster, longer bolt, 18 damage, knockback, bursts the curse). RMB Mending Sands (dust thrown on a 0.35s arc to the cursor, up to 11m: every teammate within 2.2m, himself included, is healed for 12; 3 charges, 6s each; the Rejuvenate upgrade also leaves Mending (`Combat/Mending.cs`), +6 after 3.5s). Space Dust Form (pours to the cursor as sand in 0.5-0.65s, through walls, invulnerable on the server's copy; heals allies he passes for 12 and blooms their Mending, bursts enemies' curses). Q Kine Shield (1.2s, a 180 degree frontal arc: direct hits from the front are negated on the server (`Health.DamageModifier`), melee attackers within 3.6m are knocked back, and enemy projectiles and Transuranic bolts entering it are stopped on every machine (`Projectile.Catchers`, `IProjectileCatcher`, `ICatchableShot`). What he holds is the server's call: its copy catches the first shot (only from a shooter it would also block a direct hit from) and sends it to everyone as a `ShotSpec` (`NetPlayer.ServerKineCapture`, `KineShield.ConfirmCapture`); each machine shows its own copy of the shot's look (`ShotVisual`) at once and drops it if the word doesn't come. Q again within 4.5s of the confirmation relaunches that same shot along his aim as his own: its look, damage, speed, range and carried effects (stun, root, bleed; knockback turned to the new direction), without the shooter's on-hit payoffs or damage-scaling passives; EX Warp Rift, 25 energy: a `ReflectDome` at the cursor, 2.6m, 2s, 40% slow). E Sinking Sands (an hourglass lobbed 2-10m on a slow 0.95s arc; 18 area damage in 2.3m, a fading snare from a full stop over 1s (`Slowed.Apply(..., fade: true)`), bursts the curse). R Dustglass Touch (140 degree, 3.2m sweep: 4 damage, knockback, and 1s later the target is Petrified (`Combat/Petrified.cs`) for 2.7s: counts as a stun but sits behind a 20-point shell (`Health.StatusAbsorber`) that frees them when it breaks; 15s). F Weaver of Fates ultimate (full energy bar: the teammate nearest the cursor within 18m, or himself, is Timeslipped (`Combat/Timeslipped.cs`) for 2s: hidden, invulnerable, cooldowns cut 25%, then they reappear at their own cursor within 13m of where they vanished (over walls) and stun enemies within 2.5m for 1.75s). Passive Echoes of Prospero (`Abilities/Sorcerer/EchoesOfProspero.cs`): whenever one of his curses bursts, the ally nearest the victim within 6m (himself included) is healed for 4; resolved where the curse lives (`RubricMark.Burst`), and every machine draws the sand stream (`NetPlayer.ServerRubricEcho`). The Psyker's E is now called Psychic Barrier, so Kine Shield is his alone. Model: `blender -b --python Art/sorcerer.py` |
| Sanguinary Guard | **Anathema > Rebuild Arena Scene (Sanguinary Guard)** | Blood Angels melee battle-medic (marine-sized, 170 HP, 5.2 move speed; upgrades in `GuardUpgrade`, see the round-flow section; Sanguinary Guard look: gold armour, white wings, death-mask helm with a sunburst halo). LMB Power Sword (alternating cuts, 0.7s, 100 degrees, 2.6m, 9 damage; no lifesteal on plain cuts). RMB Blood Transfusion (0.3s cancellable wind-up: his left arm draws back as blood gathers in his palm and the aim is locked and shown as a lane on the ground (a circle for Sanguine Font), then a blood bolt along it, 12m at 20m/s: he pays 12 of his own health as he throws it (`Health.Sacrifice`, applied on the server through `NetPlayer.SendSacrifice`; never below 1, and what he pays stays healable so the Arc's lifesteal can win it back) and the first teammate it touches, never himself, heals 22; an enemy in the way soaks it up: a 1-damage hit (so counters can catch it) plus a 3/s bleed for 3s, and the heal is lost; a miss is wasted; locked only while Red Thirst has him (Deep Veins lifts that), usable at any other health and never kills him; 4s). Q Jump Pack (rooted 0.55s spool-up while the twin engines on his pack light (`JetPackFx`: blue flames from the `Jet_L` / `Jet_R` nozzle bones, a blue light, smoke trails); C or crowd control during it cancels and refunds; then a 0.7s leap up to 12m to the cursor, 4m high, over walls and cover: a fast climb, a short hang, then a slam; enemies within 2.8m of the impact take 12 area damage and a 40% slow for 1.5s (nothing for allies); jagged blood-seamed cracks (`ImpactCracks`) open on the ground there and fade over 3s; he lands braced with 30% damage reduction for 1.5s (temporary armour, sent to the server online); 10s). E Chalice Offering (0.3s; a gold template marks it during the wind-up (a soft gold pool and rim with turning spokes over the 4m heal reach, a dashed red ring at the 5m enemy-bonus range), unlike Chalice of Wrath's dark filling ring; he pays 15 health and teammates within 4m, not himself, heal 20, +50% per enemy within 5m up to +100%; 3 charges, 12s recharge each, 1s between casts; EX Chalice of Wrath, 35 energy and a charge, no health cost: every enemy within 4m takes 6 (empty chalice) to 18 (full Vitae), scaling with Vitae without spending it, and each landed hit heals him 80% of it (never fills Vitae); castable with nobody in reach, and a whiff still spends the charge and energy; a dark ground ring marks its reach during the 0.3s wind-up and a `BloodSplatter` bursts across the ground on landing). Space Sanguine Parry (counter: no riposte; a negated hit fills Vitae to the brim so his next swing is the Arc, and brings his next Chalice charge 50% closer; it heals no one itself). R Crimson Rush (0.2s planted wind-up with a lane telegraph, then a 6m jump-pack dash; the first enemy reached stops it and takes 14 and a 1.2s stun, nobody else is hit; 13s; the stun is the window to land the Arc on them; EX Blade Hurl, 50 energy: a 0.25s wind-up, then he hurls his sword along his aim (skillshot, 10m at 24m/s, 0.5m radius): the first enemy hit takes 10 and a 1.5s stun, then it flies back to his hand over 0.6s; until it is back he is disarmed (no Power Sword or Arc; heals, Jump Pack, Chalice and the counter still work), the sword bone is hidden and every machine flies its own copy). F Wings of the Angel ultimate (full energy bar: 0.6s rooted gather while his own wings spread and blaze gold (`Wing_L` / `Wing_R` bones and "wing" / "wing_tip" materials swapped for glowing gold, a warm light and drifting golden motes; they beat in flight and slowly while ascended), a leap up to 9m, then a 6m ring heals teammates 30 and deals 20 with a knockback; for 5s every Power Sword swing is an Exsanguinating Arc, every 0.9s, without spending the chalice). Passive Vitae (`Abilities/SanguinaryGuard/Vitae.cs`): healing he gives (teammates or himself; overheal counts for nothing, seen through `Healing.Applying` on his own machine) fills a 0-100 chalice, x1.5 while an enemy is within 3m; health he pays for his abilities fills it too, 1 per point (`SanguinaryKit.Pay`); damage only fills it as Spilled Blood (0.5 per point of health he loses to an enemy within 4m, worked out on the server where damage resolves and sent to his machine as `StatusKind.VitaeGain`) and under Red Thirst; drains 4/s after 5s without gaining any unless full; a successful Sanguine Parry fills it completely. Full, his next LMB is the **Exsanguinating Arc**: 0.25s wind-up with a filling ground ring, then a 1.25-turn spin, 360 degrees, 3.3m, 28 damage and a 30% slow for 1s; every landed hit heals him for 80% of it (lifesteal, how he wins back the health he spends), and the first blow of a landed Arc also heals him half of the health he has paid since his last landed Arc (Blood Returns, `Vitae.PaidSinceArc`) and each other teammate within 6m for 40%, and during the ultimate each landed Arc brings his next Chalice charge 25% closer (that healing never refills the chalice); while full he takes 10% more damage (`Health.Expose` on the server's copy, from the published "empowered" flag). The blade glows in stages as Vitae fills (`BloodBladeEffect`: a sheen at a third, glow, light and dripping blood at two thirds, arcs, blood mist and a halo glyph when full; other players only see the full stage). `TopDownCamera.Shake` gives the Arc and the ultimate's crash a short shake on his own screen. Passive Red Thirst (`RedThirst.cs`): at or below 20% health he moves 20% faster, swings 30% faster (Power Sword and Arcs, through the new `IAttackSpeedModifier` read by `Enraged.AttackSpeedMultiplier`) and the Jump Pack slam deals 50% more; damage from Power Sword cuts and Crimson Rush fills Vitae 2 per point (`SanguinaryKit.FeedThirst`; not the Arc, slam or Chalice of Wrath), the one exception to "damage never fills it"; lifesteal unchanged; derived from replicated health, so every machine agrees; his eyes, blade and wing tips flare red with streaks, a red heartbeat light pulses on his chest and dark red vapour rises off him. Model: `blender -b --python Art/sanguinary_guard.py` |

Models are generated in Blender: `blender -b --python Art/khorne_berserker.py` writes `Assets/Models/KhorneBerserker.fbx`
(add `-- --render DIR` for preview PNGs). Abilities live in `Scripts/Abilities/<Character>/`.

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

Khorne Berserker:

| | Dual chainaxes (default) | Heavy Chainaxe - The Reaver | Eviscerator - The Executioner |
| --- | --- | --- | --- |
| LMB | alternating chops | slow heavy sweep, greater reach, 150 degree arc | slow strike with a 0.55s wind-up, big single-target hit |
| RMB | Axe Toss | Gorecleave: wide frontal sweep, knockback + bleed | Executioner's Descent: overhead blow, up to +100% damage on low-health targets |
| Passive | Rage: consecutive hits stack attack speed (5 stacks, 3s window) | heavy hits inflict Bleed | attacks ignore 40% of armour and deal 1.5x damage to shields |

Row 1 picks the weapon; row 2 holds that weapon's talents.

- Code: `Scripts/Upgrades`. `TalentTrees` holds every champion's rows and card text, `TalentTree` the rules, `TalentScreen` and
  `TalentTreeView` the screen, `TalentInspect` the Inspect window, `UpgradeState` the build a character is playing. The bit numbers and
  tuning constants are in each champion's `*Upgrade.cs`, and each talent is applied inside the ability it changes.
- Weapon variants live inside one component (`AxeChop`, `AxeToss`, `KustomShoota`...), so the HUD slots, network cues and prefabs are unchanged.
- Online, a player's choice goes to the server alone, which checks it (one card per row, one change between rounds) and publishes it to
  everyone as a `NetPlayer` network variable when the round starts. Teammates get it earlier. Damage is still resolved by the owner's machine.
  `Health` gained armour, bonus max health and armour-piercing and shield-breaking multipliers on `TakeDamage`. Both machines must run the same build.
- To add a tree: give the character an `*Upgrade` class with `All`, register it in `UpgradeCatalog`, and add its rows to `TalentTrees`. Bit
  numbers are append-only and must stay below 32. `TalentTreeTests` checks every tree.
- **Testing offline (editor / dev builds):** build the training arena with **Anathema > Rebuild Arena Scene (Khorne Berserker)**, press Play, and press
  **F1** for the talent test panel: click any talent to toggle it, in combinations the tree wouldn't allow; **Clear all** resets.
  Hit the dummies to try weapons, Rage (shown above the ability bar), bleed, armour, etc. F6 / F7 equip the Heavy Chainaxe / Eviscerator, F8 clears.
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

- Slams: Grey Knight **Daemonhammer Q slam** (2.7m radius), the Khorne Berserker's **Blood for the Blood God** (along the whole charge, 1.2m either side),
  the Sorcerer's **Sinking Sands** (where the hourglass lands) and the Psyker's **Gravity Well** (where it collapses).
  Call `DestructibleFloor.Slam(caster, from, to, radius)` from an ability's owner-side impact to add more.
- A pit flashes white-hot for 0.4s, then burns anyone standing in it (either team) for 10 damage/s (AoE, damage over time) for the rest
  of the round: the arena gets more dangerous as the fight goes on. The whole floor resets with the gas every round. (Tick `regenerate`
  on the component to have plates crust over and re-form 18s after breaking instead.)
- Online the caster's machine reports the slam (`NetPlayer.SendFloorBreak`); the server picks the plates from its own copy of the floor and
  tells every machine which ones broke, so everyone sees the same holes. Fire damage is server-side, like the gas.
- Testing offline: **Anathema > Arenas > Rebuild Crucible Training (Khorne Berserker / Grey Knight)** builds `Arena_Crucible.unity` with the
  usual dummies (the Grey Knight needs the Daemonhammer from the F1 upgrade panel to slam).

**Hoarfrost Basilica layout** (`Versus_Hoarfrost.unity`, mirror-symmetric on both axes): a frozen cathedral with an ice floor, tighter
than the other maps (25m radius instead of 28m). Four **frozen reliquaries** stand on gold plinths on the diagonals at (±6.5, ±6.5);
four screen walls on the axes 10.5m out form an inner ring of hard cover between them; eight ice-clad pillars ring the middle at 16m
(30 degrees either side of each axis); a broken altar wall stands north and south; and a bulwark in front of each doorway stops any
slide leaving through a doorway into a ready room.

**Reliquary caskets** (`Scripts/Arena/CasketField.cs`, `ReliquaryCasket.cs`, `Combat/CasketCarried.cs`): at rest a casket is solid cover
(it blocks movement and shots, and wall-slam abilities like Bull Charge treat it as a wall). A slam that lands on one launches it:

- Slams: the Bullgryn's **Slab Slam** (empowered maul), **Shield Bash** and **Living Wall** shove, the Berserker's **Gorecleave** and
  **Blood for the Blood God**, the Psyker's **Kine Slam** and the Grey Knight's **Daemonhammer Q slam**. A radial slam pushes the casket away
  from the impact, a swing pushes it away from the attacker, Living Wall pushes it along the wall's path. Call `CasketField.Slam`, `Cone` or
  `Sweep` from an ability's owner-side impact to add more (every `DestructibleFloor.Slam` already counts).
- It slides at 20 m/s in a straight line until solid scenery stops it (up to 42m: across the whole map), leaving a frost trail.
- The first enemy of the slammer in its path is pinned to its front and carried: no walking or steering. When they reach the wall
  (or a pillar, or another casket) they take **50 damage** and are **stunned for 2.5s** (Grit shortens it like any stun).
- **Escaping:** a carried enemy who casts a dedicated movement ability breaks free with no stun, and the casket slides on. That is any
  ability with a `MovementRange` (`Ability.EscapesCasket`): Teleport Strike, Axe Rush, Warp Step, Disengage, Shadow Jump, Dust Form,
  Winged Escape and Bull Charge. Ultimates don't count (Blood for the Blood God and Shadow Cross opt out), and the Hospitaller has none.
  A stun, silence or panic on the carried enemy shuts the escape off.
- Enemies who can't be shoved (Unstoppable, Enraged, Augmetic Bracing) stop the casket dead: 50 damage, no carry, no stun.
- A casket shatters when its slide ends and is back on its plinth 10s later (and at every round reset), the ice visibly re-forming; it waits while anyone stands on the plinth. A free slide that ends against
  another resting casket knocks that one on in the same direction.
- Online the caster's machine reports the slam to the server (named message `casketSlam`); the server picks the caskets, works out each
  slide and tells every machine (`casket`). Catches, escapes (`casketEscape`, sent before the movement ability's cue) and impacts are decided
  on the server only; the impact is resolved 0.12s after the casket stops, so an escape sent just before impact still counts.
- **Breakable ice** (`DestructibleFloor` in frozen-water mode): the clear ice plates break like the Crucible's, the packed snow (the centre,
  under cover, the plinths, the doorway approaches) doesn't. A hole is open water with floes in it: no damage, but **25% slower** while
  standing in it (`DestructibleFloor.SpeedMultiplierAt`, read by `MovementSim` on the server and the owner alike). It freezes over again
  20s later. Every casket-launching slam above cracks the ice where it lands (`CasketField.Slam`/`Cone`/`Sweep` call
  `DestructibleFloor.Crack`), so do Sinking Sands and Gravity Well, and so does a casket smashing into the wall.
- Testing offline: **Anathema > Arenas > Rebuild Hoarfrost Training (Bullgryn / Khorne Berserker)** builds `Arena_Hoarfrost.unity` with the
  usual dummies.
