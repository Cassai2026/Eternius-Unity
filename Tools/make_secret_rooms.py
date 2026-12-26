"""Gives every level's hidden room its own look, its own treasure layout and one chest that holds gear.
Run from the project folder, after any other level script: python -I Tools/make_secret_rooms.py
Safe to run again: it replaces what it made last time."""
import glob, json, os

DATA = os.path.join("Assets", "StreamingAssets", "Eternius", "Levels", "Data")
T, S, P, K, N = "Models/Tripo/et_", "Models/Scenery/", "Models/Props/", "Packs/KayKitDungeon/", "Packs/QuaterniusNature/"

# name, floor, walkable share, wall, centrepiece (model, height, turn), dressing [(model, dx, dz, height, turn)]
ROOMS = {
    "blade": ("The Blade Vault", "arena_throne_hall", 0.36, "stone", (T + "weapon_eternius_last_blade.glb", 11, 90),
              [(P + "gothic_statue.glb", -7, 6, 5, 20), (P + "gothic_statue.glb", 7.5, 8, 5, -20), (K + "sword_shield_gold.gltf.glb", -4, 7, 2, 180)]),
    "crystal": ("The Crystal Grotto", "arena_deep_cave", 0.35, "void", (T + "crystal_spire.glb", 7, 0),
                [(S + "crystal_v0.glb", -8, 4, 3, 40), (S + "crystal_v1.glb", 8, 3, 3.5, 200), (S + "crystal_v2.glb", -5, 8, 4, 90), (S + "crystal_v0.glb", 9, -4, 2, 10)]),
    "hoard": ("The Sunken Hoard", "arena_drowned_temple", 0.37, "stone", (S + "coil_v0.glb", 5, 0),
              [(K + "chest_gold.glb", -4, 8, 1.6, 200), (K + "barrel_large.gltf.glb", -8, 2, 1.8, 0), (K + "barrel_large.gltf.glb", -9, 0, 1.8, 50), (S + "column_v2.glb", 8.5, 1, 4, 0), (S + "column_v0.glb", -8, 6, 6, 0)]),
    "forge": ("The Forgotten Forge", "arena_volcano", 0.35, "fire", (T + "forge.glb", 7, 180),
              [(S + "anvil_v0.glb", -4, 3, 1.2, 30), (S + "brazier_v0.glb", -8, 1, 2, 0), (S + "brazier_v1.glb", 8.5, 0, 2, 0), (T + "weapon_flaming_greatsword.glb", 5, 8.5, 5, 0)]),
    "cache": ("The Smuggler's Cache", "arena_storm_peak", 0.375, "stone", (T + "market_stall.glb", 4.5, 180),
              [(K + "crates_stacked.gltf.glb", -5, 6, 2.4, 20), (K + "crates_stacked.gltf.glb", 5, 8.5, 2, 70), (K + "keg.gltf.glb", -8, 3, 1.6, 0), (P + "wooden_barrels_01.glb", 9, 1, 1.6, 40), (S + "campfire_v0.glb", 5, -5, 0.8, 0)]),
    "garden": ("The Moonlit Garden", "arena_jungle_ruin", 0.35, "stone", (S + "pavilion_v0.glb", 6, 0),
               [(N + "CommonTree_1.gltf", -9, 5, 7, 0), (N + "TwistedTree_1.gltf", 9.5, 8, 7, 90), (N + "Bush_Common.gltf", -6, 7, 1.4, 0), (N + "Bush_Common.gltf", 9, 0, 1.2, 60), (N + "Bush_Common.gltf", -9, -3, 1.3, 120)]),
    "crypt": ("The Frozen Crypt", "arena_frozen_lake", 0.39, "ice", (S + "tomb_v0.glb", 3.5, 180),
              [(P + "gothic_statue.glb", -6, 8, 5.5, 15), (S + "tomb_v1.glb", -8, 2, 2, 90), (S + "tomb_v1.glb", 9, 1, 2, 270), (S + "crystal_v1.glb", 5, 9.5, 4, 0)]),
    "sky": ("The Broken Sky", "arena_sky_platform", 0.42, "", (S + "arch_v0.glb", 6.5, 0),
            [(S + "column_v0.glb", -8, 6, 6, 0), (S + "column_v2.glb", 9, 8, 3, 0), (S + "column_v1.glb", -9, -2, 5, 0), (S + "broken_v0.glb", 9, -2, 2.5, 60)]),
    "tomb": ("The Buried Tomb", "arena_desert_temple", 0.33, "stone", (S + "lm_anubis_v0.glb", 7, 180),
             [(S + "obelisk_v0.glb", -7, 6, 6, 0), (S + "obelisk_v1.glb", 8, 8.5, 6, 0), (S + "torch_v0.glb", -4, 3, 2, 0), (S + "brazier_v2.glb", 8, -1, 2, 0)]),
    "shrine": ("The Storm Shrine", "arena_storm_peak", 0.375, "ice", (T + "weapon_electric_trident.glb", 11, 90),
               [(S + "stone_v0.glb", -7, 6, 4, 0), (S + "stone_v1.glb", 8, 9, 4, 30), (S + "stone_v2.glb", -9, 0, 3.5, 60), (S + "stone_v0.glb", 9.5, 0, 3.5, 120)]),
    "nameless": ("The Nameless Place", "arena_void", 0.37, "void", (S + "throne_v0.glb", 6, 180),
                 [(P + "horse_statue_01.glb", -7, 5, 4, 120), (P + "horse_statue_01.glb", 8.5, 8.5, 4, 240), (S + "spike_v0.glb", -9, 0, 4, 0), (S + "spike_v1.glb", 9.5, 0, 4, 0)]),
    "island": ("The Fallen Island", "terrain_floating_island", 0.39, "", (N + "TwistedTree_1.gltf", 9, 0),
               [(P + "rock_07.glb", -8, 5, 2.5, 0), (S + "cairn_v0.glb", 8.5, 8, 2, 0), (P + "tree_stump_01.glb", -8, -1, 1.2, 0), (S + "sword_v0.glb", 9, 0, 2.5, 20)]),
    "warcamp": ("The Lost Warcamp", "terrain_boss_arena", 0.39, "fire", (T + "wall_tower.glb", 8, 0),
                [(K + "banner_shield_yellow.gltf.glb", -5, 8, 3.5, 180), (S + "campfire_v0.glb", -5, -1, 1, 0), (K + "crates_stacked.gltf.glb", -8, 4, 2.2, 0), (S + "sword_v1.glb", 8.5, 1, 2.5, 0), (S + "sword_v2.glb", 9, -2, 2.5, 40)]),
}
# these floors come out far too bright on their own
TINTS = {"arena_sky_platform": "#8a88a0", "arena_frozen_lake": "#aab6c8", "arena_desert_temple": "#bca690", "terrain_floating_island": "#8c9684", "terrain_beach": "#b8b0a4"}
# which room each level hides: never the look of its own level, and never the same as its neighbours
PLAN = {1: "blade", 2: "forge", 3: "crystal", 4: "garden", 5: "cache", 6: "crypt", 7: "sky", 8: "tomb", 9: "nameless", 10: "hoard",
        11: "island", 12: "shrine", 13: "warcamp", 14: "blade", 21: "crypt nameless", 22: "garden", 23: "forge", 24: "cache", 25: "crystal",
        26: "warcamp", 27: "hoard", 28: "sky", 29: "tomb", 30: "island", 31: "crypt", 33: "shrine"}
# where the ordinary chests stand; the one with gear is always in front of the centrepiece
SPOTS = [[(-4, 0), (4, 0), (-6, -3), (6, -3)], [(-9, -5), (9, -5), (-3, -1), (3, -1)],
         [(-6, 2), (-8, -1), (-8, -4), (-6, -6.5)], [(5, 2), (8, -4), (-5, 2), (-8, -4)]]


def at(x, y, z):
    return [round(-x / 2, 3), y, round(z / 2, 3)]


def far(pos):
    return abs(pos[0]) > 450


for number, keys in PLAN.items():
    files = [f for f in glob.glob(os.path.join(DATA, f"level_{number:02d}_*.json")) if '"journey"' not in (text := open(f, encoding="utf-8").read()) and '"secret": true' in text]
    assert len(files) == 1, (number, files)
    with open(files[0], encoding="utf-8") as f:
        level = json.load(f)
    level["extraModels"] = [m for m in level.get("extraModels") or [] if not m["name"].startswith("sight_secret")]
    hidden = [t for t in level["tiles"] if far(t["posMeters"]) and any(p["secret"] and abs(p["toPosMeters"][0] - t["posMeters"][0]) < 20
                                                                       for p in level["portals"] if p.get("secret"))]
    keys = keys.split()
    assert len(hidden) == len(keys), (number, len(hidden))
    for tile, key in zip(hidden, keys):
        name, floor, ring, wall, centre, dressing = ROOMS[key]
        cx, y = -tile["posMeters"][0] * 2, tile["posMeters"][1]
        for old in ("tint", "wall", "arena", "skew", "grow"): tile.pop(old, None)
        tile.update({"model": f"{T}{floor}.glb", "round": ring, "arena": True, "rotYDeg": 0})
        if wall: tile["wall"] = wall
        if floor in TINTS: tile["tint"] = TINTS[floor]
        if key == "cache": tile["tint"] = "#d8a878"  # lamplit, so it is not the storm shrine again
        flip = -1 if number % 2 else 1  # every other one is laid out the other way round
        for i, (model, dx, dz, height, turn) in enumerate([(centre[0], 0, 7.5, centre[1], centre[2])] + dressing):
            solid = "rock" if i == 0 or height > 2.2 else "small"
            level["extraModels"].append({"name": f"sight_secret_{solid}", "modelPath": model, "posMeters": at(cx + dx * flip, y, dz),
                                         "rotYDeg": turn * flip, "targetHeightMeters": round(height / 1.6, 2)})
        for p in level["portals"]:
            if not p.get("secret"): continue
            if abs(-p["toPosMeters"][0] * 2 - cx) < 40:
                p["toPosMeters"] = at(cx, y, -7)
                p["title"] = name
            elif abs(-p["posMeters"][0] * 2 - cx) < 40:
                p["posMeters"] = at(cx + 6 * flip, y, 4.5)
        chests = [c for c in level["chests"] if abs(-c["posMeters"][0] * 2 - cx) < 40]
        chests.sort(key=lambda c: (not c.get("gear", False), not c["rare"]))
        for i, c in enumerate(chests):
            dx, dz = (0, 3) if i == 0 else SPOTS[number % 4][i - 1]
            c.update({"posMeters": at(cx + dx * flip, y, dz), "rotYDeg": 0})
            if i == 0: c.update({"rare": True, "gear": True})
    with open(files[0], "w", encoding="utf-8", newline="\n") as f:
        json.dump(level, f, indent=1)
    print(number, ", ".join(ROOMS[k][0] for k in keys))
