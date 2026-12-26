#!/usr/bin/python3
"""Sheets from the pictures in art/pictures: rooms behind windows, small shops, and adverts with their lettering.
The pictures were drawn by an image model, see art/README.md. The words are set here, so they are right and nobody's.
usage: make_pictures.py <assets-dir>"""
import pathlib, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont
A = pathlib.Path(sys.argv[1]); P = pathlib.Path(__file__).resolve().parent.parent / "art/pictures"
KAI = str(A / "fonts/LXGWWenKaiTC-Bold.ttf"); SANS = "/usr/share/fonts/opentype/noto/NotoSansCJK-Bold.ttc"; SERIF = "/usr/share/fonts/opentype/noto/NotoSerifCJK-Bold.ttc"
def font(pt, face): return ImageFont.truetype(face, pt, index=0 if face == KAI else 3)


def sheet(names, columns, size, mean, edge=0):
    """Every picture as bright as the others on average, so that no window stands out. edge: how much to cut off all round."""
    out = Image.new("RGB", (columns * size, -(-len(names) // columns) * size))
    for i, n in enumerate(names):
        x = (np.asarray(Image.open(P / f"{n}.jpg").convert("RGB").crop((edge, edge, 1024 - edge, 1024 - edge)).resize((size, size), Image.LANCZOS)).astype(np.float32) / 255) ** 2.2
        x *= mean / x.mean(); x = np.where(x > .7, .7 + .3 * (1 - np.exp(-(x - .7) / .3)), x)
        out.paste(Image.fromarray((np.clip(x, 0, 1) ** (1 / 2.2) * 255).astype(np.uint8)), (i % columns * size, i // columns * size))
    return out


ROOMS = ["living", "kitchen", "bunk", "mahjong", "altar", "laundry", "books", "tv", "fish", "sewing", "dining", "office", "hall", "child", "store", "old"]
# The first sixteen stand below the sixteen wide signs of make_signs.py, in the same order; then a stairway, and shops without a sign.
SHOPS = ["cafe", "seafood", "grocer", "video", "congee", "fashion", "money", "mahjong_hall", "watches", "salon", "tea", "arcade", "keys", "billiards", "chiuchow", "pawn",
         "stairs", "herbs", "tools", "paper", "tailor", "bakery", "repair", "fruit"]
sheet(ROOMS, 4, 512, .13).save(A / "textures/rooms.jpg", quality=88)
sheet(SHOPS, 6, 512, .20, 70).save(A / "textures/shopfronts.jpg", quality=88)

# --- adverts: eight, four to a row, as tall as the light boxes of the shelters -----------------------------
W, H = 512, 800


class Poster:
    def __init__(self, name, top=0):
        """top: how far down the picture is cut, 0 to 1."""
        im = Image.open(P / f"{name}.jpg").convert("RGB"); h = round(im.width * H / W); y = round((im.height - h) * top)
        self.im = im.crop((0, y, im.width, y + h)).resize((W, H), Image.LANCZOS)

    def shade(self, y0, y1, colour, much=.85):
        """Darkens or lightens towards an edge, so that words can be read there: none at y0, all at y1."""
        t = np.clip((np.arange(H) - y0) / (y1 - y0), 0, 1)[:, None, None] * much
        self.im = Image.fromarray((np.asarray(self.im) * (1 - t) + np.array(colour) * t).astype(np.uint8)); return self

    def band(self, y0, y1, colour): ImageDraw.Draw(self.im).rectangle([0, y0, W, y1], fill=colour); return self

    def text(self, words, x, y, pt, colour, face=SANS, space=0, line=None, down=False, tilt=0):
        """Centred on x and y. line: colour of an outline. down: written downwards. tilt: degrees."""
        f = font(pt, face); big = Image.new("RGBA", (W * 2, H * 2)); d = ImageDraw.Draw(big); wide = [d.textlength(c, font=f) for c in words]
        at = -(sum(wide) + space * (len(words) - 1)) / 2 if not down else -(len(words) - 1) * (pt + space) / 2
        for c, w in zip(words, wide):
            p = (W + at + w / 2, H) if not down else (W, H + at)
            d.text(p, c, font=f, fill=colour, anchor="mm", stroke_width=max(2, pt // 16) if line else 0, stroke_fill=line); at += (w if not down else pt) + space
        big = big.rotate(tilt, Image.BICUBIC, center=(W, H)); self.im.paste(big, (round(x - W), round(y - H)), big); return self


CREAM, INK = (255, 246, 226), (28, 24, 26)
ads = [
    Poster("herbal").shade(470, 800, (8, 14, 10)).text("廿四味", 256, 590, 128, (255, 222, 120), KAI, 14).text("夜 半 一 杯", 256, 682, 34, CREAM, SERIF).text("合益涼茶", 256, 748, 44, (255, 222, 120), KAI, 8),
    Poster("platform").shade(560, 800, (6, 12, 30)).text("月台", 256, 262, 150, CREAM, KAI, 46).text("他們每晚都等同一班車", 256, 640, 28, (255, 170, 200), SERIF, 5).text("今 冬 上 映", 256, 696, 38, CREAM, SERIF).text("銀河影業", 256, 758, 24, (200, 206, 230), SANS, 10),
    Poster("noodles", .3).band(596, 800, (252, 208, 40)).band(590, 598, (200, 24, 20)).text("夜歸麵", 256, 660, 104, (206, 22, 18), SANS, 8, CREAM).text("三分鐘，暖到心。", 256, 756, 40, INK, SANS, 2).text("新味", 440, 90, 54, CREAM, KAI, 0, (150, 10, 10), tilt=-12),
    Poster("ferry", .55).shade(560, 800, (10, 22, 40), .8).text("離島夜航", 256, 632, 96, CREAM, KAI, 10).text("逢星期六　十一時半開", 256, 712, 32, (255, 206, 150), SERIF, 2).text("海旁渡輪", 256, 762, 26, CREAM, SANS, 8),
    Poster("watch", .6).text("分秒不差", 110, 250, 64, (236, 214, 170), SERIF, 22, down=True).text("友誠鐘錶", 256, 716, 58, CREAM, SERIF, 14).text("SINCE 1961", 256, 764, 22, (190, 180, 160), SERIF, 6),
    Poster("radio", .8).shade(640, 800, (20, 10, 26), .8).text("深宵，", 256, 120, 84, CREAM, KAI, 8).text("有人陪你。", 256, 222, 84, CREAM, KAI, 8).text("海旁電台", 256, 716, 56, (255, 186, 120), SANS, 10).text("每晚十二時至四時", 256, 764, 26, CREAM, SANS, 2),
    Poster("soda", .7).text("橙夏", 256, 104, 150, (240, 100, 10), SANS, 16, (255, 255, 255)).text("凍飲有售", 96, 690, 44, (255, 255, 255), SANS, 2, (224, 90, 10), tilt=14).band(746, 800, (240, 100, 10)).text("橙汁汽水　一口就係夏天", 256, 773, 30, (255, 255, 255), SANS, 2),
    Poster("oil", .5).text("清風油", 256, 122, 124, (16, 92, 60), KAI, 14).text("提神醒腦　居家旅行", 256, 640, 34, (30, 84, 60), SERIF, 4).band(706, 712, (16, 92, 60)).text("一滴見效", 256, 756, 46, (176, 30, 24), SERIF, 14),
]


# --- the loud ones: every inch used, the way shops in Hong Kong shout -------------------------------------------
class Loud:
    """Drawn at twice the size and made smaller at the end, for clean edges. Places are in the same 512 x 800."""
    K = 2

    def __init__(self, colour, size=(W, H)): self.im = Image.new("RGB", (size[0] * self.K, size[1] * self.K), colour)

    def wide(self, name, x, w, top=.5, light=1):
        """A long picture as high as the sheet or higher; what it does not reach goes on in the colours of its edges."""
        im = Image.open(P / f"{name}.jpg").convert("RGB"); w *= self.K; x *= self.K; W_, H_ = self.im.size; h = round(im.height * w / im.width); y = round((h - H_) * top)
        im = im.resize((w, h), Image.LANCZOS).crop((0, y, w, y + H_)).point(lambda v: min(255, int(v * light)))
        n = 120 * self.K
        for a, b, at in ((0, x + n, 0), (x + w - n, W_, w - 24)):
            if x > 0 if at == 0 else x + w < W_: self.im.paste(im.crop((at, 0, at + 24, H_)).resize((1, H_), Image.BOX).filter(ImageFilter.GaussianBlur(9)).resize((b - a, H_)), (a, 0))
        # A soft seam where the picture ends.
        m = np.full((H_, w), 255.)
        if x > 0: m[:, :n] *= np.linspace(0, 1, n)
        if x + w < W_: m[:, -n:] *= np.linspace(1, 0, n)
        self.im.paste(im, (x, 0), Image.fromarray(m.astype(np.uint8))); return self

    def rays(self, x, y, colour, n=18, turn=0):
        d = ImageDraw.Draw(self.im); k = self.K
        for i in range(n):
            a, b = (2 * np.pi * (i + o) / n + turn for o in (0, .5)); d.polygon([(x * k, y * k), *((x * k + 2400 * np.cos(t), y * k + 2400 * np.sin(t)) for t in (a, b))], fill=colour)
        return self

    def star(self, x, y, r, colour, n=16, inner=.80, edge=None):
        d = ImageDraw.Draw(self.im); k = self.K
        for grow, c in ((8, edge), (0, colour)):
            if c: d.polygon([((x + (r + grow) * (1 if i % 2 else inner) * np.cos(np.pi * i / n)) * k, (y + (r + grow) * (1 if i % 2 else inner) * np.sin(np.pi * i / n)) * k) for i in range(2 * n)], fill=c)
        return self

    def box(self, x0, y0, x1, y1, colour, round_=0): ImageDraw.Draw(self.im).rounded_rectangle([v * self.K for v in (x0, y0, x1, y1)], round_ * self.K, fill=colour); return self

    def cut(self, name, x, y, wide, edge=(255, 255, 255), top=0, bottom=1):
        """The thing or person in a picture without the plain ground it stands on, with a sticker's white edge. x, y: middle and foot."""
        im = Image.open(P / f"{name}.jpg").convert("RGB"); im = im.crop((0, int(im.height * top), im.width, int(im.height * bottom))); m = im.copy()
        mark = (255, 0, 254)
        for x0 in range(4, m.width, m.width // 12):
            if m.getpixel((x0, 4)) != mark: ImageDraw.floodfill(m, (x0, 4), mark, thresh=46)
        for y0 in range(4, m.height - 4, m.height // 40):
            for x0 in (4, m.width - 5):
                near = np.abs(np.array(im.getpixel((x0, y0))) - np.array(im.getpixel((4, 4)))).max()
                if near < 40 and m.getpixel((x0, y0)) != mark: ImageDraw.floodfill(m, (x0, y0), mark, thresh=46)
        px = np.asarray(im).astype(int); g = np.maximum(px[..., 0], px[..., 2]); green = im.getpixel((4, 4))[1] > 1.6 * max(im.getpixel((4, 4))[::2])
        if green:       # a green ground also shows between the hairs
            m.paste(mark, (0, 0), Image.fromarray(((px[..., 1] > g * 1.35 + 12) * 255).astype(np.uint8))); px[..., 1] = np.minimum(px[..., 1], g); im = Image.fromarray(px.astype(np.uint8))
        a = Image.fromarray((~(np.asarray(m) == mark).all(2) * 255).astype(np.uint8)).filter(ImageFilter.MedianFilter(5)).filter(ImageFilter.MinFilter(3))
        # Crumbs of the ground that were left over: pieces of less than half a hundredth of the picture.
        s = a.resize((a.width // 4, a.height // 4), Image.NEAREST); keep = Image.new("L", s.size); grey = np.asarray(s) > 128
        for y0, x0 in zip(*np.nonzero(grey)):
            if s.getpixel((int(x0), int(y0))) != 255: continue
            ImageDraw.floodfill(s, (int(x0), int(y0)), 100); piece = np.asarray(s) == 100
            if piece.sum() > grey.size / 200: keep.paste(255, (0, 0), Image.fromarray((piece * 255).astype(np.uint8)))
            s.paste(60, (0, 0), Image.fromarray((piece * 255).astype(np.uint8)))
        a = Image.fromarray(np.minimum(np.asarray(a), np.asarray(keep.filter(ImageFilter.MaxFilter(3)).resize(a.size)))).filter(ImageFilter.GaussianBlur(1.2))
        im.putalpha(a); im = im.crop(a.point(lambda v: 255 * (v > 128)).getbbox()); w = wide * self.K; im = im.resize((w, round(im.height * w / im.width)), Image.LANCZOS)
        at = (round(x * self.K - w / 2), round(y * self.K - im.height))
        if edge:
            big = Image.new("L", (im.width + 40, im.height + 40)); big.paste(im.getchannel("A"), (20, 20)); big = big.filter(ImageFilter.MaxFilter(17)).filter(ImageFilter.GaussianBlur(1)); self.im.paste(edge, (at[0] - 20, at[1] - 20), big)
        self.im.paste(im, at, im); return self

    def photo(self, name, top=0, light=1):
        im = Image.open(P / f"{name}.jpg").convert("RGB"); h = round(im.width * H / W); y = round((im.height - h) * top)
        self.im.paste(im.crop((0, y, im.width, y + h)).resize(self.im.size, Image.LANCZOS).point(lambda v: min(255, int(v * light)))); return self

    def words(self, words, x, y, pt, colour, face=SANS, edges=(), space=0, tilt=0, lean=0, down=False, tall=1, wide=1, fade=None):
        """edges: (width, colour) from the inside out. lean: slant. tall, wide: stretched. fade: colour at the foot of the letters."""
        k = self.K; f = font(pt * k, face); d = ImageDraw.Draw(self.im); ws = [d.textlength(c, font=f) for c in words]
        L = int((sum(ws) if not down else len(words) * pt * k) + 240 * k); C = (L, int(pt * k * 1.8 + 80 * k)) if not down else (int(pt * k * 1.8 + 80 * k), L)
        m = Image.new("L", C); q = ImageDraw.Draw(m); at = (C[0] - sum(ws) - space * k * (len(ws) - 1)) / 2 if not down else (C[1] - len(ws) * pt * k - space * k * (len(ws) - 1)) / 2
        for c, w in zip(words, ws):
            q.text((at + w / 2, C[1] / 2) if not down else (C[0] / 2, at + pt * k / 2), c, font=f, fill=255, anchor="mm"); at += (w if not down else pt * k) + space * k
        m = m.resize((round(C[0] * wide), round(C[1] * tall)), Image.LANCZOS)
        if lean: m = m.transform(m.size, Image.AFFINE, (1, lean, -lean * m.height / 2, 0, 1, 0), Image.BICUBIC)
        m = m.rotate(tilt, Image.BICUBIC); at = (round(x * k - m.width / 2), round(y * k - m.height / 2)); total = sum(e[0] for e in edges)
        for width, c in reversed(edges):
            e = m
            for _ in range(round(total * k / 4)): e = e.filter(ImageFilter.MaxFilter(9))       # wide round edges, a little at a time
            self.im.paste(c, at, e.filter(ImageFilter.GaussianBlur(1))); total -= width
        if fade:
            t = np.linspace(0, 1, m.height)[:, None, None]; t = np.clip((t - .32) / .36, 0, 1)
            self.im.paste(Image.fromarray((np.array(colour) * (1 - t) + np.array(fade) * t).astype(np.uint8).repeat(m.width, 1)), at, m)
        else: self.im.paste(colour, at, m)
        return self


RED, YELLOW, WHITE, BLACK, BLUE, PINK = (222, 18, 22), (255, 226, 0), (255, 255, 255), (16, 14, 18), (12, 62, 176), (240, 20, 122)
def done(p): p.im = p.im.resize((W, H), Image.LANCZOS); return p
ads += [done(p) for p in (
    Loud(YELLOW).rays(256, 420, (255, 180, 0)).cut("sale", 262, 716, 440).words("清貨", 256, 104, 206, RED, edges=((7, WHITE), (7, BLACK)), lean=.12, fade=(150, 0, 20))
        .words("大減價", 256, 292, 158, WHITE, edges=((8, RED), (6, BLACK)), lean=.12).star(92, 430, 92, RED, edge=WHITE).words("$88", 92, 422, 78, YELLOW, tilt=10).words("起", 128, 474, 34, WHITE, tilt=10)
        .words("老闆發癲", 474, 520, 48, WHITE, edges=((5, RED),), down=True).box(0, 716, 512, 800, RED).words("順風電器", 150, 758, 60, YELLOW).words("只限三日", 398, 742, 38, WHITE).words("賣完即止　現金交易", 398, 780, 18, WHITE),
    Loud((255, 112, 0)).rays(256, 470, (255, 146, 10), 24).box(0, 0, 512, 46, (16, 120, 112)).words("凌晨十二點至朝早六點", 256, 23, 28, WHITE, space=2).words("宵夜", 132, 136, 118, WHITE, edges=((7, RED),), tilt=5, tall=1.15).words("孖寶", 382, 146, 118, YELLOW, edges=((7, RED),), tilt=-5, tall=1.15)
        .cut("snack", 300, 700, 380).star(112, 372, 116, YELLOW, 20, .86, WHITE).words("$15", 112, 354, 92, RED, edges=((4, WHITE),), tilt=8).words("魚蛋＋凍奶茶", 114, 418, 23, RED, tilt=8).words("肚餓？", 60, 600, 58, WHITE, edges=((5, (190, 60, 0)),), down=True)
        .box(0, 712, 512, 800, WHITE).words("夜燈便利店", 256, 756, 74, (16, 120, 112), edges=()),
    Loud(YELLOW).rays(256, 470, (255, 196, 0), 22).cut("cry", 262, 802, 470, top=.03).words("抵食", 136, 96, 122, RED, edges=((6, WHITE), (5, BLACK)), tilt=6, tall=1.18).words("到喊", 378, 98, 122, RED, edges=((6, WHITE), (5, BLACK)), tilt=-6, tall=1.18)
        .star(414, 640, 98, RED, 18, .84, WHITE).words("$28", 412, 634, 88, YELLOW, tilt=-8).words("豬扒飯", 420, 690, 28, WHITE, tilt=-8).words("老闆今次蝕硬！", 40, 420, 42, WHITE, edges=((5, RED),), down=True).box(0, 738, 512, 800, (0, 110, 60)).words("祥興茶餐廳　送凍飲", 256, 769, 46, WHITE),
    Loud(PINK).rays(230, 330, (255, 70, 160), 26).cut("sing", 262, 806, 504, bottom=.82).words("唱到天光", 440, 300, 128, YELLOW, edges=((7, (120, 0, 90)), (5, WHITE)), down=True, space=4).words("任唱任飲", 172, 62, 86, WHITE, edges=((7, (120, 0, 90)),), tilt=4)
        .star(96, 560, 90, (120, 0, 90), 14, .8, YELLOW).words("$38", 94, 554, 80, YELLOW, tilt=10).words("每位", 100, 602, 26, WHITE, tilt=10).box(0, 716, 512, 800, (60, 0, 70)).words("星夜卡拉", 150, 758, 62, (255, 150, 220)).words("晚九朝五　大房優惠", 396, 758, 24, WHITE),
    Loud(BLACK).photo("net", .9, 1.15).words("通宵", 256, 122, 230, (90, 255, 220), edges=((5, (0, 60, 70)), (4, (90, 255, 220))), wide=1.02).words("十蚊", 414, 372, 92, YELLOW, edges=((7, RED),), tilt=-8).words("眼光光？", 92, 290, 44, WHITE, edges=((4, (0, 90, 100)),), tilt=8)
        .box(0, 690, 512, 800, (0, 90, 100)).words("新悅網吧", 160, 746, 72, WHITE).words("一百部機", 408, 722, 38, YELLOW).words("夠晒快　有杯麵", 408, 768, 24, WHITE),
    Loud((0, 130, 230)).rays(256, 430, (60, 176, 255), 24).cut("wash", 256, 802, 400, bottom=.80).words("白到", 136, 88, 120, WHITE, edges=((8, BLUE),), tilt=4, tall=1.15).words("嚇親", 380, 88, 120, YELLOW, edges=((8, RED),), tilt=-4, tall=1.15).words("你！", 410, 234, 112, YELLOW, edges=((8, RED),), tilt=-10)
        .star(84, 300, 80, RED, 16, .84, WHITE).words("去漬", 84, 276, 42, WHITE, tilt=8).words("三倍", 88, 322, 50, YELLOW, tilt=8).box(0, 700, 512, 800, WHITE).words("雪花洗衣粉", 256, 738, 72, BLUE).words("新配方　冷水都洗得甩", 256, 784, 24, RED),
    Loud(WHITE).photo("sleep", .9, .72).words("瞓。", 268, 210, 170, (52, 50, 54), SERIF).words("寧靜床褥", 256, 742, 24, (92, 88, 92), SERIF, space=14),
    Loud(WHITE).photo("rain", .4, .74).words("落雨。", 96, 214, 84, (120, 20, 30), SERIF, down=True, space=6).words("朱記修遮　四十年", 118, 756, 20, (90, 90, 94), SERIF, space=5),
)]
out = Image.new("RGB", (4 * W, 4 * H))
# A loud one beside a quiet one, all the way.
for i, k in enumerate([8, 0, 10, 1, 4, 9, 14, 2, 11, 3, 12, 7, 5, 13, 6, 15]): out.paste(ads[k].im, (i % 4 * W, i // 4 * H))
out.save(A / "textures/ads.jpg", quality=88)

# --- along the sides of the buses: eight, 4.60 x 0.72 m, one below the other. Every bus at the terminus wears another one -----
BW, BH = 1660, 260; GOLD, CREAM, LEAF = (246, 204, 96), (250, 240, 216), (10, 96, 60)
def bus(colour=BLACK): return Loud(colour, (BW, BH))
sides = [
    bus().wide("bus_tea", 0, 930, .55).words("夜半一杯", 780, 98, 118, CREAM, KAI).words("廿四味　落足料　慢火煎", 780, 206, 36, GOLD).words("合益涼茶", 1356, 98, 132, GOLD, KAI).words("HOP YIK HERBAL TEA", 1356, 206, 34, CREAM),
    bus((70, 10, 14)).wide("bus_drama", 0, 990, .12).box(960, 0, 1660, 260, (54, 6, 12)).words("恩仇三代　一夜清算", 1310, 34, 36, WHITE, edges=((4, (120, 0, 10)),), space=6).words("潮退之後", 1310, 128, 152, GOLD, edges=((5, (90, 20, 0)), (4, WHITE)), lean=.14, fade=(214, 120, 20))
        .box(960, 210, 1660, 260, RED).words("今晚十點半　海岸台　大結局", 1310, 234, 38, WHITE),
    bus().wide("bus_flat", 0, 1660, .62, .92).words("望海。", 830, 104, 128, WHITE, SERIF, space=16).words("泊月居　最後十二伙", 1370, 176, 34, WHITE, SERIF, space=6).words("相片經電腦修飾　景觀以現場為準", 1440, 240, 13, (190, 200, 214)),
    bus((255, 150, 20)).wide("bus_phone", 0, 1000, .5).words("傾到", 760, 84, 132, WHITE, edges=((8, RED),), tilt=4, tall=1.1).words("天光", 1016, 92, 132, YELLOW, edges=((8, RED),), tilt=-4, tall=1.1).words("凌晨任傾　唔使睇鐘", 880, 214, 46, RED, edges=((5, WHITE),))
        .star(1254, 126, 112, RED, 20, .86, WHITE).words("$88", 1250, 118, 96, YELLOW, tilt=6).words("月費", 1266, 186, 30, WHITE, tilt=6).box(1392, 0, 1660, 260, BLUE).words("夜話通", 1526, 100, 78, WHITE).words("電話　傳呼　留言", 1526, 186, 28, YELLOW),
    bus().wide("bus_cruise", 330, 1330, .82).words("有些路，要慢慢走。", 420, 96, 74, CREAM, KAI).words("海旁輪渡　末班十二點半", 420, 192, 34, (170, 196, 232), space=4),
    bus(YELLOW).wide("bus_noodle", 0, 960, .42).words("大大碗", 1090, 92, 116, RED, edges=((7, WHITE), (5, BLACK)), tilt=-3, tall=1.15).words("食極都仲有", 1100, 212, 54, WHITE, edges=((6, RED),)).star(1384, 130, 88, RED, 18, .84, WHITE).words("$18", 1382, 126, 80, YELLOW, tilt=8)
        .box(1480, 0, 1660, 260, LEAF).words("燈記", 1570, 70, 78, YELLOW).words("麵家", 1570, 152, 78, YELLOW).words("開到四點", 1570, 222, 34, WHITE),
    bus((244, 238, 214)).wide("bus_oil", 0, 960, .5).words("清風油", 900, 104, 158, LEAF, KAI, space=10).words("提神醒腦　居家旅行", 900, 214, 40, (70, 80, 60)).words("一滴見效", 1400, 96, 112, RED, KAI).words("暈浪　蚊叮　頭暈身㷫", 1400, 200, 40, LEAF),
    bus((20, 60, 200)).wide("bus_tutor", 0, 940, .10).words("三大名師", 1090, 84, 122, YELLOW, edges=((7, RED), (4, WHITE)), lean=.12).words("唔係講笑　係講書", 1090, 208, 56, WHITE, edges=((5, (10, 20, 90)),)).box(1400, 0, 1660, 260, (240, 20, 122))
        .words("明燈", 1530, 72, 88, WHITE).words("夜校", 1530, 160, 88, WHITE).words("中　英　數", 1530, 230, 34, YELLOW),
]
out = Image.new("RGB", (2048, 320 * len(sides)))
for i, b in enumerate(sides):
    a = np.asarray(b.im.resize((2048, 320), Image.LANCZOS)).astype(float); n = np.random.default_rng(i).random((5, 40)); n = np.asarray(Image.fromarray((n * 255).astype(np.uint8)).resize((2048, 320), Image.BICUBIC)) / 255.
    foot = np.clip((np.arange(320) - 230) / 90, 0, 1)[:, None] * n            # what the road throws up, worst along the lower edge
    out.paste(Image.fromarray((a * (.97 - .06 * n - .22 * foot)[..., None]).astype(np.uint8)), (0, i * 320))
out.save(A / "textures/bus_ads.jpg", quality=90)
