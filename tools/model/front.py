"""The front of a device as pictures of numbers, 0.15 mm apart: how high it is, which way it faces, and what is painted there."""
import struct, json, os, glob
import numpy as np
from PIL import Image
STEP = .00015
def meshes(path):
    f = open(path, "rb")
    for _ in range(struct.unpack("<i", f.read(4))[0]):
        name = f.read(struct.unpack("<i", f.read(4))[0]).decode(); pivot = np.array(struct.unpack("<3f", f.read(12))); nv, ni = struct.unpack("<2i", f.read(8))
        vb = np.frombuffer(f.read(nv*32), "<f4").reshape(-1, 8).astype(float).copy(); vb[:, :3] += pivot; yield name, vb, np.frombuffer(f.read(ni*2), "<u2").reshape(-1, 3)
class Front:
    def __init__(self, folder):
        self.screen = json.load(open(os.path.join(folder, "layout.json")))["screen"]; paint = np.asarray(Image.open(glob.glob(os.path.join(folder, "T_*_Finish.png"))[0]).convert("RGB"), float)[::-1] / 255
        parts = list(meshes(glob.glob(os.path.join(folder, "*.mesh"))[0])); every = np.concatenate([v[:, :2] for _, v, _ in parts]); self.low = every.min(0); self.n = np.ceil((every.max(0) - self.low) / STEP).astype(int) + 1
        w, h = self.n; self.z = np.full((h, w), 9.); self.normal = np.zeros((h, w, 3)); self.paint = np.zeros((h, w)); self.ink = np.zeros((h, w)); self.body = np.zeros((h, w), bool)
        for name, v, t in parts:
            q = (v[:, :2] - self.low) / STEP
            for a, b, c in t:
                if v[[a, b, c], 5].sum() > -.4: continue
                p = q[[a, b, c]]; d = (p[1, 0]-p[0, 0])*(p[2, 1]-p[0, 1]) - (p[2, 0]-p[0, 0])*(p[1, 1]-p[0, 1])
                if abs(d) < 1e-9: continue
                x0, y0 = np.ceil(p.min(0) - 1e-6).astype(int); x1, y1 = np.floor(p.max(0) + 1e-6).astype(int)
                if x1 < x0 or y1 < y0: continue
                X, Y = np.meshgrid(np.arange(x0, x1+1), np.arange(y0, y1+1)); s = ((X-p[0, 0])*(p[2, 1]-p[0, 1]) - (p[2, 0]-p[0, 0])*(Y-p[0, 1]))/d; r = ((p[1, 0]-p[0, 0])*(Y-p[0, 1]) - (X-p[0, 0])*(p[1, 1]-p[0, 1]))/d; k = 1 - s - r
                z = k*v[a, 2] + s*v[b, 2] + r*v[c, 2]; box = np.s_[y0:y1+1, x0:x1+1]; on = (s > -1e-3) & (r > -1e-3) & (k > -1e-3) & (z < self.z[box] - 1e-7)
                if not on.any(): continue
                at = k[on][:, None]*v[a] + s[on][:, None]*v[b] + r[on][:, None]*v[c]; size = len(paint); uv = np.clip((at[:, 6:] * size).astype(int), 0, size-1); seen = paint[uv[:, 1], uv[:, 0]]
                self.z[box][on] = z[on]; self.normal[box][on] = at[:, 3:6]; self.paint[box][on] = seen[:, 0]; self.ink[box][on] = seen[:, 1]; self.body[box][on] = name == "Body"
        self.normal /= np.maximum(np.linalg.norm(self.normal, axis=-1, keepdims=True), 1e-9)
    def cell(self, x, y): return tuple(np.round((np.array((y, x)) - self.low[::-1]) / STEP).astype(int))
    def seat(self, x, y, r, lift=.00030):
        """Where a stone of this size lies there, and which way it faces. None: there is something else, or the case bends too much."""
        i, j = self.cell(x, y); n = int(r / STEP) + 1
        if i < n or j < n or i + n >= self.n[1] or j + n >= self.n[0]: return None
        Y, X = np.mgrid[-n:n+1, -n:n+1]; disc = X*X + Y*Y <= (r/STEP)**2; box = np.s_[i-n:i+n+1, j-n:j+n+1]
        if not self.body[box][disc].all() or self.paint[box][disc].min() < .9 or self.ink[box][disc].max() > .1: return None
        z = self.z[box][disc]; A = np.stack([X[disc], Y[disc], np.ones(disc.sum())], 1); k = np.linalg.lstsq(A, z, rcond=None)[0]; off = z - A @ k
        if abs(off).max() > lift or np.hypot(k[0], k[1]) / STEP > .55: return None
        normal = np.array((k[0]/STEP, k[1]/STEP, -1)); return np.array((self.low[0] + j*STEP, self.low[1] + i*STEP, k[2] + off.min()*.5)), normal / np.linalg.norm(normal)
