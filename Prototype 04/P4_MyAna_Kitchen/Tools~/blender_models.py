# My Ana — kitchen props, modelled procedurally in Blender and exported as FBX for Unity.
# Each part is its own object with ONE material, and its name says which:
#   "<Part>--C-rrggbb-SS"  flat colour (SS = smoothness 0-99)
#   "<Part>--T-texname"    a texture from Assets/PinkBackrooms/Textures(/Kitchen)
#   "<Part>--S-screen"     a screen the game draws on (phone)
# The Unity builder reads those names and assigns its own PS1-style materials.
import bpy, bmesh, math, os, random
from mathutils import Vector

PROJECT = "/Users/Apple/Desktop/CART-315/Prototype 04/P4_MyAna_Kitchen"
OUT = PROJECT + "/Assets/PinkBackrooms/Models/Kitchen"
TEX = [PROJECT + "/Assets/PinkBackrooms/Textures/Kitchen", PROJECT + "/Assets/PinkBackrooms/Textures"]
os.makedirs(OUT, exist_ok=True)
rnd = random.Random(315)

# ---------------------------------------------------------------- scene + materials (for previews only)

def clear():
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    for m in list(bpy.data.meshes):
        if m.users == 0:
            bpy.data.meshes.remove(m)

_mats = {}

def material(code):
    if code in _mats:
        return _mats[code]
    m = bpy.data.materials.new(code)
    try:
        m.use_nodes = True
    except Exception:
        pass
    bsdf = m.node_tree.nodes.get("Principled BSDF")
    kind = code.split("-")[0]
    if kind == "C":
        _, hexc, sm = code.split("-")
        c = tuple(int(hexc[i:i + 2], 16) / 255 for i in (0, 2, 4))
        c = tuple(v ** 2.2 for v in c)
        bsdf.inputs["Base Color"].default_value = (*c, 1)
        bsdf.inputs["Roughness"].default_value = 1 - int(sm) / 100
    elif kind == "T":
        name = code[2:]
        img = None
        for folder in TEX:
            p = os.path.join(folder, name + ".png")
            if os.path.exists(p):
                img = bpy.data.images.load(p, check_existing=True)
                break
        if img:
            tn = m.node_tree.nodes.new("ShaderNodeTexImage")
            tn.image = img
            tn.interpolation = "Closest"
            m.node_tree.links.new(tn.outputs["Color"], bsdf.inputs["Base Color"])
        bsdf.inputs["Roughness"].default_value = 0.6
    else:
        bsdf.inputs["Base Color"].default_value = (0.05, 0.05, 0.06, 1)
    _mats[code] = m
    return m


def make(name, code, verts, faces, uvs=None, smooth=False, coll=None):
    me = bpy.data.meshes.new(name)
    me.from_pydata([tuple(v) for v in verts], [], faces)
    me.update()
    if uvs is not None:
        layer = me.uv_layers.new(name="UV")
        i = 0
        for poly in me.polygons:
            for li in poly.loop_indices:
                layer.data[li].uv = uvs[i]
                i += 1
    for p in me.polygons:
        p.use_smooth = smooth
    ob = bpy.data.objects.new(f"{name}--{code}", me)
    ob.data.materials.append(material(code))
    (coll or bpy.context.scene.collection).objects.link(ob)
    return ob

# ---------------------------------------------------------------- shape helpers

def lathe(name, code, profile, seg=20, smooth=True, z0=0.0, xy=(0, 0)):
    """Revolves a (r, z) profile around Z. r == 0 points become a single pole. UV: u around, v along the profile."""
    verts, faces, uvs, rings = [], [], [], []
    lengths = [0.0]
    for a, b in zip(profile, profile[1:]):
        lengths.append(lengths[-1] + math.hypot(b[0] - a[0], b[1] - a[1]))
    total = lengths[-1] or 1
    for (r, z), L in zip(profile, lengths):
        ring = []
        if r == 0:
            ring = [len(verts)] * (seg + 1)
            verts.append((xy[0], xy[1], z + z0))
        else:
            for k in range(seg + 1):
                a = 2 * math.pi * k / seg
                ring.append(len(verts))
                verts.append((xy[0] + r * math.cos(a), xy[1] + r * math.sin(a), z + z0))
        rings.append((ring, L / total))
    for (ra, va), (rb, vb) in zip(rings, rings[1:]):
        for k in range(seg):
            q = [ra[k], ra[k + 1], rb[k + 1], rb[k]]
            uv = [(k / seg, va), ((k + 1) / seg, va), ((k + 1) / seg, vb), (k / seg, vb)]
            # drop the duplicate pole vertex to make a triangle
            if q[0] == q[1]:
                q, uv = [q[0], q[2], q[3]], [uv[0], uv[2], uv[3]]
            elif q[2] == q[3]:
                q, uv = [q[0], q[1], q[2]], [uv[0], uv[1], uv[2]]
            faces.append(q)
            uvs.extend(uv)
    return make(name, code, verts, faces, uvs, smooth)


def box(name, code, size, pos=(0, 0, 0), rot_z=0.0, taper=1.0, smooth=False):
    """A box sitting on pos (bottom centre). Every face gets the full 0..1 UV square. taper scales the top face."""
    sx, sy, sz = (s / 2 for s in size)
    bot = [(-sx, -sy, 0), (sx, -sy, 0), (sx, sy, 0), (-sx, sy, 0)]
    top = [(-sx * taper, -sy * taper, sz * 2), (sx * taper, -sy * taper, sz * 2), (sx * taper, sy * taper, sz * 2), (-sx * taper, sy * taper, sz * 2)]
    quads = [
        (bot[0], bot[1], top[1], top[0]),  # front (-y)
        (bot[1], bot[2], top[2], top[1]),  # right
        (bot[2], bot[3], top[3], top[2]),  # back
        (bot[3], bot[0], top[0], top[3]),  # left
        (top[0], top[1], top[2], top[3]),  # top
        (bot[3], bot[2], bot[1], bot[0]),  # bottom
    ]
    c, s = math.cos(rot_z), math.sin(rot_z)
    verts, faces, uvs = [], [], []
    for q in quads:
        idx = []
        for v in q:
            x, y, z = v
            idx.append(len(verts))
            verts.append((pos[0] + x * c - y * s, pos[1] + x * s + y * c, pos[2] + z))
        faces.append(idx)
        uvs.extend([(0, 0), (1, 0), (1, 1), (0, 1)])
    return make(name, code, verts, faces, uvs, smooth)


def tube(name, code, path, radius, sides=8, smooth=True, taper=None):
    """Sweeps a circle along a polyline (handles, spouts, straws, fries)."""
    verts, faces = [], []
    pts = [Vector(p) for p in path]
    n = len(pts)
    for i, p in enumerate(pts):
        d = (pts[min(i + 1, n - 1)] - pts[max(i - 1, 0)]).normalized()
        up = Vector((0, 0, 1)) if abs(d.z) < 0.9 else Vector((1, 0, 0))
        a = d.cross(up).normalized()
        b = d.cross(a).normalized()
        r = radius * (taper[i] if taper else 1)
        for k in range(sides):
            t = 2 * math.pi * k / sides
            verts.append(tuple(p + a * (r * math.cos(t)) + b * (r * math.sin(t))))
    for i in range(n - 1):
        for k in range(sides):
            k2 = (k + 1) % sides
            faces.append([i * sides + k, i * sides + k2, (i + 1) * sides + k2, (i + 1) * sides + k])
    faces.append(list(range(sides))[::-1])
    faces.append([(n - 1) * sides + k for k in range(sides)])
    return make(name, code, verts, faces, None, smooth)


def blob(name, code, center, scale, lump=0.18, subdiv=2, seed=0, flat_bottom=True):
    """A lumpy rock-like blob: food heaps, scoops, nuggets."""
    r = random.Random(seed)
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=subdiv, radius=1.0)
    verts = []
    for v in bm.verts:
        n = v.co.normalized()
        k = 1 + r.uniform(-lump, lump)
        p = Vector((n.x * scale[0] * k, n.y * scale[1] * k, n.z * scale[2] * k))
        if flat_bottom and p.z < 0:
            p.z *= 0.15
        verts.append(p + Vector(center))
    faces = [[v.index for v in f.verts] for f in bm.faces]
    bm.free()
    return make(name, code, verts, faces, None, True)


def disk(name, code, r, z, seg=20, xy=(0, 0), wobble=0.0, seed=0):
    """A flat disk facing up with planar UV (lids, labels on top)."""
    rr = random.Random(seed)
    verts = [(xy[0], xy[1], z)]
    uvs_v = [(0.5, 0.5)]
    for k in range(seg):
        a = 2 * math.pi * k / seg
        w = 1 + rr.uniform(-wobble, wobble)
        verts.append((xy[0] + r * w * math.cos(a), xy[1] + r * w * math.sin(a), z))
        uvs_v.append((0.5 + 0.5 * math.cos(a), 0.5 + 0.5 * math.sin(a)))
    faces, uvs = [], []
    for k in range(seg):
        f = [0, 1 + k, 1 + (k + 1) % seg]
        faces.append(f)
        uvs.extend([uvs_v[i] for i in f])
    return make(name, code, verts, faces, uvs, False)


def solidify(ob, t=0.002):
    m = ob.modifiers.new("Solidify", "SOLIDIFY")
    m.thickness = t
    return ob


def bevel(ob, w=0.004, segs=2):
    m = ob.modifiers.new("Bevel", "BEVEL")
    m.width = w
    m.segments = segs
    m.limit_method = "ANGLE"
    return ob


def tray(name, code, bottom, top, h, z=0.0):
    """An open box (carton, tray) lofted from a bottom rectangle to a top rectangle; solidified on export."""
    bx, by = bottom[0] / 2, bottom[1] / 2
    tx, ty = top[0] / 2, top[1] / 2
    v = [(-bx, -by, z), (bx, -by, z), (bx, by, z), (-bx, by, z),
         (-tx, -ty, z + h), (tx, -ty, z + h), (tx, ty, z + h), (-tx, ty, z + h)]
    f = [[0, 1, 5, 4], [1, 2, 6, 5], [2, 3, 7, 6], [3, 0, 4, 7], [3, 2, 1, 0]]
    uvs = []
    for face in f:
        uvs.extend([(0, 0), (1, 0), (1, 1), (0, 1)])
    return solidify(make(name, code, v, f, uvs, False))

# ---------------------------------------------------------------- export

def export(model):
    bpy.ops.object.select_all(action="DESELECT")
    obs = [o for o in bpy.context.scene.collection.objects if o.get("model") == model]
    for o in obs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = obs[0]
    bpy.ops.export_scene.fbx(
        filepath=os.path.join(OUT, model + ".fbx"), use_selection=True, object_types={"MESH"},
        apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y",
        bake_space_transform=True, use_mesh_modifiers=True, mesh_smooth_type="FACE", add_leaf_bones=False,
        path_mode="STRIP", embed_textures=False)
    return len(obs)


def model(name, build):
    before = set(bpy.context.scene.collection.objects)
    build()
    for o in set(bpy.context.scene.collection.objects) - before:
        if not o.get("cutter"):
            o["model"] = name
    return name

# ---------------------------------------------------------------- the props
# Front of every prop faces Blender -Y.

def can(label):
    def b():
        lathe("Can", "C-c8c8ce-70", [(0, 0), (0.026, 0), (0.033, 0.008), (0.033, 0.11), (0.027, 0.12), (0.027, 0.123), (0.024, 0.122), (0, 0.118)], 18)
        lathe("Label", "T-" + label, [(0.0333, 0.012), (0.0333, 0.106)], 18, smooth=True)
        box("Tab", "C-b8b8be-60", (0.012, 0.02, 0.002), (0, -0.008, 0.119))
    return b


def water():
    lathe("Bottle", "C-cfe4f0-75", [(0, 0), (0.03, 0), (0.034, 0.012), (0.034, 0.15), (0.03, 0.18), (0.016, 0.205), (0.014, 0.222), (0, 0.222)], 16)
    lathe("Label", "T-lbl_water", [(0.0345, 0.06), (0.0345, 0.125)], 16)
    lathe("Cap", "C-f2f2f4-40", [(0, 0.218), (0.016, 0.218), (0.016, 0.238), (0, 0.238)], 14, smooth=False)


def kettle():
    lathe("Base", "C-2a2226-40", [(0, 0), (0.1, 0), (0.1, 0.014), (0, 0.014)], 24, smooth=False)
    lathe("Body", "C-f2a6c0-60", [(0, 0.014), (0.078, 0.014), (0.092, 0.035), (0.096, 0.09), (0.088, 0.15), (0.07, 0.185), (0.045, 0.2), (0, 0.202)], 24)
    lathe("Band", "C-e8e8ea-80", [(0.0965, 0.06), (0.0965, 0.075)], 24)
    lathe("Lid", "C-e8e8ea-80", [(0, 0.212), (0.046, 0.2), (0.046, 0.204), (0, 0.216)], 20)
    lathe("Knob", "C-2a2226-40", [(0, 0.214), (0.012, 0.214), (0.014, 0.226), (0.008, 0.234), (0, 0.235)], 12)
    # side handle on the back (+Y)
    handle = [(0, 0.075, 0.17), (0, 0.13, 0.165), (0, 0.155, 0.13), (0, 0.155, 0.08), (0, 0.13, 0.045), (0, 0.08, 0.035)]
    tube("Handle", "C-2a2226-40", handle, 0.011, 8)
    spout = [(0, -0.085, 0.07), (0, -0.115, 0.1), (0, -0.14, 0.135), (0, -0.155, 0.16)]
    tube("Spout", "C-f2a6c0-60", spout, 0.017, 10, taper=[1.0, 0.85, 0.7, 0.6])
    box("Switch", "C-ff5f8f-50", (0.02, 0.014, 0.012), (0, 0.105, 0.03))


def burger():
    box("Wrapper", "T-lbl_burger", (0.2, 0.2, 0.002), (0, 0, 0), rot_z=0.4)
    lathe("BunBottom", "C-d39047-20", [(0, 0.002), (0.05, 0.002), (0.056, 0.01), (0.055, 0.022), (0, 0.024)], 18)
    blob("Patty", "C-4a2a1a-20", (0, 0, 0.024), (0.058, 0.058, 0.011), 0.1, 2, 3, False)
    # cheese: a square slab, corners drooping
    v, f = [], []
    n = 6
    for j in range(n + 1):
        for i in range(n + 1):
            x, y = -0.045 + 0.09 * i / n, -0.045 + 0.09 * j / n
            rx, ry = x * math.cos(0.7) - y * math.sin(0.7), x * math.sin(0.7) + y * math.cos(0.7)
            d = math.hypot(rx, ry)
            v.append((rx, ry, 0.036 - max(0, d - 0.045) * 0.6))
    for j in range(n):
        for i in range(n):
            a = j * (n + 1) + i
            f.append([a, a + 1, a + n + 2, a + n + 1])
    solidify(make("Cheese", "C-f3a72a-50", v, f, None, True), 0.003)
    disk("Lettuce", "C-6fb04a-30", 0.062, 0.041, 24, wobble=0.12, seed=4)
    lathe("BunTop", "C-d8984a-40", [(0, 0.04), (0.057, 0.04), (0.058, 0.05), (0.05, 0.07), (0.032, 0.082), (0, 0.086)], 18)
    seeds = []
    for i in range(18):
        a, r = rnd.uniform(0, 6.28), rnd.uniform(0.005, 0.045)
        z = 0.086 - (r / 0.058) ** 2 * 0.04
        seeds.append(box(f"Seed{i}", "C-f6ead0-20", (0.006, 0.003, 0.002), (r * math.cos(a), r * math.sin(a), z), rot_z=a))
    join(seeds, "Seeds--C-f6ead0-20")


def join(obs, name):
    bpy.ops.object.select_all(action="DESELECT")
    for o in obs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = obs[0]
    bpy.ops.object.join()
    obs[0].name = name
    return obs[0]


def fries():
    # carton: narrower at the bottom, flared at the top, high at the sides
    tray("Carton", "T-lbl_fries", (0.065, 0.032), (0.085, 0.05), 0.1)
    fr = []
    for i in range(24):
        x, y = rnd.uniform(-0.034, 0.034), rnd.uniform(-0.018, 0.018)
        h = rnd.uniform(0.08, 0.12)
        tx, ty = rnd.uniform(-0.18, 0.18), rnd.uniform(-0.12, 0.12)
        fr.append(tube(f"Fry{i}", "C-f2c45a-20", [(x, y, 0.03), (x + tx * h, y + ty * h, 0.03 + h)], 0.0045, 4, smooth=False))
    join(fr, "Fries--C-f2c45a-20")


def poutine():
    tray("Tray", "C-f3ead8-20", (0.13, 0.09), (0.16, 0.11), 0.045)
    for tag, x, seed in (("HeapA", -0.035, 7), ("HeapB", 0.035, 8)):
        parts = [blob(tag + "Gravy", "C-7a4a22-60", (x, 0, 0.035), (0.04, 0.045, 0.035), 0.22, 2, seed)]
        for i in range(6):
            parts.append(blob(f"{tag}Curd{i}", "C-f4ecd8-30", (x + rnd.uniform(-0.03, 0.03), rnd.uniform(-0.035, 0.035), 0.055 + rnd.uniform(0, 0.02)),
                              (0.01, 0.01, 0.008), 0.3, 1, seed * 10 + i, False))
        for i in range(5):
            px, py = x + rnd.uniform(-0.03, 0.03), rnd.uniform(-0.03, 0.03)
            a = rnd.uniform(0, 6.28)
            parts.append(tube(f"{tag}Fry{i}", "C-e8b450-20", [(px, py, 0.06), (px + 0.05 * math.cos(a), py + 0.05 * math.sin(a), 0.055)], 0.005, 4, False))
        # one colour per heap object: gravy brown wins, curds and fries become their own heap-part objects
        join(parts[:1], tag + "--C-7a4a22-60")
        join(parts[1:7], tag + "Curds--C-f4ecd8-30")
        join(parts[7:], tag + "Fries--C-e8b450-20")


def icecream():
    lathe("Tub", "C-f6f0e4-30", [(0, 0), (0.055, 0), (0.066, 0.095), (0.062, 0.095), (0.052, 0.006), (0, 0.006)], 20)
    lathe("Label", "T-lbl_icecream", [(0.0565, 0.012), (0.0655, 0.085)], 20)
    blob("Scoop", "C-f6eee0-40", (0, 0, 0.085), (0.052, 0.052, 0.04), 0.2, 2, 11)
    # lid leaning against the tub
    lid = disk("Lid", "C-e88aa8-30", 0.066, 0.0, 20)
    lid.rotation_euler = (math.radians(75), 0, 0)
    lid.location = (0, 0.075, 0.06)
    tube("Spoon", "C-dcdce2-80", [(0.02, -0.01, 0.1), (0.045, -0.03, 0.16)], 0.004, 6, False)
    blob("SpoonBowl", "C-dcdce2-80", (0.018, -0.008, 0.098), (0.012, 0.008, 0.004), 0.0, 1, 1, False)


def nuggets():
    tray("Box", "T-lbl_fries", (0.12, 0.085), (0.125, 0.09), 0.035)
    lid = tray("BoxLid", "T-lbl_fries", (0.125, 0.09), (0.12, 0.085), 0.03)
    lid.rotation_euler = (math.radians(-110), 0, 0)
    lid.location = (0, 0.045, 0.035)
    spots = [(-0.035, -0.015, 0.3), (-0.005, 0.017, -0.5), (0.027, -0.012, 1.1), (0.04, 0.02, 2.0)]
    for i, (x, y, a) in enumerate(spots):
        nugget(f"Nugget{i + 1}", (x, y, 0.02), a, 30 + i)


def nugget(name, at, angle, seed):
    """A flat, breaded nugget: a squashed oval with a smaller lobe (bell / boot shapes), slightly rough."""
    r = random.Random(seed)
    ca, sa = math.cos(angle), math.sin(angle)
    def rot(dx, dy): return (at[0] + dx * ca - dy * sa, at[1] + dx * sa + dy * ca, at[2])
    main = blob(name + "Main", "C-d8963f-15", rot(0, 0), (0.024, 0.017, 0.008), 0.05, 3, seed, False)
    lobe = blob(name + "Lobe", "C-d8963f-15", rot(0.016 * r.choice((-1, 1)), 0.008), (0.012, 0.011, 0.007), 0.05, 2, seed + 7, False)
    return join([main, lobe], name + "--C-d8963f-15")


def poutine():
    tray("Tray", "C-f3ead8-20", (0.13, 0.09), (0.16, 0.11), 0.045)
    for tag, x, seed in (("HeapA", -0.036, 7), ("HeapB", 0.036, 8)):
        rr = random.Random(seed)
        frs = []
        for i in range(9):
            px, py = x + rr.uniform(-0.028, 0.028), rr.uniform(-0.035, 0.035)
            a = rr.uniform(0, 6.28)
            L = rr.uniform(0.045, 0.065)
            z = 0.03 + rr.uniform(0, 0.012)
            frs.append(tube(f"{tag}Fry{i}", "C-e8b450-20", [(px - L / 2 * math.cos(a), py - L / 2 * math.sin(a), z), (px + L / 2 * math.cos(a), py + L / 2 * math.sin(a), z + 0.006)], 0.0045, 4, False))
        curds = []
        for i in range(7):
            c = box(f"{tag}Curd{i}", "C-f6efd8-30", (0.012, 0.01, 0.009), (x + rr.uniform(-0.028, 0.028), rr.uniform(-0.03, 0.03), 0.042 + rr.uniform(0, 0.008)), rot_z=rr.uniform(0, 3))
            bevel(c, 0.002, 1)
            curds.append(c)
        gravy = blob(tag + "Gravy", "C-6b3a1a-70", (x, 0, 0.05), (0.034, 0.04, 0.006), 0.3, 2, seed, False)
        join([gravy], tag + "--C-6b3a1a-70")
        join(curds, tag + "Curds--C-f6efd8-30")
        join(frs, tag + "Fries--C-e8b450-20")


def icecream():
    lathe("Tub", "C-f6f0e4-30", [(0, 0), (0.055, 0), (0.066, 0.095), (0.062, 0.095), (0.052, 0.006), (0, 0.006)], 20)
    lathe("Label", "T-lbl_icecream", [(0.0565, 0.012), (0.0655, 0.085)], 20)
    # the ice cream: a surface just under the rim with curls scraped off the top
    surf = lathe("ScoopSurface", "C-f6eee0-30", [(0, 0.083), (0.04, 0.081), (0.06, 0.086), (0.0615, 0.09)], 20)
    curls = [surf]
    for i, (cx, cy, a) in enumerate(((-0.015, 0.01, 0.3), (0.02, -0.012, 2.2), (0.0, 0.025, 4.0))):
        pts = []
        for k in range(9):
            t = k / 8 * 4.2
            rad = 0.012 * (1 - k / 14)
            pts.append((cx + math.cos(a) * (t * 0.006) + math.cos(t) * rad * math.sin(a),
                        cy + math.sin(a) * (t * 0.006) - math.cos(t) * rad * math.cos(a),
                        0.092 + rad + math.sin(t) * rad))
        curls.append(tube(f"Curl{i}", "C-f6eee0-30", pts, 0.006, 6))
    join(curls, "Scoop--C-f6eee0-30")
    lid = disk("Lid", "C-e88aa8-30", 0.066, 0.0, 20)
    lid.rotation_euler = (math.radians(75), 0, 0)
    lid.location = (0, 0.075, 0.06)
    tube("Spoon", "C-dcdce2-80", [(0.02, -0.01, 0.1), (0.045, -0.03, 0.16)], 0.004, 6, False)
    blob("SpoonBowl", "C-dcdce2-80", (0.018, -0.008, 0.098), (0.012, 0.008, 0.004), 0.0, 1, 1, False)


def sodacup():
    lathe("Cup", "T-lbl_sodacup", [(0, 0), (0.034, 0), (0.044, 0.15), (0, 0.15)], 18)
    lathe("Lid", "C-f4f4f6-50", [(0, 0.16), (0.046, 0.15), (0.047, 0.146), (0.044, 0.146)], 18)
    tube("Straw", "C-e04a5a-50", [(0.01, 0, 0.12), (0.016, 0.004, 0.24)], 0.0045, 6, False)


def cookie():
    blob("Cookie", "C-c8915a-15", (0, 0, 0.0), (0.036, 0.036, 0.008), 0.07, 2, 77, True)
    chips = [box(f"Chip{i}", "C-3a2418-30", (0.006, 0.005, 0.004), (rnd.uniform(-0.022, 0.022), rnd.uniform(-0.022, 0.022), 0.006), rot_z=rnd.uniform(0, 3)) for i in range(9)]
    join(chips, "Chips--C-3a2418-30")


def bag(open_top=False):
    def b():
        h = 0.22 if open_top else 0.3
        body = tray("Bag", "T-k_bag", (0.24, 0.14), (0.24 if not open_top else 0.27, 0.14 if not open_top else 0.18), h)
        if not open_top:
            box("Fold", "T-k_bag", (0.24, 0.05, 0.05), (0, 0.0, h - 0.01), rot_z=0.0)
            box("Receipt", "C-fafaf6-10", (0.07, 0.002, 0.11), (0.03, -0.072, 0.17))
        else:
            # crumpled paper sticking out
            blob("Crumple", "C-e8d8b8-10", (0.04, 0.02, h - 0.02), (0.06, 0.05, 0.04), 0.4, 1, 60, False)
    return b


def eggwhites():
    box("Carton", "T-lbl_eggwhites", (0.07, 0.07, 0.15))
    # gable top
    v = [(-0.035, -0.035, 0.15), (0.035, -0.035, 0.15), (0.035, 0.035, 0.15), (-0.035, 0.035, 0.15), (-0.035, 0, 0.185), (0.035, 0, 0.185)]
    f = [[0, 1, 5, 4], [2, 3, 4, 5], [1, 2, 5], [3, 0, 4]]
    uvs = [(0, 0), (1, 0), (1, 1), (0, 1), (0, 0), (1, 0), (1, 1), (0, 1), (0, 0), (1, 0), (0.5, 1), (0, 0), (1, 0), (0.5, 1)]
    make("Gable", "C-fafaf6-20", v, f, uvs)
    box("Fin", "C-fafaf6-20", (0.07, 0.006, 0.018), (0, 0, 0.183))
    lathe("Spout", "C-f3c43a-40", [(0, 0.162), (0.011, 0.162), (0.011, 0.172), (0, 0.172)], 10, smooth=False, xy=(0, -0.018))


def ozempic():
    b = box("Box", "T-lbl_ozempic", (0.13, 0.035, 0.05))
    # the pen, lying beside the box
    pen = [(0.08 + 0.0 * i, -0.01, 0.009) for i in range(1)]
    tube("Pen", "C-dde3e8-60", [(-0.07, -0.05, 0.009), (0.07, -0.05, 0.009)], 0.009, 10)
    tube("PenCap", "C-2f6e9a-50", [(0.07, -0.05, 0.009), (0.1, -0.05, 0.009)], 0.0095, 10)
    lathe("PenDial", "C-3b8db3-50", [(0, 0), (0.008, 0), (0.008, 0.012), (0, 0.012)], 10, smooth=False)
    o = [x for x in bpy.context.scene.collection.objects if x.name.startswith("PenDial")][0]
    o.rotation_euler = (0, math.radians(90), 0)
    o.location = (-0.082, -0.05, 0.009)


def ricecake():
    lathe("Sleeve", "C-ece6dc-60", [(0, 0), (0.016, 0.0), (0.045, 0.016), (0.045, 0.114), (0.016, 0.13), (0, 0.13)], 16)
    lathe("Label", "T-lbl_ricecake", [(0.0455, 0.03), (0.0455, 0.1)], 16)
    lathe("Tie", "C-e85a7a-40", [(0.017, 0.123), (0.017, 0.127)], 10)


def jello():
    lathe("Cup", "C-ff6f96-55", [(0, 0), (0.024, 0), (0.033, 0.048), (0.035, 0.05), (0, 0.05)], 16)
    disk("Lid", "T-lbl_jello", 0.035, 0.0505, 16)


def phone():
    bevel(box("Case", "C-f4b6ca-40", (0.075, 0.155, 0.009)), 0.006, 3)
    box("Screen", "S-screen", (0.067, 0.145, 0.0004), (0, 0, 0.009))
    box("Camera", "C-1c1c20-60", (0.012, 0.012, 0.002), (-0.022, 0.06, -0.0015))


def mug():
    lathe("Mug", "C-f9d9e3-55", [(0, 0), (0.038, 0), (0.04, 0.005), (0.04, 0.095), (0.035, 0.095), (0.035, 0.008), (0, 0.008)], 20)
    tube("Handle", "C-f9d9e3-55", [(0.04, 0, 0.075), (0.06, 0, 0.072), (0.066, 0, 0.05), (0.06, 0, 0.028), (0.04, 0, 0.025)], 0.007, 8)
    disk("Tea", "C-5a3a1c-70", 0.035, 0.075, 20)


def note():
    """A post-it, 1 x 1 (scaled in Unity), facing -Y, its bottom edge curling away from the door."""
    v, f, uvs = [], [], []
    n = 6
    for j in range(n + 1):
        for i in range(n + 1):
            x, z = -0.5 + i / n, -0.5 + j / n
            curl = ((0.5 - z) ** 2) * 0.18 if z < 0 else 0
            v.append((x, -curl, z))
    for j in range(n):
        for i in range(n):
            a = j * (n + 1) + i
            f.append([a, a + 1, a + n + 2, a + n + 1])
            uvs.extend([(i / n, j / n), ((i + 1) / n, j / n), ((i + 1) / n, (j + 1) / n), (i / n, (j + 1) / n)])
    make("Note", "N-note", v, f, uvs, True)
    # a second, invisible-size back face so Unity keeps the hierarchy (two objects per file)
    make("Back", "C-e6d88a-10", [(x, y + 0.002, z) for (x, y, z) in v], [list(reversed(q)) for q in f], None, True)


# ---------------------------------------------------------------- eaten in her hand

def ricecake_eat():
    """One rice cake, in three states: whole, one bite, two bites (bitten from the +Y edge, the one nearest her mouth)."""
    for stage, bites in enumerate(([], [(0.0, 0.046, 0.022)], [(0.0, 0.046, 0.022), (0.03, 0.035, 0.02)])):
        rc = blob(f"Stage{stage}", "C-e9d6a8-10", (0, 0, 0.0), (0.045, 0.045, 0.007), 0.05, 3, 101, False)
        for i, (bx, by, br) in enumerate(bites):
            cutter = blob(f"Cut{stage}{i}", "C-000000-0", (bx, by, 0.0), (br, br, 0.03), 0.15, 2, 200 + i, False)
            cutter["cutter"] = True
            cutter.hide_render = True
            cutter.hide_set(True)
            m = rc.modifiers.new("Bite", "BOOLEAN")
            m.operation = "DIFFERENCE"
            m.object = cutter
        rc.name = f"Stage{stage}--C-e9d6a8-10"
    box("Crumbs", "C-dcc596-10", (0.002, 0.002, 0.002), (0, 0, -0.03))


def jello_eat():
    """An open jello cup with a spoon, the jello going down in three steps."""
    lathe("Cup", "C-ffd6e2-50", [(0, 0), (0.024, 0), (0.033, 0.048), (0.035, 0.05), (0.031, 0.05), (0.022, 0.004), (0, 0.004)], 18)
    def r_at(z): return 0.022 + 0.009 * (z - 0.004) / 0.046
    for stage, top in enumerate((0.044, 0.03, 0.016)):
        lathe(f"Stage{stage}", "C-ff3d74-80", [(0, 0.005), (r_at(0.005) - 0.0005, 0.005), (r_at(top) - 0.0005, top), (0, top + 0.003)], 18)
    tube("Spoon", "C-dcdce2-80", [(0.0, -0.005, 0.03), (0.012, -0.03, 0.11)], 0.003, 6, False)
    blob("SpoonBowl", "C-dcdce2-80", (0.0, -0.002, 0.028), (0.009, 0.012, 0.003), 0.0, 1, 1, False)


# ---------------------------------------------------------------- what's left: wrappers and trash (flat shaded, crumpled)

def crumple(name, code, center, scale, seed, sub=1, lump=0.35):
    o = blob(name, code, center, scale, lump, sub, seed, True)
    for p in o.data.polygons:
        p.use_smooth = False
    return o


def trash_wrapper():
    crumple("Ball", "C-f0d27a-10", (0, 0, 0.02), (0.045, 0.04, 0.028), 5)
    v, f, uvs = [], [], []
    n = 5
    rr = random.Random(9)
    for j in range(n + 1):
        for i in range(n + 1):
            x, y = -0.07 + 0.14 * i / n, -0.07 + 0.14 * j / n
            v.append((x + 0.03, y - 0.02, rr.uniform(0, 0.012)))
    for j in range(n):
        for i in range(n):
            a = j * (n + 1) + i
            f.append([a, a + 1, a + n + 2, a + n + 1])
            uvs.extend([(i / n, j / n), ((i + 1) / n, j / n), ((i + 1) / n, (j + 1) / n), (i / n, (j + 1) / n)])
    solidify(make("Sheet", "T-lbl_burger", v, f, uvs, False), 0.001)


def trash_napkin():
    crumple("Napkin", "C-f4f1ea-5", (0, 0, 0.015), (0.04, 0.035, 0.02), 12)
    crumple("Napkin2", "C-f4f1ea-5", (0.05, 0.03, 0.012), (0.03, 0.028, 0.015), 13)


def trash_carton():
    o = tray("Carton", "T-lbl_fries", (0.065, 0.032), (0.085, 0.05), 0.1)
    rr = random.Random(21)
    for v in o.data.vertices:
        if v.co.z > 0.05:
            v.co.x += rr.uniform(-0.015, 0.015)
            v.co.y *= 0.35
            v.co.z -= rr.uniform(0.0, 0.03)
    o.rotation_euler = (math.radians(80), 0, math.radians(20))
    o.location = (0, 0, 0.03)
    for i in range(3):
        a = rr.uniform(0, 6.28)
        tube(f"Fry{i}", "C-f2c45a-20", [(0.07 + 0.02 * i, 0.02, 0.005), (0.07 + 0.02 * i + 0.05 * math.cos(a), 0.02 + 0.05 * math.sin(a), 0.005)], 0.0045, 4, False)


def trash_cup():
    cup = lathe("Cup", "T-lbl_sodacup", [(0, 0), (0.034, 0), (0.044, 0.15), (0, 0.15)], 14, smooth=False)
    rr = random.Random(31)
    for v in cup.data.vertices:
        v.co.x *= 0.65 + 0.15 * math.sin(v.co.z * 40)
        v.co.y *= 1.1
        v.co.x += rr.uniform(-0.004, 0.004)
    cup.rotation_euler = (math.radians(90), 0, math.radians(30))
    cup.location = (0, 0, 0.032)
    lid = disk("Lid", "C-f4f4f6-50", 0.046, 0.0, 14)
    lid.rotation_euler = (math.radians(12), math.radians(5), 0)
    lid.location = (0.1, 0.05, 0.004)


def trash_box():
    tray("Box", "T-lbl_fries", (0.12, 0.085), (0.125, 0.09), 0.035)
    lid = tray("BoxLid", "T-lbl_fries", (0.125, 0.09), (0.12, 0.085), 0.03)
    lid.rotation_euler = (math.radians(-160), 0, 0)
    lid.location = (0, 0.045, 0.035)
    crumple("Crumbs", "C-d8963f-15", (0.0, 0.0, 0.006), (0.012, 0.01, 0.004), 41)


# ---------------------------------------------------------------- junk food (after)

def can_cola():
    can("lbl_cola")()


def chips_bag():
    """A puffed bag of chips standing up, front facing -Y."""
    W, H, P, n = 0.15, 0.21, 0.03, 8
    v, f, uvs = [], [], []
    for side in (-1, 1):
        base = len(v)
        for j in range(n + 1):
            for i in range(n + 1):
                x, z = -W / 2 + W * i / n, 0.01 + H * j / n
                u, w = (2 * i / n - 1), (2 * j / n - 1)
                v.append((x, side * P * (1 - u * u) * (1 - w * w), z))
        for j in range(n):
            for i in range(n):
                a = base + j * (n + 1) + i
                q = [a, a + 1, a + n + 2, a + n + 1]
                f.append(q if side < 0 else q[::-1])
                uv = [(i / n, j / n), ((i + 1) / n, j / n), ((i + 1) / n, (j + 1) / n), (i / n, (j + 1) / n)]
                uvs.extend(uv if side < 0 else uv[::-1])
    make("Bag", "T-lbl_chips", v, f, uvs, True)
    box("CrimpTop", "C-d8382a-30", (W, 0.006, 0.014), (0, 0, H + 0.004))
    box("CrimpBottom", "C-d8382a-30", (W, 0.006, 0.012), (0, 0, 0.0))


def donut():
    R, r, seg, ring = 0.034, 0.016, 22, 10
    def torus(name, code, rr, zmin, lift):
        verts, faces = [], []
        for i in range(seg):
            a = 2 * math.pi * i / seg
            for k in range(ring):
                b = 2 * math.pi * k / ring
                z = rr * math.sin(b)
                rad = R + rr * math.cos(b)
                verts.append((rad * math.cos(a), rad * math.sin(a), z + r + lift))
        for i in range(seg):
            for k in range(ring):
                i2, k2 = (i + 1) % seg, (k + 1) % ring
                q = [i * ring + k, i2 * ring + k, i2 * ring + k2, i * ring + k2]
                if all(verts[j][2] >= zmin for j in q):
                    faces.append(q)
        return make(name, code, verts, faces, None, True)
    torus("Dough", "C-d9a066-20", r, -1, 0)
    torus("Icing", "C-ff8fb8-50", r * 1.08, r + 0.002, 0.0)
    sp = []
    for i in range(16):
        a = rnd.uniform(0, 6.28)
        rad = R + rnd.uniform(-0.01, 0.01)
        sp.append(box(f"Sprinkle{i}", "C-fff3a0-40", (0.006, 0.0018, 0.0018), (rad * math.cos(a), rad * math.sin(a), 2 * r + 0.002), rot_z=rnd.uniform(0, 3)))
    join(sp, "Sprinkles--C-fff3a0-40")


def candy_bar():
    box("Wrapper", "T-lbl_candy", (0.12, 0.035, 0.012))
    box("EndL", "C-6a2a1a-30", (0.008, 0.035, 0.008), (-0.062, 0, 0.002))
    box("EndR", "C-6a2a1a-30", (0.008, 0.035, 0.008), (0.062, 0, 0.002))



# ---------------------------------------------------------------- opened, for drinking

def can_open(label):
    def b():
        lathe("Can", "C-c8c8ce-70", [(0, 0), (0.026, 0), (0.033, 0.008), (0.033, 0.11), (0.027, 0.12), (0.027, 0.123), (0.024, 0.122), (0, 0.118)], 18)
        lathe("Label", "T-" + label, [(0.0333, 0.012), (0.0333, 0.106)], 18, smooth=True)
        # the mouth of the can, punched open, and the tab lifted
        v = [(-0.007, -0.021, 0.1226), (0.007, -0.021, 0.1226), (0.008, -0.007, 0.1214), (-0.008, -0.007, 0.1214)]
        make("Opening", "C-0c0a0c-10", v, [[0, 1, 2, 3]], [(0, 0), (1, 0), (1, 1), (0, 1)])
        box("Tab", "C-b8b8be-60", (0.012, 0.002, 0.016), (0, 0.004, 0.1205))
    return b


def water_open():
    lathe("Bottle", "C-cfe4f0-75", [(0, 0), (0.03, 0), (0.034, 0.012), (0.034, 0.15), (0.03, 0.18), (0.016, 0.205), (0.014, 0.222), (0.011, 0.222), (0.011, 0.214)], 16)
    lathe("Label", "T-lbl_water", [(0.0345, 0.06), (0.0345, 0.125)], 16)
    lathe("Ring", "C-f2f2f4-40", [(0.0145, 0.205), (0.0155, 0.205), (0.0155, 0.209), (0.0145, 0.209)], 14, smooth=False)
    disk("Mouth", "C-1a2a34-10", 0.011, 0.214, 14)


def eggwhites_open():
    box("Carton", "T-lbl_eggwhites", (0.07, 0.07, 0.15))
    v = [(-0.035, -0.035, 0.15), (0.035, -0.035, 0.15), (0.035, 0.035, 0.15), (-0.035, 0.035, 0.15), (-0.035, 0, 0.185), (0.035, 0, 0.185)]
    f = [[0, 1, 5, 4], [2, 3, 4, 5], [1, 2, 5], [3, 0, 4]]
    uvs = [(0, 0), (1, 0), (1, 1), (0, 1), (0, 0), (1, 0), (1, 1), (0, 1), (0, 0), (1, 0), (0.5, 1), (0, 0), (1, 0), (0.5, 1)]
    make("Gable", "C-fafaf6-20", v, f, uvs)
    box("Fin", "C-fafaf6-20", (0.07, 0.006, 0.018), (0, 0, 0.183))
    lathe("Spout", "C-f3c43a-40", [(0.009, 0.163), (0.011, 0.163), (0.011, 0.168), (0.009, 0.168)], 10, smooth=False, xy=(0, -0.018))
    disk("Mouth", "C-e8e2d0-10", 0.009, 0.1675, 10, xy=(0, -0.018))



# ---------------------------------------------------------------- the girl on the stream (arms are built in Unity so they can move)

def streamer():
    skin, hoodie, hair, dark = "C-f2cfc2-25", "C-f4b6cf-15", "C-2a1a1c-30", "C-120a0e-80"
    body = lathe("Body", hoodie, [(0, 0), (0.15, 0), (0.17, 0.08), (0.165, 0.3), (0.14, 0.4), (0.07, 0.45), (0, 0.46)], 20)
    for v in body.data.vertices:
        v.co.x *= 1.15
        v.co.y *= 0.72
    blob("Hood", hoodie, (0, 0.07, 0.43), (0.12, 0.06, 0.06), 0.08, 2, 1, False)
    lathe("Neck", skin, [(0.034, 0.43), (0.032, 0.53)], 12)
    blob("Head", skin, (0, 0, 0.6), (0.083, 0.093, 0.108), 0.0, 3, 2, False)
    blob("Hair", hair, (0, 0.02, 0.616), (0.093, 0.098, 0.122), 0.02, 3, 3, False)
    box("Bangs", hair, (0.15, 0.03, 0.045), (0, -0.075, 0.648))
    box("HairBack", hair, (0.17, 0.05, 0.24), (0, 0.065, 0.42))
    blob("EyeL", dark, (-0.031, -0.087, 0.607), (0.011, 0.004, 0.015), 0.0, 2, 4, False)
    blob("EyeR", dark, (0.031, -0.087, 0.607), (0.011, 0.004, 0.015), 0.0, 2, 5, False)
    blob("ShineL", "C-ffffff-60", (-0.027, -0.0905, 0.612), (0.003, 0.001, 0.003), 0.0, 1, 6, False)
    blob("ShineR", "C-ffffff-60", (0.035, -0.0905, 0.612), (0.003, 0.001, 0.003), 0.0, 1, 7, False)
    blob("BlushL", "C-f29ab0-10", (-0.047, -0.078, 0.583), (0.014, 0.003, 0.009), 0.0, 2, 8, False)
    blob("BlushR", "C-f29ab0-10", (0.047, -0.078, 0.583), (0.014, 0.003, 0.009), 0.0, 2, 9, False)
    blob("Nose", skin, (0, -0.095, 0.585), (0.006, 0.006, 0.009), 0.0, 1, 10, False)
    blob("Mouth", "C-6a1825-30", (0, -0.091, 0.556), (0.016, 0.005, 0.006), 0.0, 2, 11, False)



# ---------------------------------------------------------------- binge extras

def boba():
    # milk tea in a clear cup: the tea is the cup's body, the pearls pressed against the wall at the bottom
    lathe("Tea", "C-d9b38c-35", [(0, 0), (0.034, 0), (0.042, 0.15), (0, 0.15)], 22)
    lathe("Rim", "C-f4eef0-60", [(0.0425, 0.148), (0.045, 0.156), (0.043, 0.158)], 22)
    disk("Seal", "T-lbl_boba", 0.044, 0.157, 22)
    streaks = []
    for i in range(5):
        a = i / 5 * math.tau + 0.4
        pts = []
        for k in range(13):
            z = 0.025 + k * 0.0095
            r = 0.034 + 0.008 * z / 0.15 + 0.0006
            aa = a + math.sin(k * 0.9 + i) * 0.12 + k * 0.03
            pts.append((r * math.cos(aa), r * math.sin(aa), z))
        streaks.append(tube(f"Streak{i}", "C-8a5030-30", pts, 0.0016, 5))
    join(streaks, "Syrup--C-8a5030-30")
    pearls = []
    rr = random.Random(21)
    for ring in range(3):
        z = 0.008 + ring * 0.011
        r = 0.0345 + 0.008 * z / 0.15 - 0.002
        n = 15
        for k in range(n):
            a = k / n * math.tau + ring * 0.2 + rr.uniform(-0.05, 0.05)
            pearls.append(blob(f"Pearl{ring}_{k}", "C-1a0e0a-70", (r * math.cos(a), r * math.sin(a), z), (0.0055, 0.0055, 0.0055), 0.0, 1, k, False))
    join(pearls, "Pearls--C-1a0e0a-70")
    tube("Straw", "C-f08ab0-55", [(0.008, 0.004, 0.11), (0.014, 0.007, 0.25)], 0.0062, 10, False)


def mcflurry():
    lathe("Cup", "T-lbl_flurry", [(0, 0), (0.036, 0), (0.046, 0.105), (0, 0.105)], 22)
    lathe("CupRim", "C-faf6f6-40", [(0.046, 0.103), (0.0475, 0.108), (0.045, 0.109)], 22)
    # soft serve swirled up over the rim, cookie bits through it
    lathe("SoftServe", "C-f8f2ec-35", [(0, 0.14), (0.018, 0.137), (0.034, 0.126), (0.044, 0.112), (0.045, 0.104), (0, 0.104)], 22)
    swirl = []
    pts = [(0.03 * (1 - t / 3.2) * math.cos(t * 2.2), 0.03 * (1 - t / 3.2) * math.sin(t * 2.2), 0.126 + t * 0.006) for t in [k * 0.2 for k in range(15)]]
    swirl.append(tube("Swirl", "C-f8f2ec-35", pts, 0.009, 8))
    join(swirl, "Swirl--C-f8f2ec-35")
    rr = random.Random(5)
    bits = []
    for i in range(22):
        a = rr.uniform(0, math.tau); r = rr.uniform(0.0, 0.04)
        z = 0.14 - (r / 0.045) ** 2 * 0.03 + 0.002
        bits.append(box(f"Bit{i}", "C-2a1c1e-20", (rr.uniform(0.006, 0.011), rr.uniform(0.005, 0.009), 0.004), (r * math.cos(a), r * math.sin(a), z), rot_z=rr.uniform(0, 3)))
    join(bits, "Cookie--C-2a1c1e-20")
    # the long square spoon, stuck in
    sp = box("Spoon", "C-f2f2f6-50", (0.012, 0.004, 0.17), (0, 0, -0.1))
    sp.rotation_euler = (math.radians(14), math.radians(-10), 0.3)
    sp.location = (0.012, 0.01, 0.14)


MODELS = [
    ("can_diet", can("lbl_diet")), ("can_coffee", can("lbl_coffee")), ("water_bottle", water), ("kettle", kettle),
    ("burger", burger), ("fries", fries), ("poutine", poutine), ("icecream", icecream), ("nuggets", nuggets),
    ("sodacup", sodacup), ("cookie", cookie), ("bag", bag(False)), ("bag_open", bag(True)), ("eggwhites", eggwhites),
    ("ozempic", ozempic), ("ricecake", ricecake), ("jello", jello), ("phone", phone), ("mug", mug), ("note", note),
    ("ricecake_eat", ricecake_eat), ("jello_eat", jello_eat),
    ("trash_wrapper", trash_wrapper), ("trash_napkin", trash_napkin), ("trash_carton", trash_carton), ("trash_cup", trash_cup), ("trash_box", trash_box),
    ("can_cola", can_cola), ("chips_bag", chips_bag), ("donut", donut), ("candy_bar", candy_bar),
    ("streamer", streamer), ("boba", boba), ("mcflurry", mcflurry),
    ("can_diet_open", can_open("lbl_diet")), ("can_coffee_open", can_open("lbl_coffee")), ("water_bottle_open", water_open), ("eggwhites_open", eggwhites_open),
]

clear()
made = {}
for name, build in MODELS:
    model(name, build)
    if "ONLY" not in globals() or name in ONLY:
        made[name] = export(name)
result = {"exported": made, "out": OUT}
