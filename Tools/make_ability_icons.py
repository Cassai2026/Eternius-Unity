"""Paints the glowing ability icons, in the same gold ring as ability_medallion_0..5.
Run with Blender: blender -b --python Tools/make_ability_icons.py -- <project folder>"""
import bpy, sys, os, math
import numpy as np
root = sys.argv[sys.argv.index("--") + 1]
UI = os.path.join(root, "Assets/Eternius/Resources/UI")
N = 512
yy, xx = np.mgrid[0:N, 0:N].astype(np.float32)
X, Y = (xx + .5) / N * 2 - 1, (yy + .5) / N * 2 - 1
R = np.hypot(X, Y)
rng = np.random.default_rng(7)

def load(i):
    im = bpy.data.images.load(f"{UI}/ability_medallion_{i}.png"); w, h = im.size
    a = np.array(im.pixels[:], np.float32).reshape(h, w, 4)
    fy, fx = (np.arange(N) + .5) * h / N - .5, (np.arange(N) + .5) * w / N - .5
    y0, x0 = np.clip(np.floor(fy).astype(int), 0, h - 2), np.clip(np.floor(fx).astype(int), 0, w - 2)
    ty, tx = np.clip(fy - y0, 0, 1)[:, None, None], np.clip(fx - x0, 0, 1)[None, :, None]
    g = lambda dy, dx: a[y0 + dy][:, x0 + dx]
    return (g(0, 0) * (1 - tx) + g(0, 1) * tx) * (1 - ty) + (g(1, 0) * (1 - tx) + g(1, 1) * tx) * ty
def save(name, rgb, alpha):
    a = np.dstack([np.clip(rgb, 0, 1), alpha]).astype(np.float32).reshape(N // 2, 2, N // 2, 2, 4).mean((1, 3))
    im = bpy.data.images.new(name, N // 2, N // 2, alpha=True); im.pixels = a.ravel()
    im.filepath_raw = f"{UI}/ability_{name}.png"; im.file_format = "PNG"; im.save()
def noise(cells, seed):
    g = np.random.default_rng(seed).random((cells + 2, cells + 2)); f = (np.stack([Y, X]) * .5 + .5) * cells
    i = np.floor(f).astype(int); t = f - i; t = t * t * (3 - 2 * t); a, b = i
    return ((g[a, b] * (1 - t[1]) + g[a, b + 1] * t[1]) * (1 - t[0]) + (g[a + 1, b] * (1 - t[1]) + g[a + 1, b + 1] * t[1]) * t[0]).astype(np.float32)
def fbm(seed): return sum(noise(4 * 2 ** k, seed + k) / 2 ** k for k in range(4)) / 1.875
WX, WY = fbm(11) - .5, fbm(31) - .5
C = lambda *v: np.array(v, np.float32)
hue = dict(red=C(1, .13, .05), fire=C(1, .36, .06), gold=C(1, .68, .16), green=C(.2, 1, .32), teal=C(.1, .95, .75),
           ice=C(.25, .7, 1), blue=C(.2, .42, 1), violet=C(.62, .22, 1), pink=C(1, .25, .7), steel=C(.6, .75, 1), sand=C(1, .62, .3))

class Icon:
    def __init__(s, col, seed=1, warp=.03):
        s.c = hue[col]; s.x, s.y = X / .8 + WX * warp * 4, Y / .8 + WY * warp * 4
        n = fbm(seed * 50); s.img = s.c * (.035 + .2 * np.clip(1 - R / .85, 0, 1) ** 1.3 * (.35 + n))[..., None]
        s.rng = np.random.default_rng(seed)
    def light(s, d, w, power=1., col=None):   # d: distance from the shape, w: how thick its bright core is
        c = s.c if col is None else hue[col]
        core = np.clip(1.25 - d / np.maximum(w, 1e-3), 0, 1)
        s.img = s.img + power * (c * (.95 * np.exp(-np.maximum(d - w * .6, 0) / .035) + .3 * np.exp(-d / .16))[..., None]
                                 + (core ** 1.4)[..., None] * (c * .35 + .55))
        return s
    def seg(s, a, b, w0, w1=None, **k):
        a, b = np.array(a, float), np.array(b, float); d = b - a; w1 = w0 if w1 is None else w1
        t = np.clip(((s.x - a[0]) * d[0] + (s.y - a[1]) * d[1]) / (d @ d), 0, 1)
        return s.light(np.hypot(s.x - a[0] - d[0] * t, s.y - a[1] - d[1] * t), w0 + (w1 - w0) * t, **k)
    def line(s, pts, w0, w1=None, **k):       # joined pieces, lit once so the joints do not blob
        best, W = None, None; w1 = w0 if w1 is None else w1; n = len(pts) - 1
        for i in range(n):
            a, b = np.array(pts[i], float), np.array(pts[i + 1], float); d = b - a
            t = np.clip(((s.x - a[0]) * d[0] + (s.y - a[1]) * d[1]) / (d @ d + 1e-9), 0, 1)
            q = np.hypot(s.x - a[0] - d[0] * t, s.y - a[1] - d[1] * t); w = w0 + (w1 - w0) * (i + t) / n
            if best is None: best, W = q, w
            else: m = q - w < best - W; best, W = np.where(m, q, best), np.where(m, w, W)
        return s.light(best, W, **k)
    def poly(s, pts, base, edge=.016, facet=None, **k):   # a solid shape with a lit edge
        p = np.array(pts, float); inside = np.zeros((N, N), bool)
        for i in range(len(p)):
            a, b = p[i - 1], p[i]; cond = (a[1] > s.y) != (b[1] > s.y)
            inside ^= cond & (s.x < (b[0] - a[0]) * (s.y - a[1]) / (b[1] - a[1] + 1e-9) + a[0])
        base = hue[base] if isinstance(base, str) else base
        mid = p.mean(0); shade = .28 + .5 * np.clip(.5 + (s.y - mid[1]) * .8 - (s.x - mid[0]) * (.9 if facet is None else facet), 0, 1.3)
        s.img = np.where(inside[..., None], (base * .75 + .12) * shade[..., None], s.img)
        return s.line(list(p) + [p[0]], edge, **{**dict(power=.55), **k})
    def orb(s, at, r, **k): return s.light(np.maximum(np.hypot(s.x - at[0], s.y - at[1]) - r * .35, 0), r * .65, **k)
    def arc(s, at, rad, a0, a1, w0, w1=None, flat=1., tilt=0., **k):
        t = np.radians(np.linspace(a0, a1, 26)); x, y = np.cos(t) * rad, np.sin(t) * rad * flat; c, q = math.cos(tilt), math.sin(tilt)
        return s.line(np.stack([at[0] + x * c - y * q, at[1] + x * q + y * c], 1), w0, w1, **k)
    def sparks(s, n=26, lo=.2, hi=.95, col=None):
        for _ in range(n):
            a, r = s.rng.random() * 6.283, lo + (hi - lo) * s.rng.random(); w = .005 + .011 * s.rng.random() ** 2
            d = np.hypot(s.x - math.cos(a) * r, s.y - math.sin(a) * r)
            s.img = s.img + ((hue[col] if col else s.c) * .5 + .5) * (np.clip(1.4 - d / w, 0, 1) + .22 * np.exp(-d / .025))[..., None]
        return s
    def bolt(s, a, b, w, rough=.13, forks=2, **k):
        a, b = np.array(a, float), np.array(b, float); pts = [a, b]
        amp = rough * np.linalg.norm(b - a)
        for _ in range(4):
            q = [pts[0]]
            for u, v in zip(pts, pts[1:]):
                d = v - u; perp = np.array([-d[1], d[0]]) / (np.linalg.norm(d) + 1e-9); q += [(u + v) / 2 + perp * amp * (s.rng.random() * 2 - 1), v]
            pts = q; amp *= .55
        s.line(pts, w, w * .55, **k)
        for _ in range(forks):
            i = s.rng.integers(3, 12); d = (b - a) * .3; t = s.rng.choice([-1, 1]) * .7
            e = pts[i] + np.array([d[0] * math.cos(t) - d[1] * math.sin(t), d[0] * math.sin(t) + d[1] * math.cos(t)])
            s.bolt(pts[i], e, w * .4, rough, 0, power=.6, **{q: v for q, v in k.items() if q != "power"})
        return s

rings = [load(i) for i in range(6)]
gold = rings[4]
def finish(name, ic):
    rgb = ic.img if isinstance(ic, Icon) else ic
    if isinstance(ic, Icon): rgb = 1 - np.exp(-1.35 * rgb)
    rgb = rgb * np.clip((.86 - R) * 9 + .25, 0, 1)[..., None]
    m = np.clip((R - .79) * 60, 0, 1)[..., None]            # the old gold ring over the top
    save(name, rgb * (1 - m) + gold[..., :3] * m, gold[..., 3])

def rot(p, a, at=(0, 0), k=1.):
    c, s = math.cos(a), math.sin(a); return [(at[0] + k * (x * c - y * s), at[1] + k * (x * s + y * c)) for x, y in p]
P = {}
# ---- one for each kind of ability
i = Icon("ice", 2, .008)
for k in range(6):
    a = math.radians(90 + 60 * k); v = np.array([math.cos(a), math.sin(a)]); i.seg((0, 0), v * .8, .035, .018)
    for q, l in ((.34, .2), (.56, .17)):
        for sd in (-1, 1): b = a + sd * .95; i.seg(v * q, v * q + np.array([math.cos(b), math.sin(b)]) * l, .02, .008, power=.7)
P["kind_freeze"] = i.orb((0, 0), .1).sparks()
i = Icon("blue", 3, .0); nodes = [(-.72, .42), (-.1, -.02), (.3, .52), (.7, -.42)]
for a, b in zip(nodes, nodes[1:]): i.bolt(a, b, .026, .16, 1)
for q in nodes: i.orb(q, .12)
P["kind_chain"] = i.sparks()
P["strike"] = Icon("gold", 4, 0).bolt((.18, .95), (-.08, -.62), .05, .15, 3).arc((-.08, -.62), .5, 0, 360, .016, flat=.26).arc((-.08, -.62), .28, 0, 360, .014, flat=.26).orb((-.08, -.62), .15).sparks()
i = Icon("fire", 5, .05)
for o, w, p in ((-.24, .03, .5), (-.12, .06, .7), (0, .13, .8), (.12, .06, .7), (.24, .03, .5)): i.seg((-.22 + o * .7, -.26 - o * .7), (.62 + o * .8, .72 - o * .4), w, .006, power=p, col="red" if abs(o) > .2 else "fire")
P["kind_meteor"] = i.orb((-.27, -.3), .3, power=1.1, col="gold").sparks(34)
i = Icon("green", 6, .008)
i.poly([(-.14, .56), (.14, .56), (.14, .14), (.56, .14), (.56, -.14), (.14, -.14), (.14, -.56), (-.14, -.56), (-.14, -.14), (-.56, -.14), (-.56, .14), (-.14, .14)], C(.35, 1, .45), .025, power=.9)
P["kind_heal"] = i.arc((0, 0), .76, 25, 155, .006, .02, power=.7).arc((0, 0), .76, 205, 335, .006, .02, power=.7).sparks(30)
i = Icon("violet", 7, .02)
for a in (22, 41, 60, 79, 98):
    a = math.radians(a - 15); v = np.array([math.cos(a), math.sin(a)]); s0 = np.array([-.55, -.6]); i.seg(s0 + v * .25, s0 + v * 1.1, .004, .042).orb(s0 + v * 1.12, .1)
P["kind_volley"] = i.orb((-.55, -.6), .13).sparks()
i = Icon("violet", 8, .06)
for k, h in enumerate((.35, .62, .8, .7, .86, .58, .4)):
    x = -.66 + k * .22; i.line([(x, -.55), (x + .05, -.2), (x - .04, h * .5), (x + .03, h)], .085, .006, power=.6, col="pink" if k % 2 else "violet")
P["kind_wall"] = i.arc((0, -.58), .8, 0, 360, .02, flat=.17).sparks()
i = Icon("gold", 9, .008); i.arc((-.12, -.42), .72, 172, 40, .004, .05)
i.poly([(.5, -.42), (.24, .14), (.42, .1), (.5, .3), (.62, .06), (.78, .08)], "gold", .02)
P["kind_leap"] = i.arc((.42, -.52), .42, 0, 360, .018, flat=.25).arc((.42, -.52), .22, 0, 360, .014, flat=.25).sparks()
i = Icon("gold", 10, .02)
for k in range(3): y = -.52 + k * .38; i.line([(-.42, y), (0, y + .36), (.42, y)], .032 + .01 * k, power=.55 + .2 * k)
for x, y in ((-.62, -.1), (.62, -.1), (-.76, .15), (.76, .15)): i.seg((x, y - .5), (x, y + .3), .003, .016, power=.6)
P["kind_haste"] = i.sparks()
i = Icon("teal", 11, .03); i.arc((-.36, 0), .62, 0, 360, .022, flat=.36, tilt=1.57, power=.8).arc((.4, 0), .62, 0, 360, .034, flat=.36, tilt=1.57)
for y in (-.26, -.1, .06, .22): i.seg((-.36, y), (.42, y * .8), .004, .022, power=.7)
P["kind_blink"] = i.orb((.42, 0), .16).sparks()
i = Icon("sand", 12, .008)
for a in range(15, 180, 30): v = np.array([math.cos(math.radians(a)), math.sin(math.radians(a))]); i.seg(np.array([0, .42]) + v * .22, np.array([0, .42]) + v * .5, .016, .004, power=.6)
i.poly([(-.24, -.62), (.24, -.62), (.15, .3), (0, .48), (-.15, .3)], "sand", .02).poly([(-.38, -.72), (.38, -.72), (.3, -.58), (-.3, -.58)], "sand", .018)
P["kind_turret"] = i.orb((0, .42), .14).seg((0, .1), (0, -.35), .02, .008).sparks()
i = Icon("gold", 13, .02).seg((-.62, -.52), (1, .84), .07, .13).seg((-.62, -.4), (.8, .95), .012, .02, power=.5, col="fire").seg((-.5, -.6), (1, .66), .012, .02, power=.5, col="fire").orb((-.6, -.5), .24)
for a in (100, 150, 200, 250, 300): v = np.array([math.cos(math.radians(a)), math.sin(math.radians(a))]) * .32; i.seg((-.6, -.5), np.array([-.6, -.5]) + v, .02, .004, power=.6)
P["kind_beam"] = i.sparks()
i = Icon("pink", 14, .008)
for t in (.5, -.55, 1.57): i.arc((0, 0), .74, 0, 360, .012, flat=.34, tilt=t, power=.6)
P["kind_orbit"] = i.orb((0, 0), .2, col="gold").orb((.62, .4), .17).orb((-.6, .42), .17, col="ice").orb((-.02, -.72), .17, col="violet").sparks()
i = Icon("green", 15, .012)
for r, w in ((.78, .03), (.55, .016), (.28, .016)): i.arc((0, -.3), r, 0, 360, w, flat=.42)
for a in range(0, 360, 45): c, q = math.cos(math.radians(a)), math.sin(math.radians(a)); i.seg((c * .58, -.3 + q * .24), (c * .75, -.3 + q * .315), .012, power=.5); i.seg((c * .66, -.3 + q * .28), (c * .66, .1 + q * .28 + .12 * (a % 90 == 0)), .016, .002, power=.55)
P["kind_zone"] = i.sparks()
i = Icon("teal", 16, .012)
for a, b, r in ((-.5, .12, .15), (-.18, .46, .17), (.18, .46, .17), (.5, .12, .15)): i.light(np.maximum(np.hypot((i.x - a) * 1.25, i.y - b) - r, 0), .025)
i.light(np.maximum(np.hypot(i.x * .85, (i.y + .32) * 1.1) - .27, 0), .03)
P["kind_summon"] = i.arc((0, 0), .86, 0, 360, .012, power=.5).sparks()
i = Icon("red", 17, .02)
for t in (0, 2.09, 4.19):
    q = [(math.cos(t + r * 2.4) * (.95 - r), math.sin(t + r * 2.4) * (.95 - r)) for r in np.linspace(0, .62, 16)]; i.line(q, .006, .04, power=.7)
P["kind_drain"] = i.poly([(0, .5), (.13, .2), (.25, -.04), (.24, -.22), (.12, -.36), (0, -.4), (-.12, -.36), (-.24, -.22), (-.25, -.04), (-.13, .2)], "red", .024, power=.9).sparks()
i = Icon("blue", 18, .06)
for x, y, r in ((-.42, .42, .2), (-.12, .56, .26), (.24, .5, .25), (.5, .38, .17), (0, .34, .2)): i.img = i.img + (C(.28, .36, .6) * (np.clip(1 - np.hypot(i.x - x, i.y - y) / (r * 1.5), 0, 1) * (.4 + fbm(77)))[..., None])
for x, e in ((-.42, -.55), (.02, -.75), (.44, -.5)): i.bolt((x, .3), (x - .08, e), .026, .14, 1)
P["kind_storm"] = i.sparks()
# ---- the four classes have their own
i = Icon("red", 21, .02); i.arc((-.35, -.3), 1.0, -12, 92, .004, .004)
t = np.radians(np.linspace(-14, 100, 30)); q = [(-.42 + math.cos(a) * .98, -.42 + math.sin(a) * .98) for a in t]
P["cleaving_line"] = i.line(q[:16], .004, .085).line(q[15:], .085, .004).line([(x * 0.74 - 0.1, y * 0.74 - 0.1) for x, y in q[3:27]], .004, 0.03, power=.5).line([(x * 0.5 - 0.18, y * 0.5 - 0.18) for x, y in q[3:27]], .004, 0.02, power=.5).sparks(30)
i = Icon("green", 22, .008)
for a in (78, 45, 12):
    a = math.radians(a); v = np.array([math.cos(a), math.sin(a)]); s0 = np.array([-.62, -.62]); e = s0 + v * 1.3
    i.seg(s0 + v * .3, e, .016).poly(rot([(.2, 0), (-.06, .11), (0, 0), (-.06, -.11)], a, e), "green", .016)
    for g in (.3, .38, .46):
        for sd in (-1, 1): b = a + sd * 2.6; i.seg(s0 + v * g, s0 + v * g + np.array([math.cos(b), math.sin(b)]) * .13, .012, .004, power=.5)
P["arrow_fan"] = i.sparks()
i = Icon("ice", 23, .008)
for k in range(10):
    a = 6.283 * k / 10 + .2; l = .8 if k % 2 else .58; i.poly(rot([(.2, 0), (.34, .075), (l, 0), (.34, -.075)], a), C(.45, .8, 1), .012)
P["frost_nova"] = i.orb((0, 0), .19).sparks(30)
P["arc_lightning"] = Icon("violet", 24, 0).orb((-.62, -.46), .17).orb((.62, .46), .17).bolt((-.62, -.46), (.62, .46), .034, .2, 2).bolt((-.62, -.46), (.62, .46), .014, .3, 0, power=.7).sparks()
star = [(math.cos(math.radians(90 + 36 * k)) * (.4 if k % 2 == 0 else .17), math.sin(math.radians(90 + 36 * k)) * (.4 if k % 2 == 0 else .17)) for k in range(10)]
i = Icon("blue", 25, .03)
for o in (-.2, 0, .2): i.seg((-.2 + o, -.24 - o), (.68 + o * .5, .74 - o * .3), .07 - abs(o) * .2, .004, power=.7, col="ice" if o else "blue")
i.x, i.y = X / .8, Y / .8
P["falling_star"] = i.poly(rot(star, .25, (-.24, -.28)), "gold", .022, power=.9, col="gold").sparks(30)
i = Icon("gold", 26, .006)
for a in range(0, 360, 30): v = np.array([math.cos(math.radians(a)), math.sin(math.radians(a))]); i.seg(v * .3, v * .92, .022, .003, power=.4)
i.poly(rot([(-.05, -.75), (.05, -.75), (.05, .2), (-.05, .2)], -.6), C(.6, .4, .2), .012).poly(rot([(-.36, .14), (-.3, .48), (.3, .48), (.36, .14)], -.6), C(1, .85, .5), .022)
P["judgment"] = i.sparks()
for n, ic in P.items(): finish(n, ic)
sh = rings[2][..., :3]; grey = sh.mean(2, keepdims=True)
finish("blessed_shield", sh[..., ::-1] * C(1.1, 1, .8)); finish("iron_guard", np.clip(grey * C(1.25, 1.08, 1.0) + (sh - grey) * .12, 0, 1))
print("ICONS", len(P) + 2)
