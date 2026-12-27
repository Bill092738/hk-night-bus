"""Tiny mesh kit on top of bpy. Coordinates are glTF's: metres, Y up, a module's front faces +Z."""
import json, math, pathlib
import bpy

# name -> base colour. The game picks shader and texture from the material name (see Materials.cs).
MATERIALS = {
    "wall": (1, 1, 1), "tile": (1, 1, 1), "concrete": (.55, .54, .52), "metal_green": (.16, .34, .27),
    "metal": (.36, .37, .38), "metal_dark": (.10, .10, .11), "shutter": (.60, .62, .64), "window": (1, 1, 1),
    "shop": (1, 1, 1), "awning": (.30, .46, .40), "awning_red": (.50, .14, .11), "ac": (.62, .61, .56),
    "cloth_a": (.55, .20, .20), "cloth_b": (.75, .75, .70), "cloth_c": (.20, .28, .45), "rust": (.35, .20, .12),
    "em_sodium": (1, .55, .18), "em_warm": (1, .72, .42), "em_white": (1, .88, .70), "em_red": (1, .1, .06),
    "silhouette": (.05, .05, .06), "umbrella": (.09, .10, .15),
    "bus_paint": (.62, .12, .10), "bus_trim": (.80, .74, .58), "bus_black": (.03, .03, .035), "glass": (1, 1, 1),
    "cabin_wall": (.62, .62, .58), "cabin_floor": (.20, .21, .23), "seat": (.13, .23, .42), "seat_back": (.35, .37, .40),
    "cab_seat": (.27, .085, .13), "cab_floor": (.12, .14, .16), "cab_rail": (.68, .42, .03), "cab_sheet": (.35, .33, .30), "cab_dials": (.02, .02, .02),   # textured: averages, for bounced light
    # Outside of the bus.
    "ext_black": (.018, .018, .021), "ext_grey": (.16, .165, .17), "ext_chrome": (.62, .63, .64), "ext_tyre": (.022, .022, .023), "ext_sheet": (.4, .4, .4), "ext_amber": (.55, .20, .015), "ext_lens": (.60, .60, .58),
    "shell": (.075, .077, .085), "ledge": (.13, .135, .145), "red_box": (.42, .02, .015),
    "rail": (.80, .56, .10), "em_cabin": (1, .94, .82), "em_head": (1, .93, .78), "em_tail": (1, .06, .03), "dest": (1, 1, 1),
    "led": (1, 1, 1), "flag": (1, 1, 1), "ad": (1, 1, 1), "plate": (1, 1, 1), "bay": (1, 1, 1), "board": (1, 1, 1), "wayf": (1, 1, 1), "wayb": (1, 1, 1), "kiosk": (1, 1, 1),        # textured, see Street.cs
    "sig_main_r": (1, .08, .03), "sig_main_a": (1, .50, .04), "sig_main_g": (.05, 1, .55),
    "sig_side_r": (1, .08, .03), "sig_side_a": (1, .50, .04), "sig_side_g": (.05, 1, .55),
    "sig_ped_r": (1, .08, .03), "sig_ped_g": (.05, 1, .45),
    "paint_white": (.62, .62, .60), "paint_yellow": (.62, .45, .05), "steel": (.42, .44, .45),
    # Shop interiors: in_ is plain colour, inx a cell of the shop atlas, ine_/inxe the same but glowing. Light is baked.
    "in_white": (.80, .80, .77), "in_cream": (.76, .70, .56), "in_grey": (.40, .41, .42), "in_dark": (.07, .07, .075), "in_steel": (.55, .57, .58),
    "in_teal": (.05, .32, .34), "in_red": (.55, .06, .04), "in_wood": (.42, .24, .12), "in_wood_dark": (.17, .09, .05), "in_plaster": (.62, .53, .40),
    "in_skin": (.62, .42, .30), "in_hair": (.03, .025, .022), "in_navy": (.05, .08, .17), "in_apron": (.70, .68, .60), "in_shirt": (.55, .57, .62),
    "in_yellow": (.80, .52, .06), "in_green": (.10, .30, .15), "in_soup": (.62, .36, .12), "in_blue": (.10, .22, .50), "in_card": (.48, .34, .20),
    "inx": (1, 1, 1), "inxe": (1, 1, 1), "ine_tube": (1, .92, .76), "ine_warm": (1, .66, .32), "ine_shade": (1, .60, .28), "ine_coal": (1, .20, .03), "ine_green": (.1, 1, .4),
    "in_orange": (.62, .15, .025), "in_lime": (.50, .51, .46), "in_step": (.27, .265, .235), "in_nose": (.10, .10, .095), "in_charcoal": (.050, .046, .044), "in_bun": (.62, .31, .09), "in_crust": (.40, .17, .05), "in_custard": (.86, .54, .10), "in_choco": (.10, .045, .025), "in_flour": (.72, .62, .46),
    "inp_plaster": (.80, .76, .66), "inp_concrete": (.62, .60, .56),        # inside too, with the texture of the walls outside, in metres
    "pane": (1, 1, 1),
    "dt_paint": (1, 1, 1), "dt_lit": (1, 1, 1),        # cells of details.png: painted, or lit from inside
    "bin_purple": (.20, .09, .24), "post_green": (.05, .26, .14),
    "leaf_green": (.11, .26, .10), "leaf_dark": (.055, .14, .05), "pot_clay": (.46, .22, .14), "wood_old": (.32, .20, .11),
    "mosaic": (.80, .80, .76), "mosaic_green": (.10, .30, .24), "soil": (.055, .038, .024), "petal": (.62, .10, .22), "shrine_red": (.46, .035, .025), "shrine_gold": (.62, .42, .08), "fruit": (.70, .28, .02),
    "bamboo": (.46, .34, .15), "net": (.10, .27, .16), "tarmac": (.05, .05, .052), "plant_yellow": (.66, .40, .025), "cone": (.72, .16, .025),
    "plastic_blue": (.14, .28, .50), "plastic_red": (.52, .12, .10), "sign_blue": (.06, .22, .56),
    "van_white": (.52, .52, .49), "lorry_box": (.40, .43, .44), "lorry_blue": (.05, .13, .30), "mini_cream": (.60, .55, .40), "mini_red": (.46, .03, .025), "mini_window": (.55, .60, .50),
    "taxi_red": (.50, .025, .02), "taxi_silver": (.50, .51, .52),
    "cab_taxi": (.2, .2, .2), "cab_taxi_lit": (.1, .1, .1), "cab_vinyl": (.03, .04, .06), "cab_beads": (.12, .07, .04), "em_dome": (1, .90, .72),        # inside of a taxi
}


class Mesh:
    def __init__(self):
        self.v, self.f, self.uv, self.m, self.names = [], [], [], [], []

    def _mat(self, name):
        if name not in MATERIALS and not name.startswith("who"): raise KeyError(name)      # who_ID: a person's own texture
        if name not in self.names: self.names.append(name)
        return self.names.index(name)

    def quad(self, p, mat, uv=None):
        """Four points counter-clockwise seen from outside. Default UVs are in metres."""
        n = len(self.v)
        self.v += p
        self.f.append(tuple(range(n, n + len(p))))
        if uv is None:
            a, b, c = p[0], p[1], p[2]
            e, g = [b[i] - a[i] for i in range(3)], [c[i] - b[i] for i in range(3)]
            nx, ny, nz = abs(e[1] * g[2] - e[2] * g[1]), abs(e[2] * g[0] - e[0] * g[2]), abs(e[0] * g[1] - e[1] * g[0])
            uv = [(q[2], q[1]) if nx >= ny and nx >= nz else (q[0], q[2]) if ny >= nz else (q[0], q[1]) for q in p]
        self.uv += uv
        self.m.append(self._mat(mat))

    def rect(self, x0, x1, y0, y1, z, mat, unit=False):
        """Front-facing (+Z) rectangle; unit=True maps UVs to 0..1 with v down, for windows."""
        self.quad([(x0, y0, z), (x1, y0, z), (x1, y1, z), (x0, y1, z)], mat,
                  [(0, 1), (1, 1), (1, 0), (0, 0)] if unit else None)

    def box(self, x0, x1, y0, y1, z0, z1, mat, skip=""):
        """skip: faces to leave out, letters from l r d u b f (left right down up back front)."""
        F = {"l": [(x0, y0, z0), (x0, y0, z1), (x0, y1, z1), (x0, y1, z0)],
             "r": [(x1, y0, z1), (x1, y0, z0), (x1, y1, z0), (x1, y1, z1)],
             "d": [(x0, y0, z0), (x1, y0, z0), (x1, y0, z1), (x0, y0, z1)],
             "u": [(x0, y1, z1), (x1, y1, z1), (x1, y1, z0), (x0, y1, z0)],
             "b": [(x1, y0, z0), (x0, y0, z0), (x0, y1, z0), (x1, y1, z0)],
             "f": [(x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)]}
        for k, p in F.items():
            if k not in skip: self.quad(p, mat)

    def wall(self, x0, x1, y0, y1, holes, mat, depth=0.18, reveal="concrete"):
        """Wall at z=0 with rectangular holes, cut into cells of at most ~1 m so baked light has vertices to sit on."""
        def cuts(a, b, extra):
            c = sorted({a, b, *[e for e in extra if a < e < b]})
            out = [c[0]]
            for q in c[1:]:
                n = max(1, math.ceil((q - out[-1]) / 1.1))
                p = out[-1]
                out += [p + (q - p) * i / n for i in range(1, n + 1)]
            return out
        xs = cuts(x0, x1, [v for h in holes for v in h[:2]])
        ys = cuts(y0, y1, [v for h in holes for v in h[2:]])
        for i in range(len(xs) - 1):
            for j in range(len(ys) - 1):
                cx, cy = (xs[i] + xs[i + 1]) / 2, (ys[j] + ys[j + 1]) / 2
                if not any(h[0] < cx < h[1] and h[2] < cy < h[3] for h in holes):
                    self.rect(xs[i], xs[i + 1], ys[j], ys[j + 1], 0, mat)
        for a, b, c, d in holes:
            z = -depth
            self.quad([(a, c, 0), (b, c, 0), (b, c, z), (a, c, z)], reveal)
            self.quad([(a, d, z), (b, d, z), (b, d, 0), (a, d, 0)], reveal)
            self.quad([(a, c, 0), (a, c, z), (a, d, z), (a, d, 0)], reveal)
            self.quad([(b, c, z), (b, c, 0), (b, d, 0), (b, d, z)], reveal)

    def tube(self, a, b, r, mat, n=6):
        ax = [b[i] - a[i] for i in range(3)]
        l = math.sqrt(sum(c * c for c in ax)); d = [c / l for c in ax]
        h = (0, 1, 0) if abs(d[1]) < .9 else (1, 0, 0)
        cr = lambda p, q: (p[1] * q[2] - p[2] * q[1], p[2] * q[0] - p[0] * q[2], p[0] * q[1] - p[1] * q[0])
        u = cr(d, h); m = math.sqrt(sum(c * c for c in u)); u = [c / m for c in u]; w = cr(d, u)
        ring = lambda p: [tuple(p[i] + r * (u[i] * math.cos(t) + w[i] * math.sin(t)) for i in range(3))
                          for t in (2 * math.pi * k / n for k in range(n))]
        A, B = ring(a), ring(b)
        for k in range(n): self.quad([A[k], A[(k + 1) % n], B[(k + 1) % n], B[k]], mat)

    def ball(self, c, rx, ry, rz, mat, n=8, m=5, top=1.0, bottom=0.0):
        """Ellipsoid between two heights (0..1), so half shells work for umbrellas."""
        P = lambda i, j: (lambda t, p: (c[0] + rx * math.sin(p) * math.cos(t), c[1] - ry * math.cos(p),
                                        c[2] - rz * math.sin(p) * math.sin(t)))(
            2 * math.pi * i / n, math.pi * (bottom + (top - bottom) * j / m))
        for i in range(n):
            for j in range(m): self.quad([P(i, j), P(i + 1, j), P(i + 1, j + 1), P(i, j + 1)], mat)

    def tris(self): return sum(len(f) - 2 for f in self.f)


def export(mesh, name, out, meta, light=None):
    """light: optional baked rgb per vertex, carried in two extra UV layers."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    me = bpy.data.meshes.new(name)
    me.from_pydata([(x, -z, y) for x, y, z in mesh.v], [], mesh.f)
    uv = me.uv_layers.new(name="UVMap")
    uv.data.foreach_set("uv", [c for u, v in mesh.uv for c in (u, 1 - v)])   # exporter flips v back
    if light:
        for k, pair in enumerate(((0, 1), (2, 2))):
            extra = me.uv_layers.new(name=f"Light{k}")
            extra.data.foreach_set("uv", [c for l in light for c in (l[pair[0]], 1 - l[pair[1]])])
    for n in mesh.names:
        m = bpy.data.materials.new(n)
        m.use_nodes = True
        m.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (*MATERIALS.get(n, (1, 1, 1)), 1)
        me.materials.append(m)
    me.polygons.foreach_set("material_index", mesh.m)
    me.update()
    bpy.context.collection.objects.link(bpy.data.objects.new(name, me))
    out = pathlib.Path(out)
    bpy.ops.export_scene.gltf(filepath=str(out / f"{name}.glb"), export_format="GLB", export_yup=True)
    xs, ys, zs = zip(*mesh.v)
    data = {"id": name, "size": [round(max(a) - min(a), 2) for a in (xs, ys, zs)], "triangles": mesh.tris(), **meta}
    (out / f"{name}.json").write_text(json.dumps(data, ensure_ascii=False, indent=2) + "\n")
    print(f"MODULE {name}: {mesh.tris()} tris {data['size']}")
