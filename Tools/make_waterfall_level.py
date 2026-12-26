"""Writes level 33, The Thousand Falls: four platforms stepping down between waterfalls.
Built on the layout of level 25 (arena) from models already in the project.
Run from the project folder: python -I Tools/make_waterfall_level.py"""
import json, os

ROOT = os.path.join("Assets", "StreamingAssets", "Eternius")
NUMBER, FILE = 33, "level_33_falls.json"


def load(*parts):
    with open(os.path.join(ROOT, *parts), encoding="utf-8") as f:
        return json.load(f)


level = load("Levels", "Data", "level_25_arena.json")
old_heights = [t["posMeters"][1] for t in level["tiles"]]  # four rooms, then the secret one
new_heights = [36, 24, 12, 0, 30]


def room_of(x):  # stored x is mirrored and halved: rooms sit 100 apart, the secret one at -500
    return 4 if x < -400 else min(3, max(0, round(-x / 100)))


def lower(node):
    if isinstance(node, dict):
        for key, value in node.items():
            if key in ("posMeters", "toPosMeters") and value:
                i = room_of(value[0])
                value[1] = value[1] - old_heights[i] + new_heights[i]
            elif key == "roadSegmentsMeters":
                for segment in value:
                    for p in segment:
                        p[1] = new_heights[0]
            else:
                lower(value)
    elif isinstance(node, list):
        for item in node:
            lower(item)


extra = level.pop("extraModels")
lower(level)
for i, model in enumerate(["jungle_ruin", "drowned_temple", "jungle_ruin", "drowned_temple"]):
    level["tiles"][i]["model"] = f"Models/Tripo/et_arena_{model}.glb"
    level["tiles"][i]["round"] = 0.35 if model == "jungle_ruin" else 0.37
    level["tiles"][i]["tint"] = ""

# a wall of falls behind every platform, the middle one tallest, with boulders between
falls = []
for i in range(4):
    x, y = i * 200, new_heights[i]
    for j, (name, dx, dy, z, tall, turn) in enumerate([
            ("waterfall", 0, -10, 52, 30, 180), ("waterfall", -30, -14, 40, 22, 150), ("waterfall", 30, -16, 40, 24, 212),
            ("mossy_boulders", -22, -6, 24, 9, 120), ("mossy_boulders", 23, -7, 25, 10, 240)]):
        falls.append({"name": f"falls_{i}_{j}", "modelPath": f"Models/Tripo/et_{name}.glb",
                      "posMeters": [round(-(x + dx) / 2, 3), y + dy, round(z / 2, 3)],
                      "rotYDeg": turn, "targetHeightMeters": tall})
level["extraModels"] = falls

rooms = ["The High Spring", "The Broken Stair", "The Roaring Ledge", "The Serpent's Pool"]
keepers = ["Spray Brute", "Mist Howler", "Cataract Warden", "Falls Keeper", "Falls Seer"]
taken = iter(keepers)
for i, stage in enumerate(level["stages"]):
    stage["name"] = rooms[i]
    for guardian in stage["guardians"]:
        guardian["name"] = next(taken)
level.update({"levelNumber": NUMBER, "placeName": "The Thousand Falls", "gateTitle": "The Thousand Falls"})

with open(os.path.join(ROOT, "Levels", "Data", FILE), "w", encoding="utf-8", newline="\n") as f:
    json.dump(level, f, indent=1)

catalog_path = os.path.join(ROOT, "Data", "levels_catalog.json")
with open(catalog_path, encoding="utf-8", newline="") as f:
    text = f.read()
catalog = json.loads(text)
if not any(g["levelNumber"] == NUMBER for g in catalog["gates"]):
    gate = dict(next(g for g in catalog["gates"] if g["levelNumber"] == 25))
    gate.update({"levelNumber": NUMBER, "id": f"arena{NUMBER}", "name": "The Thousand Falls",
                 "gateTitle": "Where the World Pours Down", "layoutDataJson": f"Levels/Data/{FILE}"})
    catalog["gates"].append(gate)
with open(catalog_path, "w", encoding="utf-8", newline="") as f:
    json.dump(catalog, f, indent=2 if "\n " in text else None, ensure_ascii=False)
print("level 33 written")
