"""People: the cast, and posing them. Shared by import_people.py and build_shops.py; the game does the same sums in People.cs.
A person is a mesh in its rest pose (who_ID.glb) with at most four bones per vertex. A pose gives every bone's absolute
rotation, so one pose fits the whole cast: bones keep their own lengths."""
import json, pathlib
import numpy as np

# Avatars from the Microsoft Rocketbox library (MIT), see THIRD_PARTY.md.
CAST = {"bm01": "Business_Male_01", "bm02": "Business_Male_02", "bm06": "Business_Male_06", "bf03": "Business_Female_03", "fa03": "Female_Adult_03",
        "fa05": "Female_Adult_05", "fa12": "Female_Adult_12", "ma02": "Male_Adult_02", "ma03": "Male_Adult_03", "ma07": "Male_Adult_07",
        "ma09": "Male_Adult_09", "ma10": "Male_Adult_10", "chef": "Chef_Female_01"}


def matrix(q):
    x, y, z, w = q
    return np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)], [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                     [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])


def place(rig, frame):
    """Bone rotations relative to rest, and bone positions with the pelvis at the origin."""
    names = list(rig); R, P = {}, {}
    for b in names:
        parent, pos, q = rig[b]; pos = np.array(pos)
        if parent is None: R[b] = matrix(frame["bones"][b]) @ matrix(q).T; P[b] = np.zeros(3); continue
        R[b] = matrix(frame["bones"][b]) @ matrix(q).T if b in frame["bones"] else R[parent]
        P[b] = P[parent] + R[parent] @ (pos - np.array(rig[parent][1]))
    return names, R, P


def skin(parts, rig, frame, seated=False):
    """parts: as from load(). Returns [(material, v, n, uv, triangles)] and where each bone ended up."""
    names, R, P = place(rig, frame)
    rest = np.array([rig[b][1] for b in names]); r = np.array([R[b] for b in names]); p = np.array([P[b] for b in names])
    out, low = [], []
    under = [names.index(b) for b in ("Pelvis", "L Thigh", "R Thigh")]
    for material, m, tris in parts:
        v, n = np.zeros_like(m["v"]), np.zeros_like(m["n"])
        for k in range(4):
            j, w = m["joints"][:, k], m["weights"][:, k:k + 1]
            v += w * (np.einsum("nab,nb->na", r[j], m["v"] - rest[j]) + p[j]); n += w * np.einsum("nab,nb->na", r[j], m["n"])
        # Standing people rest on their lowest point, seated ones on the underside of hips and thighs.
        low.append(v[np.isin(m["joints"][:, 0], under), 1] if seated else v[:, 1])
        out.append((material, v, n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9), m["uv"], tris))
    low = np.sort(np.concatenate(low)); y = low[len(low) // 50 if seated else 0]
    for o in out: o[1][:, 1] -= y
    return out, {b: p[i] - (0, y, 0) for i, b in enumerate(names)}


def load(assets, who):
    """Read who_ID.glb without Blender: triangles with material, uv and bones."""
    import struct
    d = (pathlib.Path(assets) / f"people/who_{who}.glb").read_bytes(); n = struct.unpack("<I", d[12:16])[0]
    g = json.loads(d[20:20 + n]); blob = d[28 + n:]
    def get(i):
        a = g["accessors"][i]; view = g["bufferViews"][a["bufferView"]]; t = {5126: "<f4", 5123: "<u2", 5121: "u1"}[a["componentType"]]
        c = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4}[a["type"]]
        x = np.frombuffer(blob, t, a["count"] * c, view.get("byteOffset", 0) + a.get("byteOffset", 0)); return x.reshape(-1, c) if c > 1 else x
    out = []
    for q in g["meshes"][0]["primitives"]:
        a = q["attributes"]
        out.append((g["materials"][q["material"]]["name"], dict(v=get(a["POSITION"]).astype(float), n=get(a["NORMAL"]).astype(float), uv=get(a["TEXCOORD_0"]),
                    joints=get(a["JOINTS_0"]).astype(int), weights=get(a["WEIGHTS_0"]).astype(float)), get(q["indices"]).reshape(-1, 3)))
    return out
