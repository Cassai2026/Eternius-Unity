"""Writes the big connected levels from the Blender designs, one per line of PLAN. Every older level file stays on disk.
Run from the project folder: python -I Tools/make_journeys.py   (then Tools/make_journey_level.py for level 22)
Each level keeps its own stages, names, guardians and hidden room from the level it follows; only the place is new.

Blender metres are x, y, z-up. In the game a point is (x * WIDER, z, y * WIDER)."""
import copy, glob, json, math, os

ROOT = os.path.join("Assets", "StreamingAssets", "Eternius")
DATA = os.path.join(ROOT, "Levels", "Data")
DESIGNS = os.path.join("Tools", "journey_designs")  # copies that match the models in Models/Journey
WIDER = 1.25
K = 2 * 1.6  # what the loader multiplies by when a level has tiles, and the hidden room is one

# level: design, boss title kept from the old file, or a new name
PLAN = {1: "jungle_ruin", 2: "drowned_temple", 3: "desert_temple", 4: "bone_forest", 5: "living_library", 6: "throne_hall",
        7: "frozen_lake", 8: "storm_peak", 9: "sky_platform", 10: "volcano", 11: "sleeping_titan", 12: "gods_market",
        13: "gods_chessboard", 14: "void", 21: "great_tree", 23: "mirror_realm", 26: "clockwork_moon", 28: "deep_cave"}
RENAME = {26: "The Clockwork Moon"}
# what leads into each: the longer designs have room for more
TINT = {"jungle_ruin": (.64, .88, .576), "desert_temple": (1.44, .992, .608), "living_library": (.576, .48, .88), "frozen_lake": (.88, 1.2, 1.52),
        "sky_platform": (1.28, 1.36, 1.52), "sleeping_titan": (.768, .96, .736), "drowned_temple": (.48, .88, .96), "bone_forest": (.992, .704, .544),
        "throne_hall": (.8, .672, .8), "storm_peak": (.48, .528, .8), "volcano": (.8, .48, .416), "gods_market": (1.12, .8, .64),
        "gods_chessboard": (1.12, 1.12, 1.2), "mirror_realm": (.8, .96, 1.2), "great_tree": (.672, .88, .512), "void": (.64, .4, .96),
        "clockwork_moon": (.88, .8, .64), "deep_cave": (.672, .608, .8)}
# fog, sun, light from above, glow, what the gates are made of, fog density, weather (None keeps the old), exposure
LOOK = {"jungle_ruin": ("#1c3a2a", "#fff0c8", "#cfe6cc", "#7dffa0", "Root", .0060, "fireflies", .35),
        "drowned_temple": ("#0e4048", "#d8fff6", "#b8e4e6", "#4fe8e0", "Water", .0066, None, .35),
        "desert_temple": ("#6a4a2a", "#ffe2b0", "#f0d8b4", "#ffb850", "Sand", .0055, None, .3),
        "bone_forest": ("#4a1f16", "#ffc89a", "#e8b8a0", "#ff7a3a", "Fire", .0060, None, .35),
        "living_library": ("#2c2148", "#ffe0b8", "#c8bce8", "#ffc060", "Shadow", .0060, None, .4),
        "throne_hall": ("#3a2238", "#ffd8b0", "#dcc4d8", "#ffb050", "Fire", .0060, None, .4),
        "frozen_lake": ("#3a5c78", "#f2f8ff", "#d4e6f8", "#8fe4ff", "Ice", .0060, None, .2),
        "storm_peak": ("#26324e", "#dfe6ff", "#c0cce8", "#ffd070", "Storm", .0060, None, .4),
        "sky_platform": ("#5c7088", "#fff4dc", "#e6f0ff", "#ffe08a", "Light", .0045, None, .1),
        "volcano": ("#4a1608", "#ffb888", "#e8ac98", "#ff6a20", "Fire", .0060, "embers", .4),
        "sleeping_titan": ("#1f4a3c", "#f4ffd8", "#c4e6d4", "#6affb0", "Root", .0060, None, .35),
        "gods_market": ("#523420", "#ffdcae", "#ecd0b4", "#ff9a40", "Sand", .0058, None, .3),
        "gods_chessboard": ("#3c4254", "#fff6e0", "#d8dcea", "#b8d4ff", "Light", .0055, None, .25),
        "void": ("#2a1450", "#e4d0ff", "#c4b0ec", "#c070ff", "Shadow", .0060, None, .4),
        "great_tree": ("#264a34", "#fff2c0", "#d0e6c4", "#ffd870", "Root", .0058, "leaves", .35),
        "mirror_realm": ("#2c4664", "#f0f6ff", "#cce0f4", "#90dcff", "Ice", .0060, "snow", .25),
        "clockwork_moon": ("#2c2c40", "#fff0d0", "#d0d0e4", "#ffd47a", "Storm", .0055, "sunmotes", .4),
        "deep_cave": ("#1c1c34", "#ccd4ff", "#b4b8dc", "#6ab8ff", "Shadow", .0062, None, .5)}
HIDE = {"gods_market": ["rock_autumn_tree", "rock_bush", "rock_fallen_log", "rock_tree_stump"]}  # no woodland in Set's desert
# how far out each kind of piece can be walked, and how far to the edge where the next piece begins
SIZE = {"platform_round_medium": (11, 12.7), "platform_round_large": (20.5, 23.5), "cave_pillar_platform": (6.8, 8.2), "platform_two_level": (14.6, 19)}
SPOTS = {"packs": [(.12, 0), (.62, 75), (.62, -75), (.6, 25)], "guardians": [(.6, 20), (.62, -60), (.64, 100)],
         "wells": [(.78, 55), (.78, -55), (.74, 120)], "lights": [(.78, 85), (.78, -85), (.6, 0)]}
ARENA = {"volcano": 2.0, "living_library": 1.7, "void": 1.7, "mirror_realm": 1.5, "great_tree": 1.7, "throne_hall": 1.6, "clockwork_moon": 1.3,
         "bone_forest": 1.35, "storm_peak": 1.2, "sky_platform": .62, "gods_market": .68, "frozen_lake": .7, "desert_temple": .8}  # their own colours, evened out
MIDDLE = {"great_tree"}  # something stands in the middle of these arenas, so the fight is between it and the way in
NUDGE = {(1, 0, "lights", 0): (.55, 115), (11, 2, "wells", 0): (.6, 100), (11, 2, "wells", 1): (.7, -100)}  # off a rock


def write(path, data):
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        json.dump(data, f, indent=1)


def at(p, y, k=K):
    return [round(-p[0] * WIDER / k, 3), round(y, 2), round(p[1] * WIDER / k, 3)]


def real(p):
    return [round(p[0] * WIDER, 2), round(p[1] * WIDER, 2)]


class Site:
    def __init__(self, kind, pos, before, after, radius=None, floor=None):
        self.kind, self.x, self.y, self.z = kind, pos[0], pos[1], pos[2] if floor is None else floor
        self.r, self.edge = (radius, radius) if radius else SIZE[kind]
        self.out = math.atan2(after[1] - pos[1], after[0] - pos[0]) if after else math.atan2(pos[1] - before[1], pos[0] - before[0])
        self.back = math.atan2(before[1] - pos[1], before[0] - pos[0]) if before else self.out + math.pi

    def spot(self, share, degrees):
        """A place on it: 0 degrees faces the way on. On a raised middle the near ones go on top."""
        if self.kind == "platform_two_level":
            if share < .5:
                return self.polar(share * 10, self.out + math.radians(degrees)), self.z + 2.4
            if 60 <= abs(degrees) < 115:
                degrees *= .42  # the stairs come up at the sides
            return self.polar(14.6, self.out + math.radians(degrees)), self.z
        return self.polar(self.r * share, self.out + math.radians(degrees)), self.z

    def polar(self, r, a):
        return self.x + math.cos(a) * r, self.y + math.sin(a) * r

    def gate(self):
        x, y = real(self.polar(self.edge, self.out))
        return [x, y, round(90 - math.degrees(self.out), 1), 13, self.z]

    def stairs(self, ways):
        """Up to the raised middle, on the sides furthest from the ways in and out."""
        def clear(a):
            return min(abs((a - w + math.pi) % (2 * math.pi) - math.pi) for w in (self.out, self.back))
        best = max((i * math.pi / 36 for i in range(72)), key=clear)
        turns = [best] + ([best + math.pi] if ways > 1 and clear(best + math.pi) > .6 else [])
        return [real(self.polar(8.6, a)) + real(self.polar(17, a)) + [self.z, 2.42] for a in turns]


def room(old):
    """The hidden room of the older level: its floor, chests, dressing and the two shimmers."""
    far = lambda p: abs(p[0]) > 450
    tiles = [t for t in old["tiles"] if far(t["posMeters"]) and any(p.get("secret") and abs(p["toPosMeters"][0] - t["posMeters"][0]) < 20 for p in old["portals"])]
    near = lambda p: any(abs(p[0] - t["posMeters"][0]) < 20 for t in tiles)
    return tiles, [c for c in old["chests"] if near(c["posMeters"])], [m for m in old.get("extraModels") or [] if near(m["posMeters"])], \
        [p for p in old["portals"] if p.get("secret") and near(p["toPosMeters"])], [p for p in old["portals"] if p.get("secret") and near(p["posMeters"])]


def hide_room(level, old, doors):
    """doors: for each hidden room, where its shimmer stands and where you come back to."""
    tiles, chests, dressing, ins, outs = room(old)
    level.update({"tiles": tiles, "tileSizeMeters": old["tileSizeMeters"], "extraModels": dressing, "portals": []})
    level["chests"] += chests
    for way_in, (door, back) in zip(ins, doors):
        way_out = next(p for p in outs if abs(p["posMeters"][0] - way_in["toPosMeters"][0]) < 20)
        level["portals"] += [dict(way_in, posMeters=door), dict(way_out, toPosMeters=back)]


def build(number, design):
    files = [f for f in glob.glob(os.path.join(DATA, f"level_{number:02d}_*.json"))
             if not f.endswith("_journey.json") and '"secret": true' in open(f, encoding="utf-8").read()]
    old = json.load(open(files[0], encoding="utf-8"))
    pieces = json.load(open(os.path.join(DESIGNS, f"arena_{design}_layout.json"), encoding="utf-8"))["pieces"]
    size = json.load(open(os.path.join(DESIGNS, "arenas.json"), encoding="utf-8"))[f"arena_{design}"]
    name = lambda p: os.path.basename(p["file"]).replace(".glb", "")
    walk = [p for p in pieces if p["what"] == "walk" and not name(p).startswith("causeway")]
    arena = next(p for p in pieces if p["what"] == "arena")
    cave = [p for p in walk if "chamber" in name(p) or "tunnel" in name(p)]
    first = next(i for i, p in enumerate(walk) if "stepping" in name(p))
    chain, side = [p for p in walk[:first] if p not in cave], walk[first:]
    court_y = arena["position"][2] + size["floor"] * arena["scale"]
    court_r = size["floor_radius"] * arena["scale"]

    sites, chain = [], chain + [arena]
    for i, p in enumerate(chain):
        if p is arena:
            sites.append(Site("arena", p["position"], chain[i - 1]["position"], None, min(court_r * .8, 17), court_y))
        elif name(p) in SIZE:
            before = chain[i - 1]["position"] if i else (cave[0]["position"] if cave else None)
            sites.append(Site(name(p), p["position"], before, chain[i + 1]["position"]))
    start, court = sites[0], sites[-1]
    large = next(s for s in sites if s.kind == "platform_round_large")
    two = [s for s in sites if s.kind == "platform_two_level"]
    pillars = [s for s in sites if s.kind == "cave_pillar_platform"]
    last = [s for s in sites if s.kind == "platform_round_medium"][-1]

    stages = copy.deepcopy(old["stages"])
    if number == 21:  # asked for longer
        more = copy.deepcopy(stages[0])
        more.update({"name": "The Root Stair", "clearMessage": "The roots draw back. The way climbs on."})
        for g, n in zip(more["guardians"], ("Root Stalker", "Stair Warden")): g["name"] = n
        more["guardians"] = more["guardians"][:1]
        stages.insert(2, more)
    order = {4: [start, large, (two or [last])[0], court], 5: [start, large, (two or [pillars[1]])[0], last, court],
             6: [start, pillars[0], large, pillars[1], last, court]}[len(stages)]
    for i, (st, site) in enumerate(zip(stages, order)):
        st.update({"index": i, "opensBarrierIndex": -1 if site is court else i})
        for kind, spots in SPOTS.items():
            things = st.get(kind) or []
            if kind == "packs" and site.r < 8: things = things[:1]
            for thing, (share, turn) in zip(things, spots):
                share, turn = NUDGE.get((number, i, kind, things.index(thing)), (share, turn))
                if site is court and design in MIDDLE: share, turn = max(share, .75), 180 + (turn or 12) * .7
                p, y = site.spot(share, turn)
                thing["posMeters"] = at(p, y)
            st[kind] = things[:len(spots)]
        if st["kind"] == "hold" and st.get("holdCircle"):
            hold = st["holdCircle"]
            p, y = site.spot(.05, 0)
            hold.update({"posMeters": at(p, y), "radiusMeters": round(min(8.5, site.r * WIDER * .85) / K, 3)})
            hold["spawnPointsMeters"] = [at(*site.spot(.8, a)) for a in (40, -40)]

    gates = [s.gate() for s in order[:-1]]
    isle = Site("platform_two_level", side[-1]["position"], side[-2]["position"], None)
    stairs = [s for t in two for s in t.stairs(2)] + isle.stairs(1)
    lamps = []
    if cave:
        tunnel, chamber = next(p for p in cave if "tunnel" in name(p))["position"], next(p for p in cave if "chamber" in name(p))["position"]
        s = 1 if chamber[0] > 0 else -1
        lamps = [real(p) + [0] for p in [(chamber[0] - 12 * s, chamber[1] - 5), (chamber[0] + 10 * s, chamber[1] + 6), (tunnel[0] - 5.4 * s, tunnel[1] - 3), (tunnel[0] + 5.6 * s, tunnel[1] + 4)]]
        begin, yaw = (chamber[0], chamber[1]), math.atan2(tunnel[1] - chamber[1], tunnel[0] - chamber[0])
    else:
        begin, yaw = start.polar(start.r * .92, start.out + math.pi), start.out

    kept = [c for c in old["chests"] if abs(c["posMeters"][0]) < 450]
    homes = [(large, .82, 150), (order[-2], .8, 145), (start, .8, 140), (large, .82, -150)]
    chests = []
    for c, (site, share, turn) in zip(kept, homes):
        p, y = site.spot(share, turn)
        chests.append(dict(c, posMeters=at(p, y), rotYDeg=0))
    chests.append({"posMeters": at((isle.x, isle.y), isle.z + 2.4), "rotYDeg": 0, "rare": True, "gear": False})

    level = {k: v for k, v in old.items() if k not in ("tiles", "portals")}
    fog, sun, sky, glow, element, thick, weather, shine = LOOK[design]
    level["biome"] = dict(old["biome"], fog=fog, sun=sun, **({"weather": weather} if weather else {}))
    t = [v / (sum(TINT[design]) / 3) for v in TINT[design]]
    tint = [round((.72 + .28 * v) * (.72 if design == "sky_platform" else .62), 3) for v in t]
    if number in RENAME: level.update({"placeName": RENAME[number], "gateTitle": RENAME[number]})
    level.update({
        "journey": {"model": f"Models/Journey/{design}.glb", "walk": f"Models/Journey/{design}_walk.glb", "wider": WIDER, "tint": tint,
                    "fog": fog, "fogDensity": thick, "sun": sun, "sky": sky, "glow": glow, "element": element, "exposure": shine, "arenaLight": ARENA.get(design, 0),
                    "court": real((court.x, court.y)) + [round(court_y, 2)], "hide": HIDE.get(design), "stairs": stairs, "lamps": lamps, "gates": gates},
        "start": {"posMeters": at(begin, 0), "yawDeg": round(math.degrees(yaw) - 90, 1)},
        "bossCourt": {"posMeters": at(court.polar(12.5, court.out + math.pi) if design in MIDDLE else (court.x, court.y), court_y), "radiusMeters": 11},
        "roadSegmentsMeters": [[at(begin, 0), at((start.x, start.y), 0)]], "barriers": [], "buildings": [], "props": [], "trees": [], "clutter": [],
        "fenceSegmentsMeters": [], "plazas": [], "ponds": [], "wells": [], "chests": chests, "stages": stages})
    doors = [(at(isle.polar(14.5, isle.out), isle.z), at(isle.polar(14.5, isle.out + .55), isle.z)),
             (at(start.polar(start.r * .85, start.out + 2.2), start.z), at(start.polar(start.r * .6, start.out + 2.6), start.z))]
    hide_room(level, old, doors)
    file = f"level_{number:02d}_journey.json"
    write(os.path.join(DATA, file), level)
    print(number, design, len(stages), "stages; hidden rooms", len(level["tiles"]))
    return file


if __name__ == "__main__":
    made = {n: build(n, d) for n, d in PLAN.items()}
    path = os.path.join(ROOT, "Data", "levels_catalog.json")
    with open(path, encoding="utf-8", newline="") as f:
        text = f.read()
    catalog = json.loads(text)
    for g in catalog["gates"]:
        if g["levelNumber"] in made:
            g["layoutDataJson"] = "Levels/Data/" + made[g["levelNumber"]]
            if g["levelNumber"] in RENAME: g["name"] = RENAME[g["levelNumber"]]
    with open(path, "w", encoding="utf-8", newline="") as f:
        json.dump(catalog, f, indent=2 if "\n " in text else None, ensure_ascii=False)
