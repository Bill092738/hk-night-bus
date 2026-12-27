"""The outside of the bus. Its shape has what the three-axle air-conditioned double-deckers of Hong Kong had in common
around 2000: round corners, a black mask round windscreens and blind, wheel arches, grilles at the back. Livery, operator,
lettering and number plate are invented; there is no maker's badge. See docs/references.md."""
from bus_mesh import *

R = .16                                      # corners, seen from above
FRONT_AXLE, REAR_AXLES, ARCH, TYRE = 3.7, (-3.05, -4.30), .575, .50


def build(m, sm, soft, X, Z, LOW, UP, DOORS):
    def moulded(x0, x1, y0, y1, z0, z1, mat): soft.append((x0, x1, y0, y1, -z1, -z0, mat))
    flat = lambda a, b: (a, b)

    def corner(sx, sz, d, k, n=6):
        """Point k of n round a corner, d metres inside the skin."""
        a = math.pi / 2 * k / n; return sx * (X - R + (R - d) * math.cos(a)), sz * (Z - R + (R - d) * math.sin(a))

    # ---- sides
    for s in (-1, 1):
        def skin(z0, z1, y0, y1, mat, d=0): m.face([(s * (X - d), y0, z0), (s * (X - d), y0, z1), (s * (X - d), y1, z1), (s * (X - d), y1, z0)], mat, None, (s, 0, 0))
        E = Z - R
        spans, z = [], -E
        for d0, d1 in (sorted(DOORS) if s < 0 else []): spans.append((z, d0 - .04)); z = d1 + .04
        spans.append((z, E))
        for z0, z1 in spans:                                                  # skirt with its wheel arches
            axles = [a for a in (*REAR_AXLES, FRONT_AXLE) if z0 < a < z1]; cuts = [z0]
            for a in sorted(axles):
                cuts += [a - ARCH, a + ARCH]
                rim = [(a - ARCH * math.cos(math.pi * k / 16), TYRE - .02 + ARCH * math.sin(math.pi * k / 16)) for k in range(17)]
                for (p, py), (q, qy) in zip(rim, rim[1:]): m.face([(s * X, py, p), (s * X, qy, q), (s * X, LOW[0], q), (s * X, LOW[0], p)], "bus_paint", None, (s, 0, 0))
                sm.pipe([(s * (X + .004), .30, a - ARCH)] + [(s * (X + .004), y, p) for p, y in rim] + [(s * (X + .004), .30, a + ARCH)], .020, "ext_black", 6, 0)
                m.face([(s * (X - .052), y, p) for p, y in [(a - ARCH, .30)] + rim + [(a + ARCH, .30)]], "ext_black", None, (s, 0, 0))
                for (p, py), (q, qy) in zip(rim, rim[1:]): m.face([(s * X, py, p), (s * X, qy, q), (s * (X - .052), qy, q), (s * (X - .052), py, p)], "ext_black", None, (0, .48 - (py + qy) / 2, a - (p + q) / 2))
                wheel(sm, s, a, X)
            cuts.append(z1)
            for a, b in zip(cuts[::2], cuts[1::2]):
                if b - a < .01: continue
                skin(a, b, .36, LOW[0], "bus_paint"); m.face([(s * X, .36, a), (s * X, .36, b), (s * (X - .03), .28, b), (s * (X - .03), .28, a)], "ext_grey", None, (s, -1, 0))
                n = max(1, round((b - a) / 1.35))
                for i in range(1, n): zc = a + (b - a) * i / n; m.box(*sorted((s * X, s * (X + .0015))), .36, LOW[0] - .03, zc - .004, zc + .004, "ext_black", "ud")          # joints of the panels
        skin(-E, E, LOW[1], LOW[1] + .10, "bus_trim"); skin(-E, E, LOW[1] + .10, UP[0], "bus_paint"); skin(-E, E, UP[1], 4.24, "bus_trim")
        for y in (LOW[1] + .10, UP[0] - .05): m.box(*sorted((s * X, s * (X + .006))), y - .009, y + .009, -E, E, "ext_grey")                                              # rubbing strips
        for z0, z1, y0, y1 in [(a, b, *LOW) for a, b in spans] + [(-E, E, *UP)]:                                                                                        # glass is set in black
            for y in (y0, y1): m.box(*sorted((s * (X - .03), s * (X + .004))), y - .022, y + .022, z0, z1, "ext_black")
        for zc in (-5.2 + i * 2.05 for i in range(6)):                                                                                                                  # side markers, none in a doorway
            if s > 0 or not any(d0 - .1 < zc < d1 + .1 for d0, d1 in DOORS): m.box(*sorted((s * X, s * (X + .012))), LOW[0] - .10, LOW[0] - .065, zc - .05, zc + .05, "ext_amber")
        for zc in (-5.35,): m.decal("grille", (s * (X + .002), .78, zc), (0, 0, s), (0, 1, 0), .70, .52)
        m.decal("grille", (s * (X + .002), 2.56, -5.25), (0, 0, s), (0, 1, 0), .80, .42)
        m.decal("name", (s * (X + .002), 2.56, 1.9 if s < 0 else 2.4), (0, 0, s), (0, 1, 0), 2.30, .46)
        m.decal("fleet", (s * (X + .002), .88, 2.75 if s < 0 else 4.75), (0, 0, s), (0, 1, 0), .34, .10)
        if s > 0: m.box(X, X + .008, .52, .80, 1.55, 1.86, "ext_grey"); m.decal("advert", (X + .003, 2.56, -1.55), (0, 0, 1), (0, 1, 0), 4.60, .72)                             # fuel; and what pays for it
        else:
            m.decal("advert", (-X - .003, 2.56, -2.0), (0, 0, -1), (0, 1, 0), 4.60, .72)
            m.box(-X - .02, -X, 2.24, 2.50, 4.10, 5.20, "ext_black"); m.face([(-X - .0215, 2.265, 5.17), (-X - .0215, 2.265, 4.13), (-X - .0215, 2.475, 4.13), (-X - .0215, 2.475, 5.17)], "dest", [(0, 1), (1, 1), (1, 0), (0, 0)], (-1, 0, 0))   # number by the door
            m.decal("enter", (-X - .003, 1.62, 5.72), (0, 0, -1), (0, 1, 0), .13, .26)

    # ---- corners and roof
    for sx in (-1, 1):
        for sz in (-1, 1):
            lintel = 4.24
            for y0, y1, mat, d0 in ((.28, .36, "ext_grey", .03), (.36, LOW[1], "bus_paint", 0), (LOW[1], LOW[1] + .10, "bus_trim", 0), (LOW[1] + .10, UP[1], "bus_paint", 0), (UP[1], lintel, "bus_trim", 0)):
                sm.grid([[(p[0], y, p[1]) for p in (corner(sx, sz, d, k) for k in range(7))] for y, d in ((y0, d0), (y1, 0))], mat, flat, (0, (y0 + y1) / 2, sz * (Z - .8)))
    rings = [(0, 4.24), (.010, 4.292), (.040, 4.342), (.085, 4.378), (R - .001, 4.398)]
    def ring(d, y):
        p = []
        for sx, sz, order in ((1, 1, 1), (-1, 1, -1), (-1, -1, 1), (1, -1, -1)): p += [(a, y, b) for a, b in (corner(sx, sz, d, k) for k in (range(7) if order > 0 else range(6, -1, -1)))]
        return p + p[:1]
    sm.grid([ring(d, y) for d, y in rings], "bus_trim", flat, (0, 3.2, 0))
    m.face([(X - R, 4.398, Z - R), (-X + R, 4.398, Z - R), (-X + R, 4.398, -Z + R), (X - R, 4.398, -Z + R)], "bus_trim", None, (0, 1, 0))
    for i in range(1, 8): zc = -Z + 1.5 * i; m.box(-1.02, 1.02, 4.398, 4.410, zc - .02, zc + .02, "ext_grey", "d")
    moulded(-.85, .85, 4.39, 4.50, -5.3, -3.1, "bus_trim"); m.decal("grille", (0, 4.502, -4.2), (1, 0, 0), (0, 0, 1), 1.3, 1.5)

    # ---- front
    W = X - R
    def front(y0, y1, mat, z=Z, w=W): m.face([(-w, y0, z), (w, y0, z), (w, y1, z), (-w, y1, z)], mat, None, (0, 0, 1))
    front(.36, 1.05, "bus_paint"); front(2.12, 2.90, "ext_black"); front(4.20, 4.24, "bus_trim")
    for y0, y1 in ((1.00, 1.08), (2.09, 2.16), (2.86, 2.93), (4.16, 4.22)): m.box(-W, W, y0, y1, Z - .02, Z + .012, "ext_black")
    for s in (-1, 1):
        for y0, y1 in ((1.05, 2.12), (2.90, 4.20)): m.box(*sorted((s * W, s * (W - .045))), y0, y1, Z - .02, Z + .010, "ext_black")
    m.box(-1.0, 1.0, 2.30, 2.84, Z, Z + .016, "ext_black"); q = Z + .018
    m.face([(.95, 2.36, q), (-.95, 2.36, q), (-.95, 2.8, q), (.95, 2.8, q)], "dest", [(0, 1), (1, 1), (1, 0), (0, 0)], (0, 0, 1))
    moulded(-1.06, 1.06, 2.13, 2.20, Z - .01, Z + .10, "ext_black")                                                         # peak over the driver
    m.box(-W, W, .92, 1.02, Z, Z + .010, "ext_black"); m.decal("badge", (0, .80, Z + .003), (-1, 0, 0), (0, 1, 0), .62, .155)
    moulded(-1.205, 1.205, .285, .50, Z - .13, Z + .115, "ext_grey"); moulded(-.62, .62, .335, .445, Z + .06, Z + .135, "ext_black")
    m.decal("plate_front", (0, .60, Z + .004), (-1, 0, 0), (0, 1, 0), .52, .112)
    for s in (-1, 1):
        a, b = sorted((s * .60, s * 1.115)); moulded(a, b, .56, .845, Z - .03, Z + .022, "ext_black")
        for x, r, mat in ((.735, .088, "em_head"), (.925, .080, "ext_lens")):
            dish(sm, (s * x, .705, Z + .024), r, mat)
        m.box(*sorted((s * 1.02, s * 1.09)), .60, .81, Z + .018, Z + .032, "ext_amber", "b")
        for x0, y0, x1, y1 in ((s * .16, 1.02, s * .20 + .52, 1.42),): sm.pipe([(x0, y0, Z + .030), ((x0 + x1) / 2, y0 + .06, Z + .050), (x1, y1 - .18, Z + .026)], .011, "ext_black", 6, .04)
        sm.pipe([(s * .20 + .10, 1.10, Z + .022), (s * .20 + .62, 1.24, Z + .022)], .009, "ext_black", 5)
        # Mirrors on arms, like ears.
        sm.pipe([(s * 1.19, 2.16, Z - .10), (s * 1.36, 2.20, Z + .10), (s * 1.42, 2.06, Z + .16)], .017, "ext_black", 7, .06)
        moulded(*sorted((s * 1.335, s * 1.525)), 1.68, 2.08, Z + .125, Z + .205, "ext_black"); m.box(*sorted((s * 1.352, s * 1.508)), 1.71, 2.05, Z + .1215, Z + .1235, "ext_chrome")
        for y in (4.08,): m.box(*sorted((s * 1.0, s * 1.07)), y - .02, y + .02, Z + .008, Z + .020, "ext_amber", "b")

    # ---- back
    def rear(y0, y1, mat, z=-Z, w=W): m.face([(-w, y0, z), (w, y0, z), (w, y1, z), (-w, y1, z)], mat, None, (0, 0, -1))
    for y0, y1, mat in ((.36, LOW[1], "bus_paint"), (LOW[1], LOW[1] + .10, "bus_trim"), (LOW[1] + .10, 3.10, "bus_paint"), (3.95, UP[1], "bus_paint"), (UP[1], 4.24, "bus_trim")): rear(y0, y1, mat)
    for y in (3.10, 3.95): m.box(-W, W, y - .025, y + .025, -Z - .012, -Z + .02, "ext_black")
    for s in (-1, 1): m.box(*sorted((s * W, s * (W - .05))), 3.10, 3.95, -Z - .010, -Z + .02, "ext_black")
    m.box(-.86, .86, .74, 1.98, -Z - .016, -Z, "bus_paint"); m.box(-.80, .80, .80, 1.92, -Z - .020, -Z - .012, "ext_grey")       # engine cover
    for y in (1.10, 1.62): m.decal("grille", (0, y, -Z - .0215), (1, 0, 0), (0, 1, 0), 1.50, .46)
    m.box(-.34, .34, 2.28, 2.56, -Z - .022, -Z, "ext_black"); m.face([(-.30, 2.31, -Z - .0235), (.30, 2.31, -Z - .0235), (.30, 2.53, -Z - .0235), (-.30, 2.53, -Z - .0235)], "dest", [(0, 1), (.44, 1), (.44, 0), (0, 0)], (0, 0, -1))
    m.decal("name", (0, 2.80, -Z - .003), (1, 0, 0), (0, 1, 0), 1.60, .32); m.decal("plate_rear", (0, .62, -Z - .004), (1, 0, 0), (0, 1, 0), .52, .112); m.decal("fleet", (.62, .62, -Z - .003), (1, 0, 0), (0, 1, 0), .30, .088)
    moulded(-1.205, 1.205, .285, .50, -Z - .10, -Z + .13, "ext_grey"); sm.pipe([(-.92, .27, -5.6), (-.92, .27, -Z - .04)], .045, "ext_grey", 9)
    for s in (-1, 1):
        a, b = sorted((s * .90, s * 1.10)); moulded(a, b, .70, 1.62, -Z - .030, -Z + .03, "ext_black")
        for y, mat in ((.84, "ext_lens"), (1.03, "em_tail"), (1.24, "ext_amber"), (1.45, "em_tail")): dish(sm, (s * 1.0, y, -Z - .032), .072, mat, -1)
        for y in (3.0, 4.10): m.box(*sorted((s * .98, s * 1.07)), y - .025, y + .025, -Z - .014, -Z, "em_tail" if y > 4 else "ext_amber", "f")


def dish(sm, c, r, mat, way=1):
    """A round lamp: chrome ring, domed glass."""
    n = 14; P = lambda q, z, k: (c[0] + q * math.cos(2 * math.pi * k / n), c[1] + q * math.sin(2 * math.pi * k / n), c[2] + way * z)
    behind = (c[0], c[1], c[2] - way * .3); flat = lambda i, j: (i, j)
    sm.grid([[P(q, z, k) for k in range(n + 1)] for q, z in ((r * 1.18, -.004), (r * 1.12, .008), (r, .004))], "ext_chrome", flat, behind)
    sm.grid([[P(q, z, k) for k in range(n + 1)] for q, z in ((r, .003), (r * .72, .014), (r * .36, .020), (.0006, .021))], mat, flat, behind)


def wheel(sm, s, zc, X):
    """Tyre and a rim with holes, as deep as the skin of the bus allows."""
    n = 28; P = lambda r, d, k: (s * (X - d), TYRE + r * math.sin(2 * math.pi * k / n), zc + r * math.cos(2 * math.pi * k / n))
    inside = (s * (X - 1), TYRE, zc); flat = lambda i, j: (i, j); ring = lambda rows, mat: sm.grid([[P(r, d, k) for k in range(n + 1)] for r, d in rows], mat, flat, inside)
    ring([(TYRE, .050), (TYRE - .006, .020), (.455, .006), (.36, .004), (.315, .014)], "ext_tyre")
    ring([(.315, .012), (.295, .010), (.285, .036), (.235, .044)], "ext_grey"); ring([(.235, .044), (.15, .040), (.135, .018), (.09, .010), (.0006, .008)], "ext_grey")
    for i in range(8):                                                          # wheel nuts, and dark openings between them
        a = 2 * math.pi * i / 8; y, z = TYRE + .182 * math.sin(a), zc + .182 * math.cos(a); sm.pipe([(s * (X - .046), y, z), (s * (X - .026), y, z)], .013, "ext_chrome", 5)
        a += math.pi / 8; y, z = TYRE + .258 * math.sin(a), zc + .258 * math.cos(a); m = [(s * (X - .0385), y + .026 * math.sin(t), z + .026 * math.cos(t)) for t in (2 * math.pi * k / 7 for k in range(7))]; sm.face(m, "ext_black", None, (s, 0, 0))
