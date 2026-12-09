"""Export a layered breakable-structure PSD into game-ready pieces for Unity.

Reads a production file such as art/production/environment/breakable-tree.psd and writes
game/Assets/Tinboots/Gameplay/Structures/Art/<name>/<layer>.png, one trimmed PNG per layer,
plus layout.json with every layer's rectangle on the canvas, its draw order, whether it is
a debris piece (hidden in the file), and the point where the structure meets the ground.
The Unity importer (Tinboots > Import Structures) builds the prefab from that file.

The ground point is the bottom centre of the lowest layer whose name is listed in
GROUND_LAYERS: a stump or a floor beam. The structure stands on it.

Usage: python3 tools/art/export_structure.py art/production/environment/breakable-tree.psd
Needs psd-tools (pip install psd-tools).
"""

import json
import os
import sys

from psd_tools import PSDImage

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.path.join(ROOT, "game", "Assets", "Tinboots", "Gameplay", "Structures", "Art")

GROUND_LAYERS = {"stump", "beam_1"}


def export(path):
    psd = PSDImage.open(path)
    name = os.path.splitext(os.path.basename(path))[0].replace("breakable-", "")
    folder = os.path.join(OUT, name)
    os.makedirs(folder, exist_ok=True)

    layers = []
    for order, layer in enumerate(psd):
        if layer.name.endswith("_assembled"):
            continue  # The reference drawing of the whole structure.
        image = layer.topil()
        if image is None:
            continue
        image.save(os.path.join(folder, layer.name + ".png"))
        left, top, right, bottom = layer.bbox
        layers.append({
            "name": layer.name,
            "bbox": [left, top, right, bottom],
            "order": order,
            "debris": not layer.visible,
        })

    ground = [l for l in layers if l["name"] in GROUND_LAYERS]
    if not ground:
        raise SystemExit(f"{path}: none of {sorted(GROUND_LAYERS)} found to place the structure on the ground")
    low = max(ground, key=lambda l: l["bbox"][3])
    layout = {
        "name": name,
        "canvas": list(psd.size),
        "groundY": low["bbox"][3],
        "centerX": (low["bbox"][0] + low["bbox"][2]) / 2,
        "layers": layers,
    }
    with open(os.path.join(folder, "layout.json"), "w") as f:
        json.dump(layout, f, indent=2)
    print(f"{name}: {len(layers)} layers -> {os.path.relpath(folder, ROOT)}")


if __name__ == "__main__":
    if len(sys.argv) < 2:
        raise SystemExit(__doc__)
    for p in sys.argv[1:]:
        export(p)
