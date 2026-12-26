#!/usr/bin/env python3
"""Draw the icon of the Mac app, a night bus on 52 x 52 pixels, and pack it. usage: make_icon.py packaging/macos/icon.icns [preview.png]"""
import io, struct, sys
from PIL import Image, ImageDraw

N = 52
im = Image.new("RGB", (N, N)); d = ImageDraw.Draw(im); box = d.rectangle
for y in range(N):      # sky glow over the wet road
    t = min(y / 38, 1)
    box((0, y, N, y), (int(14 + 40 * t), int(14 + 20 * t), int(30 + 8 * t)))
for x0, x1, top in ((0, 5, 12), (6, 10, 20), (41, 45, 16), (46, 51, 8)):      # houses with a few lit windows
    box((x0, top, x1, 40), (20, 18, 28))
    for y in range(top + 2, 38, 4):
        for x in range(x0 + 1, x1, 3):
            if (x * 7 + y * 5) % 4 == 0: box((x, y, x, y + 1), (214, 160, 84))
box((2, 15, 4, 31), (255, 70, 150)); box((3, 16, 3, 30), (70, 14, 44))          # neon
box((47, 12, 49, 28), (60, 220, 220)); box((48, 13, 48, 27), (10, 56, 60))
box((0, 41, N, N), (22, 20, 28))
for x, c in ((3, (120, 36, 76)), (48, (34, 100, 104)), (17, (190, 150, 90)), (34, (190, 150, 90))):      # and their light on the road
    for y in range(44, N, 2): box((x - 1, y, x + 1, y), c)
red, dark, glass, warm = (190, 34, 32), (116, 18, 22), (28, 34, 44), (246, 214, 150)
box((13, 7, 38, 43), red); box((13, 7, 38, 7), (226, 80, 66)); box((13, 42, 38, 43), dark)
box((15, 10, 36, 19), warm); box((15, 10, 36, 10), glass); box((25, 10, 26, 19), dark)       # upper deck, lit
for x in (18, 22, 29, 33): box((x, 15, x + 1, 19), (74, 52, 48)); box((x, 14, x + 1, 14), (92, 66, 58))
box((16, 21, 35, 27), (12, 12, 12))                                                             # blind: N28
for x, rows in ((18, ("10001", "11001", "10101", "10011", "10001")), (25, ("111", "001", "111", "100", "111")), (30, ("111", "101", "111", "101", "111"))):
    for y, row in enumerate(rows):
        for i, c in enumerate(row):
            if c == "1": d.point((x + i, 22 + y), (255, 196, 60))
box((15, 29, 36, 37), glass); box((15, 29, 36, 30), (120, 104, 78)); box((25, 29, 26, 37), dark)
box((15, 39, 18, 40), (255, 246, 210)); box((33, 39, 36, 40), (255, 246, 210)); box((22, 39, 29, 40), (230, 220, 180))
box((14, 44, 18, 45), (8, 8, 10)); box((33, 44, 37, 45), (8, 8, 10))
box((11, 27, 12, 31), (16, 16, 18)); box((39, 27, 40, 31), (16, 16, 18))
for x, y in ((8, 6), (21, 3), (42, 5), (9, 26), (43, 33), (30, 2), (7, 37), (40, 21), (11, 14)): box((x, y, x, y + 2), (92, 100, 128))

# Apple's grid: a rounded square of 824 in 1024.
big = Image.new("RGBA", (1024, 1024)); mask = Image.new("L", (4096, 4096))
ImageDraw.Draw(mask).rounded_rectangle((400, 400, 3695, 3695), 740, fill=255)
big.paste(im.resize((N * 16, N * 16), Image.NEAREST), (96, 96)); big.putalpha(mask.resize((1024, 1024), Image.LANCZOS))
chunks = b""
for kind, size in ((b"ic07", 128), (b"ic08", 256), (b"ic09", 512), (b"ic10", 1024), (b"ic11", 32), (b"ic12", 64), (b"ic13", 256), (b"ic14", 512)):
    f = io.BytesIO(); big.resize((size, size), Image.LANCZOS).save(f, "PNG", optimize=True)
    chunks += kind + struct.pack(">I", len(f.getvalue()) + 8) + f.getvalue()
open(sys.argv[1], "wb").write(b"icns" + struct.pack(">I", len(chunks) + 8) + chunks)
if len(sys.argv) > 2: big.save(sys.argv[2])
