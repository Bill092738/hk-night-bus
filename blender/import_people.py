"""Turn Rocketbox avatars and motion clips (scripts/fetch_rocketbox.sh) into assets/people: a light mesh per person with a
colour texture, and people.json with every rig and pose. glTF axes: metres, Y up, facing +Z.
Run: blender -b --python-exit-code 1 --python blender/import_people.py -- <download-dir> assets"""
import json, pathlib, struct, sys
sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
import bpy
import numpy as np
from PIL import Image
from people import CAST, skin

SRC, ASSETS = map(pathlib.Path, sys.argv[sys.argv.index("--") + 1:]); OUT = ASSETS / "people"; OUT.mkdir(exist_ok=True)
TRIS = 4500
AXES = np.array([[1, 0, 0], [0, 0, 1], [0, -1, 0]], float)           # Blender to glTF
FACE = ("Jaw", "Lip", "Tongue", "Mouth", "Masseter", "Caninus", "Eye", "Cheek", "brow", "Nose", "lip", "Nub")


def turn(m): m = np.array(m)[:3, :3]; return AXES @ (m / np.linalg.norm(m, axis=0))
def spot(m): return AXES @ np.array(m)[:3, 3]
def quat(m):
    from mathutils import Matrix
    q = Matrix(m.tolist()).to_quaternion(); return [round(c, 5) for c in (q.x, q.y, q.z, q.w)]
def short(b): return b.replace("Bip01 ", "")
def kept(b): return b.startswith("Bip01 ") and not any(k in b for k in FACE)
def fbx(path):
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.wm.fbx_import(filepath=str(path.resolve()))
    return next(o for o in bpy.context.scene.objects if o.type == "ARMATURE")


def heading(y):
    """Rotation about Y that brings a direction in the ground plane to +Z."""
    a = -np.arctan2(y[0], y[2]); c, s = np.cos(a), np.sin(a); return np.array([[c, 0, s], [0, 1, 0], [-s, 0, c]])


def clip(name, frames):
    """Absolute bone rotations at some frames (or one full stride), turned to face +Z."""
    arm = fbx(SRC / f"anim/{name}.fbx"); sc = bpy.context.scene; a0, a1 = map(int, arm.animation_data.action.frame_range)
    def at(f):
        sc.frame_set(int(f)); w = arm.matrix_world
        return {short(b.name): (turn(w @ b.matrix), spot(w @ b.matrix)) for b in arm.pose.bones if kept(b.name)}
    if frames == "stride":
        # These clips are exactly one stride long: the last frame repeats the first, one stride further on.
        track = [at(f) for f in range(a0, a1 + 1)]; move = track[-1]["Pelvis"][1] - track[0]["Pelvis"][1]; move[1] = 0; stride = float(np.linalg.norm(move)); d = move / stride
        gap = [(t["L Foot"][1] - t["R Foot"][1]) @ d for t in track]; print("STRIDE", name, len(track), "frames", round(stride, 2), "m, feet", round(gap[0], 2), round(gap[-1], 2))
        assert abs(gap[0] - gap[-1]) < .05, name
        i0, i1, N = 0, len(track) - 1, 24
        shots = [track[i0 + round((i1 - i0) * k / N)] for k in range(N)]; face = d
    else:
        shots = [at(a0 + (a1 - a0) * f) for f in frames]; stride = 0
        across = shots[0]["R Thigh"][1] - shots[0]["L Thigh"][1]; face = np.cross((0, 1, 0), across)
    H = heading(face)
    return {"stride": round(stride, 3), "frames": [{"bones": {b: quat(H @ r) for b, (r, _) in s.items()}} for s in shots]}


def arms(base, donor, sides="LR", spine=True):
    """Legs of one pose with the arms (and torso) of another."""
    pick = lambda b: any(b.startswith(s + " " + k) for s in sides for k in ("Clavicle", "UpperArm", "Forearm", "Hand", "Finger")) or spine and b in ("Spine", "Spine1", "Spine2", "Neck", "Head")
    d = donor["frames"][0]["bones"]
    return {"stride": base["stride"], "frames": [{"bones": {b: d[b] if pick(b) else q for b, q in f["bones"].items()}} for f in base["frames"]]}


def person(who, folder):
    arm = fbx(SRC / f"src/{folder}/{folder}.fbx"); o = next(o for o in bpy.context.scene.objects if o.type == "MESH")
    w = arm.matrix_world; rig = {}
    for b in arm.data.bones:
        if kept(b.name): rig[short(b.name)] = [short(b.parent.name) if b.parent and kept(b.parent.name) else None, [round(float(c), 5) for c in spot(w @ b.matrix_local)], quat(turn(w @ b.matrix_local))]
    assert [b for b in rig if rig[b][0] is None] == ["Pelvis"], who
    for m in list(o.modifiers): o.modifiers.remove(m)
    o.data.calc_loop_triangles(); d = o.modifiers.new("d", "DECIMATE"); d.ratio = min(1, TRIS / len(o.data.loop_triangles)); d.use_collapse_triangulate = True
    bpy.context.view_layer.objects.active = o; o.select_set(True); bpy.ops.object.modifier_apply(modifier="d")
    me = o.data; me.calc_loop_triangles(); names = list(rig)
    def bone(g):
        b = arm.data.bones.get(o.vertex_groups[g].name)
        while b and not kept(b.name): b = b.parent
        return names.index(short(b.name)) if b else 0
    owner = [bone(g) for g in range(len(o.vertex_groups))]
    J, W = np.zeros((len(me.vertices), 4), int), np.zeros((len(me.vertices), 4))
    for v in me.vertices:
        acc = {}
        for g in v.groups: acc[owner[g.group]] = acc.get(owner[g.group], 0) + g.weight
        best = sorted(acc.items(), key=lambda x: -x[1])[:4] or [(0, 1)]; total = sum(x[1] for x in best) or 1
        for k, (j, x) in enumerate(best): J[v.index, k], W[v.index, k] = j, x / total
    mw = np.array(o.matrix_world); co = np.array([v.co for v in me.vertices]) @ mw[:3, :3].T + mw[:3, 3]; co = co @ AXES.T
    nm = np.linalg.inv(mw[:3, :3]).T; nr = np.array([c.vector for c in me.corner_normals]) @ nm.T @ AXES.T; nr /= np.linalg.norm(nr, axis=1, keepdims=True)
    uv = np.array([u.uv for u in me.uv_layers[0].data]); kinds = ["opacity" if "opacity" in m.name else "head" if "head" in m.name else "body" for m in me.materials]
    parts = {}
    for t in me.loop_triangles:
        kind = kinds[t.material_index]; tris = parts.setdefault("whoh_" + who if kind == "opacity" else "who_" + who, [])
        for l, v in zip(t.loops, t.vertices):
            a, b = uv[l]; a, b = np.clip(a, .002, .998), 1 - np.clip(b, .002, .998)
            if kind == "body": a *= 2 / 3
            elif kind == "head": a, b = 2 / 3 + a / 3, b / 2
            tris.append((v, *(round(float(c), 3) for c in nr[l]), round(float(a), 5), round(float(b), 5)))
    write(who, parts, co, J, W)
    paint(who, SRC / f"src/{folder}")
    print(f"PERSON {who}: {len(me.loop_triangles)} tris, {len(names)} bones, {co[:, 1].max():.2f} m")
    return rig


def write(who, parts, co, J, W):
    g = {"asset": {"version": "2.0", "generator": "blender/import_people.py"}, "scene": 0, "scenes": [{"nodes": [0]}], "nodes": [{"mesh": 0, "name": who}],
         "meshes": [{"name": who, "primitives": []}], "materials": [], "accessors": [], "bufferViews": [], "buffers": []}; blob = bytearray()
    def add(a, kind, target):
        a = np.ascontiguousarray(a)
        g["bufferViews"].append({"buffer": 0, "byteOffset": len(blob), "byteLength": a.nbytes, "target": target}); blob.extend(a.tobytes()); blob.extend(b"\0" * (-len(blob) % 4))
        acc = {"bufferView": len(g["bufferViews"]) - 1, "componentType": {"f": 5126, "H": 5123, "B": 5121}[a.dtype.char], "count": len(a), "type": kind}
        if kind == "VEC3" and a.dtype.char == "f": acc |= {"min": a.min(0).tolist(), "max": a.max(0).tolist()}
        g["accessors"].append(acc); return len(g["accessors"]) - 1
    for name, tris in parts.items():
        keys = {}; idx = [keys.setdefault(t, len(keys)) for t in tris]; k = list(keys); v = np.array([t[0] for t in k]); f = np.array([t[1:] for t in k], np.float32)
        n = f[:, :3] / np.linalg.norm(f[:, :3], axis=1, keepdims=True)
        w8 = W[v].astype(np.float32); w8 /= w8.sum(1, keepdims=True)
        g["materials"].append({"name": name, "pbrMetallicRoughness": {"baseColorFactor": [1, 1, 1, 1]}, "doubleSided": True})
        g["meshes"][0]["primitives"].append({"material": len(g["materials"]) - 1, "indices": add(np.array(idx, np.uint16), "SCALAR", 34963), "attributes": {
            "POSITION": add(co[v].astype(np.float32), "VEC3", 34962), "NORMAL": add(n, "VEC3", 34962), "TEXCOORD_0": add(f[:, 3:].copy(), "VEC2", 34962),
            "JOINTS_0": add(J[v].astype(np.uint8), "VEC4", 34962), "WEIGHTS_0": add(w8, "VEC4", 34962)}})
    g["buffers"] = [{"byteLength": len(blob)}]; j = json.dumps(g, separators=(",", ":")).encode(); j += b" " * (-len(j) % 4)
    (OUT / f"who_{who}.glb").write_bytes(struct.pack("<4sII", b"glTF", 2, 28 + len(j) + len(blob)) + struct.pack("<I4s", len(j), b"JSON") + j + struct.pack("<I4s", len(blob), b"BIN\0") + blob)


def paint(who, folder):
    """Clothes in the left two thirds, head top right. Hair strands keep their alpha in a file of their own."""
    tex = lambda k: next(iter(folder.glob(f"*_{k}_color.tga")), None)
    sheet = Image.new("RGB", (1536, 1024), (60, 50, 45)); body = Image.open(tex("body")).convert("RGB").resize((1024, 1024), Image.LANCZOS)
    if who == "ma09":                                                 # plain shirt instead of the printed cartoon
        for x, y, w, h, sy in ((440, 540, 160, 165, 200), (540, 800, 90, 60, 300)): body.paste(body.crop((x, sy, x + w, sy + h)), (x, y))
    sheet.paste(body, (0, 0)); sheet.paste(Image.open(tex("head")).convert("RGB").resize((512, 512), Image.LANCZOS), (1024, 0))
    sheet.save(ASSETS / f"textures/who_{who}.jpg", quality=86)
    if tex("opacity"):
        a = np.array(Image.open(tex("opacity")).convert("RGBA").resize((512, 512), Image.LANCZOS)); solid = a[..., 3] > 128
        a[a[..., 3] < 8, :3] = a[solid][:, :3].mean(0)                 # so that mipmaps do not bleed the background in
        Image.fromarray(a).save(ASSETS / f"textures/whoh_{who}.png", optimize=True)


rigs = {who: person(who, folder) for who, folder in CAST.items()}
P = {}
for s in "mf":
    P[f"stand_{s}"] = clip(f"{s}_idle_neutral_01", [.3]); P[f"wait_{s}"] = clip(f"{s}_idle_waiting_01", [.45]); P[f"umbrella_{s}"] = clip(f"{s}_umbrella_idle_01", [.3])
    P[f"walk_{s}"] = clip(f"{s}_walk_neutral_01", "stride"); P[f"walk_umbrella_{s}"] = arms(P[f"walk_{s}"], P[f"umbrella_{s}"], spine=False)
    P[f"sit_{s}"] = clip(f"{s}_sit_chair_idle_neutral_01", [.4]); P[f"table_{s}"] = clip(f"{s}_sit_table_idle_neutral_01", [.4])
    P[f"work_{s}"] = arms(P[f"stand_{s}"], clip(f"{s}_cell_phone_textmessage", [.5]))
(OUT / "people.json").write_text(json.dumps({"rigs": rigs, "poses": P}, separators=(",", ":")) + "\n")
print("POSES", list(P))
