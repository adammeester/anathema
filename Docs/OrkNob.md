# Ork Nob (design draft)

Ork damage bruiser. The Bullgryn is the roster's full tank (blocks, walls, peel, a long-range hook, 260 HP); the Nob is
the damage-oriented frontliner: less health, more damage, and he stays alive by *hitting* things. A Nob who connects
shrugs off what's coming back at him; a Nob who gets kited is a 225 HP body with one counter every 8s. His chained klaw is a
shorter hook than the Bullgryn's (6 m against 9 m) that pulls an enemy into a Choppa follow-up rather than peeling for allies.

**Look:** a hulking Ork Nob (`Art/ork_nob.py`, ~2.6 m, hunched so he reads shorter than the Bullgryn): green hide,
red eyes over a bolted-on iron jaw full of steel teef, scrap-plate 'eavy armour over a leather jerkin with red-painted
glyph plates, a fan of trophy spikes on his back (skulls, a banner rag, and a Space Marine helmet skewered on the tall
middle spike), a jagged big choppa in his right hand and a huge blue-black power klaw on his left arm (two hooked
talons over a short jaw, checks, a hydraulic ram on top) with a kombi-gun (twin shoota
barrels over a fat burna/rokkit tube) bolted to its outer side; all three RMB guns fire from it. Faction emblem: an Ork glyph skull (`Emblem.OrkGlyph` in `HudArt`).

**Stats:** 225 HP, 5.0 move speed.

## Passive: 'Ard as Nails

- 20% of all damage he takes is **deferred**: it goes into a Pain pool instead of his health and ticks out evenly over
  3s (each new hit restarts the 3s for the whole pool).
- He **shakes off** Pain equal to 60% of the damage he deals with any ability (shaken-off Pain is never taken). Hitting
  is his sustain; the only healing in the kit is on the swings that follow a charged Krump.
- Shown as a pulsing dark-red bar just above his health bar (full at 25% of his max health), so enemies can see what he's carrying.
- Counterplay: focus him while he can't reach anyone (kite, peel, CC) and the pool lands in full.
- Not a heal: it doesn't touch the global healable-health cap or decay. No on-kill triggers anywhere in the kit.
- Server-authoritative; the pool is replicated as one float.

## Kit

| Slot | Ability | Spec |
| --- | --- | --- |
| LMB | Big Choppa | Cleaves: 14 damage, 2.6 m, 110°, 0.15s wind-up, 0.75s cadence, 6 energy per hit. The choppa charges by itself over 8s, swinging or not (like Ruh Kaan's Defiled Blade); the blade glows green on every screen when full, and the next swing is a **Krump**: overhead, 0.3s wind-up, 28 damage, 2.9 m, 90°, **1s silence**, 10 energy per hit; it heals nothing itself. What it hits is **Krumped** for 2.5s: his following Big Choppa hits on them deal +2 damage and heal him 6, once per swing; only his own screen shows the mark. The charge can be held for as long as he likes, so Klaw Grab into Krump is his main combo; no shove, so it doesn't knock the catch away. Landing it (or having it countered) spends the charge; hitting nobody keeps half; interrupted in the wind-up keeps it all. Each round starts empty. |
| RMB | Kustom Shoota | 1.0s channel, moving at 60% speed: 12 bullets fanned at random inside a 20° cone, 12 m, 3 damage each (36 if all land, which only happens up close). Shows the cone on the ground while firing. 2 energy per bullet. 5s cooldown. His poke: real damage at mid range, but inaccurate, so a ranger who keeps spacing takes a fraction of it. |
| Space | 'It Me! | His counter. Arms wide, planted, for 1.2s: the first hit he takes is negated (with its stun or slow; area damage and damage over time still get through, like every counter). It pays out: the choppa is charged at once, his gun is off cooldown (whichever he carries), 10 energy, and an attacker within 4 m is stopped dead, easing back to full speed over 1.5s, so the Krump can reach them. Catching nothing gives nothing. 8s cooldown (the other counters have 4s) because each catch is worth a silence; the same as Ruh Kaan's Consume. |
| Q | Klaw Grab | 0.2s wind-up, then he fires the power klaw out on its chain along his aim: 6 m, 26 m/s, passes through allies, stopped by walls. The first enemy it closes on takes 10 damage and is reeled in to 1.6 m in front of him (18 m/s) and snared: a 70% slow from the moment it lands, easing off over the reel and 1.2s after (about half-slowed on arrival), so he gets a Choppa follow-up but they can still act (like Ruh Kaan's pull, no stun). He can walk throughout, wind-up included, but can't use other abilities while the klaw is out. A miss puts it on half cooldown. 10s cooldown. **EX Klaw Krush** (35 energy, refunded on a miss): no snare; stunned through the reel and a 1s hold after it, then 30 damage. |
| E | Stikkbomb | 0.25s wind-up, lobbed to a point 3-10 m away (0.7s flight, arcs over walls), 2.4 m blast: 18 damage and a 1 m shove outward. 7s cooldown. 6 energy per hit. **EX Stikkbomb Bundle** (30 energy): three bombs in a short line along his aim, 0.2s apart, 14 each. |
| R | 'Ere We Go! | No wind-up. Sprint for 1.5s at +70% move speed, steering as normal. The first enemy he runs into is **bowled**: 12 damage, knocked 2 m to the side he hit them on, 0.3s stun; one bowl per sprint. Slows and roots still apply. Not a leap, so no invulnerability. 9s cooldown, his only mobility. |
| F | WAAAGH! | Full energy bar. 0.5s roar (unstoppable, planted). For 5s: Big Choppa swings 30% faster and every second swing is a free Krump (22 damage, no silence or heal, the charge is kept), he shakes off Pain at 100% of the damage he deals, +20% move speed. |

## Against each role

- **Rangers:** his only gap-closer is a 9s sprint with no invulnerability, and his only answer to
  projectiles is a counter that eats one of them (and gives him the Shoota back). Bait it out. The Shoota and Stikkbomb punish standing still at mid range; good spacing beats both.
- **Melee:** he out-trades melee in long, even exchanges (that's the point), so burst him between combos and
  don't swing into his raised arms.
- **Supports:** the Pain pool is visible; peel him and he takes it all.

## Not built yet

- Nothing planned beyond the talents (`NobUpgrade`; numbers in `Talents.md`). They include two guns that replace the Kustom
  Shoota on RMB, the Burna and the Rokkit Launcha. Both live in the `KustomShoota` component and its stats section. Big Choppa
  and the power klaw stay in every build.

## Build notes

- His first R was a taunt (Oi! Ova 'Ere!), dropped for the counter: peel is the Bullgryn's job. The Taunt status it used
  (a variant of Panicked that walks the victim toward the source) is still in the code, unused; if he turns out weak in
  team fights, a taunt at the end of an EX 'Ere We Go! is the first thing to try.
- The Pain pool is resolved where his damage is (server online), and replicated to every screen through `NetPlayer`.
