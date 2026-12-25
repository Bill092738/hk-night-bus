"""Fictional double-decker, 12 x 2.5 x 4.4 m, seats placed from assets/seats.json.
Written in bus space (x right, y up, z towards the front), exported with the front at glTF -Z.
Run: blender -b --python-exit-code 1 --python blender/build_bus.py -- assets [samples]     (samples 0: model only, keep the lightmaps)"""
import json, pathlib, sys
sys.path.insert(0, str(pathlib.Path(__file__).parent))
from kit import Mesh, export
import cabin

ARGS = sys.argv[sys.argv.index("--") + 1:]; ASSETS = pathlib.Path(ARGS[0]).resolve(); SAMPLES = int(ARGS[1]) if len(ARGS) > 1 else 1536
SEATS = json.loads((ASSETS / "seats.json").read_text())
X, Z, T = 1.25, 6.0, .06


class Bus(Mesh):
    """Mirrors z on the way in and reverses winding so faces still point outwards."""
    def quad(self, p, mat, uv=None):
        super().quad([(x, y, -z) for x, y, z in p][::-1], mat, uv[::-1] if uv else None)


m = Bus()
LOW, UP = (1.12, 2.02), (3.0, 4.02)        # window bands
DOORS = [(4.35, 5.55), (-.6, .6)]           # on the left, because Hong Kong drives on the left

for s in (-1, 1):
    a, b = sorted((s * X, s * (X - T)))
    out, inn = ("l", "r") if s < 0 else ("r", "l")

    def panel(z0, z1, y0, y1, paint):
        """Outer skin and inner trim as separate thin layers so each gets its own material."""
        mid = (a + b) / 2
        o, i = ((a, mid), (mid, b)) if s < 0 else ((mid, b), (a, mid))
        m.box(*o, y0, y1, z0, z1, paint, inn); m.box(*i, y0, y1, z0, z1, "cabin_wall", out)

    spans, z = [], -Z
    for d0, d1 in (sorted(DOORS) if s < 0 else []): spans.append((z, d0)); z = d1
    spans.append((z, Z))
    for z0, z1 in spans: panel(z0, z1, .32, LOW[0], "bus_paint")
    panel(-Z, Z, LOW[1] + .1, UP[0], "bus_paint"); panel(-Z, Z, LOW[1], LOW[1] + .1, "bus_trim"); panel(-Z, Z, UP[1], 4.32, "bus_trim")
    for y0, y1, n in ((*LOW, 8), (*UP, 7)):
        for i in range(n + 1):
            zc = -Z + 2 * Z * i / n
            z0, z1 = max(-Z, zc - .045), min(Z, zc + .045)
            if s < 0 and y0 == LOW[0] and any(d0 < zc < d1 for d0, d1 in DOORS): continue
            panel(z0, z1, y0, y1, "bus_black")
        g = s * (X - .035)
        for g0, g1 in (spans if y0 == LOW[0] else [(-Z, Z)]):           # the doorways stay open: door leaves are a separate module
            m.quad([(g, y0, g0), (g, y0, g1), (g, y1, g1), (g, y1, g0)], "glass", [(g0, y0), (g1, y0), (g1, y1), (g0, y1)])
    if s < 0:
        for d0, d1 in DOORS:
            for zc in (d0, d1): m.box(-X, -X + T, .32, LOW[1], zc - .04, zc + .04, "bus_black")

# ends
for zc, front in ((Z, True), (-Z, False)):
    z0, z1 = (zc - T, zc) if front else (zc, zc + T)
    holes = [(1.05, 2.12), (2.9, 4.2)] if front else [(3.1, 3.95)]
    y = .32
    for c, d in holes + [(4.32, 4.32)]:
        zi = z0 + .02 if front else z1 - .02                # paint outside, trim inside
        m.box(-X, X, y, c, zi if front else z0, z1 if front else zi, "bus_paint", "ud")
        m.box(-X + T, X - T, y, c, z0 if front else zi, zi if front else z1, "cabin_wall"); y = d
        if d > c:
            for y0, y1 in ((c - .01, c + .025), (d - .025, d + .01)): m.box(-X, X, y0, y1, z0 - .004, z1 + .004, "bus_black")  # rubber seal
            for s in (-1, 1): m.box(*sorted((s * X, s * (X - .09))), c, d, z0, z1, "bus_black")
            g = zc - .03 if front else zc + .03
            m.quad([(-X, c, g), (X, c, g), (X, d, g), (-X, d, g)], "glass", [(-X, c), (X, c), (X, d), (-X, d)])
    q = zc + (.012 if front else -.012)
    if front:
        m.quad([(.95, 2.36, q), (-.95, 2.36, q), (-.95, 2.8, q), (.95, 2.8, q)][::-1], "dest", [(0, 1), (1, 1), (1, 0), (0, 0)][::-1])
    for s in (-1, 1):
        lo, hi = sorted((s * .75, s * 1.12))
        m.box(lo, hi, .62 if front else .8, .82 if front else 1.15, min(zc, q), max(zc, q), "em_head" if front else "em_tail")

# body
m.box(-X, X, 4.32, 4.4, -Z, Z, "bus_trim", "d"); m.box(-X + T, X - T, 4.28, 4.32, -Z + T, Z - T, "cabin_wall", "ulrbf")
m.box(-X + T, X - T, .3, .35, -Z + T, Z - T, "cabin_floor")
STAIR = (.3, X - T, 1.25, 3.25)
for x0, x1, z0, z1 in ((-X + T, STAIR[0], -Z + T, Z - T), (STAIR[0], X - T, -Z + T, STAIR[2]), (STAIR[0], X - T, STAIR[3], Z - T)):
    m.box(x0, x1, 2.38, 2.42, z0, z1, "cabin_floor", "d"); m.box(x0, x1, 2.32, 2.38, z0, z1, "cabin_wall", "u")
for i in range(9): m.box(STAIR[0], STAIR[1], .35 + i * .23, .58 + i * .23, STAIR[2] + i * .2, STAIR[3], "cabin_floor", "d")
m.box(STAIR[0] - .03, STAIR[0], 2.42, 3.3, STAIR[2], STAIR[3] - .55, "cabin_wall"); m.box(STAIR[0], X - T, 2.42, 3.3, STAIR[2] - .03, STAIR[2], "cabin_wall")
for s in (-1, 1):
    for y in (4.26, 2.30):
        for i in range(5): zc = -4.7 + i * 2.3; m.box(*sorted((s * .52, s * .70)), y - .02, y, zc - .55, zc + .55, "em_cabin", "u")
for s in (-1, 1):
    for zc in (-4.2, -1.8, 1.0, 3.6 if s < 0 else 4.0):
        for y0, y1 in ((.35, 2.3), (2.42, 4.28)):
            if not (y0 < 1 and zc > 3.4): m.tube((s * .27, y0, zc), (s * .27, y1, zc), .017, "rail", 12)
for w, y0, y1, zc in ((.36, 4.13, 4.27, 5.55), (.42, 2.15, 2.29, 5.2)):        # next-stop display, facing the seats
    m.box(-w - .03, w + .03, y0 - .02, y1 + .02, zc, zc + .06, "bus_black")
    m.quad([(w, y0, zc - .004), (-w, y0, zc - .004), (-w, y1, zc - .004), (w, y1, zc - .004)], "led", [(1, 1), (0, 1), (0, 0), (1, 0)])
m.tube((-1.15, 2.98, 5.74), (1.15, 2.98, 5.74), .018, "rail", 12)          # rail across the upper front window
m.box(-1.19, 1.19, 2.42, 2.86, 5.70, 5.94, "cabin_wall", "d"); m.box(.2, 1.19, .35, 1.0, 5.1, 5.9, "bus_black")
m.box(.18, .22, .35, 1.9, 4.1, 5.2, "cabin_wall");
for zc in (3.7, -3.6):                                                     # wheels
    for s in (-1, 1):
        for k in range(12):
            import math
            t0, t1 = (2 * math.pi * (k + d) / 12 for d in (0, 1)); c = s * (X + .004); r = .48
            m.quad([(c, .48, zc), (c, .48 + r * math.sin(t0), zc + r * math.cos(t0)), (c, .48 + r * math.sin(t1), zc + r * math.cos(t1))], "bus_black")
soft = []                                                                   # rounded off in cabin.py; glTF space, front at -Z
def cushion(x0, x1, y0, y1, z0, z1, mat): soft.append((x0, x1, y0, y1, -z1, -z0, mat))
for s in SEATS + [{"x": .7, "y": .54, "z": 4.5}]:                             # the last one is the driver's
    x, y, z = s["x"], s["y"], s["z"]
    cushion(x - .21, x + .21, y + .37, y + .46, z - .2, z + .24, "seat"); cushion(x - .205, x + .205, y + .33, y + .375, z - .22, z + .22, "seat_back")
    m.box(x - .05, x + .05, y, y + .36, z - .08, z + .08, "metal_dark", "ud")
    cushion(x - .21, x + .21, y + .46, y + 1.02, z - .26, z - .19, "seat"); cushion(x - .205, x + .205, y + .34, y + 1.03, z - .285, z - .255, "seat_back")
    m.tube((x - .17, y + 1.05, z - .23), (x + .17, y + 1.05, z - .23), .016, "rail", 10)
    for e in (-.17, .17): m.tube((x + e, y + .98, z - .23), (x + e, y + 1.05, z - .23), .014, "rail", 10)
assert m.tris() + len(soft) * 130 <= 60000, m.tris()
cabin.finish(m, soft, SEATS, ASSETS, SAMPLES)

# One door leaf, hinged at the origin and reaching 0.6 m towards the front.
m = Bus()
for z0, z1 in ((.0, .05), (.55, .6)): m.box(-.02, .02, .36, 2.02, z0, z1, "bus_black")
for y0, y1 in ((.36, .46), (1.05, 1.10), (1.94, 2.02)): m.box(-.02, .02, y0, y1, .05, .55, "bus_black")
m.quad([(0, .46, .05), (0, .46, .55), (0, 1.94, .55), (0, 1.94, .05)], "glass", [(0, .46), (.5, .46), (.5, 1.94), (0, 1.94)])
m.tube((.05, .8, .5), (.05, 1.5, .5), .014, "rail", 5)
export(m, "bus_door", ASSETS / "modules", {"type": "vehicle", "tags": ["bus"], "tier": "A", "faces": ["all"], "weight": 1.0})
