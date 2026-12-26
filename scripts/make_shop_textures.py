#!/usr/bin/python3
"""One 2048 px atlas for the shops with an inside and the office at the terminus: signs, curtains, packaging, posters, menus. Everything is drawn
here and every name is fictional. Cell rectangles are shared with Blender through blender/shop_atlas.json.
usage: make_shop_textures.py <assets-dir>"""
import json, pathlib, sys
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

# --- packaging: rows of eight fronts, 64 px each -------------------------------------------------------
PAL = [(206, 40, 36), (240, 176, 32), (24, 120, 70), (30, 80, 170), (236, 120, 30), (150, 50, 130), (240, 236, 220), (70, 40, 26), (32, 150, 160), (226, 90, 120)]
WORDS = ["薯片", "蝦條", "紫菜", "餅乾", "朱古力", "梅子", "魷魚絲", "栗米", "奶茶", "綠茶", "檸檬茶", "汽水", "烏龍", "咖啡", "豆漿", "清水", "海鮮麵", "豬骨", "咖喱", "醬油", "味噌", "飯糰", "三文治", "便當", "壽司", "蛋糕"]
def pack(x, y, w, h, kind, k):
    c = PAL[rng.integers(len(PAL))]; c2 = PAL[rng.integers(len(PAL))]
    if c2 == c: c2 = (250, 246, 230)
    light = sum(c) > 480; ink = (40, 30, 30) if light else (255, 250, 236)
    if kind == "bag":
        d.rounded_rectangle([x + 3, y + 8, x + w - 3, y + h - 2], 8, fill=c); d.rectangle([x + 3, y + 8, x + w - 3, y + 18], fill=c2); d.ellipse([x + 12, y + 66, x + w - 12, y + 108], fill=c2)
        text(x + w / 2, y + 42, WORDS[k % 8][:2], 24, ink)
    elif kind == "bottle":
        d.rectangle([x, y, x + w, y + h], fill=(30, 40, 44)); d.rectangle([x + 24, y + 4, x + 40, y + 24], fill=c2); d.rounded_rectangle([x + 10, y + 20, x + 54, y + h - 2], 9, fill=tuple(int(v * .7) for v in c))
        d.rectangle([x + 10, y + 50, x + 54, y + 96], fill=(248, 246, 236)); vtext(x + 32, y + 62, WORDS[8 + k % 8][:2], 19, tuple(int(v * .6) for v in c)); d.line([x + 16, y + 26, x + 16, y + h - 6], fill=(255, 255, 255), width=2)
    elif kind == "cup":
        d.rectangle([x, y, x + w, y + h], fill=(26, 24, 22)); d.polygon([(x + 3, y + 30), (x + 61, y + 30), (x + 54, y + h - 2), (x + 10, y + h - 2)], fill=c); d.rectangle([x + 2, y + 22, x + 62, y + 34], fill=(240, 240, 236))
        d.ellipse([x + 18, y + 84, x + 46, y + 108], fill=c2); text(x + 32, y + 60, WORDS[16 + k % 5][:2], 23, ink)
    elif kind == "food":
        d.rectangle([x, y, x + w, y + h], fill=(196, 200, 200)); d.rounded_rectangle([x + 3, y + 34, x + 61, y + h - 6], 6, fill=(30, 26, 24)); d.rectangle([x + 7, y + 40, x + 34, y + 84], fill=(246, 244, 236)); d.rectangle([x + 37, y + 40, x + 57, y + 60], fill=(222, 150, 50)); d.rectangle([x + 37, y + 63, x + 57, y + 84], fill=(90, 150, 60))
        d.rectangle([x + 7, y + 90, x + 57, y + 114], fill=c); text(x + 32, y + 102, WORDS[21 + k % 5][:2], 19, ink)
    elif kind == "box":
        d.rectangle([x + 2, y + 12, x + w - 2, y + h - 1], fill=c); d.rectangle([x + 2, y + 84, x + w - 2, y + 100], fill=c2); text(x + 32, y + 48, WORDS[k % 8][:2], 25, ink)
    elif kind == "mag":
        d.rectangle([x + 2, y + 2, x + w - 2, y + h - 1], fill=c2); d.ellipse([x + 16, y + 38, x + 48, y + 74], fill=(228, 190, 160)); d.pieslice([x + 6, y + 70, x + 58, y + 150], 180, 360, fill=c); text(x + 32, y + 18, ("週刊", "電影", "旅行", "漫畫")[k % 4], 24, tuple(int(v * .5) for v in c))
    elif kind == "sake":
        d.rectangle([x, y, x + w, y + h], fill=(24, 18, 14)); g = ((34, 62, 40), (66, 38, 18), (30, 50, 84), (210, 214, 206))[k % 4]
        d.rectangle([x + 24, y + 4, x + 40, y + 40], fill=g); d.rounded_rectangle([x + 10, y + 34, x + 54, y + h - 1], 8, fill=g); d.rectangle([x + 14, y + 54, x + 50, y + 112], fill=(240, 232, 208)); vtext(x + 32, y + 70, ("雪月", "山風", "夜雨", "潮音")[k % 4], 24, (30, 20, 20))
    elif kind == "tin":
        d.rectangle([x, y, x + w, y + h], fill=(30, 28, 26))
        for j in (4, 66): d.rounded_rectangle([x + 6, y + j, x + 58, y + j + 58], 6, fill=c); d.rectangle([x + 6, y + j + 16, x + 58, y + j + 40], fill=c2); text(x + 32, y + j + 28, WORDS[(k + j) % 8][:1], 20, (30, 24, 24))
for r, kinds in enumerate((("bag", "bottle", "cup", "food"), ("box", "mag", "sake", "tin"), ("bag2", "bottle2", "cup2", "food2"))):
    for c, kind in enumerate(kinds):
        x, y, w, h = cell(kind, c * 512, 416 + r * 128, 512, 128); d.rectangle([x, y, x + w, y + h], fill=(34, 32, 30))
        for k in range(8): pack(x + k * 64, y, 64, 128, kind.rstrip("2"), k + r * 3)

# --- posters 256 x 384 ----------------------------------------------------------------------------------
def poster(i, name, bg, fn): x, y, w, h = cell(name, i * 256, 800, 256, 384); d.rectangle([x, y, x + w, y + h], fill=bg); fn(x, y)
def p_oden(x, y):
    d.rectangle([x, y, x + 256, y + 110], fill=(206, 96, 20)); text(x + 128, y + 56, "熱辣辣", 62, (255, 244, 220), KAI)
    for k, c in enumerate(((236, 210, 160), (150, 90, 50), (240, 236, 220))): d.ellipse([x + 26 + k * 70, y + 150, x + 92 + k * 70, y + 216], fill=c)
    text(x + 128, y + 270, "關東煮", 60, (120, 40, 10), KAI); text(x + 128, y + 340, "每串 $5", 40, (200, 30, 20))
def p_tea(x, y): d.rounded_rectangle([x + 84, y + 60, x + 172, y + 250], 18, fill=(190, 150, 60)); d.rectangle([x + 84, y + 110, x + 172, y + 190], fill=(250, 246, 230)); vtext(x + 128, y + 132, "凍茶", 38, (20, 90, 60)); text(x + 128, y + 312, "第二件半價", 42, (255, 240, 120))
def p_beer(x, y): d.rectangle([x + 70, y + 90, x + 170, y + 270], fill=(236, 164, 30)); d.rectangle([x + 64, y + 60, x + 176, y + 110], fill=(255, 250, 236)); d.arc([x + 160, y + 120, x + 214, y + 220], -90, 90, fill=(240, 230, 200), width=12); text(x + 128, y + 324, "生啤 $38", 46, (255, 240, 200), KAI)
def p_bowl(x, y): d.ellipse([x + 20, y + 80, x + 236, y + 260], fill=(150, 30, 24)); d.ellipse([x + 34, y + 90, x + 222, y + 236], fill=(226, 170, 90)); d.ellipse([x + 60, y + 110, x + 130, y + 170], fill=(200, 130, 100)); d.ellipse([x + 140, y + 130, x + 194, y + 176], fill=(250, 246, 230)); d.ellipse([x + 154, y + 140, x + 180, y + 166], fill=(240, 150, 30)); text(x + 128, y + 42, "豚骨拉麵", 50, (60, 20, 10), KAI); text(x + 128, y + 322, "$42", 66, (190, 30, 20))
def p_fest(x, y): d.ellipse([x + 40, y + 40, x + 216, y + 216], fill=(240, 210, 120)); text(x + 128, y + 128, "祭", 110, (160, 30, 30), KAI); text(x + 128, y + 300, "海旁夏祭", 48, (255, 244, 220), KAI)
def p_cal(x, y): d.rectangle([x + 10, y + 10, x + 246, y + 180], fill=(80, 130, 160)); d.polygon([(x + 30, y + 180), (x + 110, y + 60), (x + 200, y + 180)], fill=(220, 226, 230)); [text(x + 38 + (k % 7) * 30, y + 222 + k // 7 * 32, str(k + 1), 20, (200, 40, 30) if k % 7 == 0 else (40, 40, 40)) for k in range(30)]
def p_note(x, y): text(x + 128, y + 60, "告示", 56, (180, 20, 20)); [d.rectangle([x + 28, y + 118 + k * 34, x + 228 - (k * 37) % 80, y + 128 + k * 34], fill=(90, 90, 90)) for k in range(7)]
def p_set(x, y): text(x + 128, y + 54, "宵夜孖寶", 52, (255, 255, 255)); d.rounded_rectangle([x + 28, y + 110, x + 228, y + 260], 12, fill=(246, 240, 224)); d.polygon([(x + 60, y + 240), (x + 100, y + 140), (x + 140, y + 240)], fill=(250, 250, 250)); d.rectangle([x + 84, y + 206, x + 116, y + 240], fill=(30, 40, 30)); d.rectangle([x + 158, y + 136, x + 200, y + 240], fill=(40, 130, 90)); text(x + 128, y + 324, "$15", 72, (255, 226, 80))
for i, (n, bg, fn) in enumerate((("p_oden", (250, 232, 190), p_oden), ("p_tea", (20, 120, 90), p_tea), ("p_beer", (120, 26, 20), p_beer), ("p_bowl", (250, 226, 170), p_bowl), ("p_fest", (34, 40, 90), p_fest), ("p_cal", (244, 242, 234), p_cal), ("p_note", (240, 238, 226), p_note), ("p_set", (196, 62, 26), p_set))): poster(i, n, bg, fn)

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
im.save(A / "textures/shops.png", optimize=True)
(pathlib.Path(__file__).resolve().parent.parent / "blender/shop_atlas.json").write_text(json.dumps({"size": N, "cells": cells}) + "\n")
print("shops.png", len(cells), "cells")
