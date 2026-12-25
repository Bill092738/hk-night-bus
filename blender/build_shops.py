"""Three small shops with modelled interiors: convenience store (6 x 5.4 m), ramen bar and izakaya (3 x 6 m each).
Origin is the floor at the middle of the shopfront; the room runs back along -Z. Light, shadow and one bounce are baked
into the vertices here, so the game only multiplies.
Run: blender -b --python-exit-code 1 --python blender/build_shops.py -- assets/modules [name]"""
import json, math, pathlib, random, sys
sys.path.insert(0, str(pathlib.Path(__file__).parent))
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from kit import Mesh, MATERIALS, export

ARGS = sys.argv[sys.argv.index("--") + 1:]
ATLAS = json.loads((pathlib.Path(__file__).parent / "shop_atlas.json").read_text())
BUDGET, CEIL = 16000, 2.6


class Shop(Mesh):
    def __init__(self):
        super().__init__(); self.t = [(0, 0, 0, 0)]; self.lamps = []; self.emit = []; self.rng = random.Random(5)

    # --- placement -----------------------------------------------------------------------------------
    def at(self, x, y, z, turn=0): self.t.append((x, y, z, math.radians(turn))); return self
    def __enter__(self): return self
    def __exit__(self, *_): self.t.pop()

    def quad(self, p, mat, uv=None):
        for x, y, z, a in reversed(self.t[1:]):
            c, s = math.cos(a), math.sin(a)
            p = [(x + q[0] * c + q[2] * s, y + q[1], z - q[0] * s + q[2] * c) for q in p]
        if mat.startswith("in_") or mat.startswith("ine_"): uv = [(0, 0)] * len(p)
        n = 1
        if (mat.startswith("in_") or mat == "inx") and len(p) == 4:
            size = [math.dist(p[i], p[(i + 1) % 4]) for i in range(2)]
            nu, nv = (max(1, math.ceil(l / .42)) for l in size)
            if nu * nv > 1:
                mix = lambda q, u, v: tuple((q[0][k] * (1 - u) + q[1][k] * u) * (1 - v) + (q[3][k] * (1 - u) + q[2][k] * u) * v for k in range(len(q[0])))
                for i in range(nu):
                    for j in range(nv):
                        c = [(i / nu, j / nv), ((i + 1) / nu, j / nv), ((i + 1) / nu, (j + 1) / nv), (i / nu, (j + 1) / nv)]
                        super().quad([mix(p, *q) for q in c], mat, [mix(uv, *q) for q in c])
                return
        super().quad(p, mat, uv)

    def pic(self, p, cell, glow=False, part=(0, 0, 1, 1)):
        """Atlas cell on four points: bottom left, bottom right, top right, top left as read."""
        x, y, w, h = ATLAS["cells"][cell]; N = ATLAS["size"]; e = .75
        u0, u1 = x + e + (w - 2 * e) * part[0], x + e + (w - 2 * e) * part[2]
        v0, v1 = y + e + (h - 2 * e) * part[1], y + e + (h - 2 * e) * part[3]
        self.quad(p, "inxe" if glow else "inx", [(u0 / N, v1 / N), (u1 / N, v1 / N), (u1 / N, v0 / N), (u0 / N, v0 / N)])

    def front(self, x0, x1, y0, y1, z, cell, glow=False, part=(0, 0, 1, 1)):
        self.pic([(x0, y0, z), (x1, y0, z), (x1, y1, z), (x0, y1, z)], cell, glow, part)

    def tiles(self, a, b, c, d, cell, nu, nv):
        """Repeat a cell over a quad (atlas cells cannot wrap)."""
        mix = lambda u, v: tuple((a[k] * (1 - u) + b[k] * u) * (1 - v) + (d[k] * (1 - u) + c[k] * u) * v for k in range(3))
        for i in range(nu):
            for j in range(nv): self.pic([mix(i / nu, j / nv), mix((i + 1) / nu, j / nv), mix((i + 1) / nu, (j + 1) / nv), mix(i / nu, (j + 1) / nv)], cell)

    # --- light ---------------------------------------------------------------------------------------
    def lamp(self, c, size, color, power): self.lamps.append((Vector(c), size, Vector(color) * power))
    def spill(self, pos, normal, color, size): self.emit.append([*pos, *normal, *color, size])

    # --- shared furniture ----------------------------------------------------------------------------
    def room(self, W, D, floor, wall, ceiling):
        w = W / 2 - .03
        nu, nv = max(1, round(W / 2)), max(1, round(D))
        F = [(-w, 0, 0), (w, 0, 0), (w, 0, -D), (-w, 0, -D)]
        self.tiles(*F, floor, nu, nv) if floor in ATLAS["cells"] else self.quad(F, floor)
        self.quad([(-w, CEIL, -D), (w, CEIL, -D), (w, CEIL, 0), (-w, CEIL, 0)], ceiling)
        for P, n in (([(-w, 0, -D), (w, 0, -D), (w, CEIL, -D), (-w, CEIL, -D)], nu), ([(-w, 0, 0), (-w, 0, -D), (-w, CEIL, -D), (-w, CEIL, 0)], nv), ([(w, 0, -D), (w, 0, 0), (w, CEIL, 0), (w, CEIL, -D)], nv)):
            self.tiles(*P, wall, max(1, n // 2), 2) if wall in ATLAS["cells"] else self.quad(P, wall)

    def shell(self, W, sign, trim, jamb):
        """Outside: piers, sign box, and a plinth deep enough to meet a sloping pavement."""
        h = W / 2
        for s in (-1, 1): a, b = sorted((s * h, s * (h - jamb))); self.box(a, b, -.6, CEIL, -.18, .02, trim)
        self.box(-h, h, CEIL, 3.6, -.12, .30, "concrete", "b"); self.box(-h, h, -.6, .0, -.12, .05, "concrete", "b")
        self.box(-h + .06, h - .06, CEIL + .03, 3.32, .30, .42, "metal_dark", "b")
        self.front(-h + .1, h - .1, CEIL + .06, 3.29, .425, sign, True)

    def shelf_goods(self, x0, x1, y, z, h, kinds, every=.105, depth=.16, gap=.12):
        """A row of separate packets facing +Z, a few missing, none quite straight."""
        n = max(1, int((x1 - x0) / every)); kind = None
        for i in range(n):
            if i % 4 == 0 or kind is None: kind, col = self.rng.choice(kinds), self.rng.randrange(8)
            if self.rng.random() < gap: continue
            w = every * .9; x = x0 + every * i + self.rng.uniform(0, .006); d = depth * self.rng.uniform(.6, 1); zf = z - self.rng.uniform(0, .025); hh = h * self.rng.uniform(.92, 1)
            self.front(x, x + w, y, y + hh, zf, kind, part=(col / 8, 0, (col + 1) / 8, 1))
            c = self.rng.choice(("in_red", "in_yellow", "in_teal", "in_cream", "in_blue", "in_green"))
            self.box(x, x + w, y, y + hh, zf - d, zf - .001, c, "df" if kind == "mag" else "dbf")

    def bottle(self, x, y, z, h=.28, r=.035, mat="in_green"):
        self.tube((x, y, z), (x, y + h * .62, z), r, mat, 6); self.tube((x, y + h * .62, z), (x, y + h, z), r * .38, mat, 5)

    def bowl(self, x, y, z, r=.1, mat="in_red", soup=True):
        n = 9
        for i in range(n):
            a, b = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
            p = lambda t, R, Y: (x + R * math.cos(t), Y, z - R * math.sin(t))
            self.quad([p(a, r * .5, y), p(b, r * .5, y), p(b, r, y + r * .75), p(a, r, y + r * .75)], mat)
            if soup: self.quad([(x, y + r * .6, z), p(a, r * .9, y + r * .6), p(b, r * .9, y + r * .6)], "in_soup")

    def stool(self, x, z, h=.62, top="in_red"):
        self.tube((x, 0, z), (x, h, z), .025, "in_steel", 6); self.tube((x, 0, z), (x, .02, z), .16, "in_dark", 10); self.disc(x, .02, z, .16, "in_dark"); self.tube((x, h, z), (x, h + .06, z), .16, top, 10); self.disc(x, h + .06, z, .16, top)

    def disc(self, x, y, z, r, mat, n=10):
        self.quad([(x + r * math.cos(2 * math.pi * i / n), y, z - r * math.sin(2 * math.pi * i / n)) for i in range(n)], mat)

    def person(self, x, z, turn, top, seat=0, apron=None, hat=None, reach=.25, floor=0):
        """Simple figure facing +Z before turning. seat is the height sat on; 0 stands."""
        with self.at(x, floor, z, turn):
            hip = seat + .06 if seat else .86
            leg = "in_navy" if top != "in_navy" else "in_dark"
            for s in (-1, 1):
                if seat: self.tube((s * .09, hip + .03, 0), (s * .10, hip + .02, .36), .07, leg, 6); self.tube((s * .10, hip + .02, .36), (s * .10, max(.04, hip - .46), .34), .05, leg, 6); self.box(s * .10 - .045, s * .10 + .045, max(0, hip - .50), max(.07, hip - .43), .28, .50, "in_dark")
                else: self.tube((s * .09, .05, 0), (s * .09, hip, 0), .072, leg, 6); self.box(s * .09 - .05, s * .09 + .05, 0, .08, -.08, .16, "in_dark")
                self.tube((s * .178, hip + .50, 0), (s * .23, hip + .24, .10), .048, top, 6); self.tube((s * .23, hip + .24, .10), (s * .12, hip + .30, .10 + reach), .038, "in_skin", 6)
            self.ball((0, hip + .27, 0), .20, .34, .13, top, 9, 6); self.tube((0, hip + .60, 0), (0, hip + .655, .01), .045, "in_skin", 6)
            self.ball((0, hip + .74, .015), .085, .115, .10, "in_skin", 9, 6); self.ball((0, hip + .765, -.012), .095, .115, .105, hat or "in_hair", 9, 6, 1.0, .46)
            if apron: self.box(-.15, .15, hip - .35 if not seat else hip, hip + .40, .115, .14, apron, "b")

    def ac(self, x, z):
        self.box(x - .42, x + .42, CEIL - .05, CEIL - .001, z - .42, z + .42, "in_white", "u")
        for a in (-.3, .3): self.box(x - .3, x + .3, CEIL - .056, CEIL - .05, z + a - .03, z + a + .03, "in_dark", "u")

    # --- baking --------------------------------------------------------------------------------------
    def bake(self, ambient, room):
        solid = [i for i, m in enumerate(self.m) if not self.names[m].startswith("ine") and self.names[m] != "pane"]
        tree = BVHTree.FromPolygons([Vector(v) for v in self.v], [self.f[i] for i in solid])
        rnd = random.Random(9)
        dirs = []
        for i in range(40):                                      # cosine-weighted directions about +Z
            u, t = (i + .5) / 40, i * 2.399963
            dirs.append(Vector((math.sqrt(u) * math.cos(t), math.sqrt(u) * math.sin(t), math.sqrt(1 - u))))
        # Light sources as points spread over each fitting.
        points = [(c + Vector(((i + .5) / 3 - .5, 0, 0)) * s[0] + Vector((0, 0, (j + .5) / 3 - .5)) * s[1], p / 9) for c, s, p in self.lamps for i in range(3) for j in range(3)]
        W, D = room; ambient = Vector(ambient); out = []
        def direct(p, n):
            e = Vector((0, 0, 0))
            for q, power in points:
                l = q - p; d2 = l.length_squared; d = math.sqrt(d2); c = n.dot(l) / d
                if c > 0 and tree.ray_cast(p, l / d, d - .03)[0] is None: e += power * (c / (d2 + .06))
            return e
        cache = {}
        for f, m in zip(self.f, self.m):
            name = self.names[m]
            if not name.startswith("in") or name.startswith("ine") or name == "inxe": out += [(1, 1, 1)] * len(f); continue
            P = [Vector(self.v[i]) for i in f]; mid = sum(P, Vector()) / len(P)
            if len(P) == 4 and (P[2] - P[3]).length < 1e-4: mid = (P[0] + P[1]) * .4 + P[2] * .2     # pole of a ball
            n = (P[1] - P[0]).cross(P[2] - P[0])
            if n.length < 1e-10 and len(P) > 3: n = (P[2] - P[0]).cross(P[3] - P[0])
            n = n.normalized() if n.length > 1e-10 else Vector((0, 1, 0))
            # Small faces are lit at their middle: their corners are often buried in the next part.
            pull = 1 if max((a - b).length for a in P for b in P) < .16 else .06
            for v in P:
                p = v + (mid - v) * pull + n * .006
                key = tuple(round(c, 3) for c in (*p, *n))
                if key not in cache:
                    a = n.orthogonal().normalized(); b = n.cross(a); open_ = Vector((0, 0, 0))
                    for d in dirs:
                        w = a * d.x + b * d.y + n * d.z
                        hit, hn, _, dist = tree.ray_cast(p, w, 3.0)
                        # Nearby surfaces block the room's ambient light but return some of it.
                        k = 1 if hit is None else .30 + .70 * min(1, dist / 1.6)
                        open_ += ambient * (k * (.75 + .25 * w.y))
                    cache[key] = direct(p, n) + open_ / len(dirs)
                out.append(tuple(cache[key]))
        return out


# ===========================================================================================================
def convenience():
    W, D = 6.0, 5.4; m = Shop(); m.shell(W, "sign_conv", "metal", .10); m.room(W, D, "floor_conv", "in_white", "in_white")
    # Shopfront: low sill, tall panes, sliding door standing open.
    door = (.35, 1.75)
    for a, b in ((-2.9, door[0]), (door[1], 2.9)):
        m.box(a, b, 0, .32, -.10, -.02, "metal", "d"); m.box(a, b, 2.42, 2.6, -.10, -.02, "metal", "u"); m.quad([(a, .32, -.06), (b, .32, -.06), (b, 2.42, -.06), (a, 2.42, -.06)], "pane")
    for x in (-2.9, -1.82, -.74, door[0], door[1], 2.86): m.box(x - .03, x + .03, 0, 2.6, -.11, -.01, "metal", "ud")
    m.box(*door, 2.2, 2.6, -.12, .0, "metal"); m.front(.65, 1.45, 2.24, 2.56, .004, "sticker", True)
    m.quad([(door[1] + .05, .05, -.15), (door[1] + .75, .05, -.15), (door[1] + .75, 2.2, -.15), (door[1] + .05, 2.2, -.15)], "pane")
    m.box(.42, 1.7, .001, .012, -.95, -.15, "in_dark", "d")
    for x, c in ((-2.75, "p_oden"), (-1.65, "p_set"), (-.55, "p_tea"), (2.0, "p_note")): m.front(x, x + .62, 1.42, 2.35, -.05, c)
    # Magazines face into the room, their backs to the window.
    with m.at(-1.55, 0, -.28, 180):
        for k in range(3): y = .35 + k * .36; m.box(-1.2, 1.2, y - .02, y, -.02 - k * .02, .20 - k * .05, "in_steel"); m.shelf_goods(-1.18, 1.18, y, .17 - k * .05, .30, ["mag"], .17, .02, .08)
    # Bottled drinks along the back, glowing.
    for k in range(5):
        x = -2.92 + k * .78
        m.box(x, x + .78, 0, .16, -5.34, -4.72, "in_dark", "db"); m.box(x, x + .78, 2.02, 2.3, -5.34, -4.70, "in_teal", "b"); m.box(x, x + .035, .16, 2.02, -5.34, -4.70, "in_grey", "bud"); m.box(x + .745, x + .78, .16, 2.02, -5.34, -4.70, "in_grey", "bud")
        m.quad([(x, .16, -5.3), (x + .78, .16, -5.3), (x + .78, 2.02, -5.3), (x, 2.02, -5.3)], "in_white")
        for j in range(5): y = .2 + j * .36; m.box(x + .03, x + .75, y - .015, y, -5.28, -4.86, "in_steel", "b"); m.shelf_goods(x + .05, x + .74, y, -4.88, .29, ["bottle", "bottle2"], .085, .06, .05)
        m.box(x + .04, x + .06, .2, 1.98, -4.78, -4.75, "ine_tube", "b"); m.tube((x + .69, .9, -4.66), (x + .69, 1.35, -4.66), .012, "in_steel", 5); m.quad([(x + .04, .18, -4.71), (x + .74, .18, -4.71), (x + .74, 2.0, -4.71), (x + .04, 2.0, -4.71)], "pane")
        m.lamp((x + .39, 1.95, -4.80), (.6, .1), (.85, .97, 1), .30); m.lamp((x + .39, .9, -4.72), (.6, .1), (.85, .97, 1), .16)
    # Chilled meals on the left wall.
    with m.at(-2.93, 0, -2.75, 90):
        m.box(-1.55, 1.55, 0, .42, 0, .68, "in_white", "db"); m.box(-1.55, 1.55, .42, 1.95, 0, .04, "in_white", "db"); m.box(-1.55, 1.55, 1.95, 2.12, 0, .52, "in_teal", "b")
        for s in (-1.55, 1.51): m.box(s, s + .04, .42, 1.95, .04, .50, "in_white", "db")
        for j, d in enumerate((.60, .46, .42, .38)): y = .46 + j * .37; m.box(-1.5, 1.5, y - .02, y, .04, d, "in_steel", "b"); m.shelf_goods(-1.48, 1.48, y, d - .02, .22, ["food", "food2"], .17, .12, .22); m.box(-1.5, 1.5, y - .045, y - .005, d, d + .008, "in_yellow", "b")
        m.box(-1.4, 1.4, 1.93, 1.95, .38, .44, "ine_tube", "u"); m.lamp((0, 1.90, .42), (2.6, .05), (1, .97, .90), .55)
    # Two islands of snacks and noodles.
    for X, kinds in ((-1.12, (["bag", "bag2"], ["box", "tin"])), (.28, (["cup", "cup2"], ["bag", "box"]))):
        with m.at(X, 0, -2.75, 90):
            m.box(-1.15, 1.15, 0, .12, -.30, .30, "in_dark", "d"); m.box(-1.15, 1.15, .12, 1.36, -.02, .02, "in_cream", "d")
            for side, k in ((0, 0), (180, 1)):
                with m.at(0, 0, 0, side):
                    for j in range(4): y = .14 + j * .31; d = .30 - j * .03; m.box(-1.14, 1.14, y - .02, y, .02, d, "in_steel", "b"); m.shelf_goods(-1.12, 1.12, y, d - .015, .24, kinds[k], .125, .14, .10); m.box(-1.14, 1.14, y - .045, y - .003, d, d + .006, "in_white", "b")
        with m.at(X, 0, -1.56): m.shelf_goods(-.28, .28, .14, .26, .26, ["tin", "box"], .11, .1, .05); m.shelf_goods(-.28, .28, .52, .22, .26, ["bag2"], .13, .1, .05); m.box(-.3, .3, .48, .51, 0, .24, "in_steel"); m.box(-.3, .3, .10, .13, 0, .28, "in_steel")
    # Counter on the right with hot food, and the clerk behind it.
    m.box(1.72, 2.2, 0, .92, -4.3, -1.45, "in_teal", "d"); m.box(1.66, 2.24, .92, .97, -4.36, -1.40, "in_cream"); m.box(1.70, 1.72, .25, .40, -4.3, -1.45, "in_yellow")
    with m.at(1.96, .97, -2.35, -90): m.box(-.2, .2, 0, .10, -.16, .16, "in_dark", "d"); m.box(-.18, .18, .10, .30, -.02, .03, "in_dark"); m.front(-.17, .17, .12, .29, .032, "pos", True); 
    with m.at(1.96, .97, -2.35, 90): m.front(-.17, .17, .12, .29, .025, "pos", True)
    m.box(1.74, 2.18, .97, 1.02, -3.95, -3.15, "in_steel"); m.box(1.74, 2.18, 1.46, 1.52, -3.95, -3.15, "in_red")
    for z in (-3.95, -3.17): m.box(1.74, 2.18, 1.02, 1.46, z, z + .02, "in_steel", "ud")
    m.box(1.78, 2.14, 1.44, 1.46, -3.9, -3.2, "ine_warm", "u"); m.lamp((1.95, 1.42, -3.55), (.3, .6), (1, .62, .28), .22); m.box(1.76, 2.16, 1.22, 1.235, -3.92, -3.18, "in_steel")
    for i in range(9):
        z = -3.86 + (i % 5) * .145; y = 1.03 if i < 5 else 1.245; m.tube((1.84, y + .03, z), (2.06, y + .03, z), .028, ("in_soup", "in_yellow", "in_red")[i % 3], 6)
    m.box(1.78, 2.14, .97, 1.13, -3.02, -2.68, "in_steel"); m.box(1.80, 2.12, 1.125, 1.132, -3.0, -2.70, "in_soup")        # fishball pot
    for i in range(8): m.ball((1.85 + (i % 3) * .1, 1.135, -2.95 + (i // 3) * .09), .028, .02, .028, "in_cream", 6, 3, 1, .5)
    with m.at(1.75, .97, -1.75, -90): m.shelf_goods(-.22, .22, 0, 0, .16, ["box", "tin"], .075, .07, 0)
    m.box(2.78, 2.96, .2, 2.0, -4.3, -1.7, "in_grey", "d")
    with m.at(2.78, 0, -3.0, -90):
        for j in range(4): y = .95 + j * .27; m.box(-1.28, 1.28, y - .02, y, 0, .15, "in_steel", "b"); m.shelf_goods(-1.26, 1.26, y, .14, .21, ["tin", "box", "sake"], .10, .1, .06)
        m.pic([(-1.25, 2.08, .1), (1.25, 2.08, .1), (1.25, 2.5, .1), (-1.25, 2.5, .1)], "menu_conv", True)
    m.person(2.48, -2.45, -90, "in_teal", apron="in_apron"); m.person(-.42, -4.12, 170, "in_shirt", reach=.32)
    # Ice cream chest, umbrellas, bins, a half-unpacked delivery, wet-floor sign.
    m.box(2.0, 2.9, 0, .82, -1.0, -.35, "in_white", "d"); m.box(2.04, 2.86, .82, .85, -.96, -.39, "in_blue"); m.front(2.05, 2.85, .2, .7, -.345, "p_tea", part=(0, .3, 1, .6)); m.pic([(2.0, .2, -.95), (2.0, .2, -.4), (2.0, .7, -.4), (2.0, .7, -.95)], "p_set", part=(0, .25, 1, .7))
    m.tube((.12, 0, -.45), (.12, .5, -.45), .13, "in_steel", 8)
    for i in range(5): a = i * 1.3; m.tube((.12 + .06 * math.cos(a), .05, -.45 + .06 * math.sin(a)), (.12 + .12 * math.cos(a), .92, -.45 + .12 * math.sin(a)), .014, ("in_dark", "in_blue", "in_white", "in_red", "in_dark")[i], 5)
    for i, c in enumerate(("in_green", "in_grey")): m.box(-2.85 + i * .42, -2.47 + i * .42, 0, .78, -.98, -.62, c, "d"); m.box(-2.78 + i * .42, -2.54 + i * .42, .55, .68, -.62, -.615, "in_dark")
    m.box(.95, 1.32, 0, .30, -4.35, -4.02, "in_card", "d"); m.box(.98, 1.30, .30, .56, -4.33, -4.05, "in_card", "d")
    for s in (-1, 1): m.quad([(1.05, 0, -1.55 + s * .14), (1.35, 0, -1.55 + s * .14), (1.33, .56, -1.55), (1.07, .56, -1.55)][::s], "in_yellow")
    for z in (-1.1, -2.7, -4.2):
        for x in (-1.5, 1.2): m.box(x - .62, x + .62, CEIL - .04, CEIL - .005, z - .07, z + .07, "ine_tube", "u"); m.lamp((x, CEIL - .07, z), (1.2, .1), (.88, .97, 1), 1.05)
    m.ac(-.15, -2.0); m.ball((2.3, CEIL, -.9), .08, .08, .08, "in_dark", 8, 3, .5, 0); m.tube((-.1, 2.35, -5.33), (-.1, 2.35, -5.30), .13, "in_white", 14)
    m.spill((0, 1.6, .25), (0, 0, 1), (4.4, 5.0, 5.2), 1.3); m.spill((0, 2.95, .6), (0, 0, 1), (2.4, 2.9, 2.8), .9)
    return m, dict(door=[1.05, 0], room=[W, D], ambient=(.17, .185, .19))


def ramen():
    W, D = 3.0, 6.0; m = Shop(); m.shell(W, "sign_ramen", "in_wood_dark", .12); m.room(W, D, "in_grey", "in_plaster", "in_cream")
    # Lattice window on the right, open doorway with a red curtain on the left.
    m.box(.12, 1.38, 0, .85, -.12, -.02, "in_wood_dark", "d"); m.box(.12, 1.38, 2.15, 2.6, -.12, -.02, "in_wood_dark", "u")
    for i in range(8): x = .12 + i * 1.22 / 7; m.box(x, x + .035, .85, 2.15, -.09, -.05, "in_wood_dark", "ud")
    m.box(.12, 1.38, 1.48, 1.52, -.085, -.055, "in_wood_dark"); m.quad([(.12, .85, -.1), (1.38, .85, -.1), (1.38, 2.15, -.1), (.12, 2.15, -.1)], "pane")
    m.box(-1.38, .12, 2.18, 2.6, -.12, -.02, "in_wood_dark", "u"); m.tube((-1.4, 2.16, .06), (.14, 2.16, .06), .016, "in_wood", 6)
    for i in range(4): x = -1.34 + i * .36; z = .06 + .02 * (i % 2); m.front(x, x + .34, 1.62, 2.15, z, "noren_ramen", part=(i / 4, 0, (i + 1) / 4, 1)); m.pic([(x + .34, 1.62, z - .002), (x, 1.62, z - .002), (x, 2.15, z - .002), (x + .34, 2.15, z - .002)], "noren_ramen", part=(i / 4, 0, (i + 1) / 4, .25))
    lantern(m, .75, 2.02, .30, .17, .46)
    # Tiled kitchen wall and dado.
    for i in range(3): z = -.9 - i * 1.6; m.pic([(1.465, .85, z - 1.6), (1.465, .85, z), (1.465, 1.75, z), (1.465, 1.75, z - 1.6)], "tile_white")
    for i in range(3): m.pic([(-1.465, 0, -.1 - i * 1.95), (-1.465, 0, -2.05 - i * 1.95), (-1.465, .95, -2.05 - i * 1.95), (-1.465, .95, -.1 - i * 1.95)], "wood_dark")
    m.box(-1.47, -1.43, .95, .99, -5.95, -.1, "in_wood", "l")
    # Ticket machine by the door.
    m.box(-1.44, -1.08, 0, 1.45, -1.05, -.5, "in_white", "d"); m.pic([(-1.078, .25, -.52), (-1.078, .25, -1.03), (-1.078, 1.42, -1.03), (-1.078, 1.42, -.52)], "ticket", True)
    # Counter, raised pass, six stools.
    m.box(.12, .30, 0, .98, -5.0, -.75, "in_wood_dark", "d"); 
    for i in range(3): z = -.72 - i * 1.44; m.pic([(-.24, 1.0, z), (.32, 1.0, z), (.32, 1.0, z - 1.44), (-.24, 1.0, z - 1.44)], "wood")
    m.box(-.24, .32, .95, .998, -5.04, -.72, "in_wood", "u"); m.box(.32, .52, .95, 1.18, -5.04, -.72, "in_wood"); 
    for i in range(6): m.stool(-.52, -1.12 - i * .70)
    for i in range(3):
        z = -1.45 - i * 1.4; m.tube((.18, 1.0, z), (.18, 1.13, z), .035, "in_wood_dark", 7)
        for k in range(5): m.tube((.18 + .012 * (k - 2), 1.02, z), (.18 + .022 * (k - 2), 1.23, z + .01 * (k % 3 - 1)), .004, "in_wood", 4)
        m.bottle(.22, 1.0, z - .11, .16, .022, "in_dark"); m.bottle(.17, 1.0, z - .17, .14, .02, "in_red"); m.box(.08, .24, 1.0, 1.07, z - .42, z - .30, "in_white", "d")
        m.tube((.20, 1.0, z + .16), (.20, 1.18, z + .16), .05, "in_steel", 8)
    for z, col in ((-1.12, "in_red"), (-2.52, "in_navy"), (-3.22, "in_red")): m.bowl(-.02, 1.0, z, .105, col); m.disc(.0, 1.068, z - .03, .022, "in_white", 7); m.disc(.0, 1.071, z - .03, .011, "in_yellow", 6); m.box(-.09, -.03, 1.069, 1.073, z + .01, z + .07, "in_skin"); m.tube((.06, 1.08, z + .1), (-.16, 1.09, z + .02), .004, "in_wood", 4)
    m.person(-.52, -1.12, 90, "in_shirt", .68, reach=.30); m.person(-.52, -2.52, 90, "in_navy", .68, reach=.26); m.person(-.52, -3.22, 90, "in_green", .68, reach=.30)
    # Kitchen: stock pots on the range, noodle boiler, hood, crockery.
    m.box(.98, 1.46, 0, .80, -4.6, -1.0, "in_steel", "d")
    for i, z in enumerate((-1.45, -2.05)):
        m.tube((1.2, .84, z), (1.2, 1.26, z), .22, "in_steel", 14); m.disc(1.2, 1.24, z, .21, "in_soup", 14); m.tube((1.06, 1.2, z + .05), (.92, 1.5, z + .1), .01, "in_steel", 5); m.disc(1.2, .82, z, .2, "ine_coal" if i == 0 else "in_dark", 12)
    m.box(1.0, 1.44, .80, 1.05, -3.2, -2.55, "in_steel")
    for i in range(4): x, z = 1.12 + (i % 2) * .2, -3.03 + (i // 2) * .3; m.tube((x, .98, z), (x, 1.10, z), .07, "in_dark", 8); m.tube((x, 1.10, z), (x - .22, 1.2, z), .01, "in_wood", 4)
    m.box(.95, 1.46, 1.92, 2.3, -3.4, -1.1, "in_steel"); m.box(1.02, 1.4, 1.90, 1.92, -3.3, -1.2, "in_dark")
    m.box(1.18, 1.46, 1.55, 1.58, -4.7, -3.5, "in_wood"); m.box(1.18, 1.46, 1.2, 1.23, -4.7, -3.5, "in_wood")
    for i in range(6):
        for k in range(4): m.bowl(1.31, 1.23 + k * .045 if i < 3 else 1.58 + k * .045, -3.65 - (i % 3) * .35, .1, ("in_red", "in_navy", "in_white")[i % 3], False)
    m.box(1.0, 1.44, .80, .84, -4.5, -3.35, "in_wood"); m.tube((1.1, .87, -3.7), (1.35, .87, -3.85), .05, "in_skin", 7); m.box(1.12, 1.36, .84, .90, -4.35, -4.05, "in_green")
    m.person(.76, -2.3, -80, "in_white", apron="in_navy", hat="in_white", reach=.30); m.person(.76, -4.0, 100, "in_white", apron="in_navy", hat="in_white", reach=.30)
    for i, z in enumerate((-1.4, -1.9, -2.4, -2.9)): m.tube((.98, 1.9, z), (.98, 1.55, z), .006, "in_steel", 4); m.ball((.98, 1.52, z), .05, .035, .05, "in_steel", 7, 3, .6)
    with m.at(1.44, 0, -2.6, -90): m.pic([(-1.9, 2.32, .02), (1.9, 2.32, .02), (1.9, 2.58, .02), (-1.9, 2.58, .02)], "menu_ramen")
    # Back wall: fridge, crates, a television and the calendar. Posters over the dado.
    m.box(.55, 1.42, 0, 1.85, -5.94, -5.35, "in_steel", "db"); m.box(.97, .985, .05, 1.8, -5.35, -5.345, "in_dark"); m.box(-.55, .2, 1.95, 2.38, -5.95, -5.80, "in_dark", "b"); m.front(-.52, .17, 1.98, 2.35, -5.795, "tv", True)
    m.front(-1.3, -.85, 1.15, 1.85, -5.965, "p_cal"); crate(m, -1.15, 0, -5.6, "in_yellow"); crate(m, -1.15, .26, -5.6, "in_red"); crate(m, -.62, 0, -5.62, "in_red")
    for z, c in ((-1.5, "p_bowl"), (-2.6, "p_beer"), (-3.7, "p_fest"), (-4.6, "p_note")): m.pic([(-1.462, 1.15, z), (-1.462, 1.15, z - .55), (-1.462, 1.98, z - .55), (-1.462, 1.98, z)], c)
    m.box(-1.46, -1.36, 1.55, 1.58, -5.6, -5.0, "in_wood")
    for i in range(4): z = -5.05 - i * .13; m.box(-1.45, -1.38, 1.58, 1.80, z - .06, z, ("in_red", "in_blue", "in_yellow", "in_white")[i])
    for z in (-1.3, -2.7, -4.1): pendant(m, -.05, z); 
    for z in (-1.9, -3.9): m.box(.85, .95, CEIL - .05, CEIL - .005, z - .55, z + .55, "ine_tube", "u"); m.lamp((.9, CEIL - .08, z), (.1, 1.0), (1, .92, .76), .75)
    m.box(-.10, .10, .001, .01, -.6, -.2, "in_dark", "d")
    m.spill((-.3, 1.5, .25), (0, 0, 1), (4.4, 2.7, 1.25), .9); m.spill((0, 2.95, .6), (0, 0, 1), (2.0, 1.2, .6), .6); m.spill((.75, 2.0, .35), (0, 0, 0), (1.5, .3, .1), .2)
    return m, dict(door=[-.62, 0], room=[W, D], ambient=(.17, .125, .08))


def izakaya():
    W, D = 3.0, 6.0; m = Shop(); m.shell(W, "sign_iza", "in_wood_dark", .12); m.room(W, D, "in_wood_dark", "wood_dark", "in_wood_dark")
    # Doorway on the right behind a blue curtain; sake barrels under the window on the left.
    m.box(-1.38, -.02, 0, .75, -.12, -.02, "in_wood", "d"); m.box(-1.38, 1.38, 2.18, 2.6, -.12, -.02, "in_wood_dark", "u")
    for i in range(6): x = -1.38 + i * 1.33 / 5; m.box(x, x + .04, .75, 2.18, -.09, -.05, "in_wood_dark", "ud")
    m.quad([(-1.38, .75, -.1), (-.02, .75, -.1), (-.02, 2.18, -.1), (-1.38, 2.18, -.1)], "pane"); m.tube((-.02, 2.16, .06), (1.4, 2.16, .06), .016, "in_wood", 6)
    for i in range(3): x = .04 + i * .45; m.front(x, x + .43, 1.60, 2.15, .06, "noren_iza", part=(i / 3, 0, (i + 1) / 3, 1)); m.pic([(x + .43, 1.60, .058), (x, 1.60, .058), (x, 2.15, .058), (x + .43, 2.15, .058)], "noren_iza", part=(0, 0, .2, .2))
    for i in range(3): lantern(m, -1.15 + i * .46, 1.92, .30, .15, .40)
    for i in range(2): x = -1.08 + i * .55; m.tube((x, 0, .22), (x, .46, .22), .22, "in_cream", 12); m.disc(x, .46, .22, .22, "in_wood", 12); m.tube((x, .12, .22), (x, .16, .22), .228, "in_wood", 12); m.tube((x, .32, .22), (x, .36, .22), .228, "in_wood", 12)
    # Counter and open kitchen down the left.
    m.box(-.80, -.66, 0, 1.0, -4.3, -.7, "in_wood", "d")
    for i in range(3): z = -.66 - i * 1.23; m.pic([(-.86, 1.05, z), (-.36, 1.05, z), (-.36, 1.05, z - 1.23), (-.86, 1.05, z - 1.23)], "wood")
    m.box(-.86, -.36, .99, 1.048, -4.35, -.66, "in_wood", "u")
    for i in range(5): m.stool(-.10, -1.05 - i * .72, .66, "in_navy")
    m.box(-1.46, -1.12, 0, .85, -4.3, -.7, "in_steel", "d")
    # Charcoal grill with skewers, glowing.
    m.box(-1.44, -1.14, .85, .97, -2.6, -1.5, "in_dark", "d"); m.box(-1.40, -1.18, .965, .972, -2.55, -1.55, "ine_coal", "d"); m.lamp((-1.28, 1.04, -2.05), (.2, .9), (1, .26, .05), .16)
    for i in range(8): z = -2.48 + i * .125; m.tube((-1.42, 1.0, z), (-1.0, 1.0, z), .004, "in_wood", 4); [m.box(-1.40 + k * .07, -1.35 + k * .07, .985, 1.02, z - .022, z + .022, ("in_soup", "in_wood", "in_green")[(i + k) % 3]) for k in range(4)]
    m.box(-1.46, -1.0, 1.95, 2.3, -2.8, -1.3, "in_steel")
    # Bottles behind, two shelves.
    for y in (1.35, 1.80):
        for a, b in ((-1.25, -.72), (-4.3, -2.85)) if y < 1.9 else (): m.box(-1.46, -1.26, y - .03, y, a, b, "in_wood")
        for i in range(11): z = -2.95 - i * .122; m.bottle(-1.36, y, z, .34, .042, ("in_green", "in_wood_dark", "in_blue", "in_cream", "in_dark")[(i * 3 + int(y * 10)) % 5]); m.pic([(-1.317, y + .05, z + .03), (-1.317, y + .05, z - .03), (-1.317, y + .17, z - .03), (-1.317, y + .17, z + .03)], "sake", part=((i % 8) / 8 + .03, .42, (i % 8) / 8 + .095, .88))
        for i in range(4): m.bottle(-1.36, y, -.80 - i * .125, .32, .042, ("in_cream", "in_green", "in_blue", "in_wood_dark")[i])
    m.person(-1.0, -2.75, 90, "in_navy", apron="in_dark", hat="in_white", reach=.12)
    # Guests, glasses, small plates.
    for i, z in enumerate((-1.05, -1.77, -3.21)): m.person(-.10, z, -90, ("in_shirt", "in_dark", "in_green")[i], .72, reach=.30)
    for i, z in enumerate((-1.0, -1.65, -1.95, -3.1, -3.4)):
        m.tube((-.56, 1.05, z), (-.56, 1.20, z), .036, "in_yellow", 8); m.tube((-.56, 1.20, z), (-.56, 1.235, z), .037, "in_white", 8); m.disc(-.56, 1.235, z, .037, "in_white", 8)
        m.box(-.76, -.62, 1.05, 1.065, z - .15, z - .03, "in_white"); [m.box(-.75 + k * .04, -.72 + k * .04, 1.065, 1.095, z - .13, z - .06, "in_soup") for k in range(3)]
    # Two tables on beer crates against the right wall.
    for i, z in enumerate((-2.2, -3.9)):
        m.box(.92, 1.45, .66, .70, z - .32, z + .32, "in_wood"); m.box(1.14, 1.22, 0, .66, z - .04, z + .04, "in_wood_dark", "ud")
        for s in (-1, 1): crate(m, 1.18, 0, z + s * .56, ("in_yellow", "in_red")[i]); crate(m, 1.18, .24, z + s * .56, ("in_yellow", "in_red")[i]); m.box(1.02, 1.34, .48, .53, z + s * .56 - .15, z + s * .56 + .15, "in_navy")
        m.bottle(1.32, .70, z + .1, .27, .034, "in_wood_dark"); m.tube((1.1, .70, z - .1), (1.1, .84, z - .1), .034, "in_yellow", 8); m.disc(1.1, .84, z - .1, .034, "in_white", 8); m.box(.98, 1.2, .70, .715, z + .02, z + .2, "in_white"); m.ball((1.09, .715, z + .11), .06, .05, .05, "in_green", 7, 3, 1, .5); m.tube((1.35, .70, z - .2), (1.35, .78, z - .2), .03, "in_red", 7)
    m.person(1.18, -1.64, 180, "in_red", .50, reach=.2); m.person(1.18, -2.76, 0, "in_shirt", .50, reach=.2)
    # Strips of the menu all along the wall, posters, a high television, the way to the back.
    for i in range(2): z = -1.0 - i * 2.05; m.pic([(1.462, 1.62, z - 2.0), (1.462, 1.62, z), (1.462, 2.12, z), (1.462, 2.12, z - 2.0)], "menu_iza")
    for z, c in ((-1.95, "p_beer"), (-3.6, "p_fest"), (-5.0, "p_cal")): m.pic([(1.461, .85, z - .48), (1.461, .85, z), (1.461, 1.55, z), (1.461, 1.55, z - .48)], c)
    m.box(-1.46, -.62, 0, 1.9, -5.95, -5.3, "in_grey", "db"); m.box(-1.40, -.68, .15, 1.8, -5.3, -5.295, "in_dark"); 
    for j in range(4): m.shelf_goods(-1.38, -.70, .2 + j * .40, -5.292, .33, ["bottle", "sake"], .085, .003, .1)
    m.lamp((-1.04, 1.7, -5.1), (.6, .05), (.9, .97, 1), .16); m.quad([(-1.4, .15, -5.27), (-.68, .15, -5.27), (-.68, 1.8, -5.27), (-1.4, 1.8, -5.27)], "pane")
    m.box(.35, 1.15, 0, 2.0, -5.96, -5.93, "in_dark", "b"); m.box(.28, .35, 0, 2.06, -5.96, -5.88, "in_wood"); m.box(1.15, 1.22, 0, 2.06, -5.96, -5.88, "in_wood")
    for i in range(3): m.front(.36 + i * .265, .36 + i * .265 + .25, 1.25, 2.0, -5.90, "noren_iza", part=(i / 3, 0, (i + 1) / 3, 1))
    m.box(-.5, .15, 1.98, 2.36, -5.95, -5.78, "in_dark", "b"); m.front(-.47, .12, 2.01, 2.33, -5.775, "tv", True)
    m.box(-1.44, -.95, 0, .9, -4.95, -4.5, "in_steel", "d"); m.tube((-1.2, .9, -4.72), (-1.2, 1.3, -4.72), .03, "in_steel", 8); m.tube((-1.2, 1.2, -4.72), (-1.08, 1.12, -4.72), .015, "in_steel", 5)   # beer tap
    m.front(.30, .75, .05, .62, .32, "board"); m.box(.28, .77, .03, .64, .28, .318, "in_wood_dark")
    for x, z in ((-.6, -1.2), (-.6, -2.4), (-.6, -3.6), (1.15, -2.2), (1.15, -3.9)): pendant(m, x, z, .62)
    for z in (-1.2, -3.0, -4.8): lantern(m, .35, 2.25, z, .13, .30)
    m.spill((.2, 1.5, .25), (0, 0, 1), (3.6, 1.9, .75), .9); m.spill((0, 2.95, .6), (0, 0, 1), (1.7, 1.0, .5), .6); m.spill((-.7, 1.9, .4), (0, 0, 0), (2.6, .45, .12), .35)
    return m, dict(door=[.68, 0], room=[W, D], ambient=(.13, .085, .05))


def lantern(m, x, y, z, r, h):
    """Paper lantern: glowing barrel, black rims."""
    n, k = 12, 5
    for j in range(k):
        a, b = j / k, (j + 1) / k; R = lambda t: r * (.62 + .38 * math.sin(math.pi * (.12 + .76 * t)))
        for i in range(n):
            t0, t1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n; P = lambda t, s: (x + R(s) * math.sin(t), y - h / 2 + h * s, z + R(s) * math.cos(t))
            m.pic([P(t0, a), P(t1, a), P(t1, b), P(t0, b)], "lantern", True, (i / n, 1 - b, (i + 1) / n, 1 - a))
    for s in (-1, 1): m.tube((x, y + s * h / 2 - .02, z), (x, y + s * h / 2 + .02, z), r * .72, "in_dark", 10); m.disc(x, y + s * h / 2 + .02, z, r * .72, "in_dark")
    m.tube((x, y + h / 2, z), (x, CEIL, z), .006, "in_dark", 4)
    if z < 0: m.lamp((x, y - h / 2 - .04, z), (r, r), (1, .28, .09), .22)


def pendant(m, x, z, power=.80):
    y = 1.98; m.tube((x, y + .1, z), (x, CEIL, z), .006, "in_dark", 4); n = 10
    for i in range(n):
        a, b = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n; P = lambda t, r, h: (x + r * math.cos(t), h, z - r * math.sin(t))
        m.quad([P(a, .16, y), P(b, .16, y), P(b, .04, y + .12), P(a, .04, y + .12)], "in_dark"); m.quad([P(b, .155, y), P(a, .155, y), P(a, .04, y + .115), P(b, .04, y + .115)], "ine_warm")
    m.ball((x, y + .03, z), .04, .045, .04, "ine_warm", 7, 4); m.lamp((x, y - .05, z), (.12, .12), (1, .66, .34), power)


def crate(m, x, y, z, mat):
    m.box(x - .2, x + .2, y, y + .04, z - .15, z + .15, mat); m.box(x - .2, x + .2, y + .17, y + .23, z - .15, z + .15, mat)
    for sx in (-.2, -.02, .16):
        for sz in (-.15, .12): m.box(x + sx, x + sx + .04, y + .04, y + .17, z + sz, z + sz + .03, mat, "ud")
    m.box(x - .185, x + .185, y + .05, y + .16, z - .13, z + .13, "in_dark", "ud")


ALL = {"shop_conv": convenience, "shop_ramen": ramen, "shop_iza": izakaya}
for name in ARGS[1:] or ALL:
    mesh, info = ALL[name]()
    assert mesh.tris() <= BUDGET, f"{name}: {mesh.tris()} triangles, over the interior budget"
    light = mesh.bake(info.pop("ambient"), info["room"])
    xs = [v[0] for v in mesh.v]; assert max(map(abs, xs)) <= info["room"][0] / 2 + .001, f"{name}: wider than its bay"
    export(mesh, name, ARGS[0], {"type": "shop", "tags": ["interior"], "tier": "I", "faces": ["front"], "weight": 1.0, **info, "lights": mesh.emit}, light)
