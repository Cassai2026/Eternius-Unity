"""Give the class heroes the sidesteps and spell moves the older heroes have.

Their skeletons differ (names, joint directions, fewer joints), so each joint's turn away from its standing pose is
worked out in the model's own space and applied to the matching joint.   python -I Tools/lend_moves.py FROM.glb TO.glb..."""
import json, struct, sys
import numpy as np

MOVES = ["strafe_left", "strafe_right", "cast_bolt_right", "cast_bolt_left", "cast_volley", "cast_burst", "cast_sky",
         "cast_guard", "cast_lift", "cast_ground", "cast_beam", "cast_power"]
REPLACE = ["idle", "slash", "run", "walk"]  # theirs hold the arms out wide
if "--all" in sys.argv:  # a boss made by rig_boss.py: everything but its death
    sys.argv.remove("--all"); REPLACE += ["cast_a_spell"]
# joint in the class heroes: (joint in the older ones, the joint its direction points at)
MAP = {"Hips": ("Hips", None), "Spine": ("Spine", None), "Spine1": ("Spine2", None), "Head": ("Head", None)}
for s in ("Left", "Right"):
    MAP[s + "Arm"] = (s + "Arm", s + "ForeArm"); MAP[s + "ForeArm"] = (s + "ForeArm", s + "Hand"); MAP[s + "Hand"] = (s + "Hand", None)
    MAP[s + "UpLeg"] = (s + "UpLeg", s + "Leg"); MAP[s + "Leg"] = (s + "Leg", s + "Foot"); MAP[s + "Foot"] = (s + "Foot", None)

def mat(q):
    x, y, z, w = q / np.linalg.norm(q)
    return np.array([[1-2*(y*y+z*z), 2*(x*y-z*w), 2*(x*z+y*w)], [2*(x*y+z*w), 1-2*(x*x+z*z), 2*(y*z-x*w)], [2*(x*z-y*w), 2*(y*z+x*w), 1-2*(x*x+y*y)]])

def quat(m):
    t = np.trace(m)
    if t > 0:
        s = np.sqrt(t + 1) * 2; q = [(m[2,1]-m[1,2])/s, (m[0,2]-m[2,0])/s, (m[1,0]-m[0,1])/s, s/4]
    else:
        i = int(np.argmax(np.diag(m))); j, k = (i+1) % 3, (i+2) % 3
        s = np.sqrt(max(1e-12, 1 + m[i,i] - m[j,j] - m[k,k])) * 2; q = [0, 0, 0, (m[k,j]-m[j,k])/s]
        q[i] = s/4; q[j] = (m[j,i]+m[i,j])/s; q[k] = (m[k,i]+m[i,k])/s
    q = np.array(q); return q / np.linalg.norm(q)

def rot(m):  # the turning part of a matrix that may also scale
    u, _, v = np.linalg.svd(m[:3, :3]); r = u @ v
    return r if np.linalg.det(r) > 0 else u @ np.diag([1, 1, -1]) @ v

def between(a, b):
    a = a / np.linalg.norm(a); b = b / np.linalg.norm(b); v = np.cross(a, b); c = a @ b
    k = np.array([[0, -v[2], v[1]], [v[2], 0, -v[0]], [-v[1], v[0], 0]])
    return np.eye(3) + k + k @ k / (1 + c)

class Model:
    def __init__(self, path):
        b = open(path, "rb").read(); n = struct.unpack("<I", b[12:16])[0]
        self.j = json.loads(b[20:20+n]); self.b = bytearray(b[20+n+8:20+n+8+struct.unpack("<I", b[20+n:24+n])[0]])
        self.nodes = self.j["nodes"]; self.up = {c: i for i, x in enumerate(self.nodes) for c in x.get("children", [])}
        self.short = {x.get("name", "").split(":")[-1]: i for i, x in enumerate(self.nodes)}
        skin = self.j["skins"][0]; ibm = self.read(skin["inverseBindMatrices"]).reshape(-1, 4, 4).transpose(0, 2, 1)
        self.bind = {self.nodes[k]["name"].split(":")[-1]: np.linalg.inv(m) for k, m in zip(skin["joints"], ibm)}
        # the mesh may sit in a turned space: bring the standing pose into the scene's
        self.clips = {a["name"]: a for a in self.j["animations"]}
    def read(self, i):
        a = self.j["accessors"][i]; v = self.j["bufferViews"][a["bufferView"]]; k = {"SCALAR": 1, "VEC3": 3, "VEC4": 4, "MAT4": 16}[a["type"]]
        assert a["componentType"] == 5126 and not v.get("byteStride")
        return np.frombuffer(bytes(self.b), "<f4", k * a["count"], v.get("byteOffset", 0) + a.get("byteOffset", 0)).reshape(-1, k).astype(float)
    def tracks(self, name):
        a = self.clips[name]
        return {(c["target"]["node"], c["target"]["path"]): (self.read(a["samplers"][c["sampler"]]["input"])[:, 0], self.read(a["samplers"][c["sampler"]]["output"])) for c in a["channels"]}
    def pose(self, tracks, t):
        def at(i, path, rest):
            if (i, path) not in tracks: return np.array(self.nodes[i].get(path, rest), float)
            T, V = tracks[(i, path)]; k = int(np.clip(np.searchsorted(T, t) - 1, 0, max(0, len(T) - 2)))
            if len(T) == 1: return V[0]
            f = np.clip((t - T[k]) / max(1e-9, T[k+1] - T[k]), 0, 1); a, b = V[k], V[k+1]
            if path == "rotation" and a @ b < 0: b = -b
            return a * (1 - f) + b * f
        out = {}
        def world(i):
            if i in out: return out[i]
            if "matrix" in self.nodes[i]: m = np.array(self.nodes[i]["matrix"], float).reshape(4, 4).T
            else:
                m = np.eye(4); m[:3, :3] = mat(at(i, "rotation", [0, 0, 0, 1])) * at(i, "scale", [1, 1, 1]); m[:3, 3] = at(i, "translation", [0, 0, 0])
            out[i] = world(self.up[i]) @ m if i in self.up else m
            return out[i]
        for i in range(len(self.nodes)): world(i)
        return out
    def add(self, name, times, tracks):
        def put(arr, kind):
            while len(self.b) % 4: self.b.append(0)
            self.j["bufferViews"].append({"buffer": 0, "byteOffset": len(self.b), "byteLength": arr.nbytes}); self.b.extend(arr.tobytes())
            acc = {"bufferView": len(self.j["bufferViews"]) - 1, "componentType": 5126, "count": len(arr), "type": kind}
            if kind == "SCALAR": acc["min"], acc["max"] = [float(arr.min())], [float(arr.max())]
            self.j["accessors"].append(acc); return len(self.j["accessors"]) - 1
        ti = put(np.asarray(times, "<f4"), "SCALAR"); a = {"name": name, "samplers": [], "channels": []}
        for (node, path), v in tracks.items():
            a["samplers"].append({"input": ti, "output": put(np.asarray(v, "<f4"), "VEC4" if path == "rotation" else "VEC3"), "interpolation": "LINEAR"})
            a["channels"].append({"sampler": len(a["samplers"]) - 1, "target": {"node": node, "path": path}})
        self.j["animations"].append(a); self.clips[name] = a
    def save(self, path):
        self.j["buffers"][0]["byteLength"] = len(self.b); t = json.dumps(self.j, separators=(",", ":")).encode(); t += b" " * (-len(t) % 4); b = bytes(self.b) + b"\0" * (-len(self.b) % 4)
        open(path, "wb").write(struct.pack("<4sII", b"glTF", 2, 28 + len(t) + len(b)) + struct.pack("<I4s", len(t), b"JSON") + t + struct.pack("<I4s", len(b), b"BIN\0") + b)

def palm(m, side):
    """How far round the arm a standing hand's palm faces: 0 is forward, 90 is at the body. Read from the hand's own shape."""
    def acc(i):
        a = m.j["accessors"][i]; v = m.j["bufferViews"][a["bufferView"]]; k = {"VEC3": 3, "VEC4": 4}[a["type"]]
        assert not v.get("byteStride") or v["byteStride"] == k * np.dtype(TYPES[a["componentType"]]).itemsize
        return np.frombuffer(bytes(m.b), TYPES[a["componentType"]], k * a["count"], v.get("byteOffset", 0) + a.get("byteOffset", 0)).reshape(-1, k).astype(float)
    joint = m.j["skins"][0]["joints"].index(m.short[side + "Hand"]); V = []
    for mesh in m.j["meshes"]:
        for p in mesh["primitives"]:
            t = p["attributes"]; w = acc(t["WEIGHTS_0"]); on = (w * (acc(t["JOINTS_0"]) == joint)).sum(1) > 0.6 * w.sum(1)
            V.append(acc(t["POSITION"])[on])
    V = np.vstack(V); line = m.bind[side + "Hand"][:3, 3] - m.bind[side + "ForeArm"][:3, 3]; line /= np.linalg.norm(line)
    c = V - V.mean(0); c = c - np.outer(c @ line, line); n = np.linalg.eigh(c.T @ c)[1][:, 1]  # the way the hand is thinnest
    inward = -np.sign(line[0]) * n[0]
    if inward + 0.5 * n[2] < 0: inward, n = -inward, -n
    return np.degrees(np.arctan2(inward, n[2]))

TYPES = {5121: "u1", 5123: "<u2", 5126: "<f4"}

def lend(src, dst, move):
    S = src.tracks(move); end = max(t[-1] for t, _ in S.values()); times = np.linspace(0, end, max(2, int(round(end * 30)) + 1))
    align = {}
    for b, (a, to) in MAP.items():
        align[b] = between(dst.bind[to][:3, 3] - dst.bind[b][:3, 3], src.bind[to][:3, 3] - src.bind[a][:3, 3]) if to else np.eye(3)
    # the older heroes stand with their palms down and each of these with its own turn of the hand: the upper arm stays as it
    # is, the forearm takes half the turn and the hand all of it, as a real arm does; the hand follows its forearm's line
    def roll(deg, line):  # round the arm's own line, the same way over for both arms
        x, y, z = line / np.linalg.norm(line) * np.sign(line[0]); k = np.array([[0, -z, y], [z, 0, -x], [-y, x, 0]])
        return np.eye(3) + np.sin(np.radians(deg)) * k + (1 - np.cos(np.radians(deg))) * k @ k
    for side in ("Left", "Right"):
        straight = align[side + "ForeArm"]; line = src.bind[side + "Hand"][:3, 3] - src.bind[side + "ForeArm"][:3, 3]; turn = 105 - palm(dst, side)
        align[side + "ForeArm"] = roll(turn / 2, line) @ straight; align[side + "Hand"] = roll(turn, line) @ straight
    order = sorted(MAP, key=lambda b: len(parents(dst, dst.short[b])))
    out = {(dst.short[b], "rotation"): [] for b in order}; hips = []
    still = dst.pose({}, 0)
    tall = dst.bind["Hips"][1, 3] / src.bind["Hips"][1, 3]
    for t in times:
        W = src.pose(S, t); G = {}
        for b in order:
            a = MAP[b][0]; i = dst.short[b]
            G[i] = rot(W[src.short[a]]) @ rot(src.bind[a]).T @ align[b] @ rot(dst.bind[b])
            up = dst.up[i]; q = quat((G[up] if up in G else rot(still[up])).T @ G[i])
            k = out[(i, "rotation")]; k.append(-q if k and k[-1] @ q < 0 else q)
        p = W[src.short["Hips"]][:3, 3] * tall
        hips.append((np.linalg.inv(still[dst.up[dst.short["Hips"]]]) @ np.append(p, 1))[:3])
    out[(dst.short["Hips"], "translation")] = hips
    return times, {k: np.array(v) for k, v in out.items()}

def parents(m, i):
    r = []
    while i in m.up: i = m.up[i]; r.append(i)
    return r

if __name__ == "__main__":
    src = Model(sys.argv[1])
    for path in [p for p in sys.argv[2:] if not p.startswith("--")]:
        dst = Model(path)
        redo = "--redo" in sys.argv  # make the lent moves again
        new = [m for m in MOVES if redo or m not in dst.clips] + REPLACE
        dst.j["animations"] = [a for a in dst.j["animations"] if a["name"] not in new + (["cast"] if "cast_a_spell" in REPLACE else [])]
        worst = 0
        for m in new:
            times, tr = lend(src, dst, m); dst.add(m, times, tr); lent = {k: (times, v) for k, v in tr.items()}; own = src.tracks(m)
            for f in (0, .35, .7): # every limb must point the way the original's does
                A, B = src.pose(own, f * times[-1]), dst.pose(lent, f * times[-1])
                for b, (a, to) in MAP.items():
                    if not to: continue
                    u, v = A[src.short[to]][:3, 3] - A[src.short[a]][:3, 3], B[dst.short[to]][:3, 3] - B[dst.short[b]][:3, 3]
                    worst = max(worst, np.degrees(np.arccos(np.clip(u @ v / np.linalg.norm(u) / np.linalg.norm(v), -1, 1))))
        print(path.split("/")[-1], "added", len(new), "furthest any limb is from the original: %.1f degrees" % worst)
        if new and "--test" not in sys.argv: dst.save(path)
