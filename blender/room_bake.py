"""From the scene of build_room.py to what the game draws: flat_lane.glb, flat_lane_door.glb, light by lamp and what shiny things reflect.

Everything built here gets a place in one lightmap; borrowed models and whatever moves, cut into small triangles, carry their light in
their corners. Light transport is linear, so every lamp is baked alone and the game adds them up as they are switched.

  room_light0.jpg   the lantern, in colour
  room_light1.jpg   kitchen, bedside and mood light, one channel each; their colours are in flat_lane.json
  room_light2.jpg   table lamp, bathroom, wardrobe
  room_light3.jpg   the night outside
All hold logarithms: twelve steps of doubling from 1/256 to 16. room_seenN.png holds, for lamp N, four views all round, one above
the other, each sharp and at four degrees of roughness; rgb times alpha is the square root of the light by TOP. room_landing.png
is a fifth, from the stairs, for the outside of the door."""
import json, math, random, struct, sys, time
import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree
from room_kit import P

SIZE, TOP, LEVELS = 4096, 24.0, (.2, .4, .65, 1.0)
GROUPS, NIGHT = 8, 7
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


def prepare():
    """Materials as baking wants them: smooth, not metal, and with somewhere to bake to."""
    image = bpy.data.images.new("bake", SIZE, SIZE, float_buffer=True, alpha=True); image.colorspace_settings.name = "Non-Color"
    for m in bpy.data.materials:                             # the relief is the game's business
        if m.node_tree and (v := m.node_tree.nodes.get("relief")):
            for l in list(v.outputs[0].links): m.node_tree.links.remove(l)
        # What falls on metal has to be known too; only then can the game say how much it mirrors in a dark corner.
        if m.node_tree and (q := m.node_tree.nodes.get("Principled BSDF")): q.inputs["Metallic"].default_value = 0
        if m.node_tree: n = m.node_tree.nodes.new("ShaderNodeTexImage"); n.image = image; n.select = True; m.node_tree.nodes.active = n
    return image


def only(room, group, stairs):
    """Light this lamp alone. LANDING: the stairs outside."""
    for n, g in room.LAMP_OF.items(): bpy.data.materials[n].node_tree.nodes["Principled BSDF"].inputs["Emission Strength"].default_value = room.MATERIALS[n][6] if g == group else 0
    bpy.data.objects["night"].hide_render = group != NIGHT
    for o in stairs: o.hide_render = group != 8


def stand(o, names, how):
    """Move pieces for the light alone. In the map the lid of the pan is away, or the bowl would be black when somebody lifts it; for their own
    corners drawers stand open and the lid hangs in the air, so that no side is dark which is seen later. Returns how to undo it."""
    me = o.data; piece = np.zeros(len(me.polygons), int); me.attributes["piece"].data.foreach_get("value", piece); co = np.zeros(len(me.vertices) * 3, np.float32); me.vertices.foreach_get("co", co); was = co.copy(); co = co.reshape(-1, 3)
    for n, d in how.items(): co[sorted({v for f in np.flatnonzero(piece == names.index(n)) for v in me.polygons[f].vertices})] += np.array(P(d), np.float32)
    me.vertices.foreach_set("co", co.ravel()); me.update(); return lambda: (me.vertices.foreach_set("co", was), me.update())


def light(built, corners_of, samples, image, before_map=None, before_corners=None):
    """What falls on the map, and on the corners of the other two."""
    s = bpy.context.scene; b = s.render.bake; b.use_pass_direct = b.use_pass_indirect = True; b.use_pass_color = False; b.margin = 5; b.margin_type = "EXTEND"; s.cycles.use_denoising = False; s.cycles.use_adaptive_sampling = False; px = None
    def bake(o, target): bpy.ops.object.select_all(action="DESELECT"); o.select_set(True); bpy.context.view_layer.objects.active = o; b.target = target; bpy.ops.object.bake(type="DIFFUSE")
    if built:
        undo = before_map() if before_map else None; s.cycles.samples = samples; built.data.uv_layers.active = built.data.uv_layers["Light"]; built.data.uv_layers["UVMap"].active_render = True; bake(built, "IMAGE_TEXTURES")
        px = np.empty(SIZE * SIZE * 4, np.float32); image.pixels.foreach_get(px); px = px.reshape(SIZE, SIZE, 4)[::-1, :, :3].copy()
        if undo: undo()
    undo = before_corners() if before_corners else None; out = []; s.cycles.samples = samples * 2
    for o in corners_of:
        a = o.data.color_attributes.get("light") or o.data.color_attributes.new("light", "FLOAT_COLOR", "POINT"); o.data.color_attributes.active_color = a; bake(o, "VERTEX_COLORS"); a = o.data.color_attributes["light"]
        c = np.zeros(len(o.data.vertices) * 4, np.float32); a.data.foreach_get("color", c); out.append(smooth(o, c.reshape(-1, 4)[:, :3]))
    if undo: undo()
    return px, out


def smooth(o, c):
    """Corners are few samples each: lend each a little of its neighbours."""
    e = np.zeros(len(o.data.edges) * 2, int); o.data.edges.foreach_get("vertices", e); e = e.reshape(-1, 2)
    for _ in range(2):
        s, n = c.copy() * 2, np.full(len(c), 2.0); np.add.at(s, e[:, 0], c[e[:, 1]]); np.add.at(s, e[:, 1], c[e[:, 0]]); np.add.at(n, e[:, 0], 1); np.add.at(n, e[:, 1], 1); c = (s / n[:, None]).astype(np.float32)
    return c


def mesh_of(o, corner_light=None, names=None):
    """Triangles by piece and material: (piece, name) -> corners and their order, as glTF counts. corner_light: eleven numbers for each corner."""
    me = o.data; me.calc_loop_triangles(); n = len(me.loop_triangles); L = np.zeros(n * 3, int); M = np.zeros(n, int); F = np.zeros(n, int); me.loop_triangles.foreach_get("loops", L); me.loop_triangles.foreach_get("material_index", M); me.loop_triangles.foreach_get("polygon_index", F); L = L.reshape(-1, 3); piece = np.zeros(len(me.polygons), int)
    if names: me.attributes["piece"].data.foreach_get("value", piece)
    vi = np.zeros(len(me.loops), int); me.loops.foreach_get("vertex_index", vi); co = np.zeros(len(me.vertices) * 3, np.float32); me.vertices.foreach_get("co", co); co = co.reshape(-1, 3); nn = np.zeros(len(me.loops) * 3, np.float32); me.corner_normals.foreach_get("vector", nn); nn = nn.reshape(-1, 3)
    def uv(name): a = np.zeros(len(me.loops) * 2, np.float32); me.uv_layers[name].data.foreach_get("uv", a); a = a.reshape(-1, 2); return np.stack([a[:, 0], 1 - a[:, 1]], 1)
    room = lambda a: np.stack([a[:, 0], a[:, 2], -a[:, 1]], 1); u0 = uv("UVMap"); u1 = uv("Light") if corner_light is None else np.full_like(u0, -1); out = {}; Q = piece[F]
    for p, m in {(int(a), int(b)) for a, b in zip(Q, M)}:
        l = L[(M == m) & (Q == p)].ravel(); parts = [room(co)[vi[l]], room(nn)[l], u0[l], u1[l]] + ([corner_light[vi[l]]] if corner_light is not None else []); rows = np.concatenate(parts, 1).astype(np.float32)
        key = np.round(rows * np.array([1e5] * 3 + [200] * 3 + [2e4] * 2 + [65536] * 2 + [1e3] * (rows.shape[1] - 10))).astype(np.int64); _, first, back = np.unique(key, axis=0, return_index=True, return_inverse=True); back = back.ravel()
        # Corners in the order in which triangles ask for them.
        _, pos = np.unique(back, return_index=True); rank = np.argsort(np.argsort(pos)); out[names[p] if names else "", me.materials[m].name] = (rows[first[np.argsort(pos)]], rank[back].astype(np.uint32))
    return out


def write_glb(parts, file, room):
    """One node for each piece that moves; what stands still is the piece without a name."""
    blob, views, access, mats, nodes, meshes = bytearray(), [], [], [], [], []
    def put(a, kind, comp, target, bounds=False):
        views.append({"buffer": 0, "byteOffset": len(blob), "byteLength": a.nbytes, "target": target}); blob.extend(a.tobytes()); blob.extend(b"\0" * (-len(blob) % 4)); e = {"bufferView": len(views) - 1, "componentType": comp, "count": len(a), "type": kind}
        if bounds: e["min"], e["max"] = a.min(0).tolist(), a.max(0).tolist()
        access.append(e); return len(access) - 1
    index = {}
    for piece in dict.fromkeys(p for (p, _), _ in parts):
        prims = []
        for (p, name), (v, i) in parts:
            if p != piece: continue
            n = v[:, 3:6] / np.maximum(np.linalg.norm(v[:, 3:6], axis=1, keepdims=True), 1e-6); at = {"POSITION": put(v[:, :3].copy(), "VEC3", 5126, 34962, True), "NORMAL": put(n.astype(np.float32), "VEC3", 5126, 34962), "TEXCOORD_0": put(v[:, 6:8].copy(), "VEC2", 5126, 34962), "TEXCOORD_1": put(v[:, 8:10].copy(), "VEC2", 5126, 34962)}
            if v.shape[1] > 10:
                c = np.concatenate([v[:, 10:], np.zeros((len(v), 1), np.float32)], 1); c = np.clip(np.sqrt(c / 16) * 65535 + .5, 0, 65535).astype(np.uint16)
                for t in range(3): at[f"COLOR_{t}"] = put(c[:, t * 4:t * 4 + 4].copy(), "VEC4", 5123, 34962); access[-1]["normalized"] = True
            if name not in index:
                pic, tint, _, rough, metal, relief, glow = (*room.MATERIALS[name], 0)[:7]; index[name] = len(mats); mats.append({"name": "rm_" + name, "pbrMetallicRoughness": {"baseColorFactor": [*[min(1, t) for t in tint], 1], "metallicFactor": metal, "roughnessFactor": min(1, rough)}, "extras": {"picture": pic, "tint": tint, "rough": rough, "metal": metal, "relief": relief, "glow": SHOWN.get(name, glow), "lamp": room.LAMP_OF.get(name, -1), "clear": {"glass": 1, "water": 2}.get(name, 0)}})
            prims.append({"attributes": at, "indices": put(i, "SCALAR", 5125, 34963), "material": index[name]})
        meshes.append({"primitives": prims}); nodes.append({"mesh": len(meshes) - 1, "name": piece or "room"})
    doc = json.dumps({"asset": {"version": "2.0", "generator": "room_bake.py"}, "scene": 0, "scenes": [{"nodes": list(range(len(nodes)))}], "nodes": nodes, "meshes": meshes, "materials": mats, "accessors": access, "bufferViews": views, "buffers": [{"byteLength": len(blob)}]}, separators=(",", ":")).encode(); doc += b" " * (-len(doc) % 4)
    file.write_bytes(struct.pack("<III", 0x46546C67, 2, 28 + len(doc) + len(blob)) + struct.pack("<II", len(doc), 0x4E4F534A) + doc + struct.pack("<II", len(blob), 0x004E4942) + bytes(blob)); say(file.name, len(blob) >> 20, "MB", sum(len(i) for _, (_, i) in parts) // 3, "triangles")


# How bright a lamp itself is drawn: less than it is, or there would be nothing to see of it.
SHOWN = {"paper": 1.0, "paper_bed": 1.3, "paper_table": 1.3, "moon": 1.1, "led_kitchen": 3.0, "led_bath": 3.0, "led_closet": 3.0, "mood": 3.0, "down": 2.4, "down_closet": 2.4, "down_table": 2.4, "bathlamp": 2.4}


def views(room, stairs, samples):
    """What can be seen all round from four places, by lamp; and from the landing."""
    s = bpy.context.scene; s.cycles.samples = samples; s.cycles.use_denoising = True; s.render.resolution_x, s.render.resolution_y = 1024, 512; s.render.image_settings.file_format = "OPEN_EXR"; s.render.image_settings.color_mode = "RGB"; s.render.image_settings.color_depth = "32"; s.view_settings.view_transform = "Raw"
    c = bpy.data.cameras.new("all round"); c.type = "PANO"; c.panorama_type = "EQUIRECTANGULAR"; o = bpy.data.objects.new("all round", c); bpy.context.collection.objects.link(o); s.camera = o; o.rotation_euler = (math.radians(90), 0, 0); out = []       # looks along -z of the room
    def shot(p):
        o.location = P(p); f = f"{bpy.app.tempdir}/seen.exr"; s.render.filepath = f; bpy.ops.render.render(write_still=True); im = bpy.data.images.load(f, check_existing=False); im.colorspace_settings.name = "Non-Color"; a = np.empty(1024 * 512 * 4, np.float32); im.pixels.foreach_get(a); bpy.data.images.remove(im); return np.maximum(a.reshape(512, 1024, 4)[::-1, :, :3], 0)
    for g in range(GROUPS): only(room, g, stairs); out.append([shot(p) for p in PROBES]); say("views", g, [round(float(a.mean()), 3) for a in out[-1]])
    only(room, 8, stairs); return out, shot((2.10, 1.45, -1.90))


def rougher(a, rough, w=256, h=128):
    """The same as a surface of this roughness mirrors it: GGX, its lobe about the mirrored direction."""
    a = np.minimum(a, 7).reshape(h, 512 // h, w, 1024 // w, 3).mean((1, 3)); y, x = np.mgrid[0:h, 0:w]; t, p = (y + .5) / h * np.pi, ((x + .5) / w - .5) * 2 * np.pi; d = np.stack([np.sin(t) * np.sin(p), np.cos(t), -np.sin(t) * np.cos(p)], -1).reshape(-1, 3).astype(np.float32); area = np.sin(t).reshape(-1).astype(np.float32); src = a.reshape(-1, 3).astype(np.float32); al = rough ** 2; e = d
    if rough > .3:                                          # broad lobes need fewer directions to look from
        a = a.reshape(h // 4, 4, w // 4, 4, 3).mean((1, 3)); y, x = np.mgrid[0:h // 4, 0:w // 4]; t, p = (y + .5) / (h // 4) * np.pi, ((x + .5) / (w // 4) - .5) * 2 * np.pi; e = np.stack([np.sin(t) * np.sin(p), np.cos(t), -np.sin(t) * np.cos(p)], -1).reshape(-1, 3).astype(np.float32); area = np.sin(t).reshape(-1).astype(np.float32); src = a.reshape(-1, 3).astype(np.float32)
    out = np.zeros_like(d)
    for i in range(0, len(d), 1024):
        c = d[i:i + 1024] @ e.T; nh = np.sqrt(np.clip((1 + c) / 2, 0, 1)); g = al * al / (nh * nh * (al * al - 1) + 1) ** 2 * np.clip(c, 0, 1) * area; out[i:i + 1024] = g @ src / g.sum(1, keepdims=True)
    return out.reshape(h, w, 3)


def save_seen(seen, file):
    rows = []
    for a in seen: rows += [np.minimum(a, TOP), np.concatenate([rougher(a, r) for r in LEVELS], 1)]
    s = np.sqrt(np.concatenate(rows, 0) / TOP); m = np.maximum(np.ceil(s.max(2, keepdims=True) * 255) / 255, 1 / 255); picture(np.concatenate([s / m, m], 2), file, "PNG", "RGBA"); say(file.name, s.shape)


def picture(a, file, kind, mode):
    h, w, n = a.shape; im = bpy.data.images.new("out", w, h, alpha=n == 4, float_buffer=False); im.colorspace_settings.name = "Non-Color"; im.alpha_mode = "CHANNEL_PACKED"; full = a if n == 4 else np.concatenate([a, np.ones((h, w, 1))], 2); im.pixels.foreach_set(full[::-1].astype(np.float32).ravel())
    im.file_format = kind; im.filepath_raw = str(file); im.save(quality=95) if kind == "JPEG" else im.save()


def mend(a):
    """Where a wall meets another, the outermost dots of its chart may lie in the dark beyond. They take after their neighbours."""
    l = a.max(2); out = a.copy(); step = 512
    for y in range(0, SIZE, step):
        lo, hi = max(0, y - 2), min(SIZE, y + step + 2); q = l[lo:hi]; near = np.stack([np.roll(np.roll(q, i, 0), j, 1) for i in (-2, -1, 0, 1, 2) for j in (-2, -1, 0, 1, 2)]); order = np.argpartition(near, 15, 0)[15]; want = np.take_along_axis(near, order[None], 0)[0]; bad = q < want * .72
        fix = np.stack([np.roll(np.roll(a[lo:hi], i, 0), j, 1) for i in (-2, -1, 0, 1, 2) for j in (-2, -1, 0, 1, 2)]); got = np.take_along_axis(fix, order[None, ..., None], 0)[0]; new = np.where(bad[..., None], got, a[lo:hi]); out[y:min(SIZE, y + step)] = new[y - lo:y - lo + min(step, SIZE - y)]
    return out


def even(a):
    """Small pieces keep some grain after denoising: each dot goes with those near it that are nearly as bright, so shadows stay sharp."""
    g = np.log2(np.maximum(a, 2 ** -9)).astype(np.float32); step = 512; R = 3
    for _ in range(2):
        out = np.empty_like(g)
        for y in range(0, SIZE, step):
            lo, hi = max(0, y - R), min(SIZE, y + step + R); q = g[lo:hi]; total = np.zeros_like(q); weight = np.zeros_like(q)
            for i in range(-R, R + 1):
                for j in range(-R, R + 1):
                    if i * i + j * j > R * R + 1: continue
                    n = np.roll(np.roll(q, i, 0), j, 1); w = np.exp(-((n - q) / .30) ** 2 - (i * i + j * j) / 9); total += n * w; weight += w
            out[y:min(SIZE, y + step)] = (total / weight)[y - lo:y - lo + min(step, SIZE - y)]
        g = out
    return 2 ** g


def landing(room):
    """The stairs outside the door, as build_shops.py baked them: their own light, shining."""
    before = set(bpy.data.objects); bpy.ops.import_scene.gltf(filepath=str(room.ROOT / "assets/modules/tl_ground_stair_home.glb")); out = []
    for o in [o for o in bpy.data.objects if o not in before]:
        if o.type != "MESH": bpy.data.objects.remove(o); continue
        me = o.data; me.transform(o.matrix_world); o.matrix_world = Matrix(); me.transform(Matrix.Translation(P((3.0, -3.77, 0)))); n = len(me.loops); uv = [l.name for l in me.uv_layers]; rg = np.zeros(n * 2, np.float32); bb = rg.copy(); light = np.ones((n, 4), np.float32)
        if len(uv) > 2: me.uv_layers[uv[1]].data.foreach_get("uv", rg); me.uv_layers[uv[2]].data.foreach_get("uv", bb); light[:, 0], light[:, 1], light[:, 2] = rg[::2], 1 - rg[1::2], bb[::2]
        a = me.color_attributes.new("shine", "FLOAT_COLOR", "CORNER"); a.data.foreach_set("color", light.ravel())
        for k, m in enumerate(me.materials):
            q = m.copy(); me.materials[k] = q; t = q.node_tree; base = t.nodes["Principled BSDF"].inputs["Base Color"].default_value[:3]; t.nodes.clear(); e = t.nodes.new("ShaderNodeEmission"); c = t.nodes.new("ShaderNodeVertexColor"); c.layer_name = "shine"; x = t.nodes.new("ShaderNodeVectorMath"); x.operation = "MULTIPLY"; g = 4 if m.name.startswith("ine_") else 1 if m.name.startswith("in") else 0; x.inputs[1].default_value = [b * g for b in base]
            w = t.nodes.new("ShaderNodeOutputMaterial"); t.links.new(c.outputs[0], x.inputs[0]); t.links.new(x.outputs[0], e.inputs[0]); t.links.new(e.outputs[0], w.inputs[0])
        out.append(o)
    return out


def pieces(objects, name):
    """Things that move, in one mesh; each face knows which it belongs to."""
    names = list(dict.fromkeys(o["part"] if "part" in o else "" for o in objects))
    for o in objects: a = o.data.attributes.new("piece", "INT", "FACE"); a.data.foreach_set("value", [names.index(o["part"] if "part" in o else "")] * len(o.data.polygons))
    o = join(objects, name); o.data.set_sharp_from_angle(angle=math.radians(38)); return o, names


def run(room, samples):
    import cabin
    s = bpy.context.scene; room.graphics_card(s, samples); s.world.node_tree.nodes["Background"].inputs[0].default_value = (0, 0, 0, 1); all_ = [o for o in bpy.data.objects if o.type == "MESH"]; by = lambda g: [o for o in all_ if o["group"] == g]
    shut, props, still, moving, clear, water = by("shut"), by("props"), by("built"), by("part"), by("clear"), by("water"); clear += [o for o in water if o not in clear]; own = [o for o in moving if o["part"].startswith("front_")]; moving = [o for o in moving if o not in own]
    for o in clear: o.hide_render = True
    props, built = join(props, "props"), join(still, "built"); moving, names = pieces(moving, "moving"); door, door_names = pieces(own, "door"); clear, clear_names = pieces(clear, "clear"); say("joined", len(built.data.polygons), len(props.data.polygons), len(moving.data.polygons), len(door.data.polygons), names)
    built.data.set_sharp_from_angle(angle=math.radians(38)); m = built.modifiers.new("w", "WEIGHTED_NORMAL"); m.keep_sharp = True; m.weight = 60; bpy.context.view_layer.objects.active = built; bpy.ops.object.select_all(action="DESELECT"); built.select_set(True); bpy.ops.object.modifier_apply(modifier="w")
    # Drawers and doors move away from what they hide, so nothing that moves hides anything here.
    gone = unseen(built, [props]); say("never seen", int(gone.sum()), "of", len(gone)); built.data.polygons.foreach_set("select", gone); bpy.context.tool_settings.mesh_select_mode = (False, False, True); bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.separate(type="SELECTED"); bpy.ops.object.mode_set(mode="OBJECT")
    built = next(o for o in bpy.context.selected_objects if o.name == "built"); chart(built); stairs = landing(room); seen, outside = views(room, stairs, 160); image = prepare(); maps, corners = [], [[], [], []]; tints = [[1, 1, 1]]
    for g in range(GROUPS + 1):
        only(room, g, stairs); px, c = light(built if g < GROUPS else None, [props, moving, door] if g < GROUPS else [door], samples, image, lambda: stand(moving, names, {"lid": (0, 9, 0)}), lambda: stand(moving, names, {"lid": (0, .30, 0), **{f"drawer{i}": (0, 0, -.33) for i in range(3)}}))
        if g == GROUPS: c = [np.zeros((len(o.data.vertices), 3), np.float32) for o in (props, moving)] + c
        if g:
            # One number for each dot; its colour is that of all this lamp's light together.
            t = (px.reshape(-1, 3) if px is not None else c[2]).astype(np.float64).sum(0); w = np.array((.3, .59, .11)); t = t / (t @ w); tints.append([round(float(x), 4) for x in t]); c = [a @ w[:, None] for a in c]; px = (px @ w).astype(np.float32) if px is not None else None
        maps.append(px); [k.append(a.astype(np.float32)) for k, a in zip(corners, c)]; say("lamp", g, tints[-1], float(px.max()) if px is not None else "")
    corners = [np.concatenate(k, 1) for k in corners]; mesh = {**mesh_of(built), **{(p, "~" + n): v for (p, n), v in mesh_of(props, corners[0]).items()}, **{k: v for k, v in mesh_of(moving, corners[1], names).items()}, **mesh_of(clear, np.zeros((len(clear.data.vertices), 11), np.float32), clear_names)}
    write_glb([((p, n.lstrip("~")), v) for (p, n), v in sorted(mesh.items())], room.ROOT / "assets/modules/flat_lane.glb", room); write_glb(sorted(mesh_of(door, corners[2], door_names).items()), room.ROOT / "assets/modules/flat_lane_door.glb", room)
    # The light on each place where something can be put down: what the corners of the model near it get.
    life = json.loads(s["life"]); co = np.array([(v.co.x, v.co.z, -v.co.y) for v in built.data.vertices]); uv = np.zeros(len(built.data.loops) * 2, np.float32); built.data.uv_layers["Light"].data.foreach_get("uv", uv); uv = uv.reshape(-1, 2); vi = np.zeros(len(built.data.loops), int); built.data.loops.foreach_get("vertex_index", vi); nn = np.zeros(len(built.data.loops) * 3, np.float32); built.data.corner_normals.foreach_get("vector", nn); up = nn.reshape(-1, 3)[:, 2] > .9
    for q in life["spots"]:
        d = np.linalg.norm(co[vi] - np.array(q["at"]), axis=1) + (~up) * 9; near = np.argsort(d)[:12]; f = lambda a: np.median([a[min(SIZE - 1, int((1 - uv[l, 1]) * SIZE)), min(SIZE - 1, int(uv[l, 0] * SIZE))] for l in near], 0); q["light"] = [round(float(x), 4) for x in [*f(maps[0]), *[f(a) for a in maps[1:GROUPS]], 0]]
    n = lambda f: (room.ROOT / f"assets/modules/{f}.json"); about = lambda i, t: {"id": i, "size": [3.13, 2.86, 6.52], "triangles": t, "type": "shop", "tags": ["interior"], "tier": "R", "faces": ["front"], "weight": 1.0}; count = lambda q: sum(len(i) for _, i in q.values()) // 3
    n("flat_lane").write_text(json.dumps({**about("flat_lane", count(mesh)), "tints": tints, "life": life}, indent=1, ensure_ascii=False) + "\n"); n("flat_lane_door").write_text(json.dumps(about("flat_lane_door", count(mesh_of(door, corners[2], door_names))), indent=1) + "\n")
    for g, a in enumerate(seen): save_seen(a, room.TEX / f"room_seen{g}.png")
    save_seen([outside], room.TEX / "room_landing.png"); cabin.SIZE = SIZE; blank = np.zeros((SIZE, SIZE), np.float32)
    for i, a in enumerate((maps[0], np.dstack(maps[1:4]), np.dstack(maps[4:7]), np.dstack([maps[7], blank, blank]))):
        clean = even(mend(cabin.denoise({"tubes": a})["tubes"])); bpy.context.scene.view_settings.view_transform = "Standard"; r = np.random.default_rng(i); a = (np.log2(np.clip(clean, 2 ** -8, 16)) + 8) / 12 + (r.random(clean.shape) - .5) / 255 * (clean > 2 ** -8)
        if i > 1: a = a.reshape(SIZE // 2, 2, SIZE // 2, 2, 3).mean((1, 3))
        picture(np.clip(a, 0, 1), room.TEX / f"room_light{i}.jpg", "JPEG", "RGB"); say("light", i)
    say("done")
