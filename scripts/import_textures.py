#!/usr/bin/python3
"""Convert downloaded ambientCG folders (GROUND: 2K-JPG, the others 1K-JPG) into the game's texture set.
usage: import_textures.py <download-dir> <out-dir> [ground]      ground: only that"""
import sys, pathlib
from PIL import Image
src, out = map(pathlib.Path, sys.argv[1:3])
# The ground is seen from close by. Colour in one file; the slope of the surface (red, green) and its height (blue) in another.
GROUND = {"asphalt": ("Asphalt031", (74, 72, 70)), "paving": ("PavingStones092", (118, 104, 99))}      # and the average colour to bring it to
def ground():
    import numpy as np
    for name, (a, tone) in GROUND.items():
        read = lambda k: np.asarray(Image.open(src / a / f"{a}_2K-JPG_{k}.jpg").convert("RGB")).astype(np.float32)
        c, n, h = read("Color"), read("NormalGL"), read("Displacement")[..., 0]
        lo, hi = np.percentile(h, (1, 99)); h = np.clip((h - lo) / (hi - lo), 0, 1) * 255
        Image.fromarray(np.clip(c * (np.array(tone) / c.mean((0, 1))), 0, 255).astype(np.uint8)).save(out / f"{name}.jpg", quality=88, subsampling=0)
        Image.fromarray(np.dstack([n[..., 0], n[..., 1], h]).astype(np.uint8)).save(out / f"{name}_n.jpg", quality=90, subsampling=0)
        print(name, c.shape)
ground()
if sys.argv[3:] == ["ground"]: sys.exit()
NAMES = {"concrete": "Concrete034",
         "plaster": "Plaster001", "shutter": "CorrugatedSteel005"}
out.mkdir(parents=True, exist_ok=True)
for name, a in NAMES.items():
    for kind, suffix in (("Color", ""),):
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
