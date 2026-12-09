# Main menu artwork

Use a 1920 × 1080 reference canvas. The coordinates below are pixels measured from the top-left corner.

| Asset | Size | Placement |
| --- | --- | --- |
| `menu-background.jpg` | 1920 × 1080 | Top-left at (0, 0) |
| `menu-lamp.png` | 276 × 404 | Top-left at (1523, 0). Set the rotation pivot to (133, 0) inside the sprite. |
| `menu-lamp-glow.png` | 420 × 420 | Top-left at (1453, 115). Draw behind the lamp, attach to the same swing transform, and animate its opacity for flicker. |

For a Unity sprite pivot measured from the bottom-left, the lamp pivot is approximately (0.482, 1.000).

Use Barlow Condensed Bold for headings and button labels. Use IBM Plex Mono Regular for small labels, scores, timers, and ammo. Both font files and their SIL Open Font License 1.1 notices are in the sibling `fonts/` directory.
