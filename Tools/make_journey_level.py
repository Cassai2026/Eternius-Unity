"""Writes level 22, the Frozen Storm: one connected climb made whole in Blender. The old level 22 stays on disk.
Run from the project folder: python -I Tools/make_journey_level.py
Places below are read off the Blender pack (glTF metres: x, z). In the game x is the same, z is turned round,
and both are stretched by WIDER. The level files store half of that with x mirrored."""
import json, os, math, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from make_journeys import K, hide_room

ROOT = os.path.join("Assets", "StreamingAssets", "Eternius")
WIDER = 1.25


def game(x, z):
    return x * WIDER, -z * WIDER


def at(x, z, y=0.0):
    gx, gz = game(x, z)
    return [round(-gx / K, 3), y, round(gz / K, 3)]


def gate(centre, toward, reach, y, width=13):
    """Ice across the way out of a platform, on the side facing the next piece."""
    dx, dz = toward[0] - centre[0], toward[1] - centre[1]
    n = math.hypot(dx, dz)
    x, z = game(centre[0] + dx / n * reach, centre[1] + dz / n * reach)
    return [round(x, 2), round(z, 2), round(math.degrees(math.atan2(dx, -dz)), 1), width, y]


STEP, LARGE, LEDGE, SHELF, ARENA, ISLE = (0, 0), (-38, -74.1), (-125.3, -56.9), (-141.5, -7), (-86, 27.3), (10.1, -120.5)


def by(place, dx, dz):
    return place[0] + dx, place[1] + dz


def pack(p, y, size=3):
    return {"posMeters": at(*p, y), "size": size, "kinds": None}


def stage(index, name, kind, message, y, wells=(), guardians=(), packs=(), last=False):
    return {"index": index, "name": name, "kind": kind, "opensBarrierIndex": -1 if last else index, "wellHpScale": 1,
            "lights": [], "wells": [{"posMeters": at(*w, y)} for w in wells],
            "guardians": [{"name": g[0], "kind": g[1], "hpMult": 3.0, "sizeMult": 1.3, "power": g[3], "posMeters": at(*g[2], y)}
                          for g in guardians],
            "holdCircle": None, "packs": list(packs), "clearMessage": message}


stages = [
    stage(0, "The Cave Mouth", "guardians", "The ice shatters. The way up is open.", 0,
          guardians=[("Mouth Warden", "brute", by(STEP, 3, -6), None)], packs=[pack(by(STEP, -2, -2), 0)]),
    stage(1, "The Drowned Round", "wells", "The wells are broken. The ice gives way.", 4,
          wells=[by(LARGE, -12, 8), by(LARGE, -8, -12), by(LARGE, 9, -10)],
          packs=[pack(by(LARGE, 4, 6), 4), pack(by(LARGE, -10, -2), 4)]),
    stage(2, "The Split Ledge", "guardians", "The ledge falls silent. The ice gives way.", 8,
          guardians=[("Ledge Breaker", "golem", by(LEDGE, 0, -13), "shockwave"), ("Rime Speaker", "seer", by(LEDGE, -4, 14), "rain")],
          packs=[pack(by(LEDGE, 2, -2), 10.4), pack(by(LEDGE, 13, -3), 8)]),
    stage(3, "The Wind Shelf", "guardians", "Something moves in the storm above.", 8,
          guardians=[("Shelf Stalker", "wraith", by(SHELF, 2, 2), None)], packs=[pack(by(SHELF, -2, 0), 8)]),
    stage(4, "The Frozen Storm", "guardians", "The storm comes down.", 12.1, last=True,
          guardians=[("Storm Keeper", "golem", by(ARENA, 6, 4), "shockwave"), ("Storm Seer", "seer", by(ARENA, 6, -5), "rain")],
          packs=[pack(by(ARENA, -2, 0), 12.1)]),
]
gates = [gate(STEP, (-3.2, -22.8), 13, 0), gate(LARGE, (-71.3, -77.6), 23.5, 4), gate(LEDGE, (-134.4, -28.9), 19, 8),
         gate(SHELF, (-135.2, 12.5), 12.5, 8)]


def stair(place, dx, dz, y, top=8.6, foot=17.0):
    """Up to a raised middle, on the side (dx, dz) of it."""
    n = math.hypot(dx, dz)
    a, b = by(place, dx / n * top, dz / n * top), by(place, dx / n * foot, dz / n * foot)
    return [round(v, 2) for v in (*game(*a), *game(*b))] + [y, 2.42]


stairs = [stair(LEDGE, 0.8, 0.6, 8), stair(LEDGE, -0.95, 0.1, 8), stair(ISLE, -0.72, 0.7, 4)]
lamps = [[round(v, 2) for v in game(*p)] + [0] for p in [(-5, 52), (17, 41), (-2.5, 24), (8.5, 17)]]
chests = [{"posMeters": at(*p, y), "rotYDeg": turn, "rare": rare, "gear": gear} for p, y, turn, rare, gear in
          [((12, 52), 0, 0, False, False), (by(LARGE, 10, 14), 4, 0, False, False), (by(LEDGE, -2, 1), 10.4, 90, False, False),
           (by(ISLE, 2, -4), 6.4, 180, True, True), (by(ISLE, 14, 6), 4, 90, True, False)]]

with open(os.path.join(ROOT, "Levels", "Data", "level_23_arena.json"), encoding="utf-8") as f:
    level = json.load(f)
level.pop("tiles", None)
level.pop("portals", None)
level["biome"].update({"weather": "snow", "fog": "#2c4468", "sun": "#cfe4ff"})
level["colors"].update({"colour": "#8fd8ff", "dark": "#5a86ff"})
level.update({
    "levelNumber": 22, "id": "vritra", "placeName": "The Frozen Storm", "gateTitle": "The Frozen Storm",
    "journey": {"model": "Models/Journey/frozen_storm.glb", "walk": "Models/Journey/frozen_storm_walk.glb", "wider": WIDER,
                "tint": [0.58, 0.64, 0.72], "fog": "#2c4468", "fogDensity": 0.0062, "arenaLight": 0, "court": [round(v, 2) for v in game(*ARENA)] + [12.1], "stairs": stairs, "lamps": lamps, "gates": gates},
    "start": {"posMeters": at(6.5, 47, 0), "yawDeg": 8}, "bossCourt": {"posMeters": at(*ARENA, 12.1), "radiusMeters": 11},
    "roadSegmentsMeters": [[at(6.5, 47), at(0, 0)]], "extraModels": [], "chests": chests, "stages": stages,
})
with open(os.path.join(ROOT, "Levels", "Data", "level_22_arena.json"), encoding="utf-8") as f:
    hide_room(level, json.load(f), [(at(*by(ISLE, 13, -6), 4), at(*by(ISLE, 13.5, 1), 4))])
with open(os.path.join(ROOT, "Levels", "Data", "level_22_frozen_storm.json"), "w", encoding="utf-8", newline="\n") as f:
    json.dump(level, f, indent=1)

path = os.path.join(ROOT, "Data", "levels_catalog.json")
with open(path, encoding="utf-8", newline="") as f:
    text = f.read()
catalog = json.loads(text)
for g in catalog["gates"]:
    if g["levelNumber"] == 22:
        cold = next(k for k in catalog["gates"] if k["levelNumber"] == 8)
        g.update({"name": "The Frozen Storm", "gateTitle": "Where Lightning Froze", "layoutDataJson": "Levels/Data/level_22_frozen_storm.json"})
        for k in ("guardianTitle", "shadowName", "colors", "skyboxTexture"):
            if k in cold:
                g[k] = cold[k]
with open(path, "w", encoding="utf-8", newline="") as f:
    json.dump(catalog, f, indent=2 if "\n " in text else None, ensure_ascii=False)
print("level 22 written")
