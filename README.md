# tinboots

Tinboots is a standalone 2D Unity game about a crew of wasteland miners, with warm, hand-drawn art and expressive characters.

## Project layout

Use this layout as the project grows. Create directories when they have content. The Unity project root is `game/` for both Unity Hub and CI.

| Path | What belongs here |
| --- | --- |
| `game/Assets/Tinboots/Gameplay/` | Group C# scripts, prefabs, and materials by feature. For example, keep the grapnel controller, hook prefab, and rope material together in `Grapnel/`. |
| `game/Assets/Tinboots/Networking/` | Shared multiplayer sessions, replication, and server authority. Keep feature-specific network behavior with its gameplay feature. |
| `game/Assets/Tinboots/Editor/` | Editor-only tools, such as the builders that generate test scenes from code. |
| `tools/` | Scripts that turn source art into game assets. See [Character art pipeline](#character-art-pipeline). |
| `game/Assets/Tinboots/{Characters,Scenes,UI,Audio}/` | Game-ready character models, rigs, animations, scenes, interface assets, and audio. |
| `game/Packages/` and `game/ProjectSettings/` | Unity package manifest, package lockfile, and shared editor and build settings. |
| `game/Packages/com.tinboots.modsdk/` | Create with the first public mod API. Place SDK code in `Runtime/`, working examples in `Samples~/`, and the MIT license in the package root. See the [project license](LICENSE.md) for scope. |
| `docs/design/` | Start with `game-overview.md`. Document mechanics, multiplayer design, and art direction as decisions are made. |
| `docs/modding/` | Creator guides and walkthroughs that reference working SDK samples. |
| `art/concepts/` | Original character studies, visual explorations, and earlier poster variants. |
| `art/posters/` | Approved full-resolution poster artwork. Use `art/posters/tinboots-crew.png` for the approved crew poster. |

Link design docs to the original artwork. If a poster appears in the game, place a game-ready export in `game/Assets/Tinboots/UI/`.

Commit Unity-generated `.meta` files alongside their assets. Apply Unity ignore rules relative to `game/` so generated directories such as `game/Library/` and `game/Temp/` stay out of Git.

## Terrain sandbox

Open `game/` in Unity Hub, then open `Assets/Tinboots/Scenes/Sandbox.unity`. To regenerate the scene, choose **Tinboots > Build Sandbox Scene**. Play Mode Scenarios in `Assets/Tinboots/Networking/` choose who plays: activate `SoloSandbox` to play alone, or `TwoPlayerSandbox` to add a second player window. Enter Play mode and choose **Host**, and in the second player's window choose **Join**. Press F1 in the game for the controls.

## Character art pipeline

Layered character files in `art/production/` become rigged characters in three steps:

1. Install [psd-tools](https://pypi.org/project/psd-tools/): `pip install psd-tools`.
2. Export each file into trimmed parts and a `rig.json` under `game/Assets/Tinboots/Characters/<Name>/`: `python3 tools/art/export_character.py art/production/characters/*/*.psd art/production/shared/Tinboots-Shared-Equipment.psd`. Joint pivots come from where each part overlaps its parent.
3. In Unity, choose **Tinboots > Import Character Rigs**. This sets every part's pivot and scale and builds one prefab per character. The game sets the draw order, so layer order in the file doesn't matter.
