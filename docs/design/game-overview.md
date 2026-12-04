# Tinboots game overview

Tinboots is a multiplayer action game about a crew of wasteland miners fighting over terrain they can reshape. A player can hold the high ground with a weapon, dig a tunnel beneath a defended position, or build a bridge that either side can use. A plane dropping a weapon crate by parachute gives everyone a reason to move.

## Map scale and camera

Maps span multiple screen widths and heights. Each player's camera follows their character horizontally and vertically. A player can build upward from a ledge, climb or grapple to a higher route, then descend into shafts and dig beneath the surface. A single encounter occupies one part of the map.

The [early gameplay sketches](../../art/concepts/gameplay-sketches/) explore how a grapnel duel, a tunnel ambush, a bridge defense, and a supply drop might feel. Treat their framing, terrain proportions, HUD, and rendering as visual inspiration. Final presentation remains open.

## First playable

Start with two players on one map. Multiplayer gives the physics an immediate test: each player supplies an opponent, a moving target, and a reason to try another route. A scripted campaign can wait.

A proposed first encounter puts a gap between two ledges. One player takes position on a ledge. The other jumps and uses the grapnel to cross. Give both a weapon and let them trade places and try again. Watch whether they can aim while moving, predict where a landing or hit will carry them, and agree on what happened on both screens. Once that feels good, introduce digging and bridge building at the same gap. See whether players discover a new route or expose themselves by changing the terrain.

## Matches

A player can create a match for others to join or join an official server. The full game supports multiple maps.

| Mode | Rules |
| --- | --- |
| Deathmatch | Every player fights for themselves. Track individual frags. |
| Team deathmatch | Players join opposing teams. The match has a friendly-fire on/off option. Track frags for the team contest. |

Players shoot, jump, climb, grapple, dig tunnels, harvest resources, and build bridges or structures to protect a position. Players can find weapon boxes on the map. Air-dropped boxes descend visibly by parachute so rivals can contest the landing site.

## Controls

| Input | Action |
| --- | --- |
| Mouse movement | Position the crosshair and aim the equipped weapon or tool. |
| Keyboard | Move left, right, up, and down as the terrain and current action allow. Jump with a separate key. |
| Mouse wheel | Cycle through weapons and tools, including digging and building tools. |
| Gamepad | Support the same movement, aiming, combat, and tool actions. Exact bindings remain open. |

## Visual direction and movement

Use the [crew poster](../../art/posters/tinboots-crew.png) as the character reference. The compact courier, broad gunner, and lanky pilot share dark oval eyes, expressive brows, and worn mining gear. Push silhouettes further in motion: limbs trail in a skid, a face stretches on impact, and eyes can pop wide for a startled beat.

Layer slightly uneven hand-inked cel animation over chunky pixels and sunlit gouache scenery. Amber light, a soft vignette, fine grain, and occasional film dust suggest an old living-room television. Test those effects during a firefight: the crosshair, ledge edges, and falling crate should remain easy to pick out.

Build comedy into the physics. A fighter skids on their heels, body-checks a rival into a wall, or sails awkwardly across a gap. Give heavy actions a readable windup, a quick smear at release, and a follow-through that sells the weight. A blast can leave a soot silhouette with two blinking eyes before the fighter scrambles away.

## Ideas to playtest

- **Cartoon arsenal.** Alongside the bazooka and climbing grapnel, try a puck that ricochets off destructible walls, a mallet that sends a rival flying like a slapshot, and a spring-loaded boxing glove.
- **Rescue and persona swaps.** Explore whether freeing a trapped teammate could switch the rescuer into a different fighting persona. Try original Tinboots designs around a vintage hockey bruiser, a circus strongman, or a lanky blaster specialist. The trigger, abilities, and fit with team play need testing.
- **Sound and music.** Pair heavy guitar riffs with bouncing funk bass and jazz brass. Try a referee whistle if sudden death is adopted, and a short brass sting when a chain reaction catches several fighters.

## Decisions to make in playtests

Set respawn timing, frag limits, match duration, and how team kills affect scoring. Test which terrain can be destroyed, how fast players can dig or build during a fight, and what resources a defensive structure costs. Use the first map to settle those rules before designing a rotation of maps around them.
