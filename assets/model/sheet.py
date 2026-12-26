import bpy, sys, os, numpy as np
o = sys.argv[sys.argv.index("--") + 1]; a = []
for n in ("front", "back", "corner", "keys"):
    i = bpy.data.images.load(os.path.join(o, f"review_{n}.png")); w, h = i.size; p = np.empty(w*h*4, np.float32); i.pixels.foreach_get(p); a.append(p.reshape(h, w, 4))
g = np.concatenate([np.concatenate(a[2:], 1), np.concatenate(a[:2], 1)], 0); s = bpy.data.images.new("s", g.shape[1], g.shape[0]); s.pixels.foreach_set(g.ravel()); s.filepath_raw = os.path.join(o, "review.png"); s.file_format = "PNG"; s.save()
