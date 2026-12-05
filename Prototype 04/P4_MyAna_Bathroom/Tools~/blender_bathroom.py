# My Ana — level 03 bathroom fixtures + Ana, modelled procedurally in Blender, exported as FBX for Unity.
# Same naming rule as the kitchen props: every object has ONE material and its name says which
#   "<Part>--C-rrggbb-SS" flat colour, "<Part>--T-texname" texture.
# Front of every model faces Blender -Y. Origin = the spot on the floor the Unity builder places it at.
import bpy, bmesh, math, os, random
from mathutils import Vector, Matrix

PROJECT = "/Users/Apple/Desktop/CART-315/Prototype 04/P4_MyAna_Bathroom"
ns = {"__name__": "kitchen_helpers"}
src = open(PROJECT + "/Tools~/blender_models.py").read()
src = src.split("# ---------------------------------------------------------------- the props")[0]
src = src.replace('PROJECT = "/Users/Apple/Desktop/CART-315/Prototype 04/P4_MyAna_Kitchen"', 'PROJECT = "%s"' % PROJECT)
src = src.replace('OUT = PROJECT + "/Assets/PinkBackrooms/Models/Kitchen"', 'OUT = PROJECT + "/Assets/PinkBackrooms/Models/Bathroom"')
src = src.replace('TEX = [PROJECT + "/Assets/PinkBackrooms/Textures/Kitchen", PROJECT + "/Assets/PinkBackrooms/Textures"]',
                  'TEX = [PROJECT + "/Assets/PinkBackrooms/Textures/Bathroom", PROJECT + "/Assets/PinkBackrooms/Textures/Kitchen", PROJECT + "/Assets/PinkBackrooms/Textures"]')
exec(src, ns)
make, lathe, box, tube, blob, disk, bevel, solidify, model, export, clear = (ns[k] for k in
    ("make", "lathe", "box", "tube", "blob", "disk", "bevel", "solidify", "model", "export", "clear"))
material = ns["material"]
OUT = ns["OUT"]

PINK = "C-f6c4d2-75"; SHADE = "C-e3a9bb-70"; CHROME = "C-c8c7cc-85"; WHITE = "C-f7f1f3-55"; TOP = "C-f8d2dc-60"
DARK = "C-1a1416-20"

# ---------------------------------------------------------------- small helpers

def squash(ob, sx=1.0, sy=1.0, sz=1.0, about=(0, 0, 0)):
    c = Vector(about)
    for v in ob.data.vertices:
        d = v.co - c
        v.co = c + Vector((d.x * sx, d.y * sy, d.z * sz))
    return ob

def move(ob, off):
    for v in ob.data.vertices:
        v.co += Vector(off)
    return ob

def rotate(ob, axis, deg, about):
    m = Matrix.Rotation(math.radians(deg), 4, axis)
    c = Vector(about)
    for v in ob.data.vertices:
        v.co = c + (m @ (v.co - c))
    return ob

def subsurf(ob, lv=2):
    m = ob.modifiers.new("Sub", "SUBSURF"); m.levels = lv; m.render_levels = lv
    return ob

def smooth(ob):
    for p in ob.data.polygons: p.use_smooth = True
    return ob

def sphere(name, code, center, scale, seg=16, rings=10):
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=seg, v_segments=rings, radius=1.0)
    verts = [Vector((v.co.x * scale[0], v.co.y * scale[1], v.co.z * scale[2])) + Vector(center) for v in bm.verts]
    faces = [[v.index for v in f.verts] for f in bm.faces]
    bm.free()
    return make(name, code, verts, faces, None, True)

def rbox(name, code, size, pos, r=0.02, segs=3):
    """box sitting on pos (bottom centre) with rounded edges"""
    return bevel(box(name, code, size, pos), r, segs)

def ring_ruffle(name, code, r_top, r_bot, z_top, z_bot, waves=10, amp=0.012, seg=48, rows=4, centre=(0, 0), sy=1.0, phase=0.0):
    """A flared skirt / frill: a cone whose hem ripples. Open top and bottom; solidified."""
    verts, faces = [], []
    for j in range(rows + 1):
        t = j / rows
        r = r_top + (r_bot - r_top) * t
        z = z_top + (z_bot - z_top) * t
        for k in range(seg):
            a = 2 * math.pi * k / seg
            w = 1 + (amp / max(r, 1e-3)) * math.sin(waves * a + phase) * t
            verts.append((centre[0] + r * w * math.cos(a), centre[1] + r * w * math.sin(a) * sy, z))
    for j in range(rows):
        for k in range(seg):
            k2 = (k + 1) % seg
            faces.append([j * seg + k, j * seg + k2, (j + 1) * seg + k2, (j + 1) * seg + k])
    return smooth(solidify(make(name, code, verts, faces, None, True), 0.003))

def skin_body(name, code, verts, edges, radii, sub=2):
    """Skin modifier over a vertex graph: organic limbs. radii[i] = (rx, ry) per vertex."""
    me = bpy.data.meshes.new(name)
    me.from_pydata(verts, edges, [])
    me.update()
    ob = bpy.data.objects.new(f"{name}--{code}", me)
    ob.data.materials.append(material(code))
    bpy.context.scene.collection.objects.link(ob)
    sk = ob.modifiers.new("Skin", "SKIN")
    sk.use_smooth_shade = True
    for i, r in enumerate(radii):
        me.skin_vertices[0].data[i].radius = r
    me.skin_vertices[0].data[0].use_root = True
    subsurf(ob, sub)
    return ob

def applied(ob):
    """Bake modifiers into a plain mesh object (keeps the name / material)."""
    dg = bpy.context.evaluated_depsgraph_get()
    ev = ob.evaluated_get(dg)
    me = bpy.data.meshes.new_from_object(ev)
    ob.modifiers.clear()
    old = ob.data
    ob.data = me
    bpy.data.meshes.remove(old)
    return ob

def cutter(ob):
    ob["cutter"] = True
    ob.hide_render = True
    ob.hide_set(True)
    return ob

def boolean(target, cut):
    m = target.modifiers.new("Cut", "BOOLEAN"); m.operation = "DIFFERENCE"; m.object = cut; m.solver = "EXACT"
    return target

def oval_lathe(name, code, profile, sy, centre=(0, 0), seg=40, smooth_=True):
    ob = lathe(name, code, profile, seg=seg, smooth=smooth_)
    for v in ob.data.vertices:
        v.co.y *= sy
        v.co.x += centre[0]; v.co.y += centre[1]
    return ob

# ---------------------------------------------------------------- toilet
# Unity toilet group: front = +z = Blender -Y. bowl centre at Blender (0, -0.04), tank at Blender y +0.3.

def toilet():
    # pedestal + bowl outside as one smooth oval lathe
    prof = [(0.0, 0.0), (0.115, 0.0), (0.112, 0.03), (0.098, 0.12), (0.094, 0.2), (0.11, 0.27), (0.15, 0.33),
            (0.185, 0.38), (0.2, 0.415), (0.202, 0.432), (0.19, 0.44), (0.165, 0.44), (0.15, 0.42), (0.13, 0.38),
            (0.1, 0.33), (0.06, 0.3), (0.0, 0.29)]
    oval_lathe("Bowl", PINK, prof, 1.26, centre=(0, -0.04))
    # oval seat, a soft ring
    seat = [(0.13, 0.442), (0.2, 0.442), (0.207, 0.452), (0.198, 0.462), (0.14, 0.462), (0.128, 0.452), (0.13, 0.442)]
    oval_lathe("Seat", PINK, seat, 1.28, centre=(0, -0.05))
    # neck joining bowl to tank
    rbox("Neck", PINK, (0.2, 0.16, 0.16), (0, 0.18, 0.3), 0.04)
    # rounded tank + lid
    rbox("Tank", PINK, (0.46, 0.19, 0.4), (0, 0.3, 0.58), 0.045, 4)
    rbox("Tank Lid", PINK, (0.5, 0.225, 0.05), (0, 0.3, 0.975), 0.02, 3)
    rbox("Lever", CHROME, (0.08, 0.015, 0.015), (-0.18, 0.2, 0.92), 0.005, 2)
    # lid up, leaning back on the tank, with a moulded rose
    lid = [(0.0, 0.0), (0.19, 0.0), (0.2, 0.012), (0.19, 0.024), (0.0, 0.024)]
    ob = oval_lathe("Lid", PINK, lid, 1.25, centre=(0, 0), seg=40)
    rotate(ob, "X", 80, (0, 0, 0)); move(ob, (0, 0.2, 0.46))
    r = blob("Lid Rose", SHADE, (0, 0, 0.026), (0.07, 0.07, 0.012), lump=0.35, subdiv=2, seed=4, flat_bottom=True)
    rotate(r, "X", 80, (0, 0, 0)); move(r, (0, 0.2, 0.46 + 0.0))
    move(r, (0, -0.005, 0.24))

# ---------------------------------------------------------------- tub (origin = tub centre on the floor)

def tub():
    L, Dp, Hh = 1.55, 0.76, 0.52
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        v.co = Vector((v.co.x * L, v.co.y * Dp, (v.co.z + 0.5) * Hh))
    bm.faces.ensure_lookup_table()
    top = [f for f in bm.faces if f.normal.z > 0.9][0]
    r = bmesh.ops.inset_region(bm, faces=[top], thickness=0.09, depth=0)
    ex = bmesh.ops.extrude_face_region(bm, geom=[top])
    nv = [e for e in ex["geom"] if isinstance(e, bmesh.types.BMVert)]
    for v in nv:
        v.co.z -= 0.34
        v.co.x *= 0.8
        v.co.y *= 0.72
    # tip the bottom toward the drain end (west, -x) a touch and slope the back for leaning
    for v in nv:
        if v.co.y > 0: v.co.y -= 0.02
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.normal.z < -0.9], context="FACES")
    me = bpy.data.meshes.new("Tub")
    bm.to_mesh(me); bm.free()
    ob = bpy.data.objects.new("Tub--" + PINK, me)
    ob.data.materials.append(material(PINK))
    bpy.context.scene.collection.objects.link(ob)
    bevel(ob, 0.025, 3)
    smooth(ob)
    # rolled rim along the front
    tube("Rolled Rim", PINK, [(-L / 2 + 0.03, -Dp / 2 + 0.015, Hh - 0.01), (L / 2 - 0.03, -Dp / 2 + 0.015, Hh - 0.01)], 0.03, sides=12)
    # a darker floor inside
    disk("Tub Floor", SHADE, 0.32, 0.19, seg=24)
    squash(bpy.data.objects["Tub Floor--" + SHADE], 1.85, 0.8, 1.0)
    # overflow plate on the west end inside
    o = disk("Overflow", CHROME, 0.035, 0, seg=12)
    rotate(o, "Y", 90, (0, 0, 0)); move(o, (-L / 2 + 0.17, 0, 0.4))

# ---------------------------------------------------------------- vanity (origin = wall centre on the floor, front -Y)

def vanity():
    rbox("Cabinet", WHITE, (0.9, 0.48, 0.76), (0, -0.25, 0.07), 0.012, 2)
    box("Toe Kick", DARK, (0.86, 0.44, 0.07), (0, -0.23, 0))
    for sx in (-0.22, 0.22):
        rbox("Door Panel", WHITE, (0.38, 0.02, 0.62), (sx, -0.495, 0.14), 0.008, 2)
        rbox("Door Inset", "C-f3e6ea-50", (0.3, 0.012, 0.5), (sx, -0.506, 0.2), 0.006, 2)
        rbox("Knob", CHROME, (0.018, 0.03, 0.05), (sx - 0.15 * (1 if sx > 0 else -1), -0.52, 0.5), 0.006, 2)
    top = rbox("Countertop", TOP, (0.95, 0.55, 0.045), (0, -0.27, 0.83), 0.012, 2)
    cut = oval_lathe("Basin Cutter", TOP, [(0.0, 0.7), (0.215, 0.7), (0.215, 0.95), (0.0, 0.95)], 0.75, centre=(0, -0.29), smooth_=False)
    cutter(cut)
    boolean(top, cut)
    rbox("Backsplash", TOP, (0.95, 0.025, 0.12), (0, -0.0125, 0.875), 0.008, 2)
    bowl = [(0.0, 0.72), (0.06, 0.725), (0.14, 0.755), (0.19, 0.8), (0.21, 0.85), (0.214, 0.874), (0.245, 0.878), (0.25, 0.886), (0.215, 0.888)]
    oval_lathe("Basin", PINK, bowl, 0.75, centre=(0, -0.29))
    disk("Drain", CHROME, 0.022, 0.726, seg=12, xy=(0, -0.29))

# ---------------------------------------------------------------- the bow scale (origin = centre on the floor, window at the front -Y)

def scale():
    body = rbox("Body", "T-b_scale_top", (0.3, 0.34, 0.052), (0, 0, 0.006), 0.022, 4)
    rbox("Base", CHROME, (0.29, 0.33, 0.012), (0, 0, 0), 0.006, 2)
    # chrome bezel around the window (a frame of four bars)
    for (sx, sy, px, py) in ((0.14, 0.012, 0, -0.149), (0.14, 0.012, 0, -0.091), (0.012, 0.07, -0.064, -0.12), (0.012, 0.07, 0.064, -0.12)):
        rbox("Bezel", CHROME, (sx, sy, 0.01), (px, py, 0.056), 0.003, 2)
    # a little bow moulded on the top
    for s in (-1, 1):
        b = blob("Bow Loop", SHADE, (0.028 * s, 0.07, 0.06), (0.03, 0.018, 0.008), lump=0.1, subdiv=2, seed=7 + s)
    blob("Bow Knot", SHADE, (0, 0.07, 0.061), (0.012, 0.012, 0.009), lump=0.05, subdiv=2, seed=3)

# ---------------------------------------------------------------- Ana
# Unity: Ana's front = +z = Blender -Y. Origin = between her feet. She is ~2.0 m tall and hunched.
SKIN = "C-cfd4da-25"; BRUISE = "C-77637f-20"; SOCKET = "C-120a10-60"; LIPS = "C-66708f-35"
LACE = "T-fabric_white"; PINKC = "C-f7b3cf-30"; ROSE = "C-c58a98-25"; HAIR = "C-060406-75"
TAPE = "T-tape"; TUBE = "C-f2e07a-70"; STAIN = "C-6b4a42-10"; TAG = "T-paper_back"; BAND = "C-f4f4f6-50"
BUTTON = "C-3a3034-60"; TIPS = "C-1a1218-30"

NECK = Vector((0, -0.215, 1.69))      # head pivot (Unity: 0, 1.69, 0.215)

def ana():
    # ---- the body: one skin-modifier graph. hunched spine, bone-thin long limbs, knees and elbows wider than the limbs.
    V, E, R = [], [], []
    def add(p, r, parent=None):
        V.append(tuple(p)); R.append(r)
        i = len(V) - 1
        if parent is not None: E.append((parent, i))
        return i
    pelvis = add((0, 0.0, 1.0), (0.07, 0.05))
    waist = add((0, -0.015, 1.13), (0.048, 0.036), pelvis)
    chest = add((0, -0.055, 1.3), (0.075, 0.05), waist)
    upper = add((0, -0.11, 1.45), (0.08, 0.05), chest)
    neck0 = add((0, -0.165, 1.56), (0.03, 0.03), upper)
    neck1 = add((0, -0.2, 1.66), (0.024, 0.024), neck0)
    add((0, -0.225, 1.74), (0.022, 0.022), neck1)
    # legs
    for s in (-1, 1):
        hip = add((0.075 * s, 0.0, 0.97), (0.04, 0.04), pelvis)
        th = add((0.075 * s, 0.0, 0.77), (0.026, 0.026), hip)
        kn = add((0.078 * s, -0.012, 0.57), (0.038, 0.036), th)
        sh = add((0.078 * s, 0.0, 0.33), (0.022, 0.022), kn)
        an = add((0.078 * s, 0.012, 0.075), (0.026, 0.024), sh)
        add((0.082 * s, -0.12, 0.022), (0.022, 0.014), an)
    # arms: the left hangs, the right reaches for you. both far too long.
    def arm(s, pts):
        p = add((0.13 * s, -0.11, 1.47), (0.032, 0.03), upper)
        radii = [(0.02, 0.02), (0.034, 0.032), (0.017, 0.017), (0.022, 0.02), (0.024, 0.012)]
        for q, r in zip(pts, radii):
            p = add(q, r, p)
        hand = p
        for f in range(4):
            fx = (-0.018 + f * 0.012)
            base = V[hand]
            d = Vector(pts[-1]) - Vector(pts[-2]); d.normalize()
            k1 = add(Vector(base) + Vector((fx * s, -0.004, 0)) + d * 0.06, (0.0065, 0.0065), hand)
            k2 = add(Vector(base) + Vector((fx * s, -0.008 - 0.006 * f, 0)) + d * 0.12, (0.0058, 0.0058), k1)
            add(Vector(base) + Vector((fx * s, -0.016 - 0.01 * f, 0)) + d * 0.175, (0.005, 0.005), k2)
        return hand
    lh = arm(-1, [(-0.15, -0.1, 1.29), (-0.165, -0.09, 1.1), (-0.158, -0.105, 0.91), (-0.15, -0.12, 0.73), (-0.15, -0.125, 0.68)])
    rh = arm(1, [(0.16, -0.21, 1.37), (0.18, -0.32, 1.26), (0.2, -0.43, 1.2), (0.215, -0.55, 1.15), (0.22, -0.59, 1.13)])
    body = skin_body("Body", SKIN, V, E, R, sub=2)
    applied(body)

    # bruising at every joint
    for p, r in (((0.078, -0.03, 0.57), 0.036), ((-0.078, -0.03, 0.57), 0.036), ((-0.165, -0.09, 1.1), 0.03), ((0.18, -0.32, 1.26), 0.03),
                 ((0.082, 0.0, 0.08), 0.022), ((-0.082, 0.0, 0.08), 0.022), ((-0.15, -0.12, 0.73), 0.02), ((0.215, -0.55, 1.15), 0.02)):
        sphere("Bruise", BRUISE, p, (r, r, r), 10, 6)
    # fingertips gone dark
    for s, hand in ((-1, lh), (1, rh)):
        pass

    # ---- the face and head (all "Head ..." parts twitch together in Unity around NECK)
    hc = NECK + Vector((0, -0.04, 0.115))
    sk = sphere("Head Skull", SKIN, hc, (0.074, 0.086, 0.106), 24, 16)
    for v in sk.data.vertices:
        d = v.co - hc
        # narrow, sharp jaw; cheeks sucked in under the cheekbones; temples hollow
        if d.z < -0.01:
            k = min(1, (-d.z - 0.01) / 0.09)
            v.co.x = hc.x + d.x * (1 - 0.32 * k)
        if -0.065 < d.z < -0.005 and d.y < -0.02 and abs(d.x) > 0.025:
            v.co.x -= 0.008 * (1 if d.x > 0 else -1)
            v.co.y += 0.006
        if 0.0 < d.z < 0.03 and d.y < -0.04 and abs(d.x) > 0.045:   # cheekbones stand out
            v.co.y -= 0.004
    # deep sockets, one open staring eye, a bandaged one
    sphere("Head Socket L", SOCKET, hc + Vector((-0.029, -0.071, 0.02)), (0.02, 0.012, 0.014), 12, 8)
    sphere("Head Socket R", SOCKET, hc + Vector((0.029, -0.071, 0.02)), (0.02, 0.012, 0.014), 12, 8)
    sphere("Head Eye R", "C-cfc9bd-50", hc + Vector((0.029, -0.077, 0.019)), (0.008, 0.004, 0.0055), 10, 6)
    sphere("Head Pupil R", SOCKET, hc + Vector((0.029, -0.0808, 0.019)), (0.0018, 0.001, 0.0018), 8, 4)
    sphere("Head Ring L", BRUISE, hc + Vector((-0.029, -0.07, 0.006)), (0.024, 0.01, 0.02), 12, 8)
    sphere("Head Ring R", BRUISE, hc + Vector((0.029, -0.07, 0.006)), (0.024, 0.01, 0.02), 12, 8)
    rbox("Head Bandage", TAPE, (0.05, 0.012, 0.036), hc + Vector((-0.03, -0.081, 0.001)), 0.008, 2)
    ring = [tuple(hc + Vector((0.079 * math.cos(a), 0.09 * math.sin(a), 0.03 + 0.012 * math.sin(a)))) for a in [2 * math.pi * k / 24 for k in range(25)]]
    tube("Head Bandage Wrap", TAPE, ring, 0.006, sides=6)
    sphere("Head Nose", SKIN, hc + Vector((0, -0.085, -0.012)), (0.009, 0.013, 0.019), 10, 6)
    # mouth hanging a little open, lips gone blue
    sphere("Head Lips", LIPS, hc + Vector((0, -0.07, -0.063)), (0.016, 0.006, 0.008), 12, 8)
    sphere("Head Mouth", SOCKET, hc + Vector((0, -0.0745, -0.065)), (0.009, 0.004, 0.005), 12, 8)
    # feeding tube: in the left nostril, taped across the cheek, behind the ear
    tp = [hc + Vector((-0.005, -0.09, -0.024)), hc + Vector((-0.018, -0.092, -0.032)), hc + Vector((-0.046, -0.08, -0.026)),
          hc + Vector((-0.07, -0.048, -0.02)), hc + Vector((-0.078, -0.01, -0.03)), hc + Vector((-0.066, 0.02, -0.075))]
    tube("Head Tube", TUBE, [tuple(p) for p in tp], 0.0026, sides=6)
    rbox("Head Cheek Tape", TAPE, (0.032, 0.006, 0.026), hc + Vector((-0.048, -0.079, -0.042)), 0.004, 2)
    # hair: a cap over the crown and back, then the hime cut built from strands:
    # blunt bangs cut straight at the brow, blunt side locks cut at the jaw.
    cap = sphere("Head Hair Cap", HAIR, hc + Vector((0, 0.008, 0.008)), (0.082, 0.093, 0.112), 24, 16)
    bm = bmesh.new(); bm.from_mesh(cap.data)
    face_hole = [f for f in bm.faces if (f.calc_center_median() - hc).y < -0.035 and (f.calc_center_median() - hc).z < 0.045]
    bmesh.ops.delete(bm, geom=face_hole, context="FACES")
    bm.to_mesh(cap.data); bm.free()
    solidify(cap, 0.004)
    for i in range(15):                       # bangs
        x = -0.062 + i * 0.0089
        top = hc + Vector((x * 0.7, -0.03, 0.1))
        mid = hc + Vector((x * 1.02, -0.082, 0.065))
        cut = hc + Vector((x * 1.04, -0.091, 0.034))
        tube("Head Bang", HAIR, [tuple(top), tuple(mid), tuple(cut)], 0.0058, sides=5)
    for s in (-1, 1):                         # side locks
        for i in range(5):
            x = s * (0.064 + i * 0.006)
            tube("Head Side Lock", HAIR, [tuple(hc + Vector((x * 0.9, -0.05 + i * 0.006, 0.07))), tuple(hc + Vector((x * 1.04, -0.062 + i * 0.006, 0.0))),
                                          tuple(hc + Vector((x * 1.02, -0.06 + i * 0.006, -0.085)))], 0.0055, sides=5)
    for i in range(4):                        # wet strands stuck across the face
        x = -0.026 + i * 0.016
        tube("Head Strand", HAIR, [tuple(hc + Vector((x, -0.088, 0.04))), tuple(hc + Vector((x * 1.2, -0.094, -0.03))),
                                   tuple(hc + Vector((x * 1.25 + 0.006, -0.09, -0.12))), tuple(hc + Vector((x * 1.25, -0.07, -0.22)))], 0.0026, sides=4)
    # frilled headband
    hb = [tuple(hc + Vector((0.085 * math.cos(a), 0.085 * math.sin(a) * 0.55 + 0.01, 0.09 + 0.022 * math.sin(a)))) for a in [math.pi * k / 12 for k in range(13)]]
    tube("Head Headband", LACE, hb, 0.009, sides=8)
    for k in range(9):       # little lace frills sitting along the band
        a = math.pi * (k + 1) / 10
        sphere("Head Frill", PINKC if k % 2 else LACE, tuple(hc + Vector((0.087 * math.cos(a), 0.087 * math.sin(a) * 0.55 + 0.01, 0.094 + 0.022 * math.sin(a)))), (0.012, 0.012, 0.007), 8, 5)

    # tilt the whole head over, too far, like it's barely held on
    for o in list(bpy.context.scene.collection.objects):
        if o.name.startswith("Head "):
            rotate(o, "Y", -28, NECK)
            rotate(o, "X", 6, NECK)

    # ---- the long wet hair down her back (doesn't twitch)
    rr = random.Random(5)
    for i in range(26):
        a = -1.2 + 2.4 * i / 25
        start = NECK + Vector((0.07 * math.sin(a), 0.05 + 0.03 * math.cos(a), 0.16))
        pts = [start]
        p = Vector(start)
        for j in range(7):
            p = p + Vector((rr.uniform(-0.012, 0.012) + 0.01 * math.sin(a), 0.025 if j < 2 else 0.01, -0.17))
            pts.append(Vector(p))
        tube("Hair Strand", HAIR, [tuple(q) for q in pts], 0.0055, sides=4, taper=[1, 1, 1, 0.9, 0.85, 0.7, 0.55, 0.35])

    # ---- the outfit: pink and white, sweet from a distance
    # blouse: a lace shell over the torso, torn open over the ribs on the left
    bv, be, br = [(0, 0.0, 1.06), (0, -0.015, 1.13), (0, -0.055, 1.3), (0, -0.11, 1.45), (0, -0.155, 1.54)], [(0, 1), (1, 2), (2, 3), (3, 4)], \
                 [(0.072, 0.054), (0.058, 0.045), (0.085, 0.062), (0.09, 0.06), (0.05, 0.045)]
    blouse = skin_body("Blouse", LACE, bv, be, br, sub=2)
    applied(blouse)
    bm = bmesh.new(); bm.from_mesh(blouse.data)
    tear = [f for f in bm.faces if f.calc_center_median().x < -0.03 and 1.2 < f.calc_center_median().z < 1.36 and f.calc_center_median().y < -0.03]
    bmesh.ops.delete(bm, geom=tear, context="FACES")
    bm.to_mesh(blouse.data); bm.free()
    solidify(blouse, 0.002)
    for k in range(4):     # ribs in the tear
        z = 1.23 + k * 0.032
        tube("Rib", BRUISE, [(-0.03, -0.1, z), (-0.06, -0.09, z - 0.004), (-0.08, -0.06, z - 0.01)], 0.004, sides=5)
    # lacing down the front + ruffles each side
    for k in range(7):
        z = 1.15 + k * 0.05
        y = -0.06 - 0.06 * (z - 1.15) / 0.35 - 0.035
        tube("Lacing", ROSE, [(-0.025, y - 0.004, z), (0.025, y - 0.004, z + 0.03)], 0.003, sides=5)
        tube("Lacing", ROSE, [(0.025, y - 0.004, z), (-0.025, y - 0.004, z + 0.03)], 0.003, sides=5)
        for s in (-1, 1):
            blob("Ruffle", LACE, (0.045 * s, y + 0.002, z + 0.015), (0.022, 0.008, 0.02), lump=0.3, subdiv=1, seed=k * 2 + s)
    blob("Collar Bow", PINKC, (0, -0.17, 1.47), (0.04, 0.014, 0.018), lump=0.2, subdiv=2, seed=11)
    ring_ruffle("High Collar", LACE, 0.034, 0.042, 1.6, 1.53, waves=0, amp=0, seg=24, rows=1, centre=(0, -0.175))
    ring_ruffle("Collar Frill", PINKC, 0.036, 0.055, 1.61, 1.595, waves=12, amp=0.008, seg=36, rows=2, centre=(0, -0.18))
    for s in (-1, 1):
        blob("Puff Sleeve", LACE, (0.135 * s, -0.11, 1.45), (0.055, 0.05, 0.045), lump=0.18, subdiv=2, seed=20 + s)
        ring_ruffle("Sleeve Frill", PINKC, 0.04, 0.05, 1.41, 1.395, waves=9, amp=0.006, seg=28, rows=2, centre=(0.14 * s, -0.11))
    # skirt: three ruffled tiers, the hem stained
    ring_ruffle("Skirt Tier 3", LACE, 0.075, 0.2, 1.13, 1.04, waves=11, amp=0.014, centre=(0, -0.01), sy=0.85, phase=0.3)
    ring_ruffle("Skirt Tier 2", PINKC, 0.15, 0.26, 1.07, 0.97, waves=13, amp=0.018, centre=(0, -0.005), sy=0.85, phase=1.1)
    ring_ruffle("Skirt Tier 1", LACE, 0.21, 0.32, 1.0, 0.89, waves=15, amp=0.02, centre=(0, 0.0), sy=0.85, phase=2.0)
    ring_ruffle("Skirt Hem Stain", STAIN, 0.312, 0.322, 0.905, 0.888, waves=15, amp=0.02, rows=1, centre=(0, 0.0), sy=0.85, phase=2.0)
    for s in (-1, 1):
        blob("Bloomers", PINKC, (0.075 * s, 0.0, 0.9), (0.06, 0.06, 0.05), lump=0.15, subdiv=2, seed=30 + s)
        ring_ruffle("Bloomer Cuff", LACE, 0.035, 0.05, 0.875, 0.855, waves=10, amp=0.006, seg=28, rows=2, centre=(0.075 * s, 0.0))
        # lace band above the knee with a bow (the knees stay bare)
        ring_ruffle("Stocking Band", LACE, 0.03, 0.031, 0.74, 0.66, waves=0, amp=0, seg=20, rows=1, centre=(0.076 * s, -0.004))
        blob("Stocking Bow", PINKC, (0.076 * s + 0.012 * s, -0.035, 0.74), (0.022, 0.01, 0.014), lump=0.2, subdiv=1, seed=40 + s)
        # slouched button leg warmers
        lw = ring_ruffle("Leg Warmer", LACE, 0.04, 0.036, 0.37, 0.06, waves=6, amp=0.006, seg=24, rows=8, centre=(0.078 * s, 0.006))
        ring_ruffle("Warmer Cuff", PINKC, 0.044, 0.046, 0.385, 0.35, waves=8, amp=0.004, seg=24, rows=1, centre=(0.078 * s, 0.006))
        for b in range(4):
            sphere("Button", BUTTON, (0.078 * s + 0.036 * s, 0.0, 0.11 + b * 0.065), (0.007, 0.007, 0.007), 8, 5)
    # toe tag on the right big toe
    rbox("Toe Tag", TAG, (0.035, 0.004, 0.05), (0.1, -0.16, 0.0), 0.003, 1)
    tube("Tag String", "C-8a7f74-10", [(0.085, -0.13, 0.03), (0.095, -0.155, 0.03)], 0.0015, sides=4)
    # hospital bracelet on the left wrist
    ring_ruffle("Hospital Bracelet", BAND, 0.024, 0.024, 0.76, 0.745, waves=0, amp=0, seg=20, rows=1, centre=(-0.152, -0.118))
    rbox("Bracelet Label", PINKC, (0.016, 0.004, 0.012), (-0.152, -0.144, 0.746), 0.002, 1)
    # fingertips
    for p in [(-0.15, -0.14, 0.505), (-0.162, -0.16, 0.5), (-0.138, -0.15, 0.51), (-0.174, -0.17, 0.505)]:
        sphere("Fingertip", TIPS, p, (0.006, 0.006, 0.008), 8, 5)
    # the feeding tube carries on from behind her ear, down her neck and chest, and trails behind her on the floor
    tube("Tube Body", TUBE, [(-0.06, -0.2, 1.62), (-0.05, -0.19, 1.55), (-0.04, -0.17, 1.45), (-0.09, -0.12, 1.2), (-0.17, -0.05, 0.95),
                              (-0.19, 0.05, 0.6), (-0.16, 0.15, 0.25), (-0.12, 0.25, 0.01), (-0.05, 0.6, 0.006), (0.1, 1.0, 0.006), (0.05, 1.5, 0.006)], 0.0028, sides=6)
    # burial veil from the headband, down her back
    vv, vf = [], []
    cols, rows = 12, 10
    for j in range(rows + 1):
        for i in range(cols + 1):
            u = i / cols - 0.5; t = j / rows
            x = u * (0.2 + 0.22 * t)
            y = 0.03 + 0.06 * t + 0.015 * math.sin(i * 1.7 + j)
            z = 1.9 - 0.95 * t
            vv.append((x, y, z))
    for j in range(rows):
        for i in range(cols):
            a = j * (cols + 1) + i
            vf.append([a, a + 1, a + cols + 2, a + cols + 1])
    veil = make("Veil", LACE, vv, vf, None, True)
    solidify(veil, 0.002)

BUILD = {"toilet": toilet, "tub": tub, "vanity": vanity, "scale": scale, "ana": ana}

def run(names=None):
    os.makedirs(OUT, exist_ok=True)
    made = {}
    for name in (names or BUILD):
        clear()
        model(name, BUILD[name])
        made[name] = export(name)
    return made

# ---------------------------------------------------------------- previews (not exported)

def preview(path, loc, target, lens=50, res=(720, 960)):
    sc = bpy.context.scene
    try: sc.render.engine = "BLENDER_EEVEE_NEXT"
    except Exception: sc.render.engine = "BLENDER_EEVEE"
    sc.render.resolution_x, sc.render.resolution_y = res
    w = sc.world or bpy.data.worlds.new("W"); sc.world = w; w.use_nodes = True
    w.node_tree.nodes["Background"].inputs[0].default_value = (0.22, 0.2, 0.21, 1)
    def get(name, make_):
        o = bpy.data.objects.get(name)
        if o is None:
            o = make_(); o.name = name
        if o.name not in sc.collection.objects: sc.collection.objects.link(o)
        o["cutter"] = True
        return o
    c = get("PrevCam", lambda: bpy.data.objects.new("PrevCam", bpy.data.cameras.new("PrevCam")))
    c.location = loc; c.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler(); c.data.lens = lens
    sc.camera = c
    k = get("KeyL", lambda: bpy.data.objects.new("KeyL", bpy.data.lights.new("KeyL", "AREA")))
    k.location = Vector(target) + Vector((-1.2, -2.0, 1.6)); k.data.energy = 400; k.rotation_euler = (Vector(target) - k.location).to_track_quat('-Z', 'Y').to_euler()
    f = get("FillL", lambda: bpy.data.objects.new("FillL", bpy.data.lights.new("FillL", "AREA")))
    f.location = Vector(target) + Vector((1.5, -1.2, 0.3)); f.data.energy = 150; f.rotation_euler = (Vector(target) - f.location).to_track_quat('-Z', 'Y').to_euler()
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)

# ================================================================ Ana v2: a real human base (MPFB), made skeletal
import importlib

def _mpfb(mod):
    return importlib.import_module("bl_ext.blender_org.mpfb." + mod)

def _rot_world(arm, name, axis, deg):
    pb = arm.pose.bones[name]
    M = arm.matrix_world
    h = M @ pb.head
    R = Matrix.Translation(h) @ Matrix.Rotation(math.radians(deg), 4, axis) @ Matrix.Translation(-h)
    pb.matrix = M.inverted() @ R @ M @ pb.matrix
    bpy.context.view_layer.update()

def _aim(arm, name, direction):
    pb = arm.pose.bones[name]
    M = arm.matrix_world
    h, t = M @ pb.head, M @ pb.tail
    q = (t - h).normalized().rotation_difference(Vector(direction).normalized())
    R = Matrix.Translation(h) @ q.to_matrix().to_4x4() @ Matrix.Translation(-h)
    pb.matrix = M.inverted() @ R @ M @ pb.matrix
    bpy.context.view_layer.update()

def ana_body():
    """Returns (body object, landmarks dict). Landmarks are world-space points from the posed skeleton."""
    bpy.ops.mpfb.create_human()
    hum = bpy.context.active_object
    if hum is None or hum.type != "MESH":
        hum = [o for o in bpy.data.objects if o.type == "MESH" and "Human" in o.name][-1]
    HOP = _mpfb("entities.objectproperties").HumanObjectProperties
    TS = _mpfb("services.targetservice").TargetService
    for k, v in dict(gender=0.0, age=0.52, muscle=0.0, weight=0.0, proportions=0.2, height=1.0, cupsize=0.0, firmness=0.4,
                     asian=0.34, caucasian=0.33, african=0.33).items():
        HOP.set_value(k, v, entity_reference=hum)
    TS.reapply_macro_details(hum)
    bpy.context.view_layer.objects.active = hum
    hum.select_set(True)
    bpy.ops.mpfb.add_standard_rig()
    arm = hum.parent if hum.parent and hum.parent.type == "ARMATURE" else [o for o in bpy.data.objects if o.type == "ARMATURE"][-1]

    # drop the helper geometry (eyes, teeth, joints, skirt/tights proxies) so vertex indices stay stable
    bm = bmesh.new(); bm.from_mesh(hum.data)
    dl = bm.verts.layers.deform.active
    helper_idx = {g.index for g in hum.vertex_groups if g.name.startswith("helper") or g.name.startswith("joint")}
    kill = [v for v in bm.verts if any(gi in helper_idx and w > 0.5 for gi, w in v[dl].items())]
    bmesh.ops.delete(bm, geom=kill, context="VERTS")
    bm.to_mesh(hum.data); bm.free()
    for m in list(hum.modifiers):
        if m.type == "MASK": hum.modifiers.remove(m)

    # ---- the pose: hunched, the head fallen sideways, left arm hanging, right arm reaching for you
    for n, d in (("spine03", 9), ("spine02", 9), ("spine01", 8), ("neck01", -8), ("neck02", -12)):
        _rot_world(arm, n, "X", d)
    _rot_world(arm, "head", "Y", 32)
    _rot_world(arm, "head", "X", -4)
    _aim(arm, "upperarm01.L", (0.12, -0.08, -1))
    _aim(arm, "lowerarm01.L", (0.03, -0.14, -1))
    _aim(arm, "wrist.L", (0.0, -0.1, -1))
    _aim(arm, "upperarm01.R", (-0.22, -0.5, -0.84))
    _aim(arm, "lowerarm01.R", (-0.1, -0.85, -0.5))
    _aim(arm, "wrist.R", (0.0, -0.7, -0.7))
    for s in ("L", "R"):
        for f in range(2, 6):
            _rot_world(arm, f"finger{f}-2.{s}", "X", -12 if s == "R" else 0)
    # too long: arms, hands, fingers
    for s in ("L", "R"):
        arm.pose.bones[f"upperarm01.{s}"].scale = (1, 1.14, 1)
        arm.pose.bones[f"lowerarm01.{s}"].scale = (1, 1.1, 1)
        for f in range(1, 6):
            arm.pose.bones[f"finger{f}-1.{s}"].scale = (1, 1.3, 1)
        arm.pose.bones[f"upperleg01.{s}"].scale = (1, 1.05, 1)
    arm.pose.bones["neck01"].scale = (1, 1.25, 1)
    bpy.context.view_layer.update()

    M = arm.matrix_world
    L = {}
    for pb in arm.pose.bones:
        L[pb.name] = (M @ pb.head, M @ pb.tail)

    # ---- bake the posed body to a plain mesh, keeping the weights for the thinning below
    weights = []
    gname = {g.index: g.name for g in hum.vertex_groups}
    for v in hum.data.vertices:
        weights.append({gname[g.group]: g.weight for g in v.groups if g.weight > 0.02 and gname[g.group] in L})
    dg = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(hum.evaluated_get(dg))
    body = bpy.data.objects.new("Body--" + SKIN, me)
    body.data.materials.clear(); body.data.materials.append(material(SKIN))
    bpy.context.scene.collection.objects.link(body)
    bpy.data.objects.remove(hum, do_unlink=True)
    bpy.data.objects.remove(arm, do_unlink=True)

    # ---- make her skeletal: pull every vertex toward its bones. limbs to the bone, joints left knobby.
    def factor(bone, t):
        b = bone
        joint = t < 0.14 or t > 0.86
        if b.startswith(("upperarm", "lowerarm")): return 0.8 if joint else 0.52
        if b.startswith(("upperleg", "lowerleg")): return 0.84 if joint else 0.55
        if b.startswith("breast"): return 0.45
        if b.startswith("spine") or b.startswith("pelvis"): return 0.8
        if b.startswith("neck"): return 0.7
        if b.startswith("clavicle") or b.startswith("shoulder"): return 0.85
        return 1.0
    verts = body.data.vertices
    chest_lo = L["spine03"][0].z; chest_hi = L["spine01"][1].z
    spine_mid = (L["spine02"][0] + L["spine02"][1]) / 2
    for v, ws in zip(verts, weights):
        if not ws: continue
        P = v.co.copy()
        tot = sum(ws.values()); acc = Vector((0, 0, 0))
        for b, w in ws.items():
            h, t = L[b]
            seg = t - h; ln = seg.length_squared
            u = max(0.0, min(1.0, (P - h).dot(seg) / ln)) if ln > 1e-9 else 0.0
            C = h + seg * u
            acc += (C + (P - C) * factor(b, u)) * w
        Q = acc / tot
        # ribs: ridges across the chest and sides
        sp = ws.get("spine02", 0) + ws.get("spine03", 0) + ws.get("spine01", 0) * 0.5
        if sp > 0.3 and chest_lo + 0.03 < P.z < chest_hi - 0.03:
            d = Q - Vector((spine_mid.x, spine_mid.y, Q.z))
            ridge = 0.5 + 0.5 * math.cos(2 * math.pi * (P.z - chest_lo) / 0.034)
            front = max(0.0, -(P.y - spine_mid.y)) / 0.12      # mostly the front and sides
            Q = Q - d * 0.2 * (1 - ridge) * min(1, sp) * min(1.0, 0.4 + front)
        v.co = Q
    # collarbones and hip bones stand out; cheeks and eyes sink
    def push(center, radius, amount):
        c = Vector(center)
        for v in verts:
            d = (v.co - c).length
            if d < radius:
                n = v.normal
                v.co += n * amount * (1 - d / radius) ** 2
    for s in ("L", "R"):
        h, t = L[f"clavicle.{s}"]
        for k in range(5):
            push(h.lerp(t, 0.15 + k * 0.17) + Vector((0, -0.01, 0.005)), 0.035, 0.007)
        push(L[f"pelvis.{s}"][1] + Vector((0, -0.05, 0.07)), 0.05, 0.012)
        eye = L[f"eye.{s}"][0]
        push(eye, 0.03, -0.006)
        push(eye + Vector((0.035 * (1 if s == "L" else -1), -0.01, -0.045)), 0.03, -0.009)   # hollow cheek
    body.data.update()
    k = 0.86
    for v in verts: v.co *= k
    for n in L: L[n] = (L[n][0] * k, L[n][1] * k)
    body.data.update()
    smooth(body)
    return body, L, weights


HEAD_BONES = ("head", "jaw", "neck03", "special", "oris", "levator", "orbicularis", "eye", "temporalis", "oculi", "risorius", "tongue")

def ana():
    from mathutils.kdtree import KDTree
    body, L, W = ana_body()
    me = body.data
    me.calc_loop_triangles() if hasattr(me, "calc_loop_triangles") else None
    verts = me.vertices
    kd = KDTree(len(verts))
    for v in verts: kd.insert(v.co, v.index)
    kd.balance()

    def surf(p, off=0.0):
        co, i, d = kd.find(Vector(p))
        return verts[i].co + verts[i].normal * off

    def dominant(i):
        w = W[i]
        return max(w, key=w.get) if w else ""

    def copy_faces(name, code, keep_vert, off, solid=0.0):
        """Copy the body's faces whose verts all pass keep_vert, pushed out along the normals: clothes / decals that fit."""
        idx = [v.index for v in verts if keep_vert(v)]
        keep = set(idx)
        faces = [list(p.vertices) for p in me.polygons if all(i in keep for i in p.vertices)]
        used = sorted({i for f in faces for i in f})
        remap = {o: n for n, o in enumerate(used)}
        vs = [tuple(verts[o].co + verts[o].normal * off) for o in used]
        ob = make(name, code, vs, [[remap[i] for i in f] for f in faces], None, True)
        if solid: solidify(ob, solid)
        return ob

    # ---- split the head off the body, so it can twitch on its own in Unity
    headset = {v.index for v in verts if dominant(v.index).startswith(HEAD_BONES)}
    bm = bmesh.new(); bm.from_mesh(me)
    bm.verts.ensure_lookup_table()
    hf = [f for f in bm.faces if all(v.index in headset for v in f.verts)]
    hb = bmesh.new()
    vm = {}
    for f in hf:
        for v in f.verts:
            if v.index not in vm: vm[v.index] = hb.verts.new(v.co)
        hb.faces.new([vm[v.index] for v in f.verts])
    hme = bpy.data.meshes.new("Head Skin"); hb.to_mesh(hme); hb.free()
    head_ob = bpy.data.objects.new("Head Skin--" + SKIN, hme); head_ob.data.materials.append(material(SKIN))
    bpy.context.scene.collection.objects.link(head_ob); smooth(head_ob)
    bmesh.ops.delete(bm, geom=hf, context="FACES_ONLY")
    bm.to_mesh(me); bm.free()
    me.update()

    # ---- head frame from the eyes
    eL, eR = L["eye.L"][0], L["eye.R"][0]
    up = (L["head"][1] - L["head"][0]).normalized()       # the head bone runs up through the skull
    right = (eL - eR); right = (right - up * right.dot(up)).normalized()   # toward her left
    fwd = right.cross(up).normalized()                     # out of her face
    em = (eL + eR) / 2
    hc = em - fwd * 0.075 + up * 0.02
    def HP(x, f, z): return hc + right * x + fwd * f + up * z
    def local(p):
        d = Vector(p) - hc
        return d.dot(right), d.dot(fwd), d.dot(up)

    # ---- exact surface queries on the head (smooth, not snapped to vertices)
    from mathutils.bvhtree import BVHTree
    hv = head_ob.data.vertices
    hbvh = BVHTree.FromPolygons([v.co.copy() for v in hv], [list(p.vertices) for p in head_ob.data.polygons])
    bbvh = BVHTree.FromPolygons([v.co.copy() for v in verts], [list(p.vertices) for p in me.polygons])
    def hit(tree, p):
        co, n, i, d = tree.find_nearest(Vector(p))
        return co, n
    def hsurf(p, off=0.0):
        co, n = hit(hbvh, p)
        return co + n * off
    def outside(tree, p, off):
        """keep a point at least `off` above the surface (for hair that has to sit on the head)"""
        p = Vector(p)
        co, n = hit(tree, p)
        if (p - co).dot(n) < off: return co + n * off
        return p

    def decal(name, code, center, ra, rb, off, tree=None, rings=5, seg=28, square=False, spin=0.0, solid=0.0):
        """A smooth oval (or rounded rectangle) lying on the skin: bandage, lips, bruises, tape."""
        tree = tree or hbvh
        S, N = hit(tree, center)
        a_ = right - N * right.dot(N); a_.normalize()
        b_ = N.cross(a_)
        ca, sa = math.cos(spin), math.sin(spin)
        a_, b_ = a_ * ca + b_ * sa, b_ * ca - a_ * sa
        vs = [tuple(hit(tree, S)[0] + N * off)]
        for r in range(1, rings + 1):
            k = r / rings
            for j in range(seg):
                t = 2 * math.pi * j / seg
                c, s_ = math.cos(t), math.sin(t)
                if square:
                    e = 0.25
                    c = math.copysign(abs(c) ** e, c); s_ = math.copysign(abs(s_) ** e, s_)
                P = S + a_ * (ra * k * c) + b_ * (rb * k * s_)
                co, n = hit(tree, P)
                vs.append(tuple(co + n * off))
        fs = []
        for j in range(seg):
            fs.append([0, 1 + j, 1 + (j + 1) % seg])
        for r in range(rings - 1):
            o0, o1 = 1 + r * seg, 1 + (r + 1) * seg
            for j in range(seg):
                j2 = (j + 1) % seg
                fs.append([o0 + j, o1 + j, o1 + j2, o0 + j2])
        ob = make(name, code, vs, fs, None, True)
        if solid: solidify(ob, solid)
        return ob

    def pad(name, code, centre, normal, ra, rb, off, bulge=0.004, square=True, spin=0.0, solid=0.0, rings=5, seg=28):
        N = Vector(normal).normalized()
        a_ = right - N * right.dot(N); a_.normalize(); b_ = N.cross(a_)
        ca, sa = math.cos(spin), math.sin(spin)
        a_, b_ = a_ * ca + b_ * sa, b_ * ca - a_ * sa
        C = Vector(centre)
        vs = [tuple(outside(hbvh, C + N * bulge, off))]
        for r in range(1, rings + 1):
            k = r / rings
            for j in range(seg):
                t = 2 * math.pi * j / seg
                c, s_ = math.cos(t), math.sin(t)
                if square:
                    c = math.copysign(abs(c) ** 0.3, c); s_ = math.copysign(abs(s_) ** 0.3, s_)
                P = C + a_ * (ra * k * c) + b_ * (rb * k * s_) + N * bulge * (1 - k * k)
                vs.append(tuple(outside(hbvh, P, off)))
        fs = [[0, 1 + j, 1 + (j + 1) % seg] for j in range(seg)]
        for r in range(rings - 1):
            o0, o1 = 1 + r * seg, 1 + (r + 1) * seg
            for j in range(seg):
                j2 = (j + 1) % seg
                fs.append([o0 + j, o1 + j, o1 + j2, o0 + j2])
        ob = make(name, code, vs, fs, None, True)
        if solid: solidify(ob, solid)
        return ob

    # ---- eyes: one open and staring, one under a bandage
    rad = 0.0105
    sphere("Head Eye R", "C-d6d0c2-55", eR + fwd * 0.001, (rad, rad, rad), 14, 10)
    sphere("Head Iris R", "C-2a2224-70", eR + fwd * (rad * 0.93), (0.0042, 0.0042, 0.0026), 10, 6)
    sphere("Head Eye L", "C-d6d0c2-55", eL + fwd * 0.001, (rad, rad, rad), 14, 10)
    # bruised, sunken ring around the open eye
    decal("Head Socket R", BRUISE, eR + fwd * 0.02 - up * 0.017, 0.019, 0.008, 0.0006)        # the dark hollow under the open eye
    # gauze over the left eye, raised, with two strips of tape across it
    gz = eL + fwd * (rad + 0.004)
    pad("Head Bandage", TAPE, gz, fwd, 0.029, 0.023, 0.004, bulge=0.006, square=False, solid=0.003)
    # blue lips, the mouth hanging very slightly open
    mouth = hsurf(em - up * 0.07 + fwd * 0.06)
    decal("Head Lips", LIPS, mouth, 0.021, 0.0085, 0.0008)
    decal("Head Mouth", SOCKET, mouth - up * 0.0005, 0.014, 0.0022, 0.0014)

    # ---- the feeding tube: left nostril, taped on the cheek, behind the ear, down the neck... and on, to the floor
    nose = hsurf(em - up * 0.04 + fwd * 0.06 + right * 0.007, 0.0025)
    cheek = hsurf(em - up * 0.052 + right * 0.046 + fwd * 0.03, 0.0035)
    ear = hsurf(hc + right * 0.08 - up * 0.02, 0.004)
    behind = hsurf(hc + right * 0.06 - up * 0.075 - fwd * 0.03, 0.004)
    path = [nose]
    for k in range(1, 6): path.append(hsurf(nose.lerp(cheek, k / 5) + fwd * 0.01, 0.0035))
    for k in range(1, 5): path.append(hsurf(cheek.lerp(ear, k / 4) + (hc - cheek).normalized() * -0.01, 0.0035))
    path.append(behind)
    tube("Head Tube", TUBE, [tuple(p) for p in path], 0.0025, sides=6)
    decal("Head Cheek Tape", TAPE, cheek, 0.017, 0.012, 0.0055, square=True, spin=0.4)
    n0 = surf(L["neck02"][0] + right * 0.03, 0.004)
    c0 = surf(L["clavicle.L"][0].lerp(L["clavicle.L"][1], 0.4) - Vector((0, 0.01, 0.01)), 0.012)
    tube("Tube Body", TUBE, [tuple(behind), tuple(n0), tuple(c0), (c0.x + 0.03, c0.y - 0.02, 1.35), (0.17, -0.11, 1.15), (0.27, -0.06, 0.98),
                             (0.24, -0.02, 0.6), (0.2, 0.04, 0.25), (0.16, 0.12, 0.008), (0.05, 0.5, 0.006), (0.12, 0.9, 0.006), (0.02, 1.4, 0.006)], 0.0028, sides=6)

    # ---- hair: a hime cut built from smooth sheets.
    def back_at(z):
        sp = [L[n][0] for n in ("spine01", "spine02", "spine03", "spine04", "spine05")] + [L["spine01"][1]]
        sp.sort(key=lambda q: q.z)
        for a_, b_ in zip(sp, sp[1:]):
            if a_.z <= z <= b_.z:
                t = (z - a_.z) / max(1e-6, b_.z - a_.z); return a_.lerp(b_, t)
        return sp[0] if z < sp[0].z else sp[-1]

    def sheet(name, code, grid, solid=0.007, groove=0.0):
        nv, nu = len(grid), len(grid[0])
        vs = []
        for j, row in enumerate(grid):
            for i, p in enumerate(row):
                vs.append(tuple(p))
        fs = []
        for j in range(nv - 1):
            for i in range(nu - 1):
                a_ = j * nu + i
                fs.append([a_, a_ + 1, a_ + nu + 1, a_ + nu])
        ob = make(name, code, vs, fs, None, True)
        if solid: solidify(ob, solid)
        return ob

    def around(phi, z, R=0.12):
        """a direction from the skull centre: phi = 0 is the face, +90 her left, 180 the back"""
        ph = math.radians(phi)
        return hc + (right * math.sin(ph) + fwd * math.cos(ph)) * R + up * z

    # the crown: a smooth dome over the whole skull, down to a hairline
    crown = []
    for j in range(13):
        row = []
        for i in range(37):
            ph = -180 + 360 * i / 36
            front = max(0.0, math.cos(math.radians(ph)))
            low = 0.09 * front + (-0.11) * (1 - front)          # hairline: high at the forehead, low at the nape
            z = 0.16 - (0.16 - low) * (j / 12)
            row.append(outside(hbvh, hsurf(around(ph, z), 0.0), 0.007))
        crown.append(row)
    sheet("Head Hair Crown", HAIR, crown, solid=0.006)
    # blunt bangs: straight across, cut just over the brows
    bangs = []
    for j in range(8):
        v = j / 7
        row = []
        for i in range(25):
            ph = -72 + 144 * i / 24
            z = 0.13 - (0.13 - 0.028) * v
            p = hsurf(around(ph, z, 0.13), 0.0085 + 0.0008 * math.sin(i * 2.6))
            row.append(p)
        bangs.append(row)
    sheet("Head Bangs", HAIR, bangs, solid=0.006)
    # hime side locks: straight down beside the cheeks, cut sharp at the jaw
    for sgn in (-1, 1):
        tops = [hsurf(around(sgn * (62 + 28 * i / 5), 0.075, 0.13), 0.013) for i in range(6)]
        lock = []
        for j in range(9):
            v = j / 8
            dz = -(0.075 + 0.09) * v
            lock.append([outside(hbvh, t + up * dz, 0.012) for t in tops])
        sheet("Head Side Lock", HAIR, lock, solid=0.008)
    # the long hair: from behind the ears and the back of the head, over her hunched back, down past the knees.
    # its own object, not part of the head, so it hangs while the head twitches.
    rr = random.Random(9)
    locks = 7
    for lk in range(locks):
        c0 = -95 + 190 * lk / locks + 3
        c1 = -95 + 190 * (lk + 1) / locks - 3
        end = 0.44 + rr.uniform(0, 0.16)
        cols = 5
        rows_ = []
        for z in (0.08, 0.0, -0.08):
            rows_.append([hsurf(around(180 + (c0 + (c1 - c0) * i / (cols - 1)) * 0.9, z, 0.13), 0.013) for i in range(cols)])
        nape = rows_[-1]
        top = min(p.z for p in nape) - 0.04
        z = top
        while z > end:
            C = back_at(z)
            k = min(1.0, (top - z) / 0.7)
            Wd = 0.11 + 0.08 * k
            wave = 0.008 * math.sin(z * 18 + lk)
            row = []
            for i in range(cols):
                th = math.radians(c0 + (c1 - c0) * i / (cols - 1))
                q = Vector((C.x + Wd * math.sin(th) + wave, C.y + 0.085 + 0.045 * math.cos(th) + 0.02 * k, z))
                if z > top - 0.12:
                    t = (top - z) / 0.12
                    q = nape[i].lerp(q, 0.35 + 0.65 * t); q.z = z
                row.append(outside(bbvh, q, 0.02))
            rows_.append(row)
            z -= 0.08
        # taper the tip into a point-ish ragged end
        last = rows_[-1]
        mid = sum(last, Vector()) / len(last)
        rows_.append([mid.lerp(q, 0.4) - Vector((0, 0, 0.05 + rr.uniform(0, 0.04))) for q in last])
        sheet("Hair Long", HAIR, rows_, solid=0.008)


    # frilled headband, on top of the hair
    band = [hsurf(around(ph, 0.115, 0.13), 0.022) for ph in range(-95, 96, 10)]
    tube("Head Headband", LACE, [tuple(p) for p in band], 0.0075, sides=8)
    for k, p in enumerate(band[1:-1:2]):
        sphere("Head Frill", PINKC if k % 2 else LACE, tuple(p + up * 0.003), (0.01, 0.01, 0.01), 8, 5)

    # ---- clothes, fitted to her
    def bone_u(v, b):
        h, t = L[b]; seg = t - h
        return (v.co - h).dot(seg) / seg.length_squared
    TORSO = ("spine", "breast", "clavicle")
    waist_z = L["spine05"][1].z + 0.02
    def blouse_keep(v):
        d = dominant(v.index)
        if d.startswith(TORSO): return v.co.z > waist_z
        if d.startswith("shoulder"): return True
        if d.startswith("upperarm01"): return bone_u(v, d) < 0.4
        if d.startswith("neck01"): return bone_u(v, "neck01") < 0.5
        return False
    blouse = copy_faces(blouse_keep.__name__ and "Blouse", LACE, blouse_keep, 0.007)
    # tear it open over the ribs on her left side
    bmb = bmesh.new(); bmb.from_mesh(blouse.data)
    ribs_c = L["spine02"][0].lerp(L["spine02"][1], 0.3) + Vector((0.07, -0.06, 0))
    torn = [f for f in bmb.faces if (f.calc_center_median() - ribs_c).length < 0.055]
    bmesh.ops.delete(bmb, geom=torn, context="FACES")
    bmb.to_mesh(blouse.data); bmb.free()
    solidify(blouse, 0.003)
    # puff sleeves, collar frill, lacing and ruffles
    for sd in ("L", "R"):
        h, t = L[f"upperarm01.{sd}"]
        c = h.lerp(t, 0.25)
        blob("Puff Sleeve", LACE, tuple(c), (0.05, 0.05, 0.05), lump=0.2, subdiv=2, seed=20 + (sd == "L"))
    nk = L["neck01"][0].lerp(L["neck01"][1], 0.55)
    copy_faces("High Collar", LACE, lambda v: dominant(v.index).startswith(("neck01", "neck02")), 0.006)
    chest_front = lambda z: surf(Vector((0, back_at(z).y - 0.2, z)), 0.012)
    for k in range(5):
        z = waist_z + 0.03 + k * 0.05
        p = chest_front(z)
        q = chest_front(z + 0.03)
        tube("Lacing", ROSE, [tuple(p + Vector((-0.022, 0, 0))), tuple(q + Vector((0.022, 0, 0)))], 0.0028, sides=5)
        tube("Lacing", ROSE, [tuple(p + Vector((0.022, 0, 0))), tuple(q + Vector((-0.022, 0, 0)))], 0.0028, sides=5)
        for sx in (-1, 1):
            r = surf(p + Vector((0.045 * sx, 0, 0.012)), 0.012)
            blob("Ruffle", LACE, tuple(r), (0.02, 0.008, 0.018), lump=0.3, subdiv=1, seed=k * 2 + (sx > 0))
    blob("Collar Bow", PINKC, tuple(chest_front(nk.z - 0.15)), (0.04, 0.014, 0.018), lump=0.2, subdiv=2, seed=11)
    # skirt: three ruffled tiers, stained at the hem
    sc_ = L["spine05"][0]
    cx_, cy_ = sc_.x, sc_.y + 0.0
    z0 = waist_z
    ring_ruffle("Skirt Tier 3", LACE, 0.15, 0.22, z0 + 0.01, z0 - 0.09, waves=11, amp=0.014, centre=(cx_, cy_), sy=0.62, phase=0.3)
    ring_ruffle("Skirt Tier 2", PINKC, 0.19, 0.28, z0 - 0.05, z0 - 0.17, waves=13, amp=0.018, centre=(cx_, cy_), sy=0.66, phase=1.1)
    ring_ruffle("Skirt Tier 1", LACE, 0.24, 0.34, z0 - 0.13, z0 - 0.26, waves=15, amp=0.02, centre=(cx_, cy_), sy=0.7, phase=2.0)
    ring_ruffle("Skirt Hem Stain", STAIN, 0.333, 0.342, z0 - 0.245, z0 - 0.262, waves=15, amp=0.02, rows=1, centre=(cx_, cy_), sy=0.7, phase=2.0)
    # bloomers, lace bands over the thighs (knees bare), slouchy button leg warmers
    for sd in ("L", "R"):
        copy_faces("Bloomers", PINKC, lambda v, sd=sd: dominant(v.index).startswith(f"upperleg01.{sd}") and v.co.z > waist_z - 0.35, 0.02)
        copy_faces("Stocking Band", LACE, lambda v, sd=sd: dominant(v.index).startswith(f"upperleg02.{sd}") and 0.45 < bone_u(v, f"upperleg02.{sd}") < 0.8, 0.003)
        b0 = L[f"upperleg02.{sd}"][0].lerp(L[f"upperleg02.{sd}"][1], 0.45)
        blob("Stocking Bow", PINKC, tuple(surf(b0 + Vector((0, -0.05, 0)), 0.01)), (0.022, 0.01, 0.014), lump=0.2, subdiv=1, seed=40 + (sd == "L"))
        lw = copy_faces("Leg Warmer", LACE, lambda v, sd=sd: (dominant(v.index).startswith(f"lowerleg02.{sd}") or (dominant(v.index).startswith(f"lowerleg01.{sd}") and bone_u(v, f"lowerleg01.{sd}") > 0.5)) and v.co.z > 0.07, 0.014)
        for b in range(4):
            sh = L[f"lowerleg02.{sd}"][0].lerp(L[f"lowerleg02.{sd}"][1], 0.15 + b * 0.2)
            out = Vector((1 if sd == "L" else -1, 0, 0))
            sphere("Button", BUTTON, tuple(surf(sh + out * 0.06, 0.016)), (0.006, 0.006, 0.006), 8, 5)
        # bruised knees and elbows (decals that hug the skin)
        kn = L[f"lowerleg01.{sd}"][0]
        decal("Bruise", BRUISE, kn + Vector((0, -0.06, 0)), 0.03, 0.035, 0.0008, tree=bbvh)
        el = L[f"lowerarm01.{sd}"][0]
        decal("Bruise", BRUISE, el + Vector((0, 0.05, 0)), 0.022, 0.026, 0.0008, tree=bbvh)
    # black fingertips
    for sd in ("L", "R"):
        for f in range(1, 6):
            tip = L[f"finger{f}-3.{sd}"][1]
            copy_faces("Fingertip", TIPS, lambda v, c=tip: (v.co - c).length < 0.014, 0.0006)
    # hospital bracelet (left wrist), toe tag (right foot)
    w0 = L["wrist.L"][0]
    copy_faces("Hospital Bracelet", BAND, lambda v, c=w0: abs((v.co - c).dot((L["wrist.L"][1] - c).normalized())) < 0.008 and (v.co - c).length < 0.05, 0.004)
    toe = L["toe1-1.R"][1]
    rbox("Toe Tag", TAG, (0.035, 0.004, 0.05), tuple(toe + Vector((0.0, -0.01, -0.005))), 0.003, 1)
    return L

BUILD["ana"] = ana
