"""Writes level 17, Jormungandr's Hollow: one round boss cave.
Run from the project folder: python -I Tools/make_cave_level.py
Positions below are in game metres; the level files store half of that with x mirrored."""
import copy, json, os

ROOT = os.path.join("Assets", "StreamingAssets", "Eternius")
LEVELS = os.path.join(ROOT, "Levels", "Data")


def at(x, z, y=0):
    return [round(-x / 2, 3), y, round(z / 2, 3)]


with open(os.path.join(LEVELS, "level_02_jormungandr.json"), encoding="utf-8") as f:
    base = json.load(f)

d = copy.deepcopy(base)
d.update(levelNumber=17, id="jormungandr", placeName="Jormungandr's Hollow", gateTitle="The Drowned Coil")
d["biome"].update(weather="dust", torches=False, fog="#0a2247", hemiSky="#6aa8ff", hemiGround="#08163a",
                  sun="#9cc4ff", landmark=None)
d["colors"].update(colour="#5cc8ff", dark="#2a6bd8")
d["terrain"] = {"worldSizeMeters": 80.0, "minHeightMeters": 0.0, "maxHeightMeters": 35.0}
d["cave"] = {"radius": 32.0}
d["start"] = {"posMeters": at(0, -25), "yawDeg": 0}
d["bossCourt"] = {"posMeters": at(0, 12), "radiusMeters": 6}
d["greatGate"] = None
d["roadSegmentsMeters"] = [[at(0, -25), at(0, 0)], [at(0, 0), at(0, 12)]]
for key in ["fenceSegmentsMeters", "plazas", "ponds", "barriers", "buildings", "wells", "props", "extraModels",
            "trees", "clutter"]:
    d[key] = []
d["chests"] = [{"posMeters": at(x, z), "rotYDeg": 0, "rare": rare} for x, z, rare in [(-24, 0, False), (24, 0, True)]]
d["stages"] = [{
    "index": 0, "name": "The Two Who Keep Watch", "kind": "guardians", "opensBarrierIndex": -1, "wellHpScale": 1,
    "lights": [], "wells": [], "holdCircle": None, "packs": [], "clearMessage": "The bubble breaks.",
    "guardians": [{"name": name, "kind": "brute", "hpMult": 3.4, "sizeMult": 1.45, "power": None,
                   "posMeters": at(x, 9)} for name, x in [("Tide Keeper", -11), ("Deep Keeper", 11)]],
}]
with open(os.path.join(LEVELS, "level_17_hollow.json"), "w", encoding="utf-8", newline="\n") as f:
    json.dump(d, f, indent=1)

path = os.path.join(ROOT, "Data", "levels_catalog.json")
with open(path, encoding="utf-8", newline="") as f:
    text = f.read()
catalog = json.loads(text)
if not any(g["levelNumber"] == 17 for g in catalog["gates"]):
    gate = dict(next(g for g in catalog["gates"] if g["levelNumber"] == 2))
    gate.update({"levelNumber": 17, "id": "hollow", "name": "Jormungandr's Hollow", "gateTitle": "The Drowned Coil",
                 "hint": "Two keep watch. The third sleeps.", "layoutDataJson": "Levels/Data/level_17_hollow.json",
                 "alwaysOpen": True})
    catalog["gates"].append(gate)
    nl = "\r\n" if "\r\n" in text else "\n"
    with open(path, "w", encoding="utf-8", newline=nl) as f:
        json.dump(catalog, f, indent=2, ensure_ascii=False)
print("level 17 written")
