#!/usr/bin/python3
"""Inside of a taxi: seat covers (art/pictures, tiled by mirroring) and one sheet of everything written or lit.
The driver, the operator and all numbers are invented. Fares are those of about 2005. usage: make_taxi_textures.py <assets-dir>"""
import json, pathlib, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont
A = pathlib.Path(sys.argv[1]) / "textures"; P = pathlib.Path(__file__).resolve().parent.parent / "art/pictures"
SANS = "/usr/share/fonts/opentype/noto/NotoSansCJK-Bold.ttc"
def font(pt): return ImageFont.truetype(SANS, pt, index=3)
rnd = np.random.default_rng(5)


def even(name, box, size, mean, keep=.35):
    """Part of a picture without the light it was drawn in: the game brings its own."""
    im = Image.open(P / f"{name}.jpg").convert("RGB").crop(box).resize(size, Image.LANCZOS); a = np.asarray(im).astype(float) / 255
    low = np.asarray(im.filter(ImageFilter.GaussianBlur(size[0] / 7))).astype(float).mean(2, keepdims=True) / 255
    a = (a * (low.mean() / np.maximum(low, .02)) ** (1 - keep)) ** 2.2; a *= mean / a.mean(); return np.clip(a, 0, 1) ** (1 / 2.2)


def tile(name, box, half, mean):
    a = even(name, box, half, mean); a = np.concatenate([a, a[:, ::-1]], 1); a = np.concatenate([a, a[::-1]], 0)
    Image.fromarray((a * 255).astype(np.uint8)).save(A / f"cab_{name[5:]}.jpg", quality=90)


tile("taxi_vinyl", (110, 90, 930, 580), (512, 512), .065)
tile("taxi_beads", (120, 40, 920, 620), (512, 512), .095)

N = 1024; im = Image.new("RGB", (N, N), (40, 40, 42)); d = ImageDraw.Draw(im); CELLS = {}
def cell(name, x, y, w, h, fill):
    CELLS[name] = [(x + 2) / N, (y + 2) / N, (x + w - 2) / N, (y + h - 2) / N]; d.rectangle([x, y, x + w - 1, y + h - 1], fill=fill); return x + w / 2, y + h / 2
def say(s, x, y, pt, c, anchor="mm"): d.text((x, y), s, font=font(pt), fill=c, anchor=anchor)
def seven(s, x, y, h, c, off):
    """Digits of seven bars, the way a meter shows them."""
    w, t = h * .52, max(3, round(h * .12)); at = x
    for ch in s:
        if ch == ".": d.ellipse([at - t * .4, y + h - t, at + t * .8, y + h + t * .2], fill=c); at += t * 1.6; continue
        on = {"0": "abcdef", "1": "bc", "2": "abged", "3": "abgcd", "4": "fgbc", "5": "afgcd", "6": "afgedc", "7": "abc", "8": "abcdefg", "9": "abcdfg", " ": ""}[ch]
        for k, q in dict(a=(at + t, y, at + w - t, y + t), g=(at + t, y + h / 2 - t / 2, at + w - t, y + h / 2 + t / 2), d=(at + t, y + h - t, at + w - t, y + h), f=(at, y + t, at + t, y + h / 2 - 1), b=(at + w - t, y + t, at + w, y + h / 2 - 1), e=(at, y + h / 2 + 1, at + t, y + h - t), c=(at + w - t, y + h / 2 + 1, at + w, y + h - t)).items(): d.rectangle(q, fill=c if k in on else off)
        at += w + t * 1.7
    return at
def grain(x, y, w, h, colour, much=.10, step=3):
    n = rnd.random((h // step + 1, w // step + 1)); n = np.asarray(Image.fromarray((n * 255).astype(np.uint8)).resize((w, h), Image.BICUBIC)).astype(float) / 255 - .5
    im.paste(Image.fromarray(np.clip(np.array(colour) * (1 + n[..., None] * 2 * much), 0, 255).astype(np.uint8)), (x, y))

INK, PAPER, RED = (24, 24, 28), (226, 222, 208), (176, 26, 22)
# --- what covers doors, ceiling and floor
cell("card", 0, 0, 384, 256, (0, 0, 0)); grain(0, 0, 384, 256, (84, 92, 104))
d = ImageDraw.Draw(im); d.rectangle([0, 176, 383, 255], fill=(34, 35, 39)); d.rectangle([0, 170, 383, 176], fill=(128, 130, 130)); d.line([0, 52, 383, 52], fill=(56, 62, 72), width=3); [d.line([x, 60, x, 164], fill=(66, 73, 84), width=2) for x in range(24, 384, 28)]
cell("liner", 384, 0, 256, 256, (0, 0, 0)); grain(384, 0, 256, 256, (176, 168, 146), .03, 8); d = ImageDraw.Draw(im)
[d.point((384 + x, y), fill=(120, 113, 96)) for x in range(4, 256, 5) for y in range(4, 256, 5)]; [d.line([384 + x, 0, 384 + x, 255], fill=(142, 134, 114), width=2) for x in (64, 128, 192)]
cell("mat", 640, 0, 256, 256, (0, 0, 0)); a = even("taxi_mat", (130, 70, 860, 470), (256, 256), .022); im.paste(Image.fromarray((a * 255).astype(np.uint8)), (640, 0))
cell("tissue", 0, 256, 256, 128, (0, 0, 0)); a = even("taxi_tissue", (120, 500, 905, 830), (256, 128), .40, .8); im.paste(Image.fromarray((a * 255).astype(np.uint8)), (0, 256)); d = ImageDraw.Draw(im)
# --- the dashboard
x, y = cell("vent", 256, 256, 128, 64, (30, 30, 32)); [d.rectangle([264, 264 + i * 11, 375, 268 + i * 11], fill=(9, 9, 10)) for i in range(5)]
x, y = cell("tray", 256, 320, 128, 64, (40, 40, 42)); d.rounded_rectangle([262, 330, 377, 374], 5, fill=(30, 30, 32), outline=(66, 66, 68), width=2); d.rectangle([304, 336, 336, 342], fill=(120, 120, 122))
x, y = cell("glove", 384, 256, 256, 128, (38, 38, 40)); d.rounded_rectangle([392, 264, 631, 375], 10, fill=(33, 33, 35), outline=(20, 20, 21), width=3); d.rounded_rectangle([492, 272, 532, 288], 5, fill=(118, 118, 120))
x, y = cell("dials", 640, 256, 384, 128, (6, 6, 7))
for cx, r, turn in ((740, 54, 135), (884, 54, 150), (984, 30, 215)):
    for i in range(11): t = np.radians(135 + 27 * i); d.line([cx + np.cos(t) * r, 324 + np.sin(t) * r, cx + np.cos(t) * r * .84, 324 + np.sin(t) * r * .84], fill=(170, 210, 170), width=3)
    t = np.radians(turn); d.line([cx, 324, cx + np.cos(t) * r * .74, 324 + np.sin(t) * r * .74], fill=(230, 80, 30), width=4)
say("km/h", 740, 352, 13, (150, 190, 150)); [d.ellipse([806, 270 + i * 24, 818, 282 + i * 24], fill=c) for i, c in enumerate(((60, 20, 14), (30, 150, 60), (200, 130, 20), (26, 40, 90)))]
x, y = cell("radio", 640, 384, 384, 128, (14, 14, 15)); d.rectangle([748, 402, 916, 456], fill=(30, 62, 34)); say("FM 101.8", 832, 428, 34, (130, 240, 140)); [d.ellipse([cx - 32, 408, cx + 32, 472], fill=(36, 36, 38), outline=(70, 70, 72), width=3) for cx in (694, 970)]; [d.rounded_rectangle([752 + i * 34, 470, 778 + i * 34, 490], 3, fill=(52, 52, 54)) for i in range(5)]; say("AM  FM  TAPE", 832, 501, 12, (120, 120, 120))
x, y = cell("meter", 0, 384, 320, 128, (12, 12, 13)); d.rectangle([12, 396, 214, 470], fill=(22, 4, 4)); seven("15.0", 30, 404, 58, (255, 44, 22), (44, 8, 6)); d.rectangle([224, 396, 308, 440], fill=(22, 4, 4)); seven("0.0", 236, 402, 32, (255, 44, 22), (44, 8, 6))
say("車費 FARE HK$", 113, 488, 20, (190, 186, 172)); say("附加 EXTRAS", 266, 456, 13, (190, 186, 172)); [d.rounded_rectangle([226 + i * 28, 474, 248 + i * 28, 500], 4, fill=c) for i, c in enumerate(((150, 30, 24), (190, 150, 30), (40, 110, 60)))]
x, y = cell("phone", 320, 384, 96, 192, (24, 25, 30)); d.rounded_rectangle([332, 400, 403, 464], 5, fill=(70, 120, 60)); say("23:41", 367, 428, 24, (12, 24, 12)); [d.rounded_rectangle([334 + c * 25, 478 + r * 22, 352 + c * 25, 494 + r * 22], 4, fill=(96, 116, 96)) for r in range(4) for c in range(3)]
x, y = cell("plate", 416, 384, 224, 128, PAPER); d.rectangle([416, 384, 639, 408], fill=RED); say("的士司機證", 528, 395, 18, (244, 240, 230)); d.rectangle([428, 416, 494, 500], fill=(150, 170, 186)); d.ellipse([446, 426, 477, 462], fill=(110, 92, 78)); d.pieslice([434, 460, 489, 540], 180, 360, fill=(70, 74, 84)); d.rectangle([428, 501, 494, 511], fill=PAPER)
say("陳大海", 566, 432, 28, INK); say("CHAN TAI HOI", 566, 456, 13, INK); say("HP 0281", 566, 482, 24, INK); say("TAXI DRIVER", 566, 501, 11, RED)
# --- to read
x, y = cell("fares", 0, 576, 480, 320, PAPER); d.rectangle([0, 576, 479, 632], fill=RED); say("的士收費表", 150, 604, 38, (244, 240, 230)); say("TAXI FARE TABLE", 364, 604, 20, (244, 240, 230))
for i, (zh, en, p) in enumerate((("首二公里", "First 2 km", "$15.0"), ("其後每二百米", "Every 200 m", "$1.4"), ("每件行李", "Each piece of baggage", "$5.0"), ("每隻鳥或動物", "Each bird or animal", "$5.0"), ("電召", "Hiring by telephone", "$5.0"))):
    yy = 660 + i * 49; say(zh, 20, yy - 8, 26, INK, "lm"); say(en, 20, yy + 14, 14, (90, 88, 84), "lm"); say(p, 460, yy, 32, RED, "rm"); d.line([16, yy + 25, 463, yy + 25], fill=(180, 176, 164), width=1)
x, y = cell("belt", 480, 576, 400, 160, (20, 74, 140)); say("請扣好安全帶", 680, 632, 58, (240, 238, 228)); say("PLEASE FASTEN YOUR SEAT BELT", 680, 694, 22, (240, 238, 228))
x, y = cell("thanks", 480, 736, 400, 160, (232, 190, 40)); say("多謝乘搭　小心落車", 680, 794, 40, INK); say("THANK YOU  MIND THE TRAFFIC", 680, 852, 22, INK)
x, y = cell("smoke", 880, 576, 144, 144, (232, 232, 226)); d.rectangle([906, 640, 992, 654], fill=(40, 40, 42)); d.ellipse([892, 588, 1012, 708], outline=(196, 30, 26), width=13); d.line([912, 608, 992, 688], fill=(196, 30, 26), width=12)
x, y = cell("flag", 480, 896, 256, 128, (190, 22, 18)); say("的士", 608, 940, 58, (255, 246, 226)); say("FOR HIRE", 608, 994, 34, (255, 246, 226))
im.save(A / "cab_taxi.jpg", quality=92); (A / "cab_taxi.json").write_text(json.dumps(CELLS, indent=1) + "\n"); print("cab_taxi", len(CELLS), "cells")
