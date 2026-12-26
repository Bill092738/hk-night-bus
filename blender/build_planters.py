"""Flower beds as they stood in front of every estate: a rounded wall of small white mosaic tiles with a green band, wide
enough to sit on, and something growing in it. And the shrine of an earth god, as there is one in many a back lane.
Run: blender -b --python-exit-code 1 --python blender/build_planters.py -- assets/modules"""
import math, pathlib, random, sys
sys.path.insert(0, str(pathlib.Path(__file__).parent))
from kit import Mesh, export
OUT = sys.argv[sys.argv.index("--") + 1]


def ring(w, d, r, n=7):
    """A rounded rectangle about the origin, counter-clockwise seen from above (x right, z towards the viewer)."""
    p = []
    for cx, cz, a0 in ((w / 2 - r, d / 2 - r, 0), (-w / 2 + r, d / 2 - r, 90), (-w / 2 + r, -d / 2 + r, 180), (w / 2 - r, -d / 2 + r, 270)):
        for i in range(n + 1): a = math.radians(a0 + 90 * i / n); p.append((cx + r * math.cos(a), cz + r * math.sin(a)))
    return p


def bed(m, w, d, r, high=.46, rim=.30):
    """The wall: (how far in, how high) from the ground over a rounded edge to the soil."""
    prof = [(0, 0, "mosaic"), (0, .10, "mosaic"), (0, .20, "mosaic_green"), (0, high - .05, "mosaic"), (.015, high - .015, "mosaic"), (.05, high, "mosaic"), (rim - .05, high, "mosaic"), (rim - .015, high - .015, "mosaic"), (rim, high - .12, "mosaic")]
    s = 0
    for (i0, y0, _), (i1, y1, mat) in zip(prof, prof[1:]):
        a, b = ring(w - 2 * i0, d - 2 * i0, max(.02, r - i0)), ring(w - 2 * i1, d - 2 * i1, max(.02, r - i1)); l = math.hypot(i1 - i0, y1 - y0); u = 0
        for k in range(len(a)):
            q = (k + 1) % len(a); e = math.dist(a[k], a[q]); cuts = max(1, round(e / .8))
            for c in range(cuts):
                t, v = c / cuts, (c + 1) / cuts; L = lambda A, f, y: (A[k][0] + (A[q][0] - A[k][0]) * f, y, A[k][1] + (A[q][1] - A[k][1]) * f)
                m.quad([L(a, v, y0), L(a, t, y0), L(b, t, y1), L(b, v, y1)], mat, [(u + e * v, s), (u + e * t, s), (u + e * t, s + l), (u + e * v, s + l)])
            u += e
        s += l
    inner = ring(w - 2 * rim, d - 2 * rim, max(.02, r - rim))
    m.quad([(x, high - .11, z) for x, z in inner[::-1]], "soil")


def leaves(m, c, r, n, flat=.85, big=1.0, mats=("leaf_green", "leaf_green", "leaf_dark"), low=-.75):
    for _ in range(n):
        t, h = random.uniform(0, 6.283), random.uniform(low, 1); s = math.sqrt(1 - h * h); q = r * random.uniform(.62, 1.08); nrm = (s * math.cos(t), h, s * math.sin(t)); p = (c[0] + nrm[0] * q, c[1] + nrm[1] * q * flat, c[2] + nrm[2] * q)
        d = [nrm[i] + random.uniform(-.55, .55) for i in range(3)]; l = math.sqrt(sum(v * v for v in d)); d = [v / l for v in d]
        a = (d[2], random.uniform(-.7, .1), -d[0]); l = math.sqrt(sum(v * v for v in a)) or 1; a = [v / l for v in a]; b = (d[1] * a[2] - d[2] * a[1], d[2] * a[0] - d[0] * a[2], d[0] * a[1] - d[1] * a[0])
        u, w = random.uniform(.17, .30) * big, random.uniform(.10, .17) * big
        m.quad([tuple(p[i] + a[i] * f + b[i] * g for i in range(3)) for f, g in ((-u, 0), (-.1 * u, -w), (u, 0), (.1 * u, w))], random.choice(mats))


def tree(m, x, z, high=3.0, wide=1.0, n=360):
    y = .34; m.tube((x, y, z), (x + .05, y + high * .5, z + .03), .11, "wood_old", 8); m.tube((x + .05, y + high * .5, z + .03), (x - .03, y + high * .85, z), .09, "wood_old", 8)
    top = (x - .03, y + high * .84, z); blobs = []
    for i in range(5):
        a = i * 1.257 + .4; e = (x + .85 * wide * math.cos(a), y + high * 1.15 + .25 * (i % 2), z + .85 * wide * math.sin(a)); m.tube(top, e, .042, "wood_old", 5); blobs.append((e, .9 * wide))
    blobs.append(((x, y + high * 1.5, z), 1.0 * wide))
    for e, r in blobs: leaves(m, e, r, n // len(blobs))


def shrubs(m, w, d, step=.62, big=.55, flowers=0):
    x = -w / 2 + .3
    while x < w / 2 - .2:
        z = -d / 2 + .28
        while z < d / 2 - .15: leaves(m, (x + random.uniform(-.1, .1), .52, z + random.uniform(-.08, .08)), random.uniform(.24, .34), 16, .8, big, low=-.2); z += step * .8
        x += step
    for _ in range(flowers): x, z = random.uniform(-w / 2 + .3, w / 2 - .3), random.uniform(-d / 2 + .3, d / 2 - .3); leaves(m, (x, .80, z), .05, 3, 1, .28, ("petal",))


META = {"type": "prop", "tags": ["terminus"], "tier": "A", "faces": ["all"], "weight": 1.0}
random.seed(3); m = Mesh(); bed(m, 6.4, 2.3, .85); shrubs(m, 5.7, 1.6, flowers=16); tree(m, -1.6, 0, 3.0, 1.0, 330); tree(m, 1.7, .05, 2.6, .85, 270); export(m, "bed_long", OUT, META)
random.seed(8); m = Mesh(); bed(m, 3.0, 3.0, 1.15); shrubs(m, 2.2, 2.2, flowers=10); tree(m, 0, 0, 3.4, 1.15, 400); export(m, "bed_round", OUT, META)
random.seed(9); m = Mesh(); bed(m, 2.4, 1.5, .55, .42, .24); shrubs(m, 1.8, .95, flowers=6); tree(m, .1, 0, 2.3, .62, 200); export(m, "bed_small", OUT, META)

# The bed in the middle of a roundabout: 17 m across, earth heaped up in it, grass, a ring of shrubs.
random.seed(12); m = Mesh(); bed(m, 17, 17, 8.5, .42, .42); R = [(8.09, .31), (7.0, .42), (5.4, .60), (3.4, .76), (1.6, .84), (0, .86)]
for (r0, y0), (r1, y1) in zip(R, R[1:]):
    n = 28
    for i in range(n):
        a, b = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n; P = lambda r, y, t: (r * math.cos(t), y, r * math.sin(t))
        q = [P(r0, y0, b), P(r0, y0, a), P(r1, y1, a), P(r1, y1, b)]; m.quad(q if r1 else q[:3], "leaf_dark" if r0 < 7.5 else "soil")
for i in range(46):
    a = 2 * math.pi * i / 46; leaves(m, (6.7 * math.cos(a), .58, 6.7 * math.sin(a)), random.uniform(.30, .44), 13, .8, .7, low=-.2)
    if i % 2: leaves(m, (6.3 * math.cos(a), .98, 6.3 * math.sin(a)), .07, 3, 1, .3, ("petal",))
export(m, "round_island", OUT, META)

# The earth god lives on the ground: a red box with a roof, two lamps, a cup of incense and three oranges.
m = Mesh(); m.box(-.42, .42, 0, .10, -.02, .52, "concrete", "d"); m.box(-.34, .34, .10, .72, .04, .10, "shrine_red"); [m.box(*sorted((s * .34, s * .29)), .10, .72, .10, .40, "shrine_red") for s in (-1, 1)]; m.box(-.40, .40, .72, .78, .02, .46, "shrine_red")
m.quad([(-.42, .78, .50), (.42, .78, .50), (.34, .92, .20), (-.34, .92, .20)], "shrine_red"); m.quad([(.42, .78, -.0), (-.42, .78, 0), (-.34, .92, .20), (.34, .92, .20)], "shrine_red")
m.box(-.20, .20, .24, .62, .102, .112, "shrine_gold", "b"); m.box(-.29, .29, .62, .70, .36, .40, "shrine_gold")
for s in (-1, 1): m.tube((s * .19, .10, .28), (s * .19, .30, .28), .018, "shrine_gold", 6); m.ball((s * .19, .345, .28), .030, .05, .030, "em_red", 7, 5)
m.tube((0, .10, .30), (0, .19, .30), .055, "metal_dark", 9)
for x in (-.018, 0, .02): m.tube((x, .19, .30), (x * 2.2, .38, .30), .0035, "wood_old", 4); m.ball((x * 2.2, .383, .30), .006, .006, .006, "em_red", 5, 4)
for x, y in ((-.05, .13), (.05, .13), (0, .20)): m.ball((x, y, .43), .042, .040, .042, "fruit", 8, 6)
export(m, "shrine", OUT, {**META, "lights": [[0, .4, .55, 0, 0, 1, 1.5, .16, .07, .22]]})
