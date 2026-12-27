"""Small shops with modelled interiors: convenience store (6 x 5.4 m), ramen bar, izakaya and bakery (3 x 6 m each), and
the regulator's office at the terminus.
Origin is the floor at the middle of the shopfront; the room runs back along -Z. Light, shadow and one bounce are baked
into the vertices here, so the game only multiplies.
Run: blender -b --python-exit-code 1 --python blender/build_shops.py -- assets/modules [name]"""
import json, math, pathlib, random, sys
sys.path.insert(0, str(pathlib.Path(__file__).parent))
from mathutils import Vector
from mathutils.bvhtree import BVHTree
import people
from kit import Mesh, MATERIALS, export

ARGS = sys.argv[sys.argv.index("--") + 1:]
ATLAS = json.loads((pathlib.Path(__file__).parent / "shop_atlas.json").read_text())
ASSETS = pathlib.Path(ARGS[0]).parent; PEOPLE = json.loads((ASSETS / "people/people.json").read_text())
BUDGET, CEIL = 45000, 2.6


# Goods on the shelves: width, height, depth, and how many stand on each other.
GOODS = {"bag": (.150, .205, .07, 1), "bag2": (.105, .155, .03, 1), "bottle": (.070, .225, .07, 1), "bottle2": (.066, .190, .066, 1), "cup": (.105, .110, .105, 2), "cup2": (.140, .085, .14, 3),
         "food": (.165, .115, .13, 1), "food2": (.130, .110, .12, 1), "box": (.105, .150, .05, 1), "tin": (.078, .105, .078, 2), "mag": (.215, .280, .01, 1), "sake": (.085, .310, .085, 1)}
SHORT = {"bottle2": [.63, .84, .63, .86, .63, 1, .63, .98]}                           # cans among the bottles
CAN = [(0, .47), (.04, .5), (.95, .5), (1, .44)]; GLASS = [(0, .5), (.52, .5), (.74, .24), (1, .19)]
OUTLINE = {"bottle": [(0, .46), (.05, .5), (.74, .5), (.88, .23), (1, .21)], "bottle2": GLASS, ("bottle2", 0): CAN, ("bottle2", 2): CAN, ("bottle2", 4): CAN, ("bottle2", 6): CAN, ("bottle2", 1): [(0, .5), (.58, .5), (.84, .27), (1, .26)],
           "cup": [(0, .37), (.88, .49), (.90, .5), (1, .46)], "cup2": [(0, .32), (.80, .47), (.82, .5), (1, .44)], "tin": [(0, .5), (1, .5)], "sake": [(0, .5), (.58, .5), (.76, .2), (1, .17)]}


class Shop(Mesh):
    def __init__(self):
        super().__init__(); self.t = [(0, 0, 0, 0)]; self.lamps = []; self.shut = []; self.emit = []; self.smooth = {}; self.fine = .42; self.rng = random.Random(5)

    # --- placement -----------------------------------------------------------------------------------
    def at(self, x, y, z, turn=0): self.t.append((x, y, z, math.radians(turn))); return self
    def where(self, q):
        """A point of the thing being placed, in the room."""
        for x, y, z, a in reversed(self.t[1:]): c, s = math.cos(a), math.sin(a); q = (x + q[0] * c + q[2] * s, y + q[1], z - q[0] * s + q[2] * c)
        return Vector(q)
    def __enter__(self): return self
    def __exit__(self, *_): self.t.pop()

    def quad(self, p, mat, uv=None):
        for x, y, z, a in reversed(self.t[1:]):
            c, s = math.cos(a), math.sin(a)
            p = [(x + q[0] * c + q[2] * s, y + q[1], z - q[0] * s + q[2] * c) for q in p]
        if mat.startswith("in_") or mat.startswith("ine_"): uv = [(0, 0)] * len(p)
        if mat.startswith("inp_") and uv is None:
            n = (Vector(p[1]) - Vector(p[0])).cross(Vector(p[2]) - Vector(p[0])); k = max(range(3), key=lambda i: abs(n[i])); uv = [((q[2], q[1]), (q[0], q[2]), (q[0], q[1]))[k] for q in p]
        if (mat.startswith("in_") or mat.startswith("inp_") or mat == "inx") and len(p) == 4:
            size = [math.dist(p[i], p[(i + 1) % 4]) for i in range(2)]
            nu, nv = (max(1, math.ceil(l / self.fine)) for l in size)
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

    def shelf_goods(self, x0, x1, y, z, h, kinds, gap=.10):
        """A row of things facing +Z, two to four of a sort side by side, a few missing, none quite straight. h: room above the shelf."""
        x, left = x0, 0
        while True:
            if left == 0: kind, col, left = self.rng.choice(kinds), self.rng.randrange(8), self.rng.randint(2, 4)
            w, tall, d, stack = GOODS[kind]; tall *= SHORT.get(kind, [1] * 8)[col]; k = min(1, h / tall); w *= k; tall *= k; left -= 1
            if x + w > x1: return
            if self.rng.random() >= gap:
                for j in range(min(stack, int(h / tall + .001)) if stack > 1 and self.rng.random() < .8 else 1):
                    with self.at(x + w / 2 + self.rng.uniform(-.003, .003), y + j * tall, z - self.rng.uniform(0, .02), self.rng.uniform(-5, 5)): self.good(kind, col, w, tall, d)
            x += w + .008

    def good(self, kind, col, w, h, d):
        """One thing from a shelf, its foot at the origin and its front at z = 0."""
        def strip(rows, round_):
            """Its picture on a shape: rows of (height, half width, z), upwards, all as parts of the picture; round_: how far the middle stands out."""
            for (a, wa, za), (b, wb, zb) in zip(rows, rows[1:]):
                xs = ((-1, -.55, .55, 1) if kind in ("cup", "cup2") else (-1, 0, 1)) if round_ else (-1, 1)
                for l, r in zip(xs, xs[1:]):
                    P = lambda s, half, v, z: ((s * half * w, v * h, z + round_ * (1 - s * s)), (.5 + s * half, 1 - v))
                    c = [P(l, wa, a, za), P(r, wa, a, za), P(r, wb, b, zb), P(l, wb, b, zb)]; X, Y, W, H = ATLAS["cells"][kind]; N = ATLAS["size"]
                    self.quad([q for q, _ in c], "inx", [((X + W * (col + .02 + .96 * u) / 8) / N, (Y + .75 + (H - 1.5) * v) / N) for _, (u, v) in c])
        if kind in ("bag", "bag2"):
            strip([(0, .5, -d * .45), (.35, .5, 0), (.70, .5, -.004), (1, .5, -d * .6)], 0)
            for s in (-1, 1): p = [(s * w / 2, 0, -d * .45), (s * w / 2, 0, -d * .55), (s * w / 2, h, -d * .6), (s * w / 2, h * .5, 0)]; self.quad(p[::s], "in_steel" if kind == "bag2" else "in_cream")
        elif kind in ("food", "food2"):                          # lies on its back, a little raised towards whoever looks
            self.box(-w / 2, w / 2, 0, .03, -d, 0, "in_dark", "db"); strip([(0, .5, 0), (1, .5, 0)], 0) if h < .06 else self.pic([(-w / 2, .03, 0), (w / 2, .03, 0), (w / 2, h, -d), (-w / 2, h, -d)], kind, part=((col + .02) / 8, 0, (col + .98) / 8, 1))
            for s in (-1, 1): self.quad([(s * w / 2, .03, 0), (s * w / 2, .03, -d), (s * w / 2, h, -d)][::s], "in_dark")
        elif kind in ("box", "mag"):
            strip([(0, .5, 0), (1, .5, 0)], 0); self.box(-w / 2, w / 2, 0, h, -d, -.001, ("in_cream", "in_wood_dark", "in_cream", "in_yellow", "in_wood_dark", "in_white", "in_white", "in_cream")[col] if kind == "box" else "in_white", "df" if kind == "mag" else "dbf")
        else:
            shape = OUTLINE.get((kind, col)) or OUTLINE[kind]; r = d * .32; strip([(a, half, -r) for a, half in shape], r)
            a, half = shape[-1]; w2 = half * w; f = -r + r * .7
            self.quad([(-w2, h, -r), (-w2 * .55, h, f), (w2 * .55, h, f), (w2, h, -r), (w2 * .55, h, -r - w2), (-w2 * .55, h, -r - w2)], {"cup": "in_cream", "cup2": "in_cream", "tin": "in_steel"}.get(kind, "in_dark"))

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

    def guest(self, who, pose, x, y, z, turn):
        """Somebody from the cast, standing on or sitting at height y, facing +Z before turning."""
        sex = "f" if "f" in who else "m"; a = math.radians(turn); c, s = math.cos(a), math.sin(a)
        parts, _ = people.skin(people.load(ASSETS, who), PEOPLE["rigs"][who], PEOPLE["poses"][f"{pose}_{sex}"]["frames"][0], pose in ("sit", "table"))
        for material, v, n, uv, tris in parts:
            for t in tris:
                self.smooth[len(self.f)] = [(n[i][0] * c + n[i][2] * s, n[i][1], n[i][2] * c - n[i][0] * s) for i in t]
                Mesh.quad(self, [(float(x + v[i][0] * c + v[i][2] * s), float(y + v[i][1]), float(z + v[i][2] * c - v[i][0] * s)) for i in t], material, [tuple(map(float, uv[i])) for i in t])

    def ac(self, x, z):
        self.box(x - .42, x + .42, CEIL - .05, CEIL - .001, z - .42, z + .42, "in_white", "u")
        for a in (-.3, .3): self.box(x - .3, x + .3, CEIL - .056, CEIL - .05, z + a - .03, z + a + .03, "in_dark", "u")

    # --- baking --------------------------------------------------------------------------------------
    def bake(self, ambient, room):
        solid = [i for i, m in enumerate(self.m) if not self.names[m].startswith("ine") and self.names[m] != "pane" and not self.names[m].startswith("whoh")]
        # Shut: what stops light but is a model of its own, such as a door.
        n = len(self.v); tree = BVHTree.FromPolygons([Vector(v) for v in self.v] + [Vector(v) for p in self.shut for v in p], [self.f[i] for i in solid] + [tuple(range(n + 4 * i, n + 4 * i + 4)) for i in range(len(self.shut))])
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
        def light(p, n):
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
            return tuple(cache[key])
        for i, (f, m) in enumerate(zip(self.f, self.m)):
            name = self.names[m]
            if i in self.smooth:
                for v, n in zip(f, self.smooth[i]): n = Vector(n).normalized(); out.append(light(Vector(self.v[v]) + n * (.05 if name.startswith("whoh") else .012), n))
                continue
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
                out.append(light(p, n))
        return out


# ===========================================================================================================
def convenience():
    W, D = 6.0, 5.4; m = Shop(); m.shell(W, "sign_conv", "metal", .10); m.room(W, D, "floor_conv", "in_cream", "in_white")
    # Shopfront: low sill, tall panes, gap for the sliding door, whose leaves are the model shop_conv_door.
    door = (.35, 1.75)
    for a, b in ((-2.9, door[0]), (door[1], 2.9)):
        m.box(a, b, 0, .32, -.10, -.02, "metal", "d"); m.box(a, b, 2.42, 2.6, -.10, -.02, "metal", "u"); m.quad([(a, .32, -.06), (b, .32, -.06), (b, 2.42, -.06), (a, 2.42, -.06)], "pane")
    for x in (-2.9, -1.82, -.74, door[0], door[1], 2.86): m.box(x - .03, x + .03, 0, 2.6, -.11, -.01, "metal", "ud")
    m.box(*door, 2.2, 2.6, -.12, .0, "metal"); m.front(.65, 1.45, 2.24, 2.56, .004, "sticker", True)
    m.box(-.40, 2.50, 2.2, 2.24, -.18, -.12, "metal"); m.box(door[0], door[1], 2.24, 2.34, -.22, -.12, "in_dark")      # the rail and the motor over it
    m.box(.42, 1.7, .001, .012, -.95, -.15, "in_dark", "d")
    for x, c in ((-2.75, "p_oden"), (-1.65, "p_set"), (-.55, "p_tea"), (2.0, "p_note")): m.front(x, x + .62, 1.42, 2.35, -.05, c)
    # Magazines face into the room, their backs to the window.
    with m.at(-1.55, 0, -.28, 180):
        for k in range(3): y = .35 + k * .36; m.box(-1.2, 1.2, y - .02, y, -.02 - k * .02, .20 - k * .05, "in_steel"); m.shelf_goods(-1.18, 1.18, y, .17 - k * .05, .30, ["mag"])
    # Bottled drinks along the back, glowing.
    for k in range(5):
        x = -2.92 + k * .78
        m.box(x, x + .78, 0, .16, -5.34, -4.72, "in_dark", "db"); m.box(x, x + .78, 2.02, 2.3, -5.34, -4.70, "in_orange", "b"); m.box(x, x + .035, .16, 2.02, -5.34, -4.70, "in_grey", "bud"); m.box(x + .745, x + .78, .16, 2.02, -5.34, -4.70, "in_grey", "bud")
        m.quad([(x, .16, -5.3), (x + .78, .16, -5.3), (x + .78, 2.02, -5.3), (x, 2.02, -5.3)], "in_white")
        for j in range(5): y = .2 + j * .36; m.box(x + .03, x + .75, y - .015, y, -5.28, -4.86, "in_steel", "b"); m.shelf_goods(x + .05, x + .74, y, -4.88, .29, ["bottle", "bottle2"], .04)
        m.box(x + .04, x + .06, .2, 1.98, -4.78, -4.75, "ine_tube", "b"); m.tube((x + .69, .9, -4.66), (x + .69, 1.35, -4.66), .012, "in_steel", 5); m.quad([(x + .04, .18, -4.71), (x + .74, .18, -4.71), (x + .74, 2.0, -4.71), (x + .04, 2.0, -4.71)], "pane")
        m.lamp((x + .39, 1.95, -4.80), (.6, .1), (1, .84, .62), .24); m.lamp((x + .39, .9, -4.72), (.6, .1), (1, .84, .62), .13)
    # Chilled meals on the left wall.
    with m.at(-2.93, 0, -2.75, 90):
        m.box(-1.55, 1.55, 0, .42, 0, .68, "in_white", "db"); m.box(-1.55, 1.55, .42, 1.95, 0, .04, "in_white", "db"); m.box(-1.55, 1.55, 1.95, 2.12, 0, .52, "in_orange", "b")
        for s in (-1.55, 1.51): m.box(s, s + .04, .42, 1.95, .04, .50, "in_white", "db")
        for j, d in enumerate((.60, .46, .42, .38)): y = .46 + j * .37; m.box(-1.5, 1.5, y - .02, y, .04, d, "in_steel", "b"); m.shelf_goods(-1.48, 1.48, y, d - .02, .22, ["food", "food2"], .18); m.box(-1.5, 1.5, y - .045, y - .005, d, d + .008, "in_yellow", "b")
        m.box(-1.4, 1.4, 1.93, 1.95, .38, .44, "ine_tube", "u"); m.lamp((0, 1.90, .42), (2.6, .05), (1, .86, .66), .55)
    # Two islands of snacks and noodles.
    for X, kinds in ((-1.12, (["bag", "bag2"], ["box", "tin"])), (.28, (["cup", "cup2"], ["bag", "box"]))):
        with m.at(X, 0, -2.75, 90):
            m.box(-1.15, 1.15, 0, .12, -.30, .30, "in_dark", "d"); m.box(-1.15, 1.15, .12, 1.36, -.02, .02, "in_cream", "d")
            for side, k in ((0, 0), (180, 1)):
                with m.at(0, 0, 0, side):
                    for j in range(4): y = .14 + j * .31; d = .30 - j * .03; m.box(-1.14, 1.14, y - .02, y, .02, d, "in_steel", "b"); m.shelf_goods(-1.12, 1.12, y, d - .015, .255, kinds[k]); m.box(-1.14, 1.14, y - .045, y - .003, d, d + .006, "in_white", "b")
        with m.at(X, 0, -1.56): m.shelf_goods(-.28, .28, .14, .26, .26, ["tin", "box"], .05); m.shelf_goods(-.28, .28, .52, .22, .26, ["bag2"], .05); m.box(-.3, .3, .48, .51, 0, .24, "in_steel"); m.box(-.3, .3, .10, .13, 0, .28, "in_steel")
    # Counter on the right with hot food, and the clerk behind it.
    m.box(1.72, 2.2, 0, .92, -4.3, -1.45, "in_orange", "d"); m.box(1.66, 2.24, .92, .97, -4.36, -1.40, "in_cream"); m.box(1.70, 1.72, .25, .40, -4.3, -1.45, "in_yellow")
    with m.at(1.96, .97, -2.35, -90): m.box(-.2, .2, 0, .10, -.16, .16, "in_dark", "d"); m.box(-.18, .18, .10, .30, -.02, .03, "in_dark"); m.front(-.17, .17, .12, .29, .032, "pos", True); 
    with m.at(1.96, .97, -2.35, 90): m.front(-.17, .17, .12, .29, .025, "pos", True)
    m.box(1.74, 2.18, .97, 1.02, -3.95, -3.15, "in_steel"); m.box(1.74, 2.18, 1.46, 1.52, -3.95, -3.15, "in_red")
    for z in (-3.95, -3.17): m.box(1.74, 2.18, 1.02, 1.46, z, z + .02, "in_steel", "ud")
    m.box(1.78, 2.14, 1.44, 1.46, -3.9, -3.2, "ine_warm", "u"); m.lamp((1.95, 1.42, -3.55), (.3, .6), (1, .62, .28), .22); m.box(1.76, 2.16, 1.22, 1.235, -3.92, -3.18, "in_steel")
    for i in range(9):
        z = -3.86 + (i % 5) * .145; y = 1.03 if i < 5 else 1.245; m.tube((1.84, y + .03, z), (2.06, y + .03, z), .028, ("in_soup", "in_yellow", "in_red")[i % 3], 6)
    m.box(1.78, 2.14, .97, 1.13, -3.02, -2.68, "in_steel"); m.box(1.80, 2.12, 1.125, 1.132, -3.0, -2.70, "in_soup")        # fishball pot
    for i in range(8): m.ball((1.85 + (i % 3) * .1, 1.135, -2.95 + (i // 3) * .09), .028, .02, .028, "in_cream", 6, 3, 1, .5)
    with m.at(1.75, .97, -1.75, -90): m.shelf_goods(-.22, .22, 0, 0, .16, ["box", "tin"], 0)
    m.box(2.78, 2.96, .2, 2.0, -4.3, -1.7, "in_grey", "d")
    with m.at(2.78, 0, -3.0, -90):
        for j in range(4): y = .95 + j * .27; m.box(-1.28, 1.28, y - .02, y, 0, .15, "in_steel", "b"); m.shelf_goods(-1.26, 1.26, y, .14, .235, ["tin", "box", "sake"], .06)
        m.pic([(-1.25, 2.08, .1), (1.25, 2.08, .1), (1.25, 2.5, .1), (-1.25, 2.5, .1)], "menu_conv", True)
    m.guest("bm06", "work", 2.46, 0, -2.75, -90); m.guest("fa12", "stand", -.42, 0, -4.05, 165)
    # Ice cream chest, umbrellas, bins, a half-unpacked delivery, wet-floor sign.
    m.box(2.0, 2.9, 0, .82, -1.0, -.35, "in_white", "d"); m.box(2.04, 2.86, .82, .85, -.96, -.39, "in_blue"); m.front(2.03, 2.87, .12, .74, -.345, "ice"); m.pic([(1.996, .12, -.97), (1.996, .12, -.38), (1.996, .74, -.38), (1.996, .74, -.97)], "ice", part=(0, 0, .8, 1))
    m.tube((.12, 0, -.45), (.12, .5, -.45), .13, "in_steel", 8)
    for i in range(5): a = i * 1.3; m.tube((.12 + .06 * math.cos(a), .05, -.45 + .06 * math.sin(a)), (.12 + .12 * math.cos(a), .92, -.45 + .12 * math.sin(a)), .014, ("in_dark", "in_blue", "in_white", "in_red", "in_dark")[i], 5)
    for i, c in enumerate(("in_green", "in_grey")): m.box(-2.85 + i * .42, -2.47 + i * .42, 0, .78, -.98, -.62, c, "d"); m.box(-2.78 + i * .42, -2.54 + i * .42, .55, .68, -.62, -.615, "in_dark")
    m.box(.95, 1.32, 0, .30, -4.35, -4.02, "in_card", "d"); m.box(.98, 1.30, .30, .56, -4.33, -4.05, "in_card", "d")
    for s in (-1, 1): m.quad([(1.05, 0, -1.55 + s * .14), (1.35, 0, -1.55 + s * .14), (1.33, .56, -1.55), (1.07, .56, -1.55)][::s], "in_yellow")
    for z in (-1.1, -2.7, -4.2):
        for x in (-1.5, 1.2): m.box(x - .62, x + .62, CEIL - .04, CEIL - .005, z - .07, z + .07, "ine_tube", "u"); m.lamp((x, CEIL - .07, z), (1.2, .1), (1, .77, .48), .90)
    m.ac(-.15, -2.0); m.ball((2.3, CEIL, -.9), .08, .08, .08, "in_dark", 8, 3, .5, 0); m.tube((-.1, 2.35, -5.33), (-.1, 2.35, -5.30), .13, "in_white", 14)
    m.spill((0, 1.6, .25), (0, 0, 1), (5.6, 4.0, 2.3), 1.3); m.spill((0, 2.95, .6), (0, 0, 1), (3.0, 2.0, 1.0), .9)
    return m, dict(door=[1.05, 0], room=[W, D], ambient=(.205, .160, .110))


def convenience_door():
    """One leaf of its door, about its own middle and .15 behind the front; the other is the same."""
    m = Shop(); w = .35
    for a, b in ((-w, -w + .045), (w - .045, w)): m.box(a, b, .015, 2.2, -.17, -.13, "metal")
    m.box(-w, w, .015, .11, -.17, -.13, "metal"); m.box(-w, w, 2.14, 2.2, -.17, -.13, "metal")
    m.quad([(-w + .04, .11, -.15), (w - .04, .11, -.15), (w - .04, 2.14, -.15), (-w + .04, 2.14, -.15)], "pane")
    for z, s in ((-.144, 1), (-.156, -1)): m.front(-.15, .15, 1.28, 1.43, z, "sticker") if s > 0 else m.pic([(.15, 1.28, z), (-.15, 1.28, z), (-.15, 1.43, z), (.15, 1.43, z)], "sticker")
    m.lamp((0, 2.4, .8), (1, .1), (1, .77, .48), .5); m.lamp((0, 2.4, -1.1), (1, .1), (1, .77, .48), .6)
    return m, dict(room=[.70, .1], ambient=(.205, .160, .110))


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
    for i in range(6): m.stool(-.52, -1.12 - i * .70, .68)
    for i in range(3):
        z = -1.45 - i * 1.4; m.tube((.18, 1.0, z), (.18, 1.13, z), .035, "in_wood_dark", 7)
        for k in range(5): m.tube((.18 + .012 * (k - 2), 1.02, z), (.18 + .022 * (k - 2), 1.23, z + .01 * (k % 3 - 1)), .004, "in_wood", 4)
        m.bottle(.22, 1.0, z - .11, .16, .022, "in_dark"); m.bottle(.17, 1.0, z - .17, .14, .02, "in_red"); m.box(.08, .24, 1.0, 1.07, z - .42, z - .30, "in_white", "d")
        m.tube((.20, 1.0, z + .16), (.20, 1.18, z + .16), .05, "in_steel", 8)
    for z, col in ((-4.62, "in_red"), (-2.52, "in_navy"), (-3.22, "in_red")): m.bowl(-.02, 1.0, z, .105, col); m.disc(.0, 1.068, z - .03, .022, "in_white", 7); m.disc(.0, 1.071, z - .03, .011, "in_yellow", 6); m.box(-.09, -.03, 1.069, 1.073, z + .01, z + .07, "in_skin"); m.tube((.06, 1.08, z + .1), (-.16, 1.09, z + .02), .004, "in_wood", 4)
    m.tube((.02, .24, -4.95), (.02, .24, -.80), .018, "in_steel", 6)      # foot rail
    m.guest("ma10", "table", -.52, .74, -4.62, 90); m.guest("bm02", "table", -.52, .74, -2.52, 90); m.guest("fa05", "table", -.44, .74, -3.22, 90)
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
    m.guest("chef", "work", .76, 0, -2.3, -80); m.guest("ma09", "work", .76, 0, -4.0, 80)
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
    for i in range(5): m.stool(-.10, -1.05 - i * .72, .70, "in_navy")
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
    m.guest("ma09", "work", -1.0, 0, -2.75, 75)
    # Guests, glasses, small plates.
    m.tube((-.62, .27, -4.25), (-.62, .27, -.75), .018, "in_steel", 6)      # foot rail
    for who, z in (("bm01", -1.05), ("bm02", -1.77), ("ma07", -3.21)): m.guest(who, "table", -.10, .76, z, -90)
    for i, z in enumerate((-1.0, -1.65, -1.95, -3.1, -3.4)):
        m.tube((-.56, 1.05, z), (-.56, 1.20, z), .036, "in_yellow", 8); m.tube((-.56, 1.20, z), (-.56, 1.235, z), .037, "in_white", 8); m.disc(-.56, 1.235, z, .037, "in_white", 8)
        m.box(-.76, -.62, 1.05, 1.065, z - .15, z - .03, "in_white"); [m.box(-.75 + k * .04, -.72 + k * .04, 1.065, 1.095, z - .13, z - .06, "in_soup") for k in range(3)]
    # Two tables on beer crates against the right wall.
    for i, z in enumerate((-2.2, -3.9)):
        m.box(.92, 1.45, .66, .70, z - .32, z + .32, "in_wood"); m.box(1.14, 1.22, 0, .66, z - .04, z + .04, "in_wood_dark", "ud")
        for s in (-1, 1): crate(m, 1.18, 0, z + s * .56, ("in_yellow", "in_red")[i]); crate(m, 1.18, .24, z + s * .56, ("in_yellow", "in_red")[i]); m.box(1.02, 1.34, .48, .53, z + s * .56 - .15, z + s * .56 + .15, "in_navy")
        m.bottle(1.32, .70, z + .1, .27, .034, "in_wood_dark"); m.tube((1.1, .70, z - .1), (1.1, .84, z - .1), .034, "in_yellow", 8); m.disc(1.1, .84, z - .1, .034, "in_white", 8); m.box(.98, 1.2, .70, .715, z + .02, z + .2, "in_white"); m.ball((1.09, .715, z + .11), .06, .05, .05, "in_green", 7, 3, 1, .5); m.tube((1.35, .70, z - .2), (1.35, .78, z - .2), .03, "in_red", 7)
    m.guest("fa03", "sit", 1.18, .53, -1.64, 180); m.guest("ma03", "sit", 1.18, .53, -2.76, 0)
    # Strips of the menu all along the wall, posters, a high television, the way to the back.
    for i in range(2): z = -1.0 - i * 2.05; m.pic([(1.462, 1.62, z - 2.0), (1.462, 1.62, z), (1.462, 2.12, z), (1.462, 2.12, z - 2.0)], "menu_iza")
    for z, c in ((-1.95, "p_beer"), (-3.6, "p_fest"), (-5.0, "p_cal")): m.pic([(1.461, .85, z - .48), (1.461, .85, z), (1.461, 1.55, z), (1.461, 1.55, z - .48)], c)
    m.box(-1.46, -.62, 0, 1.9, -5.95, -5.3, "in_grey", "db"); m.box(-1.40, -.68, .15, 1.8, -5.3, -5.295, "in_dark"); 
    for j in range(4): m.shelf_goods(-1.38, -.70, .2 + j * .40, -5.292, .33, ["bottle", "sake"])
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


def bread(m, x, y, z, kind, turn=0):
    """Rounded: the light at a corner is that of the curve, not of the flat face."""
    first = len(m.f); loaf(m, x, y, z, kind, turn); low = m.where((x, y - .03, z))
    for i in range(first, len(m.f)):
        if len(m.f[i]) == 4 and m.names[m.m[i]] in ("in_bun", "in_crust", "in_choco", "in_custard") and kind not in ("tart",) : m.smooth[i] = [Vector(m.v[k]) - (low if kind not in ("loaf", "baguette") else Vector((m.v[k][0] * .6 + low.x * .4, low.y, m.v[k][2] * .6 + low.z * .4))) for k in m.f[i]]


def loaf(m, x, y, z, kind, turn):
    with m.at(x, y, z, turn):
        if kind == "pineapple": m.ball((0, 0, 0), .062, .052, .058, "in_bun", 10, 3, 1, .5); m.ball((0, .006, 0), .058, .054, .054, "in_custard", 10, 2, 1, .70)
        elif kind == "cocktail": m.ball((0, 0, 0), .075, .046, .042, "in_bun", 10, 3, 1, .5); [m.box(a - .006, a + .006, .030, .049, -.026, .026, "in_custard", "db") for a in (-.028, .028)]
        elif kind == "sausage": m.ball((0, 0, 0), .078, .040, .046, "in_bun", 10, 3, 1, .5); m.tube((-.088, .036, 0), (.088, .036, 0), .015, "in_red", 6)
        elif kind == "tart": m.tube((0, 0, 0), (0, .032, 0), .045, "in_crust", 9); m.disc(0, .029, 0, .040, "in_custard", 9)
        elif kind == "loaf": m.box(-.055, .055, 0, .085, -.12, .12, "in_crust", "d"); m.ball((0, .078, 0), .060, .036, .122, "in_bun", 8, 3, 1, .5)
        elif kind == "choco": m.ball((0, 0, 0), .058, .050, .058, "in_choco", 10, 3, 1, .5)
        elif kind == "raisin": m.ball((0, 0, 0), .066, .050, .060, "in_crust", 10, 3, 1, .5); [m.ball((.03 * math.cos(a), .040, .03 * math.sin(a)), .008, .007, .008, "in_choco", 4, 2) for a in (0, 2.1, 4.2)]
        elif kind == "baguette": m.ball((0, .02, 0), .035, .032, .27, "in_bun", 7, 6)


KINDS = ["pineapple", "cocktail", "sausage", "tart", "loaf", "choco", "raisin", "baguette"]


def bakery():
    """Dark walls and wood, and the only light falls on the bread."""
    W, D = 3.0, 6.0; m = Shop(); m.shell(W, "sign_bakery", "in_charcoal", .12); m.room(W, D, "wood_dark", "in_charcoal", "in_charcoal")
    # A wooden glass door on the left, folded back against the wall; the window on the right.
    m.box(-1.38, 1.38, 2.3, 2.6, -.12, -.02, "in_charcoal", "u"); m.box(-.36, 1.38, 0, .52, -.12, -.02, "in_wood_dark", "d"); m.box(-.40, -.33, 0, 2.3, -.12, -.02, "in_wood_dark", "ud")
    m.quad([(-.33, .52, -.07), (1.38, .52, -.07), (1.38, 2.3, -.07), (-.33, 2.3, -.07)], "pane"); m.box(-.33, 1.38, 1.86, 1.89, -.085, -.055, "in_wood_dark")
    for a, b, c, d in ((-.18, -.10, .02, 2.2), (-1.02, -.94, .02, 2.2)): m.box(-1.45, -1.41, c, d, b if b < a else a, a if b < a else b, "in_wood_dark")
    for y in (.02, 2.10): m.box(-1.45, -1.41, y, y + .12, -1.02, -.10, "in_wood_dark")
    m.quad([(-1.43, .14, -.18), (-1.43, .14, -.94), (-1.43, 2.10, -.94), (-1.43, 2.10, -.18)], "pane"); m.tube((-1.38, .95, -.90), (-1.38, 1.25, -.90), .012, "in_yellow", 6)
    # In the window: two steps with loaves and whole cakes.
    m.box(-.33, 1.44, .50, .54, -.62, -.12, "in_wood", "f"); m.box(-.33, 1.44, .54, .72, -.62, -.38, "in_wood_dark", "db"); m.box(-.33, 1.44, 0, .50, -.62, -.60, "in_charcoal")
    for i in range(5): bread(m, -.18 + i * .33, .725, -.50, "loaf", 90 + 6 * (i % 3))
    for i, (top, side) in enumerate((("in_white", "in_red"), ("in_choco", "in_custard"), ("in_custard", "in_crust"), ("in_flour", "in_choco"))):
        x = -.06 + i * .42; m.tube((x, .54, -.25), (x, .565, -.25), .125, "in_steel", 14); m.tube((x, .565, -.25), (x, .645, -.25), .10, side, 14); m.disc(x, .645, -.25, .10, top, 14); [m.ball((x + .07 * math.cos(a), .650, -.25 + .07 * math.sin(a)), .015, .016, .015, side, 5, 3) for a in (0, 1.257, 2.513, 3.77, 5.027)]
    # Shelves along both walls, each board lit from the one above.
    for sx, z0, z1 in ((-1, -1.20, -3.95), (1, -1.25, -3.75)):
        with m.at(sx * 1.47, 0, (z0 + z1) / 2, 90 if sx < 0 else -90):
            h = (z0 - z1) / 2; m.box(-h, h, 0, .46, 0, .46, "in_wood_dark", "db"); [m.box(a - .02, a + .02, .46, 1.92, 0, .30, "in_wood_dark", "db") for a in (-h + .02, 0, h - .02)]; m.box(-h, h, 1.90, 1.95, 0, .34, "in_wood_dark", "b")
            for j, (y, deep) in enumerate(((.48, .46), (.95, .40), (1.40, .34))):
                m.box(-h, h, y - .025, y, 0, deep, "in_wood", "b"); m.box(-h, h, y - .06, y, deep, deep + .012, "in_wood_dark", "b")
                n = int(2 * h / .55)
                for k in range(n):
                    x = -h + (k + .5) * 2 * h / n; kind = KINDS[(k * 3 + j * 2 + (sx > 0) * 5) % 7]; m.box(x - .24, x + .24, y + .001, y + .012, .04, deep - .03, "in_steel" if (k + j) % 2 else "in_flour", "d")
                    t = KINDS.index(kind); m.front(x - .07, x + .07, y - .055, y - .003, deep + .016, "tags", part=(t / 8, 0, (t + 1) / 8, 1))
                    rows = 1 if kind == "loaf" else 2; cols = 3 if kind in ("loaf", "cocktail", "sausage") else 4
                    for a in range(rows):
                        for b in range(cols):
                            if m.rng.random() < .16: continue
                            bread(m, x + (b - (cols - 1) / 2) * (.45 / cols), y + .012, .10 + a * .135 + (.05 if rows == 1 else 0), kind, m.rng.uniform(-9, 9))
                top = (.95, 1.40, 1.90)[j] - .065; m.box(-h + .05, h - .05, top - .008, top, .24, .26, "ine_warm", "u")
                for a in (-.7, 0, .7): m.lamp((a * h, top - .03, .25), (.7, .04), (1, .62, .29), .115)
    # The table in the middle: baskets of long bread and tarts on a board.
    m.box(-.27, .27, .70, .74, -3.05, -1.75, "in_wood"); [m.box(x - .025, x + .025, 0, .70, z - .025, z + .025, "in_wood_dark", "ud") for x in (-.22, .22) for z in (-3.0, -1.8)]; m.box(-.24, .24, .20, .23, -3.0, -1.8, "in_wood_dark")
    for z in (-2.05, -2.75):
        m.box(-.22, .22, .74, .86, z - .25, z + .25, "in_wood", "du"); m.box(-.20, .20, .745, .80, z - .23, z + .23, "in_flour", "d")
        for k in range(5 if z > -2.4 else 12): bread(m, -.16 + k * .08, .85, z, "baguette", 5 * (k % 3 - 1)) if z > -2.4 else bread(m, -.13 + k % 4 * .088, .805, z - .13 + k // 4 * .13, "tart")
    # Trays and tongs for those who help themselves.
    m.box(1.08, 1.46, 0, .84, -1.12, -.74, "in_wood_dark", "d"); [m.box(1.10, 1.44, .845 + k * .018, .855 + k * .018, -1.10, -.76, "in_orange") for k in range(6)]; [m.tube((1.40, .96, -.98 + k * .03), (1.18, .97, -.96 + k * .03), .006, "in_steel", 4) for k in range(4)]
    # The counter with a glass case, the till, and a trolley of trays beside it.
    m.box(-.50, 1.46, 0, .92, -4.62, -4.18, "in_wood_dark", "d"); m.box(-.54, 1.46, .92, .96, -4.66, -4.14, "in_wood")
    for x in (.46, 1.42): m.box(x, x + .02, .96, 1.32, -4.56, -4.22, "in_steel", "d")
    m.quad([(.46, .96, -4.22), (1.44, .96, -4.22), (1.44, 1.32, -4.22), (.46, 1.32, -4.22)], "pane"); m.box(.46, 1.44, 1.32, 1.335, -4.56, -4.22, "in_steel"); m.box(.50, 1.40, 1.305, 1.32, -4.30, -4.27, "ine_warm", "u"); m.lamp((.95, 1.28, -4.30), (.8, .05), (1, .66, .34), .12)
    for i in range(8): x = .56 + i % 4 * .26; z = -4.32 - i // 4 * .14; m.box(x - .045, x + .045, .965, 1.03, z - .04, z + .04, ("in_choco", "in_flour", "in_custard", "in_red")[(i * 3) % 4], "d"); m.ball((x, 1.035, z), .014, .014, .014, "in_red", 5, 3)
    with m.at(-.20, .96, -4.40, 0): m.box(-.17, .17, 0, .10, -.14, .14, "in_dark", "d"); m.box(-.15, .15, .10, .28, -.02, .03, "in_dark"); m.pic([(.14, .11, -.024), (-.14, .11, -.024), (-.14, .27, -.024), (.14, .27, -.024)], "pos", True)
    for x in (-1.40, -.68): [m.box(x, x + .03, .08, 1.70, z, z + .03, "in_steel", "ud") for z in (-4.66, -4.16)]
    for j in range(6):
        y = .22 + j * .27; m.box(-1.40, -.65, y - .015, y, -4.66, -4.13, "in_steel")
        for k in range(10): bread(m, -1.31 + k % 5 * .145, y, -4.28 - k // 5 * .22, KINDS[(j * 2) % 7] if KINDS[(j * 2) % 7] != "loaf" else "raisin")
    # Two decks of oven behind, one of them on.
    m.box(-.35, 1.10, 0, 1.95, -5.94, -5.25, "in_steel", "db"); m.box(-.40, 1.15, 1.95, 2.25, -5.94, -5.10, "in_charcoal", "b")
    for y, on in ((.55, False), (1.20, True)):
        m.box(-.25, 1.00, y, y + .50, -5.25, -5.22, "in_dark", "b"); m.box(-.12, .87, y + .12, y + .38, -5.22, -5.215, "ine_coal" if on else "in_charcoal", "b"); m.tube((-.15, y + .45, -5.19), (.90, y + .45, -5.19), .012, "in_steel", 6)
        if on: m.lamp((.37, y + .25, -5.10), (.9, .2), (1, .42, .12), .30)
    m.box(-1.46, -.50, 0, .90, -5.94, -5.40, "in_steel", "db"); [m.box(-1.40 + k * .30, -1.16 + k * .30, .90, 1.16, -5.80, -5.55, "in_flour", "d") for k in range(3)]
    m.guest("chef", "work", .28, 0, -4.90, 0); m.guest("bf03", "stand", .52, 0, -3.62, 178)
    m.box(-.36, 1.40, 1.98, 2.40, -4.10, -4.07, "in_wood_dark"); m.front(-.33, 1.37, 2.01, 2.37, -4.065, "menu_bakery"); m.lamp((.5, 2.42, -3.75), (1.4, .05), (1, .72, .42), .16); [m.tube((x, 2.40, -4.085), (x, CEIL, -4.085), .006, "in_dark", 4) for x in (-.2, 1.2)]
    for x, z, k in ((0, -2.05, .42), (0, -2.75, .42), (.10, -4.35, .40), (.95, -4.35, .34), (.52, -.40, .42)): pendant(m, x, z, k)
    m.spill((.3, 1.4, .25), (0, 0, 1), (3.4, 1.9, .80), .9); m.spill((0, 2.95, .6), (0, 0, 1), (1.3, .85, .42), .6)
    return m, dict(door=[-.87, 0], room=[W, D], ambient=(.060, .042, .028))


def kiosk():
    """The regulator's office at the terminus: a green hut with windows on three sides, a hatch, a lamp under the eaves, and somebody at the desk."""
    m = Shop(); w, d, g = 1.3, 1.0, "metal_green"
    m.box(-w, w, 0, .95, d - .06, d, g, "d"); m.box(-w, w, 0, 2.42, -d, -d + .05, g, "d"); [m.box(*sorted((s * w, s * (w - .05))), 0, .95, -d, d, g, "d") for s in (-1, 1)]
    m.box(-w, w, 2.10, 2.42, d - .06, d, g); [m.box(*sorted((s * w, s * (w - .05))), 2.10, 2.42, -d, d, g) for s in (-1, 1)]; m.box(-w - .22, w + .22, 2.42, 2.52, -d - .2, d + .28, "metal_dark")
    for x in (-w, w - .08):
        for z in (-d, d - .08): m.box(x, x + .08, .95, 2.10, z, z + .08, g, "ud")
    for x in (-.45, .38): m.box(x, x + .07, .95, 2.10, d - .07, d, g, "ud")
    m.quad([(-w + .08, .95, d - .04), (w - .08, .95, d - .04), (w - .08, 2.10, d - .04), (-w + .08, 2.10, d - .04)], "pane")
    for s in (-1, 1): m.quad([(s * (w - .03), .95, d), (s * (w - .03), .95, -d), (s * (w - .03), 2.10, -d), (s * (w - .03), 2.10, d)][::s], "pane"); m.box(*sorted((s * w, s * (w - .05))), .95, 2.10, -.03, .03, g, "ud")
    m.box(-.9, .9, .90, .95, d, d + .22, "steel"); m.box(-1.0, 1.0, 2.38, 2.42, d + .06, d + .14, "em_white", "u"); m.rect(-.62, .62, 2.14, 2.385, d + .01, "kiosk", unit=True)
    # The room itself.
    a, b = w - .055, d - .065
    m.quad([(-a, .02, b), (a, .02, b), (a, .02, -b), (-a, .02, -b)], "in_wood_dark"); m.quad([(-a, 2.38, -b), (a, 2.38, -b), (a, 2.38, b), (-a, 2.38, b)], "in_cream")
    m.quad([(-a, .02, -b + .02), (a, .02, -b + .02), (a, 2.38, -b + .02), (-a, 2.38, -b + .02)], "in_cream"); m.quad([(a, .02, b), (-a, .02, b), (-a, .95, b), (a, .95, b)], "in_wood")
    for s in (-1, 1): q = [(-s * a, .02, b), (-s * a, .02, -b), (-s * a, .95, -b), (-s * a, .95, b)]; m.quad(q[::s], "in_wood")
    # On the wall: when every bus leaves, its keys, the clock and the calendar; under it cabinets with a kettle and flasks.
    z = -b + .03; m.front(-1.12, -.12, 1.42, 1.95, z, "roster"); m.front(.02, .52, 1.42, 1.86, z, "keys"); m.front(.66, 1.04, 1.36, 1.93, z, "p_cal"); m.tube((-.02, 2.16, z), (-.02, 2.16, z + .03), .13, "in_dark", 16); m.tube((-.02, 2.16, z + .02), (-.02, 2.16, z + .035), .115, "in_white", 16)
    m.quad([(-.02 + .115 * math.cos(t * math.pi / 8), 2.16 + .115 * math.sin(t * math.pi / 8), z + .036) for t in range(16)], "in_white"); m.box(-.026, -.014, 2.16, 2.24, z + .037, z + .040, "in_dark"); m.box(-.02, .04, 2.154, 2.166, z + .037, z + .040, "in_dark")
    m.box(-1.20, .30, .02, 1.02, z, z + .36, "in_grey", "db"); [m.box(-1.16 + k * .49, -.74 + k * .49, .10 + j * .30, .36 + j * .30, z + .36, z + .368, "in_steel", "b") for k in range(3) for j in range(3)]; m.box(-1.22, .32, 1.02, 1.04, z, z + .38, "in_wood")
    m.tube((-1.0, 1.04, z + .18), (-1.0, 1.32, z + .18), .06, "in_red", 10); m.tube((-1.0, 1.32, z + .18), (-1.0, 1.38, z + .18), .04, "in_steel", 8); m.tube((-.78, 1.04, z + .18), (-.78, 1.14, z + .18), .04, "in_white", 9); m.box(-.55, -.18, 1.04, 1.30, z + .06, z + .30, "in_dark", "d"); m.box(-.52, -.30, 1.08, 1.27, z + .30, z + .305, "ine_green", "b")
    # The desk at the hatch: ledger, telephone, microphone for the platforms, a lamp.
    m.box(-a, a, .76, .80, .42, b, "in_wood"); [m.box(x, x + .36, .10, .76, .46, b - .02, "in_wood_dark", "d") for x in (-1.22, .86)]
    m.box(-.24, .24, .80, .82, .52, .84, "in_cream", "d"); m.box(-.005, .005, .82, .825, .52, .84, "in_grey"); m.box(.44, .64, .80, .86, .60, .82, "in_red", "d"); m.box(.43, .65, .87, .90, .66, .72, "in_red")
    m.tube((-.44, .80, .74), (-.44, .82, .74), .05, "in_dark", 9); m.tube((-.44, .82, .74), (-.38, 1.06, .66), .008, "in_steel", 5); m.ball((-.38, 1.07, .655), .022, .03, .022, "in_dark", 7, 4)
    m.tube((-.86, .80, .72), (-.86, .82, .72), .07, "in_dark", 10); m.tube((-.86, .82, .72), (-.86, 1.12, .72), .008, "in_steel", 5); m.ball((-.86, 1.12, .70), .10, .08, .10, "in_green", 10, 4, 1, .5); m.ball((-.86, 1.115, .70), .035, .03, .035, "ine_warm", 7, 4); m.lamp((-.86, 1.08, .70), (.10, .10), (1, .68, .36), .16)
    m.tube((.92, .80, .62), (.92, .90, .62), .04, "in_white", 9); m.disc(.92, .89, .62, .036, "in_choco", 9); [m.box(1.02, 1.20, .80 + k * .025, .823 + k * .025, .50 + .01 * (k % 2), .78, ("in_blue", "in_cream", "in_card", "in_green")[k], "d") for k in range(4)]
    m.tube((-.02, .02, -.02), (-.02, .46, -.02), .03, "in_steel", 7); m.box(-.24, .20, .46, .50, -.22, .20, "in_dark"); m.box(-.22, .18, .58, .98, -.26, -.23, "in_dark")
    m.guest("bm06", "table", -.02, .50, -.02, 0)
    # Umbrellas people have left behind, and the tube on the ceiling.
    m.tube((1.05, .02, -.70), (1.05, .46, -.70), .11, "in_steel", 8); [m.tube((1.05 + .04 * math.cos(k), .06, -.70 + .04 * math.sin(k)), (1.05 + .10 * math.cos(k), .94, -.70 + .08 * math.sin(k)), .014, ("in_blue", "in_dark", "in_red", "in_green")[k], 5) for k in range(4)]
    m.box(-.6, .6, 2.33, 2.375, -.04, .04, "ine_tube", "u"); m.lamp((0, 2.30, 0), (1.1, .08), (1, .84, .58), .62)
    m.spill((0, 2.2, 1.3), (0, -1, 0), (2.6, 2.2, 1.6), .7); m.spill((0, 1.5, 1.1), (0, 0, 1), (1.4, 1.05, .62), .7)
    return m, dict(room=[3.1, 2.0], ambient=(.13, .105, .072))


def facing(m, p, mat, toward):
    """A face turned the way it is looked at from: the light depends on it."""
    n = (Vector(p[1]) - Vector(p[0])).cross(Vector(p[2]) - Vector(p[0])); m.quad(p if n.dot(Vector(toward)) > 0 else p[::-1], mat)


def side(m, x, low, high, cuts, toward, mat="in_lime", rows=6):
    """A wall along the way in, between two lines, in pieces small enough for the light. cuts: metres from the street."""
    for a, b in zip(cuts, cuts[1:]):
        e = 1e-4; la, lb, ha, hb = low(a + e), low(b - e), high(a + e), high(b - e)
        for k in range(rows): t, u = k / rows, (k + 1) / rows; facing(m, [(x, la + (ha - la) * t, -a), (x, lb + (hb - lb) * t, -b), (x, lb + (hb - lb) * u, -b), (x, la + (ha - la) * u, -a)], mat, (toward, 0, 0))


LEAF = .62         # the door into the flat, as in Flat.cs


def flat_door(m, x, y, z, turn, colour, gate=True, red=True):
    """The door of a flat, .72 by 2.05, shut; about the middle of its sill and looking along +z before it is turned."""
    with m.at(x, y, z, turn):
        m.box(-.36, .36, 0, 2.05, 0, .03, "in_wood_dark", "db"); m.box(-.31, .31, .02, 2.0, .03, .04, colour, "db"); m.ball((.25, .98, .06), .020, .020, .020, "in_yellow", 6, 4)
        if gate:
            for i in range(6): a = -.30 + .60 * i / 5; m.box(a - .008, a + .008, .02, 2.0, .085, .10, "in_steel", "bud")
            for h in (.03, .68, 1.34, 1.98): m.box(-.31, .31, h - .011, h + .011, .085, .10, "in_steel", "b")
        else: m.front(-.075, .075, 1.32, 1.56, .046, "p_note")
        if red: m.box(-.12, .12, 2.08, 2.19, .001, .012, "in_red", "b"); m.box(.375, .455, .0, .19, .0, .09, "in_red", "db"); m.box(.385, .445, .05, .15, .09, .093, "in_yellow", "b")
        m.box(-.27, .27, 0, .012, .13, .36, "in_card", "d")


def stairway(open_=False):
    """The way up to the flats: the front of tl_ground_stair with a narrower door and its gate folded open, and behind it the
    stairs in the colours of the picture that is used elsewhere. Half a storey up, about turn, and half a storey back; there the
    next flight goes on behind a locked gate.
    open_: the blue door is a model of its own, flat_door_blue, and there is a hole in the wall for it, see Flat.cs.
    Measures as in Stairway.cs."""
    m = Shop(); w, spine, left = .42, -.50, -1.32; first, turn, deep, end = 2.35, 4.60, 5.70, 1.36; going, rise, n, low = .225, .1805, 10, .16
    mid, top = low + n * rise, low + 2 * n * rise; hall, sky = 2.50, top + 2.32; HEAD, GATE = 2.40, 2.72
    m.wall(-1.5, 1.5, 0, 3.6, [(-.45, .45, 0, 2.4)], "tile", .25, "wall")
    for i in range(7): x = -.435 + .026 * i; z = -.09 + .025 * (i % 2); m.box(x - .009, x + .009, 0, 2.4, z - .012, z + .012, "metal", "bud")
    for i in range(3):
        for j in range(4): m.box(.72 + i * .22, .9 + i * .22, 1.1 + j * .2, 1.27 + j * .2, 0, .08, "metal_green", "b")
    m.box(-.18, .18, 2.52, 2.62, 0, .14, "em_warm", "b")
    # Floors and the two flights. Every step has a dark strip along its edge.
    def floor(x0, x1, z0, z1, y, mat="in_step"): facing(m, [(x0, y, z0), (x1, y, z0), (x1, y, z1), (x0, y, z1)], mat, (0, 1, 0))
    def step(x0, x1, z, way, y, long): facing(m, [(x0, y, z), (x1, y, z), (x1, y + rise, z), (x0, y + rise, z)], "in_step", (0, 0, -way)); floor(x0, x1, z, z + way * long, y + rise); floor(x0, x1, z, z + way * .045, y + rise + .002, "in_nose")
    floor(-w, w, 0, -first, low); m.box(-.34, .34, low, low + .008, -.80, -.36, "in_dark", "d")
    for i in range(n): step(-w, w, -first - i * going, -1, low + i * rise, going); step(left, spine, -turn + i * going, 1, mid + i * rise, going)
    floor(left, w, -turn, -deep, mid); floor(left, spine, -first, -end, top)
    # Where the ground is, for the feet of the walls, and the ceilings: each is the underside of the next flight and runs up with
    # the stairs below it, as high above the steps as over a landing.
    slope = rise / going; up1 = lambda d: low + min(n, max(0, (d - first) / going)) * rise; up2 = lambda d: mid + min(n, max(0, (turn - d) / going)) * rise; up3 = lambda d: up1(d) + top - low
    c1 = lambda d: min(mid + HEAD, max(hall, mid + HEAD - (turn - d) * slope)); c2 = lambda d: min(sky, mid + HEAD + max(0, turn - d) * slope); c3 = lambda d: max(sky, top + HEAD + (d - first) * slope)
    rail = lambda d: up2(d) + 1.0; bend1, bend2 = turn - (mid + HEAD - hall) / slope, turn - (sky - mid - HEAD) / slope; gap = turn - (turn - first + (low + HEAD - mid - 1.0) / slope) / 2      # gap: from here on one sees across the parapet
    A = [.25, .7, 1.2, 1.7, bend1, 2.9, 3.4, gap, 4.2, turn]; B = [bend2, 2.9, 3.4, gap, 4.0, 4.2, 4.4, turn]
    side(m, w, lambda d: up1(d) - .25, c1, A + [5.1, deep], -1); side(m, -w, lambda d: up1(d) - .25, lambda d: min(c1(d), rail(d)) if d > gap else c1(d), A, 1)
    side(m, spine, lambda d: up2(d) - .25, lambda d: rail(d) if d > gap else c2(d), [GATE] + B[1:], -1); side(m, spine, lambda d: c1(d), c2, [gap, 3.95, 4.25, turn], -1, rows=3)
    if open_:
        a, b = 1.90 - LEAF / 2, 1.90 + LEAF / 2; side(m, left, lambda d: up2(d) - .25, c2, [end, a], 1); side(m, left, lambda d: top + 2.02, c2, [a, b], 1, rows=2); side(m, left, lambda d: up2(d) - .25, c2, [b] + B + [5.1, deep], 1)
    else: side(m, left, lambda d: up2(d) - .25, c2, [end, 1.85] + B + [5.1, deep], 1)
    for a, b in ((gap, 4.1), (4.1, turn)): facing(m, [(spine, rail(a + 1e-4), -a), (-w, rail(a + 1e-4), -a), (-w, rail(b), -b), (spine, rail(b), -b)], "in_step", (0, 1, 0)); facing(m, [(spine, c1(a), -a), (-w, c1(a), -a), (-w, c1(b), -b), (spine, c1(b), -b)], "in_lime", (0, -1, 0))
    def across(x0, x1, y0, y1, z, way, nx=3, ny=5):
        for i in range(nx):
            for j in range(ny): X = lambda t: x0 + (x1 - x0) * t / nx; Y = lambda t: y0 + (y1 - y0) * t / ny; facing(m, [(X(i), Y(j), z), (X(i + 1), Y(j), z), (X(i + 1), Y(j + 1), z), (X(i), Y(j + 1), z)], "in_lime", (0, 0, way))
    across(spine, -w, mid, rail(turn), -turn, -1, 1, 3); [across(a, b, c, d, -deep, 1, 1, k) for a, b in zip((left, -1.29, -.91, -.53, -.46, -.39, -.01, .37), (-1.29, -.91, -.53, -.46, -.39, -.01, .37, w)) for c, d, k in ((mid, mid + 2.08, 4), (mid + 2.08, mid + HEAD, 1))]; across(left, w, top, sky, -end, -1, 4)
    for s in (-1, 1): a, b = sorted((s * w, s * .45)); m.quad([(a, 0, -.249), (b, 0, -.249), (b, 2.4, -.249), (a, 2.4, -.249)], "in_lime")
    def lid(x0, x1, c, cuts):
        for a, b in zip(cuts, cuts[1:]): facing(m, [(x0, c(a), -a), (x1, c(a), -a), (x1, c(b), -b), (x0, c(b), -b)], "in_lime", (0, -1, 0))
    lid(-w, w, c1, [.25, 1.1, 1.7, bend1, 2.9, 3.5, 4.1, turn]); lid(left, spine, c2, [end, bend2, 2.9, 3.5, 4.1, turn]); lid(left, w, lambda d: mid + HEAD, [turn, 5.15, deep])
    # The way on to the second floor: behind a folding gate that is locked, a landing, the first steps in the dark and rubbish on them.
    floor(spine, w, -first, -end, top); lid(spine, w, lambda d: sky, [end, first]); lid(-w, w, c3, [first, 3.1, 3.85, turn])
    for i in range(n): step(-w, w, -first - i * going, -1, top + i * rise, going)
    side(m, w, lambda d: up3(d) - .1, c3, [end, 1.85, first, 3.1, 3.85, turn], -1, rows=4); side(m, -w, lambda d: up3(d) - .1, c3, [GATE, 3.1, 3.85, turn], 1, rows=4); across(-w, w, top + n * rise, c3(turn), -turn, 1, 1, 2); across(spine, -w, top, sky, -GATE, 1, 1, 4)
    bars = 13; foot = lambda d: max(top, up2(d), up3(d)) + .02
    for i in range(bars): d = end + .03 + (GATE - end - .06) * i / (bars - 1); m.box(-.475, -.455, foot(d), top + 2.12, -d - .008, -d + .008, "in_steel", "ud")
    for i in range(0, bars - 2, 2):
        for h in (.35, 1.05, 1.70): a = end + .03 + (GATE - end - .06) * i / (bars - 1); b = end + .03 + (GATE - end - .06) * (i + 2) / (bars - 1); [m.tube((-.465 + e * .012, top + h + e * .16, -a), (-.465 + e * .012, top + h - e * .16, -b), .006, "in_steel", 4) for e in (-1, 1)] if top + h - .16 > foot(b) else None
    m.box(-.485, -.445, top + 2.12, top + 2.17, -GATE, -end, "in_steel"); across_ = lambda x, s: facing(m, [(x, top + 2.17, -end), (x, top + 2.17, -GATE), (x, sky, -GATE), (x, sky, -end)], "in_lime", (s, 0, 0)); across_(-.480, -1); across_(-.450, 1)
    m.box(-.50, -.43, top + .98, top + 1.10, -1.99, -1.91, "in_yellow"); m.tube((-.49, top + 1.04, -1.70), (-.50, top + .92, -1.95), .010, "in_dark", 5); m.tube((-.50, top + .92, -1.95), (-.49, top + 1.04, -2.20), .010, "in_dark", 5)      # chain and padlock
    m.pic([(-.492, top + 1.30, -2.10), (-.492, top + 1.30, -1.82), (-.492, top + 1.62, -1.82), (-.492, top + 1.62, -2.10)], "p_shut")
    m.box(-.05, .36, top, top + .34, -2.30, -1.95, "in_card", "d"); m.box(.02, .34, top + .34, top + .60, -2.26, -1.98, "in_card", "d"); m.box(-.30, .08, top + 2 * rise, top + 2 * rise + .30, -first - 3 * going + .02, -first - 2 * going - .01, "in_grey", "d"); m.tube((.30, top, -1.75), (.38, top + 1.25, -1.62), .012, "in_wood", 5)
    # Letter boxes on the left, a meter and its pipe on the right, rails to hold on to.
    for i in range(3):
        for j in range(4): z = -.95 - i * .19; y = .95 + j * .20; m.box(-w, -w + .06, y, y + .18, z - .17, z, "in_charcoal", "l"); m.box(-w + .06, -w + .064, y + .115, y + .13, z - .13, z - .04, "in_steel", "l")
    m.box(w - .09, w, 1.40, 1.78, -1.45, -1.18, "in_grey", "r"); m.box(w - .094, w - .09, 1.46, 1.57, -1.39, -1.24, "in_dark", "r"); m.tube((w - .035, 1.78, -1.32), (w - .035, 2.46, -1.32), .014, "in_steel", 6)
    m.tube((w - .055, up1(2.45) + .90, -2.45), (w - .055, up1(4.5) + .90, -4.5), .018, "in_wood_dark", 7); m.tube((left + .055, up2(4.5) + .90, -4.5), (left + .055, up2(2.45) + .90, -2.45), .018, "in_wood_dark", 7)
    for d in (2.6, 3.5, 4.4): m.tube((w, up1(d) + .85, -d), (w - .055, up1(d) + .89, -d), .008, "in_dark", 5); m.tube((left, up2(d) + .85, -d), (left + .055, up2(d) + .89, -d), .008, "in_dark", 5)
    # Two doors on the landing half way, two at the top. All of them stay shut.
    flat_door(m, -.91, mid, -deep, 0, "in_green"); flat_door(m, -.01, mid, -deep, 0, "in_wood", gate=False, red=False)
    flat_door(m, -.91, top, -end, 180, "in_wood")
    if not open_: flat_door(m, left, top, -1.90, 90, "in_blue", gate=False)
    else:
        with m.at(left, top, -1.90, 90):
            for s in (-1, 1): m.box(*sorted((s * LEAF / 2, s * .36)), 0, 2.05, -.08, .03, "in_wood_dark", "d")
            m.box(-LEAF / 2, LEAF / 2, 2.0, 2.05, -.08, .03, "in_wood_dark"); m.box(-LEAF / 2, LEAF / 2, -.02, .014, -.08, .03, "in_wood_dark", "d")
            # Strips the leaf shuts against: no light through the gap.
            for s in (-1, 1): m.box(*sorted((s * (LEAF / 2 - .016), s * LEAF / 2)), .014, 1.984, -.026, -.010, "in_wood_dark", "d" + "lr"[s > 0])
            m.box(-LEAF / 2, LEAF / 2, 1.984, 2.0, -.026, -.010, "in_wood_dark", "u")
            m.box(-.12, .12, 2.08, 2.19, .001, .012, "in_red", "b"); m.box(.375, .455, .0, .19, .0, .09, "in_red", "db"); m.box(.385, .445, .05, .15, .09, .093, "in_yellow", "b"); m.box(-.27, .27, 0, .012, .13, .36, "in_card", "d")
    m.pic([(-w + .004, 1.95, -1.62), (-w + .004, 1.95, -1.86), (-w + .004, 2.33, -1.86), (-w + .004, 2.33, -1.62)], "p_note")
    # Light: a tube in the passage, one over the doors half way, a bare bulb at the top.
    m.box(-.045, .045, 2.44, 2.49, -1.45, -.80, "ine_tube", "u"); m.lamp((0, 2.40, -1.12), (.08, .55), (1, .93, .78), .72)
    m.box(-.78, -.12, mid + 2.30, mid + 2.36, -deep, -deep + .05, "ine_tube", "b"); m.lamp((-.45, mid + 2.28, -deep + .12), (.6, .05), (1, .93, .78), 1.20)
    m.tube((-1.0, sky, -1.95), (-1.0, sky - .10, -1.95), .006, "in_dark", 4); m.ball((-1.0, sky - .15, -1.95), .035, .045, .035, "ine_warm", 7, 5); m.lamp((-1.0, sky - .22, -1.95), (.06, .06), (1, .80, .54), .85)
    m.lamp((0, c3(4.2) - .25, -4.2), (.06, .06), (1, .80, .54), .16)
    m.spill((0, 1.5, .1), (0, 0, 1), (.62, .55, .42), .5)
    return m, dict(room=[3.0, 5.95], ambient=(.150, .144, .125))


LAMP = (-.86, 1.46, -.62)     # the bulb of the floor lamp, in the flat
BATH, BULB = 1.00, (1.02, 2.32, -4.45)      # the door of the bathroom, as in Flat.cs, and the bulb behind it


def flat(lane=False):
    """A flat of one bay above the shops, bare and unfinished: a room that runs out into an enclosed balcony, a bedroom just as long
    as a bed, a bathroom behind a shut door, and a bench for a kitchen. All there is in it is a floor lamp. The front with its glass
    is tl_floor_b_clear. lane: the other one, over a back lane. Its front is wl_floor_b_clear, a box of sheet iron hung on the wall, and
    inside that is a deep window ledge instead of a balcony. Origin is the floor at the middle of the bay in the street wall. Measures as in Flat.cs."""
    m = Shop(); m.fine = .12; a, b, c, out, part, back = -1.42, 1.60, 2.86, .60, -3.40, -5.50; WALL, SLAB = "inp_plaster", "inp_concrete"
    if lane: a = -1.33          # flush with the side of the ledge
    def flat_(x0, x1, z0, z1, y, up, mat): facing(m, [(x0, y, z0), (x1, y, z0), (x1, y, z1), (x0, y, z1)], mat, (0, up, 0))
    def long(x, z0, z1, y0, y1, way, mat=WALL): facing(m, [(x, y0, z0), (x, y0, z1), (x, y1, z1), (x, y1, z0)], mat, (way, 0, 0))
    def wide(x0, x1, y0, y1, z, way, mat=WALL): facing(m, [(x0, y0, z), (x1, y0, z), (x1, y1, z), (x0, y1, z)], mat, (0, 0, way))
    flat_(a, b, 0, back, 0, 1, SLAB); flat_(a, b, 0, back, c, -1, WALL)
    if not lane: flat_(a, -a, 0, out, 0, 1, SLAB); flat_(a, -a, 0, out, c, -1, WALL)
    # The door is .62 wide at 1.90 from the street; what is left of the wall round it.
    # The frame fills the hole flush, so the plaster has to stop where it begins: two faces in one plane flicker.
    d0, d1 = -1.90 + .36, -1.90 - .36
    long(a, -.10 if lane else out, back, 0, c, 1); long(b, -.10, d0, 0, c, -1); long(b, d0, d1, 2.05, c, -1); long(b, d1, back, 0, c, -1); wide(a, b, 0, c, back, 1)
    if lane:
        # A ledge to sit on, knee high, as deep as the box outside; the wall stands round it.
        l, r, sit, top, f, g = a, 1.20, .46, 2.40, -.10, .92
        wide(r, b, 0, c, f, -1); wide(l, r, top, c, f, -1); wide(l, r, 0, sit - .05, f, -1)
        m.box(l, r + .02, sit - .05, sit, f - .03, f, SLAB, "f"); flat_(l, r, f, g, sit, 1, SLAB); flat_(l, r, f, g, top, -1, WALL)
        long(l, f, g, sit, top, 1); long(r, f, g, sit, top, -1); wide(l, r, sit, .98, g, -1); wide(l, r, 2.33, top, g, -1); flat_(l, r, g - .02, g + .10, .985, 1, SLAB)
        # Between this house and the next is a gap of two centimetres, and the walls in here have no backs.
        for u, v in ((-1.53, l), (r, 1.56)): wide(u, v, -.17, c, -.02, 1, "in_charcoal")
    else:
        # The old street wall is gone but for a pier on the right and a beam; beyond it the parapet of the balcony with a sill.
        long(-a, out, -.10, 0, c, -1); wide(-a, b, 0, c, -.10, -1); m.box(a, -a, 2.50, c, -.14, .10, WALL, "ulr")
        wide(a, -a, 0, .83, out, -1); flat_(a, -a, out - .03, .70, .835, 1, SLAB); wide(a, -a, .80, .835, out - .03, -1, SLAB)
    # The partition: a way through to the bedroom, and a wall across to the back that makes the bathroom.
    way = (-.46, .26, 2.05); t = .09; q = part - t
    if lane:
        # The bathroom has a door that opens, flat_door_bath: 1.1 by 2 m behind it, tiled as high as a door, with a bulb of its own. Nothing is
        # fitted yet but the ends of the pipes.
        for z, s in ((part, 1), (q, -1)): wide(a, way[0], 0, c, z, s); wide(*way[:2], way[2], c, z, s)
        side_ = .51; d0, d1 = BATH - .36, BATH + .36; wide(way[1], .42, 0, c, q, -1); long(side_, q, back, 2.04, c, 1)
        for z, s, u in ((part, 1, way[1]), (q, -1, side_)): wide(u, d0, 0 if s > 0 else 2.04, c, z, s); wide(d0, d1, 2.05, c, z, s); wide(d1, b, 0 if s > 0 else 2.04, c, z, s)
        def tiled(p0, p1, toward):
            n = max(1, round(math.dist(p0, p1) / .5)); P = [(p0[0], 0, p0[1]), (p1[0], 0, p1[1]), (p1[0], 2.04, p1[1]), (p0[0], 2.04, p0[1])]
            if (Vector(P[1]) - Vector(P[0])).cross(Vector(P[2]) - Vector(P[0])).dot(Vector(toward)) < 0: P = [P[1], P[0], P[3], P[2]]
            m.tiles(*P, "tile_white", n, 8)
        tiled((side_, q), (side_, back), (1, 0, 0)); tiled((b - .012, q), (b - .012, back), (-1, 0, 0)); tiled((side_, back + .012), (b, back + .012), (0, 0, 1)); tiled((side_, q), (d0, q), (0, 0, -1)); tiled((d1, q), (b, q), (0, 0, -1))
        with m.at(BATH, 0, part, 0):
            for s in (-1, 1): m.box(*sorted((s * LEAF / 2, s * .36)), 0, 2.05, -t, .03, "in_wood_dark", "d"); m.box(*sorted((s * (LEAF / 2 - .016), s * LEAF / 2)), .034, 1.984, -.036, -.020, "in_wood_dark", "d" + "lr"[s > 0])
            m.box(-LEAF / 2, LEAF / 2, 2.0, 2.05, -t, .03, "in_wood_dark"); m.box(-LEAF / 2, LEAF / 2, 1.984, 2.0, -.036, -.020, "in_wood_dark", "u"); m.box(-LEAF / 2, LEAF / 2, -.02, .034, -t, .03, SLAB, "d")
        m.shut.append([(d0, 0, q + .045), (d1, 0, q + .045), (d1, 2.05, q + .045), (d0, 2.05, q + .045)])
        m.tube((.95, 0, -5.12), (.95, .05, -5.12), .055, "in_grey", 12); m.disc(.95, .045, -5.12, .045, "in_dark", 12); m.disc(1.10, .012, -4.30, .05, "in_steel", 12)
        for h, z in ((.55, -4.62), (.55, -4.50), (.25, -5.10), (1.15, -4.56)): m.tube((side_, h, z), (side_ + .05, h, z), .012, "in_steel", 7)
        x, z = BULB[0], BULB[2]; m.tube((x, c, z), (x, BULB[1] + .07, z), .005, "in_dark", 4); m.tube((x, BULB[1] + .09, z), (x, BULB[1] + .03, z), .017, "in_dark", 7); m.ball(BULB, .030, .038, .030, "ine_warm", 8, 6); m.lamp(BULB, (.05, .05), (1, .82, .58), .80)
        long(way[0], part, q, 0, way[2], 1); long(way[1], part, q, 0, way[2], -1); flat_(*way[:2], part, q, way[2], -1, WALL); long(.42, q, back, 0, c, -1)
    else:
        for z, s in ((part, 1), (q, -1)): wide(a, way[0], 0, c, z, s); wide(*way[:2], way[2], c, z, s); wide(way[1], b if s > 0 else .42, 0, c, z, s)
        long(way[0], part, q, 0, way[2], 1); long(way[1], part, q, 0, way[2], -1); flat_(*way[:2], part, q, way[2], -1, WALL); long(.42, q, back, 0, c, -1)
        with m.at(1.00, 0, part, 0):
            m.box(-.36, .36, 0, 2.05, 0, .03, "in_wood_dark", "db"); m.box(-.31, .31, .02, 2.0, .03, .04, "in_cream", "db"); m.ball((-.25, .98, .06), .020, .020, .020, "in_steel", 6, 4)
            for i in range(5): m.box(-.18, .18, .20 + i * .05, .222 + i * .05, .04, .05, "in_grey", "b")
    # The kitchen: a bench of concrete with a sink, tiles as far as they lasted, a tap, and a pipe nobody has connected.
    e, z0, z1 = -.92, part, -2.12
    for z in (z0 + .04, z1): m.box(a, e - .03, 0, .76, z - .08, z, SLAB, "dl")
    m.box(a, e, .76, .83, z0, -2.98, SLAB, "lb"); m.box(a, e, .76, .83, -2.60, z1, SLAB, "l"); m.box(a, a + .09, .76, .83, -2.98, -2.60, SLAB, "l"); m.box(e - .06, e, .76, .83, -2.98, -2.60, SLAB)
    s0, s1, s2, s3 = a + .09, e - .06, -2.98, -2.60; flat_(s0, s1, s2, s3, .66, 1, "in_steel"); long(s0, s2, s3, .66, .83, 1, "in_steel"); long(s1, s2, s3, .66, .83, -1, "in_steel"); wide(s0, s1, .66, .83, s2, 1, "in_steel"); wide(s0, s1, .66, .83, s3, -1, "in_steel")
    m.tiles((a + .006, .83, z1), (a + .006, .83, z0), (a + .006, 1.31, z0), (a + .006, 1.31, z1), "tile_white", 2, 1)
    m.tube((a, 1.05, -2.79), (a + .12, 1.05, -2.79), .013, "in_steel", 7); m.tube((a + .12, 1.05, -2.79), (a + .15, .99, -2.79), .011, "in_steel", 7); m.box(a + .05, a + .08, 1.06, 1.10, -2.82, -2.76, "in_steel", "d")
    m.tube((a + .06, .10, -2.35), (a + .06, .62, -2.35), .016, "in_orange", 7); m.tube((a + .25, 0, -2.79), (a + .25, .66, -2.79), .022, "in_grey", 7)
    # What the electrician has done so far: conduits on the walls, sockets, a switch by the door, and a cord without a bulb.
    pipe = lambda *p: [m.tube(u, v, .009, "in_grey", 5) for u, v in zip(p, p[1:])]
    pipe((b - .024, c, -1.38), (b - .024, 1.36, -1.38)); m.box(b - .03, b, 1.22, 1.36, -1.42, -1.34, "in_white", "r"); m.box(b - .037, b - .03, 1.27, 1.31, -1.39, -1.37, "in_cream", "r")
    pipe((a + .024, c, -1.10), (a + .024, .36, -1.10)); m.box(a, a + .03, .24, .36, -1.17, -1.03, "in_white", "l"); m.box(a + .03, a + .07, .27, .33, -1.13, -1.07, "in_dark", "l")
    pipe((a, c - .024, -1.10), (.1, c - .024, -1.10)); m.box(.05, .15, c - .035, c, -1.15, -1.05, "in_white", "u"); m.tube((.1, c - .035, -1.10), (.1, c - .40, -1.10), .005, "in_dark", 4); m.tube((.1, c - .40, -1.10), (.1, c - .47, -1.10), .019, "in_dark", 7)
    # The lamp: a foot, a pole, a shade of cloth open above and below, and its flex to the socket.
    x, y, z = LAMP; n = 18; ring = lambda i, r, h: (x + r * math.cos(2 * math.pi * i / n), h, z - r * math.sin(2 * math.pi * i / n))
    m.tube((x, 0, z), (x, .022, z), .135, "in_dark", n); m.disc(x, .022, z, .135, "in_dark", n); m.tube((x, .022, z), (x, y - .06, z), .010, "in_dark", 7); m.tube((x, y - .10, z), (x, y - .03, z), .018, "in_yellow", 8)
    for i in range(n):
        m.quad([ring(i, .185, y - .15), ring(i + 1, .185, y - .15), ring(i + 1, .125, y + .13), ring(i, .125, y + .13)], "ine_shade")
        for r, h in ((.186, y - .15), (.126, y + .13)): m.quad([ring(i, r, h - .006), ring(i + 1, r, h - .006), ring(i + 1, r, h + .006), ring(i, r, h + .006)], "in_wood_dark")
    m.ball((x, y, z), .030, .038, .030, "ine_warm", 8, 6)
    flex = [(x - .05, .012, z), (x - .22, .008, z - .10), (x - .20, .008, z - .28), (x - .34, .008, z - .42), (a + .055, .008, -1.10), (a + .055, .30, -1.10)]; [m.tube(u, v, .005, "in_dark", 4) for u, v in zip(flex, flex[1:])]
    m.lamp((x, y, z), (.05, .05), (1, .68, .38), 2.70); m.lamp((-.10, 1.75, -2.35), (.5, .5), (1, .66, .38), .30)      # and what the walls give back, for the bedroom
    return m, dict(room=[3.2, 5.5], ambient=(.150, .118, .082))


def flat_leaf():
    """The blue door of the flat, on its own because it opens. Origin is the foot of its hinge; shut it runs along -x, blue towards +z."""
    m = Shop(); m.fine = .24; w = LEAF - .004
    m.box(-w, -.004, .020, 1.995, .012, .048, "in_blue"); k = -w + .06
    for s, z in ((1, .048), (-1, .012)): m.tube((k, .98, z), (k, .98, z + s * .022), .009, "in_yellow", 6); m.ball((k, .98, z + s * .030), .020, .020, .016, "in_yellow", 8, 5)
    m.front(-LEAF / 2 - .075, -LEAF / 2 + .075, 1.32, 1.56, .054, "p_note"); m.box(-w + .02, -w + .10, 1.18, 1.28, -.008, .012, "in_steel", "f")
    m.lamp((-.31, 2.10, .40), (.06, .06), (1, .80, .54), .85); m.lamp((-LAMP[2] - 1.90 - LEAF / 2, LAMP[1], LAMP[0] - 1.60), (.05, .05), (1, .68, .38), 2.70)
    return m, dict(room=[1.3, 1.3], ambient=(.15, .125, .095))


def bath_leaf():
    """The door of the bathroom, made like flat_leaf: +z looks at the room, and it opens away from it."""
    m = Shop(); m.fine = .24; w = LEAF - .004; k = -w + .06
    m.box(-w, -.004, .044, 1.995, .012, .048, "in_cream")
    for s, z in ((1, .048), (-1, .012)):
        m.tube((k, .98, z), (k, .98, z + s * .022), .009, "in_steel", 6); m.ball((k, .98, z + s * .030), .020, .020, .016, "in_steel", 8, 5)
        for i in range(5): m.box(-.49, -.13, .20 + i * .05, .222 + i * .05, *sorted((z, z + s * .012)), "in_grey", "b" if s > 0 else "f")
    x, z = BATH + LEAF / 2, -3.49
    m.lamp((LAMP[0] - x, LAMP[1], LAMP[2] - z), (.05, .05), (1, .68, .38), 2.70); m.lamp((BULB[0] - x, BULB[1], BULB[2] - z), (.05, .05), (1, .82, .58), .80)
    return m, dict(room=[1.3, 1.3], ambient=(.15, .125, .095))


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


ALL = {"shop_conv": convenience, "shop_conv_door": convenience_door, "shop_ramen": ramen, "shop_iza": izakaya, "shop_bakery": bakery, "kiosk": kiosk, "tl_ground_stair_in": stairway, "tl_ground_stair_home": lambda: stairway(True), "flat_home": flat, "flat_lane": lambda: flat(True), "flat_door_blue": flat_leaf, "flat_door_bath": bath_leaf}
for name in ARGS[1:] or ALL:
    mesh, info = ALL[name]()
    assert mesh.tris() <= BUDGET, f"{name}: {mesh.tris()} triangles, over the interior budget"
    light = mesh.bake(info.pop("ambient"), info["room"])
    xs = [v[0] for v in mesh.v]; assert max(map(abs, xs)) <= info["room"][0] / 2 + .001, f"{name}: wider than its bay"
    export(mesh, name, ARGS[0], {"type": {"kiosk": "prop", "tl_ground_stair_in": "ground", "tl_ground_stair_home": "ground", "flat_door_blue": "prop", "flat_door_bath": "prop"}.get(name, "shop"), "tags": ["interior"], "tier": "I", "faces": ["front"], "weight": 1.0, **info, "lights": mesh.emit}, light)
