#!/usr/bin/python3
"""Road markings, adverts and pavement bricks. All names are fictional. Signs that name the route are drawn by RouteSigns.cs.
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

# --- pavement: 200 x 100 mm concrete blocks in running bond, 2 m tile -----------------------------------
rng = np.random.default_rng(11); n = 1024; yy, xx = np.mgrid[0:n, 0:n]
bh, bw = n // 16, n // 8; row = yy // bh; sx = (xx + (row % 2) * bw // 2) % n
tone = rng.normal(.60, .035, (16, 8))[row, sx // bw]
red = (rng.random((16, 8)) < .22)[row, sx // bw]
joint = (yy % bh < 4) | (sx % bw < 4)
rgb = tone[..., None] * np.where(red[..., None], [1.08, .80, .72], [1, .985, .95])
rgb = np.where(joint[..., None], rgb * .5, rgb)
stain = np.asarray(Image.fromarray((rng.random((9, 9)) * 255).astype(np.uint8)).resize((n, n), Image.BICUBIC)) / 255
rgb = rgb * (.78 + .3 * stain[..., None]) + rng.normal(0, .02, (n, n, 1))
Image.fromarray((np.clip(rgb, 0, 1) * 255).astype(np.uint8)).save(A / "textures/paving.jpg", quality=88)
