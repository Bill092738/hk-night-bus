"""Draw what covers the inside of the bus: seat cloth, floor, ribbed handrails, and a sheet of notices and small parts.
All designs, wording and layout are this project's own; what such things looked like is noted in docs/references.md.
usage: python3 scripts/make_cabin_textures.py"""
import json, pathlib
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = pathlib.Path(__file__).resolve().parent.parent; OUT = ROOT / "assets/textures"
CJK = "/usr/share/fonts/opentype/noto/NotoSansCJK-Bold.ttc"
rng = np.random.default_rng(2005)
font = lambda s: ImageFont.truetype(CJK, s, index=3 if s else 0)


def noise(n, cells, octaves=3):
    """Tileable value noise, 0 to 1."""
    out = np.zeros((n, n)); amp = 1; total = 0
    for o in range(octaves):
        c = cells * 2 ** o; g = rng.random((c, c)); t = np.arange(n) * c / n; i = t.astype(int); f = t - i; f = f * f * (3 - 2 * f); j = (i + 1) % c
        a = g[np.ix_(i, i)] * (1 - f)[None] + g[np.ix_(i, j)] * f[None]; b = g[np.ix_(j, i)] * (1 - f)[None] + g[np.ix_(j, j)] * f[None]
        out += amp * (a * (1 - f)[:, None] + b * f[:, None]); total += amp; amp *= .5
    return out / total


def save(name, a): Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)).save(OUT / name, quality=90); print(name, a.shape, [round(float(((a[..., k] / 255) ** 2.2).mean()), 3) for k in range(3)])


def cloth():
    """Dusty plum with small strokes in three quiet colours, the kind of pattern that hides wear. Tiles every 0.42 m."""
    n = 768; big = Image.new("RGB", (n * 3, n * 3), (0, 0, 0)); mask = Image.new("L", (n * 3, n * 3)); d, m = ImageDraw.Draw(big), ImageDraw.Draw(mask)
    for k in range(150):
        x, y = rng.random(2) * n; a = rng.random() * 2 * np.pi; L = rng.uniform(16, 34); c = [(196, 120, 128), (92, 52, 92), (172, 148, 120)][k % 3]
        p = [(x + np.cos(a) * L * t + np.sin(t * 6 + k) * 5 * np.sin(a), y + np.sin(a) * L * t + np.sin(t * 6 + k) * 5 * np.cos(a)) for t in np.linspace(-.5, .5, 9)]
        for ox in (0, n, 2 * n):
            for oy in (0, n, 2 * n): q = [(u + ox, v + oy) for u, v in p]; d.line(q, fill=c, width=6, joint="curve"); m.line(q, fill=255, width=6, joint="curve")
    big, mask = (np.asarray(i.filter(ImageFilter.GaussianBlur(1.2)).crop((n, n, 2 * n, 2 * n))).astype(float) for i in (big, mask))
    base = np.array([142, 82, 102.]) * (.90 + .20 * noise(n, 6))[..., None]
    a = base * (1 - .62 * mask[..., None] / 255) + big * .62
    y, x = np.mgrid[:n, :n]; weave = 1 + .06 * np.sin(x * 2 * np.pi / 6) * np.sin(y * 2 * np.pi / 6) + .05 * (rng.random((n, n)) - .5)
    save("cab_seat.jpg", a * weave[..., None])


def floor():
    """Speckled safety vinyl, blue grey, worn a little lighter here and there. Tiles every metre."""
    n = 1024; a = np.array([98, 104, 112.]) * (.82 + .36 * noise(n, 4, 5))[..., None]; g = rng.random((n, n))
    for lo, hi, c in ((0, .010, (176, 180, 184)), (.010, .016, (130, 146, 166)), (.016, .034, (44, 47, 52))): a[(g >= lo) & (g < hi)] = c
    im = Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(.6)); save("cab_floor.jpg", np.asarray(im).astype(float))


def rail():
    """Yellow sleeve pressed with a diamond pattern: one turn wide, 60 mm long."""
    n = 256; y, x = np.mgrid[:n, :n] / n; u, v = x * 8 + y * 4, x * 8 - y * 4
    d = np.maximum(np.abs(u % 1 - .5), np.abs(v % 1 - .5)) * 2                 # 0 in the middle of a diamond, 1 on its edge
    up = np.clip((.92 - d) / .34, 0, 1); lit = .84 + .15 * up + .10 * (.5 - np.abs(u % 1 - .5) - np.abs(v % 1 - .5))
    save("cab_rail.jpg", np.array([236, 186, 44.]) * lit[..., None] * (.96 + .08 * noise(n, 5))[..., None])


SHEET = {}
def sheet():
    W = H = 1024; im = Image.new("RGB", (W, H), (120, 122, 120)); d = ImageDraw.Draw(im)
    def cell(name, x0, y0, x1, y1, fill): SHEET[name] = [(x0 + 2) / W, (y0 + 2) / H, (x1 - 2) / W, (y1 - 2) / H]; d.rectangle((x0, y0, x1 - 1, y1 - 1), fill=fill); return (x0 + x1) / 2, (y0 + y1) / 2
    def say(s, x, y, size, c): d.text((x, y), s, font=font(size), fill=c, anchor="mm")
    x, y = cell("bell", 0, 0, 128, 384, (18, 18, 20)); d.rounded_rectangle((10, 14, 118, 370), 22, outline=(52, 52, 56), width=4)
    say("鐘", x, 82, 66, (226, 226, 220)); d.rounded_rectangle((20, 134, 108, 250), 8, fill=(196, 34, 26)); say("STOP", x, 192, 34, (240, 226, 220)); say("BELL", x, 304, 34, (226, 226, 220))
    cell("vent", 128, 0, 384, 128, (138, 140, 136)); [d.rounded_rectangle((144, 14 + i * 21, 368, 24 + i * 21), 5, fill=(34, 35, 36)) for i in range(5)]
    x, y = cell("nozzle", 128, 128, 256, 256, (150, 151, 146)); [d.ellipse((x - r, y - r, x + r, y + r), fill=c) for r, c in ((52, (30, 31, 33)), (40, (62, 64, 66)), (30, (14, 14, 15)))]; [d.line((x - 30, y + k, x + 30, y + k), fill=(58, 60, 62), width=5) for k in (-14, 0, 14)]
    cell("speaker", 256, 128, 384, 256, (138, 140, 136)); [d.ellipse((264 + i * 14, 136 + j * 14, 271 + i * 14, 143 + j * 14), fill=(16, 16, 17)) for i in range(8) for j in range(8) if (i - 3.5) ** 2 + (j - 3.5) ** 2 < 17]
    x, y = cell("talk", 384, 0, 896, 160, (228, 226, 216)); d.rectangle((392, 8, 887, 151), outline=(178, 30, 26), width=5); say("行車時請勿與車長談話", x, 56, 44, (178, 30, 26)); say("PLEASE DO NOT TALK TO THE DRIVER", x, 106, 24, (60, 40, 40)); say("WHILE THE BUS IS MOVING", x, 132, 20, (60, 40, 40))
    x, y = cell("line", 384, 160, 896, 288, (232, 180, 30)); say("請勿站越黃線", x, 206, 54, (30, 26, 20)); say("STAND BEHIND THE YELLOW LINE", x, 258, 27, (30, 26, 20))
    x, y = cell("exit", 384, 288, 896, 416, (18, 110, 62)); say("緊急出口", 520, 352, 58, (236, 240, 230)); say("EMERGENCY", 760, 332, 34, (236, 240, 230)); say("EXIT", 760, 372, 34, (236, 240, 230))
    x, y = cell("smoke", 896, 0, 1024, 160, (232, 232, 226)); d.rectangle((914, 74, 992, 88), fill=(40, 40, 42)); d.ellipse((908, 28, 1012, 132), outline=(196, 30, 26), width=12); d.line((924, 44, 996, 116), fill=(196, 30, 26), width=11)
    cell("dials", 0, 416, 512, 608, (15, 15, 17))
    for cx, r, k in ((150, 78, 12), (310, 78, 12), (418, 36, 6), (418, 0, 0)):
        for i in range(k + 1): a = np.radians(135 + 270 * i / max(k, 1)); d.line((cx + np.cos(a) * r, 512 + np.sin(a) * r, cx + np.cos(a) * r * .84, 512 + np.sin(a) * r * .84), fill=(214, 224, 206), width=3)
        if k: a = np.radians({150: 205, 310: 180, 418: 290}[cx]); d.line((cx, 512, cx + np.cos(a) * r * .74, 512 + np.sin(a) * r * .74), fill=(232, 74, 34), width=5); d.ellipse((cx - 8, 504, cx + 8, 520), fill=(60, 60, 62))
    say("km/h", 150, 556, 18, (190, 200, 186)); say("r/min x100", 310, 556, 15, (190, 200, 186)); [d.ellipse((474, 440 + i * 26, 490, 456 + i * 26), fill=c) for i, c in enumerate(((40, 190, 80), (60, 50, 30), (220, 150, 30), (60, 26, 24), (50, 90, 190), (40, 40, 42)))]
    x, y = cell("priority", 512, 416, 1024, 544, (92, 60, 128)); say("請讓座給有需要人士", x, 462, 46, (240, 236, 226)); say("PLEASE OFFER THIS SEAT TO THOSE IN NEED", x, 514, 21, (240, 236, 226))
    x, y = cell("reader", 0, 608, 256, 800, (42, 46, 52)); d.rounded_rectangle((22, 626, 234, 696), 8, fill=(18, 30, 20)); say("$ 4.7", x, 662, 44, (240, 150, 40)); d.rounded_rectangle((46, 710, 210, 786), 14, outline=(200, 204, 206), width=4); say("拍卡", x, 748, 38, (220, 222, 220))
    x, y = cell("fare", 256, 608, 512, 800, (150, 152, 150)); d.rounded_rectangle((300, 634, 468, 656), 9, fill=(14, 14, 15)); say("請自備零錢", x, 700, 36, (30, 30, 34)); say("EXACT FARE PLEASE", x, 742, 21, (30, 30, 34)); say("恕不找贖", x, 774, 26, (30, 30, 34))
    x, y = cell("hammer", 512, 544, 640, 800, (178, 26, 22)); d.rounded_rectangle((526, 560, 626, 700), 8, fill=(98, 14, 12)); d.rectangle((570, 588, 582, 686), fill=(214, 208, 196)); d.polygon([(546, 576), (606, 576), (616, 588), (606, 600), (546, 600)], fill=(196, 198, 198)); say("緊急時", x, 730, 26, (240, 232, 222)); say("擊碎玻璃", x, 768, 25, (240, 232, 222))
    x, y = cell("seats", 640, 544, 1024, 672, (222, 222, 214)); say("座位　上層 46　下層 28", x, 582, 30, (34, 34, 38)); say("企位　下層 45　上層不准企立", x, 622, 24, (34, 34, 38)); say("NO STANDING ON UPPER DECK OR STAIRS", x, 654, 17, (34, 34, 38))
    x, y = cell("step", 640, 672, 1024, 800, (232, 180, 30)); say("小心梯級", x, 718, 54, (30, 26, 20)); say("MIND THE STEP", x, 770, 29, (30, 26, 20))
    x, y = cell("hold", 0, 800, 512, 928, (222, 222, 214)); say("緊握扶手", 150, 864, 56, (24, 74, 140)); say("PLEASE HOLD", 392, 846, 30, (24, 74, 140)); say("THE HANDRAIL", 392, 882, 30, (24, 74, 140))
    a = np.asarray(im).astype(float) * (.95 + .10 * noise(W, 8, 4))[..., None]
    save("cab_sheet.jpg", a); (OUT / "cab_sheet.json").write_text(json.dumps(SHEET, indent=1) + "\n")


cloth(); floor(); rail(); sheet()
