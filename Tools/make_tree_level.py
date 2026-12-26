"""Writes level 32, the Rootdeep: fight past the guard in a forest clearing, then go down to the great tree.
Run from the project folder: python -I Tools/make_tree_level.py
Positions below are in game metres; the level files store half of that with x mirrored."""
import json, os

ROOT = os.path.join("Assets", "StreamingAssets", "Eternius")


def at(x, y, z):
    return [round(-x / 2, 3), y, round(z / 2, 3)]


def load(*parts):
    with open(os.path.join(ROOT, *parts), encoding="utf-8") as f:
        return json.load(f)


DEEP = -24  # the arena lies under the clearing, and the library under that


def on(x, z):
    return at(x, 0 if x < 100 else DEEP if x < 300 else DEEP * 2, z)


tiles = [{"model": "Models/Tripo/et_arena_jungle_ruin.glb", "posMeters": at(0, 0, 0), "rotYDeg": 0, "round": 0.35, "arena": True},
         {"model": "Models/Tripo/et_arena_great_tree.glb", "posMeters": at(200, DEEP, 0), "rotYDeg": 180, "round": 0.47, "grow": 1.15},
         {"model": "Models/Tripo/et_arena_living_library.glb", "posMeters": at(400, DEEP * 2, 0), "rotYDeg": 180, "round": 0.3, "arena": True, "grow": 1.3, "floorMiddle": True}]

# a wood round the clearing, and the great tree itself standing behind the doorway you go in by
extra = [{"name": "great_tree", "modelPath": "Models/Tripo/et_great_tree_door.glb", "posMeters": at(0, 0, 17.4),
          "rotYDeg": 180, "targetHeightMeters": 20}]
for i, (x, z, h) in enumerate([(-22, 6, 12), (22, 4, 13), (-24, 22, 16), (24, 24, 15), (-11, 27, 18), (12, 28, 17),
                               (-30, -8, 10), (30, -6, 11)]):
    extra.append({"name": f"wood_{i}", "modelPath": f"Packs/QuaterniusNature/{'TwistedTree' if i % 3 == 0 else 'CommonTree'}_{i % 2 + 1}.gltf",
                  "posMeters": at(x, -2, z), "rotYDeg": i * 67, "targetHeightMeters": h})


def pack(x, z, kinds):
    return {"posMeters": on(x, z), "size": len(kinds), "kinds": kinds}


def guard(name, kind, x, z, size=1.3, hp=3.0):
    return {"name": name, "kind": kind, "hpMult": hp, "sizeMult": size, "power": None, "posMeters": on(x, z)}


def stage(index, name, message, guardians, packs=()):
    return {"index": index, "name": name, "kind": "guardians", "opensBarrierIndex": index if index < 3 else -1,
            "wellHpScale": 1, "lights": [], "wells": [], "guardians": guardians, "holdCircle": None,
            "packs": list(packs), "clearMessage": message}


THIN, STUMP = "treant_thin", "treant_stump"
stages = [
    stage(0, "The Root Gate", "The guard falls. A way opens between the roots.", [guard("Root Sentinel", THIN, 0, 6, 1.45)]),
    stage(1, "The Outer Ring", "The grove stirs deeper in.", [guard("Old Stumpback", STUMP, 186, -6)],
          [pack(187, -10, [THIN, STUMP]), pack(214, -9, [THIN, THIN])]),
    stage(2, "The Lantern Walk", "A door opens in the great tree.", [guard("Lantern Warden", THIN, 215, -2, 1.45)],
          [pack(186, -3, [STUMP, THIN, THIN]), pack(214, 4, [THIN, STUMP])]),
    stage(3, "The Living Library", "The great oak rises.",
          [guard("Shelf Keeper", STUMP, 393, 1), guard("Page Weaver", THIN, 407, 1)],
          [pack(400, 6, [THIN, STUMP])]),
]

level = dict(load("Levels", "Data", "level_16_grove.json"))
day = load("Levels", "Data", "level_01_janus.json")
level.update({k: day[k] for k in ("biome", "colors")})
level.update({
    "levelNumber": 32, "id": "horus", "placeName": "The Rootdeep", "gateTitle": "The Rootdeep",
    "bossBody": "Models/Tripo/et_monster_treant_oak.glb", "bossName": "The Elder Oak",
    "tileSizeMeters": 20.0, "tiles": tiles,
    "portals": [{"posMeters": on(0, 11.5), "toPosMeters": on(200, -18), "afterStage": 0,
                 "doorway": True, "lookUp": 3.2, "lookAhead": 2.4, "lookWide": 0.55, "lookTall": 0.65},
                {"posMeters": on(200, -8.5), "toPosMeters": on(400, -9), "afterStage": 2,
                 "doorway": True, "lookUp": 4.2, "lookAhead": 3.9, "lookWide": 0.7, "lookTall": 0.9}],
    "start": {"posMeters": on(0, -10), "yawDeg": 0},
    "bossCourt": {"posMeters": on(400, 7), "radiusMeters": 7},
    "roadSegmentsMeters": [[on(0, -10), on(0, 11)]],
    "extraModels": extra,
    "chests": [{"posMeters": on(x, z), "rotYDeg": 0, "rare": rare} for x, z, rare in [(-9, -2, False), (182, 2, False), (400, 9, True)]],
    "stages": stages,
})
with open(os.path.join(ROOT, "Levels", "Data", "level_32_rootdeep.json"), "w", encoding="utf-8", newline="\n") as f:
    json.dump(level, f, indent=1)

path = os.path.join(ROOT, "Data", "levels_catalog.json")
with open(path, encoding="utf-8", newline="") as f:
    text = f.read()
catalog = json.loads(text)
if not any(g["levelNumber"] == 32 for g in catalog["gates"]):
    gate = dict(next(g for g in catalog["gates"] if g["levelNumber"] == 16))
    gate.update({"levelNumber": 32, "id": "rootdeep", "name": "The Rootdeep", "gateTitle": "Under the Great Tree",
                 "layoutDataJson": "Levels/Data/level_32_rootdeep.json", "alwaysOpen": True})
    catalog["gates"].append(gate)
    with open(path, "w", encoding="utf-8", newline="") as f:
        json.dump(catalog, f, indent=2 if "\n " in text else None, ensure_ascii=False)
print("level 32 written")
