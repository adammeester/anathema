# Siege monster animation

Siege assigns a cosmetic model by enemy kind, elite flag and spawn ID. Clients receive these values already.
The model does not choose an attack, change collision or add a second enemy on death. The server runs the
same brain and hit detection with no mesh or animation clips loaded on a dedicated instance.

| Combat role | Models |
| --- | --- |
| Swarmer | Cinder Knives, Tollguard, Coalreaver, Briarling, Cindermaw, Pitweaver |
| Marksman | Rotshot, Frost Wick, Riftbloom, Spinebile, Veilskate, Rotwarden, Winter Oracle, Night Sail, Bile Crown, Bloom Regent |
| Brute | Undertow, Goreplough, Rimehart |
| Elite brute | Tidecrusher, Knife Saint, Toll Bastion, Broodspire, Ashfang |
| Breaker | Iron Abbot |
| Herald | Veil Mother |
| Tyrant | Furnace King |

## Timing and ownership

- `SiegeMonsterVisuals` loads each Generic FBX and its four embedded clips once. The rig under `Body` owns no collider.
- `SiegeMonsterAnimator` advances Move by ground distance. Flying models use a timed wing cycle. Root motion is disabled.
- The primary hazard owns the Attack pose. Its warning runs to frame 16 of 30 on Ashen Choir rigs and 17 of 30
  on the other rigs. The animator holds contact until that hazard lands. The hazard still decides when to deal
  damage, fire a projectile and begin recovery. Additional boss warnings have no visual owner on replicas.
- Canceling a hazard cancels only its own swing. Stagger and disabled poses affect only the visible rig.
- Death immediately removes the gameplay object as before. The detached body plays Death for 18 frames at 24 fps
  and then destroys itself. No health, rewards, collision or targeting remain on the detached visual.

## New Death clips

The following previews show the reimported Blender FBXs. The original Idle, Move and Attack clips remain in the files.

### Wild Hunt

From top to bottom, Cindermaw, Goreplough, Pitweaver, Rimehart, Spinebile and Veilskate.

![Wild Hunt death poses](SiegeMonsterPreviews/WildHunt.png)

### Ashen Choir

From top to bottom, Cinder Knives, Frost Wick, Iron Abbot, Rotshot, Tollguard and Veil Mother.

![Ashen Choir death poses](SiegeMonsterPreviews/AshenChoir.png)

## Regeneration

Use Blender 5.2 with the original pack's Blender folder. The scripts in `Art/Siege` take a source folder
and a separate output directory. Run each against its matching pack. The original source files are left intact.

```sh
blender -b --factory-startup --disable-autoexec --python-exit-code 1 -P Art/Siege/wild_hunt_deaths.py -- WildHuntUnity/Blender output
blender -b --factory-startup --disable-autoexec --python-exit-code 1 -P Art/Siege/ashen_choir_deaths.py -- AshenChoirUnity/Blender output
```

Copy the new FBXs into `Assets/Resources/Siege/Monsters` while preserving their Unity metadata. Run
`SiegeMonsterRosterTests` and `SiegeMonsterAnimationTests` in PlayMode to check clip binding and playback.
