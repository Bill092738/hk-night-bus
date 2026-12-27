"""A small furnished flat: rooms, furniture and their light, path traced with Cycles.

  blender -b --python-exit-code 1 --python blender/build_room.py -- SRC look [VIEW ...]     pictures of it into SRC/look
  blender -b --python-exit-code 1 --python blender/build_room.py -- SRC bake [SAMPLES]      the model, its light and its reflections

SRC holds the borrowed models, SRC/models/NAME (see scripts/make_room_textures.py). Needs Blender from blender.org and a graphics card.
Measures as in Flat.cs: x = 0 is the middle of the bay, z = 0 the wall of the street, the floor is at y = 0."""
import json, math, pathlib, sys
sys.path.insert(0, str(pathlib.Path(__file__).parent))
import bpy
from mathutils import Vector
import room_kit as k
import room_life as life
from room_kit import add, box, books, curve, drape, front, garment, lathe, loft, pillow, place, project, quad, rounded, tube, wall, P

ARGS = sys.argv[sys.argv.index("--") + 1:]; SRC = pathlib.Path(ARGS[0]); ROOT = pathlib.Path(__file__).resolve().parents[1]; TEX = ROOT / "assets/textures"

# name: picture, tint, metres it covers, roughness (or how much of the picture's), metal, how deep its relief is, glow
MATERIALS = {
    "floor": ("floor", (1, 1, 1), (1.5, 1.5), .80, 0, .8), "teak": ("teak", (1, 1, 1), (1.1, 1.1), .85, 0, .6), "oak": ("oak", (1.1, 1.08, 1.02), (1, 1), .85, 0, .6), "wall": ("wall", (1, 1, 1), (1.1, 1.1), 1, 0, .7),
    "ceiling": ("wall", (1.03, 1.03, 1.03), (1.1, 1.1), 1, 0, .4), "clay": ("wall", (.70, .56, .42), (1.1, 1.1), .9, 0, 1), "steel": ("steel", (1, 1, 1), (.7, .7), 1, 1, .5), "marble": ("marble", (.75, .74, .72), (.6, .6), .35, 0, .3),
    "tile": ("tile", (1, 1, 1), (.75, .75), 1, 0, 1), "sticks": ("sticks", (1, 1, 1), (.53, .58), 1, 0, 1), "blue": ("blue", (1, 1, 1), (.80, .80), 1, 0, 1), "rug": ("rug", (1, 1, 1), (1, 1), 1, 0, 1), "picture": ("picture", (1, 1, 1), (1, 1), 1, 0, 0),
    "duvet": ("linen", (1.02, 1.0, .95), (.34, .34), 1, 0, 1), "sheet": ("linen", (.98, .99, .98), (.30, .30), 1, 0, .8), "throw": ("cotton", (.92, .62, .42), (.45, .45), 1, 0, 1), "cushion": ("weave", (1, 1, 1), (.16, .16), 1, 0, 1), "seat": ("wool", (1, .97, .90), (.30, .30), 1, 0, 1),
    "cloth0": ("linen", (.10, .13, .20), (.3, .3), 1, 0, 1), "cloth1": ("linen", (.95, .92, .86), (.3, .3), 1, 0, 1), "cloth2": ("wool", (.42, .27, .16), (.3, .3), 1, 0, 1), "cloth3": ("wool", (.26, .30, .24), (.3, .3), 1, 0, 1), "cloth4": ("linen", (.50, .60, .70), (.3, .3), 1, 0, 1), "cloth5": ("wool", (.10, .095, .095), (.3, .3), 1, 0, 1), "towel": ("cotton", (1.7, 2.3, 3.2), (.4, .4), 1, 0, 1),
    "cream": (None, (.70, .655, .555), None, .38, 0, 0), "white": (None, (.74, .73, .70), None, .35, 0, 0), "ceramic": (None, (.78, .765, .72), None, .10, 0, 0), "black": (None, (.018, .018, .019), None, .38, 0, 0), "blackglass": (None, (.006, .006, .007), None, .05, 0, 0),
    "dark": (None, (.012, .011, .010), None, .8, 0, 0), "brass": (None, (.70, .47, .20), None, .26, 1, 0), "chrome": (None, (.72, .72, .71), None, .09, 1, 0), "steel_plain": (None, (.56, .55, .53), None, .24, 1, 0), "mirror": (None, (.86, .87, .86), None, .02, 1, 0),
    "slat": (None, (.10, .052, .026), None, .45, 0, 0), "cord": (None, (.30, .26, .20), None, .9, 0, 0), "plastic": (None, (.60, .59, .56), None, .45, 0, 0), "paperroll": (None, (.78, .77, .74), None, .95, 0, 0), "pages": (None, (.62, .56, .44), None, .95, 0, 0),
    "yellow": (None, (.72, .38, .03), None, .15, 0, 0), "red": (None, (.50, .045, .02), None, .16, 0, 0), "green": (None, (.07, .17, .11), None, .2, 0, 0), "sage": (None, (.33, .37, .28), None, .4, 0, 0),
    "book0": (None, (.045, .08, .14), None, .6, 0, 0), "book1": (None, (.36, .09, .05), None, .6, 0, 0), "book2": (None, (.10, .16, .11), None, .6, 0, 0), "book3": (None, (.64, .58, .47), None, .6, 0, 0), "book4": (None, (.42, .24, .07), None, .6, 0, 0), "book5": (None, (.06, .055, .055), None, .55, 0, 0),
    "paint": ("paint", (.055, .165, .36), (.6, .6), .9, 0, .16), "leafpaint": ("paint", (.76, .72, .62), (.6, .6), .9, 0, .14), "door_card": ("door", (1, 1, 1), (1, 1), 1, 0, 0), "art": ("art", (1, 1, 1), (1, 1), 1, 0, 0), "clockface": (None, (.80, .78, .72), None, .3, 0, 0), "umbrella": (None, (.03, .06, .045), None, .6, 0, 0),
    "bear": ("plush", (.60, .36, .20), (.10, .10), 1, 0, 1), "cream_plush": ("plush", (1.05, .92, .74), (.10, .10), 1, 0, 1), "hare": ("plush", (.92, .90, .90), (.10, .10), 1, 0, 1), "pinkish": (None, (.50, .20, .17), None, .7, 0, 0), "scarf": ("wool", (.75, .12, .07), (.15, .15), 1, 0, 1), "stripes": ("stripes", (1, 1, 1), (1, 1), 1, 0, 1), "round": ("cotton", (.62, .95, .95), (.3, .3), 1, 0, 1),
    "glass": (None, (.55, .60, .60), None, .02, 0, 0), "water": (None, (.75, .85, .88), None, .03, 0, 0),
    # What shines, and by which switch: see LAMP_OF.
    "paper": ("paper", (1, .87, .68), (1, 1), 1, 0, 0, 9), "down": (None, (1, .88, .72), None, 1, 0, 0, 30), "led_kitchen": (None, (1, .82, .60), None, 1, 0, 0, 24), "paper_bed": ("paper", (1, .80, .56), (1, 1), 1, 0, 0, 9), "mood": (None, (1, .42, .17), None, 1, 0, 0, 34), "moon": ("moon", (1, .74, .44), (1, 1), 1, 0, 0, 7),
    "paper_table": ("paper", (1, .84, .62), (1, 1), 1, 0, 0, 11), "down_table": (None, (1, .84, .62), None, 1, 0, 0, 26), "bathlamp": (None, (1, .88, .72), None, 1, 0, 0, 90), "led_bath": (None, (1, .82, .60), None, 1, 0, 0, 24), "led_closet": (None, (1, .82, .60), None, 1, 0, 0, 24), "down_closet": (None, (1, .88, .72), None, 1, 0, 0, 30),
}
LAMP_OF = {"paper": 0, "down": 0, "led_kitchen": 1, "paper_bed": 2, "mood": 3, "moon": 3, "paper_table": 4, "down_table": 4, "bathlamp": 5, "led_bath": 5, "led_closet": 6, "down_closet": 6}
k.SIZE.update({n: m[2] for n, m in MATERIALS.items() if m[2]})
A, B, C = -1.33, 1.60, 2.86                           # the walls left and right, the ceiling
LEDGE, RIGHT, SIT, TOP, GLASS = -.10, 1.20, .46, 2.40, .92    # the box in the window: where it begins, its right side, seat, ceiling, and the wall under the glass
PART, BEHIND, BACK = -3.40, -3.49, -5.50; WAY = (-.46, .26, 2.05); CLOSET, WET = .42, .51; DOOR, BATH = -1.90, 1.00


def material(name, m):
    pic, tint, _, rough, metal, relief, glow = (*m, 0)[:7]; q = bpy.data.materials.new(name); q.use_nodes = True; t = q.node_tree; b = t.nodes["Principled BSDF"]; b.inputs["Metallic"].default_value = metal
    if glow: b.inputs["Emission Color"].default_value = (*tint, 1); b.inputs["Emission Strength"].default_value = glow
    if not pic: b.inputs["Base Color"].default_value = (*tint, 1) if not glow else (0, 0, 0, 1); b.inputs["Roughness"].default_value = rough; return q
    png = TEX / f"room_{pic}.png"; c = t.nodes.new("ShaderNodeTexImage"); c.image = bpy.data.images.load(str(png if png.exists() else TEX / f"room_{pic}.jpg")); mul = t.nodes.new("ShaderNodeVectorMath"); mul.operation = "MULTIPLY"; mul.inputs[1].default_value = tint
    t.links.new(c.outputs[0], mul.inputs[0]); t.links.new(mul.outputs[0], b.inputs["Emission Color" if glow else "Base Color"])
    if png.exists(): t.links.new(c.outputs[1], b.inputs["Alpha"])
    n = t.nodes.new("ShaderNodeTexImage"); n.image = bpy.data.images.load(str(TEX / f"room_{pic}_n.jpg")); n.image.colorspace_settings.name = "Non-Color"; s = t.nodes.new("ShaderNodeSeparateColor"); t.links.new(n.outputs[0], s.inputs[0])
    r = t.nodes.new("ShaderNodeMath"); r.operation = "MULTIPLY"; r.inputs[1].default_value = rough; t.links.new(s.outputs[2], r.inputs[0]); t.links.new(r.outputs[0], b.inputs["Roughness"])
    if relief:
        j = t.nodes.new("ShaderNodeCombineColor"); j.inputs[2].default_value = 1; t.links.new(s.outputs[0], j.inputs[0]); t.links.new(s.outputs[1], j.inputs[1]); v = t.nodes.new("ShaderNodeNormalMap"); v.name = "relief"; v.inputs[0].default_value = relief; t.links.new(j.outputs[0], v.inputs[1]); t.links.new(v.outputs[0], b.inputs["Normal"])
    return q


def borrow(name, at, turn=(0, 0, 0), scale=1, only=None, stand=True, ratio=1, tint=(1, 1, 1), metal=0):
    """A model from Poly Haven. only: parts whose names contain this. It stands on its lowest point, over its middle."""
    before = set(bpy.data.objects); bpy.ops.import_scene.gltf(filepath=str(SRC / f"models/{name}/{name}.gltf")); new = [o for o in bpy.data.objects if o not in before]; got = []
    for o in new:
        if o.type != "MESH" or only and not any(s in o.name for s in ([only] if isinstance(only, str) else only)): continue
        o.data = o.data.copy(); o.data.transform(o.matrix_world); q = bpy.data.objects.new(name, o.data); bpy.context.collection.objects.link(q); q["group"] = "props"; got.append(q)
        for i, m in enumerate(o.data.materials):
            stem = m.name.split(".")[0]; own = next((n for n in PICTURES[name] if n[0] == stem), None); mine = f"p_{own[1]}{'' if tint == (1, 1, 1) else '_t'}" if own else "plastic"
            if mine not in bpy.data.materials: MATERIALS[mine] = ("p_" + own[1], tint, (1, 1), 1, metal, 1); material(mine, MATERIALS[mine])
            o.data.materials[i] = bpy.data.materials[mine]
        if ratio < 1:
            d = q.modifiers.new("d", "DECIMATE"); d.ratio = ratio; bpy.context.view_layer.objects.active = q; bpy.ops.object.select_all(action="DESELECT"); q.select_set(True); bpy.ops.object.modifier_apply(modifier="d")
    for o in new: bpy.data.objects.remove(o)
    pts = [v.co for o in got for v in o.data.vertices]; lo = [min(p[i] for p in pts) for i in range(3)]; hi = [max(p[i] for p in pts) for i in range(3)]
    place(got, (-(lo[0] + hi[0]) / 2, -lo[2] if stand else -(lo[2] + hi[2]) / 2, (lo[1] + hi[1]) / 2)); return place(got, at, turn, scale)


def pictures():
    """Which picture of make_room_textures.py belongs to which material of a borrowed model."""
    out = {}
    for f in (SRC / "models").glob("*/*.gltf"): out[f.stem] = [(m["name"], f.stem + ("" if i == 0 else str(i))) for i, m in enumerate(json.loads(f.read_text())["materials"]) if "baseColorTexture" in m.get("pbrMetallicRoughness", {})]
    return out


# =========================================================================================================== the rooms

def shell():
    quad((A, 0, LEDGE), (B, 0, LEDGE), (B, 0, PART), (A, 0, PART), "floor", 1, "z"); quad((A, 0, PART), (CLOSET, 0, PART), (CLOSET, 0, BACK), (A, 0, BACK), "floor", 1, "z"); quad((CLOSET, 0, PART), (B, 0, PART), (B, 0, BEHIND + .04), (CLOSET, 0, BEHIND + .04), "floor", 1, "z")
    quad((WET, .004, BEHIND + .04), (B, .004, BEHIND + .04), (B, .004, BACK), (WET, .004, BACK), "blue"); quad((A, C, BACK), (B, C, BACK), (B, C, LEDGE), (A, C, LEDGE), "ceiling", 6)
    # The plaster stops where the frames of the doors begin.
    wall("x", A, BACK, LEDGE, 0, C, 1, "wall"); wall("x", B, BEHIND, LEDGE, 0, C, -1, "wall", [(DOOR - .36, DOOR + .36, 0, 2.05)]); wall("z", BACK, A, CLOSET, 0, C, 1, "wall")
    wall("z", PART, A, B, 0, C, 1, "wall", [(WAY[0], WAY[1], 0, WAY[2]), (BATH - .36, BATH + .36, 0, 2.05)]); wall("z", BEHIND, A, CLOSET, 0, C, -1, "wall", [(WAY[0], WAY[1], 0, WAY[2])]); wall("x", CLOSET, BACK, BEHIND, 0, C, -1, "wall")
    # The bathroom: fine clay plaster, sticks behind the pan.
    wall("x", WET, BACK, BEHIND, 0, C, 1, "clay"); wall("x", B, BACK, BEHIND, 0, C, -1, "clay"); wall("z", BEHIND, WET, B, 0, C, -1, "clay", [(BATH - .36, BATH + .36, 0, 2.05)])
    wall("z", BACK, WET, B, 2.40, C, 1, "clay")
    # The box in the window, and the wall round it.
    wall("z", LEDGE, A, B, 0, C, -1, "wall", [(A, RIGHT, SIT, TOP)]); wall("x", A, LEDGE, GLASS, SIT, TOP, 1, "wall"); wall("x", RIGHT, LEDGE, GLASS, SIT, TOP, -1, "wall"); quad((A, TOP, LEDGE), (RIGHT, TOP, LEDGE), (RIGHT, TOP, GLASS + .08), (A, TOP, GLASS + .08), "ceiling", 3)
    wall("z", GLASS, A, RIGHT, SIT, .98, -1, "wall"); wall("z", GLASS, A, RIGHT, 2.33, TOP, -1, "wall")
    # Between this house and the next is a gap of two centimetres, and the walls in here have no backs.
    for u, v in ((-1.53, A), (RIGHT, 1.56)): wall("z", -.02, u, v, -.17, C, 1, "dark")
    # Boards along the feet of the walls, and the frames of the two openings.
    def skirt(axis, at, u0, u1, way): box(*((at, at + way * .012, 0, .075, u0, u1) if axis == "x" else (u0, u1, 0, .075, at, at + way * .012)), "white", .002, skip="d")
    skirt("x", B, DOOR + .425, -.62, -1); skirt("x", B, PART, DOOR - .425, -1); skirt("z", PART, WAY[1] + .06, BATH - .36, 1); skirt("z", PART, BATH + .36, B, 1); skirt("z", BACK, -.76, CLOSET, 1); skirt("x", CLOSET, BACK, BEHIND, -1)
    for x in WAY[:2]: s = 1 if x > 0 else -1; box(x - .012 * (s < 0) * -1 - (.012 if s > 0 else 0), x + s * .055, 0, WAY[2] + .055, BEHIND - .012, PART + .012, "teak", .002, "y", skip="d")
    box(WAY[0], WAY[1], WAY[2] - .012, WAY[2] + .055, BEHIND - .012, PART + .012, "teak", .002, "x")
    for s in (-1, 1): box(BATH + s * .31, BATH + s * .36, 0, 2.05, BEHIND, PART + .015, "teak", .0015, "y", skip="d"); box(BATH + s * .294, BATH + s * .31, .034, 1.984, PART - .036, PART - .020, "teak", 0, "y")
    box(BATH - .36, BATH + .36, 2.0, 2.05, BEHIND, PART + .015, "teak", .0015); box(BATH - .31, BATH + .31, 1.984, 2.0, PART - .036, PART - .020, "teak", 0); box(BATH - .31, BATH + .31, 0, .034, BEHIND, PART + .012, "marble", .003, skip="d")


def window():
    """The sill; frame, sashes and blind are in room_life.py."""
    box(A, RIGHT, .955, .985, GLASS - .055, GLASS + .045, "teak", .004); life.window(A, RIGHT, GLASS); life.blind(A, RIGHT, GLASS)


def bed():
    """The ledge drawn out into the room: three wide drawers under a board, and a mattress over the whole of it."""
    f = -.60; box(A, B, SIT - .035, SIT, f - .025, LEDGE + .004, "teak", .004,skip=""); box(A, RIGHT, SIT - .035, SIT - .001, LEDGE, GLASS, "teak", 0, skip="dlrbf")
    box(A, B, 0, .06, f + .045, LEDGE, "dark", 0, skip="dlrb"); n = 3; w = (B - A) / n
    r = k.random.Random(8)
    for i in range(n):
        x = A + i * w; a, b, y0, y1, z0, z1 = x + .016, x + w - .016, .075, .30, f, f + .43; name = f"drawer{i}"
        d = front(x, x + w, .062, SIT - .037, f, "teak", "b", grain="along", bar=(x + w / 2 - .11, x + w / 2 + .11, .335)) + [box(a, a + .012, y0, y1, z0, z1, "oak", .001, "z"), box(b - .012, b, y0, y1, z0, z1, "oak", .001, "z"), box(a, b, y0, y1, z1 - .012, z1, "oak", .001), box(a + .012, b - .012, y0, y0 + .008, z0, z1 - .012, "oak", 0)]
        X = a + .03
        while X + .23 < b:                                    # blankets and towels, rolled and folded
            h = y0 + .010
            for _ in range(r.randint(2, 3)): t = r.uniform(.035, .055); d.append(box(X, X + .22, h, h + t, z0 + .04, z1 - .03, r.choice(["cloth0", "cloth1", "cloth2", "cloth3", "cloth4", "towel", "sheet"]), .016, seg=4)); h += t - .002
            X += .245
        life.part(name, d, fine=.10); life.fixture(name, "Toggle", [x, .06, f - .06], [x + w, SIT, f + .02], [["拉開抽屜", "Open the drawer"], ["推回抽屜", "Shut the drawer"]], ["drawer_open", "drawer_shut"], [life.move(name, slide=(0, 0, -.33))], .75, 1.9)
    box(A, B, .06, .064, f, LEDGE, "dark", 0, skip="lrbf")
    # A low back at the head, open like a shelf.
    x0, x1 = A, A + .15; box(x0, x1, .955, .98, -.58, GLASS - .055, "teak", .003, "z"); box(x0, x1, SIT, .70, -.58, GLASS - .055, "teak", .002, "z"); box(x0, x0 + .012, .70, .955, -.58, GLASS - .055, "teak", 0, "z", skip="l"); box(x1 - .02, x1, .70, .74, -.58, GLASS - .055, "teak", .002, "z")
    for z in (-.58, -.02, .46, GLASS - .073): box(x0, x1, .70, .955, z, z + .018, "teak", .0015, "y")
    m0, m1, z0, z1 = A + .165, RIGHT - .02, -.55, GLASS - .06; mattress = box(m0, m1, SIT, SIT + .17, z0, z1, "sheet", .045, seg=5); project(mattress, "sheet")
    floor_ = box(A - .1, B + .1, SIT - .30, SIT + .001, f - .02, GLASS, "dark", .01); sides = [box(RIGHT, RIGHT + .2, SIT, 1.4, LEDGE, GLASS, "dark", 0), box(A - .2, A + .15, SIT, 1.4, -.6, GLASS, "dark", 0), box(A, B, SIT, 1.4, GLASS - .055, GLASS + .1, "dark", 0)]
    duvet = drape("duvet", -.50, RIGHT - .035, -.84, GLASS - .075, SIT + .20, 104, 104, [mattress, floor_, *sides], "duvet", 60, .030, 14, .008, uv=k.SIZE["duvet"], shrink=-.03)
    again = drape("throw", .46, 1.02, -.90, GLASS - .09, SIT + .30, 46, 112, [duvet], "throw", 60, .007, 4, .010, uv=k.SIZE["throw"], shrink=-.04)
    for q in (floor_, *sides): bpy.data.objects.remove(q)
    for q in (mattress, duvet, again): q.modifiers.clear()
    top = SIT + .17; x = A + .175
    for z, t in ((-.16, 3), (.46, -4)): place(pillow(.44, .62, "sheet", 7, uv=k.SIZE["sheet"]), (x + .16, top + .165, z), (0, t, 0)); 
    for q, (z, t) in zip([o for o in bpy.data.objects if o.name.startswith("pillow")], ((-.16, 3), (.46, -4))): place(q, (0, 0, 0), (0, 0, -62), 1, (x + .16, top + .165, z))
    for z, t, s in ((-.10, 14, .36), (.42, -10, .38)): q = pillow(s, s, "cushion", 9, uv=k.SIZE["cushion"]); place(q, (x + .34, top + .15, z), (0, t, -56))


def lights():
    # The paper lantern over the middle of the room: ribs of wire, open at the foot.
    x, y, z = .28, 2.22, -1.02; R, H, n = .235, .155, 61; prof = []
    for i in range(n): a = math.radians(-66 + 138 * i / (n - 1)); rib = .0035 * abs(math.sin(15 * math.pi * i / (n - 1))); prof.append(((R + rib) * math.cos(a) ** .82, H * math.sin(a) / math.sin(math.radians(72))))
    lathe(prof, (x, y, z), "paper", 64, uv=True); r0 = prof[0][0]; r1 = prof[-1][0]
    lathe([(0, prof[0][1] + .02), (r0 * .72, prof[0][1] + .02)], (x, y, z), "down", 40)
    for r, h in ((r0, prof[0][1]), (r1, prof[-1][1])): tube([(x + r * math.cos(t * math.pi / 24), y + h, z + r * math.sin(t * math.pi / 24)) for t in range(49)], .003, "white", 6, caps=False)
    for t in range(3): a = t * 2.094; tube([(x, y + prof[-1][1] + .02, z), (x + r1 * math.cos(a), y + prof[-1][1], z + r1 * math.sin(a))], .0015, "white", 5)
    tube([(x, y + prof[-1][1] + .02, z), (x, C - .03, z)], .0025, "cord", 6); lathe([(0, -.032), (.045, -.030), (.055, -.018), (.056, 0)], (x, C, z), "white", 32)
    # Along the wall over the bed, and the lamp at the head of it.
    lathe([(0, 0), (.050, 0), (.052, .006), (.050, .014), (.010, .018), (.008, .055), (0, .055)], (A + .075, .98, -.30), "brass", 32); lathe([(.062, .05), (.066, .09), (.056, .15), (.030, .175), (0, .178)], (A + .075, .98, -.30), "paper_bed", 40, uv=True)


def kitchen():
    """An L of steel tops over teak fronts: sink and hob on the wall, and an arm into the room with two stools."""
    H, D = .90, .60; x1 = A + D; back = PART; arm0, arm1, end = -1.98, -1.46, .20; t = .035
    # Fronts and sides. The arm is open to the kitchen; towards the room its side is one board.
    box(A, x1 - .06, 0, .09, back, arm0, "dark", 0, skip="dlb"); box(A, end - .03, 0, .09, arm0 + .05, arm1 - .27, "dark", 0, skip="dl")
    for z0, z1, what in ((back + .002, -3.02, "d3"), (-3.02, -2.44, "d2"), (-2.44, arm0, "door")):
        if what == "door": front(z0, z1, .09, H - t - .004, x1 - .018, "teak", "r", knob=(z0 + .035, .72))
        else:
            ys = [.09, .36, .62, H - t - .004] if what == "d3" else [.09, .50, H - t - .004]
            for a, b in zip(ys, ys[1:]): front(z0, z1, a, b, x1 - .018, "teak", "r", grain="along", knob=((z0 + z1) / 2, b - .06))
    box(A, x1 - .02, .09, H - t, back, back + .002, "teak", 0, skip="lbdu")
    for a, b, kn in ((x1 + .02, -.24, -.29), (-.24, end - .025, -.19)): front(a, b, .09, H - t - .004, arm0 + .018, "teak", "b", knob=(kn, .72))
    box(end - .022, end, 0, H - t, arm0 + .002, arm1 - .20, "teak", .002, "y", skip="d"); box(A, end - .022, 0, H - t, arm1 - .222, arm1 - .20, "cream", .002, "y", skip="dl")
    for i in range(24): x = A + .03 + i * .0625; box(x, x + .045, .075, H - t - .004, arm1 - .201, arm1 - .192, "cream", .004, "y", skip="b")        # upright ribs on the side of the stools
    # Tops: steel with a rounded edge, cut open for the sink.
    sx0, sx1, sz0, sz1 = A + .12, x1 - .075, -2.50, -2.06; top = H
    for a in ((A, sx0, back, arm0), (sx1, x1 + .012, back, arm0), (sx0, sx1, back, sz0), (sx0, sx1, sz1, arm0)): box(a[0], a[1], top - t, top, a[2], a[3], "steel", 0, "z", skip=("l" if a[0] == A else "") + ("b" if a[2] == back else "") + ("f" if a[3] == arm0 else ""))
    slab = loft([[(x + (A + end) / 2, y, z + (arm0 + arm1) / 2) for x, z in rounded(end + .012 - A, arm1 - arm0, r, 8)] for y, r in ((top - t, .030), (top - .004, .030), (top - .0012, .029), (top, .026))], "steel"); project(slab, "steel", "x")
    # The basin, pressed out of one sheet, with its drain and a tap.
    cx, cz = (sx0 + sx1) / 2, (sz0 + sz1) / 2; w, d = sx1 - sx0, sz1 - sz0; ring = lambda e, y, r: [(cx + x, y, cz + z) for x, z in rounded(w - e, d - e, r, 8)]
    loft([ring(-.024, top + .0015, .05), ring(-.004, top + .002, .045), ring(.004, top - .003, .045), ring(.010, top - .02, .045), ring(.022, top - .165, .05), ring(.050, top - .185, .05), ring(.12, top - .190, .05), ring(w - .08, top - .194, .02)], "steel_plain", (False, True))
    lathe([(.036, 0), (.034, .003), (.026, .001), (.024, -.004), (0, -.004)], (cx, top - .1925, cz), "chrome", 28); lathe([(0, .001), (.016, .001), (.018, -.002)], (cx, top - .1925, cz), "dark", 16)
    f = (A + .062, top, cz + .02); lathe([(.026, 0), (.026, .006), (.019, .010), (.018, .10), (.0155, .108), (0, .108)], f, "steel_plain", 28); tube(curve([(f[0], top + .09, f[2]), (f[0], top + .28, f[2]), (f[0] + .03, top + .37, f[2]), (f[0] + .105, top + .405, f[2]), (f[0] + .175, top + .355, f[2]), (f[0] + .19, top + .285, f[2])], 10), .0115, "steel_plain", 16); lathe([(.0145, 0), (.0155, .03), (.0135, .055), (0, .055)], (f[0] + .19, top + .235, f[2]), "steel_plain", 20)
    sp = (f[0] + .19, f[2]); life.tap_and_stream("sink", [["開水龍頭", "Turn on the tap"], ["關水龍頭", "Turn off the tap"]], [tube([(f[0], top + .07, f[2] + .012), (f[0] + .006, top + .075, f[2] + .080)], [.0075, .0055], "steel_plain", 12), lathe([(.0125, 0), (.0125, .012), (.010, .015), (0, .015)], (f[0], top + .07, f[2] + .012), "steel_plain", 20, turn=(90, 0, 0))], (f[0], top + .07, f[2]), (0, 0, 1), 52,
        [f[0] - .04, top, f[2] - .06], [f[0] + .24, top + .42, f[2] + .11], [(sp[0], top + .236, sp[1]), (sp[0], top + .10, sp[1]), (sp[0], top - .05, sp[1]), (sp[0], top - .190, sp[1])], .0062, "water")
    # The hob: two rings under iron stars.
    hx, hz = A + .31, -2.86; hob = loft([[(hx + x, y, hz + z) for x, z in rounded(q, p, .018, 6)] for y, q, p in ((top, .43, .62), (top + .006, .43, .62), (top + .008, .425, .615))], "steel_plain")
    for s in (-1, 1):
        c = (hx - .02, top + .008, hz + s * .145)
        lathe([(.066, 0), (.064, .004), (.048, .006), (.046, .014), (.040, .016), (0, .016)], c, "black", 36); lathe([(.030, .016), (.030, .024), (.026, .027), (0, .028)], c, "steel_plain", 28)
        for i in range(4): a = math.radians(45 + 90 * i); tube([(c[0] + .035 * math.cos(a), top + .040, c[2] + .035 * math.sin(a)), (c[0] + .105 * math.cos(a), top + .040, c[2] + .105 * math.sin(a)), (c[0] + .112 * math.cos(a), top + .009, c[2] + .112 * math.sin(a))], .0045, "black", 8)
        tube([(c[0] + .107 * math.cos(math.radians(45 + 90 * i)), top + .037, c[2] + .107 * math.sin(math.radians(45 + 90 * i))) for i in range(5)], .004, "black", 8, caps=False)
        place(lathe([(.017, 0), (.017, .012), (.014, .016), (0, .016)], (hx + .175, top + .008, hz + s * .05), "black", 20), (0, 0, 0))
    # Tiles up to the cupboards, a rail with what one needs.
    wall("x", A + .006, back, -1.46, top, 1.62, 1, "tile"); box(A, A + .008, top, 1.622, -1.462, -1.455, "white", 0); wall("z", back + .006, A, WAY[0] - .056, top, 1.62, 1, "tile"); box(WAY[0] - .062, WAY[0] - .055, 0, 1.622, back, back + .010, "teak", 0)
    rail = A + .045; tube([(rail, 1.42, -2.56), (rail, 1.42, -1.62)], .006, "steel_plain", 12)
    for z in (-2.54, -1.64): tube([(A, 1.42, z), (rail, 1.42, z)], .005, "steel_plain", 10); lathe([(.014, 0), (.014, .004), (0, .005)], (A + .006, 1.42, z), "steel_plain", 20, turn=(0, 0, -90))
    def hang(z, long, r): tube(curve([(rail + .006, 1.425, z), (rail, 1.434, z), (rail - .008, 1.424, z), (rail + .004, 1.40, z)], 4), .0016, "steel_plain", 6); tube([(rail + .004, 1.405, z), (rail + .004, 1.40 - long, z)], [.0055, r], "teak" if r > .004 else "steel_plain", 10)
    hang(-2.02, .10, .006); tube([(rail + .004, 1.30, -2.02), (rail + .004, 1.17, -2.02)], .003, "steel_plain", 8); lathe([(0, 0), (.020, .003), (.034, .014), (.038, .030)], (rail + .025, 1.135, -2.02), "steel_plain", 24)
    hang(-1.93, .10, .006); tube([(rail + .004, 1.30, -1.93), (rail + .004, 1.21, -1.93)], .003, "steel_plain", 8); box(rail + .002, rail + .005, 1.11, 1.21, -1.965, -1.895, "steel_plain", .001)
    hang(-1.84, .11, .0055)
    for i in range(6): a = i * math.pi / 6; tube(curve([(rail + .004, 1.29, -1.84), (rail + .004 + .024 * math.cos(a), 1.21, -1.84 + .024 * math.sin(a)), (rail + .004 + .016 * math.cos(a), 1.14, -1.84 + .016 * math.sin(a)), (rail + .004, 1.125, -1.84), (rail + .004 - .016 * math.cos(a), 1.14, -1.84 - .016 * math.sin(a)), (rail + .004 - .024 * math.cos(a), 1.21, -1.84 - .024 * math.sin(a)), (rail + .004, 1.29, -1.84)], 4), .0009, "steel_plain", 5)
    # A steel tray on the rail with four yellow cups.
    box(A + .02, A + .115, 1.245, 1.249, -2.50, -2.16, "steel_plain", .001); [tube([(x, y, -2.50), (x, y, -2.16)], .002, "steel_plain", 6) for x, y in ((A + .115, 1.28), (A + .02, 1.28))]; [tube([(rail, 1.42, z), (A + .02, 1.25, z), (A + .115, 1.25, z), (A + .115, 1.28, z)], .002, "steel_plain", 6) for z in (-2.495, -2.165)]
    for i in range(4): c = (A + .068, 1.249, -2.455 + i * .083); lathe([(0, .004), (.022, .002), (.024, 0), (.030, .010), (.034, .035), (.034, .062), (.0315, .062), (.0305, .012), (0, .008)], c, "yellow", 28); tube(curve([(c[0] + .032, c[1] + .050, c[2]), (c[0] + .054, c[1] + .046, c[2]), (c[0] + .050, c[1] + .022, c[2]), (c[0] + .031, c[1] + .016, c[2])], 5), .0036, "yellow", 8)
    # Cupboards to the ceiling with the hood under them, and light under both.
    u, low = A + .34, 1.62; hz0, hz1 = -3.17, -2.55
    box(A, u - .018, low, 2.50, back, -1.60, "cream", 0, skip="lbu"); box(A, u, 2.50, C, back, -1.60, "wall", 0, skip="lbu"); box(A, u, low - .006, low, back, -1.60, "teak", .001, "z")
    for z0, z1 in ((back + .002, hz0), (hz1, -2.075), (-2.075, -1.60)): front(z0, z1, low + .002, 2.498, u - .018, "cream", "r")
    front(hz0, hz1, low + .17, 2.498, u - .018, "cream", "r"); box(A, A + .45, low + .012, low + .165, hz0 + .003, hz1 - .003, "steel", .004, "z", skip="l"); box(A + .05, A + .42, low + .004, low + .013, hz0 + .05, hz1 - .05, "dark", .001); box(A + .449, A + .4515, low + .06, low + .11, -2.93, -2.79, "blackglass", 0)
    box(A + .05, A + .062, low - .013, low - .006, hz1 + .03, -1.63, "led_kitchen", 0); box(A + .43, A + .438, low + .006, low + .011, hz0 + .12, hz1 - .12, "led_kitchen", 0)
    # What stands on the tops.
    kn = [box(A + .055, A + .145, top, top + .19, -3.345, -3.255, "teak", .004, "y")]
    for i in range(5): kn.append(box(A + .068 + (i % 3) * .026, A + .082 + (i % 3) * .026, top + .19, top + .275 - .01 * i, -3.325 + (i // 3) * .035, -3.303 + (i // 3) * .035, "black", .003))
    place(kn, (0, 0, 0), (0, 0, 9), 1, (A + .055, top, -3.3))
    for i, m in enumerate(("ceramic", "sage", "ceramic")): lathe([(0, 0), (.030, 0), (.034, .006), (.034, .072), (.030, .080), (0, .080)], (A + .055 + i * .004, top, -3.19 + i * .078), m, 28); lathe([(.031, .080), (.031, .094), (.026, .098), (0, .098)], (A + .055 + i * .004, top, -3.19 + i * .078), "teak", 28)
    pot = (hx - .02, top + .046, hz - .145); lathe([(0, 0), (.092, 0), (.103, .010), (.106, .095), (.109, .098), (.109, .102), (.104, .103), (.070, .122), (.020, .128), (0, .128)], pot, "red", 48); lathe([(.010, .127), (.009, .136), (.019, .142), (.019, .150), (.012, .154), (0, .155)], pot, "red", 24)
    for s in (-1, 1): tube(curve([(pot[0] + s * .103, pot[1] + .075, pot[2] - .030), (pot[0] + s * .133, pot[1] + .078, pot[2] - .022), (pot[0] + s * .133, pot[1] + .078, pot[2] + .022), (pot[0] + s * .103, pot[1] + .075, pot[2] + .030)], 5), .0065, "red", 10)
    c = (A + .19, top, -1.72); loft([[(c[0] + x, y, c[2] + z) for x, z in rounded(.26 - e, .24 - e, .085 - e * .4, 8)] for y, e in ((top, .03), (top + .012, .006), (top + .10, 0), (top + .165, .010), (top + .195, .050), (top + .205, .13))], "white"); box(c[0] + .124, c[0] + .132, top + .045, top + .10, c[2] - .035, c[2] + .035, "blackglass", .003); tube(curve([(c[0], top + .19, c[2] - .10), (c[0], top + .225, c[2] - .06), (c[0], top + .225, c[2] + .06), (c[0], top + .19, c[2] + .10)], 6), .006, "steel_plain", 10)      # rice cooker
    borrow("wooden_cutting_board", (-.62, top, -1.70), (0, 8, 0), .72); borrow("food_lime_01", (-.66, top + .022, -1.69), (0, 40, 0), 1); borrow("lemon", (-.57, top + .022, -1.72), (0, 100, 0), 1)
    borrow("tea_set_01", (-.12, top, -1.72), (0, 24, 0), .62)
    lathe([(0, 0), (.052, 0), (.055, .004), (.055, .245), (.020, .245), (.018, .243)], (A + .075, top + .008, -2.0), "paperroll", 36); lathe([(.07, 0), (.07, .006), (.006, .008), (.006, .285), (.010, .290), (0, .298)], (A + .075, top, -2.0), "teak", 32)
    # A tea towel over the edge by the sink.
    v = []; n, m = 14, 26
    for i in range(n + 1):
        for j in range(m + 1): s = j / m * .40 - .045; z = -2.34 + .22 * i / n + .004 * math.sin(j * .5); X = x1 + .0165; w_ = .003 * math.sin(i * 1.3) * max(0, s + .02) * 8; v.append((X + .001 + w_, top - .004 - s, z) if s > .008 else (X - .008 + s if s > -.012 else X - .020 + (s + .012), top + .003, z))
    o = add("towel", v, [(i * (m + 1) + j, i * (m + 1) + j + 1, (i + 1) * (m + 1) + j + 1, (i + 1) * (m + 1) + j) for i in range(n) for j in range(m)], "towel", [(i / n * .22 / .4, j / m * .40 / .4) for i in range(n + 1) for j in range(m + 1)]); s = o.modifiers.new("s", "SOLIDIFY"); s.thickness = .0025; s.offset = 1
    d = bpy.context.evaluated_depsgraph_get(); o.data = bpy.data.meshes.new_from_object(o.evaluated_get(d)); o.modifiers.clear()
    for x, t in ((-.80, 12), (-.18, -18)): stool(x, -1.27, t)


def stool(x, z, turn):
    h = .64; g = [loft([[(a, y, b) for a, b in [(r * math.cos(2 * math.pi * i / 40), r * math.sin(2 * math.pi * i / 40)) for i in range(40)]] for r, y in ((.150, h), (.172, h + .006), (.180, h + .022), (.180, h + .040), (.170, h + .056), (.140, h + .064), (.07, h + .067))], "seat"), lathe([(0, h - .022), (.150, h - .022), (.157, h - .016), (.157, h), (.15, h + .002)], (0, 0, 0), "teak", 40)]
    for i in range(4): a = math.radians(45 + 90 * i); c, s = math.cos(a), math.sin(a); g.append(tube([(.115 * c, h - .015, .115 * s), (.172 * c, 0, .172 * s)], [.0145, .0095], "teak", 14))
    r = .152; g.append(tube([(r * math.cos(t * math.pi / 24), .225, r * math.sin(t * math.pi / 24)) for t in range(49)], .0065, "brass", 10, caps=False))
    back = [(.176 * math.cos(math.radians(a)), .176 * math.sin(math.radians(a))) for a in range(30, 151, 8)]                       # a low back towards the room
    g += [tube([(.13 * math.cos(math.radians(a)), h - .005, .13 * math.sin(math.radians(a))), (.178 * math.cos(math.radians(a)), h + .20, .178 * math.sin(math.radians(a)))], .007, "teak", 10) for a in (50, 130)]
    out = []
    for i, (a, b) in enumerate(back): e = min(1, 1.6 * math.sin(math.pi * (i + .35) / (len(back) - .3))); n_ = Vector((a, b)).normalized(); out.append([(a + n_.x * dx * e, h + .205 + dy * e, b + n_.y * dx * e) for dx, dy in [(.016 * math.cos(t * math.pi / 9), .052 * math.sin(t * math.pi / 9)) for t in range(18)]])
    g.append(loft(out, "seat")); place(g, (x, 0, z), (0, turn, 0))


def room():
    """What else stands between the bed and the door."""
    x0, x1, z0, z1 = -1.24, 1.30, -1.47, -.66; n = 40; v = [(x0 + (x1 - x0) * i / n, .010 + .0008 * math.sin(i * 1.1 + j), z0 + (z1 - z0) * j / 14) for i in range(n + 1) for j in range(15)]
    add("rug", v, [(i * 15 + j, i * 15 + j + 1, (i + 1) * 15 + j + 1, (i + 1) * 15 + j) for i in range(n) for j in range(14)], "rug", [(i / n, j / 14) for i in range(n + 1) for j in range(15)]); r = .010
    for a in ((x0, x0 + .001, 0, r, z0, z1), (x1 - .001, x1, 0, r, z0, z1), (x0, x1, 0, r, z0, z0 + .001), (x0, x1, 0, r, z1 - .001, z1)): box(*a, "pages", 0)
    # A slim cupboard for shoes by the door, and what lands on it.
    a, b, w, h = -1.50, -.70, B - .19, .92; box(w + .018, B, 0, .05, a, b, "dark", 0, skip="drfb"); box(w - .006, B, h - .022, h, a - .006, b + .006, "teak", .003, "z", skip="r"); [box(w + .018, B, .05, h - .022, z, z + .016, "cream", .001, "y", skip="r") for z in (a, b - .016)]
    for y0, y1 in ((.05, .47), (.47, h - .024)): front(a + .001, b - .001, y0, y1, w + .018, "cream", "l", knob=((a + b) / 2, y1 - .06))
    borrow("potted_plant_02", (B - .115, h, -.835), (0, 120, 0), .46); books(-1.27, -1.15, h, w + .05, .13, "z", -1, 4, (.17, .22)); lathe([(0, 0), (.045, 0), (.062, .012), (.064, .018), (.058, .014), (.040, .005), (0, .005)], (w + .085, h, -1.03), "ceramic", 40); tube([(w + .085 + .014 * math.cos(t * .4), h + .009, -1.03 + .014 * math.sin(t * .4)) for t in range(17)], .0012, "chrome", 6)
    # A round mirror with a brass edge over it.
    c = (B - .012, 1.52, -1.10); place(lathe([(0, 0), (.225, 0)], (0, 0, 0), "mirror", 72), c, (0, 0, 90)); tube([(c[0] - .002, c[1] + .229 * math.sin(t * math.pi / 36), c[2] + .229 * math.cos(t * math.pi / 36)) for t in range(73)], .0055, "brass", 10, caps=False)
    # The picture over the head of the bed.
    y0, y1, z0, z1 = 1.24, 1.80, -.12, .56; X = A + .022; add("picture", [(X, y0, z1), (X, y0, z0), (X, y1, z0), (X, y1, z1)], [(0, 1, 2, 3)], "picture", [(0, 0), (1, 0), (1, 1), (0, 1)])
    for q in ((y0 - .016, y0 + .002, z0 - .016, z1 + .016), (y1 - .002, y1 + .016, z0 - .016, z1 + .016), (y0, y1, z0 - .016, z0 + .002), (y0, y1, z1 - .002, z1 + .016)): box(A, A + .030, *q, "black", .0015, "z", skip="l")
    # Things on the shelf at the head.
    books(-.55, -.28, .74, A + .12, .10, "z", 1, 9, (.15, .20)); books(.02, .40, .74, A + .12, .10, "z", 1, 12, (.15, .20)); lathe([(0, 0), (.040, 0), (.060, .018), (.062, .034), (.058, .034), (.050, .014), (0, .008)], (A + .075, .74, .60), "sage", 40); life.part("duck", borrow("rubber_duck_toy", (A + .078, .98, .22), (0, 70, 0), .55), fine=9); life.fixture("duck", "Squeeze", [A + .02, .98, .16], [A + .14, 1.09, .28], [["捏一下", "Squeeze it"]] * 2, ["duck", ""], [life.move("duck", (A + .078, .98, .22), flat=(.16, -.34, .16))], .42, 2.6)
    # Air conditioner over the mirror; switch and sockets.
    y, z0, z1 = 2.30, -1.50, -.72; loft([[(B - e, yy, z) for e, yy in ((0, y + .27), (.15, y + .27), (.185, y + .255), (.20, y + .22), (.20, y + .075), (.185, y + .030), (.13, y), (0, y))] for z in (z0, z0 + .004, z1 - .004, z1)], "white"); box(B - .180, B - .10, y + .012, y + .020, z0 + .04, z1 - .04, "dark", 0); life.part("ac_flap", box(B - .190, B - .095, y + .001, y + .007, z0 + .035, z1 - .035, "white", .002)); life.fixture("aircon", "Toggle", [B - .21, y - .02, z0], [B, y + .28, z1], [["開冷氣", "Air conditioner on"], ["關冷氣", "Air conditioner off"]], ["ac_on", "ac_on"], [life.move("ac_flap", (B - .10, y + .006, 0), (0, 0, 1), 42)], 1.6, 2.4); box(B - .2015, B - .199, y + .085, y + .0875, z0, z1, "plastic", 0)
    tube([(B - .03, y + .02, z0 + .02), (B - .03, y + .02, z0 - .05), (B - .03, C, z0 - .05)], .018, "white", 12)
    life.switch("x", B, -2.40, 1.28, -1, [("lantern", 0, "主燈", "Lantern"), ("mood", 3, "氛圍燈", "Mood light")])
    [box(A, A + .014, 1.13, 1.215, z, z + .15, "white", .003, skip="l") for z in (-2.92,)]; life.switch("x", A, -1.535, 1.17, 1, [("kitchen", 1, "廚房燈", "Kitchen light")]); life.switch("z", PART, .4775, 1.28, 1, [("bathroom", 5, "浴室燈", "Bathroom light")]); life.switch("z", BEHIND, .345, 1.28, -1, [("closet", 6, "衣帽間燈", "Wardrobe light")])


def closet():
    """The small room at the back: an open wardrobe along the left wall, a tall mirror across from it."""
    d = A + .56; z0, z1, top = BACK, BEHIND - .02, 2.42; mid = -4.58
    box(A, d, 0, .07, z0, z1, "dark", 0, skip="dlb"); box(A, A + .012, .07, top, z0, z1, "oak", 0, "y", skip="l"); box(A, d, top, top + .022, z0, z1, "oak", .002, "z"); box(A, d, .07, .09, z0, z1, "oak", .002, "z")
    for z in (z0, mid - .011, z1 - .022): box(A, d, .07, top, z, z + .022, "oak", .002, "y")
    # Left bay: long things over two drawers. Right bay: shirts over shelves.
    box(A, d - .01, .52, .54, z0 + .022, mid - .011, "oak", .002, "z"); w = (mid - .011 - z0 - .022) / 2
    for i in range(2): a = z0 + .022 + i * w; front(a, a + w, .092, .306, d - .030, "oak", "r", grain="along", knob=(a + w / 2, .20)); front(a, a + w, .306, .518, d - .030, "oak", "r", grain="along", knob=(a + w / 2, .41))
    for y in (.46, .83, 1.98): box(A, d - .01, y, y + .02, mid + .011, z1 - .022, "oak", .002, "z")
    box(A, d - .01, 1.98, 2.0, z0 + .022, mid - .011, "oak", .002, "z"); cx = A + .27
    for a, b, y in ((z0 + .022, mid - .011, 1.90), (mid + .011, z1 - .022, 1.90)): tube([(cx, y, a), (cx, y, b)], .011, "steel_plain", 16)
    for a, b in ((z0 + .05, mid - .04), (mid + .04, z1 - .05)): box(d - .045, d - .035, 1.972, 1.98, a, b, "led_closet", 0); box(d - .045, d - .035, top - .008, top, a, b, "led_closet", 0)
    hang = [(-5.41, .43, 1.02, "cloth2", .50, .050), (-5.32, .42, .98, "cloth5", .50, .046), (-5.235, .40, 1.10, "cloth0", 0, .036), (-5.15, .42, .92, "cloth3", .48, .048), (-5.06, .40, 1.05, "cloth1", 0, .036), (-4.975, .41, .90, "cloth4", .46, .040), (-4.88, .42, 1.0, "cloth2", .5, .046),
            (-4.49, .41, .66, "cloth1", .46, .034), (-4.42, .41, .68, "cloth4", .46, .034), (-4.35, .42, .70, "cloth0", .48, .036), (-4.275, .41, .66, "cloth1", .22, .034), (-4.20, .41, .67, "cloth3", .22, .034), (-4.12, .42, .72, "cloth5", .5, .040), (-4.035, .41, .66, "cloth4", .22, .034), (-3.95, .41, .68, "cloth2", .48, .036), (-3.86, .40, .66, "cloth1", .46, .034), (-3.77, .42, .70, "cloth0", .46, .036)]
    for i, (z, w_, l, m, s, dp) in enumerate(hang): garment((cx, 1.90, z), w_, l, m, s, i, dp)
    # Folded things, baskets, a case on top.
    def folded(x, y, z, n, w_, seed):
        r = k.random.Random(seed); h = y
        for i in range(n): t = r.uniform(.022, .034); m = r.choice(["cloth0", "cloth1", "cloth2", "cloth3", "cloth4", "sheet"]); q = box(x - .15 + r.uniform(-.006, .006), x + .15, h, h + t, z - w_ / 2 + r.uniform(-.006, .006), z + w_ / 2, m, .011, seg=4); h += t - .001
    folded(A + .30, .85, -4.36, 5, .27, 1); folded(A + .30, .85, -4.03, 4, .27, 2); folded(A + .30, .85, -3.71, 6, .26, 3); folded(A + .30, .48, -4.32, 5, .30, 5)
    borrow("wicker_basket_01", (A + .28, .48, -3.86), (0, 90, 0), .62); borrow("vintage_suitcase", (A + .29, 2.0, -5.05), (0, 90, 0), .62, "02") ; borrow("wicker_basket_01", (A + .28, 2.0, -4.28), (0, 90, 0), .55); folded(A + .30, 2.0, -3.80, 5, .32, 8)
    for z, s in ((-4.34, 0), (-4.02, 1), (-3.72, 2)): [shoe(A + .33, .09, z + e, ("cloth5", "teak", "white")[s]) for e in (-.055, .055)]
    x = CLOSET - .016; za, zb = -5.02, -4.42; quad((x, .10, zb), (x, .10, za), (x, 1.92, za), (x, 1.92, zb), "mirror"); [box(x - .004, CLOSET, y0, y1, a, b, "oak", .002, g, skip="r") for y0, y1, a, b, g in ((.08, .102, za - .02, zb + .02, "z"), (1.918, 1.94, za - .02, zb + .02, "z"), (.10, 1.92, za - .02, za + .002, "y"), (.10, 1.92, zb - .002, zb + .02, "y"))]
    loft([[(-.12 + r * math.cos(t * math.pi / 20), y, -5.18 + r * math.sin(t * math.pi / 20)) for t in range(40)] for r, y in ((.17, .03), (.19, .05), (.195, .20), (.19, .36), (.16, .395), (.08, .405))], "seat"); lathe([(.165, 0), (.165, .035)], (-.12, 0, -5.18), "teak", 40)
    lathe([(0, -.045), (.11, -.042), (.135, -.028), (.14, 0)], (-.20, C, -4.50), "down_closet", 48); lathe([(.139, -.03), (.150, -.028), (.152, 0)], (-.20, C, -4.50), "white", 48)


def small_things():
    """Soap by the sink, slippers by the door, a mat before the basin."""
    c = (A + .062, .90, -2.60); lathe([(0, 0), (.030, 0), (.033, .005), (.033, .088), (.026, .102), (.011, .108), (.011, .120), (0, .120)], c, "green", 28); tube(curve([(c[0], 1.02, c[2]), (c[0], 1.050, c[2]), (c[0] + .012, 1.056, c[2]), (c[0] + .045, 1.052, c[2])], 5), .0038, "steel_plain", 10); box(A + .035, A + .10, .9005, .925, -2.53 - .015, -2.515 + .035, "yellow", .006, seg=3)
    for z, t in ((-2.72, 8), (-2.86, -4)):
        n = 28; out = lambda e, y: [((.128 - e) * math.cos(a), y, (.046 - e + .006 * math.cos(a)) * math.sin(a)) for a in [2 * math.pi * i / n for i in range(n)]]; g = [loft([out(.002, 0), out(0, .003), out(0, .012), out(.003, .015)], "cloth3")]
        top = []
        for i in range(9): u = i / 8; x = -.004 + .118 * u; h = .044 * (1 - u ** 2.2) + .012; w = .047 * math.sqrt(max(.02, 1 - (x / .134) ** 2)); top.append([(x, .013 + h * math.sin(q), w * math.cos(q)) for q in [math.pi * j / 14 for j in range(15)]])
        v = [q for l in top for q in l]; s = add("slipper", v, [(i * 15 + j, i * 15 + j + 1, i * 15 + j + 16, i * 15 + j + 15) for i in range(8) for j in range(14)], "cloth3"); m = s.modifiers.new("s", "SOLIDIFY"); m.thickness = .005; m.offset = 0; s.data = bpy.data.meshes.new_from_object(s.evaluated_get(bpy.context.evaluated_depsgraph_get())); s.modifiers.clear(); project(s, "cloth3"); place([*g, s], (1.28, .002, z), (0, 178 + t, 0))
    x0, x1, z0, z1 = .86, 1.28, -4.40, -3.80; n = 24; v = [(x0 + (x1 - x0) * i / n, .016 + .0012 * math.sin(i * 1.3 + j * .8), z0 + (z1 - z0) * j / 30) for i in range(n + 1) for j in range(31)]; add("mat", v, [(i * 31 + j, i * 31 + j + 1, (i + 1) * 31 + j + 1, (i + 1) * 31 + j) for i in range(n) for j in range(30)], "towel", [(i / n * .42 / .3, j / 30 * .60 / .3) for i in range(n + 1) for j in range(31)]); [box(*a, "towel", .002) for a in ((x0, x1, .004, .016, z0, z0 + .004), (x0, x1, .004, .016, z1 - .004, z1), (x0, x0 + .004, .004, .016, z0, z1), (x1 - .004, x1, .004, .016, z0, z1))]


def bath_leaf():
    """The door of the bathroom: a frame round one sheet, slats for air at its foot, a lever on both sides. It opens away from the room."""
    h = 1.31; x0, x1, z0, z1 = h - .608, h - .004, BEHIND + .012, BEHIND + .048; s = .085; d = []
    for a in ((x0, x0 + s, .044, 1.982), (x1 - s, x1, .044, 1.982)): d.append(box(*a, z0, z1, "leafpaint", .0015, "y"))
    for a in ((.044, .14), (.44, .54), (1.885, 1.982)): d.append(box(x0 + s, x1 - s, *a, z0, z1, "leafpaint", .0015))
    d.append(box(x0 + s + .016, x1 - s - .016, .556, 1.869, z0 + .013, z1 - .013, "leafpaint", 0))
    for z, q in ((z0 + .013, -1), (z1 - .013, 1)):
        rim = lambda e, w: [(x0 + s + e, .54 + e, w), (x1 - s - e, .54 + e, w), (x1 - s - e, 1.885 - e, w), (x0 + s + e, 1.885 - e, w)]; d.append(life.outward(loft([rim(.0015, z + q * .0118), rim(.004, z + q * .012), rim(.010, z + q * .006), rim(.016, z)], "leafpaint", (False, False)), (0, 0, q)))
    for i in range(11): y = .158 + i * .0265; q = box(x0 + s, x1 - s, -.0025, .0025, -.018, .018, "leafpaint", .001); place(q, (0, 0, 0), (38, 0, 0)); d.append(place(q, (0, y, (z0 + z1) / 2)))
    for q, z in ((-1, z0), (1, z1)):
        L = x0 + .048; d.append(lathe([(.024, 0), (.024, .005), (.021, .008), (0, .008)], (L, 1.02, z), "steel_plain", 32, turn=(90 * q, 0, 0))); d.append(tube([(L, 1.02, z + q * .006), (L, 1.02, z + q * .044)], .008, "steel_plain", 16)); d.append(tube(curve([(L, 1.02, z + q * .044), (L + .012, 1.02, z + q * .048), (L + .06, 1.02, z + q * .047), (L + .108, 1.018, z + q * .045)], 6), .0078, "steel_plain", 16))
    life.part("bath_leaf", d)


def shoe(x, y, z, mat):
    prof = [(-.130, .030, .060), (-.120, .034, .085), (-.06, .036, .080), (0, .038, .062), (.05, .043, .048), (.09, .041, .040), (.120, .030, .032), (.132, .012, .022)]
    loft([[(x + a, y + .012 + max(0, (h) * (.5 + .5 * math.sin(t * math.pi / 8))), z + w * math.cos(t * math.pi / 8)) for t in range(16)] for a, w, h in prof], mat); loft([[(x + a * 1.02, yy, z + b) for a, b in [(.135 * math.cos(t * math.pi / 14), (.036 + .006 * math.cos(t * math.pi / 14)) * math.sin(t * math.pi / 14)) for t in range(28)]] for yy in (y, y + .016)], "dark")


def bath():
    """A pan, a shelf over it, a basin no wider than a book, and a shower on the wall."""
    f = BACK + .15; box(WET, B, 0, 1.12, BACK, f, "sticks", 0, skip="dlrbu"); box(WET, B, 1.12, 1.15, BACK, f + .008, "marble", .003); box(WET, B, 1.15, 1.40, BACK, BACK + .012, "marble", 0, skip="lrdub"); box(WET, B, 1.40, 1.43, BACK, f + .008, "marble", .003)
    for x in (WET, B - .02): box(x, x + .02, 1.15, 1.40, BACK, f + .004, "marble", .002)
    m = (WET + B) / 2; [front(a, b, 1.432, 2.44, f - .010, "teak", "f") for a, b in ((WET + .002, m), (m, B - .002))]; box(WET, B, 2.44, 2.462, BACK, f + .01, "teak", .002); box(WET + .04, B - .04, 2.462, 2.472, f - .04, f - .025, "led_bath", 0); box(WET + .03, B - .03, 1.392, 1.40, f - .02, f - .008, "led_bath", 0)
    # The pan: an egg drawn upwards, a lid, and the part with the water behind it.
    cx, z0 = m + .02, f; back, long = z0 + .02, .70
    def egg(w, a, b, y, n=48, p=2.35):
        out = []
        for i in range(n): t = 2 * math.pi * i / n; c, s = math.cos(t), math.sin(t); r = a + (b - a) * (.5 + .5 * s); out.append((cx + w * math.copysign(abs(c) ** (2 / p), c), y, (a + b) / 2 + (b - a) / 2 * math.copysign(abs(s) ** (2 / (p if s < 0 else 2.0)), s)))
        return out
    bowl = [egg(.125, back, back + .52, 0), egg(.130, back, back + .53, .02), egg(.128, back, back + .54, .12), egg(.140, back, back + .58, .22), egg(.172, back, back + .645, .32), egg(.186, back, back + .672, .378), egg(.187, back, back + .676, .388), egg(.183, back + .004, back + .672, .394), egg(.142, back + .215, back + .632, .394), egg(.136, back + .22, back + .626, .386), egg(.134, back + .222, back + .622, .35), egg(.112, back + .235, back + .585, .28), egg(.074, back + .25, back + .50, .215), egg(.045, back + .26, back + .43, .16), egg(.020, back + .30, back + .37, .14)]
    loft(bowl, "ceramic", (False, True)); water = [(x, z) for x, _, z in egg(.079, back + .249, back + .515, 0)]; life.water_top("pan_water", water, .226)
    ring = [egg(.190, back + .155, back + .686, .398), egg(.193, back + .153, back + .690, .404), egg(.192, back + .154, back + .689, .413), egg(.186, back + .16, back + .683, .417), egg(.128, back + .235, back + .618, .417), egg(.122, back + .24, back + .612, .412), egg(.122, back + .24, back + .612, .398)]; loft(ring + [ring[0]], "ceramic", (False, False))
    lid = loft([egg(.190, back + .155, back + .688, .4195), egg(.194, back + .153, back + .692, .423), egg(.193, back + .154, back + .691, .432), egg(.186, back + .16, back + .682, .438), egg(.150, back + .20, back + .64, .441), egg(.05, back + .33, back + .48, .442)], "ceramic", (True, True)); hinge = [tube([(cx + s * .075 - .018, .417, back + .168), (cx + s * .075 + .018, .417, back + .168)], .010, "ceramic", 14) for s in (-1, 1)]
    life.part("lid", lid, fine=.09); life.fixture("lid", "Toggle", [cx - .19, .30, back + .20], [cx + .19, .46, back + .69], [["掀起馬桶蓋", "Lift the lid"], ["放下馬桶蓋", "Lower the lid"]], ["lid_up", "lid_down"], [life.move("lid", (cx, .425, back + .168), (1, 0, 0), -97)], .85, 2.0)
    life.fixture("flush", "Flush", [cx - .08, .49, back + .02], [cx + .08, .56, back + .15], [["沖水", "Flush"]] * 2, ["flush", ""], [life.move("flush", slide=(0, -.004, 0)), life.move("pan_water", (cx, .226, back + .38), (0, 1, 0), 540, (0, -.055, 0), flat=(-.35, 0, -.35))], 7.0, 2.1)
    loft([[(cx + x, y, back + .085 + z) for x, z in rounded(.385 - e, .17 - e, .035, 8)] for y, e in ((.33, .02), (.40, 0), (.50, 0), (.516, .008), (.522, .03))], "ceramic"); life.part("flush", box(cx - .05, cx + .05, .5205, .527, back + .055, back + .115, "chrome", .0015))
    # A ledge of wood along the left wall, with the paper under it; a brush and a bin on the right.
    v = [(WET, z) for z in (f, -4.42)] ; edge = [(WET, f), (WET + .115, f), (WET + .115, -4.52), (WET + .108, -4.475), (WET + .085, -4.44), (WET + .05, -4.424), (WET, -4.42)]; project(loft([[(x, y, z) for x, z in edge] for y in (.80, .835)], "teak"), "teak", "z")
    place(lathe([(.019, 0), (.052, 0), (.054, .003), (.054, .097), (.052, .10), (.019, .10), (.019, 0)], (0, 0, 0), "paperroll", 36), (WET + .115, .70, -5.02), (0, 0, 90)); tube([(WET, .70, -5.02), (WET + .125, .70, -5.02)], .008, "black", 10); quad((WET + .012, .70, -4.966), (WET + .112, .70, -4.966), (WET + .112, .60, -4.964), (WET + .012, .60, -4.964), "paperroll")
    lathe([(0, 0), (.040, 0), (.042, .005), (.040, .16), (.034, .16), (.034, .01)], (B - .085, .004, f + .09), "black", 28); tube([(B - .085, .02, f + .09), (B - .082, .42, f + .088)], .006, "black", 10); lathe([(0, 0), (.075, 0), (.078, .006), (.085, .20), (.085, .205)], (B - .12, .004, f + .30), "white", 36); lathe([(.087, 0), (.088, .008), (.070, .026), (0, .032)], (B - .12, .209, f + .30), "white", 36)
    # The basin, folded from steel, on the left behind the door; a mirror over it.
    z = -3.96; X = WET + .15; H = .84; ring = lambda a, b, y, r: [(X + x, y, z + q) for x, q in rounded(a, b, r, 8)]
    loft([ring(.10, .10, H - .16, .03), ring(.22, .34, H - .14, .035), ring(.27, .40, H - .10, .04), ring(.29, .42, H - .002, .03), ring(.288, .418, H, .03), ring(.262, .392, H, .028), ring(.256, .386, H - .004, .028), ring(.236, .366, H - .09, .04), ring(.16, .28, H - .108, .04), ring(.04, .04, H - .112, .018)], "steel_plain", (True, True)); lathe([(.018, 0), (.016, .003), (0, .003)], (X, H - .112, z), "chrome", 20)
    tube(curve([(WET, H + .13, z), (WET + .07, H + .13, z), (WET + .125, H + .125, z), (WET + .135, H + .095, z)], 6), .009, "chrome", 14); lathe([(.022, 0), (.022, .006), (0, .007)], (WET, H + .13, z), "chrome", 24, turn=(0, 0, -90)); life.tap_and_stream("basin", [["開水龍頭", "Turn on the tap"], ["關水龍頭", "Turn off the tap"]], [tube([(WET + .03, H + .135, z), (WET + .032, H + .165, z), (WET + .072, H + .172, z)], [.006, .0055, .0045], "chrome", 12), lathe([(.012, 0), (.012, .012), (.009, .016), (0, .016)], (WET + .03, H + .137, z), "chrome", 20)], (WET + .03, H + .14, z), (0, 1, 0), 75,
        [WET, H + .02, z - .09], [WET + .20, H + .22, z + .09], [(WET + .135, H + .094, z), (WET + .136, H + .02, z), (WET + .136, H - .06, z), (WET + .136, H - .110, z)], .0052, "water"); tube(curve([(X, H - .16, z), (X, H - .26, z), (X - .05, H - .30, z), (WET, H - .30, z)], 6), .014, "chrome", 14)
    c = (WET + .010, 1.50, z); place(lathe([(0, 0), (.19, 0)], (0, 0, 0), "mirror", 64), c, (0, 0, -90)); tube([(c[0] + .002, c[1] + .193 * math.sin(t * math.pi / 32), c[2] + .193 * math.cos(t * math.pi / 32)) for t in range(65)], .005, "black", 10, caps=False)
    # Shower: a bar, a hose, a round head.
    z = -4.62; X = B - .055; tube([(X, 1.02, z), (X, 1.98, z)], .0095, "chrome", 16); [tube([(B, y, z), (X, y, z)], .008, "chrome", 12) for y in (1.06, 1.94)]; box(B - .05, B, .96, 1.01, z - .12, z + .12, "chrome", .012, skip="r")
    rays = []; hx_, hy_ = X - .165, 1.914; r_ = k.random.Random(2)
    for i in range(34): a, q = r_.uniform(0, 6.283), .046 * math.sqrt(r_.random()); p0 = (hx_ + q * math.cos(a), hy_, z + .022 + q * math.sin(a)); rays.append(tube([(p0[0] - .10 * t * 1.1 + q * math.cos(a) * 1.6 * t, p0[1] - 1.90 * t - .02 * t * t, p0[2] + q * math.sin(a) * 1.6 * t) for t in (0, .25, .5, .75, 1)], [.0011, .0010, .0009, .0009, .0008], "water", 5, caps=False))
    life.tap_and_stream("shower", [["開花灑", "Turn on the shower"], ["關花灑", "Turn off the shower"]], [lathe([(.021, 0), (.021, .030), (.018, .034), (0, .034)], (B - .025, .985, z + .119), "chrome", 28, turn=(90, 0, 0)), box(B - .028, B - .022, .985, 1.015, z + .148, z + .156, "chrome", .002)], (B - .025, .985, z), (0, 0, 1), 85,
        [B - .10, .92, z - .14], [B, 1.06, z + .18], rays, .001, "shower")
    tube([(X, 1.82, z), (X - .05, 1.86, z + .01), (X - .14, 1.93, z + .02)], [.010, .010, .012], "chrome", 14); place(lathe([(0, 0), (.052, .001), (.055, .006), (.050, .016), (.016, .028), (0, .028)], (0, 0, 0), "chrome", 40), (X - .165, 1.918, z + .022), (0, 0, 22)); tube(curve([(B - .03, .96, z + .06), (B - .05, .70, z + .07), (B - .06, .62, z + .03), (B - .05, .80, z - .03), (X - .02, 1.40, z - .035), (X - .03, 1.80, z + .004)], 8), .0065, "steel_plain", 10)
    lathe([(.050, .001), (.050, .004), (.042, .004), (.040, .001), (0, .001)], (m + .20, .004, -4.50), "chrome", 32)
    q = []; n_, m_ = 16, 30; tz = -4.17                         # a towel on a hook
    [q.append((WET + .030 + .018 * math.sin(i * 1.15) * (.3 + j / m_), 1.42 - j * .021 - .03 * abs(i / n_ - .5) * (1 - j / m_), tz + (i / n_ - .5) * (.10 + .16 * min(1, j / 9)))) for i in range(n_ + 1) for j in range(m_ + 1)]
    add("towel", q, [(i * (m_ + 1) + j, i * (m_ + 1) + j + 1, (i + 1) * (m_ + 1) + j + 1, (i + 1) * (m_ + 1) + j) for i in range(n_) for j in range(m_)], "towel", [(i * .06, j * .055) for i in range(n_ + 1) for j in range(m_ + 1)]); tube([(WET, 1.435, tz), (WET + .05, 1.43, tz), (WET + .055, 1.455, tz)], .005, "black", 8)
    lathe([(0, 0), (.030, 0), (.031, .003), (.031, .105), (.022, .115), (.010, .118), (.010, .135), (0, .135)], (WET + .055, .835, -4.66), "sage", 28); lathe([(0, -.012), (.045, -.012), (.052, -.006), (.053, 0)], (m, C, -4.62), "bathlamp", 32)
    lathe([(0, 0), (.028, 0), (.034, .02), (.022, .075), (.012, .10), (.016, .12), (.013, .12), (.009, .10), (0, .02)], (m - .30, 1.15, BACK + .085), "ceramic", 32)


VIEWS = {"bed": ((1.35, 1.55, -1.95), (-.75, .85, .35), 62), "window": ((.0, 1.60, -1.55), (-.05, 1.35, 1.0), 70), "kitchen": ((1.30, 1.62, -.80), (-1.0, 1.05, -2.70), 66), "sink": ((-.10, 1.62, -2.75), (-1.30, 1.10, -2.45), 66), "door": ((-1.0, 1.55, -.2), (1.2, 1.1, -2.4), 72),
         "closet": ((.05, 1.60, -3.45), (-.95, 1.15, -5.1), 74), "bath": ((1.02, 1.60, -3.55), (1.02, .75, -5.5), 74), "over": ((.1, 2.80, -1.9), (.1, 0, -1.7), 95), "enter": ((1.45, 1.62, -1.95), (-.6, 1.25, -.6), 78), "toilet": ((1.02, 1.55, -4.2), (1.08, .35, -5.0), 60), "front": ((.55, 1.45, -2.45), (1.6, 1.25, -1.95), 66), "walls": ((1.25, 1.55, -1.55), (-1.33, 1.6, -1.2), 60), "outside": ((2.35, 1.5, -2.2), (1.65, 1.35, -1.88), 60), "shelf": ((-.2, 1.65, -1.0), (-1.33, 1.6, -1.2), 45), "floor": ((.3, 1.55, -2.2), (1.3, .05, -2.75), 50), "toys": ((.55, 1.55, -.75), (-.05, .75, .7), 66), "back": ((-.1, 1.6, -.9), (1.2, 1.5, -3.3), 72), "lamp": ((-.95, 1.60, -2.35), (.5, 1.75, -.6), 74)}


def scene():
    global PICTURES
    bpy.ops.wm.read_factory_settings(use_empty=True); PICTURES = pictures(); s = bpy.context.scene; s.world = bpy.data.worlds.new("w"); s.world.use_nodes = True; s.world.node_tree.nodes["Background"].inputs[0].default_value = (0, 0, 0, 1)
    for n, m in MATERIALS.items(): material(n, m)
    life.FIXTURES.clear(); life.SPOTS.clear(); shell(); window(); lights(); life.lamps(A, B, C); kitchen(); room(); closet(); bath(); bath_leaf(); life.front_door(B); bed(); life.walls(A, B, PART); small_things(); life.toys(A, RIGHT, SIT + .195)
    h = .92; life.spot((B - .10, h, -1.10), -90, "門口的櫃子", "the cupboard by the door"); life.spot((-.42, .90, -1.60), 0, "餐台", "the counter", "burger"); life.spot((.06, .90, -1.62), 0, "餐台邊", "the end of the counter"); life.spot((A + .078, .98, -.08), 90, "床頭架", "the shelf by the bed"); life.spot((-.90, .90, -1.86), 0, "餐台裏側", "the inside of the counter")
    # The night outside, faint and blue, through the glass.
    l = bpy.data.lights.new("night", "AREA"); l.shape = "RECTANGLE"; l.size, l.size_y = RIGHT - A - .1, 1.25; l.energy = 1.3; l.color = (.42, .60, 1); o = bpy.data.objects.new("night", l); o.location = P((-.065, 1.66, GLASS + .12)); o.rotation_euler = (math.radians(90), 0, 0); bpy.context.collection.objects.link(o)
    for q in bpy.data.objects:                                # what one sees through takes no part in the light
        if q.type == "MESH" and any(m.name in ("glass", "water") for m in q.data.materials): q["group"] = "clear"; q.hide_render = True


def graphics_card(s, samples):
    p = bpy.context.preferences.addons["cycles"].preferences; p.compute_device_type = "OPTIX"; p.get_devices()
    for d in p.devices: d.use = d.type == "OPTIX"
    s.render.engine = "CYCLES"; c = s.cycles; c.device = "GPU"; c.samples = samples; c.max_bounces = 10; c.diffuse_bounces = 8; c.glossy_bounces = 4; c.caustics_reflective = c.caustics_refractive = False; c.sample_clamp_indirect = 4


def look(views):
    s = bpy.context.scene; graphics_card(s, 96); s.cycles.use_denoising = True; s.render.resolution_x, s.render.resolution_y = 960, 600; s.view_settings.view_transform = "AgX"; s.view_settings.exposure = 0; s.render.image_settings.file_format = "JPEG"
    cam = bpy.data.cameras.new("c"); o = bpy.data.objects.new("c", cam); bpy.context.collection.objects.link(o); s.camera = o; cam.clip_start = .02; (SRC / "look").mkdir(exist_ok=True)
    for q in bpy.data.objects: q.hide_render = q.get("group") == "clear" and "water" in [m.name for m in q.data.materials]
    for v in views or VIEWS:
        at, to, fov = VIEWS[v]; o.location = P(at); o.rotation_euler = (Vector(P(to)) - Vector(P(at))).to_track_quat("-Z", "Y").to_euler(); cam.angle = math.radians(fov); s.render.filepath = str(SRC / f"look/{v}.jpg"); bpy.ops.render.render(write_still=True); print("LOOK", v)


if __name__ == "__main__":
    # "again": from the scene as it was built last, without letting the cloth fall once more.
    if ARGS[-1] == "again": bpy.ops.wm.open_mainfile(filepath=str(SRC / "room.blend")); MATERIALS.update(json.loads(bpy.context.scene["borrowed"])); ARGS.pop()
    else: scene(); bpy.context.scene["borrowed"] = json.dumps({n: m for n, m in MATERIALS.items() if n.startswith("p_")}); bpy.context.scene["life"] = json.dumps({"fixtures": life.FIXTURES, "spots": life.SPOTS, "blind": life.BLIND}); bpy.ops.wm.save_as_mainfile(filepath=str(SRC / "room.blend"), check_existing=False)
    print("ROOM", len(bpy.data.objects), "objects", sum(len(o.data.polygons) for o in bpy.data.objects if o.type == "MESH"), "faces")
    if ARGS[1] == "look": look(ARGS[2:])
    else: import room_bake; room_bake.run(sys.modules[__name__], int(ARGS[2]) if len(ARGS) > 2 else 512)
