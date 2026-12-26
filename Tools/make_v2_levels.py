"""Version 2 of levels 1-14: the same stages, keepers and story, on floating platforms joined by portals.
Run from the project folder: python -I Tools/make_v2_levels.py
The classic level files are never written; each gate keeps the old one as "classicLayoutDataJson",
and "python -I Tools/make_v2_levels.py classic" points the game back at them."""
import json, os, sys

ROOT = os.path.join("Assets", "StreamingAssets", "Eternius")
TILE = 40.0

# floor models with the walkable circle as a share of the tile, as in make_arena_levels.py
FLOORS = {"ring": ("et_terrain_boss_arena", 0.39), "isle": ("et_terrain_floating_island", 0.39),
          "beach": ("et_terrain_beach", 0.40)}
FLOORS.update({k: (f"et_arena_{k}", r) for k, r in
               {"frozen_lake": 0.39, "volcano": 0.35, "desert_temple": 0.355, "jungle_ruin": 0.35, "deep_cave": 0.35,
                "sky_platform": 0.42, "void": 0.37, "drowned_temple": 0.37, "storm_peak": 0.375,
                "throne_hall": 0.36}.items()})
TINTS = {"sky_platform": "#50546a", "frozen_lake": "#aab6c8", "desert_temple": "#a89a8c", "jungle_ruin": "#b0bcac", "deep_cave": "#a4a8bc"}
WALL_PIECE = {"fire": "et_piece_fire_wall", "ice": "et_ice_wall", "void": "et_piece_void_wall"}
SHAPE = {"volcano": 1.5, "lava_river": 2.8, "snow_gorge": 1.6, "waterfall": 1.4, "crystal_spire": 1.0, "canyon": 1.4,
         "mossy_boulders": 1.6, "floating_island": 1.2, "dead_tree_cliff": 1.4, "mine_entrance": 1.1}
TERRAIN_SIGHTS = {"volcano", "canyon", "floating_island"}

# level: floors in the order they are crossed (the last is the boss's), wall element, scenery, height of each room
PLANS = {
    1: (["jungle_ruin", "throne_hall", "jungle_ruin", "throne_hall"], "stone", ["dead_tree_cliff", "mossy_boulders"], [0, 4, 9, 15]),
    2: (["drowned_temple", "jungle_ruin", "drowned_temple", "drowned_temple"], "stone", ["waterfall", "mossy_boulders"], [0, -3, -7, -12]),
    3: (["desert_temple", "desert_temple", "desert_temple", "desert_temple"], "stone", ["canyon", "dead_tree_cliff"], [0, 3, 8, 14]),
    4: (["volcano", "throne_hall", "volcano", "throne_hall", "volcano"], "fire", ["lava_river", "crystal_spire"], [0, -5, -10, -16, -22]),
    5: (["deep_cave", "void", "deep_cave", "void", "void"], "void", ["crystal_spire", "dead_tree_cliff"], [0, 8, 16, 24, 34]),
    6: (["throne_hall", "throne_hall", "volcano", "volcano", "throne_hall"], "fire", ["lava_river", "volcano"], [0, 5, 10, 16, 24]),
    7: (["frozen_lake", "frozen_lake", "storm_peak", "frozen_lake", "storm_peak", "frozen_lake"], "ice", ["snow_gorge", "waterfall"], [0, 6, 12, 19, 26, 34]),
    8: (["storm_peak", "drowned_temple", "storm_peak", "storm_peak"], "ice", ["waterfall", "crystal_spire"], [0, 9, 19, 30]),
    9: (["sky_platform", "sky_platform", "sky_platform", "sky_platform"], "stone", ["crystal_spire", "floating_island"], [0, 10, 20, 32]),
    10: (["volcano", "volcano", "throne_hall", "volcano"], "fire", ["volcano", "lava_river"], [0, 6, 14, 24]),
    11: (["jungle_ruin", "drowned_temple", "jungle_ruin", "jungle_ruin"], "stone", ["waterfall", "mossy_boulders"], [0, 5, 2, 10]),
    12: (["desert_temple", "desert_temple", "deep_cave", "desert_temple"], "stone", ["canyon", "dead_tree_cliff"], [0, -6, -13, -21]),
    13: (["sky_platform", "throne_hall", "sky_platform", "sky_platform"], "stone", ["floating_island", "canyon"], [0, 14, 28, 44]),
    14: (["jungle_ruin", "void", "jungle_ruin", "void"], "void", ["dead_tree_cliff", "crystal_spire"], [0, 7, 15, 25]),
}

# the monsters that belong in each place: packs and waves draw only from these
MOBS = {
    1: ["wolf", "spider", "treant_thin", "treant_stump"],   # overgrown road
    2: ["drake", "spider", "seer"],                           # drowned road
    3: ["seer", "spider", "imp", "brute"],                    # desert tombs
    4: ["drake", "imp", "golem", "spider"],                   # burning cavern
    5: ["wraith", "seer", "imp"],                             # shadow archive
    6: ["brute", "seer", "drake", "golem"],                   # palace
    7: ["wolf", "golem", "brute"],                            # frozen forge
    8: ["drake", "golem", "brute"],                           # storm stair
    9: ["seer", "drake", "imp"],                              # sky bridge
    10: ["imp", "drake", "brute", "golem"],                   # cinder court
    11: ["wolf", "spider", "treant_stump", "seer"],           # weeping road
    12: ["seer", "spider", "brute", "imp"],                   # buried road
    13: ["wolf", "golem", "seer"],                            # watcher's road
    14: ["wraith", "wolf", "treant_thin", "spider"],          # last crossroads
}

# rooms with a second arena behind them, through the opening the scenery already has: level -> room -> its floor and
# how far to the right that opening sits. The way on is in the second.
TWINS = {1: {0: ("jungle_ruin", 0.7)}}
BEYOND = 33.5  # metres between the two middles

for _n, _mobs in MOBS.items():
    assert not ("wraith" in _mobs and "golem" in _mobs), f"level {_n}: wraiths and golems do not belong together"

# where things stand in a room, in metres from its middle
LIGHTS = [(-8, 3), (8, 3), (0, 9)]
WELLS = [(-7, 4), (7, 4), (0, 8)]
GUARDIANS = [(-4, 7), (4, 8), (0, 10)]
PACKS = [(0, 6), (-7, 5), (7, 5), (0, 10)]
CHESTS = [(-10, -3), (10, -3), (-10, 8), (10, 8)]


def at(x, y, z):
    return [round(-x / 2, 3), y, round(z / 2, 3)]


def load(*parts):
    with open(os.path.join(ROOT, *parts), encoding="utf-8") as f:
        return json.load(f)


catalog_path = os.path.join(ROOT, "Data", "levels_catalog.json")
with open(catalog_path, encoding="utf-8", newline="") as f:
    text = f.read()
catalog = json.loads(text)
base = load("Levels", "Data", "level_16_grove.json")
classic = len(sys.argv) > 1 and sys.argv[1] == "classic"

for number, (floors, wall, sights, heights) in PLANS.items():
    gate = next(g for g in catalog["gates"] if g["levelNumber"] == number)
    old_file = gate.get("classicLayoutDataJson") or gate["layoutDataJson"]
    if classic:
        gate["layoutDataJson"] = old_file
        continue
    old = load(*old_file.split("/"))
    stages_old = old["stages"]
    assert len(stages_old) == len(floors) == len(heights), (number, len(stages_old))
    last = len(floors) - 1

    def on(x, z):
        return at(x, heights[round(x / 200)], z)

    tiles = []
    for i, floor in enumerate(floors):
        model, ring = FLOORS[floor]
        tiles.append({"model": f"Models/Tripo/{model}.glb", "posMeters": at(i * 200, heights[i], 0), "rotYDeg": 0,
                      "round": ring, "arena": True, "tint": TINTS.get(floor, ""), "wall": wall})

    extra = []
    for i in range(len(floors)):
        for j, (dx, dz, wide) in enumerate([(-19, 40, 24), (21, 46, 30)]):
            sight = sights[(i + j) % 2]
            if j == 0 and wall in WALL_PIECE:
                extra.append({"name": f"sight_{i}_{j}", "modelPath": f"Models/Tripo/{WALL_PIECE[wall]}.glb",
                              "posMeters": at(i * 200 + dx, heights[i] - 3, 32), "rotYDeg": 200, "targetHeightMeters": 13})
                continue
            name = f"et_terrain_{sight}" if sight in TERRAIN_SIGHTS else f"et_{sight}"
            extra.append({"name": f"sight_{i}_{j}", "modelPath": f"Models/Tripo/{name}.glb",
                          "posMeters": at(i * 200 + dx, heights[i] - 7, dz), "rotYDeg": 180 + (i * 37 + j * 71) % 90 - 45,
                          "targetHeightMeters": round(wide / SHAPE.get(sight, 1.5), 1)})

    stages = []
    for i, was in enumerate(stages_old):
        def place(items, slots):
            out = []
            for k, item in enumerate(items or []):
                x, z = slots[k % len(slots)]
                moved = {key: value for key, value in item.items() if key not in ("posWeb", "posMeters")}
                moved["posMeters"] = on(i * 200 + x, z)
                out.append(moved)
            return out

        stage = dict(was)
        stage.update({"index": i, "opensBarrierIndex": i if i < last else -1,
                      "crumbleFloorMeters": 0, "crumbleFloorWebUnits": 0,
                      "lights": place(was["lights"], LIGHTS), "wells": place(was["wells"], WELLS),
                      "guardians": place(was["guardians"], GUARDIANS), "packs": place(was["packs"][:2], PACKS)})  # a platform is small: two groups at a time is a fair fight
        mobs = MOBS[number]
        for j, pack in enumerate(stage["packs"]):
            pack["kinds"] = [mobs[(i + j + k) % len(mobs)] for k in range(3)]
        if was.get("holdCircle"):
            hold = {key: value for key, value in was["holdCircle"].items() if key not in ("posWeb", "posMeters")}
            hold["posMeters"] = on(i * 200, 2)
            if hold.get("waveEnemyKinds"): hold["waveEnemyKinds"] = [k for k in mobs if not k.startswith("treant")]
            hold["spawnPointsMeters"] = [on(i * 200 - 9, 7), on(i * 200 + 9, 7)]
            stage["holdCircle"] = hold
        stages.append(stage)

    twins = TWINS.get(number, {})
    for i, (floor, right) in twins.items():
        model, ring = FLOORS[floor]
        x = i * 200 + right
        tiles.append({"model": f"Models/Tripo/{model}.glb", "posMeters": at(x, heights[i], BEYOND), "rotYDeg": 0,
                      "round": ring, "arena": True, "tint": TINTS.get(floor, ""), "wall": wall, "joins": i + 1})
        for e in extra:  # the view beyond moves out behind the second one
            if e["name"].startswith(f"sight_{i}_"): e["posMeters"][2] += BEYOND / 2
        stage = stages[i]
        own = [dict(p, posMeters=on(x + dx, BEYOND + dz)) for p, (dx, dz) in zip(stage["packs"], [(5, 5), (-6, 4)])]
        stage["packs"] = stage["packs"] + own
        for key in ("lights", "wells", "guardians"):  # the last of whatever has to be done is next door
            if len(stage[key]) > 1: stage[key][-1]["posMeters"] = on(x + 5, BEYOND + 4)

    portals = [{"posMeters": on(i * 200 + (twins[i][1] if i in twins else 0), 11.5 + (BEYOND if i in twins else 0)), "toPosMeters": on(i * 200 + 200, -9), "afterStage": i}
               for i in range(last)]
    # one hidden shimmer in the second room leads to a side room of chests, well away from the rest
    side = heights[1] + 6
    tiles.append({"model": f"Models/Tripo/{FLOORS['desert_temple'][0]}.glb", "posMeters": at(2000, side, 0),
                  "rotYDeg": 0, "round": 0.33, "arena": True, "wall": "stone"})
    portals.append({"posMeters": on(190, -3), "toPosMeters": at(2000, side, -7), "afterStage": -1, "secret": True})
    portals.append({"posMeters": at(2000, side, 8), "toPosMeters": on(194, -3), "afterStage": -1, "secret": True})

    chests = []
    for k, chest in enumerate(old.get("chests") or []):
        x, z = CHESTS[(k // len(floors)) % len(CHESTS)]
        chests.append({"posMeters": on((k % len(floors)) * 200 + x, z), "rotYDeg": 180 if z > 0 else 0,
                       "rare": chest.get("rare", False)})
    chests += [{"posMeters": on(i * 200 + twins[i][1] + 10, BEYOND - 1), "rotYDeg": 270, "rare": True} for i in twins]
    chests += [{"posMeters": at(x, side, z), "rotYDeg": 0, "rare": rare}
               for x, z, rare in [(1997, 0, False), (2003, 0, False), (2000, 3, True)]]

    level = dict(base)
    level.update({k: old[k] for k in ("id", "placeName", "gateTitle", "biome", "colors", "seed") if k in old})
    level.update({
        "levelNumber": number, "tileSizeMeters": TILE / 2, "tiles": tiles, "portals": portals,
        "start": {"posMeters": on(0, -9), "yawDeg": 0},
        "bossCourt": {"posMeters": on(last * 200, 4), "radiusMeters": 11},
        "roadSegmentsMeters": [[on(0, -10), on(0, 11)]],  # switches on the extra light for tile levels
        "barriers": [], "extraModels": extra, "chests": chests, "stages": stages,
    })
    file = f"level_{number:02d}_v2.json"
    with open(os.path.join(ROOT, "Levels", "Data", file), "w", encoding="utf-8", newline="\n") as f:
        json.dump(level, f, indent=1)
    gate["classicLayoutDataJson"] = old_file
    gate["layoutDataJson"] = f"Levels/Data/{file}"

with open(catalog_path, "w", encoding="utf-8", newline="") as f:
    json.dump(catalog, f, indent=2 if "\n " in text else None, ensure_ascii=False)
print("classic levels restored" if classic else "levels 1-14 version 2 written")
