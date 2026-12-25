"""The bus as one model with its riders, and the light inside it, path traced with Cycles into lightmaps.

Light transport is linear, so what each source does to the cabin is baked once at strength 1 and the game adds the sources up
with their current colours: the ceiling tubes (cabin_tubes, rgb) and fourteen groups of windows (cabin_win0-3, one channel
each): six along the left, six along the right, front, rear. All bounces are in there; sharp moving shadows are the game's."""
import json, math, pathlib, sys
import bpy
import numpy as np
sys.path.insert(0, str(pathlib.Path(__file__).parent))
import people
from kit import MATERIALS

SIZE, ZONES = 2048, 6
OUTSIDE = ("bus_paint", "bus_trim", "em_head", "em_tail", "dest", "glass")      # lit by the street, not by lightmaps
STREET = ["bm02", "fa05", "ma10", "bf03", "ma03", "fa12", "bm01", "ma07", "fa03", "ma09", "bm06", "ma02"]      # Cast.Street


def material(name, assets, image):
    """Colour for the export and for bounced light; `image` is what gets baked into."""
    m = bpy.data.materials.new(name); m.use_nodes = True; t = m.node_tree; b = t.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*MATERIALS.get(name, (1, 1, 1)), 1); b.inputs["Roughness"].default_value = 1; b.inputs["Specular IOR Level"].default_value = 0
    n = t.nodes.new("ShaderNodeTexImage"); n.image = image; t.nodes.active = n
    return m


def thing(name, v, faces, mats, index, uv, smooth, assets, image):
    me = bpy.data.meshes.new(name); me.from_pydata([(x, -z, y) for x, y, z in v], [], faces)
    me.uv_layers.new(name="UVMap").data.foreach_set("uv", [c for a, b in uv for c in (a, 1 - b)])
    for n in mats: me.materials.append(bpy.data.materials.get(n) or material(n, assets, image))
    me.polygons.foreach_set("material_index", index); me.polygons.foreach_set("use_smooth", [smooth] * len(me.polygons)); me.update()
    o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o); return o


def split(mesh, name):
    """Takes one material's faces out of a kit mesh, so that round things can share vertices and be shaded smooth."""
    from kit import Mesh
    a, b, at = Mesh(), Mesh(), 0; b.names = a.names = mesh.names
    for f, m in zip(mesh.f, mesh.m):
        o = b if mesh.names[m] == name else a; o.f.append(tuple(range(len(o.v), len(o.v) + len(f)))); o.v += [mesh.v[i] for i in f]; o.uv += mesh.uv[at:at + len(f)]; o.m.append(m); at += len(f)
    return a, b


def bevelled(name, boxes, r, segments, assets, image):
    """Boxes with rounded edges: (x0, x1, y0, y1, z0, z1, material) in glTF space."""
    from kit import Mesh
    m = Mesh()
    for b in boxes: m.box(*b)
    o = thing(name, m.v, m.f, m.names, m.m, m.uv, True, assets, image)
    bpy.context.view_layer.objects.active = o; bpy.ops.object.select_all(action="DESELECT"); o.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT"); bpy.ops.mesh.remove_doubles(threshold=1e-5); bpy.ops.object.mode_set(mode="OBJECT")
    k = o.modifiers.new("b", "BEVEL"); k.width = r; k.segments = segments; k.limit_method = "ANGLE"
    w = o.modifiers.new("n", "WEIGHTED_NORMAL"); w.keep_sharp = True
    for n in ("b", "n"): bpy.ops.object.modifier_apply(modifier=n)
    return o


def rider(assets, data, who, pose, x, y, z, image):
    """Seated, facing the front, which is -Z here."""
    sex = "f" if "f" in who else "m"; v, f, uv, index, mats = [], [], [], [], []
    for mat, p, n, t, tris in people.skin(people.load(assets, who), data["rigs"][who], data["poses"][f"{pose}_{sex}"]["frames"][0], True)[0]:
        base = len(v); mats.append(mat); v += [(x - float(a), y + float(b), -z - float(c)) for a, b, c in p]
        f += [tuple(int(i) + base for i in q) for q in tris]; index += [len(mats) - 1] * len(tris); uv += [tuple(map(float, t[i])) for q in tris for i in q]
    return thing(who, v, f, mats, index, uv, True, assets, image)


def finish(mesh, soft, seats, assets, samples):
    """mesh: hard surfaces from kit; soft: boxes to round off. Writes bus.glb and the lightmaps."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    s = bpy.context.scene; s.render.engine = "CYCLES"; s.world = bpy.data.worlds.new("w"); s.world.use_nodes = True
    s.world.node_tree.nodes["Background"].inputs[0].default_value = (0, 0, 0, 1)
    image = bpy.data.images.new("bake", SIZE, SIZE, float_buffer=True, alpha=True); image.colorspace_settings.name = "Non-Color"
    data = json.loads((assets / "people/people.json").read_text())
    mesh, rails = split(mesh, "rail")
    parts = [thing("bus", mesh.v, mesh.f, mesh.names, mesh.m, mesh.uv, False, assets, image), thing("rails", rails.v, rails.f, rails.names, rails.m, rails.uv, True, assets, image), bevelled("seats", soft, .022, 2, assets, image)]
    taken = [q for q in seats if q["occupied"]]
    parts += [rider(assets, data, STREET[(i * 5 + 2) % 12], "sit", q["x"], q["y"] + .46, q["z"] - .02, image) for i, q in enumerate(taken)]
    parts.append(rider(assets, data, "bm06", "table", .7, 1.0, 4.5, image))
    bpy.context.view_layer.objects.active = parts[1]; bpy.ops.object.select_all(action="DESELECT"); parts[1].select_set(True)
    bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT"); bpy.ops.mesh.remove_doubles(threshold=1e-5); bpy.ops.object.mode_set(mode="OBJECT")
    for o in parts: o.select_set(True)
    bus = parts[0]; bpy.context.view_layer.objects.active = bus; bpy.ops.object.join(); bus.name = bus.data.name = "bus"
    me = bus.data; names = [m.name for m in me.materials]
    # Hair strands let light through where the texture does.
    for m in me.materials:
        if m.name.startswith("who"):
            t = m.node_tree; b = t.nodes["Principled BSDF"]; f = next((assets / "textures").glob(m.name + ".*")); active = t.nodes.active
            im = t.nodes.new("ShaderNodeTexImage"); im.image = bpy.data.images.load(str(f)); uv = t.nodes.new("ShaderNodeUVMap"); uv.uv_map = "UVMap"
            t.links.new(uv.outputs[0], im.inputs[0]); t.links.new(im.outputs[0], b.inputs["Base Color"])
            if m.name.startswith("whoh"): t.links.new(im.outputs[1], b.inputs["Alpha"])
            t.nodes.active = active

    # A lightmap chart for everything the cabin's light can reach.
    light = me.uv_layers.new(name="Light"); me.uv_layers.active = light
    inside = np.array([n not in OUTSIDE for n in names]); index = np.zeros(len(me.polygons), int); me.polygons.foreach_get("material_index", index)
    person = np.array([n.startswith("who") for n in names])
    s.tool_settings.mesh_select_mode = (False, False, True)
    def select(faces): bpy.ops.object.mode_set(mode="OBJECT"); me.polygons.foreach_set("select", faces); bpy.ops.object.mode_set(mode="EDIT")
    # People are cut where their clothes texture is; everything else by the angle between faces.
    me.uv_layers.active = me.uv_layers["UVMap"]; select(person[index]); bpy.ops.uv.select_all(action="SELECT"); bpy.ops.uv.seams_from_islands(mark_seams=True)
    me.uv_layers.active = me.uv_layers["Light"]; bpy.ops.uv.unwrap(method="ANGLE_BASED", fill_holes=True, margin=0)
    select((inside & ~person)[index]); bpy.ops.uv.smart_project(angle_limit=math.radians(60), island_margin=0, area_weight=0, correct_aspect=False, scale_to_bounds=False)
    select(inside[index]); bpy.ops.uv.select_all(action="SELECT"); bpy.ops.uv.average_islands_scale()
    bpy.ops.uv.pack_islands(margin_method="FRACTION", margin=2.5 / SIZE, rotate=True, rotate_method="CARDINAL", shape_method="CONCAVE")
    bpy.ops.object.mode_set(mode="OBJECT"); light = me.uv_layers["Light"]
    loops = np.zeros(len(me.loops) * 2, np.float32); light.data.foreach_get("uv", loops); loops = loops.reshape(-1, 2)
    start = np.zeros(len(me.polygons), int); total = start.copy(); me.polygons.foreach_get("loop_start", start); me.polygons.foreach_get("loop_total", total)
    for i in np.flatnonzero(~inside[index]): loops[start[i]:start[i] + total[i]] = -1       # off the map: not lightmapped
    light.data.foreach_set("uv", loops.ravel())
    me.uv_layers.active = me.uv_layers["UVMap"]; me.uv_layers["UVMap"].active_render = True

    bpy.ops.object.select_all(action="DESELECT"); bus.select_set(True)
    bpy.ops.export_scene.gltf(filepath=str(assets / "modules/bus.glb"), export_format="GLB", export_yup=True, use_selection=True, export_image_format="NONE", export_materials="EXPORT")
    tris = int((total - 2).sum())
    (assets / "modules/bus.json").write_text(json.dumps({"id": "bus", "size": [2.51, 4.4, 12.02], "triangles": tris, "type": "vehicle", "tags": ["bus"], "tier": "A", "faces": ["all"], "weight": 1.0}, indent=2) + "\n")
    print(f"MODULE bus: {tris} tris with its riders")
    if not samples: return

    # Glass leaves the scene; in its place, panes that glow inwards.
    panes = {}
    def pane(group, pts):
        m = bpy.data.materials.new(f"pane{group}"); m.use_nodes = True; t = m.node_tree; t.nodes.clear()
        e = t.nodes.new("ShaderNodeEmission"); e.inputs[1].default_value = 0; g = t.nodes.new("ShaderNodeNewGeometry"); mix = t.nodes.new("ShaderNodeMixShader"); o = t.nodes.new("ShaderNodeOutputMaterial")
        c = t.nodes.new("ShaderNodeBsdfTransparent"); t.links.new(g.outputs["Backfacing"], mix.inputs[0]); t.links.new(e.outputs[0], mix.inputs[1]); t.links.new(c.outputs[0], mix.inputs[2]); t.links.new(mix.outputs[0], o.inputs[0])
        k = bpy.data.meshes.new("pane"); k.from_pydata([(x, z, y) for x, y, z in pts], [], [(0, 1, 2, 3)])       # bus space: z forwards
        middle = (0, 0, 2.2); n = k.polygons[0].normal; c0 = k.polygons[0].center
        if n.x * (middle[0] - c0.x) + (n.y * (middle[1] - c0.y) if abs(n.y) > .5 else 0) < 0: k.flip_normals()
        k.materials.append(m); bpy.context.collection.objects.link(bpy.data.objects.new("pane", k)); panes.setdefault(group, []).append(e)
    for side in (0, 1):
        x = (side * 2 - 1) * 1.262
        for i in range(ZONES):
            z0, z1 = -6 + 12 * i / ZONES, -6 + 12 * (i + 1) / ZONES
            for y0, y1 in ((1.12, 2.02), (3.0, 4.02)): pane(side * ZONES + i, [(x, y0, z0), (x, y0, z1), (x, y1, z1), (x, y1, z0)])
            if side == 0:
                for d0, d1 in ((4.35, 5.55), (-.6, .6)):
                    a, b = max(z0, d0), min(z1, d1)
                    if b > a: pane(i, [(x, .46, a), (x, .46, b), (x, 1.12, b), (x, 1.12, a)])
    for y0, y1 in ((1.05, 2.12), (2.9, 4.2)): pane(12, [(-1.25, y0, 6.02), (1.25, y0, 6.02), (1.25, y1, 6.02), (-1.25, y1, 6.02)])
    pane(13, [(-1.25, 3.1, -6.02), (1.25, 3.1, -6.02), (1.25, 3.95, -6.02), (-1.25, 3.95, -6.02)])
    g = bpy.data.materials.get("glass"); g.node_tree.nodes["Principled BSDF"].inputs["Alpha"].default_value = 0
    tube = bpy.data.materials["em_cabin"].node_tree.nodes["Principled BSDF"]; tube.inputs["Emission Color"].default_value = (1, 1, 1, 1); tube.inputs["Emission Strength"].default_value = 0

    c = s.cycles; c.device = graphics_card(); c.samples = samples; c.use_adaptive_sampling = False; c.use_denoising = False; c.max_bounces = 8; c.diffuse_bounces = 8; c.transparent_max_bounces = 16
    c.sample_clamp_indirect = 0; c.caustics_reflective = c.caustics_refractive = False
    b = s.render.bake; b.use_pass_direct = b.use_pass_indirect = True; b.use_pass_color = False; b.margin = 4; b.margin_type = "EXTEND"
    me.uv_layers.active = me.uv_layers["Light"]
    bpy.ops.object.select_all(action="DESELECT"); bus.select_set(True); bpy.context.view_layer.objects.active = bus
    def bake(sources):
        for e in sources: e.default_value = 1
        bpy.ops.object.bake(type="DIFFUSE")
        for e in sources: e.default_value = 0
        px = np.empty(SIZE * SIZE * 4, np.float32); image.pixels.foreach_get(px); return px.reshape(SIZE, SIZE, 4)[::-1].copy()
    maps = {"tubes": bake([tube.inputs["Emission Strength"]])[:, :, :3]}
    for k in range(ZONES * 2 + 2): maps[k] = bake([e.inputs[1] for e in panes[k]])[:, :, :3] @ (.3, .59, .11); print("BAKED", k, float(maps[k].max()))
    np.savez(str(assets / "../out/cabin_raw.npz"), **{str(k): v.astype(np.float32) for k, v in maps.items()})
    print("COVER", float((maps["tubes"].sum(2) > 0).mean())); write(denoise(maps), assets)


def graphics_card():
    """Blender from blender.org can use the graphics card; Ubuntu's package cannot, and takes minutes instead of seconds."""
    p = bpy.context.preferences.addons["cycles"].preferences
    if "OPTIX" not in [t[0] for t in p.get_device_types(bpy.context)]: return "CPU"
    p.compute_device_type = "OPTIX"; p.get_devices()
    for d in p.devices: d.use = d.type == "OPTIX"
    return "GPU" if any(d.use for d in p.devices) else "CPU"


def fill(a, known):
    """Spreads the charts over the gaps between them, so neither the denoiser nor filtering sees black."""
    if a.shape[0] == 1: return a
    w = known[..., None].astype(np.float32); h = a.shape[0] // 2; q = lambda x: x.reshape(h, 2, h, 2, -1).sum((1, 3))
    n = q(w); low = fill(q(a * w) / np.maximum(n, 1), n[..., 0] > 0)
    return np.where(known[..., None], a, low.repeat(2, 0).repeat(2, 1))


def denoise(maps):
    """Intel Open Image Denoise through the compositor: three channels at a time."""
    bpy.ops.wm.read_factory_settings(use_empty=True); s = bpy.context.scene
    known = sum(m if m.ndim == 2 else m.sum(2) for m in maps.values()) > 0
    s.collection.objects.link(cam := bpy.data.objects.new("c", bpy.data.cameras.new("c"))); s.camera = cam
    s.render.engine = "CYCLES"; s.cycles.samples = 1; s.render.resolution_x = s.render.resolution_y = SIZE; s.render.resolution_percentage = 100; s.render.use_compositing = True
    s.render.image_settings.file_format = "OPEN_EXR"; s.render.image_settings.color_mode = "RGB"; s.render.image_settings.color_depth = "32"; s.view_settings.view_transform = "Raw"
    g = bpy.data.node_groups.new("d", "CompositorNodeTree"); s.compositing_node_group = g; g.interface.new_socket("Image", in_out="OUTPUT", socket_type="NodeSocketColor")
    src = g.nodes.new("CompositorNodeImage"); d = g.nodes.new("CompositorNodeDenoise"); o = g.nodes.new("NodeGroupOutput")
    g.links.new(src.outputs[0], d.inputs[0]); g.links.new(d.outputs[0], o.inputs[0])
    zones = [k for k in maps if k != "tubes"]; groups = [["tubes"]] + [zones[i:i + 3] for i in range(0, len(zones), 3)]; out = {}
    for k in groups:
        a = maps["tubes"] if k == ["tubes"] else np.dstack([maps[z] for z in k] + [np.zeros((SIZE, SIZE), np.float32)] * (3 - len(k)))
        a = fill(a.astype(np.float32), known); im = bpy.data.images.new("n", SIZE, SIZE, float_buffer=True, alpha=True); im.colorspace_settings.name = "Non-Color"
        im.pixels.foreach_set(np.dstack([a, np.ones((SIZE, SIZE), np.float32)])[::-1].astype(np.float32).ravel()); im.update(); src.image = im
        f = str(pathlib.Path(bpy.app.tempdir) / "d.exr"); s.render.filepath = f; bpy.ops.render.render(write_still=True)
        back = bpy.data.images.load(f, check_existing=False); back.colorspace_settings.name = "Non-Color"; px = np.empty(SIZE * SIZE * 4, np.float32); back.pixels.foreach_get(px)
        px = np.maximum(px.reshape(SIZE, SIZE, 4)[::-1, :, :3], 0); changed = float(np.abs(px - a).max()); print("DENOISED", k, float(a.mean()), float(px.mean()))
        if changed < 1e-6: raise SystemExit("Error: this Blender has no denoiser; use the one from blender.org, see scripts/build_assets.sh")
        bpy.data.images.remove(back)
        if k == ["tubes"]: out["tubes"] = px.copy()
        else: out.update({z: px[:, :, c].copy() for c, z in enumerate(k)})
    return out


def write(maps, assets):
    """Square roots in 8 bits: steps about as fine as the screen's own. Scales go into cabin.json."""
    def save(name, a):
        im = bpy.data.images.new(name, SIZE, SIZE, alpha=True, float_buffer=False); im.colorspace_settings.name = "Non-Color"; im.alpha_mode = "CHANNEL_PACKED"
        im.pixels.foreach_set(a[::-1].astype(np.float32).ravel()); im.file_format = "PNG"; im.filepath_raw = str(assets / f"textures/{name}.png"); im.save()
    bpy.context.scene.view_settings.view_transform = "Standard"
    root = lambda a, top: np.sqrt(np.clip(a / top, 0, 1))
    top = float(np.percentile(maps["tubes"], 99.7)); win = float(max(np.percentile(maps[k], 99.9) for k in range(14)))
    save("cabin_tubes", np.dstack([root(maps["tubes"], top), np.ones((SIZE, SIZE))]))
    for t in range(4): save(f"cabin_win{t}", np.dstack([root(maps[k], win) if (k := t * 4 + c) < 14 else np.ones((SIZE, SIZE)) for c in range(4)]))
    (assets / "textures/cabin.json").write_text(json.dumps({"tubes": top, "windows": win}) + "\n"); print("MODULE lightmaps", top, win)
