"""Writes level 15, The Molten Summit. All places below are real world metres:
x is left/right, z runs towards the camera (the climb goes towards -z), y is height.
The loader mirrors x and doubles x/z, so the data is written with that undone."""
import json, math, copy, os

ROOT = os.path.join(os.path.dirname(__file__), "..", "Assets", "StreamingAssets", "Eternius")
LEVELS = os.path.join(ROOT, "Levels", "Data")

def pos(x, y, z):   return [round(-x / 2, 3), round(y, 3), round(z / 2, 3)]
def point(x, y, z): return {"posMeters": pos(x, y, z)}

def slab(name, x0, x1, z0, z1, y, chamfer=4):
    c = chamfer
    pts = [(x0 + c, z0), (x1 - c, z0), (x1, z0 + c), (x1, z1 - c), (x1 - c, z1), (x0 + c, z1), (x0, z1 - c), (x0, z0 + c)]
    return {"name": name, "kind": "ground", "pts": [[x, y, z] for x, z in pts]}

def stair(name, x0, x1, z0, z1, y_far, y_near):  # far = smaller z
    return {"name": name, "kind": "stair", "pts": [[x0, y_far, z0], [x1, y_far, z0], [x1, y_near, z1], [x0, y_near, z1]]}

def disc(name, cx, cz, r, y, n=40):
    return {"name": name, "kind": "ground", "pts": [[round(cx + r * math.cos(i * math.tau / n), 2), y, round(cz + r * math.sin(i * math.tau / n), 2)] for i in range(n)]}

shapes = [
    slab("Ashfoot Camp", -20, 20, 70, 100, 0),
    stair("First Stair", -7, 7, 56, 70, 6, 0),
    slab("Cinder Ledge", -45, 45, 34, 56, 6),
    stair("Shrine Stair", -40, -26, 18, 34, 14, 6),
    slab("Ember Shrine", -52, 6, -4, 18, 14),
    {"name": "Chain Bridge", "kind": "bridge", "pts": [[6, 14, 2], [30, 14, 2], [30, 14, 12], [6, 14, 12]]},
    slab("Black Outcrop", 30, 58, -6, 22, 14),
    stair("Gallery Stair", 37, 51, -22, -6, 24, 14),
    slab("Obsidian Gallery", -32, 56, -44, -22, 24),
    stair("Crown Stair", -8, 8, -62, -44, 38, 24),
    {"name": "Crown Landing", "kind": "ground", "pts": [[-8, 37.99, -64.5], [8, 37.99, -64.5], [8, 37.99, -62], [-8, 37.99, -62]]},
    disc("Summit Crater", 0, -92, 30, 38),
]

road = [(0, 0, 90), (0, 0, 70), (0, 6, 56), (0, 6, 45), (-33, 6, 45), (-33, 6, 34), (-33, 14, 18), (-33, 14, 7),
        (6, 14, 7), (30, 14, 7), (44, 14, 7), (44, 14, -6), (44, 24, -22), (44, 24, -33), (0, 24, -33),
        (0, 24, -44), (0, 38, -63.2), (0, 38, -92)]

base = json.load(open(os.path.join(LEVELS, "level_10_iblis.json"), encoding="utf-8"))
d = copy.deepcopy(base)
d.update(levelNumber=15, id="vritra", placeName="The Molten Summit", gateTitle="The Crown of Fire")
d["biome"].update(fogDensity=0.0001)
d["terrain"] = {"worldSizeMeters": 120.0, "minHeightMeters": -9.0, "maxHeightMeters": 38.0}
d["start"] = {"posMeters": pos(0, 0, 90), "yawDeg": 180, "yawRad": math.pi}
d["bossCourt"] = {"center": None, "posMeters": pos(0, 38, -92), "radiusMeters": 11}
d["greatGate"] = {"posMeters": pos(0, 38, -117)}
d["roadSegmentsMeters"] = [[pos(*a), pos(*b)] for a, b in zip(road, road[1:])]
for k in ("fenceSegmentsMeters", "ponds", "buildings", "wells", "trees", "props", "extraModels", "clutter"):
    d[k] = []
d["plazas"] = []

def barrier(i, x, y, z, width, turn, hint):
    ax, az = (width / 2, 0) if turn == 0 else (0, width / 2)
    return {"index": i, "posMeters": pos(x, y, z), "pierAMeters": pos(x - ax, y, z - az), "pierBMeters": pos(x + ax, y, z + az),
            "widthMeters": width / 2, "heightMeters": 6.0, "rotYDeg": turn, "rotYRad": math.radians(turn), "hint": hint}

d["barriers"] = [
    barrier(0, -33, 6, 34.6, 14.5, 0, "Break the ledge guard to climb."),
    barrier(1, 7.0, 14, 7, 10.4, 90, "Destroy the dark wells to cross the bridge."),
    barrier(2, 44, 14, -5.4, 14.5, 0, "Gather the lights to reach the gallery."),
    barrier(3, 0, 24, -44.6, 16.4, 0, "Hold the seal to open the Crown Stair."),
]

def guard(name, kind, x, y, z, hp=3.2, size=1.32):
    return {"name": name, "kind": kind, "hpMult": hp, "sizeMult": size, "power": None, "posMeters": pos(x, y, z)}
def pack(x, y, z, size=3, kinds=None):
    return {"posMeters": pos(x, y, z), "size": size, "kinds": kinds}
def stage(i, name, kind, opens, message, **extra):
    s = {"index": i, "name": name, "kind": kind, "opensBarrierIndex": opens, "wellHpScale": 1, "lights": [], "wells": [],
         "guardians": [], "holdCircle": None, "packs": [], "clearMessage": message}
    s.update(extra)
    return s

d["stages"] = [
    stage(0, "Cinder Ledge", "guardians", 0, "The ledge is yours. The stair opens.",
          guardians=[guard("Cinder Warden", "brute", -18, 6, 45), guard("Ash Howler", "wolf", 18, 6, 45)],
          packs=[pack(4, 6, 46, 4), pack(-30, 6, 44, 4), pack(32, 6, 44, 4)]),
    stage(1, "Ember Shrine", "wells", 1, "The wells are broken. Cross the bridge.",
          wells=[point(-44, 14, 2), point(-20, 14, 13), point(-6, 14, 1)],
          packs=[pack(-34, 14, 6, 4), pack(-14, 14, 7, 4), pack(0, 14, 9, 3, ["imp"])]),
    stage(2, "Black Outcrop", "lights", 2, "Light returns. The gallery stair opens.",
          lights=[{"kind": "true", "posMeters": pos(53, 14, 16)}, {"kind": "true", "posMeters": pos(36, 14, 17)}, {"kind": "true", "posMeters": pos(52, 14, 0)}],
          guardians=[guard("Outcrop Golem", "golem", 46, 14, 12, 3.6, 1.4)],
          packs=[pack(20, 14, 7, 3, ["imp"]), pack(42, 14, 16, 4)]),
    stage(3, "Obsidian Gallery", "hold", 3, "The seal holds. The Crown Stair is open.",
          holdCircle={"radiusMeters": 3.6, "durationSec": 24, "posMeters": pos(6, 24, -33),
                      "spawnPointsMeters": [pos(-20, 24, -33), pos(30, 24, -33), pos(16, 24, -39), pos(-4, 24, -27)],
                      "waveEnemyKinds": ["drake", "brute", "wolf", "imp"]},
          packs=[pack(36, 24, -30, 4), pack(-20, 24, -34, 4)]),
    stage(4, "Crown of Fire", "altar", -1, "The seal breaks. The dragon wakes.",
          lights=[{"kind": "true", "posMeters": pos(0, 38, -92)}],
          packs=[pack(-14, 38, -78, 3), pack(14, 38, -78, 3)]),
]

def chest(x, y, z, rare=False):
    return {"posMeters": pos(x, y, z), "rotYDeg": 0, "rotYRad": 0, "rare": rare}
d["chests"] = [chest(15, 0, 80), chest(40, 6, 39), chest(-48, 14, 14), chest(55, 14, -2), chest(-27, 24, -40), chest(52, 24, -41, True)]
d["summit"] = {"shapes": shapes, "lavaY": -9}

with open(os.path.join(LEVELS, "level_15_summit.json"), "w", encoding="utf-8") as f:
    json.dump(d, f, indent=1)

path = os.path.join(ROOT, "Data", "levels_catalog.json")
cat = json.load(open(path, encoding="utf-8"))
entry = copy.deepcopy(cat["gates"][9])
entry.update(levelNumber=15, id="summit", name="Vritra Unbound", gateTitle="The Molten Summit", mentor="Hekete",
             guardianTitle="The Mountain Heart", shadowName="The Devourer", virtue="Courage", sin="Despair",
             rule="lava", hint="Climb. Do not look down.", layoutDataJson="Levels/Data/level_15_summit.json", alwaysOpen=True)
cat["gates"] = [g for g in cat["gates"] if g["levelNumber"] != 15] + [entry]
json.dump(cat, open(path, "w", encoding="utf-8"), indent=2, ensure_ascii=False)
print("gates", len(cat["gates"]), "rule of gate 10:", cat["gates"][9].get("rule"))
