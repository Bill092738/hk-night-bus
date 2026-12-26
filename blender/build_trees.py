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
