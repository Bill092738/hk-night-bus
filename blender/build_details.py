"""Small street furniture placed by Layout.Details.cs. Dimensions and sources: docs/references.md.
Run: blender -b --python-exit-code 1 --python blender/build_details.py -- assets/modules"""
import json, math, pathlib, sys
sys.path.insert(0, str(pathlib.Path(__file__).parent))
from kit import Mesh, export
OUT = sys.argv[sys.argv.index("--") + 1]
CELLS = json.loads((pathlib.Path(OUT).parent / "textures/details.json").read_text())


def pic(m, p, cell, lit=False):
    """A cell of details.png on four points: bottom left, bottom right, top right, top left as it is read."""
    x, y, w, h, n = *CELLS[cell], CELLS["size"]
    m.quad(p, "dt_lit" if lit else "dt_paint", [(x / n, (y + h) / n), ((x + w) / n, (y + h) / n), ((x + w) / n, y / n), (x / n, y / n)])


def lathe(m, prof, mat, n=12):
    """Turned shape: (radius, height) from the bottom up."""
    for (r0, y0), (r1, y1) in zip(prof, prof[1:]):
        for k in range(n):
            a, b = 2 * math.pi * k / n, 2 * math.pi * (k + 1) / n
            P = lambda r, y, t: (r * math.sin(t), y, r * math.cos(t))
            m.quad([P(r0, y0, a), P(r0, y0, b), P(r1, y1, b), P(r1, y1, a)], mat)


def cap(m, r, y, mat, n=12, flip=False):
    pts = [(r * math.sin(2 * math.pi * k / n), y, r * math.cos(2 * math.pi * k / n)) for k in range(n)]
    m.quad(pts[::-1] if flip else pts, mat)


def plate_both(m, w, h, y0, z, front, back=None, lit=False, frame="metal_dark"):
    """Sign board with >= 1.2 cm face offset from the backing to avoid z-fighting."""
    hw = w / 2
    m.box(-hw - .02, hw + .02, y0 - .02, y0 + h + .02, -z, z, frame)
    pic(m, [(-hw, y0, z + .014), (hw, y0, z + .014), (hw, y0 + h, z + .014), (-hw, y0 + h, z + .014)], front, lit)
    if back:
        pic(m, [(hw, y0, -z - .014), (-hw, y0, -z - .014), (-hw, y0 + h, -z - .014), (hw, y0 + h, -z - .014)], back, lit)


def hydrant(mat="red_box", cell="hydrant_no"):
    """Pillar hydrant: red for fresh water, yellow for seawater. Its number faces the road (-Z)."""
    m = Mesh()
    lathe(m, [(.17, 0), (.17, .05), (.115, .07), (.10, .55), (.135, .57), (.135, .62), (.115, .64), (.10, .72), (.05, .77), (0, .78)], mat, 14)
    m.tube((0, .775, 0), (0, .83, 0), .028, mat, 5)
    for s in (-1, 1):
        m.tube((0, .47, 0), (s * .185, .47, 0), .055, mat, 10)
        m.tube((s * .185, .47, 0), (s * .20, .47, 0), .068, "steel", 10)
    pic(m, [(.062, .24, -.124), (-.062, .24, -.124), (-.062, .34, -.122), (.062, .34, -.122)], cell)
    return m


def bollard():
    """Short GMS bollard (HyD H2246A): 0.9 m tall, 100 mm shaft, domed cap, reflective band."""
    m = Mesh()
    lathe(m, [(.075, 0), (.075, .03), (.052, .05), (.050, .70)], "steel", 12)
    lathe(m, [(.050, .70), (.052, .705), (.052, .785), (.050, .79)], "paint_white", 12)
    lathe(m, [(.050, .79), (.050, .80), (.046, .85), (.028, .885), (0, .90)], "steel", 12)
    return m


def bollard_concrete():
    """Older precast concrete bollard (HyD H2247): stubby, slightly tapered, chamfered crown."""
    m = Mesh()
    lathe(m, [(.125, 0), (.125, .06), (.115, .08), (.100, .52)], "concrete", 10)
    lathe(m, [(.100, .52), (.101, .58)], "paint_yellow", 10)
    lathe(m, [(.101, .58), (.095, .62), (.102, .64), (.095, .70), (.065, .74), (0, .76)], "concrete", 10)
    return m


def litter_bin():
    """Cylindrical hooded street bin (2001-2005 FEHD deep purple): dark liner inside, domed hood, two side openings."""
    m = Mesh()
    # Plinth & body cylinder (bottom)
    lathe(m, [(.22, 0), (.22, .06), (.235, .08), (.235, .62)], "bin_purple", 14)
    # Recessed dark liner visible inside the mouth openings
    lathe(m, [(.185, .60), (.185, .86)], "metal_dark", 12)
    # Side pillars between the front (+Z) and back (-Z) openings
    for s in (-1, 1):
        m.box(s * .17 - .04, s * .17 + .04, .60, .85, -.09, .09, "bin_purple", "ud")
    # Hooded dome & ash tray rim
    lathe(m, [(.245, .83), (.245, .89), (.22, .97), (.16, 1.03), (.08, 1.06), (0, 1.07)], "bin_purple", 14)
    lathe(m, [(.09, 1.06), (.09, 1.08), (.06, 1.09), (0, 1.09)], "steel", 10)
    # Small securing chain anchor on the pavement-side base
    m.box(-.04, .04, .08, .12, .225, .26, "steel")
    return m


def postbox():
    """Green cast-iron pillar post box (post-1997 HK colour, no swallow logo or royal cipher). Front faces +Z."""
    m = Mesh()
    lathe(m, [(.27, 0), (.27, .12), (.25, .14), (.24, 1.24)], "post_green", 16)
    # Flared cornice and domed cap
    lathe(m, [(.24, 1.24), (.29, 1.27), (.29, 1.32), (.27, 1.36), (.21, 1.44), (.12, 1.49), (0, 1.51)], "post_green", 16)
    # Letter aperture hood and dark slot (+Z)
    m.box(-.125, .125, 1.14, 1.19, .23, .29, "post_green")
    m.box(-.105, .105, 1.07, 1.125, .23, .258, "metal_dark")
    # Collection-times plate standing clear of the cylinder
    m.box(-.082, .082, .72, .95, .23, .262, "metal_dark")
    pic(m, [(-.072, .735, .276), (.072, .735, .276), (.072, .935, .276), (-.072, .935, .276)], "postbox_plate")
    # Door frame vertical seams & small handle knob
    m.box(-.145, -.13, .24, 1.02, .23, .248, "metal_dark")
    m.box(.13, .145, .24, 1.02, .23, .248, "metal_dark")
    m.box(.085, .115, .62, .66, .235, .275, "steel")
    return m


def minibus():
    """Hand-painted green minibus stop sign welded onto a recycled steel wheel rim base."""
    m = Mesh()
    # Recycled car wheel rim base
    lathe(m, [(.23, 0), (.23, .03), (.205, .04), (.205, .13), (.23, .14), (.23, .17), (.17, .17), (.16, .11)], "metal_dark", 14)
    lathe(m, [(.16, .11), (.09, .14), (.04, .14)], "rust", 12)
    cap(m, .16, .08, "concrete", 12)   # concrete ballast inside rim
    # Welded steel pole
    m.tube((0, .12, 0), (0, 2.02, 0), .024, "rust", 8)
    m.tube((0, .12, 0), (.11, .14, 0), .012, "rust", 5)
    m.tube((0, .12, 0), (-.11, .14, 0), .012, "rust", 5)
    # Double-sided hand-painted plate
    plate_both(m, .52, .39, 1.56, .016, "minibus_sign", "minibus_sign", lit=False, frame="rust")
    return m


def taxi_stand():
    """Official dark traffic green TAXI STAND / 的士站 pole sign."""
    m = Mesh()
    m.box(-.12, .12, 0, .06, -.12, .12, "concrete", "d")
    m.tube((0, .05, 0), (0, 2.66, 0), .036, "steel", 8)
    plate_both(m, .64, .40, 2.18, .022, "taxi_stand", "taxi_stand", lit=False, frame="steel")
    return m


def phone_booth():
    """Street telephone booth (fictional operator, thinning out by 2005). Open front (+Z) facing pavement/road."""
    m = Mesh()
    w, d, h = .43, .40, 2.26
    # Concrete base pad
    m.box(-w - .03, w + .03, 0, .06, -d - .03, d + .03, "concrete", "d")
    # Four slender corner posts
    for sx in (-1, 1):
        for sz in (-1, 1):
            px, pz = sx * (w - .035), sz * (d - .035)
            m.box(px - .030, px + .030, .06, h - .28, pz - .030, pz + .030, "metal_dark", "ud")
    # Lower side kick panels (left, right, back), inset cleanly from the posts
    m.box(-w + .012, -w + .046, .06, .88, -d + .08, d - .08, "steel", "ud")
    m.box(w - .046, w - .012, .06, .88, -d + .08, d - .08, "steel", "ud")
    m.box(-w + .08, w - .08, .06, 1.98, -d + .012, -d + .046, "metal_dark", "ud")
    # Mid horizontal framing rails on open glass bays so it reads unmistakably as glazed
    for sx in (-1, 1):
        m.box(sx * (w - .029) - .012, sx * (w - .029) + .012, 1.40, 1.44, -d + .08, d - .08, "metal_dark")
    # Roof lightbox hood
    m.box(-w - .04, w + .04, h - .28, h, -d - .04, d + .04, "metal_dark")
    m.box(-w - .05, w + .05, h + .012, h + .05, -d - .05, d + .05, "steel")
    # Lit "Telephone / 電話" headers on front and sides (offset >= 1.4 cm)
    pic(m, [(-w + .04, h - .25, d + .054), (w - .04, h - .25, d + .054), (w - .04, h - .03, d + .054), (-w + .04, h - .03, d + .054)], "phone_top", lit=True)
    pic(m, [(w + .054, h - .25, d - .04), (w + .054, h - .25, -d + .04), (w + .054, h - .03, -d + .04), (w + .054, h - .03, d - .04)], "phone_top", lit=True)
    pic(m, [(-w - .054, h - .25, -d + .04), (-w - .054, h - .25, d - .04), (-w - .054, h - .03, d - .04), (-w - .054, h - .03, -d + .04)], "phone_top", lit=True)
    # Interior coin payphone mounted on back wall (+Z facing)
    m.box(-.16, .16, 1.02, 1.48, -d + .062, -d + .20, "steel")
    m.box(-.14, .14, 1.04, 1.18, -d + .212, -d + .255, "metal_dark")    # coin return chute
    m.box(-.10, -.04, 1.24, 1.44, -d + .212, -d + .248, "metal_dark")   # handset
    m.box(-.01, .12, 1.27, 1.40, -d + .212, -d + .226, "paint_white")   # keypad face
    m.box(-.28, .28, .92, .96, -d + .062, -d + .30, "steel")            # small shelf
    pic(m, [(-.11, 1.56, -d + .068), (.11, 1.56, -d + .068), (.11, 1.78, -d + .068), (-.11, 1.78, -d + .068)], "phone_inst")
    # Small warm interior tube light under ceiling
    m.box(-.20, .20, h - .325, h - .295, -.08, .08, "em_warm", "u")
    return m


def disc_sign(cell, r=.30, cy=2.45, n=20):
    """Circular road sign on a steel pole, sign bottom >= 2.15 m above kerb, steel back 2 cm behind face."""
    m = Mesh()
    m.box(-.11, .11, 0, .06, -.11, .11, "concrete", "d")
    m.tube((0, .05, -.04), (0, cy + .12, -.04), .036, "steel", 8)
    x, y, w, h, N = *CELLS[cell], CELLS["size"]
    cx_px, cy_px = x + w / 2, y + h / 2
    rx_px, ry_px = w / 2 - 4, h / 2 - 4
    zf, zb = .024, .002
    fpts = [(r * math.cos(2 * math.pi * k / n), cy + r * math.sin(2 * math.pi * k / n), zf) for k in range(n)]
    fuvs = [((cx_px + rx_px * math.cos(2 * math.pi * k / n)) / N, (cy_px - ry_px * math.sin(2 * math.pi * k / n)) / N) for k in range(n)]
    m.quad(fpts, "dt_paint", fuvs)
    bpts = [(r * math.cos(2 * math.pi * k / n), cy + r * math.sin(2 * math.pi * k / n), zb) for k in range(n)][::-1]
    m.quad(bpts, "steel")
    for k in range(n):
        a, b = 2 * math.pi * k / n, 2 * math.pi * (k + 1) / n
        m.quad([(r * math.cos(a), cy + r * math.sin(a), zb), (r * math.cos(b), cy + r * math.sin(b), zb),
                (r * math.cos(b), cy + r * math.sin(b), zf), (r * math.cos(a), cy + r * math.sin(a), zf)], "steel")
    return m


def tri_sign(cell, side_len=.64, y0=2.15):
    """Equilateral red-bordered warning triangle on a steel pole."""
    m = Mesh()
    h = side_len * math.sqrt(3) / 2
    m.box(-.11, .11, 0, .06, -.11, .11, "concrete", "d")
    m.tube((0, .05, -.04), (0, y0 + h * .72, -.04), .036, "steel", 8)
    x, y, w, ch, N = *CELLS[cell], CELLS["size"]
    hw = side_len / 2
    zf, zb = .024, .002
    fpts = [(-hw, y0, zf), (hw, y0, zf), (0, y0 + h, zf)]
    fuvs = [((x + 8) / N, (y + 182) / N), ((x + 184) / N, (y + 182) / N), ((x + 96) / N, (y + 8) / N)]
    m.quad(fpts, "dt_paint", fuvs)
    m.quad([(hw, y0, zb), (-hw, y0, zb), (0, y0 + h, zb)], "steel")
    for (ax, ay), (bx, by) in zip([(-hw, y0), (hw, y0), (0, y0 + h)], [(hw, y0), (0, y0 + h), (-hw, y0)]):
        m.quad([(ax, ay, zb), (bx, by, zb), (bx, by, zf), (ax, ay, zf)], "steel")
    return m


def rect_sign(cell, w=.42, h=.56, y0=2.15):
    """Rectangular road sign facing +Z with steel backing."""
    m = Mesh()
    m.box(-.11, .11, 0, .06, -.11, .11, "concrete", "d")
    m.tube((0, .05, -.04), (0, y0 + h * .82, -.04), .036, "steel", 8)
    hw = w / 2
    m.box(-hw, hw, y0, y0 + h, .002, .022, "steel")
    pic(m, [(-hw + .01, y0 + .01, .036), (hw - .01, y0 + .01, .036), (hw - .01, y0 + h - .01, .036), (-hw + .01, y0 + h - .01, .036)], cell)
    return m


def menu_board():
    """Handwritten wooden price board hanging/leaning against a wall (+Z faces road)."""
    m = Mesh()
    m.box(-.27, .27, .82, 1.54, 0, .025, "wood_old")
    pic(m, [(-.23, .86, .039), (.23, .86, .039), (.23, 1.50, .039), (-.23, 1.50, .039)], "menu_board")
    return m


def notice_rent():
    """Faded 'TO LET / 招租' notice taped on a closed shutter wall."""
    m = Mesh()
    m.box(-.20, .20, 1.18, 1.62, 0, .010, "paint_white")
    pic(m, [(-.19, 1.19, .024), (.19, 1.19, .024), (.19, 1.61, .024), (-.19, 1.61, .024)], "notice_rent")
    return m


def poster_stack():
    """Layered old flyers pasted onto a wall/shutter, sheets staggered 1.4 cm apart."""
    m = Mesh()
    pic(m, [(-.34, .95, .004), (.04, .95, .004), (.04, 1.45, .004), (-.34, 1.45, .004)], "poster_a")
    pic(m, [(-.10, .86, .018), (.26, .86, .018), (.26, 1.36, .018), (-.10, 1.36, .018)], "poster_b")
    pic(m, [(.02, 1.12, .032), (.36, 1.12, .032), (.36, 1.58, .032), (.02, 1.58, .032)], "notice_rent")
    return m


def potted_plant():
    """Terracotta pot with fanned dark green leaves."""
    m = Mesh()
    lathe(m, [(.11, 0), (.155, .28), (.175, .29), (.175, .34), (.145, .34)], "pot_clay", 12)
    cap(m, .145, .29, "rust", 12)
    for k in range(7):
        a = 2 * math.pi * k / 7
        dx, dz = math.cos(a), math.sin(a)
        px, pz = -dz * .07, dx * .07
        base = (dx * .03, .29, dz * .03)
        h = .56 + .09 * (k % 2)
        r = .24 + .05 * ((k + 1) % 2)
        mid = (dx * r * .55, h - .06, dz * r * .55)
        tip = (dx * r, h - .14, dz * r)
        m.quad([base, (mid[0] + px, mid[1], mid[2] + pz), tip, (mid[0] - px, mid[1], mid[2] - pz)], "leaf_green")
    return m


def stool():
    """Old wooden street stool (0.46 m high)."""
    m = Mesh()
    m.box(-.17, .17, .42, .46, -.17, .17, "wood_old")
    for sx in (-1, 1):
        for sz in (-1, 1):
            m.tube((sx * .14, 0, sz * .14), (sx * .11, .42, sz * .11), .020, "wood_old", 5)
    for s in (-1, 1):
        m.tube((s * .13, .16, -.13), (s * .13, .16, .13), .013, "wood_old", 4)
        m.tube((-.13, .16, s * .13), (.13, .16, s * .13), .013, "wood_old", 4)
    return m


def bucket_broom():
    """Plastic bucket with a bamboo broom leaning beside it."""
    m = Mesh()
    lathe(m, [(.11, 0), (.15, .30), (.16, .31), (.16, .33), (.14, .33)], "plastic_blue", 12)
    cap(m, .13, .02, "metal_dark", 10)
    # Broom leaning back slightly toward the wall (-Z)
    m.tube((.22, .18, .08), (.16, 1.38, -.08), .016, "wood_old", 6)
    m.box(.13, .31, .01, .20, .05, .11, "wood_old", "d")
    return m


def fold_table():
    """Folded-up wooden table leaning against a wall."""
    m = Mesh()
    # Tabletop tilted subtly against wall
    t0, t1 = .14, .03
    m.quad([(-.42, .01, t0), (.42, .01, t0), (.42, .86, t1), (-.42, .86, t1)], "wood_old")
    m.quad([(.42, .01, t0 - .032), (-.42, .01, t0 - .032), (-.42, .86, t1 - .032), (.42, .86, t1 - .032)], "wood_old")
    m.quad([(-.42, .86, t1), (.42, .86, t1), (.42, .86, t1 - .032), (-.42, .86, t1 - .032)], "wood_old")
    for s in (-1, 1):
        m.tube((s * .30, .01, t0 + .025), (s * .30, .74, t1 + .025), .016, "steel", 5)
    m.tube((-.30, .20, t0 + .018), (.30, .20, t0 + .018), .014, "steel", 4)
    return m


def bicycle():
    """Old steel city bicycle leaning against a wall (side profile along X, front +X, facing +Z)."""
    m = Mesh()
    r = .33
    def wheel(cx):
        n = 14
        for k in range(n):
            a, b = 2 * math.pi * k / n, 2 * math.pi * (k + 1) / n
            m.tube((cx + r * math.cos(a), r + r * math.sin(a), 0), (cx + r * math.cos(b), r + r * math.sin(b), 0), .022, "ext_tyre", 5)
        m.tube((cx, r, -.025), (cx, r, .025), .026, "steel", 6)
    wheel(-.52)
    wheel(.52)
    # Diamond frame
    bb = (-.08, .28, 0)
    seat = (-.22, .74, 0)
    head = (.36, .76, 0)
    rear = (-.52, r, 0)
    front = (.52, r, 0)
    for a, b in ((bb, seat), (bb, head)):
        m.tube(a, b, .016, "metal_dark", 5)
    # Rear stays and front fork legs flanking both wheels cleanly
    for s in (-1, 1):
        m.tube((front[0], front[1], s * .038), (head[0], head[1] - .03, s * .018), .012, "metal_dark", 4)
        m.tube((rear[0], rear[1], s * .038), (bb[0], bb[1], s * .020), .011, "metal_dark", 4)
        m.tube((rear[0], rear[1], s * .038), (seat[0], seat[1] - .02, s * .018), .011, "metal_dark", 4)
    # Top tube slightly proud of seat tube/head tube check
    m.tube((seat[0] + .02, seat[1], 0), (head[0] - .02, head[1] + .015, 0), .015, "metal_dark", 5)
    # Seat post, saddle, stem and handlebars
    m.tube(seat, (-.25, .88, 0), .013, "steel", 5)
    m.box(-.34, -.16, .87, .91, -.06, .06, "metal_dark")
    m.tube(head, (.34, .98, 0), .014, "steel", 5)
    m.tube((.34, .98, -.22), (.34, .98, .22), .013, "steel", 5)
    # Rear luggage rack
    m.box(-.72, -.30, .70, .725, -.08, .08, "steel")
    for s in (-1, 1):
        m.tube((-.64, .70, s * .06), (-.52, r, s * .03), .010, "steel", 4)
    return m


def tactile():
    """Yellow blister tactile paving tile (0.4 x 0.4 m, 1.6 cm plate, 9 raised domes)."""
    m = Mesh()
    m.box(-.20, .20, 0, .016, -.20, .20, "paint_yellow", "d")
    for ix in (-1, 0, 1):
        for iz in (-1, 0, 1):
            cx, cz = ix * .12, iz * .12
            m.box(cx - .022, cx + .022, .016, .026, cz - .022, cz + .022, "paint_yellow", "d")
    return m


def timetable():
    """Framed night-bus timetable board on a post beside the regulator's office (+Z)."""
    m = Mesh()
    m.box(-.10, .10, 0, .06, -.10, .10, "concrete", "d")
    m.tube((0, .05, -.025), (0, 1.72, -.025), .028, "metal_green", 6)
    m.box(-.27, .27, 1.08, 1.72, 0, .020, "metal_green")
    pic(m, [(-.24, 1.11, .034), (.24, 1.11, .034), (.24, 1.69, .034), (-.24, 1.69, .034)], "timetable")
    return m


def planter():
    """Low concrete promenade planter box with leafy shrubs."""
    m = Mesh()
    m.box(-.70, .70, 0, .48, -.28, .28, "concrete", "d")
    m.box(-.64, .64, .492, .515, -.22, .22, "rust", "d")
    for ox in (-.42, 0, .42):
        for k in range(5):
            a = 2 * math.pi * k / 5 + ox
            dx, dz = math.cos(a), math.sin(a)
            px, pz = -dz * .09, dx * .09
            base = (ox + dx * .04, .515, dz * .04)
            mid = (ox + dx * .13, .76 + .05 * (k % 2), dz * .12)
            tip = (ox + dx * .22, .66, dz * .20)
            m.quad([base, (mid[0] + px, mid[1], mid[2] + pz), tip, (mid[0] - px, mid[1], mid[2] - pz)], "leaf_green")
    return m


LIGHTS = {
    "dt_phone": [[0, 1.85, .15, 0, -1, 0, .55, .45, .30, .35]],
}

ALL = {
    "dt_hydrant": lambda: hydrant("red_box", "hydrant_no"),
    "dt_hydrant_y": lambda: hydrant("paint_yellow", "hydrant_no_y"),
    "dt_bollard": bollard,
    "dt_bollard_c": bollard_concrete,
    "dt_bin": litter_bin,
    "dt_postbox": postbox,
    "dt_minibus": minibus,
    "dt_taxi_stand": taxi_stand,
    "dt_phone": phone_booth,
    "dt_sign_no_entry": lambda: disc_sign("sign_no_entry"),
    "dt_sign_no_stop": lambda: disc_sign("sign_no_stop"),
    "dt_sign_turn_left": lambda: disc_sign("sign_turn_left"),
    "dt_sign_crossing": lambda: tri_sign("sign_crossing"),
    "dt_sign_oneway": lambda: rect_sign("sign_oneway"),
    "dt_menu_board": menu_board,
    "dt_notice_rent": notice_rent,
    "dt_poster": poster_stack,
    "dt_plant": potted_plant,
    "dt_stool": stool,
    "dt_bucket_broom": bucket_broom,
    "dt_fold_table": fold_table,
    "dt_bicycle": bicycle,
    "dt_tactile": tactile,
    "dt_timetable": timetable,
    "dt_planter": planter,
}

for name, fn in ALL.items():
    mesh = fn()
    assert mesh.tris() <= 2000, f"{name}: {mesh.tris()} tris"
    meta = {"type": "prop", "tags": ["detail"], "tier": "A", "faces": ["all"], "weight": 1.0}
    if name in LIGHTS:
        meta["lights"] = LIGHTS[name]
    export(mesh, name, OUT, meta)
