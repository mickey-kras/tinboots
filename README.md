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

## Playing in the Editor

Open `game/` in Unity Hub. To regenerate the scenes, choose **Tinboots > Build Scenes**.

- **The full game:** open `Assets/Tinboots/Scenes/MainMenu.unity` and enter Play mode. Choose **Multiplayer**, enter a name, then either host a match (setup, then lobby) or join by address. The host starts once everyone is ready. The match ends at the time or frag limit, shows the results, and returns to the lobby.
- **The arena alone:** open `Assets/Tinboots/Scenes/Sandbox.unity`, enter Play mode and choose **Host** for quick tests without the menu.

Play Mode Scenarios in `Assets/Tinboots/Networking/` choose who plays: `SoloSandbox` plays alone, and `TwoPlayerSandbox` adds a second player window. Press F1 in the arena for the controls and Tab for the scoreboard. [Prototype status](docs/design/prototype-status.md) lists what is built and the tuning values.

## Character art pipeline

Layered character files in `art/production/` become rigged characters in three steps:

1. Install [psd-tools](https://pypi.org/project/psd-tools/): `pip install psd-tools`.
2. Export each file into trimmed parts and a `rig.json` under `game/Assets/Tinboots/Characters/<Name>/`: `python3 tools/art/export_character.py art/production/characters/*/*.psd art/production/shared/Tinboots-Shared-Equipment.psd`. Joint pivots come from where each part overlaps its parent.
3. In Unity, choose **Tinboots > Import Character Rigs**. This sets every part's pivot and scale and builds one prefab per character. The game sets the draw order, so layer order in the file doesn't matter.

## Structure art pipeline

Breakable structures work the same way, from `art/production/environment/breakable-*.psd`:

1. Export each file into trimmed pieces and a `layout.json` under `game/Assets/Tinboots/Gameplay/Structures/Art/<name>/`: `python3 tools/art/export_structure.py art/production/environment/breakable-tree.psd art/production/environment/breakable-shack.psd`. The structure stands on its `stump` or `beam_1` layer.
2. In Unity, choose **Tinboots > Import Structures**. This builds `Tree.prefab` and `Shack.prefab`. The groups of layers that break away together, with their hit points, mass and what holds them up, are listed in `Editor/StructureImporter.cs`.
