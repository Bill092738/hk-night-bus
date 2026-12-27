#!/usr/bin/python3
"""What is written on the things in the bag. item_player.png: the lit screen of the music player in Chinese (top) and English
(middle), and its pad (bottom left). The layout of the menu is our own. item_board.jpg: the inspector's board, eight
cells of 700 by 990: its pages in the order of Thing.Board, then the board from behind and in front.
item_keys.jpg: brass and nickel, worn by years of pockets.
usage: make_item_textures.py <assets-dir>"""
import pathlib, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont
A = pathlib.Path(sys.argv[1]) / "textures"
SANS = "/usr/share/fonts/opentype/noto/NotoSansCJK-Bold.ttc"
def font(pt): return ImageFont.truetype(SANS, pt, index=3)
N = 1024; K = 2; im = Image.new("RGB", (N * K, N * K), (118, 118, 119)); d = ImageDraw.Draw(im)


def blend(a, b, t): return tuple(round(x + (y - x) * t) for x, y in zip(a, b))
def screen(top, title, rows):
    """1024 by 384, stretched by the model to 4 by 3."""
    # Drawn at 4:3 first, or the letters would come out wide.
    w, h = 1024 * K, 768 * K; s = Image.new("RGB", (w, h), (238, 236, 226)); e = ImageDraw.Draw(s); u = h / 240
    for y in range(round(24 * u)): e.line([0, y, w, y], fill=blend((44, 74, 80), (26, 48, 54), y / (24 * u)))
    e.line([0, 24 * u, w, 24 * u], fill=(226, 120, 40), width=round(1.6 * u))
    e.text((w / 2, 12 * u), title, font=font(round(14.5 * u)), fill=(236, 240, 236), anchor="mm")
    e.polygon([(12 * u, 6 * u), (12 * u, 18 * u), (22 * u, 12 * u)], fill=(240, 150, 66))
    x = w - 34 * u; e.rounded_rectangle([x, 7 * u, x + 22 * u, 17 * u], 1.5 * u, outline=(190, 202, 200), width=round(1.2 * u)); e.rectangle([x + 22 * u, 10 * u, x + 24 * u, 14 * u], fill=(190, 202, 200)); e.rectangle([x + 2.4 * u, 9.4 * u, x + 15 * u, 14.6 * u], fill=(150, 206, 120))
    for i, (t, more) in enumerate(rows):
        y = (28 + i * 30) * u; on = i == 0; c = (250, 252, 255) if on else (24, 28, 36)
        if on:
            for q in range(round(29 * u)): e.line([0, y + q, w, y + q], fill=blend((244, 156, 74), (214, 104, 26), q / (29 * u)))
        e.text((13 * u, y + 14.5 * u), t, font=font(round(17.5 * u)), fill=c, anchor="lm")
        if more: px = w - 16 * u; e.line([(px - 4 * u, y + 8.5 * u), (px + 1.5 * u, y + 14.5 * u), (px - 4 * u, y + 20.5 * u)], fill=c, width=round(2.4 * u), joint="curve")
    im.paste(s.resize((N * K, 384 * K), Image.LANCZOS), (0, top * K))


screen(0, "音樂機", [("歌曲", 1), ("相簿", 1), ("影片", 1), ("附加功能", 1), ("設定", 1), ("隨機播放", 0)])
screen(384, "Music player", [("Songs", 1), ("Photos", 1), ("Films", 1), ("Extras", 1), ("Settings", 1), ("Shuffle", 0)])
# The pad: louder, softer, back and on, and what the key in the middle does is known to everybody.
d = ImageDraw.Draw(im); q = 256 * K; oy = 768 * K; c = q / 2; ink = (112, 116, 120)
d.rectangle([0, oy, q - 1, oy + q - 1], fill=(214, 211, 202)); s = q * .030; w = s * .30
d.rectangle([c - s, oy + q * .14 - w, c + s, oy + q * .14 + w], fill=ink); d.rectangle([c - w, oy + q * .14 - s, c + w, oy + q * .14 + s], fill=ink); d.rectangle([c - s, oy + q * .86 - w, c + s, oy + q * .86 + w], fill=ink)
for side in (-1, 1):
    x, y = c + side * q * .36, oy + c
    for o in (-.75, .75): d.line([(x + side * (o - .5) * s, y - s), (x + side * (o + .5) * s, y), (x + side * (o - .5) * s, y + s)], fill=ink, width=round(w * 1.9), joint="curve")
im.resize((N, N), Image.LANCZOS).save(A / "item_player.png", optimize=True)
print("item_player.png")

# --- the inspector's board. Figures are written the same in every language, so one form does for all.
HAND = str(pathlib.Path(sys.argv[1]) / "fonts/LXGWWenKaiTC-Bold.ttf"); rnd = np.random.default_rng(14)
PRINT, PEN, K, W, H = (52, 60, 66), (28, 38, 104), 2, 700, 990


def noise(w, h, step):
    n = Image.fromarray((rnd.random((h // step + 2, w // step + 2)) * 255).astype(np.uint8)).resize((w, h), Image.BICUBIC); return np.asarray(n).astype(float)[..., None] / 255 - .5


def paper(tone=1.0):
    a = np.array([226, 220, 200], float) * tone * (1 + .05 * noise(W * K, H * K, 160) + .025 * noise(W * K, H * K, 5)); return Image.fromarray(np.clip(a, 0, 255).astype(np.uint8))


def write(im, s, x, y, pt, turn=0, crossed=False):
    """By hand with a ballpoint: not quite straight, and the ink not quite even."""
    m = Image.new("L", im.size); d = ImageDraw.Draw(m); f = ImageFont.truetype(HAND, pt * K); d.text((x * K, y * K), s, font=f, fill=255, anchor="mm"); w = f.getlength(s) / 2
    if crossed: d.line([(x * K - w - 14, y * K + 12), (x * K + w + 16, y * K - 16)], fill=255, width=4 * K); d.line([(x * K - w - 8, y * K + 24), (x * K + w + 12, y * K - 2)], fill=255, width=3 * K)
    m = m.rotate(turn, Image.BICUBIC, center=(x * K, y * K)); a = np.asarray(m).astype(float) * np.clip(.90 + .5 * noise(*im.size, 14)[..., 0], 0, 1); im.paste(PEN, (0, 0), Image.fromarray(a.astype(np.uint8)))


def form(upper=(), lower=None, total=None, tone=1.0):
    im = paper(tone); d = ImageDraw.Draw(im); k = K
    def say(s, x, y, pt, anchor="lm", c=PRINT): d.text((x * k, y * k), s, font=font(pt * k), fill=c, anchor=anchor)
    def line(x0, y0, x1, y1, w=1.5): d.line([x0 * k, y0 * k, x1 * k, y1 * k], fill=PRINT, width=round(w * k))
    say("乘客點算表", W / 2, 96, 34, "mm"); say("PASSENGER COUNT", W / 2, 126, 14, "mm")
    for x, a, b, v in ((44, "路線", "Route", "N73"), (246, "往", "To", "石瀑邨"), (456, "開出", "Departs", "01:52")): say(a, x, 160, 17); say(b, x, 180, 11); write(im, v, x + 118, 164, 32, 1); line(x + 62, 186, x + 178, 186, 1)
    d = ImageDraw.Draw(im); top, tall, cols = 212, 92, (40, 236, 480, 660)
    d.rectangle([cols[0] * k, top * k, cols[3] * k, (top + 40) * k], fill=tuple(int(v * .90) for v in im.getpixel((60 * k, 200 * k))))
    for x, a, b in ((358, "稽查點算", "Counted"), (570, "司機報數", "Driver says")): say(a, x, top + 15, 17, "mm"); say(b, x, top + 31, 10, "mm")
    for i, (a, b) in enumerate((("上層", "Upper deck"), ("下層", "Lower deck"), ("合計", "Total"), ("錢箱", "Fares paid"))): say(a, 58, top + 40 + tall * i + 38, 26); say(b, 58, top + 40 + tall * i + 64, 12); line(cols[0], top + 40 + tall * i, cols[3], top + 40 + tall * i, 2.5 if i in (0, 2) else 1.2)
    for x in cols: line(x, top, x, top + 40 + 4 * tall, 2.5 if x in (cols[0], cols[3]) else 1.2)
    line(cols[0], top, cols[3], top, 2.5); line(cols[0], top + 40 + 4 * tall, cols[3], top + 40 + 4 * tall, 2.5)
    row = lambda i: top + 40 + tall * i + tall / 2
    for i, (s, off) in enumerate(upper): write(im, s, 358 + (i - (len(upper) - 1) / 2) * 76, row(0) + (3, -3, 2)[i], 62, (-4, 3, -2)[i], off)
    if lower: write(im, lower, 358, row(1), 60, 3)
    if total: write(im, total, 358, row(2), 60, -3)
    write(im, "10", 358, row(3), 60, 2); write(im, "14", 570, row(0), 60, -5)
    say("備註", 44, 652, 18); say("Remarks", 44, 672, 11); [line(40, y, 660, y, .8) for y in range(710, 851, 35)]
    say("稽查員", 44, 902, 18); say("Inspector", 44, 922, 11); line(130, 922, 380, 922, 1); say("每晚一頁　One page a night", 660, 950, 11, "rm")
    return im


def fan():
    """One page under the other, and the same figure on all of them."""
    im = paper(.8); band = 236
    for i in range(4):
        p = form((("14", False),) if i < 3 else (("7", True), ("14", False)), "3", "10", .80 + .066 * i).crop((0, 200 * K, W * K, H * K)); y = i * band * K
        if i:
            m = Image.new("L", im.size); ImageDraw.Draw(m).rectangle([0, y - 10 * K, W * K, y], fill=120); im.paste((60, 54, 44), (0, 0), m.filter(ImageFilter.GaussianBlur(6 * K)))
        im.paste(p, (0, y))
    return im


def wood(back):
    a = np.array([92, 60, 36], float) * (1 + .22 * noise(W * K, H * K, 3) + .22 * noise(W * K, H * K, 11) + .12 * noise(W * K, H * K, 170)); im = Image.fromarray(np.clip(a, 0, 255).astype(np.uint8))
    if back:
        d = ImageDraw.Draw(im); d.rounded_rectangle([190 * K, 400 * K, 510 * K, 560 * K], 8 * K, fill=(206, 198, 172)); d.rectangle([200 * K, 410 * K, 500 * K, 550 * K], outline=(150, 40, 34), width=2 * K)
        d.text((350 * K, 455 * K), "夜班稽查", font=font(40 * K), fill=(150, 40, 34), anchor="mm"); d.text((350 * K, 515 * K), "用後請交回", font=font(24 * K), fill=PRINT, anchor="mm")
    return im


cells = [form(), form((("7", False),), "3", "10"), form((("8", True), ("7", False)), "3", "10"), form((("7", True), ("14", False)), "3", "10"), form((("8", True), ("7", True), ("14", False)), "3", "10"), fan(), wood(True), wood(False)]
im = Image.new("RGB", (W * 4, H * 2)); [im.paste(c.resize((W, H), Image.LANCZOS), (i % 4 * W, i // 4 * H)) for i, c in enumerate(cells)]
im.save(A / "item_board.jpg", quality=88); print("item_board.jpg")

# --- two keys, 2.8 by 5.9 cm each; the hole is 0.8 cm from the top
def metal(colour, tarnish, number):
    w, h = 512, 1078; a = np.array(colour, float) * np.ones((h, w, 1)); dirt = np.clip(.5 + 1.7 * noise(w, h, 90) + .8 * noise(w, h, 22), 0, 1); a = a * (1 - .30 * dirt) + np.array(tarnish, float) * .30 * dirt; a *= 1 + .10 * noise(w, h, 3)
    im = Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)).resize((w * 2, h * 2), Image.BICUBIC); d = ImageDraw.Draw(im, "RGBA")
    for _ in range(420):
        x, y = rnd.random(2) * (w * 2, h * 2); t = rnd.normal(1.2, .8); l = rnd.exponential(46); d.line([x, y, x + np.cos(t) * l, y + np.sin(t) * l], fill=(255, 250, 235, int(rnd.integers(18, 70))) if rnd.random() < .6 else (20, 14, 8, int(rnd.integers(18, 60))), width=int(rnd.integers(1, 4)))
    # Stamped by hand: a dark figure with a bright lower edge.
    y = h * 2 * (.8 + 1.28) / 5.9
    for o, c in ((3, (255, 248, 226, 120)), (0, (30, 20, 10, 190))): d.text((w + o, y + o), number, font=font(104), fill=c, anchor="mm")
    return im.resize((w, h), Image.LANCZOS)


im = Image.new("RGB", (1024, 1078)); im.paste(metal((226, 192, 112), (150, 112, 60), "14"), (0, 0)); im.paste(metal((212, 214, 214), (140, 138, 132), "7 B"), (512, 0)); im.save(A / "item_keys.jpg", quality=90); print("item_keys.jpg")

# --- a burger in foil: the band of paper round it, from the grill under the arcade. Our own name for a place that does not exist.
im = Image.new("RGB", (1024, 512), (206, 208, 210)); d = ImageDraw.Draw(im); d.rectangle([0, 0, 1023, 255], fill=(232, 218, 184)); d.rectangle([0, 0, 1023, 26], fill=(178, 44, 26)); d.rectangle([0, 229, 1023, 255], fill=(178, 44, 26))
for x in (256, 768): d.text((x, 104), "夜車漢堡", font=ImageFont.truetype(HAND, 104), fill=(178, 44, 26), anchor="mm"); d.text((x, 188), "NIGHT GRILL", font=ImageFont.truetype(HAND, 46), fill=(60, 44, 34), anchor="mm")
for x in (0, 512, 1024): d.ellipse([x - 30, 98, x + 30, 158], fill=(226, 156, 48))
a = np.asarray(im).astype(float); a = a * (1 + .05 * (rnd.random((512, 1024, 1)) - .5)); Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)).save(A / "item_burger.jpg", quality=90); print("item_burger.jpg")
