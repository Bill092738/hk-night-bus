"""Small street furniture placed by Layout.Details.cs. Dimensions and sources: docs/references.md.
Run: blender -b --python-exit-code 1 --python blender/build_details.py -- assets/modules"""
import json, math, pathlib, sys
sys.path.insert(0, str(pathlib.Path(__file__).parent))
from kit import Mesh, export
OUT = sys.argv[sys.argv.index("--") + 1]
CELLS = json.loads((pathlib.Path(OUT).parent / "textures/details.json").read_text())


def pic(m, p, cell, lit=False):
    """A cell of details.png on four points: bottom left, bottom right, top right, top left as it is read."""
    x, y, w, h, n = *CELLS[cell], CELLS["size"]
    m.quad(p, "dt_lit" if lit else "dt_paint", [(x / n, (y + h) / n), ((x + w) / n, (y + h) / n), ((x + w) / n, y / n), (x / n, y / n)])


def lathe(m, prof, mat, n=12):
    """Turned shape: (radius, height) from the bottom up."""
    for (r0, y0), (r1, y1) in zip(prof, prof[1:]):
        for k in range(n):
            a, b = 2 * math.pi * k / n, 2 * math.pi * (k + 1) / n
            P = lambda r, y, t: (r * math.sin(t), y, r * math.cos(t))
            m.quad([P(r0, y0, a), P(r0, y0, b), P(r1, y1, b), P(r1, y1, a)], mat)


def hydrant():
    """Pillar hydrant for fresh water, so red. Its number faces the road, which is behind it."""
    m = Mesh()
    lathe(m, [(.17, 0), (.17, .05), (.115, .07), (.10, .55), (.135, .57), (.135, .62), (.115, .64), (.10, .72), (.05, .77), (0, .78)], "red_box", 14)
    m.tube((0, .775, 0), (0, .83, 0), .028, "red_box", 5)
    for s in (-1, 1): m.tube((0, .47, 0), (s * .185, .47, 0), .055, "red_box", 10); m.tube((s * .185, .47, 0), (s * .20, .47, 0), .068, "steel", 10)
    pic(m, [(.062, .24, -.118), (-.062, .24, -.118), (-.062, .34, -.115), (.062, .34, -.115)], "hydrant_no")
    return m


ALL = {"dt_hydrant": hydrant}
for name, fn in ALL.items():
    mesh = fn(); assert mesh.tris() <= 2000, name
    export(mesh, name, OUT, {"type": "prop", "tags": ["detail"], "tier": "A", "faces": ["all"], "weight": 1.0})
