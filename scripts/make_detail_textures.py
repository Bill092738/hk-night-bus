#!/usr/bin/python3
"""Lettering and plates of the small street furniture: one atlas, details.png, and where each cell is, details.json.
All names and numbers are fictional. usage: make_detail_textures.py <assets-dir>"""
import json, math, pathlib, random, sys
from PIL import Image, ImageDraw, ImageFont

A = pathlib.Path(sys.argv[1])
N = 1024


def font(pt, index=3):
    return ImageFont.truetype("/usr/share/fonts/opentype/noto/NotoSansCJK-Bold.ttc", pt, index=index)


im = Image.new("RGB", (N, N), (90, 90, 90))
d = ImageDraw.Draw(im)
cells = {"size": N}
at = [4, 4, 0]          # next free place, and the height of this row


def cell(name, w, h, back):
    """Room for a new picture. Cells keep 4 px apart, or they bleed into each other far away."""
    if at[0] + w + 4 > N:
        at[:] = [4, at[1] + at[2] + 4, 0]
    x, y = at[0], at[1]
    assert y + h + 4 <= N, "atlas full"
    d.rectangle([x - 2, y - 2, x + w + 1, y + h + 1], fill=back)
    cells[name] = [x, y, w, h]
    at[0] += w + 4
    at[2] = max(at[2], h)
    return x, y


# Hydrant plates (red fresh water, yellow seawater)
x, y = cell("hydrant_no", 128, 104, (150, 18, 12))
d.text((x + 64, y + 34), "FH", font=font(46), fill=(236, 200, 40), anchor="mm")
d.text((x + 64, y + 78), "2817", font=font(38), fill=(236, 200, 40), anchor="mm")

x, y = cell("hydrant_no_y", 128, 104, (206, 158, 24))
d.text((x + 64, y + 34), "FH", font=font(46), fill=(168, 20, 16), anchor="mm")
d.text((x + 64, y + 78), "2804", font=font(38), fill=(168, 20, 16), anchor="mm")

# Post box collection-times plate (no swallow logo, no royal cipher)
x, y = cell("postbox_plate", 112, 148, (230, 228, 218))
d.rectangle([x + 4, y + 4, x + 107, y + 143], outline=(24, 24, 26), width=3)
d.rectangle([x + 4, y + 4, x + 107, y + 40], fill=(16, 86, 48))
d.text((x + 56, y + 22), "截郵時間", font=font(18), fill=(242, 240, 232), anchor="mm")
d.text((x + 56, y + 54), "COLLECTION", font=font(13), fill=(24, 24, 26), anchor="mm")
d.text((x + 56, y + 78), "一至六 MON-SAT", font=font(12), fill=(24, 24, 26), anchor="mm")
d.text((x + 56, y + 98), "10:00  17:30", font=font(15), fill=(16, 86, 48), anchor="mm")
d.line([(x + 14, y + 114), (x + 98, y + 114)], fill=(120, 120, 118), width=1)
d.text((x + 56, y + 129), "日 SUN  休", font=font(13), fill=(132, 32, 28), anchor="mm")

# Hand-painted green minibus stop sign (fictional route 88M)
x, y = cell("minibus_sign", 256, 192, (224, 222, 208))
d.rectangle([x + 4, y + 4, x + 251, y + 187], outline=(20, 74, 42), width=6)
d.rectangle([x + 4, y + 4, x + 251, y + 54], fill=(22, 92, 52))
d.text((x + 128, y + 29), "專線小巴  GMB", font=font(26), fill=(240, 238, 226), anchor="mm")
d.text((x + 128, y + 96), "88M", font=font(64), fill=(20, 86, 46), anchor="mm")
d.text((x + 128, y + 146), "海旁碼頭", font=font(30), fill=(26, 26, 28), anchor="mm")
d.text((x + 128, y + 174), "HOI PONG PIER", font=font(17), fill=(44, 44, 46), anchor="mm")
rng = random.Random(2005)
for _ in range(70):
    rx, ry = rng.randint(x + 2, x + 252), rng.randint(y + 2, y + 188)
    rr = rng.randint(1, 2)
    if rx < x + 12 or rx > x + 244 or ry > y + 183 or ry < y + 12:
        d.ellipse([rx - rr, ry - rr, rx + rr, ry + rr], fill=(124, 88, 56))

# Official HK taxi stand sign: traffic green with white border and lettering
x, y = cell("taxi_stand", 256, 160, (12, 114, 72))
d.rounded_rectangle([x + 6, y + 6, x + 249, y + 153], radius=12, outline=(242, 242, 238), width=5)
# Simple taxi silhouette icon at top centre
cx, cy = x + 128, y + 36
d.polygon([(cx - 34, cy + 8), (cx - 26, cy - 8), (cx + 24, cy - 8), (cx + 34, cy + 8)], fill=(242, 242, 238))
d.rectangle([cx - 46, cy + 6, cx + 46, cy + 20], fill=(242, 242, 238))
d.rectangle([cx - 10, cy - 16, cx + 10, cy - 8], fill=(242, 242, 238))
d.ellipse([cx - 34, cy + 14, cx - 18, cy + 30], fill=(12, 114, 72), outline=(242, 242, 238), width=3)
d.ellipse([cx + 18, cy + 14, cx + 34, cy + 30], fill=(12, 114, 72), outline=(242, 242, 238), width=3)
d.text((x + 128, y + 83), "TAXI STAND", font=font(29), fill=(244, 244, 240), anchor="mm")
d.text((x + 128, y + 120), "的士站", font=font(34), fill=(244, 244, 240), anchor="mm")

# Telephone booth top lightbox (lit; fictional operator wording only)
x, y = cell("phone_top", 256, 96, (238, 240, 232))
d.rectangle([x + 0, y + 0, x + 255, y + 26], fill=(20, 62, 116))
d.text((x + 128, y + 13), "海旁電訊", font=font(15), fill=(238, 240, 232), anchor="mm")
d.text((x + 128, y + 52), "電 話", font=font(34), fill=(20, 62, 116), anchor="mm")
d.text((x + 128, y + 81), "Telephone", font=font(20), fill=(28, 34, 46), anchor="mm")

x, y = cell("phone_inst", 112, 112, (226, 224, 214))
d.rectangle([x + 3, y + 3, x + 108, y + 108], outline=(30, 56, 96), width=3)
d.text((x + 56, y + 28), "投幣電話", font=font(18), fill=(24, 44, 76), anchor="mm")
d.text((x + 56, y + 56), "$1 / 5 MIN", font=font(16), fill=(150, 32, 26), anchor="mm")
d.text((x + 56, y + 84), "只收硬幣", font=font(15), fill=(36, 36, 38), anchor="mm")

# Traffic signs (British/HK Transport Department system)
RED = (188, 24, 24)
BLUE = (18, 62, 146)
WHITE = (242, 242, 238)
BLACK = (22, 22, 24)

# No entry (red disc, horizontal white bar)
x, y = cell("sign_no_entry", 192, 192, RED)
d.ellipse([x + 4, y + 4, x + 187, y + 187], fill=RED)
d.rectangle([x + 28, y + 76, x + 163, y + 115], fill=WHITE)

# No stopping (blue disc, red ring, red X)
x, y = cell("sign_no_stop", 192, 192, RED)
d.ellipse([x + 4, y + 4, x + 187, y + 187], fill=RED)
d.ellipse([x + 24, y + 24, x + 167, y + 167], fill=BLUE)
d.line([(x + 38, y + 38), (x + 153, y + 153)], fill=RED, width=20)
d.line([(x + 153, y + 38), (x + 38, y + 153)], fill=RED, width=20)

# Turn left mandatory (blue disc, white left arrow)
x, y = cell("sign_turn_left", 192, 192, BLUE)
d.ellipse([x + 4, y + 4, x + 187, y + 187], fill=BLUE, outline=WHITE, width=6)
d.rectangle([x + 98, y + 84, x + 118, y + 152], fill=WHITE)
d.rectangle([x + 62, y + 66, x + 118, y + 86], fill=WHITE)
d.polygon([(x + 32, y + 76), (x + 76, y + 44), (x + 76, y + 108)], fill=WHITE)

# Pedestrian crossing ahead (white triangle, thick red border, zebra + walking figure)
x, y = cell("sign_crossing", 192, 192, WHITE)
tri_outer = [(x + 96, y + 8), (x + 184, y + 182), (x + 8, y + 182)]
tri_inner = [(x + 96, y + 42), (x + 156, y + 164), (x + 36, y + 164)]
d.polygon(tri_outer, fill=RED)
d.polygon(tri_inner, fill=WHITE)
# Zebra bars at bottom of inner triangle
for bx in range(x + 54, x + 140, 20):
    d.rectangle([bx, y + 146, bx + 11, y + 160], fill=BLACK)
# Simple walking pedestrian figure
d.ellipse([x + 88, y + 80, x + 104, y + 96], fill=BLACK)
d.line([(x + 96, y + 96), (x + 96, y + 124)], fill=BLACK, width=9)
d.line([(x + 96, y + 104), (x + 78, y + 118)], fill=BLACK, width=7)
d.line([(x + 96, y + 104), (x + 114, y + 118)], fill=BLACK, width=7)
d.line([(x + 96, y + 122), (x + 80, y + 144)], fill=BLACK, width=7)
d.line([(x + 96, y + 122), (x + 112, y + 144)], fill=BLACK, width=7)

# One-way road (blue rectangle, white inset border, upward arrow + bilingual text)
x, y = cell("sign_oneway", 160, 216, BLUE)
d.rounded_rectangle([x + 5, y + 5, x + 154, y + 210], radius=10, outline=WHITE, width=5)
d.polygon([(x + 80, y + 22), (x + 122, y + 76), (x + 96, y + 76), (x + 96, y + 140), (x + 64, y + 140), (x + 64, y + 76), (x + 38, y + 76)], fill=WHITE)
d.text((x + 80, y + 162), "ONE WAY", font=font(24), fill=WHITE, anchor="mm")
d.text((x + 80, y + 190), "單程路", font=font(28), fill=WHITE, anchor="mm")

# Wall-side notices, handwritten menu board, and layered old posters (fictional, no phone numbers)
x, y = cell("menu_board", 160, 208, (26, 48, 36))
d.rectangle([x + 4, y + 4, x + 155, y + 203], outline=(188, 174, 128), width=4)
d.text((x + 80, y + 28), "今日價目", font=font(24), fill=(238, 224, 172), anchor="mm")
d.line([(x + 16, y + 46), (x + 144, y + 46)], fill=(198, 188, 148), width=2)
for idx, (item, price) in enumerate([("魚蛋", "$6"), ("燒賣", "$6"), ("牛雜", "$12"), ("碗仔翅", "$10"), ("豆漿", "$5")]):
    yy = y + 68 + idx * 27
    d.text((x + 22, yy), item, font=font(18), fill=(236, 232, 214), anchor="lm")
    d.text((x + 138, yy), price, font=font(18), fill=(240, 206, 112), anchor="rm")

x, y = cell("notice_rent", 144, 160, (232, 224, 204))
d.rectangle([x + 4, y + 4, x + 139, y + 155], outline=(172, 28, 24), width=5)
d.rectangle([x + 4, y + 4, x + 139, y + 52], fill=(172, 28, 24))
d.text((x + 72, y + 28), "招 租", font=font(30), fill=(242, 238, 226), anchor="mm")
d.text((x + 72, y + 76), "吉舖招租", font=font(22), fill=(26, 26, 28), anchor="mm")
d.text((x + 72, y + 108), "TO LET", font=font(20), fill=(160, 28, 24), anchor="mm")
d.text((x + 72, y + 136), "面議・樓上查詢", font=font(15), fill=(48, 48, 50), anchor="mm")

x, y = cell("poster_a", 144, 192, (214, 196, 160))
d.rectangle([x + 4, y + 4, x + 139, y + 187], outline=(42, 32, 28), width=3)
d.rectangle([x + 10, y + 10, x + 133, y + 66], fill=(148, 44, 34))
d.text((x + 72, y + 38), "夜半歌聲", font=font(24), fill=(242, 226, 178), anchor="mm")
d.text((x + 72, y + 96), "週末特別場", font=font(18), fill=(36, 32, 28), anchor="mm")
d.text((x + 72, y + 128), "海旁戲院", font=font(20), fill=(128, 36, 30), anchor="mm")
d.text((x + 72, y + 160), "晚八時開場", font=font(15), fill=(52, 48, 42), anchor="mm")

x, y = cell("poster_b", 128, 176, (192, 206, 212))
d.rectangle([x + 4, y + 4, x + 123, y + 171], outline=(28, 54, 86), width=3)
d.text((x + 64, y + 34), "平價搬運", font=font(22), fill=(28, 54, 86), anchor="mm")
d.line([(x + 14, y + 56), (x + 114, y + 56)], fill=(156, 48, 36), width=3)
d.text((x + 64, y + 86), "代客裝修", font=font(18), fill=(34, 34, 38), anchor="mm")
d.text((x + 64, y + 116), "油漆水電", font=font(18), fill=(34, 34, 38), anchor="mm")
d.text((x + 64, y + 150), "街坊優惠", font=font(16), fill=(148, 42, 32), anchor="mm")

# Terminus regulator's hut timetable board (fictional routes and night frequencies)
x, y = cell("timetable", 192, 224, (234, 232, 222))
d.rectangle([x + 4, y + 4, x + 187, y + 219], outline=(16, 78, 60), width=5)
d.rectangle([x + 4, y + 4, x + 187, y + 50], fill=(16, 78, 60))
d.text((x + 96, y + 22), "班次時間表", font=font(22), fill=(242, 240, 232), anchor="mm")
d.text((x + 96, y + 41), "TIMETABLE", font=font(12), fill=(224, 224, 214), anchor="mm")
for idx, (rt, freq) in enumerate([("N28  渡輪碼頭", "00:10-05:10  20分"), ("N14  舊墟", "00:15-04:45  30分"), ("N5   海旁道", "00:20-04:50  25分"), ("N9   石井里", "00:30-04:30  30分")]):
    yy = y + 76 + idx * 34
    d.text((x + 14, yy), rt, font=font(15), fill=(24, 28, 34), anchor="lm")
    d.text((x + 178, yy + 14), freq, font=font(11), fill=(16, 78, 60), anchor="rm")
    d.line([(x + 12, yy + 22), (x + 180, yy + 22)], fill=(192, 192, 184), width=1)

im.save(A / "textures/details.png", optimize=True)
(A / "textures/details.json").write_text(json.dumps(cells, indent=1) + "\n")
print(f"details.png: {len(cells) - 1} cells, used down to y={at[1] + at[2]}")
