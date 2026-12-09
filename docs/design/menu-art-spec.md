# Menu and interface art spec

What to draw for the menus, character select and in-game HUD. Match the comic style of the [character concepts](../../art/concepts/characters/courier/comic-concept.png): bold ink, flat colour, halftone, warm lamp light.

## Screen flow

1. **Title:** the logo over a painted scene. Press any key.
2. **Main menu:** Multiplayer, Story (locked for now), Settings, Quit.
3. **Multiplayer:** Host a match, Join by address, and later Server browser and Quick play.
4. **Match setup (host):** the mode (Deathmatch or Team deathmatch), then map, time limit, frag limit, and friendly fire for teams.
5. **Lobby and character select:** players who have joined, each choosing a miner. Team pick in team mode. The host starts the match.
6. **Loading:** the map name with a tip.
7. **In game:** HUD, scoreboard on Tab, pause menu.
8. **Match end:** results, then the next map in rotation.

## Start with concepts

Paint 4 mock-up screens at 1920 × 1080 before production art. Flat images are fine; I'll build them in Unity with live controls and the live character rigs, and you can paint over screenshots for revisions:

| Mock-up | Shows |
| --- | --- |
| Main menu | Logo, menu buttons, background scene |
| Match setup | Mode cards, map picker, limits, toggles |
| Lobby and character select | Player slots, roster, the selected miner large and animated |
| In-game HUD and scoreboard | Health, weapon bar, kill feed, the Tab scoreboard |

Put them in `art/concepts/ui/`. If it helps, I can first build a clickable placeholder version of this flow, so you design against the real screens.

## Production art

### Brand

| Layer | Notes |
| --- | --- |
| `logo` | The TINBOOTS wordmark on transparent, at 2048 px wide. Lift it from the poster. |
| `logo_small` | For the HUD and the loading screen. |

### Interface kit

Every frame and button is 9-sliced, so draw them with fixed corners and plain stretchable edges.

| Layer | States |
| --- | --- |
| `panel` | A plain frame, and a frame with a header strip |
| `button` | Normal, hover, pressed, disabled |
| `button_primary` | The same four states, for Start, Host and Join |
| `tab` | Normal, selected |
| `toggle` | Off, on |
| `slider_track`, `slider_knob` | |
| `dropdown`, `text_field` | |
| `tooltip` | |
| `icon_*` | 48 × 48: host, join, settings, back, lock, players, timer, frag, death, skull, headshot, explosion, team red, team blue, friendly fire, mute, mic |

### Character select

For each miner:

| Layer | Notes |
| --- | --- |
| `portrait_<name>` | A 512 × 512 comic-panel bust with a framed background in their colours. |
| `nameplate_<name>` | Optional. Text can be live instead. |

Shared across characters: `select_frame_selected` and `select_frame_taken`. The large preview uses the live rig in its idle pose, so it needs no extra drawing.

### Modes and maps

| Layer | Notes |
| --- | --- |
| `mode_deathmatch`, `mode_team_deathmatch` | 640 × 360 cards. |
| `map_thumb_<map>` | 640 × 360, one per map. Screenshots work until maps are final. |

### HUD

| Layer | Notes |
| --- | --- |
| `hud_health` | Frame and icon. |
| `hud_weapon_slot` | Normal and selected. |
| `weapon_icon_*` | carbine, pistol, pickaxe, dynamite, concrete, grapnel. |
| `killfeed_bar` | |
| `scoreboard_panel` | With a team header for red and blue. |
| `crosshair` | Optional. The live crosshair widens with spread. |

### Fonts

Choose a comic display font for headings and a clear body font for numbers and settings. Both need licences that allow shipping in a game, such as the SIL Open Font License.

## What I'd draw first

1. The 4 mock-ups.
2. `logo`, `panel` and `button`.
3. A portrait for each rigged miner: five so far.
4. The weapon icons.

With those, the whole flow can be built and played.
