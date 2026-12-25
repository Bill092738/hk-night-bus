"""Street modules. Run: blender -b --python-exit-code 1 --python blender/build_modules.py -- assets/modules"""
import math, pathlib, sys
sys.path.insert(0, str(pathlib.Path(__file__).parent))
from kit import Mesh, export

OUT = sys.argv[sys.argv.index("--") + 1]
W = 1.5            # half bay
BUDGET = {"A": 2000, "B": 500}


def ac(m, x, y, z=0.0):
    m.box(x - .33, x + .33, y, y + .42, z, z + .42, "ac", "b")
    m.rect(x - .27, x + .27, y + .06, y + .36, z + .425, "metal_dark")
    m.box(x - .33, x + .33, y - .05, y, z, z + .46, "rust", "b")


def window(m, a, b, c, d, z=-.12, frame="metal_green", mullions=2, transom=True):
    m.rect(a, b, c, d, z, "window", unit=True)
    t = .035
    for i in range(mullions + 1):
        x = a + (b - a) * i / mullions
        m.box(max(a, x - t), min(b, x + t), c, d, z, z + .05, frame, "bud")
    for y in [c, d] + ([c + (d - c) * .7] if transom else []):
        m.box(a, b, max(c, y - t), min(d, y + t), z, z + .055, frame, "blr")


def cage(m, a, b, c, d, z, mat="metal", bars=7):
    """Welded 'flower' cage bolted over a window."""
    t = .012
    for i in range(bars + 1):
        x = a + (b - a) * i / bars
        m.box(x - t, x + t, c, d, z - .02, z, mat, "bud")
    for y in (c, (c + d) / 2, d):
        m.box(a, b, y - t, y + t, z - .02, z, mat, "blr")
        for x in (a, b): m.box(x - t, x + t, y - t, y + t, 0, z, mat, "bf")
    for zz in (z * .33, z * .66):
        for x in (a, b): m.box(x - t, x + t, c, d, zz - t, zz + t, mat, "ud")
    m.box(a, b, c - .02, c, 0, z, "rust", "b")


def awning(m, a, b, y, drop, out, mat):
    m.quad([(a, y - drop, out), (b, y - drop, out), (b, y, 0), (a, y, 0)], mat)
    m.quad([(a, y, -.001), (b, y, -.001), (b, y - drop, out), (a, y - drop, out)], mat)
    m.quad([(a, y - drop - .12, out), (b, y - drop - .12, out), (b, y - drop, out), (a, y - drop, out)], mat)


def pipe(m, x, h, r=.045, z=.07, mat="rust"): m.tube((x, 0, z), (x, h, z), r, mat, 5)


def slab(m, h=3.2, out=.10): m.box(-W, W, h - .16, h, 0, out, "concrete", "blr")


def floor_a():
    m = Mesh(); h = (-1.0, .72, .95, 2.45)
    m.wall(-W, W, 0, 3.2, [h], "tile"); window(m, *h, mullions=3); slab(m)
    m.box(-1.08, .8, .87, .95, 0, .14, "concrete", "b"); ac(m, 1.12, 1.0); pipe(m, -1.38, 3.2)
    return m


def floor_b():
    """Balcony enclosed with green steel casements."""
    m = Mesh(); z = .75
    m.box(-W, W, 0, .12, 0, z, "concrete", "b"); m.box(-W, W, 3.08, 3.2, 0, z, "concrete", "b")
    m.box(-1.45, 1.45, .12, 1.0, 0, z, "wall", "bud")
    m.rect(-1.45, 1.45, 1.0, 3.08, z - .06, "window", unit=True)
    for i in range(6): x = -1.42 + 2.84 * i / 5; m.box(x - .03, x + .03, 1.0, 3.08, z - .06, z, "metal_green", "bud")
    for y in (1.0, 2.4, 3.05): m.box(-1.45, 1.45, y - .03, y + .03, z - .06, z + .01, "metal_green", "b")
    for s in (-1, 1): m.box(min(s * 1.45, s * W), max(s * 1.45, s * W), .12, 3.08, 0, z, "wall", "bud")
    ac(m, .85, .35, z)
    return m


def floor_c():
    m = Mesh(); a, b = (-1.15, -.2, .95, 2.35), (.25, 1.2, .95, 2.35)
    m.wall(-W, W, 0, 3.2, [a, b], "wall"); slab(m)
    window(m, *a); window(m, *b); awning(m, -1.25, -.1, 2.62, .3, .55, "awning"); awning(m, .15, 1.3, 2.62, .3, .55, "awning_red")
    ac(m, -.68, .42); pipe(m, 1.38, 3.2)
    return m


def shutter_front(m, a, b, top):
    for i in range(12):
        y0, y1 = top * i / 12, top * (i + 1) / 12
        m.quad([(a, y0, -.16), (b, y0, -.16), (b, y1 - .03, -.12), (a, y1 - .03, -.12)], "shutter")
        m.quad([(a, y1 - .03, -.12), (b, y1 - .03, -.12), (b, y1, -.16), (a, y1, -.16)], "metal_dark")


def fascia(m, mat="concrete"):
    m.box(-W, W, 2.75, 3.6, 0, .34, mat, "b")


def ground_shutter():
    m = Mesh(); h = (-1.35, 1.35, 0, 2.7)
    m.wall(-W, W, 0, 2.8, [h], "tile", .16); shutter_front(m, *h[:2], 2.7); fascia(m)
    return m


def ground_shop():
    """Open shopfront; the room behind is a painted-depth surface drawn by the window shader."""
    m = Mesh(); h = (-1.38, 1.38, 0, 2.7)
    m.wall(-W, W, 0, 2.8, [h], "tile", .5, "metal"); m.rect(*h, -.5, "shop", unit=True); fascia(m)
    for x in (-.46, .46): m.box(x - .025, x + .025, 0, 2.7, -.3, -.25, "metal", "bud")
    m.box(-1.3, 1.3, 2.62, 2.68, -.1, .0, "em_white", "bu"); awning(m, -1.45, 1.45, 2.78, .28, .95, "awning_red")
    m.box(-1.3, -.55, 0, .75, -.15, .35, "cloth_b", "bd"); m.box(-.5, .1, 0, .5, -.1, .3, "rust", "bd")
    return m


def ground_stair():
    """Tenement staircase door: steel gate, letter boxes, one bulb."""
    m = Mesh(); h = (-.55, .55, 0, 2.4)
    m.wall(-W, W, 0, 3.6, [h], "tile", .8, "wall"); m.rect(*h, -.8, "shop", unit=True)
    for i in range(8): x = -.52 + 1.04 * i / 7; m.box(x - .012, x + .012, 0, 2.4, -.1, -.07, "metal", "bud")
    for i in range(3):
        for j in range(4): m.box(.72 + i * .22, .9 + i * .22, 1.1 + j * .2, 1.27 + j * .2, 0, .08, "metal_green", "b")
    m.box(-.18, .18, 2.52, 2.62, 0, .14, "em_warm", "b")
    return m


def roof():
    m = Mesh(); m.box(-W, W, 0, 1.0, -.2, 0, "wall"); m.box(-W, W, 1.0, 1.08, -.25, .06, "concrete")
    m.tube((-.8, 1, -.8), (-.8, 3.2, -.8), .025, "metal_dark", 4)
    for i in range(4): m.box(-1.4 + .1 * i, -.2 - .1 * i, 2.3 + .25 * i, 2.33 + .25 * i, -.81, -.79, "metal_dark")
    m.box(.2, 1.3, .3, 2.0, -2.4, -1.2, "concrete")
    return m


def walled_a():
    m = Mesh(); h = (-1.2, .75, .85, 2.4)
    m.wall(-W, W, 0, 3.2, [h], "wall"); window(m, *h, mullions=3, frame="metal")
    cage(m, -1.32, .87, .72, 2.55, .72, bars=8); awning(m, -1.42, .97, 2.9, .22, .85, "awning")
    m.box(-1.0, -.6, .74, 1.15, .2, .55, "cloth_b"); m.box(-.4, .1, .74, .98, .15, .6, "rust")
    ac(m, 1.15, 1.7); pipe(m, 1.4, 3.2); pipe(m, 1.27, 3.2, .03, .05, "metal"); slab(m, out=.05)
    return m


def walled_b():
    """Illegal balcony boxed in with corrugated sheet."""
    m = Mesh(); z = .85
    m.box(-1.42, 1.3, .05, .15, 0, z, "rust", "b")
    m.box(-1.4, 1.28, .15, 1.15, 0, z, "shutter", "bud"); m.box(-1.4, 1.28, 2.5, 3.0, 0, z, "shutter", "bd")
    m.rect(-1.4, 1.28, 1.15, 2.5, z - .05, "window", unit=True)
    for i in range(5): x = -1.38 + 2.64 * i / 4; m.box(x - .03, x + .03, 1.15, 2.5, z - .05, z, "metal", "bud")
    for s in (-1.4, 1.22): m.box(s, s + .06, 1.15, 2.5, 0, z - .04, "metal", "bud")
    m.rect(-W, W, 0, 3.2, 0, "wall"); pipe(m, 1.41, 3.2); ac(m, -.7, .3, z)
    return m


def walled_c():
    """Two mean windows, laundry on a pole, a tangle of pipes."""
    m = Mesh(); a, b = (-1.2, -.35, 1.0, 2.3), (.2, 1.0, 1.0, 2.3)
    m.wall(-W, W, 0, 3.2, [a, b], "wall"); window(m, *a, frame="metal"); window(m, *b, frame="metal")
    cage(m, .1, 1.1, .9, 2.4, .4, bars=5)
    m.tube((-1.3, .85, .0), (-1.3, .95, 1.05), .015, "metal", 4); m.tube((-.2, .85, .0), (-.2, .95, 1.05), .015, "metal", 4)
    for i, c in enumerate(("cloth_a", "cloth_b", "cloth_c", "cloth_b")):
        x = -1.24 + i * .26; y = .1 + .12 * (i % 2)
        for p in ([(x, y, .6 + i * .1), (x + .2, y, .6 + i * .1), (x + .2, .9, .6 + i * .1), (x, .9, .6 + i * .1)],): m.quad(p, c); m.quad(p[::-1], c)
    pipe(m, 1.2, 3.2); pipe(m, 1.32, 3.2, .06, .09); pipe(m, -.08, 3.2, .035, .05, "metal"); m.tube((-W, 2.75, .08), (W, 2.85, .08), .04, "rust", 5)
    ac(m, -.75, 2.42)
    return m


def walled_ground_a():
    m = Mesh(); h = (-1.3, .9, 0, 2.5)
    m.wall(-W, W, 0, 3.6, [h], "concrete", .16); shutter_front(m, *h[:2], 2.5)
    for i, x in enumerate((1.05, 1.18, 1.34)): pipe(m, x, 3.6, .035 + .012 * i, .07)
    m.box(-W, W, 2.85, 3.5, 0, .22, "rust", "b")
    return m


def walled_ground_b():
    m = Mesh(); h = (-1.25, 1.0, 0, 2.5)
    m.wall(-W, W, 0, 3.6, [h], "concrete", .45); m.rect(*h, -.45, "shop", unit=True)
    m.box(-1.0, .7, 2.38, 2.44, -.2, -.12, "em_white", "bu"); pipe(m, 1.2, 3.6); pipe(m, 1.36, 3.6, .06)
    m.box(-W, W, 2.85, 3.5, 0, .22, "metal", "b"); m.box(.2, .9, 0, .9, -.1, .3, "rust", "bd")
    return m


def walled_roof():
    m = Mesh(); m.box(-W, W, 0, .8, -.15, 0, "concrete"); m.box(-1.3, .4, 0, 2.3, -2.6, -.7, "shutter")
    for i, x in enumerate((-1.2, -.5, .3, .9, 1.3)):
        hh = 2.2 + (i * 7 % 5) * .5; m.tube((x, .5, -.4), (x, hh, -.4), .018, "metal_dark", 4)
        for k in range(3): m.box(x - .45 + k * .08, x + .45 - k * .08, hh - .2 - k * .22, hh - .18 - k * .22, -.41, -.39, "metal_dark")
    return m


def lamp():
    """Sodium street lamp: pole at the kerb, arm reaching 1.3 m over the road (+Z)."""
    m = Mesh(); m.tube((0, 0, 0), (0, 1.0, 0), .10, "metal", 8); m.tube((0, 1.0, 0), (0, 6.7, 0), .06, "metal", 8)
    m.tube((0, 6.7, 0), (0, 7.05, 1.0), .04, "metal", 6); m.box(-.14, .14, 6.92, 7.08, .85, 1.55, "metal"); m.box(-.11, .11, 6.86, 6.92, .95, 1.5, "em_sodium", "u")
    return m


def umbrella():
    """Held at the origin, shaft up +Y: eight ribs, the cloth dipping between them."""
    m = Mesh(); top, r, n = .98, .54, 8
    m.tube((0, -.10, 0), (0, top + .05, 0), .008, "metal", 6); m.tube((0, -.14, 0), (0, .04, 0), .016, "metal_dark", 6)
    def at(k, t):
        a = math.pi * k / n; rib = k % 2 == 0; R = r * math.sin(t * 1.25) / math.sin(1.25) * (1 if rib else .955)
        return (R * math.cos(a), top - .25 * (1 - math.cos(t * 1.25)) / (1 - math.cos(1.25)) + (0 if rib else .022 * t), -R * math.sin(a))
    for k in range(2 * n):
        for j in range(4): m.quad([at(k, j / 4), at(k, (j + 1) / 4), at(k + 1, (j + 1) / 4), at(k + 1, j / 4)], "umbrella")
    for k in range(0, 2 * n, 2): m.tube((0, top - .30, 0), tuple(c * .98 if i != 1 else c - .01 for i, c in enumerate(at(k, .55))), .004, "metal", 3)
    return m


ALL = {"tl_floor_a": (floor_a, "floor", ["old"]), "tl_floor_b": (floor_b, "floor", ["old"]), "tl_floor_c": (floor_c, "floor", ["old"]),
       "tl_ground_shutter": (ground_shutter, "ground", ["old"]), "tl_ground_shop": (ground_shop, "ground", ["old"]),
       "tl_ground_stair": (ground_stair, "ground", ["old"]), "tl_roof": (roof, "roof", ["old"]),
       "wl_floor_a": (walled_a, "floor", ["walled"]), "wl_floor_b": (walled_b, "floor", ["walled"]), "wl_floor_c": (walled_c, "floor", ["walled"]),
       "wl_ground_a": (walled_ground_a, "ground", ["walled"]), "wl_ground_b": (walled_ground_b, "ground", ["walled"]),
       "wl_roof": (walled_roof, "roof", ["walled"]), "lamp": (lamp, "prop", ["street"]),
       "umbrella": (umbrella, "prop", ["people"])}

for name, (fn, kind, tags) in ALL.items():
    mesh = fn()
    assert mesh.tris() <= BUDGET["B"], f"{name}: {mesh.tris()} triangles, over the B-tier budget"
    export(mesh, name, OUT, {"type": kind, "tags": tags, "tier": "B", "faces": ["front"], "weight": 1.0})
