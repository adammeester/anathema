# Ork Nob (design draft)

Ork damage bruiser. The Bullgryn is the roster's full tank (blocks, walls, peel, a long-range hook, 260 HP); the Nob is
the damage-oriented frontliner: less health, more damage, and he stays alive by *hitting* things. A Nob who connects
shrugs off what's coming back at him; a Nob who gets kited is a 225 HP body with no block. His chained klaw is a
shorter hook than the Bullgryn's (6 m against 9 m) that pulls an enemy into a Choppa follow-up rather than peeling for allies.

**Look:** a hulking Ork Nob (`Art/ork_nob.py`, ~2.6 m, hunched so he reads shorter than the Bullgryn): green hide,
red eyes over a bolted-on iron jaw full of steel teef, scrap-plate 'eavy armour over a leather jerkin with red-painted
glyph plates, a fan of trophy spikes on his back (skulls, a banner rag, and a Space Marine helmet skewered on the tall
middle spike), a jagged big choppa in his right hand and a power klaw on his left arm with the kustom shoota strapped
on top. Faction emblem: an Ork glyph skull (`Emblem.OrkGlyph` in `HudArt`).

**Stats:** 225 HP, 5.0 move speed.

## Passive: 'Ard as Nails

- 20% of all damage he takes is **deferred**: it goes into a Pain pool instead of his health and ticks out evenly over
  3s (each new hit restarts the 3s for the whole pool).
- He **shakes off** Pain equal to 60% of the damage he deals with any ability (shaken-off Pain is never taken). Hitting
  is his sustain: there's no lifesteal and no healing anywhere in the kit.
- Shown as a pulsing dark-red bar just above his health bar (full at 25% of his max health), so enemies can see what he's carrying.
- Counterplay: focus him while he can't reach anyone (kite, peel, CC) and the pool lands in full.
- Not a heal: it doesn't touch the global healable-health cap or decay. No on-kill triggers anywhere in the kit.
- Server-authoritative; the pool is replicated as one float.

## Kit

| Slot | Ability | Spec |
| --- | --- | --- |
| LMB | Big Choppa | 3-hit chain. Hits 1-2: 13 damage, 2.6 m, 110°, 0.15s wind-up, 0.75s cadence. Hit 3, **Krump**: overhead, 0.3s wind-up, 22 damage, 2.9 m, 90°, 1.2 m shove. The chain resets after 1.2s without swinging. 6 energy per hit (Krump 10). |
| RMB | Kustom Shoota | 1.0s channel, moving at 60% speed: 12 bullets fanned at random inside a 20° cone, 12 m, 3 damage each (36 if all land, which only happens up close). Shows the cone on the ground while firing. 2 energy per bullet. 5s cooldown. His poke: real damage at mid range, but inaccurate, so a ranger who keeps spacing takes a fraction of it. |
| Space | 'Ere We Go! | No wind-up. Sprint for 1.5s at +70% move speed, steering as normal. The first enemy he runs into is **bowled**: 12 damage, knocked 2 m to the side he hit them on, 0.3s stun; one bowl per sprint. Slows and roots still apply. Not a leap, so no invulnerability. 9s cooldown, his only mobility. |
| Q | Klaw Grab | 0.2s wind-up, then he fires the power klaw out on its chain along his aim: 6 m, 26 m/s, passes through allies, stopped by walls. The first enemy it closes on takes 10 damage and is reeled in to 1.6 m in front of him (18 m/s) and snared: a 70% slow from the moment it lands, easing off over the reel and 1.2s after (about half-slowed on arrival), so he gets a Choppa follow-up but they can still act (like Ruh Kaan's pull, no stun). He's planted (and can't use other abilities) only while the klaw is out. A miss puts it on half cooldown. 10s cooldown. **EX Klaw Krush** (35 energy, refunded on a miss): no snare; stunned through the reel and a 1s hold after it, then 30 damage. |
| E | Stikkbomb | 0.25s wind-up, lobbed to a point 3-10 m away (0.7s flight, arcs over walls), 2.4 m blast: 18 damage and a 1 m shove outward. 7s cooldown. 6 energy per hit. **EX Stikkbomb Bundle** (30 energy): three bombs in a short line along his aim, 0.2s apart, 14 each. |
| R | Oi! Ova 'Ere! | 0.3s wind-up with a ground ring. Every enemy within 4 m is **Taunted** for 0.9s (they walk toward him and can't cast abilities; a new status built like `Panicked` with the direction inverted) and takes 15% more damage from him for 2.5s. 12s cooldown. Peel that sets up his damage, not damage reduction. |
| F | WAAAGH! | Full energy bar. 0.5s roar (unstoppable, planted). For 5s: Big Choppa swings 30% faster and every second swing is a Krump, he shakes off Pain at 100% of the damage he deals, +20% move speed. |

## Against each role

- **Rangers:** his only gap-closer is a 9s sprint with no invulnerability, and nothing in his kit blocks or reflects
  projectiles. The Shoota and Stikkbomb punish standing still at mid range; good spacing beats both.
- **Melee:** he out-trades melee in long, even exchanges (that's the point), so burst him between combos and don't
  stand in the taunt.
- **Supports:** the Pain pool is visible; peel him and he takes it all.

## Not built yet

- Upgrades (`NobUpgrade`), once the base kit plays well: e.g. a power klaw armament (slow, heavy klaw swipes), a burna,
  and 'eavy armour.

## Build notes

- Taunt is a variant of the Panicked status (it walks the victim toward the source and stops 1.7 m short; hits don't
  break it). Other players' screens draw its "!" in panic yellow, since the replicated status can't tell the two apart.
- Oi! Ova 'Ere!'s exposure uses the Irradiated rider (+15% damage taken from every source); the shout does 4 damage so
  the hit (and its riders) lands.
- The Pain pool is resolved where his damage is (server online), and replicated to every screen through `NetPlayer`.
- No upgrade tree yet: the HUD and the between-rounds picks skip characters without one.
