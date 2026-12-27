"""What moves and what can be used in the room of build_room.py, and the things that came with it: the front door, lamps with switches, a window
that slides, taps, toys. fixture() writes the list that the game reads (RoomLife.cs)."""
import math
import bpy, bmesh
from mathutils import Matrix, Vector
import room_kit as k
from room_kit import add, box, curve, front, lathe, loft, pillow, place, project, quad, rounded, tube, wall, P

LANTERN, KITCHEN, BEDSIDE, MOOD, TABLE, BATHROOM, CLOSET_, NIGHT, LANDING = range(9)
FIXTURES, SPOTS = [], []; BLIND = {}


def outward(o, way):
    """An open skin has no outside of its own: this is the way it is looked at from."""
    if sum(p.normal.dot(Vector(P(way))) * p.area for p in o.data.polygons) < 0: o.data.flip_normals()
    return o


def part(name, *things, fine=.07):
    """Pieces that move together. Cut small enough for light in their corners."""
    out = []
    for t in things: out += t if isinstance(t, list) else [t]
    for o in out:
        o["part"] = name; o["group"] = "part"
        b = bmesh.new(); b.from_mesh(o.data)
        for _ in range(5):
            long = [e for e in b.edges if e.calc_length() > fine]
            if not long: break
            bmesh.ops.subdivide_edges(b, edges=long, cuts=1, use_grid_fill=True)
        b.to_mesh(o.data); b.free()
    return out


def move(name, pivot=(0, 0, 0), axis=(0, 0, 0), turn=0, slide=(0, 0, 0), start=0, flat=(0, 0, 0), on=None):
    m = {"part": name, "pivot": pivot, "axis": axis, "from": math.radians(start), "turn": math.radians(turn), "slide": slide, "flat": flat}
    if on: m["in"] = on
    return m


def fixture(id, kind, lo, hi, words, sound, moves=(), seconds=.5, reach=1.9, lamp=None):
    f = {"id": id, "kind": kind, "lo": lo, "hi": hi, "reach": reach, "seconds": seconds, "words": words, "sound": sound, "moves": list(moves)}
    if lamp is not None: f["lamp"] = lamp
    FIXTURES.append(f)


def spot(at, yaw, zh, en, thing=None):
    s = {"at": at, "yaw": yaw, "name": [zh, en], "light": []}
    if thing: s["thing"] = thing
    SPOTS.append(s)


OPEN, SHUT = ["打開", "Open"], ["關上", "Shut"]; ON, OFF = ["開燈", "Light on"], ["關燈", "Light off"]


def switch(axis, at, u, y, way, lamps):
    """Rockers side by side in one plate. axis: the wall is across x or z, at that place; u: the middle along it."""
    n = len(lamps); w = .043 * n + .043; B = lambda d0, d1, a, b, c, d, mat, r: box(at + way * d0, at + way * d1, c, d, u + a, u + b, mat, r) if axis == "x" else box(u + a, u + b, c, d, at + way * d0, at + way * d1, mat, r)
    B(0, .008, -w / 2, w / 2, y - .043, y + .043, "white", .003); B(.0078, .0092, -.0215 * n - .002, .0215 * n + .002, y - .029, y + .029, "plastic", .001)
    for i, (id, lamp, zh, en) in enumerate(lamps):
        m = (i - (n - 1) / 2) * .043; name = "sw_" + id; part(name, B(.006, .0135, m - .0195, m + .0195, y - .027, y + .027, "white", .0025)); c = u + m; p = (at + way * .008, y, c) if axis == "x" else (c, y, at + way * .008)
        ax = (0, 0, way) if axis == "x" else (-way, 0, 0); lo = [at, y - .05, c - .024] if axis == "x" else [c - .024, y - .05, at]; hi = [at, y + .05, c + .024] if axis == "x" else [c + .024, y + .05, at]; j = 0 if axis == "x" else 2; lo[j] -= .03; hi[j] += .03
        fixture(id, "Switch", lo, hi, [[f"開{zh}", f"{en} on"], [f"關{zh}", f"{en} off"]], ["switch_on", "switch_off"], [move(name, p, ax, 14, start=-7)], .09, 1.9, lamp)


# =========================================================================================================== the front door

def front_door(B):
    """Panelled wood painted blue, shut in the wall at x = B; hinge at z = -2.21, the free side at z = -1.59. The leaf is 36 mm thick."""
    hinge, w, x0, x1 = -2.21, .604, B + .012, B + .048; z0, z1 = hinge + .004, hinge + .004 + w; H0, H1 = .016, 1.994; stile, leaf = .088, []
    def b(a0, a1, y0, y1, u0, u1, mat="paint", r=.0015, g="y"): leaf.append(box(a0, a1, y0, y1, u0, u1, mat, r, g))
    for a, c in ((z0, z0 + stile), (z1 - stile, z1)): b(x0, x1, H0, H1, a, c)
    for a, c in ((H0, .215), (.86, .985), (1.875, H1)): b(x0, x1, a, c, z0 + stile, z1 - stile, g="z")
    for y0, y1 in ((.215, .86), (.985, 1.875)):               # panels: a thin sheet, a field raised on it, mouldings round both sides
        u0, u1 = z0 + stile, z1 - stile; m = (x0 + x1) / 2; b(m - .004, m + .004, y0 + .034, y1 - .034, u0 + .034, u1 - .034, r=0)      # no corner inside the frame: it would bake black
        for s in (-1, 1):
            face = m + s * .005; top = m + s * .0135; rim = lambda e, x: [(x, y0 + e, u0 + e), (x, y0 + e, u1 - e), (x, y1 - e, u1 - e), (x, y1 - e, u0 + e)]
            leaf.append(outward(loft([rim(.034, face), rim(.060, top)], "paint", (False, True)), (s, 0, 0))); prof = [(.0015, .0172), (.006, .0175), (.010, .0135), (.015, .0125), (.021, .0075), (.026, .005), (.034, .005)]
            leaf.append(outward(loft([rim(e, m + s * d) for e, d in prof], "paint", (False, False)), (s, 0, 0)))
    leaf.append(box(x0 - .0015, x0, .03, .175, z0 + .02, z1 - .02, "brass", .0005))                  # a plate against shoes, inside
    for s, x in ((-1, x0), (1, x1)):
        # Back plate, cylinder, and a rose for the bolt over it.
        L = z1 - .052; t = (0, 0, 90 * -s)
        leaf.append(loft([[(x + s * d, 1.005 + y, L + z) for z, y in rounded(.040 - e, .235 - e, .018 - e / 2, 8)] for d, e in ((0, 0), (.004, 0), (.0062, .004))], "brass"))
        leaf.append(lathe([(.0135, 0), (.0135, .009), (.012, .011), (0, .011)], (x, .935, L), "brass", 28, turn=t)); leaf.append(lathe([(.024, 0), (.024, .005), (.021, .008), (0, .008)], (x, 1.215, L), "brass", 32, turn=t))
        for y in (.905, 1.105): leaf.append(lathe([(.0035, 0), (.0032, .0012), (0, .0014)], (x + s * .0062, y, L), "steel_plain", 12, turn=t))
        leaf.append(lathe([(.0125, 0), (.0125, .003), (.0085, .005), (.0075, .002), (0, .0015)], (x, 1.515, (z0 + z1) / 2), "brass", 28, turn=t))                     # the spy hole
        if s > 0:
            leaf.append(box(x + .0108, x + .0114, .931, .939, L - .0008, L + .0008, "dark", 0)); leaf.append(box(x + .0078, x + .0084, 1.211, 1.219, L - .0008, L + .0008, "dark", 0)); leaf.append(lathe([(.010, 0), (.010, .004), (0, .004)], (x + .006, 1.215, L), "steel_plain", 24, turn=t))
        else: leaf.append(tube([(x - .008, 1.215, L), (x - .018, 1.215, L)], .006, "brass", 14)); leaf.append(box(x - .024, x - .018, 1.197, 1.233, L - .0045, L + .0045, "brass", .002))
        lever = [tube([(x + s * .006, 1.045, L), (x + s * .045, 1.045, L)], .0085, "brass", 18), tube(curve([(x + s * .045, 1.045, L), (x + s * .049, 1.045, L - .012), (x + s * .048, 1.045, L - .05), (x + s * .046, 1.043, L - .090), (x + s * .044, 1.038, L - .112)], 6), [.0085, .0088, .0088, .0086, .0084, .0082] + [.0080] * 6 + [.0076] * 6 + [.0074] * 5 + [.007, .005], "brass", 18)]
        part("front_lever", lever); leaf.append(lathe([(.0125, 0), (.0125, .006), (.0095, .009)], (x + s * .006, 1.045, L), "brass", 28, turn=t))
    # Bolt and latch in the edge, three hinges, the chain inside, a number and a wish outside.
    leaf += [box(x0 + .008, x1 - .008, 1.0, 1.09, z1 - .0008, z1 + .0004, "brass", 0), box(x0 + .012, x1 - .012, 1.035, 1.055, z1, z1 + .003, "steel_plain", .001)]
    for y in (.24, 1.02, 1.78): leaf.append(tube([(B - .001, y - .045, hinge), (B - .001, y + .045, hinge)], .0055, "brass", 14)); [leaf.append(lathe([(0, 0), (.0065, .001), (.0065, .004), (0, .006)], (B - .001, y + s_ - .003, hinge), "brass", 14)) for s_ in (.047, -.047)]; leaf.append(box(B + .0005, B + .012, y - .042, y + .042, hinge + .002, hinge + .005, "brass", 0))
    y = 1.36; leaf.append(box(x0 - .006, x0, y - .011, y + .011, z1 - .14, z1 - .022, "brass", .002)); leaf.append(box(x0 - .0075, x0 - .0055, y - .003, y + .003, z1 - .13, z1 - .045, "dark", 0)); c = [(x0 - .012, y, z1 - .125), (x0 - .013, y - .05, z1 - .115), (x0 - .012, y - .085, z1 - .10), (x0 - .013, y - .115, z1 - .105)]
    for i, q in enumerate(curve(c, 5)[:-1]): r = .0052; e = [(q[0] + (r * .5 * math.cos(a) if i % 2 else 0), q[1] + r * math.sin(a), q[2] + (0 if i % 2 else r * .55 * math.cos(a))) for a in [t * math.pi / 5 for t in range(11)]]; leaf.append(tube(e, .0011, "brass", 5, caps=False))
    n = (z0 + z1) / 2; card = lambda y0, y1, u0, u1, cell, x: add("card", [(x, y0, u1), (x, y0, u0), (x, y1, u0), (x, y1, u1)], [(0, 1, 2, 3)], "door_card", [(cell[0], cell[1]), (cell[2], cell[1]), (cell[2], cell[3]), (cell[0], cell[3])])
    leaf.append(loft([[(x1 + d, 1.655 + y, n + z) for z, y in rounded(.10 - e, .056 - e, .008, 6)] for d, e in ((0, 0), (.0025, 0), (.0035, .002))], "brass")); leaf.append(card(1.632, 1.678, n - .044, n + .044, (0, .5, .5, .75), x1 + .0041))
    q = .092; d = add("wish", [(x1 - .0105 + .009, 1.31 - q, n), (x1 - .0015, 1.31, n - q), (x1 - .0015, 1.31 + q, n), (x1 - .0015, 1.31, n + q)], [(0, 1, 2, 3)], "door_card", [(0, 0), (.5, 0), (.5, .5), (0, .5)]); leaf.append(d)
    part("front_leaf", leaf)
    # What stays: boards round the opening on both sides, thin linings, a threshold.
    still = []
    for x, xx in ((B - .009, B - .0005), (B + .1105, B + .124)):
        for a in ((-1.90 - .425, -1.90 - .305), (-1.90 + .305, -1.90 + .425)): still.append(box(x, xx, 0, 2.115, *a, "teak", .003, "y"))
        still.append(box(x, xx, 1.9985, 2.115, -1.90 - .305, -1.90 + .305, "teak", .003, "z"))
    for u, s in ((-2.21, 1), (-1.59, -1)): still.append(box(B - .001, B + .111, .012, 1.999, u, u + s * .0025, "teak", 0, "y")); still.append(box(B + .050, B + .060, .014, 1.99, u + s * .0025, u + s * .018, "dark", .001))
    still += [box(B - .001, B + .111, 1.9965, 1.9995, -2.21, -1.59, "teak", 0, "z"), box(B + .050, B + .060, 1.978, 1.9965, -2.205, -1.595, "dark", .001), box(B - .004, B + .114, .0142, .0162, -2.2095, -1.5905, "steel_plain", .0008, "z")]
    for o in part("front_frame", still): pass


# =========================================================================================================== the window

def window(A, RIGHT, GLASS):
    """Two steel sashes on two rails. The one on the right slides behind the other."""
    y0, y1, z = .985, 2.33, GLASS + .055; m = (A + RIGHT) / 2 - .02
    for a in ((A, RIGHT, y0, y0 + .022, z - .010, z + .060), (A, RIGHT, y1 - .022, y1, z - .010, z + .060), (A, A + .022, y0, y1, z - .010, z + .060), (RIGHT - .022, RIGHT, y0, y1, z - .010, z + .060)): box(*a, "black", .002)
    def sash(x0, x1, zz, latch):
        out = []; e = .030
        for a in ((x0, x0 + e, y0 + .022, y1 - .022), (x1 - e, x1, y0 + .022, y1 - .022), (x0 + e, x1 - e, y0 + .022, y0 + .022 + e * 1.3), (x0 + e, x1 - e, y1 - .022 - e, y1 - .022)): out.append(box(*a, zz - .009, zz + .009, "black", .002))
        g = add("glass", [(x0 + e, y0 + .06, zz), (x1 - e, y0 + .06, zz), (x1 - e, y1 - .05, zz), (x0 + e, y1 - .05, zz)], [(0, 1, 2, 3)], "glass", [(x0, y0), (x1, y0), (x1, y1), (x0, y1)]); out.append(g)
        if latch: x = x0 + e / 2; out += [box(x - .008, x + .008, 1.50, 1.62, zz - .017, zz - .009, "steel_plain", .003), tube(curve([(x, 1.52, zz - .016), (x, 1.53, zz - .034), (x, 1.59, zz - .034), (x, 1.60, zz - .016)], 5), .0045, "steel_plain", 10)]
        return out
    for o in sash(A + .022, m + .030, z + .036, False): o["still"] = 1
    part("sash", sash(m, RIGHT - .022, z + .010, True))
    fixture("window", "Toggle", [A, 1.0, GLASS], [RIGHT, 1.56, GLASS + .12], [["推開窗", "Open the window"], ["關窗", "Shut the window"]], ["window_open", "window_shut"], [move("sash", slide=(-(RIGHT - .022 - m) + .035, 0, 0))], 1.25, 3.4)


def blind(A, RIGHT, GLASS):
    z = GLASS - .065; low, high, n = 1.02, 2.315, 38; pitch = (high - low) / (n - 1); W = .0235
    box(A + .012, RIGHT - .012, 2.325, 2.375, z - .026, z + .026, "slat", .003); down = .55; rail = high - (high - low) * down
    def slat(y, tilt):
        v = []; X = [A + .02 + (RIGHT - A - .04) * i / 24 for i in range(25)]
        for x in X:
            for u in (-1, -.5, 0, .5, 1): h = .0026 * (1 - u * u); v += [(x, y + math.sin(tilt) * u * W + (h + d) * math.cos(tilt), z + math.cos(tilt) * u * W) for d in (.0011, -.0011)]
        f = []
        for i in range(24):
            q = i * 10; f += [(q + a, q + a + 2, q + a + 12, q + a + 10) for a in (0, 2, 4, 6)] + [(q + a + 1, q + a + 11, q + a + 13, q + a + 3) for a in (0, 2, 4, 6)] + [(q, q + 10, q + 11, q + 1), (q + 8, q + 9, q + 19, q + 18)]
        return project(add("slat", v, f, "slat"), "slat")
    part("slat", slat(1.95, 0), fine=.12)
    for i in range(n):                                        # for the light: the others as they hang at first
        y = high - i * pitch
        if y > rail + .03 and abs(y - 1.95) > pitch / 2: slat(y, -.24)["group"] = "shut"
    part("blind_rail", box(A + .018, RIGHT - .018, low - .020, low, z - .024, z + .024, "slat", .003))
    part("blind_cord", [tube([(x, high + .01, z + d), (x, low - .01, z + d)], .0009, "cord", 5) for x in (A + .25, -.065, RIGHT - .25) for d in (-.022, .022)], fine=.2)
    tube([(RIGHT - .06, 2.33, z - .03), (RIGHT - .058, 1.42, z - .033)], .0011, "cord", 5); lathe([(0, 0), (.006, .004), (.008, .022), (.003, .034), (0, .035)], (RIGHT - .058, 1.385, z - .033), "teak", 12); tube([(A + .06, 2.33, z - .03), (A + .058, 1.62, z - .034)], .0035, "teak", 8)
    BLIND.update(low=low, high=high, pitch=pitch, slats=n, slat=[0, 1.95, z], down=down)
    fixture("blind", "Blind", [A, 1.56, z - .04], [RIGHT, 2.38, z + .04], [["轉動葉片　滾輪：升降", "Turn the slats   Wheel: up, down"]] * 2, ["blind_turn", "blind_turn"], (), 1, 3.4)


# =========================================================================================================== lamps

def lamps(A, B, C):
    """A small lamp of glass on the cupboard by the door, a moon on the shelf, and light along the bed, the beam and the head."""
    x, z = B - .098, -1.40; y = .92; lathe([(0, 0), (.040, 0), (.042, .004), (.040, .010), (.013, .016), (.010, .03), (.010, .125), (.014, .130), (0, .131)], (x, y, z), "brass", 36)
    lathe([(.075, .118), (.0785, .122), (.077, .145), (.066, .175), (.045, .196), (.018, .206), (0, .207)], (x, y, z), "paper_table", 44, uv=True); lathe([(0, .121), (.074, .121)], (x, y, z), "down_table", 36); tube([(x, y + .008, z - .038), (x + .04, y + .004, z - .06), (B - .004, y + .003, z - .07)], .0022, "black", 6)
    fixture("table_lamp", "Toggle", [x - .085, y, z - .085], [x + .085, y + .22, z + .085], [ON, OFF], ["switch_on", "switch_off"], (), .1, 2.0, TABLE)
    fixture("bed_lamp", "Toggle", [A, .98, -.375], [A + .15, 1.18, -.225], [ON, OFF], ["switch_on", "switch_off"], (), .1, 2.6, BEDSIDE)
    c = (A + .078, .98, .70); lathe([(.030, 0), (.032, .006), (.022, .012)], c, "teak", 28); m = lathe([(.066 * math.cos(math.radians(a)), .074 + .066 * math.sin(math.radians(a))) for a in range(-80, 91, 5)], c, "moon", 48, uv=True)
    box(A + .02, B - .02, .030, .036, -.548, -.542, "mood", 0); box(A + .03, 1.17, 2.404, 2.410, -.070, -.062, "mood", 0); box(A, 1.20, 2.375, 2.42, -.112, -.100, "white", .002)
    box(A + .152, A + .156, .942, .948, -.56, .84, "mood", 0)


# =========================================================================================================== water

def tap_and_stream(id, words, lever, pivot, axis, turn, lo, hi, stream, r, sound):
    part("tap_" + id, lever); s = stream if not isinstance(stream[0], tuple) else [tube(stream, [r * (1 - .25 * i / (len(stream) - 1)) for i in range(len(stream))], "water", 12)]
    for q in s: q["part"] = "stream_" + id; q["group"] = "water"
    fixture("tap_" + id, "Tap", lo, hi, words, [sound, "tap_shut"], [move("tap_" + id, pivot, axis, turn)], .35, 1.8)


def water_top(name, loop, y):
    o = loft([[(x, y, z) for x, z in loop], [(x * .5 + sum(q[0] for q in loop) / len(loop) * .5, y, z * .5 + sum(q[1] for q in loop) / len(loop) * .5) for x, z in loop], [(x * .05 + sum(q[0] for q in loop) / len(loop) * .95, y, z * .05 + sum(q[1] for q in loop) / len(loop) * .95) for x, z in loop]], "water", (False, True)); o["part"] = name; o["group"] = "water"; return o


# =========================================================================================================== on the walls, on the bed

def framed(cell, axis, at, u, y, w, h, way, mat="black"):
    """A small picture of four on one sheet, in a frame with a mount."""
    c0, c1 = (cell % 2) / 2, (cell // 2) / 2; uv = [(c0, 1 - c1 - .5), (c0 + .5, 1 - c1 - .5), (c0 + .5, 1 - c1), (c0, 1 - c1)]; d = at + way * .012; s = way if axis == "x" else -way
    q = [(u - s * w / 2 * -1, y - h / 2), (u + s * w / 2 * -1, y - h / 2), (u + s * w / 2 * -1, y + h / 2), (u - s * w / 2 * -1, y + h / 2)]; v = [(d, b, a) if axis == "x" else (a, b, d) for a, b in q]
    o = add("art", v, [(0, 1, 2, 3)], "art", uv); want = Vector(P((way, 0, 0) if axis == "x" else (0, 0, way)))
    if o.data.polygons[0].normal.dot(want) < 0: o.data.flip_normals()
    e = .012
    for a0, a1, b0, b1 in ((u - w / 2 - e, u + w / 2 + e, y - h / 2 - e, y - h / 2 + .002), (u - w / 2 - e, u + w / 2 + e, y + h / 2 - .002, y + h / 2 + e), (u - w / 2 - e, u - w / 2 + .002, y - h / 2, y + h / 2), (u + w / 2 - .002, u + w / 2 + e, y - h / 2, y + h / 2)):
        box(*((at, at + way * .020, b0, b1, a0, a1) if axis == "x" else (a0, a1, b0, b1, at, at + way * .020)), mat, .0015, "y" if b1 - b0 > a1 - a0 else "x")


def walls(A, B, PART):
    # Three pictures over the stools, a shelf under them with a plant that hangs down.
    framed(0, "x", A, -1.27, 1.93, .30, .40, 1, "teak"); framed(1, "x", A, -.86, 2.03, .22, .29, 1); framed(2, "x", A, -.86, 1.67, .22, .29, 1, "teak")
    box(A, A + .13, 1.500, 1.522, -1.43, -.72, "teak", .003, "z", skip="l"); [box(A, A + .10, 1.44, 1.500, z, z + .010, "black", .001) for z in (-1.36, -.80)]
    b = __import__("build_room").borrow if "build_room" in __import__("sys").modules else __import__("__main__").borrow
    b("potted_plant_04", (A + .066, 1.522, -1.18), (0, 40, 0), .55); k.books(-1.40, -1.26, 1.522, A + .115, .09, "z", 1, 21, (.12, .16)); lathe([(0, 0), (.020, 0), (.026, .014), (.022, .040), (.010, .058), (.012, .070), (.009, .070), (0, .055)], (A + .066, 1.522, -1.04), "sage", 28)
    # By the front door: a rail with a coat, a bag and an umbrella; a calendar; the clock between the doors at the back.
    x = B; box(x - .018, x, 1.70, 1.775, -3.28, -2.50, "teak", .003, "z", skip="r")
    for z in (-3.18, -2.99, -2.80, -2.61): tube(curve([(x - .018, 1.735, z), (x - .050, 1.728, z), (x - .066, 1.745, z), (x - .066, 1.765, z)], 5), .005, "brass", 10); lathe([(0, 0), (.009, .003), (.010, .008), (.006, .013), (0, .014)], (x - .066, 1.763, z), "brass", 16)
    k.garment((x - .066, 1.76, -3.18), .40, .92, "cloth0", .50, 41, .050)
    # A cloth bag on two loops.
    z = -2.80; L = []
    for j in range(15):
        t = j / 14; w = .165 + .012 * math.sin(t * 3); d = .012 + .030 * math.sin(min(1, t * 1.3) * math.pi * .6); L.append([(x - .055 + d * math.sin(a) * (1 + .12 * math.sin(3 * a + t * 5)), 1.42 - t * .38, z + w * math.copysign(abs(math.cos(a)) ** .6, math.cos(a))) for a in [2 * math.pi * i / 40 for i in range(40)]])
    loft(L, "cloth1", (False, True)); [tube(curve([(x - .055 + s * .010, 1.42, z - .07), (x - .062 + s * .004, 1.60, z - .035), (x - .066, 1.752, z), (x - .062 + s * .004, 1.60, z + .035), (x - .055 + s * .010, 1.42, z + .07)], 6), .006, "cloth1", 8) for s in (-1, 1)]
    z = -2.61; tube(curve([(x - .066, 1.752, z - .010), (x - .066, 1.775, z), (x - .066, 1.755, z + .012), (x - .066, 1.69, z + .012)], 5), .006, "teak", 10); lathe([(.004, 0), (.007, .02), (.022, .20), (.026, .42), (.030, .50), (.020, .56), (.008, .58), (.006, .62)], (x - .066, 1.075, z + .012), "umbrella", 24); tube([(x - .066, 1.03, z + .012), (x - .066, 1.08, z + .012)], .003, "steel_plain", 8)
    c = (.4775, 2.02, PART); lathe([(.128, 0), (.132, .004), (.132, .026), (.128, .031), (.122, .031), (.121, .020)], c, "black", 64, turn=(90, 0, 0)); lathe([(0, .018), (.122, .018)], c, "clockface", 64, turn=(90, 0, 0))
    for i in range(12): a = i * math.pi / 6; r = .102; q = box(-.0022 if i % 3 else -.0035, .0022 if i % 3 else .0035, r - .010, r + .010, PART + .0182, PART + .0192, "black", 0); place(q, (0, 0, 0), (0, 0, -math.degrees(a))); place(q, (c[0], c[1], 0))
    for n, w, l, d in (("hand_h", .0042, .062, .022), ("hand_m", .0030, .092, .0245)): part(n, box(c[0] - w, c[0] + w, c[1] - .014, c[1] + l, PART + d, PART + d + .0014, "black", .0004), fine=.2)
    lathe([(.007, .018), (.007, .028), (0, .029)], c, "red", 20, turn=(90, 0, 0))


def plush(name, blobs, mat, detail=.0065):
    """A soft toy: balls grown together. blobs: x, y, z, and radii."""
    v, f = [], []
    b = bmesh.new()
    for x, y, z, rx, ry, rz in blobs:
        bmesh.ops.create_uvsphere(b, u_segments=28, v_segments=18, radius=1, matrix=Matrix.Translation(P((x, y, z))) @ Matrix.Diagonal((rx, rz, ry, 1)))
    me = bpy.data.meshes.new(name); b.to_mesh(me); b.free(); o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o); m = o.modifiers.new("r", "REMESH"); m.mode = "VOXEL"; m.voxel_size = detail; m.use_smooth_shade = True; s = o.modifiers.new("s", "SMOOTH"); s.factor = .6; s.iterations = 9
    o.data = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get())); o.modifiers.clear(); o.data.materials.append(bpy.data.materials[mat]); o.data.polygons.foreach_set("use_smooth", [True] * len(o.data.polygons)); o["group"] = "props"; return project(o, mat)


def eye(x, y, z, r=.0075): return lathe([(0, -r * .3), (r, 0), (r * .8, r * .5), (0, r * .75)], (x, y, z), "blackglass", 16, turn=(90, 0, 0))


def toys(A, RIGHT, top):
    # A bear, sitting; built about its seat, face to +z, then turned to look into the room.
    bear = [plush("bear", [(0, .085, 0, .078, .092, .068), (0, .205, .006, .066, .060, .060), (-.052, .258, 0, .024, .024, .014), (.052, .258, 0, .024, .024, .014), (-.088, .120, .022, .026, .055, .028), (.088, .120, .022, .026, .055, .028), (-.055, .030, .080, .034, .031, .060), (.055, .030, .080, .034, .031, .060)], "bear"),
            plush("snout", [(0, .190, .056, .029, .023, .024), (0, .085, .040, .050, .062, .036)], "cream_plush"), eye(-.026, .218, .061), eye(.026, .218, .061), loft([[(.010 * math.cos(t * math.pi / 8), .199 + .007 * math.sin(t * math.pi / 8), .078 + d) for t in range(16)] for d in (0, .004)], "blackglass")]
    [bear.append(plush("sole", [(s * .055, .032, .134, .019, .019, .008)], "cream_plush", .004)) for s in (-1, 1)]; bear.append(tube([(.058 * math.cos(a), .152 + .004 * math.sin(3 * a), .004 + .052 * math.sin(a)) for a in [t * math.pi / 16 for t in range(33)]], .009, "scarf", 10, caps=False)); bear.append(tube(curve([(.02, .150, .055), (.030, .125, .070), (.034, .085, .078)], 5), .009, "scarf", 10))
    place(bear, (.28, top, .62), (-6, 196, 0), 1.18)
    # A rabbit with long ears, leaning on the cushions.
    hare = [plush("hare", [(0, .070, 0, .060, .076, .054), (0, .172, .004, .049, .046, .046), (-.022, .255, -.006, .015, .062, .010), (.026, .245, -.010, .015, .058, .010), (-.066, .090, .020, .019, .046, .020), (.066, .090, .020, .019, .046, .020), (-.042, .024, .062, .025, .023, .050), (.042, .024, .062, .025, .023, .050)], "hare"), eye(-.020, .180, .046, .006), eye(.020, .180, .046, .006), plush("nose", [(0, .164, .048, .012, .009, .009)], "pinkish", .003)]
    place(hare, (-.60, top + .012, .60), (-10, 150, 0), 1.12)
    # A bolster in stripes along the window, and a round cushion.
    b = lathe([(0, 0), (.055, .002), (.078, .012), (.086, .04), (.088, .20), (.086, .36), (.078, .388), (.055, .398), (0, .40)], (0, 0, 0), "stripes", 40, uv=True); place(b, (.72, top + .088, .745), (0, 0, -90)); place(b, (0, 0, 0), (0, 3, 0), 1, (.72, top, .745))
    r = pillow(.36, .36, "round", 8, uv=(.36, .36)); m = r.data
    for v in m.vertices: x, y = v.co.x, v.co.y; q = max(abs(x), abs(y)); l = math.hypot(x, y) or 1; v.co.x, v.co.y = x * q / l * 1.08, y * q / l * 1.08
    place(r, (.02, top + .155, .66), (62, 12, 0))
