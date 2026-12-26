#!/usr/bin/python3
"""One atlas for the shops with an inside and the office at the terminus: signs, curtains, packaging, posters, menus. Lettering is drawn here and
every name is fictional; goods, food and wood are pictures from art/pictures (goods_*, see art/README.md). Cells are measured on 2048 px and
shared with Blender through blender/shop_atlas.json; the sheet itself is twice as large.
usage: make_shop_textures.py <assets-dir>"""
import colorsys, json, pathlib, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont
A = pathlib.Path(sys.argv[1])
KAI = str(A / "fonts/LXGWWenKaiTC-Bold.ttf")
SANS = "/usr/share/fonts/opentype/noto/NotoSansCJK-Bold.ttc"
def font(pt, face=SANS): return ImageFont.truetype(face, pt, index=0 if face == KAI else 3)
N = 2048
im = Image.new("RGB", (N, N), (40, 38, 36)); d = ImageDraw.Draw(im)
rng = np.random.default_rng(28)
cells = {}
def cell(name, x, y, w, h):
    cells[name] = [x, y, w, h]; return x, y, w, h
def text(x, y, s, pt, fill, face=SANS, anchor="mm"): d.text((x, y), s, font=font(pt, face), fill=fill, anchor=anchor)
def vtext(x, y, s, pt, fill, face=KAI, step=1.08):
    for i, ch in enumerate(s): text(x, y + i * pt * step, ch, pt, fill, face)
def wood(x, y, w, h, base=(118, 74, 40), planks=4, vertical=False):
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    along, across = (yy, xx) if vertical else (xx, yy)
    size = (w if vertical else h) / planks
    p = np.floor(across / size)
    g = np.sin(across * .55 + np.sin(along * .012 + p * 9) * 5 + p * 40) * .06 + np.sin(across * 1.9 + np.sin(along * .02 + p) * 2) * .04
    tone = .9 + .22 * np.modf(np.sin(p * 12.9898 + x) * 43758.5)[0] + g
    tone *= np.where(across % size < 2, .45, 1)
    im.paste(Image.fromarray(np.clip(tone[..., None] * np.array(base), 0, 255).astype(np.uint8)), (x, y))

x, y, w, h = cell("white", 1984, 1984, 64, 64); d.rectangle([x, y, x + w, y + h], fill=(255, 255, 255))

# --- shop signs ---------------------------------------------------------------------------------------
x, y, w, h = cell("sign_conv", 0, 0, 2048, 256)
# A lamp in a window, and the colours of its light.
d.rectangle([x, y, x + w, y + h], fill=(255, 243, 214)); d.rectangle([x, 172, x + w, 200], fill=(246, 178, 44)); d.rectangle([x, 200, x + w, 246], fill=(208, 72, 26))
d.rounded_rectangle([70, 22, 206, 154], 18, fill=(208, 72, 26)); d.polygon([(112, 46), (164, 46), (188, 96), (88, 96)], fill=(255, 214, 110)); d.rectangle([132, 96, 144, 130], fill=(255, 243, 214)); d.rectangle([112, 128, 164, 138], fill=(255, 243, 214))
text(560, 90, "夜燈便利店", 118, (134, 34, 18)); text(1180, 92, "NIGHT LAMP", 74, (208, 72, 26)); text(1720, 90, "廿四小時營業", 78, (168, 60, 20))
x, y, w, h = cell("sign_ramen", 0, 256, 640, 160); wood(x, y, w, h, (70, 40, 24), 3)
text(x + 180, y + 80, "拉麵", 118, (250, 236, 206), KAI); text(x + 420, y + 80, "雨宿", 92, (236, 70, 40), KAI); text(x + 575, y + 80, "あまやどり", 24, (230, 210, 176))
x, y, w, h = cell("sign_iza", 640, 256, 640, 160); d.rectangle([x, y, x + w, y + h], fill=(28, 24, 26))
text(x + 330, y + 84, "夜汽車", 116, (255, 226, 160), KAI); vtext(x + 70, y + 34, "居酒屋", 42, (230, 74, 44)); text(x + 575, y + 80, "串燒", 44, (230, 180, 100), KAI)
x, y, w, h = cell("noren_ramen", 1280, 256, 384, 160); d.rectangle([x, y, x + w, y + h], fill=(168, 28, 22))
for i, ch in enumerate("ら〜めん"): text(x + 48 + i * 96, y + 84, ch, 76, (250, 240, 220))
for i in range(1, 4): d.line([x + i * 96, y + 34, x + i * 96, y + h], fill=(60, 8, 8), width=4)
x, y, w, h = cell("noren_iza", 1664, 256, 384, 160); d.rectangle([x, y, x + w, y + h], fill=(24, 36, 74))
for i, ch in enumerate("夜汽車"): text(x + 64 + i * 128, y + 84, ch, 78, (236, 232, 220), KAI)
for i in range(1, 3): d.line([x + i * 128, y + 34, x + i * 128, y + h], fill=(6, 10, 26), width=4)

# --- packaging: rows of eight fronts, 64 px each, filled from the pictures below -------------------------
for r, kinds in enumerate((("bag", "bottle", "cup", "food"), ("box", "mag", "sake", "tin"), ("bag2", "bottle2", "cup2", "food2"))):
    for c, kind in enumerate(kinds):
        x, y, w, h = cell(kind, c * 512, 416 + r * 128, 512, 128); d.rectangle([x, y, x + w, y + h], fill=(34, 32, 30))

# --- posters 256 x 384 ----------------------------------------------------------------------------------
def poster(i, name, bg, fn): x, y, w, h = cell(name, i * 256, 800, 256, 384); d.rectangle([x, y, x + w, y + h], fill=bg); fn(x, y)
def p_note(x, y): text(x + 128, y + 60, "告示", 56, (180, 20, 20)); [d.rectangle([x + 28, y + 118 + k * 34, x + 228 - (k * 37) % 80, y + 128 + k * 34], fill=(90, 90, 90)) for k in range(7)]
for i, n in enumerate(("p_oden", "p_tea", "p_beer", "p_bowl", "p_fest", "p_cal", "p_note", "p_set")): poster(i, n, (240, 238, 226), p_note if n == "p_note" else lambda x, y: None)

# --- menus -----------------------------------------------------------------------------------------------
x, y, w, h = cell("menu_iza", 0, 1184, 1024, 256); d.rectangle([x, y, x + w, y + h], fill=(92, 60, 36))
for k, s in enumerate(("雞肉串", "雞皮", "牛舌", "青椒", "冷豆腐", "炸雞塊", "枝豆", "秋刀魚", "蛋卷", "燒飯糰", "茶漬飯", "梅酒", "燒酎", "清酒")):
    X = x + 10 + k * 72 + 2; d.rectangle([X, y + 12, X + 60, y + 244], fill=((246, 238, 214), (250, 226, 150), (240, 214, 200))[k % 3]); vtext(X + 30, y + 44, s, 40 if len(s) < 4 else 34, (40, 20, 16)); text(X + 30, y + 224, str(18 + (k * 7) % 40), 24, (180, 30, 20))
x, y, w, h = cell("menu_ramen", 1024, 1184, 1024, 256); wood(x, y, w, h, (150, 104, 60), 2)
for k, s in enumerate(("豚骨", "醬油", "味噌", "鹽味", "叉燒", "辛辣", "餃子", "溏心蛋", "白飯", "生啤")):
    X = x + 14 + k * 100; d.rectangle([X, y + 16, X + 88, y + 240], fill=(196, 146, 90)); vtext(X + 44, y + 56, s, 52, (36, 16, 8)); text(X + 44, y + 216, "$" + str((42, 42, 45, 40, 12, 48, 24, 8, 6, 28)[k]), 30, (120, 20, 10))

# --- equipment ------------------------------------------------------------------------------------------
x, y, w, h = cell("ticket", 0, 1440, 256, 384); d.rectangle([x, y, x + w, y + h], fill=(206, 206, 200)); text(x + 128, y + 26, "食券販賣機", 34, (180, 20, 20))
for k in range(20): X, Y = x + 14 + k % 5 * 47, y + 52 + k // 5 * 46; d.rectangle([X, Y, X + 41, Y + 38], fill=((250, 236, 190), (250, 190, 170), (200, 230, 200))[k // 5 % 3]); text(X + 20, Y + 13, ("豚骨", "醬油", "味噌", "餃子", "生啤")[k % 5], 15, (30, 20, 20)); text(X + 20, Y + 29, "$" + str((42, 42, 45, 24, 28)[k % 5] + k // 5 * 6), 12, (180, 20, 20))
d.rectangle([x + 20, y + 252, x + 110, y + 290], fill=(30, 30, 30)); d.rectangle([x + 150, y + 250, x + 230, y + 262], fill=(20, 20, 20)); d.rectangle([x + 40, y + 320, x + 216, y + 366], fill=(50, 50, 50)); text(x + 66, y + 270, "$42", 26, (255, 60, 30))
x, y, w, h = cell("lantern", 256, 1440, 256, 384)
yy, xx = np.mgrid[0:h, 0:w]; shade = (.78 + .22 * np.cos(yy / 12.0 * np.pi)) * (.75 + .25 * np.sin(yy / h * np.pi)); im.paste(Image.fromarray((shade[..., None] * np.array([232, 52, 26])).astype(np.uint8)), (x, y))
for ox in (64, 192): vtext(x + ox, y + 130, "酒場", 100, (24, 8, 6), KAI, 1.2)
x, y, w, h = cell("wood", 512, 1440, 512, 256); wood(x, y, w, h, (150, 98, 54), 4)
x, y, w, h = cell("wood_dark", 1024, 1440, 512, 256); wood(x, y, w, h, (84, 50, 30), 6, True)
x, y, w, h = cell("menu_conv", 1536, 1440, 512, 128); d.rectangle([x, y, x + w, y + h], fill=(250, 240, 210))
for k, (s, c) in enumerate((("熱咖啡", (90, 50, 30)), ("魚蛋", (230, 180, 90)), ("燒賣", (240, 200, 60)), ("腸仔", (190, 70, 40)))): d.ellipse([x + 24 + k * 124, y + 10, x + 104 + k * 124, y + 74], fill=c); text(x + 64 + k * 124, y + 100, s, 30, (60, 30, 20))
x, y, w, h = cell("tv", 1536, 1568, 256, 128); d.rectangle([x, y, x + w, y + h], fill=(30, 90, 160)); d.rectangle([x, y + 84, x + w, y + h], fill=(40, 130, 60)); d.ellipse([x + 100, y + 30, x + 140, y + 70], fill=(240, 200, 170)); d.rectangle([x + 84, y + 68, x + 156, y + 128], fill=(220, 220, 230)); d.rectangle([x, y + 106, x + w, y + h], fill=(180, 20, 30)); text(x + 128, y + 117, "黃色暴雨警告", 17, (255, 255, 255))
x, y, w, h = cell("pos", 1792, 1568, 256, 128); d.rectangle([x, y, x + w, y + h], fill=(30, 34, 40)); d.rectangle([x + 10, y + 8, x + 246, y + 60], fill=(40, 120, 110)); text(x + 128, y + 34, "$ 23.50", 34, (220, 255, 230)); [d.rectangle([x + 12 + k % 8 * 30, y + 68 + k // 8 * 20, x + 36 + k % 8 * 30, y + 84 + k // 8 * 20], fill=(200, 200, 196)) for k in range(24)]
x, y, w, h = cell("floor_conv", 512, 1696, 512, 256)
for i in range(8):
    for j in range(4): v = 206 + int(rng.integers(-7, 8)); d.rectangle([x + i * 64, y + j * 64, x + i * 64 + 62, y + j * 64 + 62], fill=(v, v, v - 8))
x, y, w, h = cell("tile_white", 1024, 1696, 512, 256); d.rectangle([x, y, x + w, y + h], fill=(120, 118, 110))
for j in range(8):
    for i in range(-1, 9): v = 214 + int(rng.integers(-12, 10)); X = x + i * 64 + j % 2 * 32; d.rectangle([max(x, X), y + j * 32, min(x + w, X + 61), y + j * 32 + 29], fill=(v, v, v - 10)) if X < x + w and X + 61 > x else None
x, y, w, h = cell("sticker", 1536, 1696, 256, 128); d.rectangle([x, y, x + w, y + h], fill=(208, 72, 26)); text(x + 128, y + 42, "歡迎光臨", 44, (255, 255, 255)); text(x + 128, y + 96, "自動門 AUTO", 30, (255, 226, 80))
x, y, w, h = cell("board", 1792, 1696, 256, 256); d.rectangle([x, y, x + w, y + h], fill=(28, 34, 30)); text(x + 128, y + 40, "今晚推介", 44, (250, 240, 180), KAI); [text(x + 128, y + 96 + k * 44, s, 34, (236, 236, 230), KAI) for k, s in enumerate(("燒鯖魚 $48", "關東煮 $30", "熱清酒 $35"))]
# --- the bakery ------------------------------------------------------------------------------------------
x, y, w, h = cell("sign_bakery", 0, 1824, 512, 115); d.rectangle([x, y, x + w, y + h], fill=(26, 22, 20)); d.rectangle([x + 6, y + 6, x + w - 6, y + h - 6], outline=(150, 108, 58), width=2)
text(x + 178, y + 58, "夜爐麵包", 74, (244, 206, 140), KAI); text(x + 420, y + 42, "NIGHT OVEN", 24, (196, 150, 90)); text(x + 420, y + 76, "新鮮出爐", 26, (232, 190, 124), KAI)
x, y, w, h = cell("tags", 512, 1952, 512, 48); d.rectangle([x, y, x + w, y + h], fill=(30, 27, 25))
for k, (s, p) in enumerate((("菠蘿包", 3), ("雞尾包", 4), ("腸仔包", 5), ("蛋撻", 4), ("方包", 9), ("朱古力", 6), ("提子包", 5), ("法包", 12))): text(x + 32 + k * 64, y + 15, s, 18, (246, 228, 190)); text(x + 32 + k * 64, y + 35, f"${p}", 18, (246, 178, 70))
x, y, w, h = cell("menu_bakery", 1024, 1952, 448, 96); d.rectangle([x, y, x + w, y + h], fill=(30, 32, 30)); d.rectangle([x, y, x + w - 1, y + h - 1], outline=(96, 62, 36), width=5)
text(x + 104, y + 48, "今晚最後一爐", 30, (250, 232, 180), KAI); [text(x + 330, y + 26 + k * 24, s, 19, (232, 228, 214), KAI) for k, s in enumerate(("十一點　菠蘿包", "十二點　方包", "一點　　賣完即止"))]
# --- the office at the terminus --------------------------------------------------------------------------
x, y, w, h = cell("roster", 0, 1940, 256, 100); d.rectangle([x, y, x + w, y + h], fill=(236, 232, 214)); d.rectangle([x, y, x + w, y + 18], fill=(24, 84, 66)); text(x + 128, y + 9, "開車時間表", 13, (244, 240, 222))
for r in range(6):
    for c in range(9): d.rectangle([x + 4 + c * 28, y + 22 + r * 13, x + 29 + c * 28, y + 33 + r * 13], outline=(150, 146, 130)); text(x + 16 + c * 28, y + 28 + r * 13, f"{(23 + (r * 9 + c) // 4) % 24:02d}{(r * 9 + c) % 4 * 15:02d}", 9, (170, 40, 30) if (r + c) % 7 == 3 else (40, 44, 60))
x, y, w, h = cell("keys", 256, 1940, 192, 100); d.rectangle([x, y, x + w, y + h], fill=(92, 60, 36)); d.rectangle([x + 3, y + 3, x + w - 3, y + h - 3], fill=(134, 94, 58))
for k in range(18):
    X, Y = x + 18 + k % 6 * 31, y + 14 + k // 6 * 30; text(X, Y - 4, str(k + 1), 9, (40, 24, 14)); d.ellipse([X - 1, Y + 2, X + 2, Y + 5], fill=(210, 200, 170))
    if k not in (4, 9, 13): d.ellipse([X - 4, Y + 4, X + 4, Y + 12], outline=(206, 178, 110), width=2); d.rectangle([X - 1, Y + 11, X + 1, Y + 21], fill=(206, 178, 110)); d.rectangle([X + 5, Y + 8, X + 11, Y + 18], fill=((190, 40, 30), (40, 90, 150), (220, 170, 40))[k % 3])
# --- on the gate at the top of the stairs --------------------------------------------------------------------
x, y, w, h = cell("p_shut", 1536, 1824, 112, 128); d.rectangle([x, y, x + w, y + h], fill=(238, 234, 220)); d.rectangle([x, y, x + w, y + 34], fill=(180, 24, 20)); text(x + 56, y + 17, "此路不通", 25, (250, 246, 236)); text(x + 56, y + 56, "樓上維修", 23, (40, 34, 32)); text(x + 56, y + 84, "閒人免進", 23, (40, 34, 32)); text(x + 56, y + 112, "業主立案", 14, (90, 84, 80))
x, y, w, h = cell("ice", 1650, 1826, 140, 88)

# --- pictures, at twice the size ---------------------------------------------------------------------------
P = pathlib.Path(__file__).resolve().parent.parent / "art/pictures"; Z = 2
im = im.resize((N * Z, N * Z), Image.LANCZOS); d = ImageDraw.Draw(im)
def picture(name): return Image.open(P / f"goods_{name}.jpg").convert("RGB")
def tone(p, gain=(1, 1, 1)): return Image.fromarray(np.clip(np.asarray(p).astype(np.float32) * gain, 0, 255).astype(np.uint8))
def lay(name, p, box=None, gain=(1, 1, 1), part=(0, 0, 1, 1)):
    """A picture, or a box of it, over a part of a cell."""
    x, y, w, h = cells[name]; x, y, w, h = (round(v * Z) for v in (x + w * part[0], y + h * part[1], w * (part[2] - part[0]), h * (part[3] - part[1])))
    im.paste(tone((p.crop(box) if box else p).resize((w, h), Image.LANCZOS), gain), (x, y))
def ground(p):
    """What is not the plain grey behind a row of goods."""
    a = np.asarray(p.filter(ImageFilter.GaussianBlur(1))).astype(np.float32); W = a.shape[1]; t = np.linspace(0, 1, W)[None, :, None]
    g = np.median(a[:, 2:24], axis=1)[:, None] * (1 - t) + np.median(a[:, W - 24:W - 2], axis=1)[:, None] * t
    lum = a.max(2); sat = lum - a.min(2); dark = g.max(2)
    return ((np.abs(a - g).max(2) > 38) & ((lum > dark + 30) | (sat > 34))) | (sat > 46) | (lum > dark + 34)
def row(p, m, least=30):
    on = [*(m.sum(0) > len(m) * .06), False]; out, s = [], None
    for i, v in enumerate(on):
        if v and s is None: s = i
        if not v and s is not None:
            if i - s >= least: out.append((s, i))
            s = None
    return out
def item(sheet, k, top, foot, tint=None):
    """The k-th thing of a row, cut close. Bags and cups: the grey left and right takes their own colour, so that no edge shows; the
    model of the others follows their outline."""
    p = picture(sheet); m = ground(p); a, b = row(p, m)[k]; q = np.asarray(p)[top:foot, a:b].copy(); n = m[top:foot, a:b]; w = b - a
    if sheet.startswith(("bag_", "cup")):
        ends = np.array([(on[0] + 3, on[-1] - 3) if len(on := np.where(n[j])[0]) > w * .5 else (w * .1, w * .9) for j in range(len(q))])
        for j in range(len(q)): l, r = np.median(ends[max(0, j - 9):j + 10], axis=0).astype(int); q[j, :l] = q[j, l]; q[j, r:] = q[j, r]
    if tint is not None: q = (q.astype(np.float32) / 255 * tint).astype(np.uint8)
    return Image.fromarray(q)
# Each row: picture, which of its things, and where they begin and end. A colour for the plain ones, which also get a word.
def colour(h, s=.8, v=.86): return np.array(colorsys.hsv_to_rgb(h, s, v)) * 255
GOODS = {
    "bag": [("bag_1", 0, 47, 340), ("bag_3", 3, 46, 340), ("bag_1", 4, 47, 340), ("bag_1", 1, 47, 340), ("bag_3", 1, 46, 340), ("bag_1", 3, 47, 340), ("bag_3", 2, 46, 340), ("bag_1", 5, 48, 340)],
    "bag2": [("bag2_1", k, 72, 326) for k in range(8)],
    "bottle": [("bottle_2", k, 32, 366) for k in range(8)],
    "bottle2": [("bottle2_2", 3, 81, 345, colour(.02), "汽水"), ("bottle2_2", 4, 40, 345), ("bottle2_2", 6, 81, 345, colour(.36, .7, .6), "啤酒"), ("bottle2_1", 0, 64, 354), ("bottle2_2", 3, 81, 345, colour(.12), "檸茶"), ("bottle2_1", 5, 20, 354), ("bottle2_2", 6, 81, 345, colour(.60, .75, .75), "蘇打"), ("bottle2_1", 7, 30, 354)],
    "cup": [("cup_3", 0, 88, 328), ("cup_1", 0, 76, 327), ("cup_3", 2, 88, 328), ("cup_1", 1, 76, 327), ("cup_3", 3, 90, 328), ("cup_3", 4, 88, 328), ("cup_1", 3, 78, 327), ("cup_3", 1, 88, 328)],
    "cup2": [("cup2_2", 0, 117, 307), ("cup2_3", 1, 152, 298), ("cup2_2", 2, 117, 307), ("cup2_3", 2, 152, 298), ("cup2_2", 4, 117, 307), ("cup2_3", 3, 152, 298), ("cup2_3", 0, 152, 298), ("cup2_2", 5, 117, 307)],
    "food": [("food_1", k, 53, 324) for k in (0, 1, 2, 3, 4, 5, 1, 0)],
    "food2": [("food2_1", k, 62, 332) for k in (0, 1, 2, 3, 4, 5, 3, 0)],
    "box": [("box_1", 0, 72, 322), ("box_1", 3, 74, 322), ("box_3", 1, 50, 335), ("box_1", 4, 76, 322), ("box_3", 2, 52, 335), ("box_1", 1, 72, 322), ("box_3", 3, 50, 335), ("box_1", 6, 78, 322)],
    "tin": [("tin_1", 0, 70, 334), ("tin_3", 1, 71, 334), ("tin_1", 2, 70, 334), ("tin_1", 4, 71, 334), ("tin_1", 6, 71, 334, colour(.02), "煉奶"), ("tin_3", 0, 71, 334), ("tin_1", 1, 70, 334), ("tin_1", 6, 71, 334, colour(.55, .7, .7), "花奶")],
    "mag": [("mag_2", 0, 60, 328), ("mag_3", 1, 47, 328), ("mag_2", 1, 60, 328), ("mag_3", 2, 47, 328), ("mag_2", 4, 60, 328), ("mag_2", 5, 60, 328), ("mag_3", 3, 55, 328), ("mag_3", 0, 47, 328)],
    "sake": [("sake_3", k, 10, 355) for k in (0, 2, 3, 4, 5, 6, 7, 8)],
}
for kind, things in GOODS.items():
    x, y, w, h = cells[kind]
    for k, (sheet, i, top, foot, *plain) in enumerate(things):
        X, Y = (x + k * 64) * Z, y * Z; im.paste(item(sheet, i, top, foot, plain[0] if plain else None).resize((64 * Z, 128 * Z), Image.LANCZOS), (X, Y))
        if plain:
            for j, ch in enumerate(plain[1]): d.text((X + 32 * Z, Y + (48 + j * 40) * Z), ch, font=font(74, KAI), fill=(252, 246, 230), anchor="mm")
def words(name, x, y, s, pt, fill, face=SANS, edge=None): X, Y, _, _ = cells[name]; d.text(((X + x) * Z, (Y + y) * Z), s, font=font(pt * Z, face), fill=fill, anchor="mm", stroke_width=0 if edge is None else 5, stroke_fill=edge)
def band(name, y0, y1, fill): X, Y, w, _ = cells[name]; d.rectangle([X * Z, (Y + y0) * Z, (X + w) * Z - 1, (Y + y1) * Z - 1], fill=fill)
def sheet(name, p, y0, y1, box, back): band(name, 0, 384, back); lay(name, picture(p), box, part=(0, y0 / 384, 1, y1 / 384))
sheet("p_oden", "oden_2", 96, 300, (0, 78, 768, 690), (206, 96, 20)); words("p_oden", 128, 48, "熱辣辣", 60, (255, 244, 220), KAI); words("p_oden", 88, 342, "關東煮", 46, (255, 244, 220), KAI); words("p_oden", 206, 342, "$5", 50, (255, 226, 80))
sheet("p_tea", "tea_2", 0, 304, (60, 0, 707, 768), (14, 84, 60)); words("p_tea", 46, 60, "凍", 58, (250, 250, 236), KAI, (14, 84, 60)); words("p_tea", 46, 126, "茶", 58, (250, 250, 236), KAI, (14, 84, 60)); words("p_tea", 128, 344, "第二件半價", 44, (255, 236, 110))
sheet("p_beer", "beer_1", 0, 300, (60, 50, 708, 730), (92, 16, 14)); words("p_beer", 128, 342, "生啤 $38", 50, (255, 240, 200), KAI)
sheet("p_bowl", "bowl_2", 84, 300, (0, 60, 768, 708), (244, 222, 172)); words("p_bowl", 128, 42, "豚骨拉麵", 52, (60, 20, 10), KAI); words("p_bowl", 128, 342, "$42", 62, (190, 30, 20))
sheet("p_fest", "fest_2", 0, 300, (56, 0, 712, 768), (20, 26, 48)); words("p_fest", 128, 342, "海旁夏祭", 50, (255, 226, 170), KAI)
sheet("p_cal", "cal_2", 0, 176, (0, 0, 768, 420), (244, 242, 234)); words("p_cal", 128, 196, "十一月", 24, (180, 30, 24))
for k in range(30): words("p_cal", 38 + (k + 2) % 7 * 30, 228 + (k + 2) // 7 * 32, str(k + 1), 19, (200, 40, 30) if (k + 2) % 7 == 0 else (40, 40, 40))
sheet("p_set", "set_1", 84, 290, (30, 20, 738, 590), (196, 62, 26)); words("p_set", 128, 42, "宵夜孖寶", 54, (255, 255, 255)); words("p_set", 128, 338, "$15", 70, (255, 226, 80))
band("menu_conv", 0, 128, (250, 240, 214))
for k, (n, s, c, box) in enumerate((("coffee_1", "熱咖啡", 10, (90, 40, 430, 500)), ("fishball_1", "魚蛋", 8, (40, 40, 490, 500)), ("siumai_2", "燒賣", 8, (10, 170, 510, 500)), ("sausage_1", "腸仔", 6, (40, 10, 470, 490)))):
    lay("menu_conv", picture(n), box, part=((k * 128 + 14) / 512, 4 / 128, (k * 128 + 114) / 512, 84 / 128)); words("menu_conv", 64 + k * 128, 106, f"{s} ${c}", 24, (120, 34, 14))
lay("tv", picture("tv_2"), (0, 0, 768, 384)); X, Y, w, h = cells["tv"]; d.rectangle([X * Z, (Y + 106) * Z, (X + w) * Z - 1, (Y + h) * Z - 1], fill=(180, 20, 30)); words("tv", 128, 117, "黃色暴雨警告", 17, (255, 255, 255))
lay("wood", picture("wood_1")); lay("wood_dark", picture("wood_dark_1"), gain=(2.4, 1.55, 1.05)); lay("tile_white", picture("tile_white_1"), gain=(.98, .96, .90)); lay("ice", picture("ice_1"), (34, 128, 990, 420), (.96, .96, .96))
# The floor: the four tiles of the picture, sixteen times and none as bright as the next.
F = picture("floor_conv_2").crop((8, 8, 1016, 1016))
for i in range(4):
    for j in range(2): lay("floor_conv", F.rotate(90 * int(rng.integers(4))), gain=np.array((.93, .92, .88)) * rng.uniform(.93, 1.03), part=(i / 4, j / 2, (i + 1) / 4, (j + 1) / 2))
im.save(A / "textures/shops.jpg", quality=90, subsampling=0)
(pathlib.Path(__file__).resolve().parent.parent / "blender/shop_atlas.json").write_text(json.dumps({"size": N, "cells": cells}) + "\n")
print("shops.jpg", len(cells), "cells")
