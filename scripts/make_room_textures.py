"""Surfaces for the modelled room (blender/build_room.py): photographs of materials made smaller and packed, tiles and pictures drawn here.

  python3 scripts/make_room_textures.py DIR      DIR/tex/NAME/{d,n,r}.jpg and DIR/models/NAME/, all CC0

Every surface is two files: room_NAME.jpg is its colour; room_NAME_n.jpg holds the slope in red and green, OpenGL's way, and the
roughness in blue."""
import json, os, pathlib, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFont

OUT = pathlib.Path(__file__).resolve().parents[1] / "assets/textures"; SRC = pathlib.Path(sys.argv[1]); rng = np.random.default_rng(5)


def lin(a): return np.where(a <= .04045, a / 12.92, ((a + .055) / 1.055) ** 2.4)
def srgb(a): a = np.clip(a, 0, 1); return np.where(a <= .0031308, a * 12.92, 1.055 * a ** (1 / 2.4) - .055)
def image(a): return Image.fromarray((np.clip(a, 0, 1) * 255 + .5).astype(np.uint8))
def read(f, size, mode="RGB"): return np.asarray(Image.open(f).convert(mode).resize((size, size), Image.LANCZOS), np.float32) / 255


def write(name, colour, normal, rough, q=90):
    """colour linear, normal -1..1 in x and y, rough 0..1."""
    image(srgb(colour)).save(OUT / f"room_{name}.jpg", quality=q)
    image(np.dstack([normal[..., 0] * .5 + .5, normal[..., 1] * .5 + .5, rough])).save(OUT / f"room_{name}_n.jpg", quality=92, subsampling=0)
    print(name, colour.shape[0], sum((OUT / f"room_{name}{s}.jpg").stat().st_size for s in ("", "_n")) // 1024, "KB")


def photo(name, src, size, mean=None, keep=1.0, rough=1.0):
    """mean: the average colour it should have, linear; keep: how much of its own contrast stays."""
    d = SRC / "tex" / src; c = lin(read(d / "d.jpg", size)); n = read(d / "n.jpg", size)[..., :2] * 2 - 1; r = read(d / "r.jpg", size, "L")
    if mean is not None: m = c.mean((0, 1)); c = np.asarray(mean) * (1 + (c / m - 1) * keep)
    write(name, c, n, np.clip(r * rough, .04, 1))


def slope(h, scale):
    """The normal of a height field that repeats; h in pixels."""
    dx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * .5 * scale; dy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * .5 * scale
    l = np.sqrt(dx * dx + dy * dy + 1); return np.dstack([-dx / l, dy / l])


def blur(a, r):
    """A blur that repeats."""
    f = np.fft.fftfreq(a.shape[0])[:, None] ** 2 + np.fft.rfftfreq(a.shape[1])[None] ** 2
    return np.fft.irfft2(np.fft.rfft2(a) * np.exp(-2 * np.pi ** 2 * r * r * f), a.shape).astype(np.float32)


def soft_noise(n, r): a = blur(rng.standard_normal((n, n)).astype(np.float32), r); return a / a.std()


def tiles(name, size, nx, ny, gap, colours, grout, rough, uneven, depth=2.2, lip=5):
    """A sheet of glazed tiles, nx by ny. gap and lip in pixels; uneven: how far each leans and bulges."""
    y, x = np.mgrid[0:size, 0:size].astype(np.float32); w, h = size / nx, size / ny; i, j = (x // w).astype(int), (y // h).astype(int); u, v = x % w, y % h
    e = np.minimum(np.minimum(u, w - 1 - u), np.minimum(v, h - 1 - v)); tile = np.clip((e - gap / 2) / 1.2, 0, 1); edge = np.clip((e - gap / 2) / lip, 0, 1); dome = 1 - (1 - edge) ** 2
    pick = rng.integers(0, len(colours), (ny, nx)); shade = 1 + rng.normal(0, .05, (ny, nx)); lean = rng.normal(0, uneven, (ny, nx, 2))
    wave = soft_noise(size, size / 40) * uneven * 9 + soft_noise(size, size / 130) * uneven * 2.5
    c = np.asarray(colours)[pick][j, i] * shade[j, i][..., None] * (1 + .035 * soft_noise(size, size / 60))[..., None]
    c = c * tile[..., None] + np.asarray(grout) * (1 + .06 * soft_noise(size, 2))[..., None] * (1 - tile[..., None])
    height = dome * depth * lip * .4 + (wave + lean[j, i, 0] * (u - w / 2) + lean[j, i, 1] * (v - h / 2)) * tile
    r = np.where(tile > .5, rough + .03 * soft_noise(size, size / 80), .85)
    write(name, c, slope(height, 1), np.clip(r, .05, 1), 92)


def rug():
    """Carpet with a woven border and thin lines across, in wool white and clay."""
    n = 1024; d = SRC / "tex/Carpet016"; c = lin(np.tile(read(d / "d.jpg", 512), (2, 2, 1))); g = c.mean(2) / c.mean(); y, x = np.mgrid[0:n, 0:n] / n
    base = np.zeros((n, n, 3)) + (.52, .45, .35); clay = np.array((.36, .17, .085)); dark = np.array((.10, .085, .07))
    wob = .0016 * soft_noise(n, 6); e = np.minimum(np.minimum(x, 1 - x) * 3.0, np.minimum(y, 1 - y)) + wob      # three times as wide as deep
    for a, b, k in ((.055, .085, clay), (.105, .113, dark)): m = ((e > a) & (e < b))[..., None]; base = np.where(m, k, base)
    inner = e > .16
    for t in np.linspace(.12, .88, 9): m = (inner & (np.abs(x * 1 + wob - t) < .0035) & ((y * 34).astype(int) % 2 == 0))[..., None]; base = np.where(m, clay, base)
    c = base * (.35 + .65 * g[..., None]); nm = np.tile(read(d / "n.jpg", 512)[..., :2] * 2 - 1, (2, 2, 1)); write("rug", c, nm, np.full((n, n), .95))


def picture():
    """For the frame over the bed: a tram of a harbour at night in two blues, cut like lino."""
    W, H = 1024, 780; im = Image.new("RGB", (W, H), (236, 231, 218)); d = ImageDraw.Draw(im); r = np.random.default_rng(3); blue, deep, white = (32, 74, 128), (16, 38, 74), (236, 231, 218)
    x0, y0, x1, y1 = 70, 70, W - 70, H - 70; d.rectangle((x0, y0, x1, y1), fill=blue)
    d.ellipse((650, 120, 800, 270), fill=white)
    for k in range(40): y = 95 + k * 9; a = r.integers(x0, x1 - 120); d.line((a, y, a + r.integers(40, 160), y + r.integers(-2, 3)), fill=(54, 100, 156), width=3)
    x = x0
    while x < x1 - 20:                                      # houses along the water
        w = int(r.integers(38, 84)); h = int(r.integers(90, 290)); b = min(x + w, x1); d.rectangle((x, 470 - h, b, 470), fill=deep)
        for wy in range(470 - h + 14, 455, 20):
            for wx in range(x + 8, b - 10, 14):
                if r.random() < .55: d.rectangle((wx, wy, wx + 6, wy + 9), fill=white)
        x += w + int(r.integers(0, 5))
    for k in range(26):                                     # waves
        y = 482 + k * 9
        for a in range(x0, x1, 46): s = r.integers(-8, 8); d.arc((a + s, y - 8, a + s + 40, y + 10), 200, 340, fill=white if k % 3 else deep, width=3)
    d.polygon([(300, 590), (560, 590), (530, 640), (330, 640)], fill=deep); d.line((430, 590, 430, 400), fill=white, width=5)      # a junk
    for s in range(3): d.polygon([(424 - s * 4, 410 + s * 56), (330 - s * 14, 440 + s * 52), (338 - s * 14, 485 + s * 50), (424, 462 + s * 56)], fill=white); d.polygon([(438, 415 + s * 56), (520 + s * 8, 445 + s * 50), (514 + s * 8, 485 + s * 50), (438, 462 + s * 56)], fill=(196, 208, 220))
    for q in ((0, 0, W, y0), (0, y1, W, H), (0, 0, x0, H), (x1, 0, W, H)): d.rectangle(q, fill=white)
    a = lin(np.asarray(im, np.float32) / 255); a = np.asarray(Image.fromarray((srgb(a) * 255).astype(np.uint8)).resize((1024, 1024), Image.LANCZOS), np.float32) / 255
    write("picture", lin(a) * .9, np.zeros((1024, 1024, 2)), np.full((1024, 1024), .55))


def lantern():
    """The paper of the lamp, lit from inside: fibres, and the shadow of the wire. Round once, from top to bottom."""
    n = 512; y, x = np.mgrid[0:n, 0:n] / n; wire = np.exp(-((((y * 15) % 1) - .5) / .06) ** 2) * .22; seam = np.exp(-((((x * 8) % 1) - .5) / .02) ** 2) * .10
    a = (1 - wire - seam) * (1 + .05 * soft_noise(n, 3)) * (.74 + .36 * np.exp(-((y - .60) / .34) ** 2)); write("paper", np.clip(a, 0, 1.15)[..., None] * np.array((.86, .80, .70)), np.zeros((n, n, 2)), np.full((n, n), .9))


BORROWED = "food_lime_01 lemon potted_plant_02 potted_plant_04 rubber_duck_toy tea_set_01 vintage_suitcase wicker_basket_01 wooden_cutting_board".split()


def paint():
    """Gloss paint laid on with a brush, up and down; its colour is the business of whoever uses it."""
    n = 1024; strokes = np.fft.irfft2(np.fft.rfft2(rng.standard_normal((n, n))) * np.exp(-2 * np.pi ** 2 * ((np.fft.fftfreq(n)[:, None] * 60) ** 2 + (np.fft.rfftfreq(n)[None] * 1.6) ** 2)), (n, n)); strokes /= strokes.std(); wide = soft_noise(n, 60); fine = soft_noise(n, 1.2)
    write("paint", np.clip(.92 + .035 * wide + .018 * strokes, 0, 1)[..., None] * np.ones(3), slope(strokes * .55 + fine * .05, 1), np.clip(.34 + .05 * wide + .03 * strokes, .05, 1), 90)


LETTERS = str(OUT.parent / "fonts/LXGWWenKaiTC-Bold.ttf")


def door():
    """A wish for luck on red paper, and a number on brass. One sheet: the paper lower left, the plate above it."""
    n = 1024; im = Image.new("RGB", (n, n), (150, 18, 14)); d = ImageDraw.Draw(im); gold = (226, 172, 74); d.rectangle((14, n // 2 + 14, n // 2 - 14, n - 14), outline=gold, width=7); d.rectangle((30, n // 2 + 30, n // 2 - 30, n - 30), outline=gold, width=2)
    t = Image.new("L", (n // 2, n // 2), 0); ImageDraw.Draw(t).text((n // 4, n // 4), "福", font=ImageFont.truetype(LETTERS, 300), fill=255, anchor="mm"); t = t.rotate(-45, resample=Image.BICUBIC); im.paste(gold, (0, n // 2), t)      # it stands on its corner on the door
    d.rectangle((0, n // 4, n // 2, n // 2 - 1), fill=(196, 148, 74)); d.text((n // 4, n * 3 // 8), "14", font=ImageFont.truetype(LETTERS, 200), fill=(40, 26, 12), anchor="mm")
    a = lin(np.asarray(im, np.float32) / 255); a *= (1 + .05 * soft_noise(n, 3))[..., None]; rough = np.full((n, n), .75); rough[n // 4:n // 2, :n // 2] = .35; write("door", a, np.zeros((n, n, 2)), rough)


def art():
    """Four small pictures of our own: a bus in the rain, leaves cut from paper, the lines of a town without names, a boat of red and gold."""
    c = 1024; S = 2048; im = Image.new("RGB", (S, S)); r = np.random.default_rng(9)
    def sheet(i, ground): im.paste(ground, (i % 2 * c, i // 2 * c, i % 2 * c + c, i // 2 * c + c)); q = Image.new("RGB", (c, c), ground); return q, ImageDraw.Draw(q)
    q, d = sheet(0, (28, 44, 62)); d.rectangle((0, 760, c, c), fill=(18, 28, 40)); d.ellipse((640, 90, 860, 260), fill=(240, 214, 150))
    for x, h in ((40, 420), (170, 300), (300, 480), (720, 380), (860, 520)): d.rectangle((x, 760 - h, x + 118, 760), fill=(38, 58, 78)); [d.rectangle((x + 16 + 30 * i, 780 - h + 44 * j, x + 30 + 30 * i, 800 - h + 44 * j), fill=(236, 190, 104)) for i in range(3) for j in range(h // 44 - 1) if r.random() < .5]
    d.rounded_rectangle((250, 420, 790, 850), 26, fill=(176, 44, 34)); d.rectangle((250, 630, 790, 652), fill=(236, 220, 186)); [d.rounded_rectangle((280 + 100 * i, 462, 364 + 100 * i, 590), 8, fill=(250, 220, 150)) for i in range(5)]; [d.rounded_rectangle((280 + 100 * i, 676, 364 + 100 * i, 770), 8, fill=(250, 220, 150)) for i in range(4)]; d.rectangle((690, 676, 762, 846), fill=(60, 26, 24)); [d.ellipse((x, 796, x + 96, 892), fill=(16, 18, 22)) for x in (316, 640)]
    [d.line((x, y, x - 14, y + 62), fill=(120, 146, 168), width=3) for x, y in zip(r.integers(0, c, 90), r.integers(0, c, 90))]; im.paste(q, (0, 0))
    q, d = sheet(1, (232, 222, 200))
    for k in range(9):
        x, y, a, l, w = 200 + k % 3 * 300 + r.integers(-40, 40), 220 + k // 3 * 290 + r.integers(-40, 40), r.uniform(0, 6.28), r.uniform(150, 210), r.uniform(46, 74); col = [(44, 84, 62), (196, 110, 60), (30, 62, 84), (120, 140, 92)][k % 4]
        p = [(x + math_cos(a) * l * t * 1.0 - math_sin(a) * w * s * np.sin(np.pi * (t + 1) / 2) ** .8, y + math_sin(a) * l * t + math_cos(a) * w * s * np.sin(np.pi * (t + 1) / 2) ** .8) for s, ts in ((1, np.linspace(-1, 1, 24)), (-1, np.linspace(1, -1, 24))) for t in ts]; d.polygon(p, fill=col); d.line((x - math_cos(a) * l, y - math_sin(a) * l, x + math_cos(a) * l, y + math_sin(a) * l), fill=(232, 222, 200), width=6)
    im.paste(q, (c, 0)); q, d = sheet(2, (238, 232, 216))
    for col, pts in (((190, 52, 40), [(90, 220), (380, 220), (620, 460), (620, 930)]), ((36, 84, 130), [(90, 780), (330, 780), (560, 550), (930, 550)]), ((214, 150, 40), [(200, 90), (200, 520), (470, 790), (930, 790)]), ((60, 120, 84), [(480, 90), (480, 340), (760, 620), (760, 930)])):
        d.line(pts, fill=col, width=30, joint="curve")
        for (x0, y0), (x1, y1) in zip(pts, pts[1:]):
            m = max(1, int(np.hypot(x1 - x0, y1 - y0) // 130)); [d.ellipse((x0 + (x1 - x0) * t / m - 15, y0 + (y1 - y0) * t / m - 15, x0 + (x1 - x0) * t / m + 15, y0 + (y1 - y0) * t / m + 15), fill=(250, 248, 240), outline=(40, 40, 44), width=6) for t in range(m + 1)]
    im.paste(q, (0, c)); q, d = sheet(3, (150, 30, 24)); d.ellipse((330, 150, 690, 510), fill=(226, 170, 70)); d.polygon([(200, 700), (820, 700), (740, 820), (290, 820)], fill=(60, 14, 14)); d.polygon([(500, 250), (500, 680), (250, 640)], fill=(236, 214, 170)); d.polygon([(524, 300), (524, 680), (760, 620)], fill=(210, 150, 80)); [d.arc((x, 830 + 40 * j, x + 120, 900 + 40 * j), 200, 340, fill=(226, 170, 70), width=7) for j in range(3) for x in range(-20 + 50 * (j % 2), c, 110)]; im.paste(q, (c, c))
    a = lin(np.asarray(im.resize((1024, 1024), Image.LANCZOS), np.float32) / 255) * (1 + .03 * soft_noise(1024, 1.5))[..., None]; write("art", a, np.zeros((1024, 1024, 2)), np.full((1024, 1024), .35))


math_cos, math_sin = np.cos, np.sin


def stripes():
    """Ticking for a bolster, three quarters cream; round once, end to end."""
    n = 512; x = np.mgrid[0:n, 0:n][1] / n; k = (x * 14) % 1; m = ((k < .16) | ((k > .24) & (k < .28)))[..., None]; w = read(SRC / "tex/Fabric036/n.jpg", 256)[..., :2] * 2 - 1; write("stripes", np.where(m, (.10, .17, .26), (.70, .64, .52)) * (1 + .05 * soft_noise(n, 1))[..., None], np.tile(w, (2, 2, 1)), np.full((n, n), .92))


def moon():
    """A ball of light with seas and craters."""
    n = 512; y, x = np.mgrid[0:n, 0:n]; a = .80 + .10 * soft_noise(n, 30) + .05 * soft_noise(n, 9); r = np.random.default_rng(4)
    for _ in range(46): cx, cy, q = r.integers(0, n), r.integers(60, n - 60), r.uniform(6, 26); d = np.hypot((x - cx + n / 2) % n - n / 2, y - cy) / q; a += -.13 * (d < 1) * (1 - d ** 4) + .09 * np.exp(-((d - 1.05) / .13) ** 2)
    write("moon", np.clip(a, .25, 1.15)[..., None] * np.array((.9, .86, .78)), np.zeros((n, n, 2)), np.full((n, n), .9))


def props():
    """Colour, slope and roughness of the borrowed models, half a metre of them at a time."""
    for f in (SRC / f"models/{n}/{n}.gltf" for n in BORROWED):
        g = json.loads(f.read_text()); at = lambda k: f.parent / g["images"][g["textures"][k["index"]]["source"]]["uri"]
        for i, m in enumerate(g["materials"]):
            p = m.get("pbrMetallicRoughness", {})
            if "baseColorTexture" not in p: continue
            size = 1024 if f.stem.startswith("potted") else 512; name = f"p_{f.stem}{'' if i == 0 else i}"; leaf = m.get("alphaMode", "OPAQUE") != "OPAQUE"
            c = read(at(p["baseColorTexture"]), size, "RGBA"); n = read(at(m["normalTexture"]), size)[..., :2] * 2 - 1 if "normalTexture" in m else np.zeros((size, size, 2)); r = read(at(p["metallicRoughnessTexture"]), size) if "metallicRoughnessTexture" in p else np.full((size, size, 3), .5)
            write(name, lin(c[..., :3]), n, r[..., 1], 88); print("   metal", round(float(r[..., 2].mean()), 2), "leaf" if leaf else "", m["name"])
            if leaf: image(np.dstack([c[..., :3], c[..., 3:]])).save(OUT / f"room_{name}.png"); (OUT / f"room_{name}.jpg").unlink()


if __name__ == "__main__":
    photo("floor", "laminate_floor_02", 2048, (.44, .315, .205), .9, .95); photo("teak", "teak_veneer", 1024, (.37, .205, .105), .9, .9); photo("oak", "oak_veneer_01", 1024, (.42, .27, .15), .8, .9)
    photo("wall", "beige_wall_001", 1024, (.85, .83, .785), .5); photo("steel", "Metal009", 1024, (.60, .59, .57), .4, 1.0); photo("marble", "Marble012", 1024, (.62, .61, .58), 1.2)
    photo("linen", "Fabric036", 1024, (.74, .69, .60), 1.0); photo("weave", "Fabric061", 1024, (.44, .25, .16), 1.3); photo("wool", "Fabric030", 1024, (.70, .64, .54), 1.2); photo("cotton", "waffle_pique_cotton", 1024, (.42, .27, .17), 1.0)
    tiles("tile", 1024, 10, 10, 5, [(.74, .71, .63), (.70, .67, .59), (.77, .74, .67)], (.50, .47, .41), .16, .010)
    tiles("sticks", 1024, 24, 4, 4, [(.66, .57, .44), (.62, .53, .40), (.70, .61, .48)], (.44, .37, .28), .30, .006, 1.8, 4)
    tiles("blue", 1024, 8, 8, 6, [(.12, .20, .235), (.16, .245, .27), (.095, .165, .205), (.20, .28, .29)], (.30, .30, .27), .22, .014)
    photo("plush", "curly_teddy_natural", 1024, (.60, .57, .52), 1.4)
    paint(); door(); art(); stripes(); moon(); rug(); picture(); lantern(); props()
