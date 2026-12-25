#!/usr/bin/python3
"""Road markings and adverts. All names are fictional. Signs that name the route are drawn by RouteSigns.cs.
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
BLUE, AMBER, PALE = (14, 34, 62), (244, 178, 40), (240, 238, 228)
w = Image.new("RGB", (1536, 2048), BLUE); d = ImageDraw.Draw(w)
BAY = [(222, 60, 40), (206, 120, 20), (128, 66, 180), (40, 110, 210), (24, 150, 76)]                  # lane 0 outwards
def arrow(x, y, turn):
    """0 ahead, 45 ahead to the right, 90 right, -90 left."""
    a = Image.new("L", (400, 400), 0); q = ImageDraw.Draw(a); q.line([200, 330, 200, 100], fill=255, width=44); q.line([110, 195, 200, 92, 290, 195], fill=255, width=44, joint="curve")
    a = a.rotate(-turn, Image.BICUBIC).resize((150, 150), Image.LANCZOS); w.paste(Image.new("RGB", a.size, AMBER), (x, y), a)
def words(x, y, cn, en): d.text((x, y + 92), cn, font=font(92), fill=PALE, anchor="lm"); d.text((x + 4, y + 186), en, font=font(46), fill=PALE, anchor="lm"); return x + max(d.textlength(cn, font=font(92)), d.textlength(en, font=font(46)))
def bays(x, y, order):
    for i in order: d.rounded_rectangle([x, y + 58, x + 118, y + 198], 14, fill=BAY[i]); d.text((x + 59, y + 128), "EDCBA"[i], font=font(104), fill=PALE, anchor="mm"); x += 134
rows = [lambda y: (arrow(40, y + 53, 0), words(220, y, "巴士月台", "Bus Bays"), bays(790, y, (4, 3, 2, 1, 0))),
        lambda y: (arrow(40, y + 53, 0), words(220, y, "的士站", "Taxi"), words(700, y, "鐵路站", "Railway"), words(1150, y, "舊街", "Old Street")),
        lambda y: (arrow(40, y + 53, 45), words(220, y, "巴士月台", "Bus Bays"), words(850, y, "站長室", "Regulator"), words(1205, y, "資訊", "Information")),
        lambda y: (arrow(40, y + 53, 0), words(220, y, "的士站", "Taxi"), words(700, y, "過路處", "Crossing"), words(1150, y, "鐵路站", "Railway")),
        lambda y: (arrow(40, y + 53, -90), words(220, y, "渡輪碼頭", "Ferry Pier"), words(850, y, "海濱長廊", "Promenade")),
        lambda y: (arrow(40, y + 53, 0), words(220, y, "巴士月台", "Bus Bays"), bays(790, y, (0, 1, 2, 3, 4))),
        lambda y: (d.rectangle([0, y, 1536, y + 255], fill=(16, 78, 44)), arrow(40, y + 53, 0), words(220, y, "入口", "In"), words(620, y, "巴士專用", "Buses Only")),
        lambda y: (d.rectangle([0, y, 1536, y + 255], fill=(150, 22, 18)), d.ellipse([50, y + 38, 230, y + 218], outline=PALE, width=16), d.rectangle([84, y + 112, 196, y + 144], fill=PALE), words(300, y, "不准駛入", "No Entry"))]
for i, row in enumerate(rows): row(i * 256); d.rectangle([6, i * 256 + 6, 1529, i * 256 + 249], outline=PALE, width=5)
w.save(A / "textures/ways.png", optimize=True)

# --- adverts ------------------------------------------------------------------------------------------
p = Image.new("RGB", (512, 512), (10, 10, 12)); d = ImageDraw.Draw(p)
ads = [((14, 66, 60), (255, 216, 120), "廿四味", "夜 半 一 杯", "合益涼茶"), ((26, 26, 74), (255, 120, 150), "月台", "今 冬 上 映", "銀河影業")]
for i, (bg, fg, big, line, brand) in enumerate(ads):
    x, y = i * 256, 0
    g = np.linspace(1.5, .55, 512)[:, None, None] * np.array(bg)[None, None] * np.ones((512, 256, 1))
    p.paste(Image.fromarray(np.clip(g, 0, 255).astype(np.uint8)), (x, y))
    d.ellipse([x + 58, y + 70, x + 198, y + 210], fill=fg); d.rectangle([x, y + 226, x + 255, y + 232], fill=fg)
    for k, ch in enumerate(big): d.text((x + 128 + (k - (len(big) - 1) / 2) * 76, y + 300), ch, font=font(70, KAI), fill=(255, 246, 226), anchor="mm")
    d.text((x + 128, y + 386), line, font=font(26), fill=(255, 246, 226), anchor="mm"); d.text((x + 128, y + 458), brand, font=font(32, KAI), fill=fg, anchor="mm")
p.save(A / "textures/ads.png", optimize=True)
