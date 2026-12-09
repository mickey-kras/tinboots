# Character art spec

What to draw for each playable miner. Start with the founding crew: the [Courier](../../art/concepts/characters/courier/comic-concept.png), the [Gunner](../../art/concepts/characters/gunner/comic-concept.png), and the [Pilot](../../art/concepts/characters/pilot/comic-concept.png). Use the approved comic concepts for likeness, proportions, and eyes. Draw the jetpack separately as shared equipment that any miner can wear. The three miners’ compact, broad, and lanky builds test the rig on three body types.

## How the art becomes animation

Draw each miner as separate body parts, not as frame-by-frame sprite sheets. The game assembles the parts on a bone rig and animates them. Separate parts make these mechanics possible:

- A dead miner becomes a ragdoll that swings from a grapnel.
- Shots sever limbs and knock off helmets.
- Damage shows on the part that was hit.
- The upper body aims at any angle while the legs run.

Hand-drawn swaps keep the cartoon feel: expressions, hand shapes, smear frames, and a few full-body gag drawings.

## Format

| Item | Requirement |
| --- | --- |
| File | One layered `.psb` or `.psd` per miner, one part per layer. Unity's PSD Importer reads the layers into a rig directly. Krita, Procreate, and Clip Studio all export layered PSD. |
| Pose | Side view facing right, standing straight, arms hanging slightly away from the body, parts placed where they sit on the body. |
| Scale | Courier, Gunner, and Pilot each measure 512 px from boot soles to helmet top in the neutral pose. Use a 600 × 576 px canvas with the helmet at y=32 and the sole boundary at y=544. Distinguish the miners through build and silhouette. |
| Background | Transparent. No shadows or lighting baked in. The game adds the warm lamp light. |
| Line | Consistent ink weight across all three miners. |
| Joints | Draw extra, rounded overlap at every joint, such as the top of the forearm under the upper arm, so no gap opens when the limb bends. |
| Names | Name layers as in the parts list below, for example `forearm_far`. `near` is the limb closer to the camera, and `far` is the one behind the body. |

## Parts list

Draw one layer for each part.

| Group | Parts |
| --- | --- |
| Head | `head` (skull and face without features), `helmet`, `helmet_lamp`, `hair` if any shows under the helmet |
| Face | `eyes_*`, `brows_*`, `mouth_*` (see Expressions) |
| Body | `torso`, `pelvis`, plus gear on separate layers: scarf, pack, pouches, tanks |
| Arms | `upper_arm_near`, `forearm_near`, `hand_near`, and the same three for `far` |
| Legs | `thigh_near`, `shin_near`, `boot_near`, and the same three for `far` |

The far limbs can be the same drawings as the near limbs. The game darkens them.

## Turn views

To make a turn read as a body rotating, rather than a flat flip, draw three views of the head, torso, and pelvis: side, three-quarter, and front. The limbs reuse the side-view drawings.

## Hand shapes

Draw each hand as `open`, `grip` (holding a handle or barrel), `fist`, and `point`.

## Expressions

Draw eyes, brows, and mouth as separate swaps so they combine:

| Expression | Use |
| --- | --- |
| Neutral | Idle, running |
| Focused | Aiming, digging |
| Startled | Eyes pop wide, for a near miss or a sudden fall |
| Pain | Taking a hit |
| Laugh or taunt | After a frag |
| Dead | X eyes or swirls, slack mouth |

## Damage and severing

| Item | What to draw |
| --- | --- |
| Severed ends | For the neck, shoulder, elbow, hip, and knee, two caps: the stump left on the body and the end of the flying part. Draw a cartoon cross-section in the hand-drawn style: bone, meat, and cloth. |
| Clean variant | The same caps in soot-black with sparks, for players who turn blood off. |
| Helmet | A dented version and a version with a hole. The helmet can fly off. |
| Bullet holes and dents | Not needed per part. The game paints these onto any part. |

## Full-body gag drawings

These drawings replace the rig for a moment:

| Drawing | When |
| --- | --- |
| Soot silhouette with two blinking eyes, 2–3 frames for the blink | Caught in a blast |
| Pancake: flattened under a falling weight, 1 frame | Crushed by a roof or tree |
| Splat, 1 frame | A meteor fall from great height |
| Smear frames for a pickaxe swing and a sudden run start, 2 each | Speed and weight |

## Animations the game builds from the parts

You don't draw these. They're listed so the drawings support them. Frame counts are keyframes at 60 fps playback.

| Animation | Keys | Notes |
| --- | --- | --- |
| Idle | 4, loop over 1.5 s | Breathing, small shifts |
| Run | 8, loop | Exaggerated stride, gear bouncing |
| Backpedal | 8, loop | Real backward steps while aiming forward |
| Skid stop | 3 | Heels dig in, body leans back, dust |
| Turn | 3 | Side, three-quarter, front, three-quarter, side |
| Jump | 4 | Crouch, take-off, rise, apex |
| Fall and land | 3 | Fall, impact squash, recover |
| Crouch and crouch walk | 1 + 6 | |
| Rope hang and swing | 3 | Arms up on the rope, legs trailing |
| Aim | none | The upper body follows the crosshair at any angle |
| Fire recoil | 2 per weapon | |
| Pickaxe swing | 4 | Wind-up, smear, strike, follow-through |
| Place block | 3 | |
| Hit reaction | 2 front, 2 back | |
| Taunt | 6 | One per character, personality-driven |
| Death | none | The rig hands over to the ragdoll |

## Weapons and tools

Weapons are shared by all miners and drawn once, separately from any character, side view facing right. Keep them at the same 512 px scale as the miners.

| Item | Extra drawings |
| --- | --- |
| Carbine | Magazine as its own layer |
| Pickaxe | One per miner allowed. All share the same reach. |
| Grapnel launcher and hook | Hook open and hook closed. The rope is drawn by the game. |
| Concrete block | Intact, cracked, and heavily cracked |
| Muzzle flash | 3 frames, plus one smaller flash for underwater |
| Shell casing | 1 |
