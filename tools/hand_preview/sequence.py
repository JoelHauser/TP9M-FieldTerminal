"""Turns a recorded run of the mod's own timelines (one JSON line per frame, made by the screen preview) into frames for render.py.
Run: python sequence.py <folder with seq.jsonl and f_000.png ...> <thumbs.json> <out.npz> [one] [first] [last] [step]"""
import sys, os, json, math
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import hands as h

folder, thumbs, out = sys.argv[1:4]; one = "one" in sys.argv[4:]; nums = [int(x) for x in sys.argv[4:] if x.isdigit()]
rows = [json.loads(x) for x in open(os.path.join(folder, "seq.jsonl"))]; ids = list(range(len(rows)))
if nums: ids = ids[nums[0]:(nums[1] if len(nums) > 1 else None):(nums[2] if len(nums) > 2 else 1)]
T = {k: (np.array(v[0]), v[1], v[2]) for k, v in json.load(open(thumbs)).items()}
smooth = lambda t: t * t * (3 - 2 * t)
def mix(a, b, t): return h.slerp(a[0], b[0], t), a[1] + (b[1] - a[1]) * t, a[2] + (b[2] - a[2]) * t
def left(hover, press): return mix(mix(T["RestL"], T["HoverL"], hover), T["PowerL"], press)
def right(lift, push, x, y):
    def at(k): return mix(mix(T[k + "Ok"], T[k + ("Left" if x < 0 else "Right")], abs(x)), T[k + ("Down" if y < 0 else "Up")], abs(y))
    return mix(mix(T["RestR"], at("Over"), lift), at("On"), push)
SIDE = np.array([-.087, -.125, .328, 18, -12, 6])                                          # PdaPoses.OneHand
arms = h.Arms(); K = {k: [] for k in "v n d r screen part_Power part_Pad part_Ok glow_LedRed glow_LedGreen".split()}
for i in ids:
    f = rows[i]; p = np.array(f["pose"])
    if one: p = p + (SIDE - p) * (1 - f["belt"])
    lh, lp, ld = f["left"]; rl, rp, rd, rx, ry = f["right"]; belt = f["belt"]
    d = p[:3] + (0, 0, 0.0011 * rp * (1 + rd) + .0030 * lp); r = h.euler(p[3], p[4] + 0.55 * rp * (1 + rd) - 1.7 * lp, p[5])
    i6 = f.get("ins", [0]*6); d = d + np.array(i6[:3]); r = h.euler(*i6[3:]) @ r                       # looking it over
    hint = np.array([-.8, -1, -.1]) * (1 - belt) + np.array([-1, -.2, -.6]) * belt
    over = f.get("over", 0); rolled = hint * (1 - over) + np.array([-.8, -1.5, -.9]) * over    # PdaPoses.RolledElbow
    arms.reset(); arms.hold(1, d, r, f["grip"], left(lh, lp), f["weight"], rolled)
    if f["hand"] > 0:                                                                                 # HandJoin.cs
        way = f["hand"]; ease = lambda t: smooth(min(1, max(0, t))); off = 1 - ease((way - .40) / .60)
        arms.hold(-1, d + r @ np.array([.105, -.030, .004]) * off, r, ease((way - .58) / .42), right(rl, rp, rx, ry), ease(way / .55), hint)
    v, n = arms.skin()
    if one or f["hand"] <= 0: v[arms.v[:, 0] * 0 + (arms.w * np.array([("HumanR" in x) for x in arms.names])[arms.b]).sum(1) > .5] += (0, -5, 0)  # an empty right hand is out of view
    K["v"].append(v); K["n"].append(n); K["d"].append(d if f["seen"] else d + (0, -5, 0)); K["r"].append(r)
    K["screen"].append(os.path.abspath(os.path.join(folder, f"f_{i:03d}.png")))
    def part(z, rot=np.eye(3)): m = np.eye(4); m[:3, :3] = rot; m[2, 3] = z; return m
    side = min(1, math.hypot(rx, ry)); lean = max(rd, rp * .35) * 4.5; R = h.euler(ry * lean, -rx * lean, 0)
    K["part_Power"].append(part(.0014 * ld)); K["part_Pad"].append(part(.0003 * rd * side, R)); K["part_Ok"].append(part((.0008 + (.0003 - .0008) * side) * rd, R))
    K["glow_LedRed"].append((3., .15, .08) if f["red"] else (.05, .008, .006)); K["glow_LedGreen"].append((.25, 2.2, .35) if f["green"] else (.008, .04, .01))
np.savez(out, uv=arms.uv, t=arms.tris, m=arms.mat, **{k: np.array(v) for k, v in K.items()})
print(len(ids), "frames")
