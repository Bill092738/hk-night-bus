"""From the scene of build_room.py to what the game draws: flat_lane.glb, its lightmap and what its shiny things reflect.

Everything built here gets a place in one lightmap; borrowed models, whose triangles are smaller than its dots, carry their light in
their corners. room_light.jpg holds logarithms: twelve steps of doubling from 1/256 to 16. room_seen.png holds four views all round,
one above the other, each sharp and at four degrees of roughness; rgb times alpha is the square root of the light by TOP."""
import json, math, random, struct, sys, time
import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from room_kit import P

SIZE, TOP, LEVELS = 4096, 24.0, (.2, .4, .65, 1.0)
PROBES = ((.30, 1.40, -.95), (-.20, 1.45, -2.65), (-.15, 1.40, -4.45), (1.06, 1.40, -4.30))
# Where eyes can be, for finding out what is never seen: x, z.
STAND = (((-1.2, 1.35), (-1.42, -.64)), ((.28, 1.45), (-3.30, -1.45)), ((-.62, .30), (-3.30, -2.05)), ((-.68, .32), (-5.40, -3.40)), ((.72, 1.45), (-4.75, -3.55)))
T0 = time.time(); say = lambda *a: print("BAKE", round(time.time() - T0), *a, flush=True)


def join(objects, name):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objects: o.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]; bpy.ops.object.join(); o = bpy.context.view_layer.objects.active; o.name = o.data.name = name
    for l in [l for l in o.data.uv_layers if l.name != "UVMap"]: o.data.uv_layers.remove(l)
    return o


def unseen(o, others):
    """Which faces no eye in the room can see."""
    r = random.Random(3); d = [(q, bpy.context.evaluated_depsgraph_get()) for q in [o, *others]]; v, f = [], []
    for q, _ in d: n = len(v); v += [x.co.copy() for x in q.data.vertices]; f += [[n + i for i in p.vertices] for p in q.data.polygons]
    tree = BVHTree.FromPolygons(v, f); eyes = [[Vector(P((r.uniform(*x), r.choice((.95, 1.35, 1.62, 1.62, 1.95)), r.uniform(*z)))) for _ in range(26)] for x, z in STAND]; out = np.zeros(len(o.data.polygons), bool); last = []
    for p in o.data.polygons:
        c = p.center; spots = [c]
        if p.area > .004: spots += [c.lerp(o.data.vertices[i].co, .8) for i in p.vertices]
        if p.area > .3: spots += [a.lerp(b, .5) for a in spots[1:] for b in spots[1:]]
        near = sorted(range(len(eyes)), key=lambda i: (eyes[i][0] - c).length_squared); seen = False
        for e in last + [e for i in near for e in eyes[i]]:
            for s in spots:
                w = s - e; l = w.length; hit = tree.ray_cast(e, w / l, l + .01)
                if hit[0] is None or hit[3] > l - .0015: seen = True; break
            if seen: last = [e] + last[:2]; break
        out[p.index] = not seen
    return out


def chart(o):
    me = o.data; me.uv_layers.new(name="Light"); me.uv_layers.active = me.uv_layers["Light"]; bpy.context.view_layer.objects.active = o; bpy.ops.object.select_all(action="DESELECT"); o.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT"); bpy.ops.uv.smart_project(angle_limit=math.radians(62), island_margin=0, area_weight=.2, correct_aspect=False, scale_to_bounds=False); say("projected")
    bpy.ops.uv.select_all(action="SELECT"); bpy.ops.uv.average_islands_scale(); bpy.ops.uv.pack_islands(margin_method="FRACTION", margin=4.0 / SIZE, rotate=True, rotate_method="CARDINAL", shape_method="AABB"); bpy.ops.object.mode_set(mode="OBJECT"); say("packed")
    a = np.zeros(len(me.loops) * 2, np.float32); me.uv_layers["Light"].data.foreach_get("uv", a); a = a.reshape(-1, 2); area = 0
    me.calc_loop_triangles(); t = np.zeros(len(me.loop_triangles) * 3, int); me.loop_triangles.foreach_get("loops", t); q = a[t.reshape(-1, 3)]; e, g = q[:, 1] - q[:, 0], q[:, 2] - q[:, 0]; area = np.abs(e[:, 0] * g[:, 1] - e[:, 1] * g[:, 0]).sum() / 2; real = sum(p.area for p in me.polygons)
    say("chart", f"{area:.2f} of the sheet used, {real:.0f} m2, {SIZE * math.sqrt(area / real):.0f} dots to the metre")


def light(built, props, samples):
    s = bpy.context.scene; b = s.render.bake; b.use_pass_direct = b.use_pass_indirect = True; b.use_pass_color = False; b.margin = 5; b.margin_type = "EXTEND"; s.cycles.use_denoising = False; s.cycles.samples = samples; s.cycles.use_adaptive_sampling = False
    image = bpy.data.images.new("bake", SIZE, SIZE, float_buffer=True, alpha=True); image.colorspace_settings.name = "Non-Color"
    for m in bpy.data.materials:                             # the relief is the game's business
        if m.node_tree and (v := m.node_tree.nodes.get("relief")):
            for l in list(v.outputs[0].links): m.node_tree.links.remove(l)
        # What falls on metal has to be known too; only then can the game say how much it mirrors in a dark corner.
        if m.node_tree and (q := m.node_tree.nodes.get("Principled BSDF")): q.inputs["Metallic"].default_value = 0
        if m.node_tree: n = m.node_tree.nodes.new("ShaderNodeTexImage"); n.image = image; n.select = True; m.node_tree.nodes.active = n
    built.data.uv_layers.active = built.data.uv_layers["Light"]; built.data.uv_layers["UVMap"].active_render = True
    # The nodes read "UVMap" by themselves, as it is the one marked for drawing.
    bpy.ops.object.select_all(action="DESELECT"); built.select_set(True); bpy.context.view_layer.objects.active = built; b.target = "IMAGE_TEXTURES"; bpy.ops.object.bake(type="DIFFUSE")
    px = np.empty(SIZE * SIZE * 4, np.float32); image.pixels.foreach_get(px); px = px.reshape(SIZE, SIZE, 4)[::-1, :, :3].copy(); say("lightmap", float(px.mean()), float(np.percentile(px, 99.9)))
    a = props.data.color_attributes.new("light", "FLOAT_COLOR", "POINT"); props.data.color_attributes.active_color = a; bpy.ops.object.select_all(action="DESELECT"); props.select_set(True); bpy.context.view_layer.objects.active = props; b.target = "VERTEX_COLORS"; s.cycles.samples = samples * 2; bpy.ops.object.bake(type="DIFFUSE")
    c = np.zeros(len(props.data.vertices) * 4, np.float32); a.data.foreach_get("color", c); c = c.reshape(-1, 4)[:, :3]; say("corners", float(c.mean())); return px, smooth(props, c)


def smooth(o, c):
    """Corners are few samples each: lend each a little of its neighbours."""
    e = np.zeros(len(o.data.edges) * 2, int); o.data.edges.foreach_get("vertices", e); e = e.reshape(-1, 2)
    for _ in range(2):
        s, n = c.copy() * 2, np.full(len(c), 2.0); np.add.at(s, e[:, 0], c[e[:, 1]]); np.add.at(s, e[:, 1], c[e[:, 0]]); np.add.at(n, e[:, 0], 1); np.add.at(n, e[:, 1], 1); c = (s / n[:, None]).astype(np.float32)
    return c


def mesh_of(o, corner_light=None):
    """Triangles by material: name -> corners and their order, as glTF counts."""
    me = o.data; me.calc_loop_triangles(); n = len(me.loop_triangles); L = np.zeros(n * 3, int); M = np.zeros(n, int); me.loop_triangles.foreach_get("loops", L); me.loop_triangles.foreach_get("material_index", M); L = L.reshape(-1, 3)
    vi = np.zeros(len(me.loops), int); me.loops.foreach_get("vertex_index", vi); co = np.zeros(len(me.vertices) * 3, np.float32); me.vertices.foreach_get("co", co); co = co.reshape(-1, 3); nn = np.zeros(len(me.loops) * 3, np.float32); me.corner_normals.foreach_get("vector", nn); nn = nn.reshape(-1, 3)
    def uv(name): a = np.zeros(len(me.loops) * 2, np.float32); me.uv_layers[name].data.foreach_get("uv", a); a = a.reshape(-1, 2); return np.stack([a[:, 0], 1 - a[:, 1]], 1)
    room = lambda a: np.stack([a[:, 0], a[:, 2], -a[:, 1]], 1); u0 = uv("UVMap"); u1 = uv("Light") if corner_light is None else np.full_like(u0, -1); out = {}
    for m in np.unique(M):
        l = L[M == m].ravel(); rows = np.concatenate([room(co)[vi[l]], room(nn)[l], u0[l], u1[l], corner_light[vi[l]] if corner_light is not None else np.zeros((len(l), 3), np.float32)], 1).astype(np.float32)
        key = np.round(rows * np.array([1e5] * 3 + [200] * 3 + [2e4] * 2 + [65536] * 2 + [1e3] * 3)).astype(np.int64); _, first, back = np.unique(key, axis=0, return_index=True, return_inverse=True); back = back.ravel()
        # Corners in the order in which triangles ask for them.
        order = np.full(len(first), -1); seen, pos = np.unique(back, return_index=True); rank = np.argsort(np.argsort(pos)); out[me.materials[m].name] = (rows[first[np.argsort(pos)]], rank[back].astype(np.uint32))
    return out


def write_glb(parts, file, materials):
    blob, views, access, prims, mats = bytearray(), [], [], [], []
    def put(a, kind, comp, target, bounds=False):
        views.append({"buffer": 0, "byteOffset": len(blob), "byteLength": a.nbytes, "target": target}); blob.extend(a.tobytes()); blob.extend(b"\0" * (-len(blob) % 4)); e = {"bufferView": len(views) - 1, "componentType": comp, "count": len(a), "type": kind}
        if bounds: e["min"], e["max"] = a.min(0).tolist(), a.max(0).tolist()
        access.append(e); return len(access) - 1
    for name, (v, i) in parts:
        n = v[:, 3:6] / np.maximum(np.linalg.norm(v[:, 3:6], axis=1, keepdims=True), 1e-6); at = {"POSITION": put(v[:, :3].copy(), "VEC3", 5126, 34962, True), "NORMAL": put(n.astype(np.float32), "VEC3", 5126, 34962), "TEXCOORD_0": put(v[:, 6:8].copy(), "VEC2", 5126, 34962), "TEXCOORD_1": put(v[:, 8:10].copy(), "VEC2", 5126, 34962)}
        if v[0, 8] < 0: at["COLOR_0"] = put(np.clip(np.sqrt(v[:, 10:13] / 16) * 65535 + .5, 0, 65535).astype(np.uint16).repeat([1, 1, 2], 1), "VEC4", 5123, 34962); access[-1]["normalized"] = True
        pic, tint, _, rough, metal, relief, glow = (*materials[name], 0)[:7]; mats.append({"name": "rm_" + name, "pbrMetallicRoughness": {"baseColorFactor": [*[min(1, t) for t in tint], 1], "metallicFactor": metal, "roughnessFactor": min(1, rough)}, "extras": {"picture": pic, "tint": tint, "rough": rough, "metal": metal, "relief": relief, "glow": room_shown(name, glow)}})
        prims.append({"attributes": at, "indices": put(i, "SCALAR", 5125, 34963), "material": len(mats) - 1})
    doc = json.dumps({"asset": {"version": "2.0", "generator": "room_bake.py"}, "scene": 0, "scenes": [{"nodes": [0]}], "nodes": [{"mesh": 0, "name": "room"}], "meshes": [{"primitives": prims}], "materials": mats, "accessors": access, "bufferViews": views, "buffers": [{"byteLength": len(blob)}]}, separators=(",", ":")).encode(); doc += b" " * (-len(doc) % 4)
    file.write_bytes(struct.pack("<III", 0x46546C67, 2, 28 + len(doc) + len(blob)) + struct.pack("<II", len(doc), 0x4E4F534A) + doc + struct.pack("<II", len(blob), 0x004E4942) + bytes(blob)); say("glb", len(blob) >> 20, "MB")


def room_shown(name, glow):
    """How bright a lamp itself is drawn: less than it is, or there would be nothing to see of it."""
    return {"paper": 1.0, "led": 3.0, "down": 2.4, "bathlamp": 2.4}.get(name, glow)


def views(samples):
    """What can be seen all round from four places."""
    s = bpy.context.scene; s.cycles.samples = samples; s.cycles.use_denoising = True; s.render.resolution_x, s.render.resolution_y = 1024, 512; s.render.image_settings.file_format = "OPEN_EXR"; s.render.image_settings.color_mode = "RGB"; s.render.image_settings.color_depth = "32"; s.view_settings.view_transform = "Raw"
    c = bpy.data.cameras.new("all round"); c.type = "PANO"; c.panorama_type = "EQUIRECTANGULAR"; o = bpy.data.objects.new("all round", c); bpy.context.collection.objects.link(o); s.camera = o; o.rotation_euler = (math.radians(90), 0, 0); out = []       # looks along -z of the room
    for i, p in enumerate(PROBES):
        o.location = P(p); f = f"{bpy.app.tempdir}/seen{i}.exr"; s.render.filepath = f; bpy.ops.render.render(write_still=True); im = bpy.data.images.load(f, check_existing=False); im.colorspace_settings.name = "Non-Color"; a = np.empty(1024 * 512 * 4, np.float32); im.pixels.foreach_get(a); out.append(np.maximum(a.reshape(512, 1024, 4)[::-1, :, :3], 0)); say("view", i, float(out[-1].mean()))
    return out


def rougher(a, rough, w=256, h=128):
    """The same as a surface of this roughness mirrors it: GGX, its lobe about the mirrored direction."""
    a = np.minimum(a, 7).reshape(h, 512 // h, w, 1024 // w, 3).mean((1, 3)); y, x = np.mgrid[0:h, 0:w]; t, p = (y + .5) / h * np.pi, ((x + .5) / w - .5) * 2 * np.pi; d = np.stack([np.sin(t) * np.sin(p), np.cos(t), -np.sin(t) * np.cos(p)], -1).reshape(-1, 3).astype(np.float32); area = np.sin(t).reshape(-1).astype(np.float32); src = a.reshape(-1, 3).astype(np.float32); al = rough ** 2; e = d
    if rough > .3:                                          # broad lobes need fewer directions to look from
        a = a.reshape(h // 4, 4, w // 4, 4, 3).mean((1, 3)); y, x = np.mgrid[0:h // 4, 0:w // 4]; t, p = (y + .5) / (h // 4) * np.pi, ((x + .5) / (w // 4) - .5) * 2 * np.pi; e = np.stack([np.sin(t) * np.sin(p), np.cos(t), -np.sin(t) * np.cos(p)], -1).reshape(-1, 3).astype(np.float32); area = np.sin(t).reshape(-1).astype(np.float32); src = a.reshape(-1, 3).astype(np.float32)
    out = np.zeros_like(d)
    for i in range(0, len(d), 1024):
        c = d[i:i + 1024] @ e.T; nh = np.sqrt(np.clip((1 + c) / 2, 0, 1)); g = al * al / (nh * nh * (al * al - 1) + 1) ** 2 * np.clip(c, 0, 1) * area; out[i:i + 1024] = g @ src / g.sum(1, keepdims=True)
    return out.reshape(h, w, 3)


def save_seen(seen, tex):
    rows = []
    for a in seen: rows += [np.minimum(a, TOP), np.concatenate([rougher(a, r) for r in LEVELS], 1)]
    s = np.sqrt(np.concatenate(rows, 0) / TOP); m = np.maximum(np.ceil(s.max(2, keepdims=True) * 255) / 255, 1 / 255); picture(np.concatenate([s / m, m], 2), tex / "room_seen.png", "PNG", "RGBA"); say("seen", s.shape)


def picture(a, file, kind, mode):
    h, w, n = a.shape; im = bpy.data.images.new("out", w, h, alpha=n == 4, float_buffer=False); im.colorspace_settings.name = "Non-Color"; im.alpha_mode = "CHANNEL_PACKED"; full = a if n == 4 else np.concatenate([a, np.ones((h, w, 1))], 2); im.pixels.foreach_set(full[::-1].astype(np.float32).ravel())
    im.file_format = kind; im.filepath_raw = str(file); im.save(quality=95) if kind == "JPEG" else im.save()


def mend(a):
    """Where a wall meets another, the outermost dots of its chart may lie in the dark beyond. They take after their neighbours."""
    l = a @ np.array((.3, .59, .11), np.float32); out = a.copy(); step = 512
    for y in range(0, SIZE, step):
        lo, hi = max(0, y - 2), min(SIZE, y + step + 2); q = l[lo:hi]; near = np.stack([np.roll(np.roll(q, i, 0), j, 1) for i in (-2, -1, 0, 1, 2) for j in (-2, -1, 0, 1, 2)]); order = np.argpartition(near, 15, 0)[15]; want = np.take_along_axis(near, order[None], 0)[0]; bad = q < want * .72
        fix = np.stack([np.roll(np.roll(a[lo:hi], i, 0), j, 1) for i in (-2, -1, 0, 1, 2) for j in (-2, -1, 0, 1, 2)]); got = np.take_along_axis(fix, order[None, ..., None], 0)[0]; new = np.where(bad[..., None], got, a[lo:hi]); out[y:min(SIZE, y + step)] = new[y - lo:y - lo + min(step, SIZE - y)]
    return out


def even(a):
    """Small pieces keep some grain after denoising: each dot goes with those near it that are nearly as bright, so shadows stay sharp."""
    g = np.log2(np.maximum(a, 2 ** -9)).astype(np.float32); step = 512; R = 3
    for _ in range(2):
        l = g.mean(2); out = np.empty_like(g)
        for y in range(0, SIZE, step):
            lo, hi = max(0, y - R), min(SIZE, y + step + R); q, k = g[lo:hi], l[lo:hi]; total = np.zeros_like(q); weight = np.zeros_like(k)
            for i in range(-R, R + 1):
                for j in range(-R, R + 1):
                    if i * i + j * j > R * R + 1: continue
                    n = np.roll(np.roll(k, i, 0), j, 1); w = np.exp(-((n - k) / .30) ** 2 - (i * i + j * j) / 9); total += np.roll(np.roll(q, i, 0), j, 1) * w[..., None]; weight += w
            out[y:min(SIZE, y + step)] = (total / weight[..., None])[y - lo:y - lo + min(step, SIZE - y)]
        g = out
    return 2 ** g


def run(room, samples):
    import cabin
    s = bpy.context.scene; room.graphics_card(s, samples); all_ = [o for o in bpy.data.objects if o.type == "MESH"]; shut, props, built = ([o for o in all_ if o["group"] == g] for g in ("shut", "props", "built")); props, built = join(props, "props"), join(built, "built"); say("joined", len(built.data.polygons), len(props.data.polygons))
    built.data.set_sharp_from_angle(angle=math.radians(38)); m = built.modifiers.new("w", "WEIGHTED_NORMAL"); m.keep_sharp = True; m.weight = 60; bpy.context.view_layer.objects.active = built; bpy.ops.object.select_all(action="DESELECT"); built.select_set(True); bpy.ops.object.modifier_apply(modifier="w")
    gone = unseen(built, [props, *shut]); say("never seen", int(gone.sum()), "of", len(gone)); built.data.polygons.foreach_set("select", gone); bpy.context.tool_settings.mesh_select_mode = (False, False, True); bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.separate(type="SELECTED"); bpy.ops.object.mode_set(mode="OBJECT")
    built = next(o for o in bpy.context.selected_objects if o.name == "built"); chart(built)
    seen = views(256); lit, corners = light(built, props, samples); parts = sorted({**{("a", n): v for n, v in mesh_of(built).items()}, **{("b", n): v for n, v in mesh_of(props, corners).items()}}.items()); parts = [(n, v) for (_, n), v in parts]; tris = sum(len(i) for _, (_, i) in parts) // 3
    write_glb(parts, room.ROOT / "assets/modules/flat_lane.glb", room.MATERIALS); (room.ROOT / "assets/modules/flat_lane.json").write_text(json.dumps({"id": "flat_lane", "size": [3.13, 2.86, 6.52], "triangles": tris, "type": "shop", "tags": ["interior"], "tier": "R", "faces": ["front"], "weight": 1.0}, indent=2) + "\n"); print("MODULE flat_lane:", tris, "tris")
    save_seen(seen, room.TEX); cabin.SIZE = SIZE; clean = cabin.denoise({"tubes": lit})["tubes"]; bpy.context.scene.view_settings.view_transform = "Standard"
    clean = even(mend(clean)); r = np.random.default_rng(1); a = (np.log2(np.clip(clean, 2 ** -8, 16)) + 8) / 12 + (r.random(clean.shape) - .5) / 255; picture(np.clip(a, 0, 1), room.TEX / "room_light.jpg", "JPEG", "RGB"); say("done")
