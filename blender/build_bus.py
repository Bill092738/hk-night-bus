"""Fictional double-decker, 12 x 2.5 x 4.4 m, seats placed from assets/seats.json. The inside follows Hong Kong buses of
about 2000 to 2005; what that means is written down in docs/references.md.
Written in bus space (x right, y up, z towards the front), exported with the front at glTF -Z.
Run: blender -b --python-exit-code 1 --python blender/build_bus.py -- assets [samples]     (samples 0: model only, keep the lightmaps)"""
import json, math, pathlib, random, sys
sys.path.insert(0, str(pathlib.Path(__file__).parent))
from kit import Mesh, export
import cabin

ARGS = sys.argv[sys.argv.index("--") + 1:]; ASSETS = pathlib.Path(ARGS[0]).resolve(); SAMPLES = int(ARGS[1]) if len(ARGS) > 1 else 1536
SEATS = json.loads((ASSETS / "seats.json").read_text()); SHEET = json.loads((ASSETS / "textures/cab_sheet.json").read_text())
X, Z, T = 1.25, 6.0, .06
IN = X - T                                  # inner face of the side walls
random.seed(28)
add = lambda a, b, k=1: tuple(p + q * k for p, q in zip(a, b)); dot = lambda a, b: sum(p * q for p, q in zip(a, b))
def cross(a, b): return (a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0])
def unit(a): l = math.sqrt(dot(a, a)) or 1; return tuple(c / l for c in a)


class Bus(Mesh):
    """Mirrors z on the way in and reverses winding so faces still point outwards."""
    def quad(self, p, mat, uv=None):
        super().quad([(x, y, -z) for x, y, z in p][::-1], mat, uv[::-1] if uv else None)

    def face(self, p, mat, uv, toward):
        """A face that is seen from the direction `toward`, whichever way round its points are given."""
        n = cross(add(p[1], p[0], -1), add(p[2], p[0], -1))
        self.quad(p, mat, uv) if dot(n, toward) > 0 else self.quad(p[::-1], mat, uv[::-1] if uv else None)

    def grid(self, rows, mat, uv, middle, inside=False):
        """A curved sheet through rows of points; it faces away from `middle`, or towards it. uv(i, j) in texture units."""
        for i in range(len(rows) - 1):
            for j in range(len(rows[0]) - 1):
                k = [(i, j), (i, j + 1), (i + 1, j + 1), (i + 1, j)]; p = [rows[a][b] for a, b in k]
                c = tuple(sum(q[t] for q in p) / 4 for t in range(3)); out = add(c, middle, -1)
                if len({tuple(round(v, 5) for v in q) for q in p}) < 4: continue
                self.face(p, mat, [uv(a, b) for a, b in k], tuple(-v for v in out) if inside else out)

    def pipe(self, pts, r, mat="cab_rail", n=10, turn=.05, closed=False):
        """A tube along a path, its corners rounded; the texture goes round it once."""
        path = []
        for i, p in enumerate(pts):
            if 0 < i < len(pts) - 1:
                a, b = add(pts[i - 1], p, -1), add(pts[i + 1], p, -1); la, lb = math.dist(pts[i - 1], p), math.dist(pts[i + 1], p); t = min(turn, la * .45, lb * .45)
                p0, p1 = add(p, a, t / la), add(p, b, t / lb)
                if abs(dot(unit(a), unit(b))) < .999: path += [tuple((1 - s) ** 2 * u + 2 * s * (1 - s) * v + s * s * w for u, v, w in zip(p0, p, p1)) for s in (0, .33, .67, 1)]; continue
            path.append(p)
        d = [unit(add(path[min(i + 1, len(path) - 1)], path[max(i - 1, 0)], -1)) for i in range(len(path))]
        if closed: d[0] = d[-1] = unit(add(path[1], path[-2], -1))
        u = unit(cross(d[0], (0, 1, 0) if abs(d[0][1]) < .9 else (1, 0, 0))); rings, at = [], 0
        for i, p in enumerate(path):
            u = unit(add(u, d[i], -dot(u, d[i]))); w = cross(d[i], u); at += math.dist(p, path[i - 1]) if i else 0
            rings.append(([add(add(p, u, r * math.cos(2 * math.pi * k / n)), w, r * math.sin(2 * math.pi * k / n)) for k in range(n)], at / .06, p))
        for (a, va, pa), (b, vb, pb) in zip(rings, rings[1:]):
            for k in range(n):
                j = (k + 1) % n; p = [a[k], a[j], b[j], b[k]]; c = tuple(sum(q[t] for q in p) / 4 for t in range(3)); m = tuple((q + s) / 2 for q, s in zip(pa, pb))
                self.face(p, mat, [(k / n, va), ((k + 1) / n, va), ((k + 1) / n, vb), (k / n, vb)], add(c, m, -1))

    def decal(self, name, c, right, up, w, h, mat="cab_sheet"):
        """A piece of the sheet around c, as its reader sees it."""
        r, u = unit(right), unit(up); u0, v0, u1, v1 = SHEET[name]; at = lambda a, b: add(add(c, r, a * w / 2), u, b * h / 2)
        # The reader looks along the direction that has `right` on the right hand: in this left-handed space, right x up.
        self.face([at(-1, -1), at(1, -1), at(1, 1), at(-1, 1)], mat, [(u0, v1), (u1, v1), (u1, v0), (u0, v0)], tuple(-v for v in cross(r, u)))


m, sm, soft = Bus(), Bus(), []                                               # flat, curved, and boxes to be rounded off in cabin.py
def moulded(x0, x1, y0, y1, z0, z1, mat="cabin_wall"): soft.append((x0, x1, y0, y1, -z1, -z0, mat))
LOW, UP = (1.12, 2.02), (3.0, 4.02)          # window bands
FLOOR, DECK, CEIL, ROOF = .35, 2.42, 2.32, 4.28
DOORS = [(4.35, 5.55), (-.6, .6)]           # on the left, because Hong Kong drives on the left
STAIR = (.3, IN, 1.25, 3.25)

# ---- shell
for s in (-1, 1):
    a, b = sorted((s * X, s * IN)); out, inn = ("l", "r") if s < 0 else ("r", "l")
    def panel(z0, z1, y0, y1, paint):
        """Outer skin and inner trim as separate thin layers so each gets its own material."""
        mid = (a + b) / 2; o, i = ((a, mid), (mid, b)) if s < 0 else ((mid, b), (a, mid))
        m.box(*o, y0, y1, z0, z1, paint, inn); m.box(*i, y0, y1, z0, z1, "cabin_wall", out)
    def lining(z0, z1, y0, y1, d, mat): m.box(*sorted((s * IN, s * (IN - d))), y0, y1, z0, z1, mat, out)
    spans, z = [], -Z
    for d0, d1 in (sorted(DOORS) if s < 0 else []): spans.append((z, d0)); z = d1
    spans.append((z, Z))
    for z0, z1 in spans: panel(z0, z1, .32, LOW[0], "bus_paint")
    panel(-Z, Z, LOW[1] + .1, UP[0], "bus_paint"); panel(-Z, Z, LOW[1], LOW[1] + .1, "bus_trim"); panel(-Z, Z, UP[1], 4.32, "bus_trim")
    for (y0, y1), n, floor in ((LOW, 8, FLOOR), (UP, 7, DECK)):
        runs = spans if y0 == LOW[0] else [(-Z, Z)]
        for i in range(n + 1):
            zc = -Z + 2 * Z * i / n; z0, z1 = max(-Z, zc - .045), min(Z, zc + .045)
            if s < 0 and y0 == LOW[0] and any(d0 < zc < d1 for d0, d1 in DOORS): continue
            panel(z0, z1, y0, y1, "bus_black")
            if 0 < i < n: lining(zc - .055, zc + .055, y0, y1, .022, "cabin_wall"); [lining(min(e, e + g), max(e, e + g), y0, y1, .010, "bus_black") for e, g in ((zc - .055, -.014), (zc + .055, .014))]
        g = s * (X - .035)
        for g0, g1 in runs:                 # the doorways stay open: door leaves are a separate module
            m.quad([(g, y0, g0), (g, y0, g1), (g, y1, g1), (g, y1, g0)], "glass", [(g0, y0), (g1, y0), (g1, y1), (g0, y1)])
            e0, e1 = max(g0, -Z + T), min(g1, Z - T)
            lining(e0, e1, y0 - .002, y0 + .014, .012, "bus_black"); lining(e0, e1, y1 - .014, y1 + .002, .012, "bus_black")      # rubber round the glass
            lining(e0, e1, y0 - .035, y0 - .002, .035, "ledge"); lining(e0, e1, floor, floor + .16, .012, "ledge")               # sill and skirting
    if s < 0:
        for d0, d1 in DOORS:
            for zc in (d0, d1): m.box(-X, -X + T, .32, LOW[1], zc - .04, zc + .04, "bus_black")
            m.box(-X + .01, -IN + .05, FLOOR - .002, FLOOR + .004, d0 + .04, d1 - .04, "paint_yellow")
            moulded(-IN, -IN + .13, LOW[1] - .06, CEIL - .02, d0 - .04, d1 + .04)                                                     # the doors' machinery
            m.decal("step", (-IN + .1315, LOW[1] + .095, (d0 + d1) / 2), (0, 0, 1), (0, 1, 0), .42, .14)

for zc, front in ((Z, True), (-Z, False)):                                    # ends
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
    if front: m.quad([(.95, 2.36, q), (-.95, 2.36, q), (-.95, 2.8, q), (.95, 2.8, q)][::-1], "dest", [(0, 1), (1, 1), (1, 0), (0, 0)][::-1])
    for s in (-1, 1):
        lo, hi = sorted((s * .75, s * 1.12)); m.box(lo, hi, .62 if front else .8, .82 if front else 1.15, min(zc, q), max(zc, q), "em_head" if front else "em_tail")
for zc in (3.7, -3.6):                                                        # wheels
    for s in (-1, 1):
        for k in range(12):
            t0, t1 = (2 * math.pi * (k + d) / 12 for d in (0, 1)); c = s * (X + .004); r = .48
            m.quad([(c, .48, zc), (c, .48 + r * math.sin(t0), zc + r * math.cos(t0)), (c, .48 + r * math.sin(t1), zc + r * math.cos(t1))], "bus_black")

# ---- floors, ceilings
m.box(-X, X, 4.32, 4.4, -Z, Z, "bus_trim", "d"); m.box(-IN, IN, ROOF, 4.32, -Z + T, Z - T, "cabin_wall", "ulrbf")
m.box(-IN, IN, .3, FLOOR, -Z + T, Z - T, "cab_floor")
for x0, x1, z0, z1 in ((-IN, STAIR[0], -Z + T, Z - T), (STAIR[0], IN, -Z + T, STAIR[2]), (STAIR[0], IN, STAIR[3], Z - T)):
    m.box(x0, x1, 2.38, DECK, z0, z1, "cab_floor", "d"); m.box(x0, x1, CEIL, 2.38, z0, z1, "cabin_wall", "u")
m.box(-IN, .08, FLOOR, FLOOR + .003, 4.06, 4.12, "paint_yellow", "d")         # stand behind this
for y in (CEIL, ROOF):
    for i in range(1, 6): zc = -Z + 2 * i; m.box(-.69, .69 if y == ROOF or not STAIR[2] < zc < STAIR[3] else STAIR[0], y - .006, y, zc - .012, zc + .012, "ledge", "u")     # joints between the ceiling panels
for s in (-1, 1):                                                            # a strip of light and a curved panel along each side
    for yc, yt, ends in ((ROOF, UP[1], (-5.90, 5.60)), (CEIL, LOW[1], (-5.90, 5.05))):
        runs = [ends] if s < 0 or yc == ROOF else [(ends[0], STAIR[2] - .03), (STAIR[3] + .03, 3.84)]
        line = [(.845, yc - .040), (.93, yc - .048), (1.02, yc - .075), (1.10, yc - .125), (1.155, yc - .19), (IN - .002, yt + .012)]
        for e0, e1 in runs:
            n = max(1, round((e1 - e0) / 1.4)); zs = [e0 + (e1 - e0) * i / n for i in range(n + 1)]
            sm.grid([[(s * x, y, z) for x, y in line] for z in zs], "cabin_wall", lambda i, j: (i, j), (0, yc - 1, (e0 + e1) / 2), inside=True)
            for z in (e0, e1): m.face([(s * x, y, z) for x, y in line] + [(s * IN, yc, z), (s * .845, yc, z)], "cabin_wall", None, (0, 0, 1 if z == e1 else -1))
            for z0, z1 in zip(zs, zs[1:]):
                a0, a1 = max(z0 + .035, -5.5), z1 - .035
                bow = [(.728, .010), (.738, .034), (.768, .050), (.806, .056), (.832, .050), (.842, .038)]      # the diffuser bulges, so that it also lights the ceiling
                sm.grid([[(s * x, yc - y, z) for x, y in bow] for z in (a0, a1)], "em_cabin", lambda i, j: (i, j), (s * .785, yc, (a0 + a1) / 2))
            for x, y in ((.72, .014), (.842, .042)): m.box(*sorted((s * (x - .012), s * (x + .008))), yc - y, yc, e0, e1, "ledge", "u")      # frame of the lamp
            for i in range(n):                                               # air, a loudspeaker, and something to read
                zc = (zs[i] + zs[i + 1]) / 2; f = (s * 1.0585, yc - .1025, zc); r, u = (0, 0, -s), (-s * .08, .05, 0)
                m.decal("vent", add(f, (0, 0, 1), .30), r, u, .24, .080); m.decal("speaker" if i % 3 == 1 else "nozzle", add(f, (0, 0, 1), -.30), r, u, .082, .082)
                word = ("hold", "smoke", "priority", "exit", "seats")[(i * 2 + (s > 0) + (yc == CEIL)) % 5]
                w, h = {"smoke": (.10, .125), "hold": (.38, .095), "priority": (.40, .10), "exit": (.34, .085), "seats": (.33, .11)}[word]
                k = .058 / h; (x0, y0), (x1, y1) = line[4], line[5]
                m.decal(word, (s * ((x0 + x1) / 2 - .004), (y0 + y1) / 2 - .002, zc), r, (s * (x0 - x1), y0 - y1, 0), w * k, h * k)

# ---- stairs
for i in range(9):
    y0, z0 = FLOOR + i * .23, STAIR[2] + i * .2
    m.box(STAIR[0], STAIR[1], y0, y0 + .23, z0, STAIR[3], "cab_floor", "dlr"); m.box(STAIR[0], STAIR[1], y0 + .20, y0 + .234, z0 - .006, z0 + .030, "paint_yellow", "dlr")
for x, side in ((STAIR[0] - .035, -1), (STAIR[0], 1)):
    m.face([(x, FLOOR, STAIR[2] - .04), (x, FLOOR, STAIR[3]), (x, CEIL, STAIR[3]), (x, CEIL, 2.77), (x, .78, STAIR[2] - .04)], "cabin_wall", None, (side, 0, 0))
a, b = STAIR[0] - .035, STAIR[0]
m.face([(a, .78, STAIR[2] - .04), (b, .78, STAIR[2] - .04), (b, CEIL, 2.77), (a, CEIL, 2.77)], "ledge", None, (0, 1, -1)); m.face([(a, FLOOR, STAIR[2] - .04), (b, FLOOR, STAIR[2] - .04), (b, .78, STAIR[2] - .04), (a, .78, STAIR[2] - .04)], "ledge", None, (0, 0, -1))
moulded(STAIR[0] - .045, STAIR[0], DECK, 3.22, STAIR[2] - .045, 2.72); moulded(STAIR[0] - .045, IN, DECK, 3.22, STAIR[2] - .045, STAIR[2])
m.decal("step", (STAIR[0] - .0475, 3.06, 2.45), (0, 0, -1), (0, 1, 0), .30, .10)
sm.pipe([(.278, DECK, 2.76), (.278, 3.31, 2.76), (.278, 3.31, 1.23), (IN, 3.31, 1.23)], .017); sm.pipe([(.278, 3.2, 1.23), (.278, ROOF, 1.23)], .017)
sm.pipe([(.268, FLOOR, 1.16), (.268, CEIL, 1.16)], .017)
sm.pipe([(.36, .62, 1.22), (.36, 1.33, 1.22), (.36, 3.20, 2.85), (.36, 3.20, 3.10), (.36, DECK, 3.10)], .016); sm.pipe([(IN, 1.20, 1.30), (1.12, 1.22, 1.32), (1.12, 3.25, 3.05), (IN, 3.25, 3.07)], .016)

# ---- seats
def seat(x, y, z, aisle, cloth="cab_seat"):
    """Padded front, black shell behind, headrest covered all round. aisle: side of the grab handle, 0 for none."""
    ou, ov = random.random(), random.random(); uv = lambda p, q: (p / .42 + ou, q / .42 + ov)
    ts = [0, .16, .38, .60, .70, .735, .77, .90, .97, 1]; us = [-1, -.93, -.62, -.2, .2, .62, .93, 1]
    def width(t): return .212 if t < .55 else .212 - .040 * (t - .55) / .45 - (.022 if t > .99 else .006 if t > .95 else 0)
    def back(t): return z - .185 - .105 * t
    def front(t, u):
        d = .040 + .020 * math.sin(math.pi * min(1, t / .7)) + .016 * abs(u) ** 3 - (.020 if .70 < t < .77 else 0) + (.012 if t >= .77 else 0)
        return back(t) + (-.030 if abs(u) == 1 else d * (.72 if abs(u) > .9 else 1)) * (0 if t == 1 else .72 if t > .95 else 1) - (.03 if t == 1 and abs(u) < 1 else 0)
    H = lambda t: y + .43 + .64 * t; mid = (x, y + .75, z - .245)
    sm.grid([[(x + u * width(t), H(t), front(t, u)) for u in us] for t in ts], cloth, lambda i, j: uv(us[j] * width(ts[i]), -H(ts[i])), mid)
    vs = [-1, -.8, 0, .8, 1]
    def rear(t, u): return back(t) - .030 - (0 if abs(u) == 1 or t == 1 else .026 if t < .72 else .032 if t < .75 else .038) + (.012 if .1 < t < .7 and abs(u) < .5 else 0)
    for rows, mat in ((ts[:5], "shell"), (ts[4:], cloth)): sm.grid([[(x + u * width(t), H(t), rear(t, u)) for u in vs] for t in rows], mat, (lambda r: lambda i, j: uv(vs[j] * .2, -H(r[i])))(rows), (x, y + .75, z - .20))
    prof = [(z - .19, .432), (z - .10, .440), (z + .08, .452), (z + .19, .455), (z + .238, .440), (z + .255, .405), (z + .235, .365)]; cs = [-1, -.85, -.3, .3, .85, 1]
    sm.grid([[(x + u * .210, y + h - (.022 if abs(u) == 1 else .004 * (1 - abs(u))), q) for u in cs] for q, h in prof], cloth, lambda i, j: uv(cs[j] * .21, prof[i][0]), (x, y + .30, z))
    m.box(x - .205, x + .205, y + .345, y + .425, z - .20, z + .225, "shell")
    if aisle:
        e = x + aisle * .185; sm.pipe([(e, H(.60), back(.6) - .015), (e + aisle * .045, H(.64), back(.64) - .015), (e + aisle * .040, H(.96), back(.96) - .015), (e - aisle * .035, H(.985), back(.98) - .012)], .0125, "shell", 7, .03)

pairs = {}
for q in SEATS: pairs.setdefault((q["y"], q["z"], q["x"] > 0), []).append(q)
row = {}
for (y, z, right), qs in sorted(pairs.items()):
    s = 1 if right else -1; deck = y > 1; top = ROOF if deck else CEIL
    for q in qs: seat(q["x"], y, z, -s if abs(q["x"]) < .6 else 0)
    m.box(*sorted((s * .47, s * .53)), y, y + .35, z - .10, z + .12, "metal_dark", "ud"); m.box(*sorted((s * .40, s * .60)), y, y + .018, z - .20, z + .22, "metal_dark", "d"); m.box(*sorted((s * .40, s * IN)), y + .29, y + .345, z - .03, z + .03, "metal_dark")
    k = row[deck, right] = row.get((deck, right), -1) + 1
    if (k + right) % 2 == 0 and z < 4.5:                                      # every other seat carries a post that swings out to the ceiling
        a, zp = s * .247, z - .30
        sm.pipe([(a, y + .94, zp), (a, y + 1.36, zp), (s * .47, top - .10, zp), (s * .66, top - .002, zp)], .0165, turn=.16); sm.pipe([(a, y + .86, zp), (a, y + 1.01, zp)], .0225, "shell", 10)
        m.box(a - .021, a + .021, y + 1.13, y + 1.25, zp - .028, zp + .024, "shell"); m.decal("bell", (a, y + 1.19, zp - .0295), (1, 0, 0), (0, 1, 0), .036, .108)
seat(.7, .54, 4.5, 0, "shell"); m.box(.55, .85, FLOOR, .885, 4.36, 4.64, "metal_dark", "ud")                       # the driver's

# ---- lower deck: posts, straps, luggage, engine
for x, z in ((-1.0, 4.27), (-1.0, .70), (-1.0, -.70), (-.27, 3.52)):
    sm.pipe([(x, FLOOR, z), (x, CEIL, z)], .0175); m.box(x - .021, x + .021, 1.42, 1.54, z - .026, z + .026, "shell"); m.decal("bell", (x, 1.48, z - .0275), (1, 0, 0), (0, 1, 0), .036, .108); m.decal("bell", (x + .0225, 1.48, z), (0, 0, 1), (0, 1, 0), .036, .108)
for z0, z1 in ((.70, 1.02), (-1.62, -.70)): sm.pipe([(-1.0, 1.22, z0), (-1.0, 1.22, z1), (-IN, 1.22, z1)], .0165)
for x, z0, z1 in ((-.36, -.95, 3.52), (.36, -1.7, .85)):
    sm.pipe([(x, CEIL, z0), (x, 2.13, z0), (x, 2.13, z1), (x, CEIL, z1)], .015)
    for i in range(int((z1 - z0 - .3) / .46)):
        zc = z0 + .32 + i * .46; m.box(x - .013, x + .013, 1.985, 2.147, zc - .0185, zc + .0185, "shell", "ud"); t = [(x, 1.99, zc), (x, 1.90, zc - .068), (x, 1.90, zc + .068), (x, 1.99, zc)]; sm.pipe(t, .0075, "cab_rail", 6, .02)
moulded(-IN, -.72, FLOOR, .93, 3.46, 4.20); sm.pipe([(-1.12, .93, 3.50), (-1.12, 1.10, 3.50), (-.755, 1.10, 3.50), (-.755, 1.10, 4.16), (-1.12, 1.10, 4.16), (-1.12, .93, 4.16)], .015); sm.pipe([(-.755, .92, 3.83), (-.755, 1.10, 3.83)], .013)
moulded(-IN, IN, FLOOR, 1.22, -Z + T, -5.22); [m.decal("vent", (x, .80, -5.2175), (-1, 0, 0), (0, 1, 0), .44, .22) for x in (-.62, 0, .62)]
moulded(-IN, IN, DECK, 3.06, -Z + T, -5.46); [m.decal("vent", (x, 2.78, -5.4575), (-1, 0, 0), (0, 1, 0), .44, .22) for x in (-.62, 0, .62)]
m.decal("exit", (0, 4.10, -Z + T + .006), (-1, 0, 0), (0, 1, 0), .62, .155)
for x, y, z in ((-IN + .032, 3.52, -2.571), (IN - .032, 3.52, -.857), (-IN + .032, 3.52, 2.571), (IN - .032, 3.52, -4.286), (IN - .032, 1.62, -3.0), (-IN + .032, 1.62, -3.0)):
    s = 1 if x > 0 else -1; m.box(x - .030, x + .030, y - .095, y + .095, z - .047, z + .047, "red_box"); m.decal("hammer", (x - s * .0315, y, z), (0, 0, -s), (0, 1, 0), .088, .176)

# ---- front
for w, y0, y1, zc in ((.36, 4.10, 4.24, 5.55), (.42, 2.15, 2.29, 5.2)):        # next-stop display, facing the seats
    moulded(-w - .045, w + .045, y0 - .035, y1 + .03, zc, zc + .10, "shell")
    m.quad([(w, y0, zc - .003), (-w, y0, zc - .003), (-w, y1, zc - .003), (w, y1, zc - .003)], "led", [(1, 1), (0, 1), (0, 0), (1, 0)])
sm.pipe([(-IN, 2.98, 5.72), (IN, 2.98, 5.72)], .0175); [sm.pipe([(x, 2.84, 5.74), (x, 2.98, 5.72)], .014) for x in (-.55, .55)]
moulded(-IN, IN, DECK, 2.84, 5.62, 5.94); m.box(-IN, IN, 2.836, 2.852, 5.60, 5.94, "ledge")
moulded(.085, .135, FLOOR, 1.27, 4.00, 5.26); m.box(.16, IN, FLOOR, CEIL, 3.86, 3.90, "cabin_wall"); m.box(.085, .16, FLOOR, CEIL, 3.86, 4.00, "cabin_wall")            # the driver's door and the wall behind
m.decal("talk", (.083, 1.02, 4.60), (0, 0, -1), (0, 1, 0), .62, .194); m.decal("line", (.083, .80, 4.60), (0, 0, -1), (0, 1, 0), .50, .125); m.decal("smoke", (.083, .97, 5.08), (0, 0, -1), (0, 1, 0), .12, .15); m.decal("seats", (.0835, 1.62, 3.93), (0, 0, -1), (0, 1, 0), .125, .042)
sm.pipe([(.11, 1.25, 4.12), (.11, 1.35, 4.12), (.11, 1.35, 4.90), (.11, 1.25, 4.90)], .017); sm.pipe([(.05, FLOOR, 3.93), (.05, CEIL, 3.93)], .0175)
moulded(.20, IN, FLOOR, .98, 5.34, 5.93, "shell"); moulded(.40, 1.00, .94, 1.17, 5.36, 5.66, "shell"); moulded(1.02, IN, FLOOR, .95, 4.15, 5.36, "ledge")
m.decal("dials", (.70, 1.065, 5.3575), (1, 0, 0), (0, 1, 0), .47, .172, "cab_dials")
wheel, ax, ay = (.70, 1.06, 5.03), (1, 0, 0), unit((0, .42, .91))
sm.pipe([add(add(wheel, ax, .235 * math.cos(t)), ay, .235 * math.sin(t)) for t in (2 * math.pi * k / 24 for k in range(25))], .0165, "shell", 8, .0, True)
for t in (.12, 2.0, 3.02, 4.71): sm.pipe([wheel, add(add(wheel, ax, .232 * math.cos(t)), ay, .232 * math.sin(t))], .013, "shell", 6)
sm.pipe([add(wheel, (0, .022, -.012)), (.70, .62, 5.24)], .042, "shell", 10)
moulded(-.045, .145, FLOOR, 1.06, 5.30, 5.56, "ledge"); m.decal("fare", (-.0475, .90, 5.43), (0, 0, -1), (0, 1, 0), .23, .172)
m.face([(-.06, 1.07, 5.32), (-.06, 1.07, 5.54), (.10, 1.20, 5.54), (.10, 1.20, 5.32)], "shell", None, (1, -1, 0)); m.decal("reader", (.019, 1.137, 5.43), (0, 0, -1), (.16, .13, 0), .215, .19)
moulded(-.12, .20, 1.93, 2.05, 5.70, 5.74, "shell"); m.box(.25, 1.15, 1.98, 2.12, 5.86, 5.875, "shell")                   # mirror, blind
print("TRIANGLES", m.tris(), sm.tris(), len(soft) * 130)
assert m.tris() + sm.tris() + len(soft) * 130 <= 60000
cabin.finish(m, sm, soft, SEATS, ASSETS, SAMPLES)

# One door leaf, hinged at the origin and reaching 0.6 m towards the front.
m = Bus()
for z0, z1 in ((.0, .045), (.555, .6)): m.box(-.02, .02, .36, 2.02, z0, z1, "bus_black")
for y0, y1 in ((.36, .50), (1.94, 2.02)): m.box(-.02, .02, y0, y1, .045, .555, "bus_black")
m.box(-.008, .008, .36, 2.02, .6, .612, "shell")                             # rubber where the leaves meet
m.quad([(0, .50, .045), (0, .50, .555), (0, 1.94, .555), (0, 1.94, .045)], "glass", [(0, .50), (.5, .50), (.5, 1.94), (0, 1.94)])
m.pipe([(.02, .82, .50), (.065, .82, .50), (.065, 1.56, .50), (.02, 1.56, .50)], .015, n=8); m.pipe([(.02, 1.10, .09), (.055, 1.10, .09), (.055, 1.10, .50)], .013, n=8)
export(m, "bus_door", ASSETS / "modules", {"type": "vehicle", "tags": ["bus"], "tier": "A", "faces": ["all"], "weight": 1.0})
