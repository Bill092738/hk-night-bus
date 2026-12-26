"""A scrubby tree as they stand on the cut slopes above Hong Kong's roads: one leaning trunk and clumps of leaves.
Run: blender -b --python-exit-code 1 --python blender/build_trees.py -- assets/modules"""
import math, pathlib, random, sys
sys.path.insert(0, str(pathlib.Path(__file__).parent))
from kit import Mesh, export
OUT = sys.argv[sys.argv.index("--") + 1]
random.seed(5); m = Mesh()
m.tube((0, 0, 0), (.25, 1.6, .1), .10, "wood_old", 6); m.tube((.25, 1.6, .1), (-.3, 3.0, .3), .07, "wood_old", 5); m.tube((.25, 1.6, .1), (1.0, 2.9, -.3), .06, "wood_old", 5)


def clump(c, r, n=7, k=5):
    """A ball with every corner pushed in or out, so that its outline is ragged."""
    P = {}
    def at(i, j):
        i %= n
        if j in (0, k): i = 0
        if (i, j) not in P:
            t, p, q = 2 * math.pi * i / n, math.pi * j / k, r * random.uniform(.68, 1.18)
            P[i, j] = (c[0] + q * math.sin(p) * math.cos(t), c[1] - q * .72 * math.cos(p), c[2] - q * math.sin(p) * math.sin(t))
        return P[i, j]
    for i in range(n):
        for j in range(k): m.quad([at(i, j), at(i + 1, j), at(i + 1, j + 1), at(i, j + 1)], "leaf_green")


for c, r in (((-.5, 3.3, .3), 1.15), ((1.1, 3.1, -.4), 1.05), ((.3, 4.2, 0), 1.1), ((.2, 2.7, 1.0), .85), ((.4, 2.8, -1.1), .9), ((-.2, .4, .7), .7), ((.9, .35, -.5), .75)): clump(c, r)
export(m, "hw_tree", OUT, {"type": "nature", "tags": ["tree"], "tier": "B", "faces": ["all"], "weight": 1.0})

# A street tree beside a trunk road, seen from the pavement: a clear trunk in a square of earth, and a crown of small leafy sprays.
random.seed(11); m = Mesh()
m.box(-.55, .55, 0, .05, -.55, .55, "pot_clay", "d")
m.tube((0, 0, 0), (.04, 1.4, .02), .10, "wood_old", 8); m.tube((.04, 1.4, .02), (-.02, 2.7, .05), .085, "wood_old", 8)
tips = [(-.75, 3.7, .35), (.8, 3.6, -.25), (.15, 3.9, .8), (-.2, 3.8, -.8), (.05, 4.6, .05)]
for x, y, z in tips: m.tube((-.02, 2.6, .05), (x, y, z), .040, "wood_old", 5)
blobs = [(-.75, 3.75, .35, .85), (.8, 3.65, -.25, .85), (.15, 3.8, .75, .80), (-.2, 3.75, -.75, .80), (.05, 4.6, .05, .95)]
for k in range(430):
    x, y, z, r = random.choice(blobs); t, c = random.uniform(0, 6.283), random.uniform(-.75, 1); s = math.sqrt(1 - c * c); q = r * random.uniform(.62, 1.08)
    n = (s * math.cos(t), c, s * math.sin(t)); p = (x + n[0] * q, y + n[1] * q * .85, z + n[2] * q)
    # A spray: a pointed leaf shape lying roughly on the crown, drooping a little.
    d = [n[i] + random.uniform(-.55, .55) for i in range(3)]; l = math.sqrt(sum(v * v for v in d)); d = [v / l for v in d]
    a = (d[2], random.uniform(-.7, .1), -d[0]); l = math.sqrt(sum(v * v for v in a)) or 1; a = [v / l for v in a]
    b = (d[1] * a[2] - d[2] * a[1], d[2] * a[0] - d[0] * a[2], d[0] * a[1] - d[1] * a[0]); u, w = random.uniform(.17, .30), random.uniform(.10, .17)
    m.quad([tuple(p[i] + a[i] * f + b[i] * g for i in range(3)) for f, g in ((-u, 0), (-.1 * u, -w), (u, 0), (.1 * u, w))], random.choice(("leaf_green", "leaf_green", "leaf_dark")))
export(m, "st_tree", OUT, {"type": "nature", "tags": ["tree"], "tier": "A", "faces": ["all"], "weight": 1.0})
