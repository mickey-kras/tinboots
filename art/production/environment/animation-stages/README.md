# Animation stages

On GitHub, use **Download raw file** on [preview.html](preview.html). Open the downloaded file in your browser to switch stages, pan the camera, and toggle each plane offline.

| Stage | Close foreground object |
| --- | --- |
| [Lantern Mine](lantern-mine/preview.webp) | Caged mine lantern |
| [Flooded Cut](flooded-cut/preview.webp) | Rusted sluice handwheel |
| [Snowline Mine](snowline-mine/preview.webp) | Snow-laden spruce bough |

[![Lantern Mine, Flooded Cut, and Snowline Mine](variants-preview.png)](variants-preview.png)

Each stage has five aligned 3840 × 1080 PNGs. The center camera crop runs from x=960 to x=2880. Draw the planes in file-number order.

| Plane | Contents |
| --- | --- |
| 01 | Distant scenery |
| 02 | Soft-focus background |
| 03 | Sharp gameplay floor. The surface is at image y=780. |
| 04 | Near foreground decoration |
| 05 | Defocused prop near the camera |

The [approved quarry](quarry/) includes its [standalone preview](quarry/Tinboots-Animation-Stage.html) and Unity starter scene with the flat collider at world y=0. Copy the contents of `quarry/Assets` into `game/Assets` to use the scene.
