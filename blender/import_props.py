"""Turn downloaded Poly Haven props into game modules: one mesh, few triangles, one small colour texture.
Run: blender -b --python-exit-code 1 --python blender/import_props.py -- <download-dir> assets"""
import json, pathlib, sys
import bpy
from mathutils import Vector
src, assets = map(pathlib.Path, sys.argv[sys.argv.index("--") + 1:])
TRIS = {"metal_trash_can": 700, "plastic_crate_02": 700, "plastic_monobloc_chair_01": 900, "trashbag": 450, "utility_box_02": 450, "hand_truck": 900, "cardboard_box_01": 300}
for name, budget in TRIS.items():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=str((src / name / "model.gltf").resolve()))
    meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    # Variant sets lay several models side by side: keep the largest, plus anything overlapping it.
    def box(o):
        c = [o.matrix_world @ Vector(v) for v in o.bound_box]
        return Vector(map(min, zip(*c))), Vector(map(max, zip(*c)))
    big = max(meshes, key=lambda o: (box(o)[1] - box(o)[0]).length); lo, hi = box(big)
    keep = [o for o in meshes if all(box(o)[0][i] < hi[i] + .02 and box(o)[1][i] > lo[i] - .02 for i in range(2))]
    for o in bpy.context.scene.objects: o.select_set(o in keep)
    bpy.context.view_layer.objects.active = big
    if len(keep) > 1: bpy.ops.object.join()
    o = bpy.context.view_layer.objects.active
    bpy.ops.object.parent_clear(type="CLEAR_KEEP_TRANSFORM"); bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    o.data.calc_loop_triangles(); n = len(o.data.loop_triangles)
    if n > budget:
        d = o.modifiers.new("d", "DECIMATE"); d.ratio = budget / n; d.use_collapse_triangulate = True
        bpy.ops.object.modifier_apply(modifier="d")
    lo = Vector(map(min, zip(*[v.co for v in o.data.vertices]))); hi = Vector(map(max, zip(*[v.co for v in o.data.vertices])))
    for v in o.data.vertices: v.co -= Vector(((lo.x + hi.x) / 2, (lo.y + hi.y) / 2, lo.z))
    imgs = [i for i in bpy.data.images if any(k in i.name.lower() for k in ("diff", "col"))]
    im = imgs[0]; im.scale(512, 512)
    im.filepath_raw = str((assets / "textures" / f"ph_{name}.jpg").resolve()); im.file_format = "JPEG"; im.save()
    mat = bpy.data.materials.new(f"tex_ph_{name}"); o.data.materials.clear(); o.data.materials.append(mat)
    for p in o.data.polygons: p.material_index = 0
    while len(o.data.uv_layers) > 1: o.data.uv_layers.remove(o.data.uv_layers[-1])
    o.data.uv_layers[0].name = "UVMap"
    for x in list(bpy.context.scene.objects): x.select_set(x == o)
    bpy.ops.export_scene.gltf(filepath=str(assets / "modules" / f"ph_{name}.glb"), export_format="GLB", use_selection=True)
    o.data.calc_loop_triangles(); t = len(o.data.loop_triangles); size = [round(v, 2) for v in (hi.x - lo.x, hi.z - lo.z, hi.y - lo.y)]
    (assets / "modules" / f"ph_{name}.json").write_text(json.dumps({"id": f"ph_{name}", "size": size, "triangles": t, "type": "prop", "tags": ["street"], "tier": "A", "faces": ["all"], "weight": 1.0}, indent=2) + "\n")
    print(f"MODULE ph_{name}: {t} tris {size}")
