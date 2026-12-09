"""Export a layered character PSD into game-ready parts for the Unity rig.

Reads a production file such as art/production/characters/courier/Courier.psd and writes
game/Assets/Tinboots/Characters/<Name>/Parts/<layer>.png, one trimmed PNG per layer, plus
rig.json describing every part: its rectangle on the canvas, which bone it belongs to,
its pivot, draw order, and which slot and variant it fills (for example the "eyes" slot,
"startled" variant). The Unity importer (Tinboots > Import Character Rigs) builds the
prefab from that file.

Joint pivots are found from the drawings themselves: where a child part overlaps its
parent (forearm over upper arm, head over torso), the centre of the overlap is the joint.

Usage: python3 tools/art/export_character.py art/production/characters/courier/Courier.psd
Needs psd-tools (pip install psd-tools).
"""

import json
import os
import re
import sys

import numpy as np
from psd_tools import PSDImage

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

# Bone hierarchy for a side-view miner facing right. The pelvis is the root.
BONES = {
    "pelvis": None,
    "torso": "pelvis",
    "head": "torso",
    "helmet": "head",
    "upper_arm_near": "torso",
    "forearm_near": "upper_arm_near",
    "hand_near": "forearm_near",
    "upper_arm_far": "torso",
    "forearm_far": "upper_arm_far",
    "hand_far": "forearm_far",
    "thigh_near": "pelvis",
    "shin_near": "thigh_near",
    "boot_near": "shin_near",
    "thigh_far": "pelvis",
    "shin_far": "thigh_far",
    "boot_far": "shin_far",
}

# Back to front. Far limbs sit behind the body; near limbs and the near arm in front.
DRAW_ORDER = [
    "upper_arm_far", "forearm_far", "hand_far",
    "thigh_far", "shin_far", "boot_far",
    "gear_back",
    "pelvis", "torso",
    "gear_front",
    "head", "hair", "eyes", "brows", "mouth", "helmet", "helmet_lamp",
    "thigh_near", "shin_near", "boot_near",
    "weapon",
    "upper_arm_near", "forearm_near", "hand_near",
]

EXPRESSIONS = ["neutral", "focused", "startled", "pain", "laugh", "dead"]
HANDS = ["grip", "fist", "point"]
VIEWS = ["three_quarter", "front"]


def classify(name):
    """Returns (slot, variant, view) for a layer name, or None for a part to skip."""
    view = "side"
    for v in VIEWS:
        if name.endswith("_" + v):
            view = v
            name = name[: -len(v) - 1]
    m = re.fullmatch(r"(eyes|brows|mouth)_(\w+)", name)
    if m and m.group(2) in EXPRESSIONS:
        return m.group(1), m.group(2), view
    m = re.fullmatch(r"(hand_(?:near|far))_(\w+)", name)
    if m and m.group(2) in HANDS:
        return m.group(1), m.group(2), view
    m = re.fullmatch(r"helmet_(dented|hole)", name)
    if m:
        return "helmet", m.group(1), view
    m = re.fullmatch(r"cap_(\w+?)_(stump|limb)(_soot)?", name)
    if m:
        return "cap_" + m.group(1) + "_" + m.group(2), "soot" if m.group(3) else "blood", view
    if re.fullmatch(r"smear_\w+|splat|pancake|soot_\w+", name):
        return "gag", name, view
    return name, "base", view


def alpha_of(layer, width, height):
    """The layer's alpha as a full-canvas float array."""
    full = np.zeros((height, width), dtype=np.float32)
    image = layer.topil()
    if image is None:
        return full
    image = image.convert("RGBA")
    x0, y0 = layer.left, layer.top
    a = np.asarray(image, dtype=np.float32)[:, :, 3] / 255.0
    h, w = a.shape
    sx0, sy0 = max(0, -x0), max(0, -y0)
    dx0, dy0 = max(0, x0), max(0, y0)
    dx1, dy1 = min(width, x0 + w), min(height, y0 + h)
    if dx1 > dx0 and dy1 > dy0:
        full[dy0:dy1, dx0:dx1] = a[sy0:sy0 + dy1 - dy0, sx0:sx0 + dx1 - dx0]
    return full


def joint(child, parent):
    """Centre of where two parts overlap, in canvas pixels; None if they don't touch."""
    both = (child > 0.5) & (parent > 0.5)
    if both.sum() < 4:
        return None
    ys, xs = np.nonzero(both)
    return float(xs.mean()), float(ys.mean())


def main(psd_path):
    psd = PSDImage.open(psd_path)
    name = os.path.splitext(os.path.basename(psd_path))[0]
    out_dir = os.path.join(ROOT, "game", "Assets", "Tinboots", "Characters", name, "Parts")
    os.makedirs(out_dir, exist_ok=True)
    for stale in os.listdir(out_dir):
        if stale.endswith(".png"):
            os.remove(os.path.join(out_dir, stale))

    layers = [l for l in psd.descendants() if not l.is_group() and l.width > 0 and l.height > 0]
    by_name = {l.name: l for l in layers}
    alphas = {}

    def alpha(layer_name):
        if layer_name not in alphas:
            alphas[layer_name] = alpha_of(by_name[layer_name], psd.width, psd.height)
        return alphas[layer_name]

    if "pelvis" not in by_name:
        export_equipment(psd, name, layers, out_dir)
        return
    pelvis = by_name["pelvis"]
    pelvis_top = pelvis.top

    parts = []
    for layer in layers:
        slot, variant, view = classify(layer.name)
        cx = layer.left + layer.width / 2.0
        cy = layer.top + layer.height / 2.0

        if slot in BONES or (slot.startswith("hand_") and slot in BONES):
            bone = slot
        elif slot in ("hair", "eyes", "brows", "mouth", "helmet_lamp") or slot == "helmet":
            bone = "helmet" if slot == "helmet_lamp" else ("helmet" if slot == "helmet" else "head")
        elif slot.startswith("cap_") or slot == "gag":
            bone = None  # Used when a part breaks away or for full-body gags.
        else:
            bone = "torso" if cy < pelvis_top + 10 else "pelvis"

        # Pivot: the joint with the parent bone, for bone parts in their side view.
        pivot = (cx, cy)
        if variant == "base" and view == "side" and slot in BONES and BONES[slot] is not None:
            parent_name = BONES[slot]
            found = joint(alpha(layer.name), alpha(parent_name)) if parent_name in by_name else None
            if found is not None:
                pivot = found
            else:
                pivot = (cx, float(layer.top))
        elif slot == "pelvis":
            pivot = (cx, cy)

        order_key = slot
        if bone in ("torso", "pelvis") and slot not in BONES:
            # Gear: anything hanging behind the body's centre line goes behind it.
            body = by_name["torso"]
            order_key = "gear_back" if cx < body.left + body.width * 0.35 else "gear_front"
        if order_key.startswith("hand_"):
            order_key = "hand_near" if "near" in order_key else "hand_far"
        order = DRAW_ORDER.index(order_key) if order_key in DRAW_ORDER else DRAW_ORDER.index("torso")

        file_name = layer.name + ".png"
        layer.topil().convert("RGBA").save(os.path.join(out_dir, file_name))
        parts.append({
            "layer": layer.name,
            "file": file_name,
            "slot": slot,
            "variant": variant,
            "view": view,
            "bone": bone,
            "visible": layer.visible,
            "rect": [layer.left, layer.top, layer.width, layer.height],
            "pivot": [round(pivot[0], 2), round(pivot[1], 2)],
            "order": order,
        })

    rig = {
        "name": name,
        "canvas": [psd.width, psd.height],
        # 512 px from boot soles (y=544) to helmet top is 1.75 m in the game.
        "pixelsPerUnit": 512 / 1.75,
        "feet": [psd.width / 2.0, 544.0],
        "bones": BONES,
        "parts": parts,
    }
    with open(os.path.join(os.path.dirname(out_dir), "rig.json"), "w") as f:
        json.dump(rig, f, indent=1)
    print(f"{name}: {len(parts)} parts -> {os.path.relpath(out_dir, ROOT)}")


def export_equipment(psd, name, layers, out_dir):
    """Shared gear (guns, tools, effects): one part per layer, pivot at its centre."""
    parts = []
    for layer in layers:
        file_name = layer.name + ".png"
        layer.topil().convert("RGBA").save(os.path.join(out_dir, file_name))
        parts.append({
            "layer": layer.name,
            "file": file_name,
            "slot": layer.name,
            "variant": "base",
            "view": "side",
            "bone": None,
            "visible": layer.visible,
            "rect": [layer.left, layer.top, layer.width, layer.height],
            "pivot": [layer.left + layer.width / 2.0, layer.top + layer.height / 2.0],
            "order": 0,
        })
    rig = {"name": name, "canvas": [psd.width, psd.height], "pixelsPerUnit": 512 / 1.75,
           "feet": [psd.width / 2.0, psd.height / 2.0], "bones": {}, "parts": parts}
    with open(os.path.join(os.path.dirname(out_dir), "rig.json"), "w") as f:
        json.dump(rig, f, indent=1)
    print(f"{name}: {len(parts)} parts -> {os.path.relpath(out_dir, ROOT)}")


if __name__ == "__main__":
    for path in sys.argv[1:]:
        main(path)
