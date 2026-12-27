"""The taxi one can get into: the shell of build_taxi.py with a hole for its left rear door, that door, and the inside.
Writes taxi_open, taxi_door, taxi_in, taxi_door_in and taxi_man0 to 2, all in the space of the taxi (front +Z, left +X);
the doors are measured from their hinge. The driver sits on the right. Nothing here is copied from a maker's car.
Light inside is worked out per corner: red the lamp in the ceiling, green what comes in on the left, blue on the right.
Run: blender -b --python-exit-code 1 --python blender/build_taxi_in.py -- assets"""
import json, math, pathlib, random, sys
sys.path.insert(0, str(pathlib.Path(__file__).parent))
from mathutils import Vector
from mathutils.bvhtree import BVHTree
import people
from build_taxi import taxi, HW, RW, Y_BELT, Y_ROOF, DOOR0, DOOR1, DOOR_SILL
from kit import Mesh, export
ASSETS = pathlib.Path(sys.argv[sys.argv.index("--") + 1]); OUT = ASSETS / "modules"
CELLS = json.loads((ASSETS / "textures/cab_taxi.json").read_text())
PEOPLE = json.loads((ASSETS / "people/people.json").read_text())
HINGE = (HW, 0, DOOR1)
XB, YB = HW - .04, Y_BELT + .04              # foot of the windows
IN, FLOOR, TOP = .745, .30, 1.445            # inner skin of the doors, floor, ceiling
LAMP = (0, TOP - .02, -.24)
def wx(y): return XB + (RW - XB) * (y - YB) / (Y_ROOF - YB)      # the side windows lean in


class Room(Mesh):
    """Cuts everything small enough for light at its corners to look right. Points may come in any order round the face."""
    GRAIN = .13
    def __init__(self): super().__init__(); self.normals = {}

    def quad(self, p, mat, uv=None):
        if len(p) != 4 or mat == "glass": return super().quad(p, mat, uv)
        if uv is None:
            probe = Mesh(); probe.quad(p, mat); uv = probe.uv
        d = lambda a, b: math.dist(p[a], p[b])
        nu, nv = (max(1, math.ceil(max(e) / self.GRAIN)) for e in ((d(0, 1), d(3, 2)), (d(0, 3), d(1, 2))))
        def at(q, s, t): return tuple((1 - t) * ((1 - s) * a + s * b) + t * ((1 - s) * e + s * c) for a, b, c, e in zip(*q))
        for i in range(nu):
            for j in range(nv):
                c = [(i / nu, j / nv), ((i + 1) / nu, j / nv), ((i + 1) / nu, (j + 1) / nv), (i / nu, (j + 1) / nv)]
                super().quad([at(p, *k) for k in c], mat, [at(uv, *k) for k in c])

    def face(self, p, mat, to, uv=None):
        """to: a point on the side it is seen from."""
        a, b, c = (Vector(q) for q in p[:3]); n = (b - a).cross(c - a)
        if n.dot(Vector(to) - a) < 0: p, uv = p[::-1], uv[::-1] if uv else None
        self.quad(p, mat, uv)

    def cell(self, name, c, right, up, w, h, lit=False):
        """Part of the sheet on a small flat face; right and up as whoever reads it sees them."""
        u0, v0, u1, v1 = CELLS[name]; r, u = Vector(right).normalized() * (w / 2), Vector(up).normalized() * (h / 2); c = Vector(c)
        self.quad([tuple(q) for q in (c - r - u, c + r - u, c + r + u, c - r + u)], "cab_taxi_lit" if lit else "cab_taxi", [(u0, v1), (u1, v1), (u1, v0), (u0, v0)])

    def sweep(self, x0, x1, line, mat, wide=.62, inside=None, cap=None):
        """A profile of (z, y) drawn from x0 to x1, rounded by its normals. inside: a point (z, y) within it."""
        n = max(1, round((x1 - x0) / wide)); s = 0; zc, yc = inside or (sum(q[0] for q in line) / len(line), sum(q[1] for q in line) / len(line))
        def out(a, b):
            dz, dy = b[0] - a[0], b[1] - a[1]; l = math.hypot(dz, dy) or 1; q = (-dy / l, dz / l); mid = ((a[0] + b[0]) / 2 - zc, (a[1] + b[1]) / 2 - yc)
            return q if q[0] * mid[0] + q[1] * mid[1] > 0 else (-q[0], -q[1])
        flat = [out(a, b) for a, b in zip(line, line[1:])]
        soft = [flat[0]] + [tuple((p + q) for p, q in zip(a, b)) for a, b in zip(flat, flat[1:])] + [flat[-1]]
        for i, (a, b) in enumerate(zip(line, line[1:])):
            l = math.dist(a, b)
            for k in range(n):
                xa, xb = x0 + (x1 - x0) * k / n, x0 + (x1 - x0) * (k + 1) / n; first = len(self.f)
                self.face([(xa, a[1], a[0]), (xb, a[1], a[0]), (xb, b[1], b[0]), (xa, b[1], b[0])], mat, ((xa + xb) / 2, (a[1] + b[1]) / 2 + flat[i][1], (a[0] + b[0]) / 2 + flat[i][0]), [(0, s / wide), (1, s / wide), (1, (s + l) / wide), (0, (s + l) / wide)])
                for f in range(first, len(self.f)):
                    ns = []
                    for v in self.f[f]:
                        t = math.dist((self.v[v][2], self.v[v][1]), a) / l; q = [p * (1 - t) + r * t for p, r in zip(soft[i], soft[i + 1])]; ns.append((0, q[1], q[0]))
                    self.normals[f] = ns
            s += l
        if cap:
            for x, side in ((x0, -1), (x1, 1)):
                for a, b in zip(line, line[1:]): Mesh.quad(self, [(x, a[1], a[0]), (x, b[1], b[0]), (x, yc, zc)] if side < 0 else [(x, b[1], b[0]), (x, a[1], a[0]), (x, yc, zc)], cap)


def seat_front(m, x):
    """A front seat about x, its beads on the driver's side."""
    a, b = x - .25, x + .25
    cushion = [(.52, .34), (.55, .44), (.53, .50), (.46, .525), (.20, .505), (.02, .50)]
    back = [(.03, .50), (-.03, .62), (-.10, .82), (-.155, .98), (-.18, 1.02), (-.215, 1.03), (-.245, 1.005), (-.25, .95), (-.20, .62), (-.16, .36)]
    m.sweep(a, b, cushion, "cab_vinyl", .5, (.25, .40), "in_dark"); m.sweep(a, b, back, "cab_vinyl", .5, (-.13, .70), "in_dark")
    m.box(a + .02, b - .02, FLOOR, .36, .02, .50, "in_dark", "ud")
    if x < 0:
        m.sweep(a + .03, b - .03, [(.44, .537), (.20, .518), (.045, .515)], "cab_beads", .44, (.25, .40)); m.sweep(a + .03, b - .03, [(.044, .52), (-.016, .63), (-.086, .83), (-.143, .99), (-.175, 1.034), (-.218, 1.044), (-.257, 1.012), (-.262, .955)], "cab_beads", .44, (-.13, .70))
    for px in (x - .07, x + .07): m.tube((px, 1.01, -.205), (px, 1.09, -.215), .007, "ext_chrome", 6)
    m.sweep(x - .12, x + .12, [(-.165, 1.08), (-.155, 1.12), (-.165, 1.185), (-.195, 1.205), (-.235, 1.195), (-.255, 1.14), (-.245, 1.09), (-.165, 1.08)], "cab_vinyl", .5, (-.205, 1.145), "ext_black")


def side(m, s, z0, z1, floor=FLOOR - .01):
    """Inside of a door: a card with a seam, an armrest, a winder and a chrome catch."""
    u0, v0, u1, v1 = CELLS["card"]; x = s * IN; to = (0, .6, (z0 + z1) / 2)
    m.face([(x, floor, z0), (x, floor, z1), (x, .90, z1), (x, .90, z0)], "cab_taxi", to, [(u0, v1), (u1, v1), (u1, v0), (u0, v0)])
    m.face([(x, .90, z0), (x, .90, z1), (s * (wx(YB) - .012), YB + .004, z1), (s * (wx(YB) - .012), YB + .004, z0)], "in_dark", (0, 1.2, (z0 + z1) / 2))
    mid = (z0 + z1) / 2; a, b = sorted((x, x - s * .062)); m.box(a, b, .625, .665, mid - .20, mid + .16, "in_dark", "r" if s > 0 else "l")
    a, b = sorted((x - s * .001, x - s * .018)); m.box(a, b, .755, .795, mid + .21, mid + .30, "in_dark", "r" if s > 0 else "l"); m.box(*sorted((x - s * .02, x - s * .030)), .768, .782, mid + .215, mid + .28, "ext_chrome")
    m.tube((x, .52, mid + .02), (x - s * .03, .52, mid + .02), .016, "ext_chrome", 8); m.tube((x - s * .03, .52, mid + .02), (x - s * .036, .46, mid + .12), .008, "ext_chrome", 6); m.tube((x - s * .036, .46, mid + .12), (x - s * .066, .46, mid + .12), .011, "in_dark", 6)


def window(m, s, base, top, y0=YB + .004, y1=Y_ROOF - .055, frame=True):
    """A pane between two heights; base and top are (rear, front). It leans in, and has a rubber edge."""
    q = [(s * wx(y0), y0, base[0]), (s * wx(y0), y0, base[1]), (s * wx(y1), y1, top[1]), (s * wx(y1), y1, top[0])]
    m.quad(q if s > 0 else q[::-1], "glass", [(p[2], p[1]) for p in (q if s > 0 else q[::-1])])
    if frame:
        for a, b in zip(q, q[1:] + q[:1]): m.tube((a[0] - s * .008, a[1], a[2]), (b[0] - s * .008, b[1], b[2]), .011, "in_dark", 5)


def inside():
    m = Room()
    # Floor, tunnel, firewall and sills.
    for a, b, z0, z1 in ((-IN, -.12, -.72, .98), (.12, IN, -.72, .98)): u0, v0, u1, v1 = CELLS["mat"]; m.face([(a, FLOOR, z0), (b, FLOOR, z0), (b, FLOOR, z1), (a, FLOOR, z1)], "cab_taxi", (0, 1, 0), [(u0, v1), (u1, v1), (u1, v0), (u0, v0)])
    m.box(-.12, .12, FLOOR, .40, -.72, .98, "in_dark", "dbf"); m.face([(-IN, FLOOR, .98), (IN, FLOOR, .98), (IN, .90, .98), (-IN, .90, .98)], "in_dark", (0, .6, 0))
    # Sides. The left rear door is a thing of its own.
    for s in (-1, 1):
        side(m, s, DOOR1 + .02, .96); window(m, s, (.00, .86), (-.02, .50))
        if s < 0: side(m, s, DOOR0 + .01, DOOR1 - .02); window(m, s, (-.93, -.12), (-.87, -.14))
        window(m, s, (-1.44, -.99), (-1.15, -.93))
        for z in (DOOR1, DOOR0): m.box(*sorted((s * (IN + .004), s * (IN + .05))), FLOOR, YB, z - .03, z + .03, "in_dark", "ud")        # behind the gaps
        m.face([(s * IN, YB, -1.60), (s * IN, YB, DOOR0 + .01), (s * (wx(YB) - .008), YB + .004, DOOR0 + .01), (s * (wx(YB) - .008), YB + .004, -1.60)], "in_dark", (0, 2, -1.2))
        for z0, z1, r, mat in ((-.06, -.08, .030, "in_dark"), (.92, .54, .026, "in_cream"), (-.96, -.90, .016, "in_dark")): m.tube((s * (wx(YB) - .022), YB, z0), (s * (wx(TOP) - .022), TOP, z1), r, mat, 6)
        q = [(s * (wx(YB) - .016), YB, -1.60), (s * (wx(YB) - .016), YB, -1.45), (s * (wx(TOP) - .016), TOP, -1.16), (s * (wx(TOP) - .016), TOP, -1.24)]; m.face(q, "in_cream", (0, 1.2, -1.2))
        m.face([(s * IN, FLOOR, -1.45), (s * IN, FLOOR, DOOR0), (s * IN, YB, DOOR0), (s * IN, YB, -1.45)], "in_dark", (0, .8, -1.2))
        # Above the windows, and something to hold on to.
        y0 = Y_ROOF - .06; m.face([(s * (wx(y0) - .012), y0, -1.18), (s * (wx(y0) - .012), y0, .54), (s * .55, TOP, .50), (s * .55, TOP, -1.14)], "in_cream", (0, 1.2, 0))
        for z in ((-.62,) if s > 0 else (-.62, .24)):
            x = s * (wx(1.40) - .05); m.tube((x + s * .03, 1.415, z - .10), (x, 1.385, z - .07), .009, "in_cream", 6); m.tube((x, 1.385, z - .07), (x, 1.385, z + .07), .010, "in_cream", 6); m.tube((x, 1.385, z + .07), (x + s * .03, 1.415, z + .10), .009, "in_cream", 6)
        # Belts, from the pillar and for the back seat.
        m.face([(s * .69, 1.24, -.105), (s * .69, 1.24, -.060), (s * .70, .46, -.055), (s * .70, .46, -.10)], "in_dark", (0, .9, -.1)); m.box(*sorted((s * .675, s * .70)), 1.22, 1.27, -.11, -.055, "in_grey")
    # Ceiling, lamp, visors, mirror with a charm.
    u0, v0, u1, v1 = CELLS["liner"]
    m.face([(-.55, TOP, -1.14), (.55, TOP, -1.14), (.55, TOP, .50), (-.55, TOP, .50)], "cab_taxi", (0, 1, 0), [(u0, v1), (u0, v0), (u1, v0), (u1, v1)])
    m.box(-.075, .075, TOP - .022, TOP, -.30, -.18, "in_white", "ud"); m.quad([(-.06, TOP - .023, -.29), (.06, TOP - .023, -.29), (.06, TOP - .023, -.19), (-.06, TOP - .023, -.19)], "em_dome")
    for x in (-.33, .33): m.box(x - .19, x + .19, TOP - .045, TOP - .028, .34, .49, "in_cream")
    m.tube((0, TOP, .50), (0, 1.35, .47), .008, "in_dark", 6); m.box(-.115, .115, 1.30, 1.36, .455, .475, "in_dark"); m.box(-.108, .108, 1.306, 1.354, .452, .4545, "ext_chrome", "f")
    m.tube((.02, 1.30, .465), (.02, 1.215, .465), .0018, "in_red", 4); m.box(.003, .037, 1.180, 1.215, .460, .470, "in_red"); m.tube((.02, 1.18, .465), (.02, 1.11, .465), .007, "in_red", 6)
    # Windscreens.
    for z0, z1, s in ((.98, .56, 1), (-1.60, -1.16, -1)):
        q = [(-XB, YB, z0), (XB, YB, z0), (RW, Y_ROOF, z1), (-RW, Y_ROOF, z1)]; q = q if s > 0 else q[::-1]; m.quad(q, "glass", [(p[0], p[1]) for p in q])
        m.box(-RW, RW, TOP, Y_ROOF - .004, *sorted((z1 - s * .10, z1 - s * .01)), "in_cream", "u")
    # Back seat, its shelf, a box of tissues.
    m.sweep(-.72, .72, [(-.66, FLOOR), (-.62, .42), (-.61, .50), (-.64, .545), (-.72, .56), (-.95, .535), (-1.14, .515)], "cab_vinyl", .48, (-.95, .38))
    m.sweep(-.72, .72, [(-1.13, .50), (-1.15, .56), (-1.24, .80), (-1.315, .97), (-1.345, 1.005), (-1.385, 1.01), (-1.41, .985), (-1.42, .93)], "cab_vinyl", .48, (-1.35, .70))
    m.box(-.055, .055, .55, .575, -1.12, -.98, "in_dark"); m.face([(-.72, .935, -1.41), (.72, .935, -1.41), (.74, .935, -1.60), (-.74, .935, -1.60)], "in_dark", (0, 2, -1.5))
    u0, v0, u1, v1 = CELLS["tissue"]; c = (-.30, -1.49); a, b = .115, .055
    for p in ([(c[0] - a, 0, c[1] + b), (c[0] + a, 0, c[1] + b)], [(c[0] + a, 0, c[1] + b), (c[0] + a, 0, c[1] - b)], [(c[0] - a, 0, c[1] - b), (c[0] - a, 0, c[1] + b)]): m.quad([(p[0][0], .936, p[0][2]), (p[1][0], .936, p[1][2]), (p[1][0], 1.012, p[1][2]), (p[0][0], 1.012, p[0][2])], "cab_taxi", [(u0, v1), (u1, v1), (u1, (v0 + v1) / 2), (u0, (v0 + v1) / 2)])
    m.quad([(c[0] - a, 1.012, c[1] + b), (c[0] + a, 1.012, c[1] + b), (c[0] + a, 1.012, c[1] - b), (c[0] - a, 1.012, c[1] - b)], "cab_taxi", [(u0, v1), (u1, v1), (u1, v0), (u0, v0)])
    for t in range(5): w = t * 1.257; m.quad([(c[0], 1.012, c[1]), (c[0] + .03 * math.cos(w), 1.05, c[1] + .022 * math.sin(w)), (c[0] + .012 * math.cos(w + .6), 1.075, c[1] + .012 * math.sin(w + .6)), (c[0] + .028 * math.cos(w + 1.25), 1.045, c[1] + .02 * math.sin(w + 1.25))], "in_white")
    for x in (.36, -.36): seat_front(m, x)
    # What a passenger reads: on the backs of the front seats and by the ceiling.
    back = lambda x, y, name, w, h: m.cell(name, (x, y, -.2535 + (.95 - y) * .1515 - .004), (-1, 0, 0), (0, 1, -.15), w, h)
    back(.36, .86, "fares", .30, .20); back(-.36, .87, "belt", .26, .104); back(-.36, .74, "thanks", .24, .096)
    m.cell("smoke", (.36, TOP - .003, .27), (-1, 0, 0), (0, 0, 1), .10, .10)
    dash(m)
    return m


def dash(m):
    top = [(.97, .945), (.80, .945), (.66, .935), (.615, .915), (.60, .87), (.60, .66), (.64, .56), (.74, .50)]
    m.sweep(-IN, IN, top, "in_dark", .8, (.85, .70)); n = (-1, 0, 0), (0, 1, 0)
    # In front of the driver: dials under a hood, and the wheel.
    m.sweep(-.57, -.15, [(.76, .945), (.68, 1.03), (.60, 1.035), (.575, 1.01), (.60, .99)], "in_dark", .8, (.70, .95), "in_dark"); m.cell("dials", (-.36, .945, .5965), *n, .34, .12, True)
    c, r, tilt = Vector((-.36, .845, .435)), .185, Vector((0, .42, -.91)).normalized(); u = Vector((1, 0, 0)); w = tilt.cross(u)
    ring = [c + (u * math.cos(t) + w * math.sin(t)) * r for t in (2 * math.pi * k / 20 for k in range(20))]
    for a, b in zip(ring, ring[1:] + ring[:1]): m.tube(tuple(a), tuple(b), .013, "ext_black", 6)
    for t in (.15, math.pi - .15, -math.pi / 2): m.tube(tuple(c), tuple(c + (u * math.cos(t) + w * math.sin(t)) * r), .012, "ext_black", 5)
    m.tube(tuple(c + tilt * .012), tuple(c - tilt * .03), .05, "ext_black", 10); m.tube(tuple(c), (-.36, .76, .64), .028, "in_dark", 8); m.tube((-.36, .79, .53), (-.53, .84, .50), .006, "in_dark", 5); m.tube((-.36, .79, .53), (-.20, .87, .47), .007, "in_dark", 5)
    # The middle: air, radio, ashtray. To the left of it the glove box.
    for x in (-.07, .07, .62, -.66): m.cell("vent", (x, .84, .5985), *n, .11, .055)
    m.cell("radio", (0, .755, .5985), *n, .21, .070, True); m.cell("tray", (0, .69, .5985), *n, .16, .040); m.cell("glove", (.40, .765, .5985), *n, .34, .150)
    # On top: the meter, the plate with the driver on it, three telephones, a lucky cat, and the flag in the windscreen.
    m.box(-.115, .075, .945, 1.025, .66, .76, "ext_black"); m.cell("meter", (-.02, .985, .6585), *n, .18, .072, True)
    m.box(.29, .47, .945, 1.045, .700, .708, "in_grey"); m.cell("plate", (.38, .995, .6985), *n, .172, .092)
    for i, x in enumerate((-.17, -.23, -.60)): m.box(x - .021, x + .021, .945, 1.040, .675, .690, "ext_black" if i != 1 else "in_steel"); m.cell("phone", (x, .993, .6735), *n, .038, .086, True)
    m.ball((.255, .975, .78), .030, .036, .026, "in_yellow", 8, 6); m.ball((.255, 1.022, .775), .024, .022, .022, "in_yellow", 8, 5); m.tube((.281, .985, .765), (.289, 1.045, .758), .008, "in_yellow", 6)
    for x in (.239, .271): m.tube((x, 1.036, .775), (x, 1.052, .775), .007, "in_yellow", 4)
    m.tube((.50, .945, .82), (.50, 1.02, .82), .006, "in_steel", 5); m.box(.43, .57, 1.02, 1.09, .815, .825, "in_red", "f"); q = CELLS["flag"]; m.quad([(.43, 1.02, .826), (.57, 1.02, .826), (.57, 1.09, .826), (.43, 1.09, .826)], "cab_taxi_lit", [(q[0], q[3]), (q[2], q[3]), (q[2], q[1]), (q[0], q[1])])
    m.tube((0, .40, .34), (0, .58, .30), .009, "in_steel", 6); m.ball((0, .60, .296), .022, .022, .022, "ext_black", 8, 6)      # lever


def door_out():
    """The skin of the left rear door, closed, in the space of the taxi."""
    m = Mesh(); z0, z1 = DOOR0 + .006, DOOR1 - .006; x = HW - .001
    m.quad([(x, DOOR_SILL + .005, z0), (x, Y_BELT - .02, z0), (x, Y_BELT - .02, z1), (x, DOOR_SILL + .005, z1)][::-1], "taxi_red")
    m.quad([(x, Y_BELT - .02, z0), (x - .04, YB, z0), (x - .04, YB, z1), (x, Y_BELT - .02, z1)][::-1], "taxi_red")
    for z in (z0, z1): m.quad([(x, DOOR_SILL + .005, z), (IN + .004, DOOR_SILL + .005, z), (IN + .004, YB, z), (x - .04, YB, z), (x, Y_BELT - .02, z)][::1 if z == z0 else -1], "taxi_red")
    m.quad([(IN + .004, DOOR_SILL + .005, z0), (x, DOOR_SILL + .005, z0), (x, DOOR_SILL + .005, z1), (IN + .004, DOOR_SILL + .005, z1)], "taxi_red")
    m.box(HW + .014, HW + .022, .80, .835, -.905, -.775, "ext_chrome"); m.box(HW + .014, HW + .022, .43, .465, z0 + .01, z1 - .01, "bus_black")
    for a, b in (((-.945, YB), (-.885, Y_ROOF - .045)), ((-.885, Y_ROOF - .045), (-.135, Y_ROOF - .045)), ((-.135, Y_ROOF - .045), (-.115, YB))):
        m.tube((wx(a[1]) + .008, a[1], a[0]), (wx(b[1]) + .008, b[1], b[0]), .014, "ext_grey", 5)
    return m


def door_in():
    m = Room(); side(m, 1, DOOR0 + .012, DOOR1 - .012, DOOR_SILL + .006); window(m, 1, (-.93, -.12), (-.87, -.14)); y = 1.03
    m.cell("smoke", (wx(y) - .007, y, -.21), (0, 0, 1), (-.18, 1, 0), .075, .075); return m


def man(who, asleep=False):
    """A driver behind the wheel."""
    m = Room(); parts, _ = people.skin(people.load(ASSETS, who), PEOPLE["rigs"][who], PEOPLE["poses"]["sit_m"]["frames"][0], True); k = .95
    for mat, v, n, uv, tris in parts:
        for t in tris:
            m.normals[len(m.f)] = [tuple(map(float, n[i])) for i in t]
            Mesh.quad(m, [(-.36 + float(v[i][0]) * k, .505 + float(v[i][1]) * k, .235 + float(v[i][2]) * k) for i in t], mat, [tuple(map(float, uv[i])) for i in t])
    return m


def bake(meshes, extra):
    """Light at every corner of every mesh, blocked by all of them and by the shell."""
    v, f, own = [], [], []
    for m in [*meshes, extra]:
        base = len(v); v += [Vector(p) for p in m.v]
        for i, q in enumerate(m.f):
            if m.names[m.m[i]] in ("glass", "em_dome") or m.names[m.m[i]].startswith("whoh"): continue
            f.append([base + k for k in q]); own.append(m.names[m.m[i]])
    tree = BVHTree.FromPolygons(v, f)
    lamps = [Vector(LAMP) + Vector((x, -.012, z)) for x in (-.04, .04) for z in (-.03, .03)]
    fan = lambda n: [Vector((math.sqrt(u) * math.cos(t), math.sqrt(u) * math.sin(t), math.sqrt(1 - u))) for u, t in (((i + .5) / n, i * 2.399963) for i in range(n))]; few, many = fan(120), fan(400)
    def lamp(p, n):
        e = 0
        for q in lamps:
            l = q - p; d = l.length; c = n.dot(l) / d
            if c > 0 and tree.ray_cast(p, l / d, d - .02)[0] is None: e += c / (d * d + .03) / len(lamps)
        return e
    def sky(w): return 1.0 if -.12 < w.y < .75 else .35      # signs and lamps stand low; the road gives some of it back
    def gather(p, n, bounce, dirs):
        a = n.orthogonal().normalized(); b = n.cross(a); r = [0, 0, 0]
        for d in dirs:
            w = a * d.x + b * d.y + n * d.z; hit, hn, i, _ = tree.ray_cast(p, w, 6)
            if hit is None: r[1 if w.x > 0 else 2] += sky(w)
            elif bounce is not None:
                for c in range(3): r[c] += bounce[i][c]
        return [c / len(dirs) for c in r]
    # What each face gives back, from its middle: of the light that comes straight, then twice more of what the others give back.
    first = None
    for _ in range(3):
        now = []
        for q, name in zip(f, own):
            pts = [v[k] for k in q]; c = sum(pts, Vector()) / len(pts); n = (pts[1] - pts[0]).cross(pts[2] - pts[0])
            if n.length < 1e-9: now.append((0, 0, 0)); continue
            n.normalize(); p = c + n * .006; g = gather(p, n, first, few); g[0] += lamp(p, n) * .32; back = {"in_dark": .06, "ext_black": .04, "bus_black": .03}.get(name, .30); now.append([x * back for x in g])
        first = now
    out = []
    for m in meshes:
        cache, light = {}, []
        for i, q in enumerate(m.f):
            pts = [Vector(m.v[k]) for k in q]; flat = (pts[1] - pts[0]).cross(pts[2] - pts[0]); flat = flat.normalized() if flat.length > 1e-9 else Vector((0, 1, 0))
            mid = sum(pts, Vector()) / len(pts)
            for p, n in zip(pts, m.normals.get(i, [flat] * len(q))):
                n = Vector(n).normalized(); key = tuple(round(c, 3) for c in (*p, *n))
                if key not in cache: q_ = p + (mid - p) * .06 + n * (.02 if i in m.normals else .007); g = gather(q_, n, first, many); g[0] += lamp(q_, n) * .32; cache[key] = g
                light.append(cache[key])
        out.append(light)
    return out


if __name__ == "__main__":
    shell, skin, room, card = taxi(door=True), door_out(), inside(), door_in()
    men = [man(w) for w in ("ma09", "bm02", "ma03")]
    both = Mesh()
    for m in (shell, skin): base = len(both.v); both.v += m.v; both.f += [tuple(base + k for k in q) for q in m.f]; both.m += [both._mat(m.names[i]) for i in m.m]
    lit = bake([room, card], both); on = bake([room, card, men[0]], both)[2]; lights = [on] + [bake([m, room, card], both)[0] for m in men[1:]]
    for m in (skin, card): m.v = [(x - HINGE[0], y, z - HINGE[2]) for x, y, z in m.v]
    meta = {"type": "vehicle", "tags": ["vehicle"], "tier": "A", "faces": ["all"], "weight": 1.0}
    export(shell, "taxi_open", OUT, meta); export(skin, "taxi_door", OUT, meta); export(room, "taxi_in", OUT, meta, lit[0]); export(card, "taxi_door_in", OUT, meta, lit[1])
    for i, (m, l) in enumerate(zip(men, lights)): export(m, f"taxi_man{i}", OUT, meta, l)
    assert room.tris() < 16000, room.tris()
