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


# --- night works at both ends of an interchange -------------------------------------------------------------
def digger():
    """Small excavator, 1.6 m wide, its arm folded with the bucket on the ground in front (+Z)."""
    m = Mesh(); y = "plant_yellow"
    for s in (-1, 1):
        x0, x1 = sorted((s * .80, s * .50)); m.box(x0, x1, .06, .46, -.80, .80, "metal_dark")
        for z in (-.80, .80): m.tube((x0, .26, z), (x1, .26, z), .20, "metal_dark", 10); m.tube((x0 - .01, .26, z), (x1 + .01, .26, z), .10, "steel", 8)
        for k in range(9): m.box(x0 - .01, x1 + .01, .455, .485, -.82 + k * .19, -.75 + k * .19, "tarmac", "d")
        for k in range(3): m.tube((x0 - .012, .16, -.42 + k * .42), (x1 + .012, .16, -.42 + k * .42), .07, "steel", 8)
    m.box(-.50, .50, .24, .44, -.45, .45, "metal_dark"); m.tube((0, .44, 0), (0, .56, 0), .36, "metal_dark", 12)
    m.box(-.76, .76, .56, .70, -1.05, .72, y); m.box(-.76, .76, .70, 1.28, -1.05, -.35, y, "d"); m.box(.10, .76, .70, 1.12, -.35, .60, y, "d"); m.box(-.70, .70, .74, 1.10, -1.065, -1.05, "metal_dark", "f")
    for k in range(5): m.box(.765, .772, .80 + k * .08, .84 + k * .08, -.95, -.48, "metal_dark", "l")
    # Cab on the left: posts, panes, roof, seat, two levers, a lamp on top.
    for x in (-.74, .04):
        for z in (-.33, .62): m.box(x - .025, x + .025, .70, 2.22, z - .025, z + .025, "metal_dark", "ud")
    m.box(-.79, .09, 2.22, 2.30, -.40, .70, y); m.quad([(-.74, 1.0, .63), (.04, 1.0, .63), (.04, 2.2, .63), (-.74, 2.2, .63)], "pane"); m.quad([(-.755, 1.0, -.3), (-.755, 1.0, .6), (-.755, 2.2, .6), (-.755, 2.2, -.3)], "pane")
    m.box(-.74, .04, .70, 1.0, .60, .64, y); m.box(-.58, -.14, .70, 1.12, -.22, .18, "metal_dark", "d"); m.box(-.58, -.14, 1.12, 1.62, -.30, -.18, "metal_dark"); [m.tube((x, .70, .38), (x, 1.22, .32), .014, "steel", 5) for x in (-.56, -.16)]; m.tube((-.35, 2.30, .1), (-.35, 2.42, .1), .06, "em_warm", 8)
    def beam(a, b, w, h, mat=y):
        """A square beam in the plane x = .42."""
        dy, dz = b[0] - a[0], b[1] - a[1]; l = math.hypot(dy, dz); ny, nz = dz / l * h, -dy / l * h; x0, x1 = .42 - w, .42 + w
        c = [(a[0] - ny, a[1] - nz), (b[0] - ny, b[1] - nz), (b[0] + ny, b[1] + nz), (a[0] + ny, a[1] + nz)]
        m.quad([(x1, *q) for q in c], mat); m.quad([(x0, *q) for q in c[::-1]], mat)
        for i in range(4): p, q = c[i], c[(i + 1) % 4]; m.quad([(x0, *p), (x0, *q), (x1, *q), (x1, *p)], mat)
    beam((.90, .60), (2.45, 1.25), .10, .13); beam((2.45, 1.25), (2.30, 1.95), .10, .11); beam((2.36, 1.90), (.92, 2.35), .08, .09); m.tube((.30, 2.42, 1.27), (.54, 2.42, 1.27), .10, "metal_dark", 8)
    m.tube((.42, 1.00, .95), (.42, 1.85, 1.35), .045, "metal_dark", 7); m.tube((.42, 1.85, 1.35), (.42, 2.18, 1.52), .025, "steel", 7); m.tube((.42, 2.62, 1.55), (.42, 1.80, 2.18), .04, "metal_dark", 7)
    # Bucket with teeth.
    P = [(.95, 2.30), (.55, 2.48), (.14, 2.30), (.06, 1.98)]
    for a, b in zip(P, P[1:]): m.quad([(.16, a[0], a[1]), (.68, a[0], a[1]), (.68, b[0], b[1]), (.16, b[0], b[1])], "rust"); m.quad([(.68, a[0], a[1] - .02), (.16, a[0], a[1] - .02), (.16, b[0], b[1] - .02), (.68, b[0], b[1] - .02)], "metal_dark")
    for x in (.16, .68): m.quad([(x, *q) for q in P], "rust")
    for k in range(5): m.box(.17 + k * .11, .23 + k * .11, .04, .08, 1.88, 1.99, "steel")
    return m


def compressor():
    """Towed air compressor for the road drill."""
    m = Mesh(); y = "plant_yellow"
    m.box(-.55, .55, .42, 1.22, -.85, .85, y); m.quad([(-.55, 1.22, .85), (.55, 1.22, .85), (.40, 1.40, .55), (-.40, 1.40, .55)], y); m.quad([(.55, 1.22, -.85), (-.55, 1.22, -.85), (-.40, 1.40, -.55), (.40, 1.40, -.55)], y)
    for s in (-1, 1): q = [(s * .55, 1.22, .85), (s * .55, 1.22, -.85), (s * .40, 1.40, -.55), (s * .40, 1.40, .55)]; m.quad(q[::s], y); m.tube((s * .56, .30, 0), (s * .74, .30, 0), .30, "metal_dark", 14); m.tube((s * .74, .30, 0), (s * .75, .30, 0), .15, "steel", 10); m.box(*sorted((s * .55, s * .76)), .62, .66, -.36, .36, "metal_dark")
    m.quad([(-.40, 1.40, .55), (.40, 1.40, .55), (.40, 1.40, -.55), (-.40, 1.40, -.55)], y)
    for s in (-1, 1):
        for k in range(6): m.box(*sorted((s * .552, s * .562)), .60 + k * .08, .64 + k * .08, .15, .72, "metal_dark")
    m.box(-.05, .05, .40, .48, .85, 1.75, "steel"); m.tube((0, .0, 1.62), (0, .62, 1.62), .035, "steel", 7); m.tube((.30, 1.38, -.35), (.30, 1.72, -.35), .035, "rust", 7)
    P = [(.2, .55, -.86), (.35, .10, -1.10), (.0, .05, -1.45), (-.45, .05, -1.30), (-.40, .05, -.95), (.1, .05, -1.05)]      # hose
    for a, b in zip(P, P[1:]): m.tube(a, b, .025, "red_box", 6)
    pic(m, [(-.30, .72, .856), (.30, .72, .856), (.30, .94, .856), (-.30, .94, .856)], "plate_works")
    return m


def cone():
    m = Mesh(); m.box(-.17, .17, 0, .035, -.17, .17, "metal_dark", "d")
    lathe(m, [(.125, .035), (.092, .24)], "cone", 12); lathe(m, [(.092, .24), (.062, .42)], "paint_white", 12); lathe(m, [(.062, .42), (.030, .62)], "cone", 12); cap(m, .030, .62, "metal_dark", 12)
    return m


def flood():
    """Two floodlights on a stand, for work at night. They shine along +Z."""
    m = Mesh(); m.tube((0, .10, 0), (0, 2.75, 0), .028, "steel", 7)
    for k in range(3): a = k * 2.094 + .5; m.tube((0, .75, 0), (.62 * math.sin(a), .02, .62 * math.cos(a)), .018, "steel", 6)
    m.box(-.46, .46, 2.72, 2.77, -.025, .025, "plant_yellow")
    for x in (-.30, .30): m.box(x - .19, x + .19, 2.80, 3.08, -.07, .06, "metal_dark"); m.quad([(x - .165, 2.82, .066), (x + .165, 2.82, .066), (x + .165, 3.06, .066), (x - .165, 3.06, .066)], "em_white")
    return m


def hoarding():
    """One panel of a hoarding, 2.4 m wide and 2.3 m high, ribbed steel on struts, with a notice. Its face is +Z."""
    m = Mesh(); n = 12
    for k in range(n):
        x = -1.2 + k * .2; z = .02 * (k % 2); m.quad([(x, .04, z), (x + .2, .04, z), (x + .2, 2.3, z), (x, 2.3, z)], "metal_green"); m.box(x - .004, x + .004, .04, 2.3, 0, .02, "metal_green", "udb"); m.quad([(x + .2, .04, z - .015), (x, .04, z - .015), (x, 2.3, z - .015), (x + .2, 2.3, z - .015)], "steel")
    m.box(-1.2, 1.2, 2.28, 2.36, -.04, .05, "paint_white"); m.box(-1.2, 1.2, 0, .12, -.05, .05, "wood_old", "d")
    for x in (-1.0, 1.0): m.box(x - .04, x + .04, 0, 2.28, -.12, -.04, "wood_old", "d"); m.tube((x, 1.7, -.10), (x, .03, -.95), .035, "wood_old", 6); m.box(x - .16, x + .16, 0, .16, -1.12, -.80, "cloth_b", "d")
    m.box(-.98, .98, .82, 1.96, .02, .034, "metal_dark"); pic(m, [(-.95, .85, .046), (.95, .85, .046), (.95, 1.93, .046), (-.95, 1.93, .046)], "hoarding")
    m.box(1.02, 1.14, 2.36, 2.42, -.05, .05, "metal_dark"); m.ball((1.08, 2.50, 0), .06, .075, .06, "em_red", 9, 5)
    return m


def scaffold():
    """The way down to a pedestrian subway, wrapped in bamboo and green net: 3.4 m wide and 4.2 m long, its mouth towards +Z."""
    m = Mesh(); W, L, H = 1.7, 2.1, 3.9; b = "bamboo"
    # The entrance itself: parapet on three sides, a flat roof on posts, darkness in between.
    for s in (-1, 1): m.box(*sorted((s * 1.30, s * 1.14)), 0, 1.05, -1.8, 1.7, "concrete", "d"); [m.box(*sorted((s * 1.29, s * 1.17)), 1.05, 2.55, z - .06, z + .06, "steel", "ud") for z in (-1.7, 0, 1.6)]
    m.box(-1.30, 1.30, 0, 2.55, -1.95, -1.80, "concrete", "d"); m.box(-1.42, 1.42, 2.55, 2.72, -2.0, 1.95, "concrete"); m.quad([(-1.14, .012, 1.7), (1.14, .012, 1.7), (1.14, .012, -1.8), (-1.14, .012, -1.8)], "tarmac")
    # Poles tied together, a hand's breadth too long, none quite straight.
    j = lambda k: .05 * math.sin(k * 7.3)
    for k in range(4): z = -L + k * 1.4; [m.tube((s * W + j(k + s), 0, z + j(k)), (s * W + j(k * 3), H + .25 + j(k * 5 + s), z), .036, b, 6) for s in (-1, 1)]
    for k in range(3): x = -W / 2 + k * W / 2; m.tube((x + j(k), 0, -L), (x, H + .15, -L), .034, b, 6); m.tube((x + j(k), 2.72 if k == 1 else 0, L), (x, H + .22, L), .034, b, 6)
    for i, h in enumerate((.45, 1.35, 2.25, 3.05, 3.8)): [m.tube((s * W, h + j(i), -L - .22), (s * W, h - j(i), L + .22), .030, b, 6) for s in (-1, 1)]; m.tube((-W - .22, h, -L), (W + .22, h + j(i + 2), -L), .030, b, 6); (m.tube((-W - .22, h, L), (W + .22, h + j(i), L), .030, b, 6) if h > 2.4 else None)
    for s in (-1, 1): m.tube((s * W, .1, -L), (s * W, 3.7, L * .2), .028, b, 6); m.tube((s * W, 3.7, -L * .1), (s * W, .3, L), .028, b, 6)
    # Net in sheets with laps and a torn corner, faces 1 cm clear of the poles.
    for s in (-1, 1):
        for k in range(3): z0, z1 = -L + k * 1.4, -L + k * 1.4 + 1.36; x = s * (W + .055 + .012 * (k % 2)); lo = (.35, .12, .9)[k]; q = [(x, lo, z1), (x, lo + .12, z0), (x, H, z0), (x, H - .06, z1)]; m.quad(q[::s], "net")
    m.quad([(W, .2, -L - .05), (-W, .3, -L - .05), (-W, H, -L - .05), (W, H, -L - .05)], "net"); m.quad([(-W, 2.62, L + .05), (W, 2.70, L + .05), (W, H, L + .05), (-W, H - .05, L + .05)], "net")
    pic(m, [(-.62, 2.95, L + .075), (.62, 2.95, L + .075), (.62, 3.42, L + .075), (-.62, 3.42, L + .075)], "plate_halt")
    m.box(-1.14, 1.14, .55, .75, 1.62, 1.68, "taxi_red"); m.box(-1.14, 1.14, .95, 1.15, 1.62, 1.68, "paint_white")
    return m


def trench():
    """A piece of pavement taken up, 2.4 by 1.3 m: broken edges, sand and an old pipe."""
    m = Mesh(); m.quad([(-1.2, .012, .65), (1.2, .012, .65), (1.2, .012, -.65), (-1.2, .012, -.65)], "tarmac"); m.quad([(-1.1, .02, .5), (1.1, .02, .56), (1.05, .02, -.52), (-1.12, .02, -.55)], "soil")
    m.tube((-1.15, .06, .12), (1.15, .06, .05), .085, "rust", 9); m.tube((.28, .06, .10), (.42, .06, .09), .115, "steel", 9); m.tube((-1.1, .05, -.28), (1.1, .05, -.33), .035, "plastic_blue", 7)
    for k in range(13): t = k * 1.7; e = 1 if k % 2 else -1; x = -1.15 + k * .19; m.box(x - .09, x + .09, .0, .05 + .02 * math.sin(t), e * .66 - .09, e * .66 + .07, "concrete", "d")
    for x, z, r in ((-1.65, .1, .55), (1.7, -.2, .48)): m.ball((x, 0, z), r, r * .62, r * .9, "soil", 11, 5, top=1.0, bottom=.5)
    m.tube((1.35, .30, .2), (1.75, 1.15, -.35), .018, "wood_old", 6); m.quad([(1.25, .05, .30), (1.45, .05, .30), (1.42, .34, .18), (1.28, .34, .18)], "steel")
    return m


def slabs():
    """New paving stones on a pallet, and a barrow beside them."""
    m = Mesh(); m.box(-.55, .55, .0, .11, -.45, .45, "wood_old", "d")
    for j in range(4):
        for i in range(4):
            for k in range(3):
                if j == 3 and (i + k) % 3: continue
                x = -.51 + i * .26; z = -.42 + k * .285; m.box(x, x + .245, .11 + j * .13, .235 + j * .13, z, z + .27, "concrete" if (i + j + k) % 4 else "steel", "d")
    x = 1.15; P = lambda r, y: [(x - r, y, -.38 - r * .3), (x + r, y, -.38 - r * .3), (x + r, y, .38 + r * .3), (x - r, y, .38 + r * .3)]; a, b = P(.18, .32), P(.32, .62)
    for i in range(4): m.quad([a[i], b[i], b[(i + 1) % 4], a[(i + 1) % 4]], "red_box"); m.quad([a[(i + 1) % 4], b[(i + 1) % 4], b[i], a[i]], "metal_dark")
    m.quad(a[::-1], "metal_dark"); m.quad([(p[0], .56, p[2] * .93) for p in b[::-1]], "soil"); m.tube((x - .04, .18, .62), (x + .04, .18, .62), .18, "metal_dark", 12)
    for s in (-1, 1): m.tube((x + s * .10, .18, .62), (x + s * .24, .48, -.95), .018, "steel", 6); m.tube((x + s * .20, .36, -.25), (x + s * .20, .0, -.35), .016, "steel", 6)
    return m


def works_sign():
    """Red triangle and yellow plate on a low stand."""
    m = Mesh(); m.tube((0, 0, 0), (0, 1.62, 0), .025, "steel", 7); m.box(-.24, .24, 0, .04, -.24, .24, "metal_dark", "d"); [m.box(s * .20 - .11, s * .20 + .11, .04, .15, -.15, .15, "cloth_b", "d") for s in (-1, 1)]
    plate_both(m, .72, .27, .52, .012, "plate_works"); x, y, w, h, n = *CELLS["sign_works"], CELLS["size"]
    m.quad([(-.43, .86, .03), (.43, .86, .03), (0, 1.62, .03)], "dt_paint", [((x + 8) / n, (y + 178) / n), ((x + 184) / n, (y + 178) / n), ((x + 96) / n, (y + 8) / n)]); m.quad([(.43, .86, .016), (-.43, .86, .016), (0, 1.62, .016)], "steel")
    return m


def round_sign():
    """Give way over a blue disc with three arrows, on one pole."""
    m = disc_sign("sign_roundabout", .30, 2.35); m.tube((0, 2.4, -.04), (0, 3.42, -.04), .036, "steel", 8); x, y, w, h, n = *CELLS["sign_give_way"], CELLS["size"]
    m.quad([(0, 2.76, .024), (.40, 3.44, .024), (-.40, 3.44, .024)], "dt_paint", [((x + 96) / n, (y + 184) / n), ((x + 184) / n, (y + 14) / n), ((x + 8) / n, (y + 14) / n)]); m.quad([(.40, 3.44, .002), (0, 2.76, .002), (-.40, 3.44, .002)], "steel")
    return m


def round_chevrons():
    """A long board at the edge of the bed. Arrowheads point to the left of whoever comes: that way round."""
    m = Mesh(); x, y, w, h, n = *CELLS["chevrons"], CELLS["size"]
    for s in (-1, 1): m.tube((s * .75, 0, -.03), (s * .75, .95, -.03), .035, "steel", 7)
    m.box(-1.1, 1.1, .42, .98, -.02, 0, "metal_dark"); m.quad([(-1.08, .44, .014), (1.08, .44, .014), (1.08, .96, .014), (-1.08, .96, .014)], "dt_paint", [((x + w) / n, (y + h) / n), (x / n, (y + h) / n), (x / n, y / n), ((x + w) / n, y / n)])
    return m


LIGHTS = {
    "works_flood": [[0, 2.94, .25, 0, -.45, .9, 9.0, 8.6, 7.4, .4]],
    "works_hoarding": [[1.08, 2.5, .12, 0, 0, 0, .55, .05, .03, .08]],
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
    "round_sign": round_sign,
    "round_ahead": lambda: tri_sign("sign_ring_ahead"),
    "round_chevrons": round_chevrons,
    "works_digger": digger,
    "works_compressor": compressor,
    "works_cone": cone,
    "works_flood": flood,
    "works_hoarding": hoarding,
    "works_scaffold": scaffold,
    "works_trench": trench,
    "works_slabs": slabs,
    "works_sign": works_sign,
}

for name, fn in ALL.items():
    mesh = fn()
    assert mesh.tris() <= 2000, f"{name}: {mesh.tris()} tris"
    meta = {"type": "prop", "tags": ["detail"], "tier": "A", "faces": ["all"], "weight": 1.0}
    if name in LIGHTS:
        meta["lights"] = LIGHTS[name]
    export(mesh, name, OUT, meta)
