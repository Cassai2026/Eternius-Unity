"""Writes levels 18 (Anubis), 19 (Vali) and 20 (Raven) and registers them in levels_catalog.json.
Run from the project folder: python -I Tools/make_boss_rooms.py
Positions below are in game metres; the level files store half of that with x mirrored."""
import copy
import json
import os

ROOT = os.path.join("Assets", "StreamingAssets", "Eternius")
LEVELS = os.path.join(ROOT, "Levels", "Data")
CATALOG_PATH = os.path.join(ROOT, "Data", "levels_catalog.json")

CLEAR_KEYS = [
    "fenceSegmentsMeters",
    "plazas",
    "ponds",
    "barriers",
    "buildings",
    "wells",
    "props",
    "extraModels",
    "trees",
    "clutter",
]


def at(x, z, y=0):
    return [round(-x / 2, 3), y, round(z / 2, 3)]


def build_level(spec):
    with open(os.path.join(LEVELS, spec["baseFile"]), encoding="utf-8") as f:
        base = json.load(f)

    d = copy.deepcopy(base)
    d.update(
        levelNumber=spec["levelNumber"],
        id=spec["bossId"],
        placeName=spec["placeName"],
        gateTitle=spec["gateTitle"],
    )
    d["biome"].update(spec["biome"])
    d["colors"].update(spec["colors"])
    d["terrain"] = spec["terrain"]
    d["cave"] = spec["cave"]
    d["start"] = {"posMeters": at(*spec["start"]), "yawDeg": 0}
    d["bossCourt"] = {"posMeters": at(*spec["bossCourt"]), "radiusMeters": 6}
    d["greatGate"] = None
    d["roadSegmentsMeters"] = [[at(*a), at(*b)] for a, b in spec["roads"]]
    for key in CLEAR_KEYS:
        d[key] = []
    d["chests"] = [
        {"posMeters": at(x, z), "rotYDeg": 0, "rare": rare}
        for x, z, rare in spec["chests"]
    ]
    d["stages"] = [
        {
            "index": 0,
            "name": spec["stageName"],
            "kind": "guardians",
            "opensBarrierIndex": -1,
            "wellHpScale": 1,
            "lights": [],
            "wells": [],
            "holdCircle": None,
            "packs": [],
            "clearMessage": spec["clearMessage"],
            "guardians": [
                {
                    "name": g["name"],
                    "kind": g["kind"],
                    "body": g["body"],
                    "tint": g["tint"],
                    "hpMult": g["hpMult"],
                    "sizeMult": g["sizeMult"],
                    "power": g["power"],
                    "posMeters": at(*g["pos"]),
                }
                for g in spec["guardians"]
            ],
        }
    ]

    out_path = os.path.join(LEVELS, spec["outFile"])
    with open(out_path, "w", encoding="utf-8", newline="\n") as f:
        json.dump(d, f, indent=1)
    print(f"level {spec['levelNumber']} written -> {out_path}")


ROOMS = [
    {
        "levelNumber": 18,
        "baseFile": "level_03_anubis.json",
        "baseGateLevel": 3,
        "outFile": "level_18_scales.json",
        "catalogId": "scales",
        "bossId": "anubis",
        "placeName": "Hall of the Last Weighing",
        "gateTitle": "The Scales Fall",
        "shadowName": "The False Arbiter",
        "hint": "Watch the scales tip. Cross the line before the pan falls.",
        "biome": {
            "weather": "sand",
            "torches": False,
            "fog": "#241a0a",
            "hemiSky": "#d9b468",
            "hemiGround": "#241608",
            "sun": "#ffe4a0",
            "landmark": None,
        },
        # Room colours only (gold & turquoise); violet danger colour comes from enemies.json
        "colors": {"colour": "#ffe27a", "dark": "#3ad6d0"},
        "terrain": {"worldSizeMeters": 96.0, "minHeightMeters": 0.0, "maxHeightMeters": 30.0},
        "cave": {"radius": 30.0, "style": "scales", "entryWidth": 6.0, "entryLength": 14.0},
        "start": (0, -40),
        "bossCourt": (0, 12),
        "roads": [((0, -40), (0, -28)), ((0, -28), (0, 0)), ((0, 0), (0, 12))],
        "chests": [(-23, 0, False), (23, 0, True)],
        "stageName": "Keepers of the Scales",
        "clearMessage": "The scales stir.",
        "guardians": [
            {
                "name": "Jackal Warden",
                "kind": "champion",
                "body": "minotaur",
                "tint": "#3c3222",
                "hpMult": 0.65,
                "sizeMult": 0.72,
                "power": "shockwave",
                "pos": (-11, 7),
            },
            {
                "name": "Arbiter's Guard",
                "kind": "champion",
                "body": "minotaur",
                "tint": "#3c3222",
                "hpMult": 0.65,
                "sizeMult": 0.72,
                "power": "shockwave",
                "pos": (11, 7),
            },
        ],
    },
    {
        "levelNumber": 19,
        "baseFile": "level_07_vali.json",
        "baseGateLevel": 7,
        "outFile": "level_19_forge.json",
        "catalogId": "forge",
        "bossId": "vali",
        "placeName": "The Frozen Forge",
        "gateTitle": "The Hammer Comes Down",
        "shadowName": "The Avenger",
        "hint": "Clear the red ring, then slip through the gap in the ice wave.",
        "biome": {
            "weather": "snow",
            "torches": False,
            "fog": "#8cb2d8",
            "hemiSky": "#d4e8ff",
            "hemiGround": "#4a382c",
            "sun": "#e8f2ff",
            "landmark": None,
        },
        # Room colours only (pale ice blue & molten orange); red danger colour comes from enemies.json
        "colors": {"colour": "#9ad4ff", "dark": "#ff9d3c"},
        "terrain": {"worldSizeMeters": 100.0, "minHeightMeters": 0.0, "maxHeightMeters": 32.0},
        "cave": {"radius": 32.0, "style": "forge", "entryWidth": 5.0, "entryLength": 14.0},
        "start": (0, -42),
        "bossCourt": (0, 12),
        "roads": [((0, -42), (0, -30)), ((0, -30), (0, 0)), ((0, 0), (0, 12))],
        "chests": [(-24, 0, False), (24, 0, True)],
        "stageName": "Guardians of the Frozen Forge",
        "clearMessage": "The ice shatters.",
        "guardians": [
            {
                "name": "Glacier Warden",
                "kind": "golem",
                "body": "frost_golem",
                "tint": None,
                "hpMult": 2.9,
                "sizeMult": 1.15,
                "power": "shockwave",
                "pos": (-11, 7),
            },
            {
                "name": "Rime Sentinel",
                "kind": "golem",
                "body": "frost_golem",
                "tint": None,
                "hpMult": 2.9,
                "sizeMult": 1.15,
                "power": "shockwave",
                "pos": (11, 7),
            },
        ],
    },
    {
        "levelNumber": 20,
        "baseFile": "level_05_raven.json",
        "baseGateLevel": 5,
        "outFile": "level_20_archive.json",
        "catalogId": "archive",
        "bossId": "raven",
        "placeName": "The Archive of Whispers",
        "gateTitle": "Feathers Wait",
        "shadowName": "The Manipulator",
        "hint": "Find the gap in the hanging ring before the feathers fly inward.",
        "biome": {
            "weather": "pages",
            "torches": False,
            "fog": "#120e28",
            "hemiSky": "#584c8c",
            "hemiGround": "#16122c",
            "sun": "#d8d4ff",
            "landmark": None,
        },
        # Room colours only (candle gold & violet-blue); red danger colour comes from enemies.json
        "colors": {"colour": "#ffcf8a", "dark": "#5c4a9e"},
        "terrain": {"worldSizeMeters": 106.0, "minHeightMeters": 0.0, "maxHeightMeters": 36.0},
        "cave": {"radius": 30.0, "style": "archive", "entryWidth": 5.0, "entryLength": 20.0},
        "start": (0, -46),
        "bossCourt": (0, 12),
        "roads": [((0, -46), (0, -28)), ((0, -28), (0, 0)), ((0, 0), (0, 12))],
        "chests": [(-23, -2, False), (23, -2, True)],
        "stageName": "Keepers of the Archive",
        "clearMessage": "The feathers gather.",
        "guardians": [
            {
                "name": "First Archivist",
                "kind": "seer",
                "body": "seer",
                "tint": None,
                "hpMult": 4.0,
                "sizeMult": 2.0,
                "power": None,
                "pos": (-10, 7),
            },
            {
                "name": "Silent Keeper",
                "kind": "seer",
                "body": "seer",
                "tint": None,
                "hpMult": 4.0,
                "sizeMult": 2.0,
                "power": None,
                "pos": (10, 7),
            },
        ],
    },
]


def update_catalog():
    with open(CATALOG_PATH, encoding="utf-8", newline="") as f:
        text = f.read()
    catalog = json.loads(text)
    gates = catalog["gates"]
    changed = False

    for spec in ROOMS:
        template = copy.deepcopy(next(g for g in gates if g["levelNumber"] == spec["baseGateLevel"]))
        template.update(
            {
                "levelNumber": spec["levelNumber"],
                "id": spec["catalogId"],
                "name": spec["placeName"],
                "gateTitle": spec["gateTitle"],
                "guardianTitle": spec["shadowName"],
                "shadowName": spec["shadowName"],
                "hint": spec["hint"],
                "layoutDataJson": f"Levels/Data/{spec['outFile']}",
                "alwaysOpen": True,
            }
        )
        existing_idx = next((i for i, g in enumerate(gates) if g["levelNumber"] == spec["levelNumber"]), None)
        if existing_idx is not None:
            gates[existing_idx] = template
        else:
            gates.append(template)
        changed = True

    if changed:
        nl = "\r\n" if "\r\n" in text else "\n"
        with open(CATALOG_PATH, "w", encoding="utf-8", newline=nl) as f:
            json.dump(catalog, f, indent=2, ensure_ascii=False)
        print("levels_catalog.json updated with levels 18, 19, 20")


def main():
    for spec in ROOMS:
        build_level(spec)
    update_catalog()


if __name__ == "__main__":
    main()
