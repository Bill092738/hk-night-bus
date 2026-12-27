"""Things to carry in the bag, looked at from close by. Lengths here are centimetres; the front faces the viewer (-y).
The music player is our own design in the manner of 2005: ivory front, colour screen, a square pad with an orange key.
The board is what an inspector counts passengers on. The keys are the common kind for a cylinder lock, brass and nickel.
Run: blender -b --python-exit-code 1 --python blender/build_items.py -- assets/modules"""
import json, math, pathlib, sys
import bmesh, bpy
from mathutils import Matrix, Vector
OUT = pathlib.Path(sys.argv[sys.argv.index("--") + 1])
# name -> colour. How each one shines is in Renderer.Bag.cs; item_sheet and item_lcd take theirs from item_player.png.
COLOURS = {"item_white": (.78, .775, .75), "item_steel": (.62, .62, .64), "item_grey": (.46, .46, .465), "item_dark": (.012, .012, .015), "item_cord": (.70, .695, .67), "item_foam": (.045, .045, .05),
           "item_gold": (.72, .52, .20), "item_orange": (.80, .20, .03), "item_sheet": (1, 1, 1), "item_lcd": (1, 1, 1), "item_page": (1, 1, 1), "item_metal": (1, 1, 1), "item_paper": (.72, .68, .56), "item_blue": (.02, .05, .26), "item_foil": (.74, .75, .77)}


def start():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for n, c in COLOURS.items():
        m = bpy.data.materials.new(n); m.use_nodes = True; m.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (*c, 1)


def add(bm, mat, smooth=40, uv=None):
    """smooth: edges sharper than this many degrees stay sharp. uv: from a point to its place in the sheet."""
    me = bpy.data.meshes.new(mat); layer = bm.loops.layers.uv.verify()
    if uv:
        for f in bm.faces:
            for l in f.loops: l[layer].uv = uv(l.vert.co)
    for f in bm.faces: f.smooth = True
    for e in bm.edges: e.smooth = len(e.link_faces) == 2 and e.calc_face_angle(0) < math.radians(smooth)
    bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(mat, me); me.materials.append(bpy.data.materials[mat]); bpy.context.collection.objects.link(o)
    return o


def outline(w, h, r, n=10):
    p = []
    for cx, cz, a0 in ((w / 2 - r, h / 2 - r, 0), (-w / 2 + r, h / 2 - r, 90), (-w / 2 + r, -h / 2 + r, 180), (w / 2 - r, -h / 2 + r, 270)):
        for i in range(n + 1): a = math.radians(a0 + 90 * i / n); p.append((cx + r * math.cos(a), cz + r * math.sin(a)))
    return p


def loft(w, h, r, rings, at=(0, 0, 0), caps=(True, True), n=10):
    """A slab with round corners. rings: (how far in, depth y), front to back."""
    bm = bmesh.new(); loops = []
    for inset, y in rings:
        loops.append([bm.verts.new((at[0] + x, at[1] + y, at[2] + z)) for x, z in outline(w - 2 * inset, h - 2 * inset, max(.02, r - inset), n)])
    for a, b in zip(loops, loops[1:]):
        for i in range(len(a)): j = (i + 1) % len(a); bm.faces.new((a[i], b[i], b[j], a[j]))
    if caps[0]: bm.faces.new(loops[0])
    if caps[1]: bm.faces.new(loops[-1][::-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def disc(r0, r1, y0, y1, at, n=72, edge=.0):
    """A flat ring or disc in the front, with a rounded rim."""
    bm = bmesh.new(); prof = [(r1, y1), (r1, y0 + edge), (r1 - edge * .3, y0 + edge * .3), (r1 - edge, y0)] if edge else [(r1, y1), (r1, y0)]
    if r0 > 0: prof += [(r0, y0), (r0, y1)]
    loops = [[bm.verts.new((at[0] + r * math.cos(2 * math.pi * i / n), at[1] + y, at[2] + r * math.sin(2 * math.pi * i / n))) for i in range(n)] for r, y in prof]
    for a, b in zip(loops, loops[1:]):
        for i in range(n): j = (i + 1) % n; bm.faces.new((a[i], b[i], b[j], a[j]))
    if r0 <= 0: bm.faces.new(loops[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    if r0 <= 0 and sum(f.normal.y for f in bm.faces if len(f.verts) == n) > 0: bmesh.ops.reverse_faces(bm, faces=bm.faces)
    return bm


def turned(prof, at, axis=(0, 0, 1), n=32):
    """A body of rotation: (radius, along the axis), from one end to the other."""
    bm = bmesh.new(); q = Vector((0, 0, 1)).rotation_difference(Vector(axis).normalized()); loops = []
    for r, t in prof: loops.append([bm.verts.new(Vector(at) + q @ Vector((r * math.cos(2 * math.pi * i / n), r * math.sin(2 * math.pi * i / n), t))) for i in range(n)])
    for a, b in zip(loops, loops[1:]):
        for i in range(n): j = (i + 1) % n; bm.faces.new((a[i], a[j], b[j], b[i]))
    bm.faces.new(loops[0][::-1]); bm.faces.new(loops[-1]); bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def cord(points, r=.07, sides=10, step=.16, mat="item_cord"):
    """A round cord along a smooth line through the points."""
    P = [Vector(p) for p in points]; P = [2 * P[0] - P[1], *P, 2 * P[-1] - P[-2]]; line = []
    for i in range(1, len(P) - 2):
        a, b, c, d = P[i - 1:i + 3]; n = max(2, round((c - b).length / step))
        for k in range(n): t = k / n; line.append(.5 * ((2 * b) + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3))
    line.append(P[-2]); bm = bmesh.new(); loops = []; side = None
    for i, p in enumerate(line):
        t = (line[min(i + 1, len(line) - 1)] - line[max(i - 1, 0)]).normalized(); side = (side or t.orthogonal()); side = (side - t * side.dot(t)).normalized(); up = t.cross(side)
        loops.append([bm.verts.new(p + (side * math.cos(2 * math.pi * k / sides) + up * math.sin(2 * math.pi * k / sides)) * r) for k in range(sides)])
    for a, b in zip(loops, loops[1:]):
        for i in range(sides): j = (i + 1) % sides; bm.faces.new((a[i], a[j], b[j], b[i]))
    bm.faces.new(loops[0][::-1]); bm.faces.new(loops[-1]); bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return add(bm, mat)


def sheet(x0, x1, z0, z1, cell):
    """Points of the front to a cell of the sheet: left, top, right, bottom, in parts of it."""
    l, t, r, b = cell
    return lambda c: (l + (c.x - x0) / (x1 - x0) * (r - l), 1 - (b + (c.z - z0) / (z1 - z0) * (t - b)))


def earbud(at, out):
    """One earpiece: out is where the ear would be."""
    at, out = Vector(at), Vector(out).normalized(); base = at - out * .42
    add(turned([(.24, -.10), (.42, -.02), (.60, .12), (.74, .30), (.80, .46), (.80, .56), (.77, .62)], base, out, 40), "item_white")
    add(turned([(.77, .60), (.74, .66), (.68, .70), (.67, .70)], base, out, 40), "item_grey")
    add(turned([(.67, .69), (.62, .76), (.48, .84), (.28, .89), (.08, .905)], base, out, 40), "item_foam")
    stem = base + out * .12
    add(turned([(.17, -2.05), (.20, -2.0), (.21, -1.85), (.21, -.2), (.24, .05), (.22, .3)], stem, (0, 0, 1), 24), "item_white")
    add(turned([(.215, -1.62), (.222, -1.60), (.222, -1.50), (.215, -1.48)], stem, (0, 0, 1), 24), "item_grey")
    return stem + Vector((0, 0, -2.0))


def plug_and_cord(x, top):
    """The plug in the top of the player, the cord down its right side, the split and the two earpieces."""
    add(turned([(.30, .02), (.30, .06)], (x, 0, top), n=28), "item_gold")
    add(turned([(.26, .06), (.34, .10), (.36, .20), (.36, 1.05), (.33, 1.15), (.20, 1.22), (.17, 1.75), (.12, 1.80)], (x, 0, top), n=28), "item_cord")
    split = Vector((-3.75, -.75, -5.35))
    cord([(x, 0, top + 1.7), (x + .02, .02, top + 2.5), (x + .75, .10, top + 3.35), (x + 1.9, .10, top + 2.9), (4.35, .05, 4.4), (4.55, -.10, 1.4), (4.75, -.30, -1.8), (4.55, -.55, -4.4), (3.1, -.85, -6.25), (.6, -1.0, -6.95), (-2.0, -1.0, -6.6), (-3.45, -.85, -5.95), split])
    add(turned([(.12, -.42), (.17, -.38), (.18, .30), (.15, .36)], split, (.0, 0, 1), 20), "item_cord")
    a, b = earbud((-5.45, -.85, -.75), (-.30, -1, .12)), earbud((-4.55, -1.45, -2.75), (.42, -1, .05))
    cord([split + Vector((-.06, 0, .3)), split + Vector((-.45, .02, .75)), a + Vector((-.25, .05, -1.35)), a + Vector((-.02, 0, -.5)), a], .052, 8)
    cord([split + Vector((.06, -.02, .3)), split + Vector((.28, -.10, .62)), b + Vector((.30, 0, -.42)), b + Vector((.05, 0, -.16)), b], .052, 8)


def player():
    start(); W, H, D, R = 5.75, 9.7, 1.24, 1.25; f = -D / 2; top = H / 2; x = 1.35                  # f: y of the front
    # An ivory shell in front, a grey band all round, and a back of brushed metal.
    add(loft(W, H, R, [(.34, f), (.20, f + .02), (.09, f + .07), (.02, f + .17), (0, f + .30), (0, -.09)], caps=(True, False), n=14), "item_white", 40)
    add(loft(W, H, R, [(.0, -.09), (.05, -.08), (.05, .08), (.0, .09)], caps=(False, False), n=14), "item_grey", 30)
    add(loft(W, H, R, [(0, .09), (0, .25), (.03, .37), (.11, .50), (.25, .585), (.45, D / 2)], caps=(False, True), n=14), "item_steel", 60)
    sw, sh, sz = 4.36, 3.27, 2.28
    add(loft(sw + .42, sh + .42, .34, [(.0, f - .004), (.03, f - .014)], (0, 0, sz), n=8), "item_dark")
    bm = bmesh.new(); bm.faces.new([bm.verts.new((px, f - .018, pz)) for px, pz in ((-sw / 2, sz - sh / 2), (sw / 2, sz - sh / 2), (sw / 2, sz + sh / 2), (-sw / 2, sz + sh / 2))]); add(bm, "item_lcd", uv=sheet(-sw / 2, sw / 2, sz - sh / 2, sz + sh / 2, (0, 0, 1, .375)))
    # The pad gives way at its four sides; the key in the middle starts and stops.
    pz, pad = -2.12, 3.36
    add(loft(pad + .16, pad + .16, 1.02, [(0, f - .003), (.05, f - .006)], (0, 0, pz), n=10), "item_dark")
    add(loft(pad, pad, .94, [(.10, f - .075), (.03, f - .055), (0, f - .01), (0, f + .02)], (0, 0, pz), n=10), "item_sheet", 35, sheet(-pad / 2, pad / 2, pz - pad / 2, pz + pad / 2, (.0, .75, .25, 1.0)))
    add(loft(1.20, 1.20, .38, [(.09, f - .15), (.03, f - .13), (0, f - .08), (0, f)], (0, 0, pz), n=8), "item_orange", 35)
    # On top the switch that locks the keys, and an eye for a strap; the socket underneath.
    add(loft(1.10, .30, .145, [(0, 0), (.02, .03), (.02, .07)], n=8), "item_dark").matrix_world = Matrix.Translation((-.75, .0, top + .010)) @ Matrix.Rotation(-math.pi / 2, 4, "X")
    add(loft(.46, .24, .115, [(.03, 0), (0, .03), (0, .09)], n=8), "item_orange").matrix_world = Matrix.Translation((-.98, .0, top + .075)) @ Matrix.Rotation(-math.pi / 2, 4, "X")
    c = Vector((-W / 2 + .30, .0, top - .30)); cord([c + Vector((-.707 * .26 * math.sin(a) - .707 * .30 * math.cos(a), 0, -.707 * .26 * math.sin(a) + .707 * .30 * math.cos(a))) for a in [i * math.pi / 8 - math.pi / 2 for i in range(9)]], .055, 8, .06, "item_steel")
    add(loft(1.5, .34, .10, [(0, 0), (.02, .02), (.02, .05)], n=5), "item_dark").matrix_world = Matrix.Translation((0, 0, -top - .008)) @ Matrix.Rotation(math.pi / 2, 4, "X")
    plug_and_cord(x, top)
    export("item_player", (-.45, 0, .55))


def key(bow, cuts, cell, name):
    """A flat key for a cylinder lock, hanging from its hole at the origin. bow: how far its rim is from the middle at an angle."""
    mid, half, start_, tip = -.62, .40, -1.95, -5.0; out = []
    first = next(a for a in (math.radians(-90 + .25 * i) for i in range(360)) if bow(a) * math.cos(a) >= half + .10)
    n = 56; out += [(bow(a) * math.cos(a), mid + bow(a) * math.sin(a)) for a in (first + (math.pi - 2 * first) * i / n for i in range(n + 1))]
    out += [(-half - .10, start_), (-half, start_ - .06), (-half, tip + .30), (-half + .30, tip), (half - .34, tip), (half - .10, tip + .28)]
    # Five cuts, from the tip up; between them the edge comes back.
    z = tip + .52
    for d in cuts: out += [(half - d, z - .07), (half - d, z + .07), (half - max(.05, d - .22), z + .24)]; z += .44
    out += [(half, start_ - .22), (half, start_ - .06), (half + .10, start_)]
    c = bpy.data.curves.new(name, "CURVE"); c.dimensions = "2D"; c.fill_mode = "BOTH"; c.extrude, c.bevel_depth, c.bevel_resolution = .085, .028, 1
    for pts in (out, [(.30 * math.cos(-2 * math.pi * i / 28), .30 * math.sin(-2 * math.pi * i / 28)) for i in range(28)]):
        s = c.splines.new("POLY"); s.points.add(len(pts) - 1); s.use_cyclic_u = True
        for p, q in zip(s.points, pts): p.co = (*q, 0, 1)
    o = bpy.data.objects.new(name, c); bpy.context.collection.objects.link(o); bpy.context.view_layer.update()
    solid = bpy.data.objects.new(name, bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get()))); bpy.data.objects.remove(o); bpy.context.collection.objects.link(solid)
    bm = bmesh.new(); bm.from_mesh(solid.data); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=.002); bmesh.ops.recalc_face_normals(bm, faces=bm.faces); bm.to_mesh(solid.data); bm.free()
    # The milled grooves, one on each side, that make a key fit only its own kind of lock.
    for gx, wide, side in ((-.13, .15, 1), (.08, .11, -1)):
        g = bmesh.new(); bmesh.ops.create_cube(g, size=1, matrix=Matrix.Translation((gx, (tip + start_) / 2 - .35, side * .113)) @ Matrix.Diagonal((wide, start_ - tip + .3, .11, 1))); me = bpy.data.meshes.new("cut"); g.to_mesh(me); g.free(); cut = bpy.data.objects.new("cut", me); bpy.context.collection.objects.link(cut)
        m = solid.modifiers.new("cut", "BOOLEAN"); m.object = cut; m.operation = "DIFFERENCE"; m.solver = "EXACT"; bpy.context.view_layer.update()
        me = bpy.data.meshes.new_from_object(solid.evaluated_get(bpy.context.evaluated_depsgraph_get())); solid.modifiers.clear(); solid.data = me; bpy.data.objects.remove(cut)
    bm = bmesh.new(); bm.from_mesh(solid.data); bpy.data.objects.remove(solid)
    for old in list(bm.loops.layers.uv): bm.loops.layers.uv.remove(old)            # the curve brought one of its own
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
    bm.transform(Matrix.Rotation(math.pi / 2, 4, "X"))          # drawn lying down; now upright, its front to the viewer
    l, t, r, b = cell; o = add(bm, "item_metal", 28, lambda v: (l + (v.x + 1.4) / 2.8 * (r - l), 1 - (b + (v.z + 5.1) / 5.9 * (t - b))))
    return o


def keys():
    start(); turn = math.radians(47); high, big, wire = 2.95, 1.42, .075
    # A split ring: two turns of flat wire, seen from the side, or no key could lie flat towards the viewer.
    along, away = Vector((math.cos(turn), math.sin(turn), 0)), Vector((-math.sin(turn), math.cos(turn), 0)); n = 44
    cord([Vector((0, 0, high)) + (along * math.cos(a) + Vector((0, 0, 1)) * math.sin(a)) * big + away * (i / (2 * n) - .5) * .17 for i, a in ((i, .6 + 2 * math.pi * i / n) for i in range(2 * n - 1))], wire, 8, .3, "item_steel")
    round_ = lambda a: 1.14
    square = lambda a: 1.12 / (abs(math.cos(a)) ** 3.4 + abs(math.sin(a)) ** 3.4) ** (1 / 3.4)
    for k, (bow, cuts, cell, at, lean, twist) in enumerate(((round_, (.30, .16, .36, .22, .12), (0, 0, .5, 1), -.36, 21, 10), (square, (.18, .34, .12, .28, .32), (.5, 0, 1, 1), .36, -19, -12))):
        a = -math.pi / 2 + at / big; p = Vector((0, 0, high)) + (along * math.cos(a) + Vector((0, 0, 1)) * math.sin(a)) * big
        key(bow, cuts, cell, f"key{k}").matrix_world = Matrix.Translation(p - Vector((0, 0, .17))) @ Matrix.Rotation(math.radians(-lean), 4, "Y") @ Matrix.Rotation(math.radians(twist), 4, "Z")
    export("item_keys", (0, 0, .55))


def export(name, middle):
    """One mesh in metres, with the point it turns about at the origin."""
    obs = list(bpy.context.scene.objects); bpy.context.view_layer.update()
    for o in obs: o.data.transform(Matrix.Scale(.01, 4) @ Matrix.Translation(-Vector(middle)) @ o.matrix_world); o.matrix_world = Matrix(); o.select_set(True)
    bpy.context.view_layer.objects.active = obs[0]; bpy.ops.object.join(); o = bpy.context.object; o.name = o.data.name = name
    tris = sum(len(p.vertices) - 2 for p in o.data.polygons); size = [round(o.dimensions[i], 3) for i in (0, 2, 1)]
    assert tris < 30000, f"{name}: {tris} triangles"
    bpy.ops.export_scene.gltf(filepath=str(OUT / f"{name}.glb"), export_format="GLB", export_yup=True)
    (OUT / f"{name}.json").write_text(json.dumps({"id": name, "size": size, "triangles": tris, "type": "item", "tags": ["bag"], "tier": "A", "faces": ["all"], "weight": 1.0}, ensure_ascii=False, indent=2) + "\n")
    print(f"MODULE {name}: {tris} tris {size}")


def board():
    """What an inspector writes on: hardboard, a steel clip, a pad of forms with the lowest corner curling up, a pen on the edge."""
    start(); W, H = 23.4, 33.0; cell = lambda i: (i % 4 / 4 + .003, i // 4 / 2 + .003, (i % 4 + 1) / 4 - .003, (i // 4 + 1) / 2 - .003)
    add(loft(W, H, 1.1, [(.07, -.16), (0, -.09), (0, 0)], caps=(True, False)), "item_sheet", 30, sheet(-W / 2, W / 2, -H / 2, H / 2, cell(7)))
    add(loft(W, H, 1.1, [(0, 0), (0, .09), (.07, .16)], caps=(False, True)), "item_sheet", 30, sheet(W / 2, -W / 2, -H / 2, H / 2, cell(6)))
    pw, ph, pz = 21.0, 29.7, -.9
    for i in range(3): add(loft(pw, ph, .05, [(0, -.24 - .05 * i), (0, -.19 - .05 * i)], ((-.10, .12, .04)[i], 0, pz + (.06, -.08, .02)[i]), n=1), "item_paper", 30)
    # The page on top is a net, so that it can bend.
    nx, nz = 14, 20; bm = bmesh.new(); v = []
    for j in range(nz + 1):
        for i in range(nx + 1):
            u, t = i / nx, j / nz; c = max(0, u * .75 + (1 - t) - 1.28)
            v.append(bm.verts.new(((u - .5) * pw - 1.6 * c * c, -.355 - 5.2 * c ** 1.7 - .10 * math.sin(u * math.pi) * (1 - t) ** 2, pz + (t - .5) * ph + 1.4 * c * c)))
    n = nx + 1; layer = bm.loops.layers.uv.verify(); l, t, r, b = cell(0)
    for j in range(nz):
        for i in range(nx):
            q = [(i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)]; f = bm.faces.new([v[y * n + x] for x, y in q])
            for loop, (x, y) in zip(f.loops, q): loop[layer].uv = (l + x / nx * (r - l), 1 - (b + y / nz * (t - b)))
    add(bm, "item_page")
    # The clip: a plate, the spring's housing, and the lever one presses.
    z = H / 2 - 1.75
    add(loft(12.4, 2.5, .35, [(.05, -.62), (0, -.55), (0, -.16)], (0, 0, z), n=5), "item_steel", 35)
    add(turned([(.0, -5.0), (.52, -5.0), (.58, -4.9), (.58, 4.9), (.52, 5.0), (.0, 5.0)], (0, -.72, z + .1), (1, 0, 0), 28), "item_steel", 35)
    add(loft(8.6, 2.0, .9, [(.05, -.10), (0, -.04), (0, .06)], n=8), "item_steel", 35).matrix_world = Matrix.Translation((0, -1.25, z + 1.15)) @ Matrix.Rotation(math.radians(-28), 4, "X")
    for x in (-3.6, 3.6): add(disc(0, .34, -.70, -.6, (x, 0, z - .85), n=24, edge=.05), "item_steel", 40)
    # A ballpoint, held on the edge by its own clip.
    x, y = W / 2 + .42, -.10
    add(turned([(.05, -7.4), (.12, -7.1), (.34, -6.0), (.40, -5.6), (.40, 2.4)], (x, y, 4.5), n=28), "item_white", 35)
    add(turned([(.45, 2.2), (.47, 2.3), (.47, 6.6), (.40, 6.95), (.2, 7.05)], (x, y, 4.5), n=28), "item_blue", 35)
    add(loft(.42, 4.2, .2, [(.03, -.07), (0, -.03), (0, .05)], (x - .05, y - .62, 8.7), n=5), "item_blue", 35); add(loft(.42, .5, .1, [(0, -.6), (0, 0)], (x - .05, y, 10.7), n=3), "item_blue", 35)
    export("item_board", (0, 0, 0))



def burger():
    """Wrapped by somebody in a hurry: a flat ball of foil full of folds, its ends twisted under, and a band of paper round it."""
    start(); import random; from mathutils import noise
    r = random.Random(6); bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=6, radius=1); R, H = 5.3, 3.5
    folds = [(Vector((r.gauss(0, 1), r.gauss(0, 1), r.gauss(0, .7))).normalized(), r.uniform(.45, .98), r.uniform(.05, .13)) for _ in range(90)]
    for v in bm.verts:
        n = v.co.normalized(); a = math.atan2(n.y, n.x); flat = math.copysign(abs(n.z) ** .62, n.z); side = math.sqrt(max(0, 1 - flat * flat)) ** .8 if abs(flat) < 1 else 0; h = 0
        for w, d, k in folds: x = n.dot(w) - d; h += k * (max(0, 1 - abs(x) * 9) ** 1.5) * (1 if x > 0 else .6)
        h += .10 * noise.noise(n * 3.1) + .05 * noise.noise(n * 8); q = 1 + .10 * h - .012 * math.sin(26 * a) * (1 - abs(flat)); v.co = Vector((side * math.cos(a) * R * q, side * math.sin(a) * R * q, flat * H * (1 + .13 * h)))
    for v in bm.verts: v.co.z = max(v.co.z, -H * .93)
    add(bm, "item_foil", 24)
    n, w = 120, 2.3; bm = bmesh.new(); L = bm.loops.layers.uv.verify(); ring = []
    for i in range(n + 1): a = 2 * math.pi * i / n; x, z = R * 1.055 * math.copysign(abs(math.cos(a)) ** .72, math.cos(a)), H * 1.075 * math.copysign(abs(math.sin(a)) ** .72, math.sin(a)); ring.append([bm.verts.new((x, y, max(z, -H * .96))) for y in (-w / 2 - .1 * math.sin(5 * a), w / 2 + .1 * math.sin(4 * a))])
    for i in range(n):
        f = bm.faces.new((ring[i][0], ring[i + 1][0], ring[i + 1][1], ring[i][1]))
        for l, (u, t) in zip(f.loops, ((i / n, 0), ((i + 1) / n, 0), ((i + 1) / n, 1), (i / n, 1))): l[L].uv = (u, .5 + t * .5)
    add(bm, "item_sheet"); export("item_burger", (0, 0, 0))


player()
keys()
board()
burger()
