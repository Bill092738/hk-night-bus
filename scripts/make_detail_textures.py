#!/usr/bin/python3
"""Lettering and plates of the small street furniture: one atlas, details.png, and where each cell is, details.json.
All names and numbers are fictional. usage: make_detail_textures.py <assets-dir>"""
import json, pathlib, sys
from PIL import Image, ImageDraw, ImageFont
A = pathlib.Path(sys.argv[1]); N = 1024
def font(pt): return ImageFont.truetype("/usr/share/fonts/opentype/noto/NotoSansCJK-Bold.ttc", pt, index=3)
im = Image.new("RGB", (N, N), (90, 90, 90)); d = ImageDraw.Draw(im); cells = {"size": N}
at = [4, 4, 0]          # next free place, and the height of this row


def cell(name, w, h, back):
    """Room for a new picture. Cells keep 4 px apart, or they bleed into each other far away."""
    if at[0] + w + 4 > N: at[:] = [4, at[1] + at[2] + 4, 0]
    x, y = at[0], at[1]; assert y + h + 4 <= N, "atlas full"
    d.rectangle([x - 2, y - 2, x + w + 1, y + h + 1], fill=back); cells[name] = [x, y, w, h]; at[0] += w + 4; at[2] = max(at[2], h); return x, y


x, y = cell("hydrant_no", 128, 104, (150, 18, 12)); d.text((x + 64, y + 34), "FH", font=font(46), fill=(236, 200, 40), anchor="mm"); d.text((x + 64, y + 78), "2817", font=font(38), fill=(236, 200, 40), anchor="mm")

im.save(A / "textures/details.png", optimize=True); (A / "textures/details.json").write_text(json.dumps(cells, indent=1) + "\n")
