"""Finds where stones can be set on the front of each device: a row around the screen and small ones around round buttons and sticks. Never on a
button, a screw or a letter. Needs T_*_Finish.png (build script with "finish") beside the mesh. Writes <name>.stones: count, then for each stone its
place, the way it faces and its radius (7 floats). Run: python place_stones.py <picture folder>"""
import sys, os, struct, glob
import numpy as np
from concurrent.futures import ProcessPoolExecutor
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from front import Front, STEP
MODELS = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "assets", "model")
# rows: how far from the edge of the screen, radius of a stone. rings: x, y, radius of the ring, radius of a stone.
def along(points, gap, closed=True):
    p = np.array(points); p = np.concatenate([p, p[:1]]) if closed else p; d = np.r_[0, np.cumsum(np.linalg.norm(np.diff(p, axis=0), axis=1))]; n = int(d[-1] // gap); t = (np.arange(n) + .5) * d[-1] / n
    return np.stack([np.interp(t, d, p[:, k]) for k in (0, 1)], 1)
def frame(s, off, corner):
    w, h = s["w"]/2 + off, s["h"]/2 + off; r = corner + off; out = []
    for sx, sy, a in ((1, 1, 0), (-1, 1, 90), (-1, -1, 180), (1, -1, 270)):
        for q in np.radians(np.linspace(a, a + 90, 24)): out.append((s["x"] + sx*(w - r) + r*np.cos(q), s["y"] + sy*(h - r) + r*np.sin(q)))
    return out
def ring(x, y, r): return [(x + r*np.cos(q), y + r*np.sin(q)) for q in np.linspace(0, 2*np.pi, 90, endpoint=False)]
def place(job):
    folder, picture = job; f = Front(folder); s = f.screen; taken = []
    def row(points, r, need):
        got = [(f.seat(x, y, r * 1.14), r) for x, y in along(points, r * 2.34)]; n = len(got); good = [g[0] is not None and all(np.linalg.norm(g[0][0] - t[0]) > (r + t[2]) * 1.12 for t in taken) for g in got]
        keep = [g for i, g in enumerate(got) if good[i] and any(all(good[(i + a + b) % n] for b in range(need)) for a in range(1 - need, 1))]   # no lonely ones
        return [(*g[0], g[1]) for g in keep]
    best = max(((len(q), -o, q) for c in (.002, .004, .006) for o in np.arange(.003, .011, .00025) for q in [row(frame(s, o, c), .00115, 4)]), key=lambda b: b[:2]); taken += best[2]; print(folder[-14:], "row", -best[1], best[0])
    second = max(((len(q), -o, q) for c in (.002, .004, .006) for o in np.arange(-best[1] + .0030, .017, .00025) for q in [row(frame(s, o, c), .0008, 5)]), key=lambda b: b[:2]); print("  second", -second[1], second[0]); taken += second[2]
    # round things: middles of the parts that stand in the case
    from front import meshes
    for name, v, _ in meshes(glob.glob(os.path.join(folder, "*.mesh"))[0]):
        if name not in ("Power", "Pad"): continue
        a, b = v[:, :2].min(0), v[:, :2].max(0); m = (a + b)/2; size = (b - a)
        if abs(size[0] - size[1]) > .0008 or size.max() < .006: continue
        q = max(((len(q)/len(along(ring(*m, r), .0007*2.34)), -r, q) for r in np.arange(size.max()/2 + .0008, size.max()/2 + .0065, .00025) for q in [row(ring(*m, r), .0007, 5)]), key=lambda b: b[:2])
        if q[0] < .97: continue
        taken += q[2]; print("  ring", name, round(-q[1], 4), len(q[2])); other = row(ring(-m[0], m[1], -q[1]), .0007, 5)     # the console has a stick on each side
        if name == "Pad" and len(other) > .9 * len(q[2]): taken += other; print("  and on the other side", len(other))
    out = glob.glob(os.path.join(folder, "*.mesh"))[0][:-5] + ".stones"; open(out, "wb").write(struct.pack("<i", len(taken)) + np.array([(*p, *n, r) for p, n, r in taken], "<f4").tobytes())
    from PIL import Image, ImageDraw
    shade = np.clip(f.normal @ np.array([-.4, .5, -.77]), 0, 1); im = np.stack([shade*200]*3, -1); im[f.paint > .5] *= (1, .85, .4); im[f.ink > .3] = (0, 0, 255); im = Image.fromarray(im.astype(np.uint8)); d = ImageDraw.Draw(im)
    for p, n, r in taken: x, y = (p[:2] - f.low)/STEP; k = r/STEP; d.ellipse((x-k, y-k, x+k, y+k), fill=(235, 250, 255))
    im.transpose(Image.FLIP_TOP_BOTTOM).save(os.path.join(picture, os.path.basename(folder) + "_stones.png")); return len(taken)
if __name__ == "__main__":
    with ProcessPoolExecutor(3) as p: print(list(p.map(place, [(os.path.join(MODELS, b), sys.argv[1]) for b in ("build", "build_console", "build_rugged")])))
