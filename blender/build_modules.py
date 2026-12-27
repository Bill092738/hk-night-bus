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
    m.quad([(a, y - .02, 0), (b, y - .02, 0), (b, y - drop - .02, out), (a, y - drop - .02, out)], mat)      # the underside, a cloth's thickness lower
    m.quad([(a, y - drop - .12, out), (b, y - drop - .12, out), (b, y - drop, out), (a, y - drop, out)], mat)


def pipe(m, x, h, r=.045, z=.07, mat="rust"): m.tube((x, 0, z), (x, h, z), r, mat, 5)


def slab(m, h=3.2, out=.10): m.box(-W, W, h - .16, h, 0, out, "concrete", "blr")


def floor_a():
    m = Mesh(); h = (-1.0, .72, .95, 2.45)
    m.wall(-W, W, 0, 3.2, [h], "tile"); window(m, *h, mullions=3); slab(m)
    m.box(-1.08, .8, .87, .95, 0, .14, "concrete", "b"); ac(m, 1.12, 1.0); pipe(m, -1.38, 3.2)
    return m


def floor_b(glass="window"):
    """Balcony enclosed with green steel casements. With panes for glass one sees through: there has to be a room behind it."""
    m = Mesh(); z = .75
    m.box(-W, W, 0, .12, 0, z, "concrete", "b"); m.box(-W, W, 3.08, 3.2, 0, z, "concrete", "b")
    m.box(-1.45, 1.45, .12, 1.0, 0, z, "wall", "bud")
    m.rect(-1.45, 1.45, 1.0, 3.08, z - .06, glass, unit=True)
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


def floor_d():
    """Open balcony, a metre deep: parapet, rail, washing and pots."""
    m = Mesh(); z = 1.0; door, win = (-1.15, -.35, .14, 2.35), (.0, 1.15, .95, 2.35)
    m.wall(-W, W, 0, 3.2, [door, win], "wall"); window(m, *door, mullions=1); window(m, *win)
    m.box(-W, W, 0, .14, 0, z, "concrete", "b"); m.box(-W, W, .14, .78, z - .08, z, "wall", "d")
    for s in (-1, 1): m.box(*sorted((s * W, s * (W - .07))), .14, .78, 0, z - .08, "wall", "bd")
    m.box(-W, W, .98, 1.03, z - .06, z - .01, "metal_green", "b")
    for i in range(5): x = -1.4 + 2.8 * i / 4; m.box(x - .015, x + .015, .78, .98, z - .05, z - .02, "metal_green", "ud")
    m.tube((-1.4, 2.55, .75), (.9, 2.55, .75), .015, "metal", 4)
    for i, c in enumerate(("cloth_b", "cloth_a", "cloth_b", "cloth_c")):
        x = -1.25 + i * .42; m.quad([(x, 1.75 + .1 * (i % 2), .75), (x + .3, 1.75 + .1 * (i % 2), .75), (x + .3, 2.54, .75), (x, 2.54, .75)], c)
    for x in (.75, 1.1): m.box(x - .1, x + .1, .78, .95, z - .24, z - .06, "rust", "d"); m.ball((x, 1.06, z - .15), .15, .14, .12, "metal_green", 6, 3)
    ac(m, .55, 2.42); pipe(m, -1.42, 3.2)
    return m


def floor_e():
    """Ribbon windows between bands of concrete, with an eyebrow over the glass."""
    m = Mesh(); h = (-W, W, .95, 2.5)
    m.box(-W, W, 0, .95, -.12, .14, "wall", "bd"); m.box(-W, W, 2.5, 3.2, -.12, .02, "wall", "bu"); m.box(-W, W, 2.55, 2.67, .02, .48, "concrete", "b")
    window(m, *h, mullions=5, frame="metal"); m.box(-W, -W + .12, .95, 2.5, -.1, .10, "concrete", "bud"); m.box(-W, W, .89, .95, .14, .22, "concrete", "b")
    ac(m, -.62, .30, .14); ac(m, .88, .30, .14)
    return m


def floor_f():
    """The inside of a light well: bathroom panes, drains and machines."""
    m = Mesh(); a, b = (-1.0, -.45, 1.35, 2.15), (.45, 1.0, 1.35, 2.15)
    m.wall(-W, W, 0, 3.2, [a, b], "tile"); window(m, *a, mullions=1, transom=False, frame="metal"); window(m, *b, mullions=1, transom=False, frame="metal")
    for x, r in ((-.16, .07), (.02, .055), (.17, .04)): pipe(m, x, 3.2, r, .10)
    for s in (-1, 1): m.tube((s * .72, .75, .08), (.02, .45, .10), .035, "rust", 5); m.tube((s * .72, 1.35, .07), (s * .72, .75, .08), .03, "rust", 5)
    ac(m, -1.05, .28); ac(m, 1.05, 2.4); m.box(-W, W, 3.08, 3.2, 0, .06, "concrete", "b")
    return m


def stair_tower():
    """Open staircase: half landings staggered against the floors, a bulb on every one."""
    m = Mesh()
    m.rect(-W, W, 0, 3.2, -1.3, "concrete")
    for s in (-1, 1): m.quad([(s * 1.3, 0, 0), (s * 1.3, 0, -1.3), (s * 1.3, 3.2, -1.3), (s * 1.3, 3.2, 0)][::s], "wall"); m.box(*sorted((s * 1.3, s * W)), 0, 3.2, -.1, .08, "wall", "bud")
    m.box(-.08, .08, 0, 3.2, -.1, .08, "wall", "bud")
    for x0, x1, y in ((-1.3, -.08, 0), (.08, 1.3, 1.6)):
        m.box(x0, x1, y, y + .95, -.06, .10, "wall", ""); m.box(x0, x1, y + .95, y + 1.0, -.09, .13, "concrete", ""); m.box(x0, x1, y - .12, y, -1.3, -.06, "concrete", "b")
        m.box((x0 + x1) / 2 - .07, (x0 + x1) / 2 + .07, y + 1.45, y + 1.56, -1.28, -1.16, "em_warm", "b")
    for y0, y1, z in ((0, 1.6, -.95), (1.6, 3.2, -.45)):
        a, b = ((-.5, y0), (.5, y1)) if z < -.6 else ((.5, y0), (-.5, y1))
        for d in (0, .16): m.quad([(a[0], a[1] - d, z - .22), (b[0], b[1] - d, z - .22), (b[0], b[1] - d, z + .22), (a[0], a[1] - d, z + .22)], "concrete")
        m.quad([(a[0], a[1] - .16, z + .22), (b[0], b[1] - .16, z + .22), (b[0], b[1], z + .22), (a[0], a[1], z + .22)], "concrete")
    pipe(m, 1.4, 3.2, z=.14)
    return m


def oriel():
    """Bay window with slanting cheeks."""
    m = Mesh(); z = .75; P = [(-1.3, 0), (-.85, z), (.85, z), (1.3, 0)]
    m.rect(-W, W, 0, 3.2, 0, "tile")
    for (x0, z0), (x1, z1) in zip(P, P[1:]):
        q = lambda y0, y1, mat, d=0, uv=None: m.quad([(x0, y0, z0 - d), (x1, y0, z1 - d), (x1, y1, z1 - d), (x0, y1, z0 - d)], mat, uv)
        q(.45, 1.0, "wall"); q(1.0, 2.55, "window", .04, [(0, 1), (1, 1), (1, 0), (0, 0)]); q(2.55, 2.85, "wall")
        n = 3 if z0 == z1 else 1
        for i in range(n + 1): x, zz = x0 + (x1 - x0) * i / n, z0 + (z1 - z0) * i / n; m.box(x - .03, x + .03, 1.0, 2.55, zz - .06, zz + .01, "metal_green", "bud")
        for y in (1.0, 2.1, 2.55): m.tube((x0, y, z0), (x1, y, z1), .03, "metal_green", 4)
    m.quad([(x, .45, zz) for x, zz in P[::-1]], "concrete"); m.quad([(x, 2.85, zz) for x, zz in P], "concrete"); ac(m, 0, .5, z)
    m.box(-W, W, 3.04, 3.2, 0, .10, "concrete", "blr"); pipe(m, -1.4, 3.2)
    return m


def escape():
    """Steel fire escape bolted on in front of a floor: a landing and one flight up."""
    m = Mesh(); z = 1.05
    m.box(-1.45, 1.45, -.03, .03, .05, z, "metal", "b")
    for x in (-1.45, -.5, .5, 1.45): m.tube((x, 0, z), (x, 1.0, z), .02, "metal", 4)
    for y in (.5, 1.0):
        m.tube((-1.45, y, z), (1.45, y, z), .018, "metal", 4)
        for s in (-1, 1): m.tube((s * 1.45, y, .05), (s * 1.45, y, z), .018, "metal", 4)
    a, b = (-1.15, 0), (1.15, 3.2)
    for zz in (.42, .92): m.tube((a[0], a[1], zz), (b[0], b[1], zz), .045, "metal", 4); m.tube((a[0], a[1] + .9, zz), (b[0], b[1] + .9, zz), .015, "metal", 4)
    for i in range(1, 13): t = i / 13; x, y = a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t; m.quad([(x - .11, y, .92), (x + .11, y, .92), (x + .11, y, .42), (x - .11, y, .42)], "metal")
    for x in (-1.3, 1.3): m.tube((x, -.6, .02), (x, 0, z - .1), .025, "metal", 4)
    return m


def canopy():
    """Concrete canopy over the shops."""
    m = Mesh(); m.box(-W, W, 3.57, 3.69, 0, 1.25, "concrete", "blr"); m.box(-W, W, 3.50, 3.72, 1.21, 1.27, "wall", "blr"); m.box(-.05, .05, 3.40, 3.57, 0, 1.1, "concrete", "bu"); return m


def terrace():
    """Low wall where the floors above step back."""
    m = Mesh(); m.box(-W, W, 0, .85, -.14, 0, "wall", "dlr"); m.box(-W, W, .85, .92, -.18, .05, "concrete", "dlr")
    m.box(.3, .8, .0, .7, -.7, -.25, "rust", "d"); m.ball((.55, .95, -.48), .30, .32, .26, "metal_green", 7, 4); m.tube((-1.1, 0, -.5), (-1.1, 2.0, -.5), .02, "metal", 4); m.tube((-1.1, 1.95, -.5), (.1, 1.95, -.5), .015, "metal", 4)
    m.quad([(-.95, 1.2, -.5), (-.4, 1.2, -.5), (-.4, 1.95, -.5), (-.95, 1.95, -.5)], "cloth_b"); return m


def roof_hut():
    """Somebody lives up here too."""
    m = Mesh(); m.box(-W, W, 0, .95, -.2, 0, "wall"); m.box(-W, W, .95, 1.03, -.25, .06, "concrete")
    m.box(-1.35, 1.2, 0, 2.5, -3.2, -.7, "shutter", "df"); m.rect(-1.35, 1.2, 0, 1.2, -.7, "shutter"); m.rect(-1.35, 1.2, 2.2, 2.5, -.7, "shutter"); m.rect(-1.35, 1.2, 1.2, 2.2, -.72, "window", unit=True)
    m.quad([(-1.5, 2.45, -.4), (1.35, 2.45, -.4), (1.35, 2.75, -3.3), (-1.5, 2.75, -3.3)], "rust"); m.tube((1.3, .5, -.5), (1.3, 4.2, -.5), .025, "metal_dark", 4)
    for i in range(5): m.box(.75 + .09 * i, 1.85 - .09 * i, 3.1 + .22 * i, 3.13 + .22 * i, -.51, -.49, "metal_dark")
    return m


def roof_tank():
    """Head of the staircase and the water tanks."""
    m = Mesh(); m.box(-W, W, 0, 1.0, -.2, 0, "wall"); m.box(-W, W, 1.0, 1.08, -.25, .06, "concrete")
    m.box(-1.5, .5, 0, 3.1, -4.2, -1.3, "wall", "d"); m.box(-1.6, .6, 3.1, 3.25, -4.3, -1.2, "concrete", "")
    m.box(-1.3, .3, 3.25, 4.6, -3.9, -1.9, "concrete", "d"); m.box(-.7, -.1, 0, 2.0, -1.3, -1.26, "metal_dark", "b")
    for x in (.8, 1.25): m.tube((x, 0, -1.0), (x, 1.5, -1.0), .03, "metal", 4)
    m.tube((1.02, 1.5, -1.2), (1.02, 2.7, -1.2), .42, "metal", 10); m.tube((.4, 3.9, -1.9), (1.3, .2, -.5), .03, "rust", 4)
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


def walled_b(glass="window"):
    """Illegal balcony boxed in with corrugated sheet. With nothing for glass there has to be a room behind it, and the wall is open."""
    m = Mesh(); z = .85
    m.box(-1.42, 1.3, .05, .15, 0, z, "rust", "b")
    m.box(-1.4, 1.28, .15, 1.15, 0, z, "shutter", "bud"); m.box(-1.4, 1.28, 2.5, 3.0, 0, z, "shutter", "bd")
    if glass == "window":                                    # the room brings its own window, which opens
        m.rect(-1.4, 1.28, 1.15, 2.5, z - .05, glass, unit=True)
        for i in range(5): x = -1.38 + 2.64 * i / 4; m.box(x - .03, x + .03, 1.15, 2.5, z - .05, z, "metal", "bud")
    for s in (-1.4, 1.22): m.box(s, s + .06, 1.15, 2.5, 0, z - .04, "metal", "bud")
    m.rect(-W, W, 0, 3.2, 0, "wall") if glass == "window" else m.wall(-W, W, 0, 3.2, [(-1.4, 1.28, .15, 3.0)], "wall", .05)
    pipe(m, 1.41, 3.2); ac(m, -.7, .3, z)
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
       "tl_floor_b_clear": (lambda: floor_b("pane"), "floor", ["old"]),
       "tl_ground_shutter": (ground_shutter, "ground", ["old"]), "tl_ground_shop": (ground_shop, "ground", ["old"]),
       "tl_ground_stair": (ground_stair, "ground", ["old"]), "tl_roof": (roof, "roof", ["old"]),
       "tl_floor_d": (floor_d, "floor", ["old"]), "tl_floor_e": (floor_e, "floor", ["old"]), "tl_floor_f": (floor_f, "floor", ["old"]), "tl_stair_tower": (stair_tower, "floor", ["old"]),
       "tl_oriel": (oriel, "floor", ["old"]), "tl_escape": (escape, "extra", ["old"]), "tl_canopy": (canopy, "extra", ["old"]), "tl_terrace": (terrace, "roof", ["old"]),
       "tl_roof_hut": (roof_hut, "roof", ["old"]), "tl_roof_tank": (roof_tank, "roof", ["old"]),
       "wl_floor_a": (walled_a, "floor", ["walled"]), "wl_floor_b": (walled_b, "floor", ["walled"]), "wl_floor_c": (walled_c, "floor", ["walled"]),
       "wl_floor_b_clear": (lambda: walled_b(""), "floor", ["walled"]),
       "wl_ground_a": (walled_ground_a, "ground", ["walled"]), "wl_ground_b": (walled_ground_b, "ground", ["walled"]),
       "wl_roof": (walled_roof, "roof", ["walled"]), "lamp": (lamp, "prop", ["street"]),
       "umbrella": (umbrella, "prop", ["people"])}

for name in sys.argv[sys.argv.index("--") + 2:] or ALL:
    fn, kind, tags = ALL[name]
    mesh = fn()
    assert mesh.tris() <= BUDGET["B"], f"{name}: {mesh.tris()} triangles, over the B-tier budget"
    export(mesh, name, OUT, {"type": kind, "tags": tags, "tier": "B", "faces": ["front"], "weight": 1.0})
