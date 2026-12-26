"""Builds, textures and exports the PDA tablet. Everything is original.
Run: blender -b --factory-startup -P build_tablet.py -- <output folder> [texture size]
Blender axes: x right, z up, y away from the player (front face at y = -0.011). Metres, real size.
The hands are fitted to a 0.235 x 0.150 x 0.022 case, so nothing may stick out where they hold it."""
import bpy, math, os, sys, struct
import numpy as np
from mathutils import Vector as V, Matrix
out = sys.argv[sys.argv.index("--") + 1]; SIZE = int((sys.argv[sys.argv.index("--") + 2:] or [2048])[0])
os.makedirs(out, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene; col = bpy.data.collections.new("COL_PDA"); sc.collection.children.link(col)
W, H, D = .235, .150, .022; SW, SH = .185, .122
F = -D / 2

# ---------------------------------------------------------------- materials (procedural, baked later)
def material(name, base, worn, edge=(.155, .145, .125), chips=.5, rough=.6, spec=.25, edge_spec=.8, grain=.25, dirt=.6, glow=0, decal=False, scratches=.5):
    m = bpy.data.materials.new("MAT_" + name); m.use_nodes = True; t = m.node_tree; N, L = t.nodes, t.links
    N.clear()
    def n(kind, **kw):
        x = N.new(kind)
        for k, v in kw.items():
            if k.startswith("i_"): x.inputs[k[2:].replace("_", " ")].default_value = v
            else: setattr(x, k, v)
        return x
    def math_(op, a, b=None, c=None, clamp=False):
        x = n("ShaderNodeMath", operation=op, use_clamp=clamp)
        for i, v in enumerate((a, b, c)):
            if v is None: continue
            if isinstance(v, (int, float)): x.inputs[i].default_value = v
            else: L.new(v, x.inputs[i])
        return x.outputs[0]
    def mix(f, a, b):
        x = n("ShaderNodeMix", data_type="RGBA"); L.new(f, x.inputs[0]) if not isinstance(f, (int, float)) else setattr(x.inputs[0], "default_value", f)
        for v, i in ((a, 6), (b, 7)):
            if isinstance(v, tuple): x.inputs[i].default_value = (*v, 1)
            else: L.new(v, x.inputs[i])
        return x.outputs[2]
    def ramp(v, lo, hi): return n_map(v, lo, hi)
    def n_map(v, lo, hi):
        x = n("ShaderNodeMapRange"); x.interpolation_type = "SMOOTHSTEP"; L.new(v, x.inputs[0]); x.inputs[1].default_value = lo; x.inputs[2].default_value = hi
        return x.outputs[0]
    co = n("ShaderNodeTexCoord").outputs["Object"]
    def noise(scale, detail=4, stretch=None, rot=0):
        p = co
        if stretch:
            mp = n("ShaderNodeMapping"); L.new(co, mp.inputs[0]); mp.inputs["Scale"].default_value = stretch; mp.inputs["Rotation"].default_value = (0, rot, 0); p = mp.outputs[0]
        x = n("ShaderNodeTexNoise", i_Scale=scale, i_Detail=detail); L.new(p, x.inputs["Vector"]); return x.outputs[0]
    geo = n("ShaderNodeNewGeometry"); bev = n("ShaderNodeBevel", samples=12); bev.inputs["Radius"].default_value = .0013
    dot = n("ShaderNodeVectorMath", operation="DOT_PRODUCT"); L.new(bev.outputs[0], dot.inputs[0]); L.new(geo.outputs["Normal"], dot.inputs[1])
    edge_raw = math_("SUBTRACT", 1, dot.outputs["Value"])
    ao = n("ShaderNodeAmbientOcclusion", samples=12); ao.inputs["Distance"].default_value = .006
    cavity = math_("SUBTRACT", 1, ao.outputs["AO"])
    # chipped paint: on edges, broken up by noise; plus a few loose chips and scratches on open faces
    convex = math_("SUBTRACT", 1, math_("MULTIPLY", cavity, 3.5), clamp=True)          # paint chips off corners, not out of grooves
    patch = math_("ADD", math_("MULTIPLY", noise(420, 5), .55), math_("MULTIPLY", noise(55, 3), .45))
    worn_edge = math_("MULTIPLY", math_("MULTIPLY", n_map(edge_raw, .010, .055), convex), n_map(patch, .60 - .2 * chips, .64 - .2 * chips))
    loose = n_map(math_("ADD", noise(190, 7), math_("MULTIPLY", noise(18, 2), .55)), 1.03 - .06 * chips, 1.045 - .06 * chips)
    s1 = n_map(noise(60, 2, (1, 1, 34), .5), .735, .765); s2 = n_map(noise(48, 2, (30, 1, 1), -.35), .74, .77)
    lines = math_("MULTIPLY", math_("MAXIMUM", s1, s2), n_map(noise(22, 2), .48, .62))
    lines = math_("MULTIPLY", lines, scratches)
    bare = math_("MULTIPLY", math_("MAXIMUM", worn_edge, loose), min(1, chips * 2), clamp=True)
    tone = mix(n_map(noise(26, 5), .35, .68), base, worn)
    if decal:
        for side, sign in (("front", 1), ("back", -1)):
            sep = n("ShaderNodeSeparateXYZ"); L.new(co, sep.inputs[0]); nz = n("ShaderNodeSeparateXYZ"); L.new(geo.outputs["Normal"], nz.inputs[0])
            cb = n("ShaderNodeCombineXYZ"); L.new(math_("MULTIPLY_ADD", sep.outputs[0], sign / W, .5), cb.inputs[0]); L.new(math_("MULTIPLY_ADD", sep.outputs[2], 1 / W, .5), cb.inputs[1])
            img = n("ShaderNodeTexImage", image=DECALS[side], extension="CLIP"); L.new(cb.outputs[0], img.inputs[0])
            face = n_map(math_("MULTIPLY", nz.outputs[1], -sign), .8, .95)
            ink = math_("MULTIPLY", math_("MULTIPLY", img.outputs[0], face), n_map(noise(130, 5), .30, .47))
            tone = mix(math_("MULTIPLY", ink, .82), tone, (.62, .60, .50))
    grime = math_("MULTIPLY", math_("ADD", math_("MULTIPLY", cavity, 1.5), math_("MULTIPLY", math_("MAXIMUM", n_map(noise(17, 6), .50, .74), math_("MULTIPLY", n_map(noise(75, 4, (1, 1, .07)), .52, .72), .8)), .60)), dirt, clamp=True)
    c = mix(math_("MULTIPLY", lines, .55), tone, tuple(min(1, x * 1.9 + .05) for x in worn))
    # rust: a brown halo around bare metal, and brown patches on the metal itself
    halo = math_("MULTIPLY", n_map(edge_raw, .001, .03), n_map(noise(60, 4), .50, .62)) if edge_spec > .5 else 0.0
    if edge_spec > .5: c = mix(math_("MULTIPLY", halo, .7), c, (.060, .034, .017)); edge = mix(n_map(noise(150, 5), .47, .62), edge, (.105, .050, .020))
    c = mix(bare, c, edge); c = mix(math_("MULTIPLY", grime, .85), c, (.030, .024, .016))
    if glow: c = mix(1.0, c, base)
    gloss = math_("MULTIPLY_ADD", noise(70, 5), .22, 1 - rough - .11); gloss = math_("ADD", gloss, math_("MULTIPLY", bare, .18)); gloss = math_("SUBTRACT", gloss, math_("MULTIPLY", grime, .22), clamp=True)
    sp = math_("MULTIPLY", math_("ADD", spec, math_("MULTIPLY", bare, edge_spec - spec)), math_("SUBTRACT", 1, math_("MULTIPLY", grime, .7)), clamp=True)
    h = math_("SUBTRACT", math_("MULTIPLY", noise(1500, 3), grain), math_("ADD", math_("MULTIPLY", bare, 1.1), math_("MULTIPLY", lines, .5)))
    bump = n("ShaderNodeBump"); bump.inputs["Strength"].default_value = .55; bump.inputs["Distance"].default_value = .00022; L.new(h, bump.inputs["Height"])
    bsdf = n("ShaderNodeBsdfPrincipled"); L.new(c, bsdf.inputs["Base Color"]); L.new(math_("SUBTRACT", 1, gloss), bsdf.inputs["Roughness"]); L.new(bump.outputs[0], bsdf.inputs["Normal"])
    em = n("ShaderNodeEmission"); o = n("ShaderNodeOutputMaterial"); L.new(bsdf.outputs[0], o.inputs[0])
    def grey(v): x = n("ShaderNodeCombineColor"); [L.new(v, x.inputs[i]) for i in range(3)]; return x.outputs[0]
    SOCK[m.name] = dict(color=c, spec=grey(sp), gloss=grey(gloss), em=em, bsdf=bsdf, out=o)
    return m
SOCK, DECALS = {}, {}

# ---------------------------------------------------------------- stencils, drawn with Blender's own font
def decals():
    s2 = bpy.data.scenes.new("decals"); s2.render.engine = "BLENDER_WORKBENCH"; s2.display.shading.light = "FLAT"; s2.display.shading.color_type = "MATERIAL"
    s2.view_settings.view_transform = "Standard"; s2.render.resolution_x = s2.render.resolution_y = 4096; s2.world = bpy.data.worlds.new("b"); s2.world.color = (0, 0, 0); s2.display.shading.background_type = "WORLD"
    white = bpy.data.materials.new("ink"); white.diffuse_color = (1, 1, 1, 1)
    cd = bpy.data.cameras.new("dc"); cd.type = "ORTHO"; cd.ortho_scale = W; cam = bpy.data.objects.new("dc", cd); cam.location = (0, 0, 1); s2.collection.objects.link(cam); s2.camera = cam
    sets = dict(front=[("ТП-9М", -.083, -.0707, .0044, "LEFT"), ("ПОЛЕВОЙ ТЕРМИНАЛ", -.056, -.0707, .0036, "LEFT"), ("№ 0417", .083, -.0707, .0042, "RIGHT"),
                       ("ВКЛ", -.105, .0352, .0030, "CENTER"), ("КАРТА", .105, .0245, .0026, "CENTER"), ("ЗАДАЧИ", .105, .0024, .0026, "CENTER")],
                back=[("ТП-9М", 0, .030, .020, "CENTER"), ("ИЗДЕЛИЕ 417", 0, .018, .0072, "CENTER"), ("НЕ ВСКРЫВАТЬ", 0, -.0410, .0055, "CENTER"), ("7,4 В", .078, -.030, .0045, "CENTER")])
    for side, items in sets.items():
        objs = []
        for text, x, y, size, al in items:
            cu = bpy.data.curves.new("t", "FONT"); cu.body = text; cu.size = size * 1.35; cu.align_x = al; cu.space_character = 1.12; cu.offset = size * .018; cu.materials.append(white)
            ob = bpy.data.objects.new("t", cu); ob.location = (x, y, 0); s2.collection.objects.link(ob); objs.append(ob)
        path = os.path.join(out, f"decal_{side}.png"); s2.render.filepath = path; bpy.ops.render.render(write_still=True, scene=s2.name)
        DECALS[side] = bpy.data.images.load(path); DECALS[side].colorspace_settings.name = "Non-Color"; DECALS[side].pack(); os.remove(path)
        for ob in objs: bpy.data.objects.remove(ob)
    bpy.data.scenes.remove(s2)
decals()
OLIVE = material("Case", (.068, .074, .044), (.108, .108, .066), chips=.95, rough=.66, spec=.22, decal=True, dirt=1.0, scratches=.9)
FRAME = material("Frame", (.024, .025, .022), (.036, .036, .031), chips=.3, rough=.58, spec=.25, grain=.12)
RUBBER = material("Rubber", (.018, .018, .017), (.034, .033, .030), edge=(.075, .072, .066), chips=.35, rough=.80, spec=.10, edge_spec=.12, grain=.5, scratches=.25)
KEY = material("Keys", (.060, .062, .054), (.085, .085, .072), edge=(.17, .165, .14), chips=.3, rough=.62, spec=.18, edge_spec=.2, grain=.15, scratches=.2)
STEEL = material("Steel", (.20, .19, .17), (.13, .11, .085), edge=(.30, .285, .25), chips=.45, rough=.45, spec=.65, dirt=.9, grain=.1)
TAPE = material("Tape", (.235, .205, .135), (.130, .108, .066), edge=(.30, .27, .19), chips=.2, rough=.82, spec=.08, edge_spec=.08, grain=1.6, dirt=1.3, scratches=.1)
DARK = material("Dark", (.008, .008, .008), (.012, .012, .011), chips=0, rough=.85, spec=.05, dirt=.3, scratches=0)
RED = material("Red", (.27, .030, .018), (.20, .028, .018), edge=(.36, .12, .09), chips=.35, rough=.55, spec=.2, edge_spec=.25)
LED = material("Led", (.95, .52, .10), (.95, .52, .10), chips=0, rough=.2, spec=.5, glow=1, dirt=0, scratches=0)

# ---------------------------------------------------------------- geometry: lofts of rounded rectangles
parts = []
def finish(name, verts, faces, mat, matrix=None):
    me = bpy.data.meshes.new("SM_PDA_" + name); me.from_pydata([tuple(v) for v in verts], [], faces); me.materials.append(mat)
    if matrix: me.transform(matrix)
    ob = bpy.data.objects.new(me.name, me); col.objects.link(ob); parts.append(ob); return ob
def outline(w, h, r, seg, cx=0, cz=0):
    r = max(min(r, w/2 - 1e-5, h/2 - 1e-5), 1e-5); pts = []
    for sx, sz, a0 in ((1, 1, 0), (-1, 1, 90), (-1, -1, 180), (1, -1, 270)):
        for i in range(seg + 1):
            a = math.radians(a0 + 90 * i / seg); pts.append((cx + sx * (w/2 - r) + r * math.cos(a), cz + sz * (h/2 - r) + r * math.sin(a)))
    return pts
def loft(name, rings, mat, seg=6, matrix=None):
    """rings: (width, height, corner radius, y[, x, z]) from the back to the front."""
    v, f = [], []; n = 4 * (seg + 1)
    for w, h, r, y, *c in rings: v += [(x, y, z) for x, z in outline(w, h, r, seg, *c)]
    for k in range(len(rings) - 1):
        for i in range(n): a, b = k*n + i, k*n + (i+1) % n; f.append((a, b, b + n, a + n))
    f.append(tuple(reversed(range(n)))); f.append(tuple(range((len(rings)-1)*n, len(rings)*n)))
    return finish(name, v, f, mat, matrix)
def block(name, cx, cz, w, h, r, y_back, y_front, b, mat, seg=4, matrix=None):
    q = b * .3
    return loft(name, [(w-2*b, h-2*b, r-b, y_back, cx, cz), (w-2*q, h-2*q, r-q, y_back-q, cx, cz), (w, h, r, y_back-b, cx, cz),
                       (w, h, r, y_front+b, cx, cz), (w-2*q, h-2*q, r-q, y_front+q, cx, cz), (w-2*b, h-2*b, r-b, y_front, cx, cz)], mat, seg, matrix)
w, h, r = W - .004, H - .004, .010; b = .0016
def ins(d, y): return (w - 2*d, h - 2*d, r - d*.6, y)
loft("Case", [ins(.016, D/2 - .0008), ins(.0155, D/2 - .0008), ins(.0148, D/2), ins(b, D/2), ins(b*.3, D/2 - b*.3), ins(0, D/2 - b),
              ins(0, .0016), ins(.0009, .0011), ins(.0009, .0003), ins(0, -.0002),                     # seam between the two halves
              ins(0, F + b), ins(b*.3, F + b*.3), ins(b, F), (SW + .0086, SH + .0086, .0060, F), (SW + .0080, SH + .0080, .0058, F + .0003), (SW + .0080, SH + .0080, .0058, F + .0040)], OLIVE, 7)
# dark frame around the glass: its lip stands level with the case, the glass sits 1.3 mm lower
loft("Frame", [(SW + .0078, SH + .0078, .0056, F + .002), (SW + .0078, SH + .0078, .0056, F + .0001), (SW + .0066, SH + .0066, .0050, F - .0005), (SW + .0026, SH + .0026, .0034, F - .0005),
               (SW + .0012, SH + .0012, .0028, F + .0002), (SW + .0002, SH + .0002, .0024, F + .0013)], FRAME, 7)
for sx in (-1, 1):
    for sz in (-1, 1):
        block(f"Bumper_{'LR'[sx > 0]}{'BT'[sz > 0]}", sx*(W/2 - .0123), sz*(H/2 - .0108), .0246, .0216, .0060, D/2 + .0006, F - .0011, .0020, RUBBER, 6)
        for k in range(3): block(f"Rib_{sx}{sz}{k}", sx*(W/2 - .0125), sz*(H/2 - .0062 - .0046*k), .0150, .0017, .0008, F + .001, F - .0019, .0005, RUBBER, 2)
def round_(name, cx, cz, rad, y0, y1, b, mat, seg=5): return block(name, cx, cz, 2*rad, 2*rad, rad, y0, y1, b, mat, seg)
def screw(i, cx, cz, a, y=F, s=1, rad=.0030):
    m = Matrix.Translation((cx, 0, cz)) @ Matrix.Rotation(a, 4, "Y")
    if s < 0: m = Matrix.Translation((cx, 0, cz)) @ Matrix.Rotation(math.pi, 4, "Z") @ Matrix.Rotation(a, 4, "Y")
    for nm, args, mt in ((f"Well{i}", (0, 0, 2*rad+.0014, 2*rad+.0014, rad+.0007, -abs(y)+.001, -abs(y)-.00012, .0001), DARK), (f"Screw{i}", (0, 0, 2*rad, 2*rad, rad, -abs(y)+.001, -abs(y)-.0007, .0004), STEEL),
                         (f"Slot{i}", (0, 0, 2*rad*.78, .0008, .0002, -abs(y)+.0005, -abs(y)-.00078, .00005), DARK), (f"SlotB{i}", (0, 0, .0008, 2*rad*.78, .0002, -abs(y)+.0005, -abs(y)-.00078, .00005), DARK)):
        block(nm, *args, mt, 5, m)
for i, (x, z, a) in enumerate(((-.040, .0690, .3), (.012, .0690, 1.1), (-.1055, -.0480, .7), (.1055, -.0480, .15))): screw(i, x, z, a, rad=.0024 if abs(z) > .06 else .0027)
for i, (x, z, a) in enumerate(((-.088, .058, .2), (.088, .058, .9), (-.088, -.058, .5), (.088, -.058, 1.3))): screw(10 + i, x, z, a, s=-1, rad=.0028)
# right bezel: the tab button the thumb lands on (0.105, 0.014), a second key, and a small pad
def key(name, cx, cz, kw, kh, mat, up=.0014):
    block(name + "_Well", cx, cz, kw + .0022, kh + .0022, .0030, F + .001, F - .00012, .0001, DARK, 4); block(name, cx, cz, kw, kh, .0024, F + .001, F - up, .0007, mat, 5)
key("KeyTab", .1050, .0140, .0125, .0150, KEY); key("KeyBack", .1050, -.0070, .0125, .0110, KEY); key("KeyMark", .1050, -.0250, .0100, .0100, RED, .0011)
block("KeyTab_Dot", .1050, .0140, .0050, .0012, .0005, F, F - .00165, .0002, KEY, 2)
# left bezel: speaker slots and power light
block("Speaker", -.1055, -.0170, .0130, .0300, .0025, F + .001, F - .00015, .0001, FRAME, 4)
for k in range(6): block(f"Slit{k}", -.1055, -.0060 - .0044*k, .0092, .0016, .0007, F, F - .0003, .0001, DARK, 3)
round_("LedRing", -.1055, .0435, .0024, F + .001, F - .0006, .0004, STEEL); round_("Led", -.1055, .0435, .0015, F, F - .0009, .0004, LED)
# top edge: antenna, cable cap, power button. Turned so that "front" of a loft points up.
UP = Matrix.Translation((0, 0, H/2 - .002)) @ Matrix.Rotation(math.radians(-90), 4, "X")
def up(x, y): return Matrix.Translation((x, y, 0)) @ UP
def turned(name, x, y, prof, mat, seg=5): loft(name, [(2*rr, 2*rr, rr, -z) for rr, z in prof], mat, seg, up(x, y))
turned("AntennaBase", -.066, .001, [(.0080, -.002), (.0080, .0030), (.0074, .0036), (.0062, .0038), (.0062, .0060), (.0056, .0066)], STEEL)
prof = [(.0050, .005)]
for k in range(5): z = .0070 + .0032*k; prof += [(.0052, z), (.0052, z + .0016), (.0044, z + .0020), (.0044, z + .0029)]
turned("Antenna", -.066, .001, prof + [(.0043, .0245), (.0040, .0360), (.0036, .0374), (.0022, .0380)], RUBBER)
block("CablePlug", 0, 0, .026, .0100, .0040, .002, -.0042, .0010, RUBBER, 5, up(.052, 0)); block("CablePull", 0, 0, .0080, .0040, .0015, 0, -.0058, .0006, RUBBER, 3, up(.052, 0))
round_("PowerRing", 0, 0, .0050, .002, -.0022, .0005, STEEL).data.transform(up(-.034, 0)); round_("Power", 0, 0, .0036, .001, -.0034, .0006, RED).data.transform(up(-.034, 0))
# strip of cloth tape over the top edge, slightly crooked; one more holds the battery cover on the back
rot = lambda a, x, z: Matrix.Translation((x, 0, z)) @ Matrix.Rotation(math.radians(a), 4, "Y") @ Matrix.Translation((-x, 0, -z))
block("Tape_Top", .0800, .0680, .0200, .0126, .0004, D/2 + .00035, F - .00065, .0003, TAPE, 2, rot(2.5, .080, .068))
block("Tape_Back", -.052, -.0300, .0130, .0440, .0004, D/2 + .00045, D/2 - .001, .0002, TAPE, 2, rot(-7, -.052, -.030))
# back: battery cover, latch and a riveted plate, all nearly flat because the fingers lie there
block("Battery", 0, -.030, .118, .040, .0040, D/2 + .0002, D/2 - .002, .0004, OLIVE, 5); block("Latch", 0, -.0125, .018, .0050, .0015, D/2 + .0008, D/2 - .001, .0004, KEY, 4)

# ---------------------------------------------------------------- one mesh, normals, UVs
for o in parts: o.select_set(True)
bpy.context.view_layer.objects.active = parts[0]; bpy.ops.object.join(); tab = parts[0]; tab.name = tab.data.name = "SM_PDA_Tablet"
me = tab.data
bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT"); bpy.ops.mesh.remove_doubles(threshold=1e-6); bpy.ops.mesh.normals_make_consistent(inside=False)
bpy.ops.uv.smart_project(angle_limit=math.radians(60), island_margin=0, area_weight=0, correct_aspect=True); bpy.ops.object.mode_set(mode="OBJECT")
# The player sees the front all the time and the back only for a moment: give the front more texture.
uv = me.uv_layers.active.data
for p in me.polygons:
    k = 1.0 if p.normal.y < -.2 or p.normal.z > .5 else .62
    if k < 1:
        for i in p.loop_indices: uv[i].uv *= k
bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT"); bpy.ops.uv.select_all(action="SELECT"); bpy.ops.uv.pack_islands(margin=.0025, rotate=True); bpy.ops.object.mode_set(mode="OBJECT")
bpy.ops.object.shade_smooth_by_angle(angle=math.radians(38)); wn = tab.modifiers.new("WN", "WEIGHTED_NORMAL"); wn.keep_sharp = True; wn.weight = 60; bpy.ops.object.modifier_move_to_index(modifier="WN", index=len(tab.modifiers)-1)
for md in list(tab.modifiers): bpy.ops.object.modifier_apply(modifier=md.name)
me = tab.data; me.calc_loop_triangles(); print("tris", len(me.loop_triangles), "size", [round(x, 4) for x in tab.dimensions])

# ---------------------------------------------------------------- bake
sc.render.engine = "CYCLES"; cy = sc.cycles
try:
    pr = bpy.context.preferences.addons["cycles"].preferences
    for kind in ("OPTIX", "CUDA", "HIP", "ONEAPI"):
        try: pr.compute_device_type = kind
        except TypeError: continue
        pr.get_devices()
        if any(d.type == kind for d in pr.devices):
            for d in pr.devices: d.use = d.type == kind
            cy.device = "GPU"; print("GPU", kind); break
except Exception as e: print("CPU:", e)
sc.render.bake.margin = 12; sc.view_settings.view_transform = "Standard"
def bake(kind, what, samples, size=SIZE):
    img = bpy.data.images.new("bake_" + (what or kind), size, size, alpha=False, float_buffer=True); img.colorspace_settings.name = "Non-Color"; cy.samples = samples
    for m in me.materials:
        t = m.node_tree; s = SOCK[m.name]; tn = t.nodes.new("ShaderNodeTexImage"); tn.image = img; t.nodes.active = tn; s["node"] = tn
        if what: t.links.new(s[what], s["em"].inputs[0]); t.links.new(s["em"].outputs[0], s["out"].inputs[0])
    bpy.ops.object.bake(type=kind)
    for m in me.materials: s = SOCK[m.name]; m.node_tree.nodes.remove(s["node"]); m.node_tree.links.new(s["bsdf"].outputs[0], s["out"].inputs[0])
    a = np.empty(size*size*4, np.float32); img.pixels.foreach_get(a); return a.reshape(size, size, 4)
color, spec, gloss, normal, ao = bake("EMIT", "color", 24), bake("EMIT", "spec", 24), bake("EMIT", "gloss", 24), bake("NORMAL", None, 24), bake("AO", None, 64)
def save(name, rgba, srgb=False):
    rgba = np.clip(rgba, 0, 1).astype(np.float32); s = rgba.shape[0]
    if srgb: c = rgba[..., :3]; rgba[..., :3] = np.where(c <= .0031308, c * 12.92, 1.055 * np.power(np.maximum(c, 1e-6), 1/2.4) - .055)
    im = bpy.data.images.new(name, s, s, alpha=True); im.alpha_mode = "CHANNEL_PACKED"; im.colorspace_settings.name = "Non-Color"; im.pixels.foreach_set(rgba.ravel()); im.filepath_raw = os.path.join(out, name + ".png"); im.file_format = "PNG"; im.save(); return im
occ = np.clip(ao[..., :1], 0, 1) ** .8
save("T_PDA_DiffuseSpec", np.concatenate([color[..., :3] * (.35 + .65 * occ), spec[..., :1]], -1), True)
one = np.ones_like(occ); save("T_PDA_Normal", np.concatenate([normal[..., :3], one], -1))
save("T_PDA_NormalPacked", np.concatenate([one, normal[..., 1:2], one, normal[..., 0:1]], -1))       # x in alpha, y in green: what the game's shaders read
save("T_PDA_Gloss", np.concatenate([np.repeat(gloss[..., :1], 3, -1), one], -1)[::2, ::2])

# ---------------------------------------------------------------- mesh for the mod: Unity axes (x, z, y), so the winding flips
me.calc_loop_triangles(); uvs = me.uv_layers.active.data; table, vb, ib = {}, [], []
cn = me.corner_normals
for t in me.loop_triangles:
    ids = []
    for li in t.loops:
        c = me.vertices[me.loops[li].vertex_index].co; nn = cn[li].vector; u = uvs[li].uv
        k = tuple(round(x, 6) for x in (c.x, c.z, c.y, nn.x, nn.z, nn.y, u.x, u.y))
        if k not in table: table[k] = len(vb); vb.append(k)
        ids.append(table[k])
    ib += [ids[0], ids[2], ids[1]]
with open(os.path.join(out, "pda_tablet.mesh"), "wb") as fh:
    fh.write(struct.pack("<ii", len(vb), len(ib))); fh.write(np.array(vb, "<f4").tobytes()); fh.write(np.array(ib, "<u2" if len(vb) < 65536 else "<u4").tobytes())
print("verts", len(vb), "indices", len(ib)); assert len(vb) < 65536
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(out, "PDA_Tablet.blend"))
bpy.ops.export_scene.fbx(filepath=os.path.join(out, "SM_PDA_Tablet.fbx"), use_selection=True, apply_unit_scale=True, bake_space_transform=True)
