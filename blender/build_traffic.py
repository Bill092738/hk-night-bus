"""Other traffic of about 2005: a light van, a box lorry and a 16-seat public light bus. No maker's shape, badge or livery.
Measures: van 4.70 x 1.70 x 1.97 m, lorry 7.60 x 2.30 x 3.35 m, light bus 6.90 x 2.02 x 2.60 m.
Front faces +Z. Run: blender -b --python-exit-code 1 --python blender/build_traffic.py -- assets/modules"""
import math, pathlib, sys
sys.path.insert(0, str(pathlib.Path(__file__).parent))
from kit import Mesh, export
from build_taxi import lathe_x, cap_x
OUT = sys.argv[sys.argv.index("--") + 1]


def wheel(m, side, x, z, r, w=.19):
    """x: outer face of the tyre."""
    c = side * (x - w / 2); h = w / 2
    lathe_x(m, c, r, z, [(r * .56, -h), (r - .03, -h), (r, -h + .03), (r, h - .03), (r - .03, h), (r * .56, h)], "ext_tyre", 18)
    out = side * h
    lathe_x(m, c, r, z, [(r * .56, out), (r * .50, out - .03 * side), (r * .2, out - .02 * side)], "ext_grey", 14)
    cap_x(m, c, r, z, r * .2, out - .02 * side, "ext_chrome", 10, flip=side < 0)


def side(m, s, hw, z0, z1, y0, y1, mat, arches, r):
    """Side panel with round cut-outs, dark inside."""
    def q(p): m.quad(p if s < 0 else p[::-1], mat)
    z, R = z0, r + .06
    for za in sorted(arches):
        q([(s * hw, y0, z), (s * hw, y0, za - R), (s * hw, y1, za - R), (s * hw, y1, z)])
        for k in range(10):
            a, b = math.pi * (1 - k / 10), math.pi * (1 - (k + 1) / 10)
            A, B = (za + R * math.cos(a), max(y0, r + R * math.sin(a))), (za + R * math.cos(b), max(y0, r + R * math.sin(b)))
            q([(s * hw, A[1], A[0]), (s * hw, B[1], B[0]), (s * hw, y1, B[0]), (s * hw, y1, A[0])])
            i = s * (hw - .28)
            p = [(s * hw, A[1], A[0]), (i, A[1], A[0]), (i, B[1], B[0]), (s * hw, B[1], B[0])]
            m.quad(p if s > 0 else p[::-1], "bus_black")
        z = za + R
    q([(s * hw, y0, z), (s * hw, y0, z1), (s * hw, y1, z1), (s * hw, y1, z)])


def hull(m, hw, prof, mat, glass, y_split=None, tuck=0):
    """A body from its outline seen from the side: a list of (z, y, material or None) from the front foot over the roof to the rear foot."""
    for (z0, y0, a), (z1, y1, _) in zip(prof, prof[1:]):
        w0, w1 = hw - tuck * max(0, y0 - 1.0), hw - tuck * max(0, y1 - 1.0)
        m.quad([(-w0, y0, z0), (w0, y0, z0), (w1, y1, z1), (-w1, y1, z1)], a or mat)


def lamps(m, hw, zf, zr, yf, yr, wide=.24, high=.16, amber=True):
    for s in (-1, 1):
        a, b = sorted((s * (hw - .06), s * (hw - .06 - wide)))
        m.box(a, b, yf, yf + high, zf + .012, zf + .035, "em_head")
        a, b = sorted((s * (hw - .05), s * (hw - .05 - .16)))
        m.box(a, b, yr, yr + .26, zr - .035, zr - .012, "em_tail")
        if amber: m.box(a, b, yr + .275, yr + .36, zr - .035, zr - .012, "ext_amber")
    m.box(-.24, .24, yf - .22, yf - .11, zf + .10, zf + .112, "taxi_silver"); m.box(-.24, .24, yr - .06, yr + .06, zr - .03, zr - .014, "taxi_silver")


def flank(m, s, hw, tuck, z0, z1, y0, y1, mat):
    """A pane lying on a side that leans in by tuck for every metre above one metre."""
    w = lambda y: s * (hw - tuck * max(0, y - 1.0) + .014)
    p = [(w(y0), y0, z0), (w(y0), y0, z1), (w(y1), y1, z1), (w(y1), y1, z0)]
    m.quad(p if s < 0 else p[::-1], mat)


def van():
    m = Mesh(); hw, r, t = .83, .31, .09; zf, zr = 2.32, -2.32; ax = (1.28, -1.30)
    m.box(-hw + .3, hw - .3, .18, .30, zr + .1, zf - .1, "ext_grey", "u")
    for s in (-1, 1):
        side(m, s, hw, zr, zf, .26, 1.0, "van_white", ax, r)
        # Upper body, leaning in; the windscreen starts right above the lamps.
        for za, zb in ((zr, 1.55),):
            p = [(s * hw, 1.0, za), (s * hw, 1.0, zb), (s * (hw - t * .95), 1.95, 1.02), (s * (hw - t * .95), 1.95, za + .06)]
            m.quad(p if s < 0 else p[::-1], "van_white")
        p = [(s * hw, 1.0, 1.55), (s * hw, 1.0, 2.12), (s * (hw - t * .95), 1.95, 1.02)]
        m.quad(p if s < 0 else p[::-1], "van_white")
        flank(m, s, hw, t, .62, 1.42, 1.08, 1.70, "bus_black"); flank(m, s, hw, t, -.75, .48, 1.12, 1.70, "bus_black"); flank(m, s, hw, t, -2.12, -.90, 1.12, 1.70, "bus_black")
        for a in ax: wheel(m, s, hw - .01, a, r)
        a, b = sorted((s * (hw + .02), s * (hw + .17))); m.box(a, b, 1.10, 1.30, 1.42, 1.50, "bus_black")
    hull(m, hw, [(zf, .26, None), (zf, .72, None), (2.12, 1.0, "bus_black"), (1.08, 1.90, None), (1.02, 1.95, None), (zr + .06, 1.95, None), (zr, 1.0, None), (zr, .26, None)], "van_white", None, tuck=t)
    m.quad([(hw - .15, 1.10, zr - .012), (-hw + .15, 1.10, zr - .012), (-hw + .2, 1.68, zr + .025), (hw - .2, 1.68, zr + .025)], "bus_black")
    m.box(-hw - .02, hw + .02, .28, .48, zf + .014, zf + .09, "ext_grey"); m.box(-hw - .02, hw + .02, .28, .46, zr - .09, zr - .045, "ext_grey")
    lamps(m, hw, zf, zr, .56, .62)
    return m


def lorry():
    m = Mesh(); hw, r = 1.05, .40; zf, zr = 3.72, -3.80; ax = (2.55, -1.75)
    m.box(-.45, .45, .55, .78, zr + .1, 2.2, "ext_grey")
    # Cab over the engine.
    for s in (-1, 1):
        side(m, s, hw, 1.90, zf, .50, 1.30, "lorry_blue", ax[:1], r)
        p = [(s * hw, 1.30, 1.90), (s * hw, 1.30, zf), (s * (hw - .06), 2.25, zf - .32), (s * (hw - .06), 2.25, 1.90)]
        m.quad(p if s < 0 else p[::-1], "lorry_blue")
        p = [(s * (hw + .012), 1.38, 2.20), (s * (hw + .012), 1.38, 3.42), (s * (hw - .035), 2.08, 3.20), (s * (hw - .035), 2.08, 2.20)]
        m.quad(p if s < 0 else p[::-1], "bus_black")
        for z in ax: wheel(m, s, hw - .02, z, r, .24)
        a, b = sorted((s * (hw + .06), s * (hw + .20))); m.box(a, b, 1.45, 1.85, 3.50, 3.58, "bus_black")
        m.box(*sorted((s * .78, s * 1.06)), .45, .50, -.9, 1.5, "ext_grey")                    # guard rails between the wheels
        m.box(*sorted((s * 1.02, s * 1.06)), .55, .75, -1.0, 1.6, "ext_grey")
    hull(m, hw, [(zf, .50, None), (zf, 1.30, "bus_black"), (zf - .28, 2.12, None), (zf - .32, 2.25, None), (1.90, 2.25, None), (1.90, .50, None)], "lorry_blue", None)
    m.box(-hw - .03, hw + .03, .42, .68, zf + .015, zf + .12, "ext_grey")
    m.box(-.62, .62, .86, 1.12, zf + .012, zf + .03, "bus_black")
    # The box, with ribs and a roller door.
    m.box(-1.13, 1.13, .95, 3.30, zr, 1.72, "lorry_box")
    for k in range(8):
        z = zr + .35 + k * .68
        for s in (-1, 1): m.box(*sorted((s * 1.142, s * 1.165)), 1.0, 3.25, z - .03, z + .03, "ext_grey")
    for k in range(9): m.box(-1.0, 1.0, 1.08 + k * .235, 1.10 + k * .235, zr - .03, zr - .012, "ext_grey")
    m.box(-1.10, 1.10, .50, .62, zr - .02, zr + .08, "ext_grey")
    lamps(m, hw, zf, zr, .84, .66, .26, .16, False)
    return m


def minibus():
    m = Mesh(); hw, r, t = .99, .36, .05; zf, zr = 3.42, -3.44; ax = (2.22, -1.72)
    m.box(-hw + .3, hw - .3, .24, .36, zr + .1, zf - .1, "ext_grey", "u")
    for s in (-1, 1):
        side(m, s, hw, zr, zf, .32, 1.12, "mini_cream", ax, r)
        p = [(s * hw, 1.12, zr), (s * hw, 1.12, zf - .04), (s * (hw - t * 1.25), 2.25, zf - .42), (s * (hw - t * 1.25), 2.25, zr + .04)]
        m.quad(p if s < 0 else p[::-1], "mini_cream")
        # The roof in the colour of its trade, with a broad edge.
        p = [(s * (hw - t * 1.25), 2.25, zr + .04), (s * (hw - t * 1.25), 2.25, zf - .42), (s * (hw - .14), 2.52, zf - .62), (s * (hw - .14), 2.52, zr + .12)]
        m.quad(p if s < 0 else p[::-1], "mini_red")
        for k in range(5):
            a = -3.20 + k * 1.16
            flank(m, s, hw, t, a, a + 1.04, 1.24, 2.10, "mini_window")
        flank(m, s, hw, t, 2.68, 2.98, 1.24, 2.10, "bus_black")
        for z in ax: wheel(m, s, hw - .02, z, r, .21)
        a, b = sorted((s * (hw + .05), s * (hw + .20))); m.box(a, b, 1.55, 1.90, 3.18, 3.25, "bus_black")
    hull(m, hw, [(zf, .32, None), (zf, 1.12, "bus_black"), (zf - .38, 2.12, None), (zf - .42, 2.25, "mini_red"), (zf - .62, 2.52, "mini_red"), (zr + .12, 2.52, "mini_red"), (zr + .04, 2.25, None), (zr, 1.12, None), (zr, .32, None)], "mini_cream", None, tuck=t)
    m.quad([(.80, 1.26, zr - .010), (-.80, 1.26, zr - .010), (-.76, 2.05, zr + .018), (.76, 2.05, zr + .018)], "mini_window")
    m.box(-.52, .52, 2.545, 2.80, zf - 1.02, zf - .84, "em_warm")                               # where it goes, lit from inside; too small to read
    m.box(-hw - .02, hw + .02, .34, .58, zf + .014, zf + .10, "ext_grey"); m.box(-hw - .02, hw + .02, .34, .54, zr - .10, zr - .045, "ext_grey")
    lamps(m, hw, zf, zr, .70, .66)
    return m


for name, make in (("van", van), ("lorry", lorry), ("minibus", minibus)):
    mesh = make()
    assert mesh.tris() <= 3000, f"{name}: {mesh.tris()} tris"
    export(mesh, name, OUT, {"type": "vehicle", "tags": ["vehicle"], "tier": "A", "faces": ["all"], "weight": 1.0})
