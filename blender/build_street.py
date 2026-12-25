"""Junction, bus stop and terminus furniture. Dimensions follow docs/references.md.
Run: blender -b --python-exit-code 1 --python blender/build_street.py -- assets/modules"""
import math, pathlib, sys
sys.path.insert(0, str(pathlib.Path(__file__).parent))
from kit import Mesh, export
OUT = sys.argv[sys.argv.index("--") + 1]
UNIT = [(0, 1), (1, 1), (1, 0), (0, 0)]


def rail(m, x0, x1, z, heights, step, r=.022, mat="steel"):
    n = max(1, round((x1 - x0) / step))
    for i in range(n + 1): x = x0 + (x1 - x0) * i / n; m.tube((x, 0, z), (x, heights[0], z), r, mat, 6)
    for y in heights: m.tube((x0, y, z), (x1, y, z), r, mat, 6)


def shelter():
    """Six-metre cantilever shelter (five 1.2 m modules), 95 mm posts at the back, one lightbox, tube light under the roof."""
    m = Mesh()
    for x in (-2.4, 0, 2.4):
        m.box(x - .048, x + .048, 0, 2.5, -1.0, -.90, "steel", "ud"); m.box(x - .03, x + .03, 2.40, 2.5, -.9, .0, "steel", "b")
    m.box(-3, 3, 2.5, 2.58, -1.1, .05, "metal_green"); m.box(-3, 3, 2.42, 2.62, .05, .09, "paint_white")
    m.box(-2.7, 2.7, 2.42, 2.46, -.52, -.44, "em_white", "u")
    m.box(-2.28, -1.02, .38, 2.24, -1.0, -.90, "metal_dark"); m.rect(-2.2, -1.1, .45, 2.17, -.895, "ad", unit=True)
    m.box(-.9, 2.3, .42, .47, -.92, -.62, "steel"); m.box(.12, 2.28, 1.3, 1.36, -.96, -.92, "steel")
    return m


def queue_rail():
    m = Mesh(); rail(m, -1.5, 1.5, 0, (1.0, .55), 1.5); return m


def kerb_rail():
    """Pedestrian guard rail, 2 m panel."""
    m = Mesh(); rail(m, -1, 1, 0, (1.05, .18), 2.0, .025)
    for i in range(1, 12): x = -1 + 2 * i / 12; m.box(x - .008, x + .008, .18, 1.05, -.008, .008, "steel", "ud")
    return m


def quay_rail():
    m = Mesh()
    m.box(-1.5, 1.5, 0, .22, -.18, .18, "concrete", "d"); m.box(-1.6, -1.4, .22, 1.12, -.1, .1, "paint_white", "d")
    for y in (.5, .78, 1.05): m.tube((-1.4, y, 0), (1.4, y, 0), .03, "paint_white", 6)
    return m


def stop_pole():
    """Flag stands square to the kerb so an approaching passenger can read it."""
    m = Mesh(); m.tube((0, 0, 0), (0, 2.95, 0), .035, "steel", 8); m.box(-.14, .14, 0, .08, -.14, .14, "concrete", "d")
    z0, z1, y0, y1 = -.52, -.05, 1.95, 2.89
    m.box(-.02, .02, y0 - .02, y1 + .02, z0 - .02, z1 + .02, "metal_dark")
    m.quad([(-.024, y0, z0), (-.024, y0, z1), (-.024, y1, z1), (-.024, y1, z0)], "flag", UNIT)
    m.quad([(.024, y0, z1), (.024, y0, z0), (.024, y1, z0), (.024, y1, z1)], "flag", UNIT)
    m.box(-.20, .20, .95, 1.55, .035, .06, "paint_white")
    return m


def lens(m, y, z, mat, r=.10):
    m.ball((0, y, z), r, r, .035, mat, 10, 4)
    for i in range(6):                                          # hood over the top half
        a, b = math.pi * i / 6, math.pi * (i + 1) / 6; R = r + .015
        p = [(R * math.cos(t), y + R * math.sin(t)) for t in (a, b)]
        m.quad([(*p[0], z), (*p[0], z + .17), (*p[1], z + .17), (*p[1], z)], "metal_dark")


def signal(kind):
    m = Mesh(); m.tube((0, 0, 0), (0, 3.55, 0), .057, "steel", 8); m.box(-.13, .13, 0, .10, -.13, .13, "steel", "d")
    m.box(-.30, .30, 2.42, 3.62, .07, .09, "metal_dark"); m.box(-.15, .15, 2.52, 3.52, .09, .22, "metal_dark", "b")
    for k, y in (("r", 3.34), ("a", 3.02), ("g", 2.70)): lens(m, y, .22, f"sig_{kind}_{k}")
    m.box(-.07, .07, 1.0, 1.25, .05, .15, "paint_yellow")          # audible push-button unit
    return m


def signal_ped():
    m = Mesh(); m.tube((0, 0, 0), (0, 2.75, 0), .057, "steel", 8)
    m.box(-.17, .17, 2.05, 2.75, .06, .22, "metal_dark"); lens(m, 2.57, .22, "sig_ped_r"); lens(m, 2.23, .22, "sig_ped_g")
    m.box(-.07, .07, 1.0, 1.25, .05, .15, "paint_yellow")
    return m


def plate():
    m = Mesh(); m.box(-.62, .62, 0, .31, 0, .03, "metal_dark", "b"); m.rect(-.6, .6, .01, .30, .034, "plate", unit=True); return m


def taxi():
    """Fictional three-box saloon in the urban red-and-silver livery. Front faces +Z."""
    m = Mesh(); w = .85
    prof = [(-2.3, .32), (2.3, .32), (2.33, .62), (2.2, .80), (1.15, .92), (-1.55, .95), (-2.28, .88)]           # z, y along the side
    for s in (-1, 1):
        q = [(s * w, y, z) for z, y in prof]; m.quad(q if s < 0 else q[::-1], "taxi_red")
        roof = [(s * w, .93, 1.12), (s * (w - .14), 1.42, .45), (s * (w - .14), 1.42, -.95), (s * w, .95, -1.62)]
        m.quad(roof if s > 0 else roof[::-1], "bus_black")
        for a, b in ((.40, .32), (-.42, -.34)): m.quad([(s * (w + .004), .93, a), (s * (w + .004), .93, b), (s * (w - .134), 1.42, b), (s * (w - .134), 1.42, a)], "taxi_silver")
        for zc in (1.42, -1.40):
            for k in range(12):
                a, b = 2 * math.pi * k / 12, 2 * math.pi * (k + 1) / 12; c = s * (w + .006)
                m.quad([(c, .31, zc), (c, .31 + .31 * math.sin(a), zc + .31 * math.cos(a)), (c, .31 + .31 * math.sin(b), zc + .31 * math.cos(b))], "bus_black")
                m.quad([(c * 1.003, .31, zc), (c * 1.003, .31 + .17 * math.sin(a), zc + .17 * math.cos(a)), (c * 1.003, .31 + .17 * math.sin(b), zc + .17 * math.cos(b))], "steel")
    for (z0, y0), (z1, y1) in zip(prof[1:] + prof[:1], prof[2:] + prof[:2]): m.quad([(-w, y0, z0), (w, y0, z0), (w, y1, z1), (-w, y1, z1)], "taxi_red")
    v = w - .14
    m.quad([(-w, .93, 1.12), (w, .93, 1.12), (v, 1.42, .45), (-v, 1.42, .45)], "bus_black"); m.quad([(w, .95, -1.62), (-w, .95, -1.62), (-v, 1.42, -.95), (v, 1.42, -.95)], "bus_black")
    m.quad([(-v, 1.42, .45), (v, 1.42, .45), (v, 1.42, -.95), (-v, 1.42, -.95)], "taxi_silver"); m.box(-.24, .24, 1.42, 1.55, -.32, -.16, "em_warm", "d")
    for s in (-1, 1):
        a, b = sorted((s * .48, s * .80)); m.box(a, b, .56, .70, 2.3, 2.345, "em_head", "b"); m.box(a, b, .66, .80, -2.32, -2.28, "em_tail", "f")
    m.box(-.40, .40, .52, .68, 2.3, 2.342, "metal_dark", "b")
    return m


def works_barrier():
    """Plastic barrier of a street works, 1.5 m, with a flashing lamp on one end."""
    m = Mesh()
    for y0, y1, mat in ((.04, .30, "taxi_red"), (.30, .52, "paint_white"), (.52, .78, "taxi_red"), (.78, .96, "paint_white")): m.box(-.75, .75, y0, y1, -.05, .05, mat, "ud")
    m.box(-.75, .75, .96, .97, -.05, .05, "paint_white", "d")
    for x in (-.55, .55): m.box(x - .07, x + .07, 0, .06, -.22, .22, "metal_dark", "d")
    m.box(.52, .68, .97, 1.05, -.05, .05, "metal_dark", "d"); m.ball((.60, 1.13, 0), .075, .085, .05, "em_warm", 10, 6)
    return m


def works_heap():
    """What the works leave by the kerb: sand, a few bags, a pipe."""
    m = Mesh(); m.ball((0, 0, 0), .75, .42, .42, "rust", 12, 6, top=1.0, bottom=.5); m.tube((-1.1, .12, .30), (1.1, .12, .34), .10, "concrete", 10)
    for x, z in ((.85, -.1), (1.0, .05), (.92, -.02)): m.box(x - .24, x + .24, 0 if z != -.02 else .16, .16 if z != -.02 else .30, z - .14, z + .14, "cloth_b", "d")
    return m


ALL = {"works_barrier": (works_barrier, ["works"]), "works_heap": (works_heap, ["works"]), "shelter": (shelter, ["stop"]), "queue_rail": (queue_rail, ["stop"]), "kerb_rail": (kerb_rail, ["junction"]), "quay_rail": (quay_rail, ["seafront"]),
       "stop_pole": (stop_pole, ["stop"]), "signal_main": (lambda: signal("main"), ["junction"]), "signal_side": (lambda: signal("side"), ["junction"]),
       "signal_ped": (signal_ped, ["junction"]), "street_plate": (plate, ["junction"]), "taxi": (taxi, ["vehicle"])}
for name, (fn, tags) in ALL.items():
    mesh = fn(); assert mesh.tris() <= 2000, name
    export(mesh, name, OUT, {"type": "vehicle" if name == "taxi" else "prop", "tags": tags, "tier": "A", "faces": ["all"], "weight": 1.0})
