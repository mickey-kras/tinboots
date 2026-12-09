# Environment art spec

What to draw so arenas look like the [gameplay sketches](../../art/concepts/gameplay-sketches/) and the [arena encounters](../../art/concepts/gameplay-sketches/arena-encounters/), in the comic style of the [approved character concepts](../../art/concepts/characters/courier/comic-concept.png): bold ink contours, flat cel colour, halftone shading, warm lamp light.

The game already draws terrain, a back wall and a cave backdrop in code as placeholders. Each item below replaces one of them, or adds something the code can't make on its own.

## Format

| Item | Requirement |
| --- | --- |
| Scale | 512 px = 1.75 m, the same as the characters (about 293 px per metre). |
| Files | Layered `.psd` in `art/production/environment/`. One layer per piece, named as in the lists below. |
| Background | Transparent, except for the backdrop layers. |
| Line | The same ink weight as the characters. |
| Light | Warm amber from lamps. Leave cast shadows out; the game adds them. |
| Tiling | Anything marked "tileable" must repeat seamlessly in the directions given. |

## 1. Terrain materials

The ground is simulated in 6 cm cells and drawn by a shader. Each material needs a fill texture that the shader cuts to shape.

| Layer | Size | Notes |
| --- | --- | --- |
| `dirt` | 1024 × 1024, tileable both ways | Warm orange-brown strata on a slant, pebbles, roots. The most common material. |
| `clay` | 1024 × 1024, tileable | Brick red, smoother. |
| `rock` | 1024 × 1024, tileable | Slate grey with inked cracks. |
| `concrete` | 1024 × 1024, tileable | Pale poured concrete with a seam every metre (293 px). |
| `bedrock` | 1024 × 1024, tileable | Deep blue-grey, the unbreakable layer. |
| `back_wall` | 1024 × 1024, tileable | The dark earth behind dug tunnels. Dimmer and less detailed than the solid ground. |
| `crust_top` | 1024 × 96, tileable horizontally | The lit rim along surfaces that face up: grass, roots, autumn leaves. |
| `ore_*` | One sprite each | Gold nuggets and blue crystals set into the ground, as in the sketches. |

## 2. Backdrop

Three parallax layers behind the arena, each 4096 px wide and tileable horizontally:

| Layer | Content |
| --- | --- |
| `backdrop_far` | Misty blue-teal cave depths, distant scaffolds and bridges, tiny lit windows, waterfalls. |
| `backdrop_mid` | Rock pillars, timber trestles, a water wheel, a train on a viaduct. |
| `backdrop_near` | Dark silhouettes of rock and hanging roots, with a few lamps. |

Later, for maps open to the sky: `sky_surface` (sky, hills, the mine tower).

## 3. Props

Static decoration placed by the map. Draw each as a separate layer.

`timber_frame` (mine support, 2.5 m tall), `beam_horizontal` (tileable), `ladder` (tileable vertically), `rail` (tileable), `rail_sleeper`, `mine_cart` and `mine_cart_ore`, `lamp_hanging` plus a separate `lamp_glow` layer, `lantern_post`, `crate`, `barrel`, `sandbags`, `pipe_straight`, `pipe_bend`, `pipe_valve`, `banner`, `water_wheel`, `plank_bridge` (tileable).

## 4. Breakable structures

These break into pieces with physics, so draw every piece as its own layer, with the assembled structure as a reference layer.

| Structure | Pieces |
| --- | --- |
| Tree | `trunk_base`, `trunk_middle`, `trunk_top`, `crown`, 3 to 4 `branch_*`, 4 `splinter_*`, `stump`. |
| Miner's shack | `wall_left`, `wall_right`, `wall_back`, `roof_left`, `roof_right`, `beam_*`, `door`, `window`, 6 `plank_*` for debris. |
| Watchtower (from the sketches) | `leg_*`, `platform`, `rail_*`, `roof`, `ladder`. |

## 5. Items and pickups

| Layer | Notes |
| --- | --- |
| `pistol` | The pistol currently borrows the carbine drawing. |
| `dynamite` | One stick, about 25 cm, with a fuse. |
| `ammo_crate` | Closed, broken open, and 4 `crate_shard_*`. |
| `parachute_crate` | Crate under a canopy, plus `parachute_torn`. |
| `pickup_glow` | A soft marker behind items that can be picked up. |

## 6. Effects

Each effect is a few frames, drawn on a square canvas:

| Layer | Frames |
| --- | --- |
| `explosion_*` | 6: flash, fireball, fireball, smoke, smoke, wisps. |
| `smoke_puff_*` | 3 |
| `dust_puff_*` | 3, for landings and skids. |
| `debris_dirt_*`, `debris_rock_*`, `debris_concrete_*`, `debris_wood_*` | 4 chunks each. |
| `spark_*` | 3 |
| `splash_*` | 4, for water. |
| `blood_drop`, `blood_splat_*` | 1 drop and 4 splats, red. Also green and blue versions, plus soot versions for players who turn blood off. |

## 7. Water

| Layer | Notes |
| --- | --- |
| `water_surface` | Tileable horizontally, with foam and highlights. |
| `water_body` | Tileable. Semi-transparent teal, as in the flood sketch. |
| `water_foam_*` | 3 frames. |

## What I'd draw first

1. `dirt`, `back_wall`, `crust_top` and `rock`. These cover most of the screen.
2. The three backdrop layers.
3. `timber_frame`, `lamp_hanging` with `lamp_glow`, `ladder`, `mine_cart`. One small set already makes tunnels read like the sketches.
4. `pistol`, `dynamite` and the `explosion_*` frames.

The breakable tree and shack can wait until structure physics lands.
