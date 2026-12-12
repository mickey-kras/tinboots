# Style B: full-scene prompt

Input image: `0-original.png` (Ministry of Power). Style reference: `B-painted-graphic-novel.png`.

```
Repaint this entire image edge to edge, keeping the exact composition and every element:
the Ministry of Power building, columns, statues, red banners, giant turbines, stairs,
railings, snow, mountains and night sky. No empty or white areas.

Style: gritty painted graphic novel, noir and gothic, like a Max Payne graphic-novel panel
crossed with a Victorian horror comic. Loose expressive brush ink lines, scratchy hatching,
rough painterly texture, heavy black shadows. Muted teal, slate and ochre palette with warm
lamp light against cold blue night. Falling snow.

The only saturated colour is bright, glossy crimson blood: a big splatter spraying from the
shot man across the white snow. Characters have realistic proportions, inked dark and
readable against a hazier, lower-contrast background. Side-view 2.5D action game screenshot.
```

## v2: what makes B work (2026-12-12)

Full-scene attempts fill every corner with detail and lose B. B's look comes from three things:
1. The drawing fades out to blank paper away from the action (an unfinished sketch).
2. Everything is grey except the blood.
3. The fighters are the darkest values in the frame.

```
An unfinished ink-and-wash illustration on off-white paper. Only the area around the fight
is fully drawn; the building, turbines and mountains dissolve into loose pencil sketch lines
and then into blank paper toward the top and edges. Monochrome grey ink washes, scratchy
hatching. The fighters are solid black ink, the darkest shapes on the page. The only colour
is bright crimson watercolour blood spraying from the shot man. Realistic proportions,
noir graphic novel, side view.
```

`fade-to-paper-*.png` fake this with a quick post filter on the user's attempts.

Variants to try: "blizzard, heavy snowfall"; "one comic sound effect lettered in red";
"the turbines glowing orange inside".
