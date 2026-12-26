"""Writes level 16, a level of floating terrain tiles in three parts joined by portals.
Run from the project folder: python -I Tools/make_tile_level.py
Positions below are in game metres; the level files store half of that with x mirrored."""
import json, math, os

ROOT = os.path.join("Assets", "StreamingAssets", "Eternius")
TILE = 30.0
SKEW = {1: [0.21, 0.05], 2: [0.10, 0.08]}
TINT = {3: "#ffdcc4"}  # warms the one tile that came out blue
PLACED = []


def at(x, y, z):
    return [round(-x / 2, 3), y, round(z / 2, 3)]


def tile(n, x, y, z, turn=0, rise=0, climb=0):
    """A tile whose low edge is at height y. rise tilts it into a slope climbing towards
    heading climb (0 north, 90 east)."""
    t = {"model": f"Models/Tripo/et_tile_{n}.glb", "posMeters": at(x, y, z), "rotYDeg": turn}
    if rise:
        t["rise"] = rise
        t["climb"] = climb
    if n in SKEW:
        t["skew"] = SKEW[n]
    if n in TINT:
        t["tint"] = TINT[n]
    PLACED.append((x, y, z, rise, climb))
    return t


def h(x, z):
    """Height of the ground at a point, read from the tile it falls on."""
    for tx, ty, tz, rise, climb in PLACED:
        if abs(x - tx) <= TILE / 2 and abs(z - tz) <= TILE / 2:
            along = (x - tx) * math.sin(math.radians(climb)) + (z - tz) * math.cos(math.radians(climb))
            return round(ty + rise * min(1.0, max(0.0, along / TILE + 0.5)), 2)
    raise ValueError(f"nothing to stand on at {x}, {z}")


def on(x, z):
    return at(x, h(x, z), z)


tiles = [
    # part one, the dead wood: up a slope to a high glade
    tile(3, 0, 0, 0), tile(4, 0, 0, 30, rise=7), tile(3, 0, 7, 60),
    # part two, higher: climb north, turn on the flat, climb east
    tile(3, 180, 16, 0), tile(4, 180, 16, 30, rise=7), tile(2, 180, 23, 60),
    tile(4, 210, 23, 60, 90, rise=7, climb=90), tile(3, 240, 30, 60),
    # part three, highest: a last climb into a wide arena
    tile(3, 390, 40, 0), tile(4, 390, 40, 30, 180, rise=8),
    tile(4, 390, 48, 60, 90), tile(2, 420, 48, 60, 90), tile(3, 390, 48, 90, 90), tile(4, 420, 48, 90, 270),
]

road = [
    [(0, -10), (0, 16)], [(0, 16), (0, 44)], [(0, 44), (0, 66)],
    [(180, -10), (180, 16)], [(180, 16), (180, 44)], [(180, 44), (180, 60)], [(180, 60), (196, 60)],
    [(196, 60), (224, 60)], [(224, 60), (246, 60)],
    [(390, -10), (390, 16)], [(390, 16), (390, 44)], [(390, 44), (405, 75)],
]


def pack(x, z, size=3, kinds=None):
    return {"posMeters": on(x, z), "size": size, "kinds": kinds}


def stage(index, name, kind, opens, message, wells=(), guardians=(), packs=()):
    return {"index": index, "name": name, "kind": kind, "opensBarrierIndex": opens, "wellHpScale": 1,
            "lights": [], "wells": [{"posMeters": on(*w)} for w in wells],
            "guardians": [{"name": g[0], "kind": g[1], "hpMult": 3.0, "sizeMult": 1.3, "power": None,
                           "posMeters": on(*g[2])} for g in guardians],
            "holdCircle": None, "packs": list(packs), "clearMessage": message}


# The portals stand in for gates, so no barriers are listed: clearing a stage still moves on to the next.
stages = [
    stage(0, "The Dead Wood", "guardians", 0, "The wood is quiet. A way has opened ahead.",
          guardians=[("Rootbound Brute", "brute", (-4, 56)), ("Hollow Howler", "wolf", (5, 60))],
          packs=[pack(0, 12), pack(-3, 34)]),
    stage(1, "The Rising Shelf", "wells", 1, "The wells are broken. A way has opened ahead.",
          wells=[(172, 58), (212, 66), (244, 54)],
          packs=[pack(180, 16), pack(186, 58), pack(226, 60)]),
    stage(2, "The High Grove", "guardians", -1, "Something vast wakes in the grove.",
          guardians=[("Grove Warden", "golem", (390, 40))],
          packs=[pack(390, 14), pack(386, 34)]),
]

portals = [
    {"posMeters": on(0, 68), "toPosMeters": on(180, -8), "afterStage": 0},
    {"posMeters": on(248, 60), "toPosMeters": on(390, -8), "afterStage": 1},
]

chests = [{"posMeters": on(*p), "rotYDeg": 0, "rare": rare} for p, rare in [
    ((9, 60), False), ((172, 4), False), ((246, 68), False), ((424, 94), True)]]

with open(os.path.join(ROOT, "Levels", "Data", "level_14_morrigan.json"), encoding="utf-8") as f:
    base = json.load(f)

level = {
    "levelNumber": 16, "id": "janus", "placeName": "The Sundered Grove", "gateTitle": "The Sundered Grove",
    "unitsPerMeter": base["unitsPerMeter"], "seed": base["seed"], "biome": base["biome"], "colors": base["colors"],
    "terrain": {"worldSizeMeters": 240.0, "minHeightMeters": 0.0, "maxHeightMeters": 48.0},
    "tileSizeMeters": TILE / 2, "tiles": tiles, "portals": portals,
    "start": {"posMeters": on(0, -8), "yawDeg": 0},
    "bossCourt": {"posMeters": on(405, 76), "radiusMeters": 11},
    "greatGate": None,
    "roadSegmentsMeters": [[on(*a), on(*b)] for a, b in road],
    "fenceSegmentsMeters": [], "plazas": [], "ponds": [], "barriers": [], "buildings": [], "wells": [],
    "props": [], "extraModels": [], "trees": [], "clutter": [], "chests": chests, "stages": stages,
}

with open(os.path.join(ROOT, "Levels", "Data", "level_16_grove.json"), "w", encoding="utf-8", newline="\n") as f:
    json.dump(level, f, indent=1)

path = os.path.join(ROOT, "Data", "levels_catalog.json")
with open(path, encoding="utf-8", newline="") as f:
    text = f.read()
catalog = json.loads(text)
if not any(g["levelNumber"] == 16 for g in catalog["gates"]):
    gate = dict(next(g for g in catalog["gates"] if g["levelNumber"] == 14))
    gate.update({"levelNumber": 16, "id": "grove", "name": "The Sundered Grove", "gateTitle": "Where the Land Broke",
                 "rule": "portals", "hint": "Clear each shelf and step through the light.",
                 "layoutDataJson": "Levels/Data/level_16_grove.json", "alwaysOpen": True})
    catalog["gates"].append(gate)
    with open(path, "w", encoding="utf-8", newline="") as f:
        json.dump(catalog, f, indent=2 if "\n " in text else None, ensure_ascii=False)
print("level 16 written,", len(tiles), "tiles")
