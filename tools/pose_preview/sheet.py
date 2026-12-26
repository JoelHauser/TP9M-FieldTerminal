import bpy, sys, os
d = sys.argv[-1]; import numpy as np
rows = []
for n in ("two", "lift", "press", "one"):
    r = []
    for t in ("eye", "back" if n == "two" else "side"):
        i = bpy.data.images.load(os.path.join(d, f"{n}_{t}.png")); w, h = i.size
        r.append(np.array(i.pixels[:]).reshape(h, w, 4)[::2, ::2])
    rows.append(np.concatenate(r, 1))
a = np.concatenate(rows[::-1], 0); o = bpy.data.images.new("s", a.shape[1], a.shape[0]); o.pixels = a.ravel().tolist()
o.filepath_raw = os.path.join(d, "sheet.png"); o.file_format = "PNG"; o.save()
