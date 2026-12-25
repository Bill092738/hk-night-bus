"""The mesh of the bus: bus space (x right, y up, z towards the front), with faces told which side they are seen from."""
import json, math, pathlib, sys
from kit import Mesh

SHEETS = {}                                  # pieces of the texture sheets by name, see make_cabin_textures.py
def sheets(assets):
    for n in ("cab_sheet", "ext_sheet"): SHEETS.update({k: (n, v) for k, v in json.loads((assets / f"textures/{n}.json").read_text()).items()})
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

    def decal(self, name, c, right, up, w, h, mat=None):
        """A piece of the sheet around c, as its reader sees it."""
        r, u = unit(right), unit(up); sheet, (u0, v0, u1, v1) = SHEETS[name]; mat = mat or sheet; at = lambda a, b: add(add(c, r, a * w / 2), u, b * h / 2)
        # The reader looks along the direction that has `right` on the right hand: in this left-handed space, right x up.
        self.face([at(-1, -1), at(1, -1), at(1, 1), at(-1, 1)], mat, [(u0, v1), (u1, v1), (u1, v0), (u0, v0)], tuple(-v for v in cross(r, u)))


