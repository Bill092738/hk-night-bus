#!/usr/bin/python3
"""Download the CC0 street props (glTF, 1k textures) used by blender/import_props.py.
usage: fetch_polyhaven.py <download-dir>"""
import json, pathlib, sys, urllib.request
from concurrent.futures import ThreadPoolExecutor
PROPS = ["metal_trash_can", "plastic_crate_02", "plastic_monobloc_chair_01", "trashbag", "utility_box_02", "hand_truck", "cardboard_box_01"]
out = pathlib.Path(sys.argv[1]).resolve()

def get(url): return urllib.request.urlopen(urllib.request.Request(url, headers={"User-Agent": "asset-fetch/1.0"}), timeout=60).read()

def fetch(name):
    g = json.loads(get(f"https://api.polyhaven.com/files/{name}"))["gltf"]["1k"]["gltf"]
    d = out / name; d.mkdir(parents=True, exist_ok=True)
    (d / "model.gltf").write_bytes(get(g["url"]))
    for rel, f in g["include"].items():
        p = (d / rel).resolve()
        if d not in p.parents: raise ValueError(f"unsafe path {rel}")
        p.parent.mkdir(parents=True, exist_ok=True); p.write_bytes(get(f["url"]))
    return name
with ThreadPoolExecutor(4) as ex:
    for n in ex.map(fetch, PROPS): print("fetched", n)
