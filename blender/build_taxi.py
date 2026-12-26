"""Urban red taxi (circa 2005 long-wheelbase three-box saloon, 5-seat pre-facelift).
No maker badges or logos. Dimensions from docs/reference-details:
  length 4.695 m, width 1.695 m, height 1.515 m (body roof 1.485 m), wheelbase 2.785 m,
  front track 1.455 m, rear track 1.400 m, ground clearance 0.165 m, tyres 175/80R14.
Front faces +Z. Run: blender -b --python-exit-code 1 --python blender/build_taxi.py -- assets/modules"""
import math, pathlib, sys
sys.path.insert(0, str(pathlib.Path(__file__).parent))
from kit import Mesh, export
OUT = sys.argv[sys.argv.index("--") + 1]

# Dimensions (strictly within collision box: width <= 1.76 m, length <= 4.80 m)
HW = 0.82               # body half-width 1.64 m (with trim/mirrors <= 1.75 m)
Z_FRONT = 2.24
Z_REAR = -2.22
ZF_AX = 2.785 / 2       # +1.3925 m
ZR_AX = -2.785 / 2      # -1.3925 m
R_TYRE = 0.318          # 175/80R14 outer radius
R_RIM = 0.178           # 14-inch rim radius
W_TYRE = 0.175
Y_SILL = 0.24
Y_BELT = 0.90
Y_ROOF = 1.485
RW = 0.640              # half-width at roof edge (tall upright glasshouse)
Z_WIN_F0, Z_WIN_F1 = 0.98, 0.56     # base & top of windscreen
Z_WIN_R0, Z_WIN_R1 = -1.60, -1.16   # base & top of rear screen


def lathe_x(m, cx, cy, cz, prof, mat, n=20):
    """Turned wheel/cover rotated around X axis (radius, x_offset)."""
    for (r0, x0), (r1, x1) in zip(prof, prof[1:]):
        for k in range(n):
            a, b = 2 * math.pi * k / n, 2 * math.pi * (k + 1) / n
            P = lambda r, x, t: (cx + x, cy + r * math.sin(t), cz + r * math.cos(t))
            m.quad([P(r0, x0, a), P(r0, x0, b), P(r1, x1, b), P(r1, x1, a)], mat)


def cap_x(m, cx, cy, cz, r, x_off, mat, n=20, flip=False):
    pts = [(cx + x_off, cy + r * math.sin(2 * math.pi * k / n), cz + r * math.cos(2 * math.pi * k / n)) for k in range(n)]
    m.quad(pts[::-1] if flip else pts, mat)


def wheel(m, side, zc, track_hw):
    """175/80R14 tall-sidewall tyre with simple steel wheel cover (no badges)."""
    cx = side * track_hw
    cy = R_TYRE
    hw = W_TYRE / 2
    prof = [
        (R_RIM, -hw), (R_TYRE - .04, -hw - .008), (R_TYRE, -hw + .018),
        (R_TYRE, hw - .018), (R_TYRE - .04, hw + .008), (R_RIM, hw),
    ]
    lathe_x(m, cx, cy, zc, prof, "ext_tyre", 20)
    out_x = hw * side
    in_x = -hw * side
    cap_x(m, cx, cy, zc, R_RIM, in_x, "ext_grey", 16, flip=(side > 0))
    lathe_x(m, cx, cy, zc, [(R_RIM, out_x), (R_RIM - .025, out_x + .014 * side), (.06, out_x + .022 * side)], "taxi_silver", 16)
    cap_x(m, cx, cy, zc, .06, out_x + .022 * side, "ext_chrome", 12, flip=(side < 0))
    for k in range(6):
        a = 2 * math.pi * k / 6
        x_s = cx + out_x + .018 * side
        r1, r2 = .065, .135
        p1 = (x_s, cy + r1 * math.sin(a), zc + r1 * math.cos(a))
        p2 = (x_s, cy + r2 * math.sin(a), zc + r2 * math.cos(a))
        m.tube(p1, p2, .009, "ext_grey", 4)


# The rear door on the left, which opens on the taxis that can be got into; the shell is the same as far as that.
DOOR0, DOOR1, DOOR_SILL = -1.0, -.06, .31


def arch_side_strip(m, side, z0, z1, y0, y1, mat="taxi_red", arch_zs=(), door=False):
    """Side body panel divided neatly around circular wheel-arch cutouts, and round the hole of the door."""
    r_arch = R_TYRE + .055
    cy = R_TYRE
    z_cur = z0
    for za in sorted(arch_zs):
        zl, zr = za - r_arch, za + r_arch
        if zl > z_cur:
            hole = door and z_cur < DOOR0 < zl
            for a, b, c, top in ([(z_cur, DOOR0, y0, y1), (DOOR0, DOOR1, y0, DOOR_SILL), (DOOR1, zl, y0, y1)] if hole else [(z_cur, zl, y0, y1)]):
                q = [(side * HW, c, a), (side * HW, c, b), (side * HW, top, b), (side * HW, top, a)]
                m.quad(q if side < 0 else q[::-1], mat)
        n = 10
        for k in range(n):
            a0 = math.pi * (1 - k / n)
            a1 = math.pi * (1 - (k + 1) / n)
            pz0, py0 = za + r_arch * math.cos(a0), cy + r_arch * math.sin(a0)
            pz1, py1 = za + r_arch * math.cos(a1), cy + r_arch * math.sin(a1)
            q = [(side * HW, py0, pz0), (side * HW, py1, pz1), (side * HW, y1, pz1), (side * HW, y1, pz0)]
            m.quad(q if side < 0 else q[::-1], mat)
            in_x = side * (HW - .23)
            m.quad([(side * HW, py0, pz0), (in_x, py0, pz0), (in_x, py1, pz1), (side * HW, py1, pz1)] if side > 0
                   else [(side * HW, py1, pz1), (in_x, py1, pz1), (in_x, py0, pz0), (side * HW, py0, pz0)], "bus_black")
        m.box(min(side * (HW - .23), side * (HW - .015)), max(side * (HW - .23), side * (HW - .015)), y0, cy, za - r_arch, za + r_arch, "bus_black", "lrud")      # its floor and lid would cut through the wheel
        mz = za - r_arch - .025
        fx0, fx1 = sorted((side * (HW - .20), side * (HW - .018)))
        m.box(fx0, fx1, .16, .34, mz - .015, mz, "ext_tyre")
        z_cur = zr
    if z_cur < z1:
        q = [(side * HW, y0, z_cur), (side * HW, y0, z1), (side * HW, y1, z1), (side * HW, y1, z_cur)]
        m.quad(q if side < 0 else q[::-1], mat)


def taxi(m=None, door=False):
    """door: see-through windows and a hole for the left rear door. Glass, door and inside are in build_taxi_in.py."""
    m = m or Mesh()
    # Flat dark underbody pan (16.5 cm ground clearance, clear of wheel wells)
    m.box(-HW + .30, HW - .30, .17, .26, Z_REAR + .10, Z_FRONT - .10, "ext_grey", "u")

    # Lower red body shell with wheel-arch cutouts
    for s in (-1, 1):
        arch_side_strip(m, s, Z_REAR, Z_FRONT, Y_SILL, Y_BELT - .02, "taxi_red", arch_zs=(ZR_AX, ZF_AX), door=door and s > 0)
        ends = ((Z_REAR + .06, Z_REAR + .12), (Z_FRONT - .12, Z_FRONT - .18))
        for (a, a1), (b, b1) in ([(ends[0], (DOOR0,) * 2), ((DOOR1,) * 2, ends[1])] if door and s > 0 else [ends]):
            q = [(s * HW, Y_BELT - .02, a), (s * HW, Y_BELT - .02, b), (s * (HW - .04), Y_BELT + .04, b1), (s * (HW - .04), Y_BELT + .04, a1)]
            m.quad(q if s < 0 else q[::-1], "taxi_red")

    # Bonnet (slight downward slope to nose)
    m.quad([(-HW + .04, Y_BELT + .04, Z_WIN_F0), (HW - .04, Y_BELT + .04, Z_WIN_F0),
            (HW - .04, .82, Z_FRONT - .08), (-HW + .04, .82, Z_FRONT - .08)], "taxi_red")
    m.quad([(-HW + .04, .82, Z_FRONT - .08), (HW - .04, .82, Z_FRONT - .08),
            (HW - .04, .75, Z_FRONT), (-HW + .04, .75, Z_FRONT)], "taxi_red")
    m.quad([(-HW, .46, Z_FRONT), (HW, .46, Z_FRONT), (HW - .04, .75, Z_FRONT), (-HW + .04, .75, Z_FRONT)], "taxi_red")

    # Boot lid (slight lip at rear)
    m.quad([(-HW + .04, .88, Z_REAR + .06), (HW - .04, .88, Z_REAR + .06),
            (HW - .04, Y_BELT + .04, Z_WIN_R0), (-HW + .04, Y_BELT + .04, Z_WIN_R0)], "taxi_red")
    m.quad([(-HW + .04, .91, Z_REAR + .03), (HW - .04, .91, Z_REAR + .03),
            (HW - .04, .88, Z_REAR + .06), (-HW + .04, .88, Z_REAR + .06)], "taxi_red")
    m.quad([(HW, .48, Z_REAR), (-HW, .48, Z_REAR), (-HW + .04, .91, Z_REAR + .03), (HW - .04, .91, Z_REAR + .03)], "taxi_red")

    # Separate front & rear bumpers (cleanly proud by >= 1.8 cm from body faces)
    m.box(-HW - .02, HW + .02, .24, .47, Z_FRONT + .018, Z_FRONT + .088, "taxi_red")
    m.box(-HW - .034, HW + .034, .36, .42, Z_FRONT + .102, Z_FRONT + .118, "bus_black")     # front rubbing strip
    m.box(-.44, .44, .26, .34, Z_FRONT + .102, Z_FRONT + .114, "bus_black")                  # lower air intake
    for s in (-1, 1):
        ax, bx = sorted((s * (HW + .014), s * (HW + .034)))
        m.box(ax, bx, .24, .47, Z_FRONT - .26, Z_FRONT + .004, "taxi_red")
        ax2, bx2 = sorted((s * (HW + .048), s * (HW + .060)))
        m.box(ax2, bx2, .36, .42, Z_FRONT - .24, Z_FRONT + .088, "bus_black")

    m.box(-HW - .02, HW + .02, .26, .49, Z_REAR - .088, Z_REAR - .018, "taxi_red")
    m.box(-HW - .034, HW + .034, .38, .44, Z_REAR - .118, Z_REAR - .102, "bus_black")        # rear rubbing strip
    for s in (-1, 1):
        ax, bx = sorted((s * (HW + .014), s * (HW + .034)))
        m.box(ax, bx, .26, .49, Z_REAR - .004, Z_REAR + .26, "taxi_red")
        ax2, bx2 = sorted((s * (HW + .048), s * (HW + .060)))
        m.box(ax2, bx2, .38, .44, Z_REAR - .088, Z_REAR + .24, "bus_black")

    # Front grille (horizontal chrome bars, NO maker emblem), rectangular headlamps + amber corner lamps
    m.box(-.36, .36, .54, .71, Z_FRONT + .014, Z_FRONT + .032, "bus_black")
    for gy in (.575, .625, .675):
        m.box(-.34, .34, gy, gy + .016, Z_FRONT + .046, Z_FRONT + .058, "ext_chrome")
    m.box(-.37, .37, .725, .748, Z_FRONT + .018, Z_FRONT + .048, "ext_chrome")               # chrome brow
    for s in (-1, 1):
        a, b = sorted((s * .40, s * .67))
        m.box(a, b, .54, .71, Z_FRONT + .014, Z_FRONT + .040, "em_head")
        ca, cb = sorted((s * .69, s * .80))
        m.box(ca, cb, .55, .70, Z_FRONT + .014, Z_FRONT + .036, "ext_amber")
        xa, xb = sorted((s * (HW + .014), s * (HW + .026)))
        m.box(xa, xb, .55, .70, Z_FRONT - .12, Z_FRONT - .005, "ext_amber")
        m.box(xa, xb, .64, .68, ZF_AX - .50, ZF_AX - .41, "ext_amber")

    # Rear tail lamp clusters (red + amber) and exhaust tip
    for s in (-1, 1):
        a, b = sorted((s * .44, s * .78))
        m.box(a, b, .64, .80, Z_REAR - .030, Z_REAR - .014, "em_tail")
        aa, ab = sorted((s * .44, s * .60))
        m.box(aa, ab, .57, .625, Z_REAR - .028, Z_REAR - .014, "ext_amber")
    m.tube((.44, .21, Z_REAR - .02), (.44, .21, Z_REAR - .11), .026, "steel", 8)

    # Number plate holders front & rear (blank pale plates, no real numbers)
    m.box(-.21, .21, .34, .44, Z_FRONT + .130, Z_FRONT + .142, "taxi_silver")
    m.box(-.21, .21, .62, .74, Z_REAR - .034, Z_REAR - .018, "taxi_silver")

    # Tall upright formal glasshouse (black opaque glass + silver roof + black window frames)
    yb = Y_BELT + .04
    xb = HW - .04
    if not door:
        m.quad([(-xb, yb, Z_WIN_F0), (xb, yb, Z_WIN_F0), (RW, Y_ROOF, Z_WIN_F1), (-RW, Y_ROOF, Z_WIN_F1)], "bus_black")
        m.quad([(xb, yb, Z_WIN_R0), (-xb, yb, Z_WIN_R0), (-RW, Y_ROOF, Z_WIN_R1), (RW, Y_ROOF, Z_WIN_R1)], "bus_black")
    m.quad([(-RW, Y_ROOF, Z_WIN_F1), (RW, Y_ROOF, Z_WIN_F1), (RW, Y_ROOF, Z_WIN_R1), (-RW, Y_ROOF, Z_WIN_R1)], "taxi_silver")
    m.quad([(-RW + .08, Y_ROOF + .022, Z_WIN_F1 - .06), (RW - .08, Y_ROOF + .022, Z_WIN_F1 - .06),
            (RW - .08, Y_ROOF + .022, Z_WIN_R1 + .06), (-RW + .08, Y_ROOF + .022, Z_WIN_R1 + .06)], "taxi_silver")

    for s in (-1, 1):
        side_q = [(s * xb, yb, Z_WIN_F0), (s * RW, Y_ROOF, Z_WIN_F1), (s * RW, Y_ROOF, Z_WIN_R1), (s * xb, yb, Z_WIN_R0)]
        if not door: m.quad(side_q if s > 0 else side_q[::-1], "bus_black")
        own = door and s > 0        # what belongs to the door swings with it
        def pillar(zf, zt, w, mat="taxi_silver"):
            x0, x1 = s * (xb + .018), s * (RW + .018)
            q = [(x0, yb, zf - w), (x0, yb, zf + w), (x1, Y_ROOF, zt + w), (x1, Y_ROOF, zt - w)]
            m.quad(q if s > 0 else q[::-1], mat)
        pillar(Z_WIN_F0 - .04, Z_WIN_F1 - .04, .036, "taxi_silver")       # A-pillar
        pillar(-.06, -.08, .038, "ext_grey")                               # B-pillar frame (contrasts against glass)
        if not own: pillar(-.96, -.90, .018, "ext_grey")                   # rear quarter-window bar
        pillar(Z_WIN_R0 + .06, Z_WIN_R1 + .06, .085, "taxi_silver")       # wide formal C-pillar
        m.tube((s * (xb + .020), yb + .01, Z_WIN_R0 + .05), (s * (xb + .020), yb + .01, Z_WIN_F0 - .05), .012, "ext_tyre", 4)
        m.tube((s * (RW + .020), Y_ROOF - .01, Z_WIN_R1 + .04), (s * (RW + .020), Y_ROOF - .01, Z_WIN_F1 - .04), .012, "ext_chrome", 4)

        # Subtle door seams (single outward strips, broken around side rubbing strip) & chrome handles
        xa, xbb = sorted((s * (HW + .014), s * (HW + .022)))
        xs = s * (HW + .014)
        for z_seam in (.84,) if own else (.84, -.06, -1.16):
            for ya, yb2 in ((.32, .415), (.480, Y_BELT - .03)):
                q = [(xs, ya, z_seam - .005), (xs, ya, z_seam + .005), (xs, yb2, z_seam + .005), (xs, yb2, z_seam - .005)]
                m.quad(q if s < 0 else q[::-1], "ext_grey")
        for zh in (.10,) if own else (.10, -.84):
            m.box(xa, xbb, .80, .835, zh - .065, zh + .065, "ext_chrome")
        for a, b in ((DOOR1 + .01, .92),) if own else ((-1.04, .92),): m.box(xa, xbb, .43, .465, a, b, "bus_black")
        if s < 0:
            m.box(xa, xbb, .64, .78, -1.68, -1.52, "ext_grey")             # LPG filler flap
        # Compact door wing mirrors (overall width <= 1.75 m)
        mx0, mx1 = sorted((s * (xb + .02), s * (xb + .095)))
        m.box(mx0, mx1, .95, 1.05, .64, .72, "bus_black")
        m.box(mx0 + s * .008, mx1 - s * .008, .96, 1.04, .612, .626, "ext_chrome")

    # Roof TAXI lightbox (for-hire warm glow)
    m.box(-.22, .22, Y_ROOF + .036, Y_ROOF + .068, -.08, .12, "steel")
    m.box(-.19, .19, Y_ROOF + .078, Y_ROOF + .175, -.05, .09, "em_warm")
    m.tube((0, Y_ROOF + .02, -.92), (0, Y_ROOF + .24, -.98), .005, "steel", 4)

    # Four 175/80R14 wheels
    for s in (-1, 1):
        wheel(m, s, ZF_AX, 1.455 / 2 - W_TYRE / 2 + .04)
        wheel(m, s, ZR_AX, 1.400 / 2 - W_TYRE / 2 + .04)

    return m


if __name__ == "__main__":
    mesh = taxi()
    assert mesh.tris() <= 6000, f"taxi: {mesh.tris()} tris"
    export(mesh, "taxi", OUT, {"type": "vehicle", "tags": ["vehicle"], "tier": "A", "faces": ["all"], "weight": 1.0})
