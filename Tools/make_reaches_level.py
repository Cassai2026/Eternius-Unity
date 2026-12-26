"""Writes level 21, the Wild Reaches: a valley, a beach, a floating island and a round arena joined by portals.
Run from the project folder: python -I Tools/make_reaches_level.py
Positions below are in game metres; the level files store half of that with x mirrored."""
import json, os

ROOT = os.path.join("Assets", "StreamingAssets", "Eternius")
TILE = 40.0


def at(x, y, z):
    return [round(-x / 2, 3), y, round(z / 2, 3)]


def tile(name, x, y, turn=0, z=0, ring=0.0):
    t = {"model": f"Models/Tripo/et_terrain_{name}.glb", "posMeters": at(x, y, z), "rotYDeg": turn}
    if ring:
        t["round"] = ring
    return t


HEIGHT = {0: 0, 200: 8, 400: 24, 600: 32, 1000: 20, 1200: 20}  # each part sits higher than the last


def on(x, z):
    return at(x, HEIGHT[round(x / 200) * 200], z)


tiles = [dict(tile("valley", 0, 0), dress=True), dict(tile("valley", 0, 0, z=TILE), dress=True),
         tile("beach", 200, 8, 180, ring=0.41), tile("floating_island", 400, 24, ring=0.39),
         tile("boss_arena", 600, 32, 180, ring=0.39),
         tile("boss_arena", 1000, 20, ring=0.3), tile("floating_island", 1200, 20, ring=0.3)]  # the two secret rooms


def scenery(name, x, y, z, height, turn=0):
    return {"name": name, "modelPath": f"Models/Tripo/et_terrain_{name}.glb", "posMeters": at(x, y, z),
            "rotYDeg": turn, "targetHeightMeters": height}


extra = [scenery("waterfall", 0, -8, 90, 34, 180), scenery("waterfall", 232, 0, 14, 26, 250),
         scenery("canyon", 444, -6, 24, 40, 40), scenery("volcano", 600, 6, 62, 56),
         scenery("volcano", 160, -20, 80, 46)]


# pines and boulders round the foot of the waterfall, so it sits in a forest instead of on nothing
for i, (x, z, h) in enumerate([(-24, 78, 12), (-18, 84, 9), (-28, 66, 10), (-15, 76, 7), (24, 78, 12), (18, 85, 9),
                               (28, 66, 11), (15, 75, 7), (-24, 48, 8), (25, 46, 9), (-25, 20, 8), (26, 16, 8)]):
    extra.append({"name": f"pine_{i}", "modelPath": f"Packs/QuaterniusNature/Pine_{i % 3 + 1}.gltf",
                  "posMeters": at(x, -1.5, z), "rotYDeg": i * 71, "targetHeightMeters": h})


def pack(x, z, size=3):
    return {"posMeters": on(x, z), "size": size, "kinds": None}


def stage(index, name, kind, message, wells=(), guardians=(), packs=()):
    return {"index": index, "name": name, "kind": kind, "opensBarrierIndex": index if index < 3 else -1,  # -1 means this is the last stage "wellHpScale": 1,
            "lights": [], "wells": [{"posMeters": on(*w)} for w in wells],
            "guardians": [{"name": g[0], "kind": g[1], "hpMult": 3.0, "sizeMult": 1.3, "power": None,
                           "posMeters": on(*g[2])} for g in guardians],
            "holdCircle": None, "packs": list(packs), "clearMessage": message}


stages = [
    stage(0, "The Green Valley", "guardians", "The valley is quiet. A way has opened ahead.",
          guardians=[("Valley Brute", "brute", (-4, 48)), ("Ridge Howler", "wolf", (4, 50))],
          packs=[pack(0, 6), pack(0, 28)]),
    stage(1, "The Hidden Cove", "wells", "The wells are broken. A way has opened.",
          wells=[(191, -3), (209, -3), (200, 2)], packs=[pack(196, -6), pack(205, -5)]),
    stage(2, "The Broken Isle", "guardians", "The isle falls silent. The last way has opened.",
          guardians=[("Isle Warden", "golem", (400, 5))], packs=[pack(394, -4), pack(406, -3)]),
    stage(3, "The Violet Ring", "guardians", "Something vast steps into the ring.",
          guardians=[("Ring Keeper", "brute", (594, 4)), ("Ring Seer", "seer", (606, 4))]),
]

portals = [{"posMeters": on(0, 55), "toPosMeters": on(200, -12), "afterStage": 0},
           {"posMeters": on(200, 6), "toPosMeters": on(400, -12), "afterStage": 1},
           {"posMeters": on(400, 11), "toPosMeters": on(600, -7), "afterStage": 2}]

# secret rooms: a faint golden shimmer off the path takes you to one; another in the room brings you back
portals += [{"posMeters": on(a[0], a[1]), "toPosMeters": on(b[0], b[1]), "afterStage": -1, "secret": True}
            for a, b in [((-11, 33), (1000, -7)), ((1000, 8), (-7, 33)),
                         ((212, -8), (1200, -7)), ((1200, 8), (208, -8))]]

chests = [{"posMeters": on(*p), "rotYDeg": 0, "rare": rare} for p, rare in
          [((-7, 30), False), ((211, -8), False), ((409, 6), False), ((600, 11), True),
           ((996, -1), True), ((1004, -1), True), ((1000, 3), True), ((993, 3), False), ((1007, 3), False),
           ((1196, 0), True), ((1204, 0), True), ((1200, 3), False)]]

with open(os.path.join(ROOT, "Levels", "Data", "level_16_grove.json"), encoding="utf-8") as f:
    base = json.load(f)

level = dict(base)
with open(os.path.join(ROOT, "Levels", "Data", "level_01_janus.json"), encoding="utf-8") as f:
    day = json.load(f)  # the first level's daylight sky
level.update({k: day[k] for k in ("biome", "colors")})
level.update({
    "levelNumber": 21, "id": "horus", "placeName": "The Wild Reaches", "gateTitle": "The Wild Reaches",
    "tileSizeMeters": TILE / 2, "tiles": tiles, "portals": portals,
    "start": {"posMeters": on(0, -15), "yawDeg": 0},
    "bossCourt": {"posMeters": on(600, 6), "radiusMeters": 11},
    "roadSegmentsMeters": [[on(0, -15), on(0, 55)]],  # also switches on the extra light for tile levels
    "extraModels": extra, "chests": chests, "stages": stages,
})

with open(os.path.join(ROOT, "Levels", "Data", "level_21_reaches.json"), "w", encoding="utf-8", newline="\n") as f:
    json.dump(level, f, indent=1)

path = os.path.join(ROOT, "Data", "levels_catalog.json")
with open(path, encoding="utf-8", newline="") as f:
    text = f.read()
catalog = json.loads(text)
if not any(g["levelNumber"] == 21 for g in catalog["gates"]):
    gate = dict(next(g for g in catalog["gates"] if g["levelNumber"] == 16))
    gate.update({"levelNumber": 21, "id": "reaches", "name": "The Wild Reaches", "gateTitle": "Where the Paths End",
                 "layoutDataJson": "Levels/Data/level_21_reaches.json", "alwaysOpen": True})
    catalog["gates"].append(gate)
    with open(path, "w", encoding="utf-8", newline="") as f:
        json.dump(catalog, f, indent=2 if "\n " in text else None, ensure_ascii=False)
print("level 21 written")
