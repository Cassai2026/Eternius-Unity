"""Writes levels 22-31: ten arena levels, each four separate rooms joined by portals.
Run from the project folder: python -I Tools/make_arena_levels.py
Positions below are in game metres; the level files store half of that with x mirrored.
When Tripo arena floors arrive, put their model names in FLOORS and run again."""
import json, os

ROOT = os.path.join("Assets", "StreamingAssets", "Eternius")
TILE = 40.0

# floor models that exist now, with the walkable circle as a share of the tile
FLOORS = {"ring": ("Models/Tripo/et_terrain_boss_arena.glb", 0.39),
          "isle": ("Models/Tripo/et_terrain_floating_island.glb", 0.39),
          "beach": ("Models/Tripo/et_terrain_beach.glb", 0.40)}

# the Tripo arena floors, with the walkable circle measured from each model
FLOORS.update({k: (f"Models/Tripo/et_arena_{k}.glb", r) for k, r in
               {"frozen_lake": 0.39, "volcano": 0.35, "desert_temple": 0.355, "jungle_ruin": 0.35, "deep_cave": 0.35,
                "sky_platform": 0.42, "void": 0.37, "drowned_temple": 0.37, "storm_peak": 0.375, "throne_hall": 0.36}.items()})
CHOSEN = [["volcano", "volcano", "throne_hall", "volcano"], ["frozen_lake", "frozen_lake", "storm_peak", "frozen_lake"],
          ["void", "void", "storm_peak", "void"], ["drowned_temple", "jungle_ruin", "drowned_temple", "drowned_temple"],
          ["sky_platform"] * 4, ["desert_temple"] * 4, ["deep_cave", "deep_cave", "throne_hall", "deep_cave"],
          ["jungle_ruin", "void", "jungle_ruin", "void"], ["storm_peak", "drowned_temple", "storm_peak", "storm_peak"],
          ["throne_hall", "throne_hall", "volcano", "throne_hall"]]
WALL_PIECE = {"fire": "et_piece_fire_wall", "ice": "et_ice_wall", "void": "et_piece_void_wall"}

# how many times wider than tall each scenery piece is, so none comes out enormous
SHAPE = {"volcano": 1.5, "lava_river": 2.8, "snow_gorge": 1.6, "waterfall": 1.4, "crystal_spire": 1.0, "canyon": 1.4,
         "mossy_boulders": 1.6, "floating_island": 1.2, "dead_tree_cliff": 1.4, "mine_entrance": 1.1}

# name, gate title, boss and sky id, wall, four (floor, tint, height), scenery, room names, keeper names
ARENAS = [
    ("The Ember Crown", "Where the Mountain Burns", "iblis", "fire",
     [("isle", "#8a5a48", 0), ("ring", "#ffb090", 6), ("isle", "#6e3a30", 14), ("ring", "#ff9070", 24)],
     ["volcano", "lava_river"], ["The Ash Step", "The Cinder Court", "The Flame Shelf", "The Burning Crown"],
     ["Cinder Brute", "Ash Howler", "Magma Warden", "Flame Keeper", "Flame Seer"]),
    ("The Frozen Throne", "Where Breath Turns to Glass", "vali", "ice",
     [("isle", "#b8dcff", 0), ("beach", "#c8e8ff", -4), ("isle", "#9cc8ff", 8), ("ring", "#a8d8ff", 18)],
     ["snow_gorge", "waterfall"], ["The White Path", "The Frozen Shore", "The Glass Shelf", "The Winter Throne"],
     ["Rime Brute", "Frost Howler", "Glacier Warden", "Winter Keeper", "Winter Seer"]),
    ("The Void Gate", "Where Nothing Looks Back", "apep", "void",
     [("ring", "#c0a0ff", 0), ("isle", "#7a5ab0", 10), ("ring", "#9070d0", 20), ("ring", "#d0b0ff", 34)],
     ["crystal_spire", "canyon"], ["The First Silence", "The Hollow Isle", "The Unmade Court", "The Eye of the Void"],
     ["Void Brute", "Null Howler", "Rift Warden", "Gate Keeper", "Gate Seer"]),
    ("The Drowned Cove", "Where the Tide Keeps Secrets", "jormungandr", "stone",
     [("beach", "#ffffff", 0), ("beach", "#b0d8d0", 2), ("isle", "#80b0b0", 8), ("ring", "#80c0c0", 4)],
     ["waterfall", "mossy_boulders"], ["The Wet Sand", "The Wreck Shore", "The Green Rock", "The Serpent's Floor"],
     ["Tide Brute", "Reef Howler", "Shell Warden", "Deep Keeper", "Deep Seer"]),
    ("The Sky Shelves", "Where the Ground Lets Go", "horus", "stone",
     [("isle", "#ffffff", 0), ("isle", "#fff0d0", 14), ("isle", "#f0e0ff", 28), ("ring", "#ffe8b0", 44)],
     ["floating_island", "canyon"], ["The Low Shelf", "The Wind Shelf", "The High Shelf", "The Sun Court"],
     ["Shelf Brute", "Gale Howler", "Cloud Warden", "Sun Keeper", "Sun Seer"]),
    ("The Burning Sands", "Where the Desert Bites", "set", "fire",
     [("beach", "#ffd8a0", 0), ("beach", "#ffc080", 3), ("isle", "#d89860", 9), ("ring", "#ffc890", 15)],
     ["canyon", "dead_tree_cliff"], ["The Red Dunes", "The Glass Flats", "The Bone Rock", "The Storm Court"],
     ["Dune Brute", "Sand Howler", "Scorch Warden", "Storm Keeper", "Storm Seer"]),
    ("The Deep Delve", "Where No Lamp Reaches", "anubis", "stone",
     [("isle", "#7a7480", 0), ("ring", "#90807a", -8), ("isle", "#605a70", -16), ("ring", "#a09088", -26)],
     ["mine_entrance", "crystal_spire"], ["The Upper Delve", "The Old Workings", "The Black Ledge", "The Hall of Weighing"],
     ["Pit Brute", "Cave Howler", "Stone Warden", "Delve Keeper", "Delve Seer"]),
    ("The Raven Roost", "Where Memory Nests", "raven", "void",
     [("isle", "#8890a8", 0), ("isle", "#686880", 12), ("ring", "#8888b0", 22), ("ring", "#b0b0e0", 36)],
     ["dead_tree_cliff", "canyon"], ["The Dead Branch", "The Black Perch", "The Whisper Court", "The Raven's Nest"],
     ["Roost Brute", "Dusk Howler", "Feather Warden", "Nest Keeper", "Nest Seer"]),
    ("The Storm Coil", "Where the Rivers Are Held", "vritra", "ice",
     [("beach", "#90b0d0", 0), ("isle", "#7090c0", 7), ("ring", "#90a8e0", 13), ("ring", "#b0c8ff", 22)],
     ["waterfall", "crystal_spire"], ["The Held River", "The Drought Stone", "The Thunder Court", "The Coil"],
     ["Coil Brute", "Rain Howler", "Dam Warden", "Storm Keeper", "Thunder Seer"]),
    ("The Pit of Ten Crowns", "Where Pride Sits Alone", "ravana", "fire",
     [("ring", "#e0a080", 0), ("ring", "#d07060", -6), ("isle", "#a04840", 2), ("ring", "#ff7858", 12)],
     ["lava_river", "volcano"], ["The First Crown", "The Fallen Court", "The Red Shelf", "The Tenth Throne"],
     ["Crown Brute", "Pyre Howler", "Iron Warden", "Throne Keeper", "Throne Seer"]),
]


def at(x, y, z):
    return [round(-x / 2, 3), y, round(z / 2, 3)]


def load(*parts):
    with open(os.path.join(ROOT, *parts), encoding="utf-8") as f:
        return json.load(f)


base = load("Levels", "Data", "level_16_grove.json")
day = load("Levels", "Data", "level_01_janus.json")
catalog_path = os.path.join(ROOT, "Data", "levels_catalog.json")
with open(catalog_path, encoding="utf-8", newline="") as f:
    text = f.read()
catalog = json.loads(text)

for n, (name, title, boss, wall, rooms, sights, places, keepers) in enumerate(ARENAS):
    number = 22 + n
    heights = [r[2] for r in rooms]

    def on(x, z):
        return at(x, heights[round(x / 200)], z)

    tiles = []
    for i, (floor, tint, y) in enumerate(rooms):
        model, ring = FLOORS[CHOSEN[n][i]]
        tiles.append({"model": model, "posMeters": at(i * 200, y, 0), "rotYDeg": 0, "round": ring, "arena": True, "tint": {"sky_platform": "#8a88a0", "frozen_lake": "#aab6c8", "desert_temple": "#bca690"}.get(CHOSEN[n][i], ""),
                      "wall": wall})

    extra = []
    for i in range(4):  # something big to look at beyond each room, a different pairing each time
        for j, (dx, dz, wide) in enumerate([(-19, 40, 24), (21, 46, 30)]):
            sight = sights[(i + j) % 2]
            if j == 0 and wall in WALL_PIECE:  # a run of the element's own wall beyond the room
                extra.append({"name": f"sight_{i}_{j}", "modelPath": f"Models/Tripo/{WALL_PIECE[wall]}.glb",
                              "posMeters": at(i * 200 + dx, heights[i] - 3, 32), "rotYDeg": 200, "targetHeightMeters": 13})
                continue
            extra.append({"name": f"sight_{i}_{j}", "modelPath": f"Models/Tripo/et_{sight}.glb"
                          if sight in ("waterfall", "lava_river", "crystal_spire", "snow_gorge", "mossy_boulders",
                                       "mine_entrance", "dead_tree_cliff") else f"Models/Tripo/et_terrain_{sight}.glb",
                          "posMeters": at(i * 200 + dx, heights[i] - 7, dz), "rotYDeg": 180 + (i * 37 + j * 71) % 90 - 45,
                          "targetHeightMeters": round(wide / SHAPE.get(sight, 1.5), 1)})

    def pack(x, z, size=3):
        return {"posMeters": on(x, z), "size": size, "kinds": None}

    def stage(index, kind, message, wells=(), guardians=(), packs=()):
        return {"index": index, "name": places[index], "kind": kind, "opensBarrierIndex": index if index < 3 else -1,
                "wellHpScale": 1, "lights": [], "wells": [{"posMeters": on(*w)} for w in wells],
                "guardians": [{"name": g[0], "kind": g[1], "hpMult": 3.0, "sizeMult": 1.3, "power": None,
                               "posMeters": on(*g[2])} for g in guardians],
                "holdCircle": None, "packs": list(packs), "clearMessage": message}

    stages = [
        stage(0, "guardians", "The way opens.",
              guardians=[(keepers[0], "brute", (-4, 7)), (keepers[1], "wolf", (4, 8))], packs=[pack(0, 0)]),
        stage(1, "wells", "The wells are broken. The way opens.",
              wells=[(193, 3), (207, 3), (200, 8)], packs=[pack(195, 0), pack(206, 1)]),
        stage(2, "guardians", "The last way opens.",
              guardians=[(keepers[2], "golem", (400, 6))], packs=[pack(394, 0), pack(406, 1)]),
        stage(3, "guardians", "Something vast steps into the ring.",
              guardians=[(keepers[3], "brute", (594, 4)), (keepers[4], "seer", (606, 4))]),
    ]
    portals = [{"posMeters": on(i * 200, 11.5), "toPosMeters": on(i * 200 + 200, -10), "afterStage": i} for i in range(3)]
    # one hidden shimmer in the second room leads to a side room full of chests
    side = heights[1] + 6
    tiles.append({"model": FLOORS["desert_temple"][0], "posMeters": at(1000, side, 0), "rotYDeg": 0, "round": 0.33,
                  "arena": True, "wall": "stone"})
    heights_side = {1000: side}
    portals.append({"posMeters": on(190, -3), "toPosMeters": at(1000, side, -7), "afterStage": -1, "secret": True})
    portals.append({"posMeters": at(1000, side, 8), "toPosMeters": on(194, -3), "afterStage": -1, "secret": True})
    chests = [{"posMeters": on(x, z), "rotYDeg": 0, "rare": rare} for x, z, rare in
              [(-9, -2, False), (409, 6, False), (600, 11, True)]]
    chests += [{"posMeters": at(x, heights_side[1000], z), "rotYDeg": 0, "rare": rare} for x, z, rare in
               [(996, -1, True), (1004, -1, True), (1000, 3, True), (993, 3, False), (1007, 3, False)]]

    level = dict(base)
    level.update({k: day[k] for k in ("biome", "colors")})
    level.update({
        "levelNumber": number, "id": boss, "placeName": name, "gateTitle": name,
        "tileSizeMeters": TILE / 2, "tiles": tiles, "portals": portals,
        "start": {"posMeters": on(0, -10), "yawDeg": 0},
        "bossCourt": {"posMeters": on(600, 4), "radiusMeters": 11},
        "roadSegmentsMeters": [[on(0, -10), on(0, 11)]],  # switches on the extra light for tile levels
        "extraModels": extra, "chests": chests, "stages": stages,
    })
    file = f"level_{number}_arena.json"
    with open(os.path.join(ROOT, "Levels", "Data", file), "w", encoding="utf-8", newline="\n") as f:
        json.dump(level, f, indent=1)

    if not any(g["levelNumber"] == number for g in catalog["gates"]):
        gate = dict(next(g for g in catalog["gates"] if g["levelNumber"] == 16))
        gate.update({"levelNumber": number, "id": f"arena{number}", "name": name, "gateTitle": title,
                     "layoutDataJson": f"Levels/Data/{file}", "alwaysOpen": True})
        catalog["gates"].append(gate)

# each boss keeps the title and story words of its own gate
for n, arena in enumerate(ARENAS):
    own = next(g for g in catalog["gates"] if g["id"] == arena[2])
    gate = next(g for g in catalog["gates"] if g["levelNumber"] == 22 + n)
    gate.update({k: own[k] for k in ("guardianTitle", "shadowName", "mentor", "virtue", "sin") if k in own})

with open(catalog_path, "w", encoding="utf-8", newline="") as f:
    json.dump(catalog, f, indent=2 if "\n " in text else None, ensure_ascii=False)
print("levels 22-31 written")
