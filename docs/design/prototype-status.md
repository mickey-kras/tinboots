# Prototype status

What the networked prototype does today, where it departs from the [game overview](game-overview.md), and what is still open. Everything is server-authoritative; clients draw what the server says. Placeholder art is marked.

## Built

| Area | Behaviour |
| --- | --- |
| Terrain | 128 × 64 m map in 6.25 cm cells (dirt, clay, rock, concrete, bedrock). Rolling land, caves, tunnels, a floating island and flat building pads. Deterministic ops replayed on every machine. |
| Weapons | Pistol (start), carbine, scattergun, surveyor rifle; pickaxe, dynamite, concrete blocks, grapnel. Real muzzle velocities, drop, recoil patterns, spread from movement, penetration, ricochet, bullet-sized holes by material. |
| Pickups | Ten fixed gun spawns, 25 s respawn. Spawn kit: loaded pistol, pickaxe, 3 dynamite, 4 concrete. An empty gun is discarded. |
| Supply drops | A plane drops a parachute crate every 40–70 s. Shoot the canopy: it falls and breaks. Break it in the air: loose ammo spills. *Placeholder drawings.* |
| Blood | Red, green, blue or soot. Drops fly, stain cells, and drip off when the ground is removed. Tints water. |
| Water | 12.5 cm cell grid stepped by the server. A lake and sealed caves at start; blasts, digs and concrete release or displace it. Wading slows, boots sink, 8 s of breath then drowning. Rounds stop within 1–2 m. |
| Structures | Trees (stump, base, upper trunk) and shacks (floor, two walls, two roofs) from the production art. Pieces wear down, drop what they held up, fall when the ground is dug out, and crush miners. |
| Bodies | Eliminated miners become ragdolls. A miner killed on the rope hangs and swings when shot. Shots and blasts push bodies and sever limbs. |
| Falls | Above 36 m/s (about a 22 m drop) a miner streaks like a meteor and dies on landing in a splatter. Anyone under them dies; anyone within 3.5 m is hurt and thrown. Water, rope and ledges catch a fall. |
| Matches | Deathmatch and team deathmatch, friendly-fire option, time and frag limits, sudden death, results, lobby, menu. |

## Departures from the overview

- **Water is a cell grid, not particles.** The server steps cells and sends changes, so the water level and drownings match on every screen. Drawn as a smooth surface; splash particles on entry.
- **Corpses are local.** Each machine simulates its own from the moment of death. Nothing about them affects play.
- **Structures are solid only where noted.** Roofs are platforms; walls and standing trunks catch rounds but miners walk through them.
- **Pistol is everyone's starting gun.** Per-character kits (surveyor rifle, riveter scattergun) come with the character balance pass.

## Open

- Gamepad bindings.
- Server totals and player records across matches.
- Per-character starting kits and balance.
- Rope catching on structures; pulling another player.
- Muzzle and shot effects underwater; flamethrower rule.
- Dynamite chain reactions and a structure blast radius check for cover.
- Splinter and plank debris from the art, tuning of hit points and masses by playtest.
- Map editor, story mode and mods (later priorities).

## Tuning values to playtest

Fatal fall 36 m/s · breath 8 s · gun respawn 25 s · crate gap 40–70 s · tree base 120 hp, upper trunk 200 hp · shack walls 260 hp, roofs 160 hp · crush damage 0.3 × mass × speed, capped at 200.
