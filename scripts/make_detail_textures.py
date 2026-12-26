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

im.save(A / "textures/details.png", optimize=True)
(A / "textures/details.json").write_text(json.dumps(cells, indent=1) + "\n")
print(f"details.png: {len(cells) - 1} cells, used down to y={at[1] + at[2]}")
