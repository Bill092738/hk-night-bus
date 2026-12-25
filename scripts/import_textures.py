#!/usr/bin/python3
"""Convert downloaded ambientCG 1K-JPG folders into the game's texture set.
usage: import_textures.py <download-dir> <out-dir>"""
import sys, pathlib
from PIL import Image
src, out = map(pathlib.Path, sys.argv[1:3])
NAMES = {"asphalt": "Asphalt025C", "concrete": "Concrete034",
         "plaster": "Plaster001", "shutter": "CorrugatedSteel005"}
out.mkdir(parents=True, exist_ok=True)
for name, a in NAMES.items():
    for kind, suffix in (("Color", ""), ("NormalGL", "_n")):
        if kind == "NormalGL" and name != "asphalt":
            continue
        im = Image.open(src / a / f"{a}_1K-JPG_{kind}.jpg").convert("RGB").resize((1024, 1024))
        im.save(out / f"{name}{suffix}.jpg", quality=88)
        print(name + suffix, im.resize((1, 1)).getpixel((0, 0)))

# Small ceramic mosaic, the usual facing of old tenement blocks: drawn here because no CC0 photo set matched.
import numpy as np
rng, n = np.random.default_rng(7), 32
tone = np.repeat(np.repeat(rng.normal(0.84, 0.045, (n, n)), 32, 0), 32, 1)
y, x = np.mgrid[0:1024, 0:1024] % 32
tone = np.where((x < 3) | (y < 3), 0.52, tone) * np.where((x == 3) | (y == 3), 1.06, 1)
streak = np.asarray(Image.fromarray((rng.random((4, 40)) * 255).astype(np.uint8)).resize((1024, 1024), Image.BICUBIC)) / 255
tone *= 0.80 + 0.2 * streak
Image.fromarray((np.clip(tone, 0, 1)[..., None] * [255, 253, 246]).astype(np.uint8)).save(out / "tiles.jpg", quality=88)
