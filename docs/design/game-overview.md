# Tinboots game overview

Tinboots is a fast 2D arena slasher-shooter where cartoon miners fight over ground they can reshape. Grapple up a shaft, tunnel beneath a defended position, or build a bridge your rival can use against you. Every miner starts on equal footing. Aim, momentum, and what you do to the map decide the fight.

## Vision and core pillars

- **Player skill.** Every miner shares baseline health, speed, and weapon handling. Players master aiming, movement, melee timing, and material response through practice. Special and heavy weapons are contested during a match. Progression grants no competitive stats.
- **Terrain as a defense.** Under fire, a miner can grapple sharply upward, dig down out of sight, or place a concrete box that intercepts direct fire. All three actions must begin quickly enough to matter during an arena firefight. An opponent can shoot through penetrable material or dig through it. A defensive move should buy time and leave room for a response.
- **Arena speed.** Fast traversal, immediate respawns, and fluid switches between melee and shooting keep players involved. The side view makes a grapple overhead and a tunnel underfoot readable in the same encounter.
- **Grounded projectile behavior.** Travel time, drop, recoil, penetration, and ricochet give materials and cover distinct behavior. For the machine gun, a deliberate single shot is more precise than a sustained burst. In the surreal cartoon world, impacts should still communicate whether a round stopped, passed through, or ricocheted.
- **Warm-lamp slapstick.** Hand-inked miners move with exaggerated anticipation and follow-through. Players can choose red, green, or blue cartoon blood, or sparks and soot.

The pace is Worms played in real time at Quake III Arena speed, with Doom 2D's side-on action. Worms is the reference for terrain maps, the swinging rope, and the cartoon arsenal. Quake III Arena sets the deathmatch pace: instant respawns and weapon spawns. Mine Bombers shows how excavating terrain changes a multiplayer encounter. Noita is the reference for destruction and simulation: terrain, liquids, and blood that react to everything. Counter-Strike sets the weapon handling and material response. Broforce informs the over-the-top action atmosphere.

The world, the characters' bodies, and the jokes can be wildly surreal. Shooting, blood, liquids, and objects behave realistically. The contrast should make players laugh.

## Development priorities

1. Establish free-for-all deathmatch and team deathmatch. Team hosts can enable or disable friendly fire. Build every mechanic networked from the start, and playtest with stream viewers before moving on.
2. Once multiplayer is fun, introduce a map editor so players can design arenas for the original game.
3. Develop story mode for solo play and drop-in/drop-out multiplayer co-op.
4. Explore additional customization and mods that run in Tinboots. Skins and creator-authored game modes are candidates. Their scope and access requirements remain open.

## Map scale and camera

Maps span multiple screen widths and heights. Each player's camera follows their character horizontally and vertically. A player can build upward from a ledge, climb or grapple to a higher route, then descend into shafts and dig beneath the surface. A single encounter occupies one part of the map.

The [XL map concept](../../art/concepts/gameplay-sketches/xl-map-concept.png) shows the full arena in cross-section, from the surface lake and scaffold to the pump house, ore tipper, and flooded lower tunnels.

The [early gameplay sketches](../../art/concepts/gameplay-sketches/) explore how a grapnel duel, a tunnel ambush, a bridge defense, and a supply drop might feel. Treat their framing, terrain proportions, HUD, and rendering as visual inspiration. Final presentation remains open.

The arena encounter sketches explore four decisions during a match:

- [Supply interception](../../art/concepts/gameplay-sketches/arena-encounters/supply-interception.png) — Intercept loose ammunition before it lands.
- [Borrowed bridge](../../art/concepts/gameplay-sketches/arena-encounters/borrowed-bridge.png) — Cross a bridge built by the opposing team or dig a second route.
- [Blocked passage](../../art/concepts/gameplay-sketches/arena-encounters/blocked-passage.png) — Use a concrete block to buy time to reach a shotgun pickup.
- [Flood breach](../../art/concepts/gameplay-sketches/arena-encounters/flood-breach.png) — Grapple to a dry ledge as water rises in the lower passage.

### Boundaries, water, and extreme falls

Each map defines its floor and side edges. Solid boundaries are invisible, unbreakable limits, so no frame is drawn around the map. Open edges can drop miners into water where they drown. These limits keep digging and sideways travel finite, even when a miner has a terrain-breaking superweapon.

On floodable maps, water starts flowing when terrain destruction connects a body of water to an open passage. Digging, a bomb blast, or another change to the terrain can open that connection. Water rises gradually, giving miners time to abandon a low tunnel and climb. Heavy boots keep miners on the bottom. With ground underfoot, they can wade, slowing as depth increases. Losing footing over bottomless water is deadly. Once the miner’s head goes underwater, a short breath reserve gives them time to reach air before drowning. Tune its duration in playtests. Prototype submerged muzzle effects, underwater shot sounds, and whether a flamethrower should function underwater. Playtest whether a miner below the breach has time to spot an escape route before it floods.

Ordinary falls deal no landing damage. During an exceptionally long fall the miner streaks downward like a meteor. On landing, the miner is eliminated in a cartoon splatter. With blood effects enabled, the impact leaves cartoon remains and persistent stains on nearby surfaces. A direct hit also eliminates the miner they land on. A near miss deals nonlethal damage to nearby miners. Tune the fall threshold and impact radius during playtests.

Visual idea to playtest: floodwater washes stains from newly submerged surfaces. The color disperses locally over a short, visible interval. Heavier staining produces a stronger tint at that elevation. Respect the player's chosen blood color, and use the sparks-and-soot presentation when blood is disabled. The visual setting leaves damage and flooding rules unchanged.

## Simulation and destruction

Terrain works like a Worms map that reacts like Noita. Each fine terrain cell holds a material, such as dirt, rock, concrete, or indestructible bedrock. Collision follows the cells as they change.

- **Bullet impacts.** A round removes a bullet-sized hole, never a block. Dirt gives way quickly. Concrete chips slowly. Bedrock only scars. Every impact leaves a visible mark, and a ricochet leaves a scrape.
- **Weapons.** Handling matches Counter-Strike: an accurate first shot, recoil that climbs with sustained fire, and lower accuracy while moving. Rounds have travel time and slight drop. They penetrate thin material and ricochet at shallow angles.
- **Liquids.** Water is simulated as small particles that flow, splash, and fill dug spaces. Blood that reaches water tints the water it touches red.
- **Blood.** Drops fly as particles and stick as stains to the surface they hit. When the terrain under a stain is destroyed, the stain falls with it or drips away. Blood never hangs in the air.
- **Structures.** Trees, houses, and other buildings are physical objects, not terrain cells. They break into realistic pieces. A minigun burst at the base of a tree fells it. A building loses walls, and its roof comes down. Anything heavy that falls on a miner crushes them.
- **Bodies.** An eliminated miner becomes a ragdoll. A miner killed while hanging from a grapnel stays on the rope and swings like a pendulum when shot, until another weapon destroys the body or cuts it down. Shots can sever limbs.

Every outcome that affects play, such as terrain changes, falling structures, water level, and eliminations, must match on every player's screen. Purely visual debris can differ.

## First playable

Start with two players on one map. Multiplayer gives the physics an immediate test: each player supplies an opponent, a moving target, and a reason to try another route. A scripted campaign can wait.

A proposed first encounter puts a gap between two ledges. One player takes position on a ledge. The other jumps and uses the grapnel to cross. Give both a weapon and let them trade places and try again. Watch whether they can aim while moving, predict where a landing or hit will carry them, and agree on what happened on both screens. Once that feels good, repeat the encounter under pressure. Have the exposed player try each defense against the same attack: grapple upward, dig down, then place a concrete box. After each exchange, ask the pursuer what they saw and whether they chose to shoot through the material, break the obstacle, or go around it. Check that the defender gained time and the pursuer could still recognize and act on the change at full speed.

### Playtest: the blocked passage

Start the defender just after their gun runs dry, with a few building blocks left. Give the pursuer ammunition and leave demolition gear out of their kit. Place a respawning shotgun beyond a narrow passage. The defender seals the passage with concrete and runs for the pickup. The two miners can still see each other across the opening above the block, but the pursuer must take the longer route. Swap roles and repeat with a demolition pickup available. Does each player recognize how their remaining supplies change the chase? Can the defender reach the shotgun, pick it up, and turn back into the fight while the pursuer is still close?

## Matches

A player can create a match for others to join or join an official server. The full game supports multiple maps.

| Mode | Rules |
| --- | --- |
| Deathmatch | Every player fights for themselves. Track individual frags. |
| Team deathmatch | Players join opposing teams. The match has a friendly-fire on/off option. Track frags for the team contest. |

Players shoot, jump, climb, grapple, dig tunnels, harvest resources, and build bridges or structures to protect a position. Some terrain breaks readily. Some interior terrain can be breached only by a designated high-destruction weapon. Indestructible map boundaries withstand even those weapons. A placed concrete block resists ordinary gunfire and can close a passage to a miner who lacks a suitable demolition item, such as the in-game dynamite pickup.

### Match end, rotation, and statistics

Hosts choose a time limit, a frag limit, or both. The first enabled limit reached ends the match. In free-for-all, compare individual scores. In team deathmatch, compare team scores. If time expires with a tie for first, continue until a player or team takes the lead.

Show the match scoreboard with player frags and deaths, grouped by team in team play. Then advance to the next map in the host’s ordered rotation so players can stay on the server for successive matches.

Keep three views of results: the completed match, server totals for all time or a selected period, and each player’s record across matches. The player record includes matches played, frags, and deaths. These records confer no gameplay advantages.

### Spawn and resupply

Every miner spawns ready to fight with a loaded basic firearm, a small supply of building or utility items, a permanent pickaxe, and a permanent grapnel. The starting firearm and supplies depend on the chosen character. The pickaxe digs and doubles as the ammo-free melee fallback: its swing must reach the opponent. Each character can carry a distinct-looking tool with equivalent melee performance. A faster digging tool is a candidate map pickup. Ammo and building blocks can run out independently, and a miner can be low on armor while still carrying useful tools. After elimination, the miner respawns immediately with their character’s starting kit. Prefer spawn points far from other active players where the map allows.

When a firearm exhausts its ammunition, discard it. Compatible ammo pickups can replenish a carried gun before it runs dry. If no usable firearm remains, return to the pickaxe. Each weapon pickup respawns at a fixed, learnable point with the same gun. A rival can wait at a known shotgun spawn, so maps need enough alternative pickups to get a miner who has exhausted all firearms back into the fight quickly. Proposed ammo drop: a plane releases a parachute crate. An intact landing leaves a box players must break open. Shooting the canopy makes the crate fall and break on impact. Breaking the crate in flight releases loose ammunition that players can intercept before it lands. Test the time from losing a gun to firing the next one. Whether the number of active pickup points should scale with player count remains open.

## Controls

| Input | Action |
| --- | --- |
| Mouse movement | Position the crosshair and aim the equipped weapon or tool. |
| Keyboard | A and D run. W jumps, and holding it keeps hopping on each landing. S crouches. On the rope, A and D swing, W reels in, and S pays out. |
| Mouse wheel | Cycle through weapons and tools, including digging and building tools. |
| Gamepad | Support the same movement, aiming, combat, and tool actions. Exact bindings remain open. |

The grapnel is a Worms-style swinging rope on the right mouse button. Holding the button fires the hook up to 16 m. The hook catches the first terrain it touches and holds while the button stays down. The rope wraps around corners and unwraps on the swing back. Letting go flings the miner with their momentum, and air control steers without braking the fling. If the terrain holding the hook is destroyed, the rope lets go. Pulling another player is a separate idea to test later.

## Characters

The courier, gunner, and pilot are the founding crew. Aim for about ten customizable character types, each with a recognizable base build and silhouette. Document each additional miner’s silhouette, personality, and animation cues here as the design develops. All ten should offer a fair opening fight, regardless of which face a player prefers. Share baseline stats and melee effectiveness; use silhouette, sound, and animation to express character. In free-for-all, each miner competes independently, including against members of their own crew. Every playable miner can pick up and use every gun. The jetpack is shared wearable gear. Any miner can equip it, and the Pilot’s base rig is drawn without it. A given gun has the same damage, accuracy, recoil, firing cadence, and reload timing in any miner’s hands. Character-specific voices, sounds, and animations must preserve those gameplay timings.

Balance the opening kits across all ten miners in free-for-all as well as across teams. For example, a slow, hard-hitting rifle and a rapid-fire gun can present different opportunities. Compare them across starting distances, missed shots, cover, and routes to the first pickup. Swap characters between players to distinguish a kit advantage from player skill.

Each crew fields a Courier, Gunner, Pilot, Surveyor, and Riveter. Opposing counterparts share starting kits and role cues. Faces, helmet details, voices, and crew emblems distinguish them.

The Surveyor stands upright with narrow shoulders, a flat-brim lamp hat, and a folded brass sight behind one shoulder. A flip-down lens punctuates the run animation. Try a slow-firing precision carbine as the starting weapon.

The Riveter wears a square leather apron, a raised face shield, and oversized gauntlets. Bent knees and a pocket of rattling bolts give the run a distinctive rhythm. Try a short-range scattergun and building material as the starting kit.

See the [character sheets and gameplay-scale lineup](../../art/concepts/characters/). The [character art spec](character-art-spec.md) lists the parts and drawings each miner needs for the game. The [environment art spec](environment-art-spec.md) and the [menu and interface art spec](menu-art-spec.md) list what the arenas and menus need.

## Visual direction and movement

Use the approved comic concepts as the production references for [Courier](../../art/concepts/characters/courier/comic-concept.png), [Gunner](../../art/concepts/characters/gunner/comic-concept.png), [Pilot](../../art/concepts/characters/pilot/comic-concept.png), [Viking](../../art/concepts/characters/viking/comic-concept.png), [Grunge](../../art/concepts/characters/grunge/comic-concept.png), [Kostin Powers](../../art/concepts/characters/kostin-powers/comic-concept.png). Match their proportions, bold ink contours, and ivory eyes with black oval pupils and expressive brows. The Courier is compact, the Gunner broad, and the Pilot lanky. Push silhouettes further in motion: limbs trail in a skid, a face stretches on impact, and eyes can pop wide for a startled beat.

Aim for a mid-1990s hand-drawn cartoon and comic look, in the spirit of that era's wild theatrical animation and its merchandise art, without Comix Zone's comic-panel framing. Tinboots is not pixel art: the simulation runs on fine cells, but terrain, liquids, and blood render with smooth, inked edges. Layer slightly uneven hand-inked cel animation over sunlit gouache scenery. Amber light, a soft vignette, fine grain, and occasional film dust suggest an old living-room television. Test those effects during a firefight: the crosshair, ledge edges, and falling crate should remain easy to pick out.

Build comedy into the physics. A fighter skids on their heels, body-checks a rival into a wall, or sails awkwardly across a gap. Give heavy actions a readable windup, a quick smear at release, and a follow-through that sells the weight. A blast can leave a soot silhouette with two blinking eyes before the fighter scrambles away.

## Ideas to playtest

- **Cartoon arsenal.** Alongside the bazooka and climbing grapnel, try a puck that ricochets off destructible walls, a mallet that sends a rival flying like a slapshot, and a spring-loaded boxing glove.
- **Rescue and persona swaps.** Explore whether freeing a trapped teammate could switch the rescuer into a different fighting persona. Try original Tinboots designs around a vintage hockey bruiser, a circus strongman, or a lanky blaster specialist. The trigger, abilities, and fit with team play need testing.
- **Sound and music.** Pair heavy guitar riffs with bouncing funk bass and jazz brass. Try a referee whistle if sudden death is adopted, and a short brass sting when a chain reaction catches several fighters.

## Decisions to make in playtests

Test how quickly players find a meaningful encounter after an immediate respawn. Test the transition to the pickaxe when the last firearm runs dry. Tune recommended time and frag limits, and decide how team kills affect scoring. Test which terrain can be destroyed, how fast players can dig or build during a fight, and what resources a defensive structure costs. Use the first map to settle those rules before designing a rotation of maps around them.
