"""Shapes for build_room.py. Places are the room's own: x to the right, y up, z towards the window, in metres.

Every shape becomes an object with one material and texture coordinates in metres of that material. `grain` is the direction in
which wood grows, or a brushed plate is brushed: along the first axis of its texture."""
import math, random
import bpy, bmesh
import numpy as np
from mathutils import Matrix, Vector

SIZE = {}                    # metres one sheet of a material covers, across and up; filled by build_room.py
rng = random.Random(11)
P = lambda p: (p[0], -p[2], p[1])


def add(name, verts, faces, mat, uv=None, smooth=True, group="built"):
    me = bpy.data.meshes.new(name); me.from_pydata([P(v) for v in verts], [], faces); o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o)
    me.materials.append(bpy.data.materials[mat]); me.polygons.foreach_set("use_smooth", [smooth] * len(me.polygons)); o["group"] = group
    if uv is not None: me.uv_layers.new(name="UVMap").data.foreach_set("uv", [c for f in faces for i in f for c in uv[i]])
    return o


def project(o, mat, grain="x"):
    """Texture coordinates from the place in the room, by the way each face looks. Two boards never show the same piece of wood."""
    me = o.data; uv = me.uv_layers.get("UVMap") or me.uv_layers.new(name="UVMap"); su, sv = SIZE.get(mat, (1, 1)); du, dv = (rng.random(), rng.random()) if mat in ("teak", "oak", "steel", "marble") else (0, 0)
    for f in me.polygons:
        n = f.normal; a = max(range(3), key=lambda i: abs(n[i])); axes = {0: "zy", 1: "xy", 2: "xz"}[a]             # Blender's x, y, z are x, -z, y
        if grain == axes[1]: axes = axes[::-1]
        for l in f.loop_indices:
            v = me.vertices[me.loops[l].vertex_index].co; q = {"x": v.x, "y": v.z, "z": -v.y}; uv.data[l].uv = (q[axes[0]] / su + du, q[axes[1]] / sv + dv)
    return o


def box(x0, x1, y0, y1, z0, z1, mat, r=.002, grain="x", seg=2, skip=""):
    """skip: sides nobody can see, from l r d u b f."""
    (x0, x1), (y0, y1), (z0, z1) = sorted((x0, x1)), sorted((y0, y1)), sorted((z0, z1))
    v = [(x, y, z) for x in (x0, x1) for y in (y0, y1) for z in (z0, z1)]; F = {"l": (0, 1, 3, 2), "r": (4, 6, 7, 5), "d": (0, 4, 5, 1), "u": (2, 3, 7, 6), "b": (0, 2, 6, 4), "f": (1, 5, 7, 3)}
    o = add("box", v, list(F.values()), mat); me = o.data; b = bmesh.new(); b.from_mesh(me); bmesh.ops.recalc_face_normals(b, faces=b.faces)
    if r: bmesh.ops.bevel(b, geom=b.edges[:], offset=min(r, .49 * min(x1 - x0, y1 - y0, z1 - z0)), segments=seg, affect="EDGES", profile=.5, clamp_overlap=True)
    if skip:
        side = {"l": ((-1, 0, 0), x0), "r": ((1, 0, 0), x1), "d": ((0, 0, -1), y0), "u": ((0, 0, 1), y1), "b": ((0, 1, 0), -z0), "f": ((0, -1, 0), z1)}
        gone = [f for f in b.faces if any(f.normal.dot(Vector(side[k][0])) > .999 for k in skip)]; bmesh.ops.delete(b, geom=gone, context="FACES")
    b.to_mesh(me); b.free(); me.polygons.foreach_set("use_smooth", [True] * len(me.polygons)); return project(o, mat, grain)


def place(o, at=(0, 0, 0), turn=(0, 0, 0), scale=1, about=(0, 0, 0)):
    """Move something already made: turned about a point, degrees round x, y and z of the room, then set down."""
    s = scale if isinstance(scale, tuple) else (scale,) * 3; rx, ry, rz = map(math.radians, turn)
    room = Matrix(((1, 0, 0, 0), (0, 0, -1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))        # room to Blender
    m = Matrix.Translation(Vector(at) + Vector(about)) @ Matrix.Rotation(rz, 4, "Z") @ Matrix.Rotation(ry, 4, "Y") @ Matrix.Rotation(rx, 4, "X") @ Matrix.Diagonal((*s, 1)) @ Matrix.Translation(-Vector(about))
    for q in o if isinstance(o, list) else [o]: q.data.transform(room @ m @ room.inverted()); q.data.update()
    return o


def quad(a, b, c, d, mat, cells=1, grain="x"):
    """A flat piece, cut into cells so that long walls have corners for the light."""
    n = cells; v = []; f = []
    for i in range(n + 1):
        for j in range(n + 1): s, t = i / n, j / n; v.append(tuple((a[k] * (1 - s) + b[k] * s) * (1 - t) + (d[k] * (1 - s) + c[k] * s) * t for k in range(3)))
    for i in range(n):
        for j in range(n): q = i * (n + 1) + j; f.append((q, q + n + 1, q + n + 2, q + 1))
    return project(add("quad", v, f, mat), mat, grain)


def wall(axis, at, u0, u1, y0, y1, way, mat, holes=(), grain="x"):
    """An upright piece of wall across x or z, with rectangular holes (u0, u1, y0, y1). way: which way it looks."""
    us = sorted({u0, u1, *[h[0] for h in holes], *[h[1] for h in holes]}); ys = sorted({y0, y1, *[h[2] for h in holes], *[h[3] for h in holes]}); v, f = [], []; Q = (lambda u, y: (at, y, u)) if axis == "x" else (lambda u, y: (u, y, at))
    for a, b in zip(us, us[1:]):
        for c, d in zip(ys, ys[1:]):
            if a < u0 or b > u1 or c < y0 or d > y1 or any(h[0] < (a + b) / 2 < h[1] and h[2] < (c + d) / 2 < h[3] for h in holes): continue
            n = len(v); v += [Q(a, c), Q(b, c), Q(b, d), Q(a, d)]; f.append((n, n + 1, n + 2, n + 3))
    o = add("wall", v, f, mat); want = Vector(P((way, 0, 0) if axis == "x" else (0, 0, way)))
    b = bmesh.new(); b.from_mesh(o.data); bmesh.ops.remove_doubles(b, verts=b.verts, dist=1e-5); b.to_mesh(o.data); b.free()       # one piece, so that its light has no seams
    if o.data.polygons[0].normal.dot(want) < 0: o.data.flip_normals()
    return project(o, mat, grain)


def lathe(profile, at, mat, n=32, uv=False, turn=(0, 0, 0), scale=1, group="built"):
    """Turned about y: (radius, height) from the bottom up, or round and back inside."""
    v, f, t = [], [], []; m = len(profile)
    for i in range(n + 1):
        a = 2 * math.pi * i / n
        for j, (r, h) in enumerate(profile): v.append((r * math.cos(a), h, -r * math.sin(a))); t.append((i / n, j / (m - 1)))
    for i in range(n):
        for j in range(m - 1): q = i * m + j; f.append((q, q + m, q + m + 1, q + 1))
    o = add("lathe", v, f, mat, t, group=group); b = bmesh.new(); b.from_mesh(o.data)
    if not uv: bmesh.ops.remove_doubles(b, verts=b.verts, dist=1e-6)
    else: bmesh.ops.dissolve_degenerate(b, edges=b.edges, dist=1e-7)
    b.to_mesh(o.data); b.free(); o.data.polygons.foreach_set("use_smooth", [True] * len(o.data.polygons)); return place(o, at, turn, scale)


def curve(points, n=8):
    """A smooth line through some points."""
    p = [np.array(q, float) for q in points]; p = [2 * p[0] - p[1], *p, 2 * p[-1] - p[-2]]; out = []
    for a, b, c, d in zip(p, p[1:], p[2:], p[3:]):
        for i in range(n): t = i / n; out.append(.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3))
    return out + [p[-2]]


def tube(points, r, mat, n=10, group="built", caps=True):
    """A pipe along points; r one number or one for each point."""
    p = [np.array(q, float) for q in points]; R = r if isinstance(r, (list, tuple)) else [r] * len(p); d = [p[min(i + 1, len(p) - 1)] - p[max(i - 1, 0)] for i in range(len(p))]; d = [k / (np.linalg.norm(k) or 1) for k in d]
    u = np.cross(d[0], (0, 1, 0) if abs(d[0][1]) < .9 else (1, 0, 0)); u /= np.linalg.norm(u); v, f = [], []
    for i, q in enumerate(p):
        u = u - d[i] * np.dot(u, d[i]); u /= np.linalg.norm(u); w = np.cross(d[i], u)
        for k in range(n): a = 2 * math.pi * k / n; v.append(tuple(q + (u * math.cos(a) + w * math.sin(a)) * R[i]))
    for i in range(len(p) - 1):
        for k in range(n): a, b = i * n + k, i * n + (k + 1) % n; f.append((a, b, b + n, a + n))
    if caps: f += [tuple(range(n))[::-1], tuple(range((len(p) - 1) * n, len(p) * n))]
    return project(add("tube", v, f, mat, group=group), mat)


def loft(loops, mat, close=(True, True), group="built"):
    """A skin over closed outlines of equally many points."""
    n = len(loops[0]); v = [tuple(q) for l in loops for q in l]; f = [(i * n + k, i * n + (k + 1) % n, (i + 1) * n + (k + 1) % n, (i + 1) * n + k) for i in range(len(loops) - 1) for k in range(n)]
    if close[0]: f.append(tuple(range(n))[::-1])
    if close[1]: f.append(tuple(range(len(v) - n, len(v))))
    o = add("loft", v, f, mat, group=group); b = bmesh.new(); b.from_mesh(o.data); bmesh.ops.recalc_face_normals(b, faces=b.faces); b.to_mesh(o.data); b.free()
    o.data.polygons.foreach_set("use_smooth", [True] * len(o.data.polygons)); return project(o, mat)


def rounded(w, d, r, n=6):
    """The outline of a rectangle with round corners, about 0, as (x, z)."""
    out = []
    for cx, cz, a0 in ((w / 2 - r, d / 2 - r, 0), (-w / 2 + r, d / 2 - r, 90), (-w / 2 + r, -d / 2 + r, 180), (w / 2 - r, -d / 2 + r, 270)):
        for i in range(n + 1): a = math.radians(a0 + 90 * i / n); out.append((cx + r * math.cos(a), cz + r * math.sin(a)))
    return out


def front(x0, x1, y0, y1, z, mat, way="f", gap=.0015, thick=.018, grain="y", knob=None, bar=None):
    """The front of a cupboard or drawer in the plane z, looking along `way`: f to +z, r to +x, l to -x, b to -z. x0 and x1 run along it."""
    a, b, c, d = x0 + gap, x1 - gap, y0 + gap, y1 - gap; out = []
    if way in "fb": s = 1 if way == "f" else -1; out.append(box(a, b, c, d, z, z + s * thick, mat, .0015, "x" if grain == "along" else "y")); Q = lambda u, y, k: (u, y, z + s * (thick + k))
    else: s = 1 if way == "r" else -1; out.append(box(z, z + s * thick, c, d, a, b, mat, .0015, "z" if grain == "along" else "y")); Q = lambda u, y, k: (z + s * (thick + k), y, u)
    if knob:
        u, y = knob; turn = {"f": (90, 0, 0), "b": (-90, 0, 0), "r": (0, 0, -90), "l": (0, 0, 90)}[way]
        out.append(lathe([(.005, 0), (.005, .010), (.007, .014), (.0125, .019), (.0135, .024), (.010, .029), (0, .030)], Q(u, y, 0), "brass", 20, turn=turn))
    if bar: u0, u1, y = bar; out += [tube([Q(u0, y, .022), Q(u1, y, .022)], .0045, "black", 10)] + [tube([Q(u, y, 0), Q(u, y, .022)], .004, "black", 8) for u in (u0 + .012, u1 - .012)]
    return out


# ---- cloth

def drape(name, x0, x1, z0, z1, y, nx, nz, solids, mat, frames=70, thick=.012, stiff=8, fold=0, slip=5, uv=(1, 1), shrink=0, tuck=3):
    """A cloth let fall on whatever is under it, tucked in along the side towards the window."""
    for q in solids:
        if "c" not in q.modifiers: m = q.modifiers.new("c", "COLLISION"); q.collision.thickness_outer = .006; q.collision.cloth_friction = slip * 5
    v = [(x0 + (x1 - x0) * i / nx, y + .010 * math.sin(i * .7) * math.sin(j * .5) + fold * math.sin(j * .35 + i * .12), z0 + (z1 - z0) * j / nz) for i in range(nx + 1) for j in range(nz + 1)]
    f = [(i * (nz + 1) + j, i * (nz + 1) + j + 1, (i + 1) * (nz + 1) + j + 1, (i + 1) * (nz + 1) + j) for i in range(nx) for j in range(nz)]
    o = add(name, v, f, mat, [((x - x0) / uv[0], (z - z0) / uv[1]) for x, _, z in v]); c = o.modifiers.new("cloth", "CLOTH"); s = c.settings
    s.quality = 8; s.mass = .35; s.tension_stiffness = s.compression_stiffness = 25; s.shear_stiffness = 12; s.bending_stiffness = stiff; s.air_damping = 1.5; s.shrink_min = shrink
    g = o.vertex_groups.new(name="tuck"); g.add([i * (nz + 1) + nz - j for i in range(nx + 1) for j in range(tuck)], 1, "REPLACE"); s.vertex_group_mass = "tuck"
    c.collision_settings.distance_min = .006; c.collision_settings.collision_quality = 4; c.collision_settings.use_self_collision = True; c.collision_settings.self_distance_min = .006
    return settle(o, frames, thick)


def settle(o, frames, thick=0, fine=1):
    s = bpy.context.scene; s.frame_start = 1; s.frame_end = frames
    for m in o.modifiers:
        if m.type == "CLOTH": m.point_cache.frame_start = 1; m.point_cache.frame_end = frames
    for i in range(1, frames + 1): s.frame_set(i)
    d = bpy.context.evaluated_depsgraph_get(); me = bpy.data.meshes.new_from_object(o.evaluated_get(d)); o.modifiers.clear(); o.data = me
    if thick: m = o.modifiers.new("s", "SOLIDIFY"); m.thickness = thick; m.offset = 1
    if fine: m = o.modifiers.new("f", "SUBSURF"); m.levels = m.render_levels = fine
    d = bpy.context.evaluated_depsgraph_get(); o.data = bpy.data.meshes.new_from_object(o.evaluated_get(d)); o.modifiers.clear(); o.data.polygons.foreach_set("use_smooth", [True] * len(o.data.polygons)); return o


def pillow(w, h, mat, puff=6, n=26, uv=(1, 1), frames=36):
    """Two sheets sewn round the edge and blown up; lies flat about 0 with its front up."""
    v, f, t = [], [], []; at = {}
    for s in (1, -1):
        for i in range(n + 1):
            for j in range(n + 1):
                edge = i in (0, n) or j in (0, n)
                if edge and s < 0: at[s, i, j] = at[1, i, j]; continue
                x, z = (i / n - .5) * w, (j / n - .5) * h; at[s, i, j] = len(v); v.append((x, 0 if edge else s * .012, z)); t.append(((x + w / 2) / uv[0], (z + h / 2) / uv[1]))
        for i in range(n):
            for j in range(n): q = (at[s, i, j], at[s, i, j + 1], at[s, i + 1, j + 1], at[s, i + 1, j]); f.append(q if s > 0 else q[::-1])
    o = add("pillow", v, f, mat, t); c = o.modifiers.new("cloth", "CLOTH"); s = c.settings; s.quality = 6; s.mass = .25; s.tension_stiffness = s.compression_stiffness = 14; s.bending_stiffness = .6; s.use_pressure = True; s.uniform_pressure_force = puff
    s.effector_weights.gravity = 0; s.air_damping = 4; return settle(o, frames)


def garment(at, width, long, mat, sleeves=0, seed=0, deep=.045):
    """A shirt or a coat on its hanger: shoulders, folds that grow towards the hem. Hangs from the rail at `at`, its shoulders along x."""
    r = random.Random(seed); n, m = 72, 26; x, y, z = at; ph = [r.uniform(0, 6.28) for _ in range(4)]; loops, uv = [], []
    for j in range(m + 1):
        t = j / m; half = width / 2 * min(1, .20 + 1.9 * t ** .55 if t < .16 else 1) * (1 + .05 * t); drop = .10 + t * long; loop = []
        for k in range(n):
            a = 2 * math.pi * k / n; c, s = math.cos(a), math.sin(a); f = t * (.35 + .65 * t)
            d = deep * (.35 + .65 * min(1, t * 4)) * (1 + .5 * f * math.sin(5 * a + ph[0]) + .55 * f * math.sin(9 * a + ph[1] + t * 1.5)); sag = .055 * abs(c) ** 1.4 * max(0, 1 - t * 1.4)
            loop.append((x + half * math.copysign(abs(c) ** .75, c) + .010 * f * math.sin(7 * a + ph[2]), y - drop - sag, z + d * math.copysign(abs(s) ** .85, s)))
        loops.append(loop)
    out = [loft(loops, mat, (True, False))]
    if sleeves:
        for s in (-1, 1): X = x + s * width / 2; out.append(tube(curve([(X - s * .05, y - .17, z), (X + s * .015, y - .28, z + .01), (X + s * .012, y - .28 - sleeves * .5, z + r.uniform(-.01, .02)), (X - s * .005, y - .20 - sleeves, z + r.uniform(-.01, .03))], 6), [.030, .036, .040, .042, .043, .043] + [.042] * 6 + [.037] * 7, mat, 14))
    out.append(tube(curve([(x, y - .125, z), (x, y - .05, z), (x + .012, y - .022, z), (x + .022, y + .004, z), (x, y + .021, z), (x - .021, y + .004, z)], 6), .0018, "steel_plain", 6)); return out


def books(x0, x1, y, z, deep, axis="x", way=1, seed=0, high=(.17, .25), lean=True):
    """A row of books standing with their backs towards `way`, along x or z."""
    r = random.Random(seed); u = x0; out = []; cols = ["book0", "book1", "book2", "book3", "book4", "book5"]
    while u < x1 - .012:
        w = r.uniform(.012, .038); h = r.uniform(*high); d = r.uniform(.72, 1) * deep; c = r.choice(cols)
        if u + w > x1: break
        def b(a0, a1, y0, y1, k0, k1, mat, rr): out.append(box(a0, a1, y0, y1, z + way * k0, z + way * k1, mat, rr) if axis == "x" else box(z + way * k0, z + way * k1, y0, y1, a0, a1, mat, rr))
        b(u, u + w, y, y + h, -.003, 0, c, .0012); b(u, u + .0022, y, y + h, -d, -.002, c, .0006); b(u + w - .0022, u + w, y, y + h, -d, -.002, c, .0006); b(u + .0022, u + w - .0022, y + .003, y + h - .003, -d + .003, -.003, "pages", 0)
        if r.random() < .6: b(u + .0015, u + w - .0015, y + h * .78, y + h * .84, -.002, .0004, r.choice(["pages", "book3", "brass"]), 0)
        u += w + .0008
    return out
