#!/usr/bin/python3
"""Road markings and signs. All names are fictional. Signs that name the route are drawn by RouteSigns.cs.
Proportions follow the Transport Department's Transport Planning and Design Manual, volume 3 (see docs/references.md).
usage: make_street_textures.py <assets-dir>"""
import pathlib, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont
A = pathlib.Path(sys.argv[1])
KAI = str(A / "fonts/LXGWWenKaiTC-Bold.ttf")
SANS = "/usr/share/fonts/opentype/noto/NotoSansCJK-Bold.ttc"
def font(pt, face=SANS): return ImageFont.truetype(face, pt, index=0 if face == KAI else 3)

# --- road markings: white mask, coloured by the game -------------------------------------------------
m = Image.new("L", (1024, 1024), 0); d = ImageDraw.Draw(m)
d.rectangle([0, 0, 127, 127], fill=255)                                    # solid paint
def stretched(text, w, h, at):
    """Road lettering is tall and narrow so it reads correctly from a driver's shallow angle."""
    f = font(200); b = f.getbbox(text)
    t = Image.new("L", (b[2] - b[0], b[3] - b[1]), 0); ImageDraw.Draw(t).text((-b[0], -b[1]), text, font=f, fill=255)
    m.paste(t.resize((w, h), Image.LANCZOS), at)
# 3 m x 8 m stand, 128 px per metre, top of the image is the far end (TPDM diagram 5.3.4.1).
x0 = 128
for y in range(0, 1024, 192): d.rectangle([x0 + 372, y, x0 + 383, y + 127], fill=255)
for y in (0, 1012): d.rectangle([x0, y, x0 + 127, y + 11], fill=255); d.rectangle([x0 + 256, y, x0 + 383, y + 11], fill=255)
for text, y, h in (("BUS", 128, 102), ("STOP", 294, 102), ("巴士", 474, 179), ("站", 717, 179)): stretched(text, 230, h, (x0 + 70, y))
for row, (cn, en, flip) in enumerate((("望右", "LOOK RIGHT", 1), ("望左", "LOOK LEFT", -1))):
    y = row * 256
    d.text((700, y + 78), en, font=font(62), fill=255, anchor="mm"); d.text((700, y + 178), cn, font=font(104), fill=255, anchor="mm")
    ax = 910
    d.line([ax - 50, y + 170, ax + 50, y + 170], fill=255, width=20)
    d.polygon([(ax + 80 * flip, y + 170), (ax + 25 * flip, y + 125), (ax + 25 * flip, y + 215)], fill=255)
# Arrow for a lane that turns left, long and narrow for the same reason; the game mirrors it.
arrow = Image.new("L", (512, 1360), 0); q = ImageDraw.Draw(arrow)
q.rectangle([290, 560, 380, 1340], fill=255); q.arc([110, 300, 380, 820], 270, 360, fill=255, width=90); q.rectangle([190, 300, 250, 390], fill=255); q.polygon([(20, 345), (200, 130), (200, 560)], fill=255)
m.paste(arrow.resize((128, 340), Image.LANCZOS), (0, 160))
box = Image.new("L", (512, 512), 0); b = ImageDraw.Draw(box)
for k in range(-512, 1025, 128): b.line([k, 0, k + 512, 512], fill=255, width=11); b.line([k, 512, k + 512, 0], fill=255, width=11)
b.rectangle([0, 0, 511, 511], outline=255, width=14); m.paste(box, (512, 512))
m.convert("RGB").save(A / "textures/marks.png", optimize=True)

# --- the terminus: words, arrows and bay letters on the ground -------------------------------------------
m = Image.new("L", (1024, 1024), 0); d = ImageDraw.Draw(m)
d.rectangle([110, 200, 146, 500], fill=255); d.polygon([(128, 8), (40, 230), (216, 230)], fill=255)
for i, (cn, en) in enumerate((("入口", "IN"), ("出口", "OUT"), ("慢", "SLOW"))):
    stretched(en, 210, 150, (256 * (i + 1) + 23, 20)); stretched(cn, 210, 290, (256 * (i + 1) + 23, 205))
for i, ch in enumerate("EDCBA"): stretched(ch, 160, 400, (i * 200 + 20, 562))      # from lane 0 outwards, see Terminus.Letter
m.convert("RGB").save(A / "textures/yard.png", optimize=True)

# --- the terminus: signs overhead. Rows in pairs, front and back; Layout.cs says which stands where ------
# The words are laid on photographs of old enamel (art/pictures), worn where the enamel is.
PICTURES = pathlib.Path(__file__).resolve().parent.parent / "art/pictures"
BLUE, GREEN, RED, AMBER, PALE = (15, 38, 74), (14, 74, 42), (142, 22, 18), (244, 178, 40), (240, 238, 228)
w = Image.new("RGB", (1536, 2048), BLUE); d = ImageDraw.Draw(w); mask = Image.new("L", w.size, 0); dm = ImageDraw.Draw(mask)
BAY = [(222, 60, 40), (206, 120, 20), (128, 66, 180), (40, 110, 210), (24, 150, 76)]                  # lane 0 outwards
def plate(y, name, colour, turn):
    """One sign. The picture's own colour and the sky it mirrored are taken out; scratches, stains, border and rust stay."""
    im = Image.open(PICTURES / f"plate_{name}.jpg").convert("RGB").resize((1536, 256), Image.LANCZOS)
    if turn & 1: im = im.transpose(Image.FLIP_LEFT_RIGHT)
    if turn & 2: im = im.transpose(Image.FLIP_TOP_BOTTOM)
    a = np.asarray(im).astype(float); inner = a[24:-24, 24:-24]; flat = np.asarray(Image.fromarray(np.median(inner.reshape(-1, 3), 0).astype(np.uint8)[None, None]).resize((1536, 256))).astype(float)
    low = np.asarray(im.filter(ImageFilter.MedianFilter(9)).filter(ImageFilter.GaussianBlur(38))).astype(float); edge = np.zeros((256, 1536, 1)); edge[26:-26, 26:-26] = 1; edge = np.asarray(Image.fromarray((edge[..., 0] * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(8)))[..., None] / 255.
    a = a - (low - flat) * .8 * edge; a = a - flat + np.array(colour); w.paste(Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)), (0, y))
def arrow(x, y, turn):
    """0 ahead, 45 ahead to the right, 90 right, -90 left."""
    a = Image.new("L", (400, 400), 0); q = ImageDraw.Draw(a); q.line([200, 330, 200, 100], fill=255, width=44); q.line([110, 195, 200, 92, 290, 195], fill=255, width=44, joint="curve")
    a = a.rotate(-turn, Image.BICUBIC).resize((150, 150), Image.LANCZOS); w.paste(Image.new("RGB", a.size, AMBER), (x, y), a)
def words(x, y, cn, en): d.text((x, y + 92), cn, font=font(92), fill=PALE, anchor="lm"); d.text((x + 4, y + 186), en, font=font(46), fill=PALE, anchor="lm"); return x + max(d.textlength(cn, font=font(92)), d.textlength(en, font=font(46)))
def bays(x, y, order):
    for i in order: d.rounded_rectangle([x, y + 58, x + 118, y + 198], 14, fill=BAY[i]); d.text((x + 59, y + 128), "EDCBA"[i], font=font(104), fill=PALE, anchor="mm"); x += 134
def icon(kind, x, y):
    """A picture of what is there, white on a square, for whoever cannot read the words."""
    ink = w.getpixel((x + 60, y + 128)); y += 68; d.rounded_rectangle([x, y, x + 120, y + 120], 12, fill=PALE); P = lambda *q: [(x + a, y + b) for a, b in zip(q[::2], q[1::2])]
    if kind == "taxi":
        d.rounded_rectangle([x + 47, y + 16, x + 73, y + 28], 3, fill=ink); d.polygon(P(32, 56, 42, 32, 78, 32, 88, 56), fill=ink); d.polygon(P(41, 54, 48, 38, 72, 38, 79, 54), fill=PALE); d.rounded_rectangle([x + 18, y + 54, x + 102, y + 88], 8, fill=ink)
        for a in (24, 80): d.rectangle([x + a, y + 86, x + a + 16, y + 102], fill=ink); d.ellipse([x + a + 1, y + 63, x + a + 15, y + 77], fill=PALE)
    if kind in ("bus", "train"):
        d.rounded_rectangle([x + 30, y + 14, x + 90, y + 94], 9 if kind == "bus" else 20, fill=ink); d.rectangle([x + 38, y + 26, x + 82, y + 44], fill=PALE)
        if kind == "bus": d.rectangle([x + 38, y + 50, x + 82, y + 68], fill=PALE); [d.rectangle([x + a, y + 92, x + a + 13, y + 105], fill=ink) for a in (35, 72)]
        else: d.line(P(40, 92, 26, 110), fill=ink, width=6); d.line(P(80, 92, 94, 110), fill=ink, width=6)
        for a in (38, 72): d.ellipse([x + a, y + 76, x + a + 10, y + 86], fill=PALE)
    if kind == "ferry":
        d.polygon(P(14, 66, 106, 66, 92, 90, 28, 90), fill=ink); d.rectangle([x + 30, y + 44, x + 88, y + 62], fill=ink); d.rectangle([x + 62, y + 22, x + 74, y + 44], fill=ink); [d.rectangle([x + 37 + i * 13, y + 49, x + 44 + i * 13, y + 57], fill=PALE) for i in range(4)]
        for i in range(4): d.arc([x + 14 + i * 23, y + 92, x + 37 + i * 23, y + 108], 0, 180, fill=ink, width=5)
    if kind == "info": d.text((x + 60, y + 58), "i", font=font(100), fill=ink, anchor="mm")
rows = [lambda y: (arrow(40, y + 53, 0), words(220, y, "巴士月台", "Bus Bays"), icon("bus", 620, y), bays(790, y, (4, 3, 2, 1, 0))),
        lambda y: (arrow(40, y + 53, 0), words(220, y, "的士站", "Taxi"), icon("taxi", 520, y), words(700, y, "鐵路站", "Railway"), icon("train", 1000, y), words(1190, y, "舊街", "Old Street")),
        lambda y: (arrow(40, y + 53, 45), words(220, y, "巴士月台", "Bus Bays"), icon("bus", 620, y), words(782, y, "站長室", "Regulator"), words(1076, y, "資訊", "Information"), icon("info", 1378, y)),
        lambda y: (arrow(40, y + 53, 0), words(220, y, "的士站", "Taxi"), icon("taxi", 520, y), words(700, y, "過路處", "Crossing"), words(1060, y, "鐵路站", "Railway"), icon("train", 1360, y)),
        lambda y: (arrow(40, y + 53, -90), words(220, y, "渡輪碼頭", "Ferry Pier"), icon("ferry", 620, y), words(850, y, "海濱長廊", "Promenade")),
        lambda y: (arrow(40, y + 53, 0), words(220, y, "巴士月台", "Bus Bays"), icon("bus", 620, y), bays(790, y, (0, 1, 2, 3, 4))),
        lambda y: (arrow(40, y + 53, 0), words(220, y, "入口", "In"), words(620, y, "巴士專用", "Buses Only"), icon("bus", 1020, y)),
        lambda y: (d.ellipse([50, y + 38, 230, y + 218], outline=PALE, width=16), d.rectangle([84, y + 112, 196, y + 144], fill=PALE), words(300, y, "不准駛入", "No Entry"))]
for i, (name, colour) in enumerate([(f"blue{k}", BLUE) for k in (1, 2, 3, 2, 1, 3)] + [("green", GREEN), ("red", RED)]): plate(i * 256, name, colour, (i * 3 + i // 4) % 4)
bare = np.asarray(w).astype(float)
for i, row in enumerate(rows): row(i * 256)
# Scratches go through the paint of the letters as well.
a = np.asarray(w).astype(float); grey = bare.mean(2); soft = np.asarray(Image.fromarray(grey.astype(np.uint8)).filter(ImageFilter.GaussianBlur(5))).astype(float); worn = np.clip((np.abs(grey - soft) - 14) / 40, 0, .7)[..., None]
drawn = (np.abs(a - bare).max(2, keepdims=True) > 24); a = np.where(drawn, a * (1 - worn) + np.array(BLUE) * worn, a) * np.where(drawn, .96, 1)
Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)).save(A / "textures/ways.jpg", quality=92); (A / "textures/ways.png").unlink(missing_ok=True)

# --- what lies over the lit signs that RouteSigns.cs draws: dust, runs of rain, and tubes that do not light every corner --------
im = Image.open(PICTURES / "plate_white.jpg").convert("L").resize((1024, 512), Image.LANCZOS); g = np.asarray(im).astype(float); low = np.asarray(im.filter(ImageFilter.GaussianBlur(60))).astype(float)
Y, X = np.mgrid[0:512, 0:1024]; rnd = np.random.default_rng(3); n = np.asarray(Image.fromarray((rnd.random((6, 64)) * 255).astype(np.uint8)).resize((1024, 512), Image.BICUBIC)) / 255.
dark = np.clip((low - g) / 60, 0, .5) + .30 * np.clip((Y - 400) / 112, 0, 1) ** 1.5 * (.5 + n) + .16 * np.clip(1 - np.minimum(X, 1023 - X) / 90, 0, 1) ** 1.5 + .14 * np.clip(1 - Y / 60, 0, 1) + .07 * n
Image.fromarray(np.dstack([np.full((512, 1024), 10), np.full((512, 1024), 9), np.full((512, 1024), 7), np.clip(dark * 255, 0, 200)]).astype(np.uint8), "RGBA").save(A / "textures/sign_wear.png", optimize=True)

# --- small square mosaic, 25 mm, for the flower beds: one metre of it. Glazed white, no two quite alike, dark in the joints, some gone -----
n = 40; px = 1024; rnd = np.random.default_rng(12); Y, X = np.mgrid[0:px, 0:px]; cx, cy = X * n // px, Y * n // px; u, v = X * n / px % 1, Y * n / px % 1
tone = (rnd.normal(.90, .035, (n, n)) - .30 * (rnd.random((n, n)) < .012))[cy, cx] - .10 * (rnd.random((n, n)) < .05)[cy, cx]
edge = np.minimum(np.minimum(u, 1 - u), np.minimum(v, 1 - v)); tile = np.clip((edge - .035) / .05, 0, 1); shine = .05 * np.clip(1 - np.hypot(u - .3, v - .3) * 2.6, 0, 1)
stain = np.asarray(Image.fromarray((rnd.random((7, 7)) * 255).astype(np.uint8)).resize((px, px), Image.BICUBIC)) / 255.; stain = (stain + stain[::-1] + stain[:, ::-1] + stain[::-1, ::-1]) / 4
a = (tone + shine) * tile + .46 * (1 - tile); a *= .90 + .16 * stain
Image.fromarray((np.clip(a, 0, 1)[..., None] * [255, 254, 248]).astype(np.uint8)).save(A / "textures/mosaic.jpg", quality=88)
