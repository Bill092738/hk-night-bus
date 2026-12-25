#!/usr/bin/python3
"""Draw the two sign atlases (all shop names are fictional) and signs.json with each sign's average light colour.
usage: make_signs.py <assets-dir>"""
import json, pathlib, sys
import numpy as np
from PIL import Image, ImageChops, ImageDraw, ImageFilter, ImageFont

A = pathlib.Path(sys.argv[1])
KAI = str(A / "fonts/LXGWWenKaiTC-Bold.ttf")
SANS = "/usr/share/fonts/opentype/noto/NotoSansCJK-Black.ttc"
SERIF = "/usr/share/fonts/opentype/noto/NotoSerifCJK-Black.ttc"
import os
SANS = SANS if os.path.exists(SANS) else "/usr/share/fonts/opentype/noto/NotoSansCJK-Bold.ttc"
SERIF = SERIF if os.path.exists(SERIF) else "/usr/share/fonts/opentype/noto/NotoSerifCJK-Bold.ttc"
R, G, B, Y, P, C, W, O = ((255, 40, 36), (50, 255, 110), (60, 110, 255), (255, 196, 40), (255, 60, 170), (50, 230, 255),
                          (255, 240, 220), (255, 110, 24))
# text, style, text colour, border/second colour, background (boxes only), face
V = [("金輝大押", "neon", R, G, None, KAI), ("好運麻雀", "neon", G, R, None, KAI), ("龍記酒家", "neon", Y, R, None, KAI),
     ("春水桑拿", "neon", P, C, None, SERIF), ("仁心藥房", "box", (190, 10, 20), R, (250, 246, 232), SANS),
     ("永安旅館", "neon", C, B, None, SERIF), ("福來燒臘", "box", (255, 226, 60), Y, (176, 14, 14), KAI),
     ("星夜卡拉", "neon", B, P, None, SANS), ("跌打中醫", "box", (20, 90, 40), G, (246, 250, 236), KAI),
     ("海天冰室", "neon", W, C, None, KAI), ("同德五金", "box", (20, 40, 140), B, (250, 236, 150), SANS),
     ("百樂舞廳", "neon", R, Y, None, SERIF), ("順風電器", "box", (250, 250, 250), W, (18, 70, 160), SANS),
     ("明珠眼鏡", "neon", G, W, None, SANS), ("新悅網吧", "box", (255, 250, 240), C, (0, 120, 120), SANS),
     ("泰昌參茸", "neon", O, G, None, KAI)]
H = [("祥興茶餐廳", "box", (180, 16, 16), R, (252, 240, 200), KAI), ("金龍海鮮酒家", "neon", R, Y, None, KAI),
     ("廿四小時便利店", "box", (255, 255, 255), W, (0, 128, 70), SANS), ("光影影碟", "neon", B, C, None, SANS),
     ("和記粥麵", "box", (255, 230, 80), Y, (170, 20, 12), KAI), ("麗宮時裝", "neon", P, W, None, SERIF),
     ("昌盛找換", "box", (200, 20, 20), R, (255, 214, 60), SANS), ("大喜麻雀娛樂", "neon", G, R, None, KAI),
     ("友誠鐘錶", "box", (30, 30, 60), W, (238, 242, 250), SERIF), ("夜來香髮廊", "neon", C, P, None, SERIF),
     ("合益涼茶", "box", (240, 246, 230), G, (20, 84, 40), KAI), ("銀河電子遊戲", "neon", Y, B, None, SANS),
     ("德發鎖匙配匙", "box", (255, 255, 255), W, (190, 60, 10), SANS), ("寶石桌球會", "neon", G, C, None, SERIF),
     ("潮州打冷", "box", (190, 20, 20), O, (255, 224, 170), KAI), ("平安當舖", "neon", R, G, None, KAI)]


def text_mask(size, text, face, vertical, stroke=0):
    w, h = size
    m = Image.new("L", size, 0)
    d = ImageDraw.Draw(m)
    n = len(text)
    along, across = (h, w) if vertical else (w, h)
    pt = int(min(across * 0.74, (along * 0.90) / n))
    f = ImageFont.truetype(face, pt, index=0 if face == KAI else 3)
    step = along * 0.92 / n
    for i, ch in enumerate(text):
        c = along * 0.04 + step * (i + 0.5)
        d.text((w / 2, c) if vertical else (c, h / 2), ch, font=f, fill=255, anchor="mm", stroke_width=stroke)
    return m


def arr(m): return np.asarray(m, np.float32)[..., None] / 255


def neon(size, text, col, edge, face, vertical):
    """Outline tubes: a hot whitish core, saturated glass, and a halo on the dark sheet-metal backing."""
    outer, inner = text_mask(size, text, face, vertical, 4), text_mask(size, text, face, vertical, 0)
    tube = ImageChops.subtract(outer, inner).filter(ImageFilter.GaussianBlur(1.3))
    b = Image.new("L", size, 0)
    d = ImageDraw.Draw(b)
    for k in (14, 26): d.rounded_rectangle([k, k, size[0] - k, size[1] - k], 22, outline=255, width=5)
    b = b.filter(ImageFilter.GaussianBlur(1.2))
    out = np.zeros((size[1], size[0], 3), np.float32) + np.array([.035, .035, .04], np.float32)
    for mask, c in ((tube, col), (b, edge)):
        c = np.array(c, np.float32) / 255
        out += arr(mask.filter(ImageFilter.GaussianBlur(16))) * c * 0.75
        out += arr(mask.filter(ImageFilter.GaussianBlur(5))) * c * 0.45
        a = np.clip(arr(mask) * 1.25, 0, 1)
        out = out * (1 - a) + (c * 0.8 + 0.2) * a
    out += arr(inner.filter(ImageFilter.GaussianBlur(3))) * np.array(col, np.float32) / 255 * 0.22
    return out


def box(size, text, col, edge, bg, face, vertical, rng):
    """Back-lit acrylic: visible tubes behind the sheet, grime at the edges."""
    w, h = size
    y, x = np.mgrid[0:h, 0:w].astype(np.float32)
    t = (y / h if vertical else x / w) * (5 if vertical else 4)
    glow = 0.78 + 0.16 * np.cos((t - 0.5) * 2 * np.pi)
    e = np.minimum(np.minimum(x, w - x), np.minimum(y, h - y))
    glow *= np.clip(0.55 + e / 70, 0, 1)
    out = np.array(bg, np.float32)[None, None] / 255 * glow[..., None]
    a = arr(text_mask(size, text, face, vertical, 2))
    out = out * (1 - a) + np.array(col, np.float32) / 255 * a * (0.75 + 0.25 * glow[..., None])
    grime = Image.fromarray((rng.random((h // 32, w // 32)) * 255).astype(np.uint8)).resize(size, Image.BICUBIC)
    out *= 0.84 + 0.16 * arr(grime)
    out[e < 9] = (.05, .05, .055)
    return out


def atlas(name, items, cell, cols, vertical):
    page = np.zeros((2048, 2048, 3), np.float32)
    info = []
    for i, (text, style, col, edge, bg, face) in enumerate(items):
        rng = np.random.default_rng(i + (100 if vertical else 0))
        im = neon(cell, text, col, edge, face, vertical) if style == "neon" else box(cell, text, col, edge, bg, face, vertical, rng)
        x, y = i % cols * cell[0], i // cols * cell[1]
        page[y:y + cell[1], x:x + cell[0]] = im
        avg = (np.clip(im, 0, 1) ** 2.2).mean((0, 1))
        info.append({"text": text, "neon": style == "neon", "light": [round(float(v), 4) for v in avg]})
    Image.fromarray((np.clip(page, 0, 1) * 255).astype(np.uint8)).save(A / f"textures/{name}.png", optimize=True)
    return info


out = {"vertical": atlas("signs_v", V, (256, 1024), 8, True), "horizontal": atlas("signs_h", H, (1024, 256), 2, False)}
(A / "textures/signs.json").write_text(json.dumps(out, ensure_ascii=False, indent=1) + "\n")

# Amber dot-matrix destination blind. Route and place are fictional.
im = Image.new("L", (95, 22), 0)
d = ImageDraw.Draw(im)
d.text((3, 11), "N28", font=ImageFont.truetype(SANS, 17, index=3), fill=255, anchor="lm")
d.text((66, 11), "渡輪碼頭", font=ImageFont.truetype(SANS, 13, index=3), fill=255, anchor="mm")
dots = np.asarray(im.resize((95 * 10, 220), Image.NEAREST), np.float32) / 255
yy, xx = np.mgrid[0:220, 0:950] % 10 - 4.5
dots = np.where(xx ** 2 + yy ** 2 < 17, 0.05 + 0.95 * (dots > 0.45), 0.0)
Image.fromarray((dots[..., None] * [255, 150, 30]).astype(np.uint8)).save(A / "textures/dest.png")
