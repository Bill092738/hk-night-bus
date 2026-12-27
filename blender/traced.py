"""Light in the corners of a room of build_shops.py, path traced with Cycles instead of worked out by hand: all bounces, colours that rub off,
soft shadows. Needs Blender from blender.org and a graphics card."""
import math, pathlib
import bpy
import numpy as np
from mathutils import Vector
from kit import MATERIALS

ASSETS = pathlib.Path(__file__).resolve().parents[1] / "assets"; P = lambda p: (p[0], -p[2], p[1])


def possible():
    p = bpy.context.preferences.addons["cycles"].preferences
    if "OPTIX" not in [t[0] for t in p.get_device_types(bpy.context)]: return False
    p.compute_device_type = "OPTIX"; p.get_devices()
    for d in p.devices: d.use = d.type == "OPTIX"
    return any(d.use for d in p.devices)


def material(name):
    m = bpy.data.materials.new("t_" + name); m.use_nodes = True; t = m.node_tree; b = t.nodes["Principled BSDF"]; b.inputs["Roughness"].default_value = 1; b.inputs["Specular IOR Level"].default_value = 0; b.inputs["Base Color"].default_value = (*[min(.85, c) for c in MATERIALS.get(name, (.35, .28, .24))], 1)
    f = ASSETS / "textures/shops.jpg" if name in ("inx", "inxe") else next(iter((ASSETS / "textures").glob(name + ".*")), None) if name.startswith("who") else None
    if f: i = t.nodes.new("ShaderNodeTexImage"); i.image = bpy.data.images.load(str(f), check_existing=True); t.links.new(i.outputs[0], b.inputs["Base Color"])
    return m


def bake(shop, by_hand, samples=4096):
    """by_hand: what Shop.bake gives, for its brightness: a room keeps the mood it has, only its light gets true. Same order, one colour for each corner."""
    bpy.ops.wm.read_factory_settings(use_empty=True); assert possible(); s = bpy.context.scene; s.world = bpy.data.worlds.new("w"); s.world.use_nodes = True; s.world.node_tree.nodes["Background"].inputs[0].default_value = (0, 0, 0, 1); names = shop.names
    solid = [i for i, m in enumerate(shop.m) if not names[m].startswith("ine") and names[m] != "pane" and not names[m].startswith("whoh")]; start = np.cumsum([0] + [len(f) for f in shop.f]); mats = [material(n) for n in names]
    me = bpy.data.meshes.new("room"); me.from_pydata([P(v) for v in shop.v], [], [shop.f[i] for i in solid]); [me.materials.append(m) for m in mats]; me.polygons.foreach_set("material_index", [shop.m[i] for i in solid]); uv = me.uv_layers.new(name="UVMap"); uv.data.foreach_set("uv", [c for i in solid for k in range(start[i], start[i + 1]) for c in (shop.uv[k][0], 1 - shop.uv[k][1])])
    bpy.context.collection.objects.link(bpy.data.objects.new("room", me))
    for c, size, power in shop.lamps:
        top = max(power); l = bpy.data.lights.new("lamp", "POINT"); l.energy = 4 * math.pi ** 2 * top; l.color = [q / top for q in power]; l.shadow_soft_size = min(.14, max(.025, min(size) if max(size) > .3 else max(size) / 3)); n = max(1, min(12, round(max(size) / .09))) if max(size) > .3 else 1          # a tube is a row of points
        l.energy /= n
        for i in range(n): o = bpy.data.objects.new("lamp", l); long = 0 if size[0] >= size[1] else 2; q = Vector(c); q[long] += ((i + .5) / n - .5) * max(size) if n > 1 else 0; o.location = P(q); bpy.context.collection.objects.link(o)
    # Every corner gets a small face of its own, drawn in from the edges, where the next piece begins, and off the surface; it sees and is not seen.
    want, v, f, nn = [], [], [], []
    for i, (face, m) in enumerate(zip(shop.f, shop.m)):
        n0 = names[m]; soft = i in shop.smooth
        if not soft and (not n0.startswith("in") or n0.startswith("ine") or n0 == "inxe"): continue
        q = [Vector(shop.v[k]) for k in face]; mid = sum(q, Vector()) / len(q)
        if len(q) == 4 and (q[2] - q[3]).length < 1e-4: mid = (q[0] + q[1]) * .4 + q[2] * .2     # pole of a ball
        n = (q[1] - q[0]).cross(q[2] - q[0])
        if n.length < 1e-10 and len(q) > 3: n = (q[2] - q[0]).cross(q[3] - q[0])
        n = n.normalized() if n.length > 1e-10 else Vector((0, 1, 0)); pull = 0 if soft else 1 if max((a - b).length for a in q for b in q) < .16 else .06
        for k, p in enumerate(q):
            w = Vector(shop.smooth[i][k]).normalized() if soft else n; c = p + (mid - p) * pull + w * ((.05 if n0.startswith("whoh") else .012) if soft else .006); a = w.orthogonal().normalized() * .004; b = w.cross(a); j = len(v)
            v += [P(c - a - b), P(c + a - b), P(c + a + b), P(c - a + b)]; f.append((j, j + 1, j + 2, j + 3)); want.append(start[i] + k)
    me = bpy.data.meshes.new("corners"); me.from_pydata(v, [], f); white = bpy.data.materials.new("white"); white.use_nodes = True; b = white.node_tree.nodes["Principled BSDF"]; b.inputs["Base Color"].default_value = (.8, .8, .8, 1); b.inputs["Specular IOR Level"].default_value = 0; me.materials.append(white)
    o = bpy.data.objects.new("corners", me); bpy.context.collection.objects.link(o); o.visible_diffuse = o.visible_glossy = o.visible_transmission = o.visible_shadow = o.visible_camera = False
    s.render.engine = "CYCLES"; c = s.cycles; c.device = "GPU"; c.samples = samples; c.use_adaptive_sampling = False; c.max_bounces = c.diffuse_bounces = 10; c.sample_clamp_indirect = 0; c.caustics_reflective = c.caustics_refractive = False; k = s.render.bake; k.use_pass_direct = k.use_pass_indirect = True; k.use_pass_color = False; k.target = "VERTEX_COLORS"
    a = me.color_attributes.new("light", "FLOAT_COLOR", "POINT"); me.color_attributes.active_color = a; bpy.ops.object.select_all(action="DESELECT"); o.select_set(True); bpy.context.view_layer.objects.active = o; bpy.ops.object.bake(type="DIFFUSE")
    x = np.zeros(len(v) * 4, np.float32); me.color_attributes["light"].data.foreach_get("color", x); x = np.maximum(x.reshape(-1, 4, 4)[:, :, :3].mean(1), 0); old = np.array(by_hand, np.float32); lum = np.array((.3, .59, .11)); was, now = old[want] @ lum, x @ lum
    # A little of the old evenness stays: it stood for the street and for what no lamp is drawn for.
    x = x + old[want] * .10; now = x @ lum; k = float(np.exp(np.mean(np.log(was + .01)) - np.mean(np.log(now + .01)))); out = old.copy(); out[want] = x * k; print("TRACED", len(want), "corners, brightness times", round(k, 2)); return [tuple(map(float, q)) for q in out]
