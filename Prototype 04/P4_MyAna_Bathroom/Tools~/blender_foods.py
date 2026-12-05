# More food for the kitchen that never ends: ramen, tacos, popcorn, pizza, hot dogs, sushi, cake, spaghetti.
# Uses the helpers from blender_models.py (same naming rules: "<Part>--C-rrggbb-SS").
import os, math, random
HERE = "/Users/Apple/Desktop/CART-315/Prototype 04/P4_MyAna_Bathroom/Tools~"
src = open(os.path.join(HERE, "blender_models.py")).read()
src = src.split("MODELS = [")[0].replace("P4_MyAna_Kitchen", "P4_MyAna_Bathroom")
g = {}
exec(src, g)
make, lathe, box, tube, blob, disk, solidify, join, model, export, clear = (g[k] for k in ("make", "lathe", "box", "tube", "blob", "disk", "solidify", "join", "model", "export", "clear"))
rr = random.Random(77)

def ramen():
    lathe("Bowl", "C-e0435a-40", [(0, 0), (0.04, 0), (0.045, 0.006), (0.085, 0.05), (0.09, 0.07), (0.084, 0.07), (0.079, 0.052), (0.04, 0.012), (0, 0.012)], 24)
    disk("Broth", "C-c9893f-70", 0.08, 0.058, 24)
    nd = []
    for i in range(14):
        a0 = rr.uniform(0, 6.28); r0 = rr.uniform(0.0, 0.05)
        pts = []
        for k in range(8):
            t = k / 7
            a = a0 + t * rr.uniform(1.5, 3)
            r = r0 + 0.02 * math.sin(t * 9 + i)
            pts.append((r * math.cos(a), r * math.sin(a), 0.06 + 0.004 * math.sin(t * 12 + i)))
        nd.append(tube(f"N{i}", "C-f2d27a-30", pts, 0.0035, 5))
    join(nd, "Noodles--C-f2d27a-30")
    for k, (x, y) in enumerate([(0.03, -0.02), (-0.025, 0.03)]):
        blob(f"Egg{k}", "C-fbf6ec-40", (x, y, 0.058), (0.02, 0.014, 0.01), 0.03, 2, k, True)
        disk(f"Yolk{k}", "C-f59a1c-50", 0.009, 0.069, 12, xy=(x, y))
    for k in range(3):
        d = disk(f"Pork{k}", "C-b0704e-30", 0.024, 0.063 + k * 0.002, 14, xy=(-0.035 + k * 0.012, -0.035 + k * 0.008), wobble=0.12, seed=k)
    disk("Nori", "C-1c2a1e-20", 0.022, 0.07, 4, xy=(0.04, 0.035))
    for k in range(2):
        s = tube(f"Stick{k}", "C-c98b54-20", [(-0.1 + k * 0.012, -0.05, 0.072), (0.1 + k * 0.012, 0.06, 0.072)], 0.0035, 6)

def taco():
    N, r, L = 14, 0.045, 0.13
    v, f = [], []
    for j, y in enumerate((-L / 2, L / 2)):
        for k in range(N + 1):
            a = math.pi * k / N
            v.append((r * math.cos(a), y, r - r * math.sin(a) + 0.002))
    for k in range(N):
        f.append([k, k + 1, N + 2 + k, N + 1 + k])
    solidify(make("Shell", "C-f0c25a-30", v, f, None, True), 0.004)
    blob("Meat", "C-6a3a1e-20", (0, 0, 0.035), (0.03, 0.055, 0.02), 0.3, 2, 3, False)
    let = [blob(f"L{i}", "C-74c34a-30", (rr.uniform(-0.025, 0.025), rr.uniform(-0.05, 0.05), 0.05), (0.012, 0.012, 0.006), 0.4, 1, i, False) for i in range(10)]
    join(let, "Lettuce--C-74c34a-30")
    tom = [box(f"T{i}", "C-e2332a-40", (0.009, 0.009, 0.008), (rr.uniform(-0.02, 0.02), rr.uniform(-0.05, 0.05), 0.052), rot_z=rr.uniform(0, 3)) for i in range(9)]
    join(tom, "Tomato--C-e2332a-40")
    ch = [box(f"C{i}", "C-f5a623-30", (0.002, 0.016, 0.002), (rr.uniform(-0.025, 0.025), rr.uniform(-0.05, 0.05), 0.056), rot_z=rr.uniform(0, 3)) for i in range(18)]
    join(ch, "Cheese--C-f5a623-30")

def popcorn():
    lathe("Bucket", "C-faf6f2-30", [(0, 0), (0.05, 0), (0.07, 0.16), (0, 0.16)], 24)
    st = []
    for k in range(8):
        a = 2 * math.pi * k / 8
        s = box(f"S{k}", "C-e3243b-40", (0.022, 0.004, 0.161), (0, 0, 0))
        s.location = (0.0605 * math.cos(a), 0.0605 * math.sin(a), 0)
        s.rotation_euler = (0, -math.atan2(0.02, 0.16) * 1, a + math.pi / 2)
        st.append(s)
    pc = []
    for i in range(70):
        a = rr.uniform(0, 6.28); r = rr.uniform(0, 0.066)
        z = 0.16 + (1 - (r / 0.07) ** 2) * 0.05 * rr.uniform(0.5, 1)
        pc.append(blob(f"P{i}", "C-fff2c4-20", (r * math.cos(a), r * math.sin(a), z), (0.011, 0.011, 0.01), 0.45, 1, i, False))
    for i in range(10):
        pc.append(blob(f"F{i}", "C-fff2c4-20", (rr.uniform(-0.12, 0.12), rr.uniform(-0.12, 0.12), 0.004), (0.01, 0.01, 0.008), 0.45, 1, 100 + i, False))
    join(pc, "Popcorn--C-fff2c4-20")
    for s in st:
        s.name = "Stripe--C-e3243b-40"

def slice_prism(name, code, pts, z0, z1):
    n = len(pts)
    v = [(x, y, z0) for x, y in pts] + [(x, y, z1) for x, y in pts]
    f = [list(range(n))[::-1], [n + i for i in range(n)]]
    for i in range(n):
        j = (i + 1) % n
        f.append([i, j, n + j, n + i])
    return make(name, code, v, f, None, False)

def pizza():
    tri = [(0, -0.13), (0.075, 0.06), (-0.075, 0.06)]
    slice_prism("Base", "C-e8b86a-30", tri, 0, 0.008)
    slice_prism("Cheese", "C-f8d24a-60", [(0, -0.12), (0.066, 0.052), (-0.066, 0.052)], 0.008, 0.012)
    tube("Crust", "C-c98a40-30", [(-0.078, 0.062, 0.01), (0, 0.068, 0.012), (0.078, 0.062, 0.01)], 0.011, 8)
    pep = [disk(f"Pep{i}", "C-b5262a-40", 0.013, 0.0125, 12, xy=xy) for i, xy in enumerate([(0, -0.06), (0.03, 0.02), (-0.03, 0.025), (0, 0.0)])]
    join(pep, "Pepperoni--C-b5262a-40")
    tube("Drip", "C-f8d24a-60", [(0.02, -0.06, 0.012), (0.032, -0.07, 0.004), (0.036, -0.075, 0.0)], 0.004, 6)

def hotdog():
    blob("Bun", "C-d9994e-30", (0, 0, 0.02), (0.03, 0.085, 0.022), 0.05, 2, 1, True)
    tube("Sausage", "C-a3432a-50", [(0, -0.1, 0.035), (0, -0.05, 0.04), (0, 0.05, 0.04), (0, 0.1, 0.035)], 0.013, 10)
    pts = [(0.008 * math.sin(k * 1.3), -0.08 + k * 0.01, 0.054) for k in range(17)]
    tube("Mustard", "C-f2c81a-60", pts, 0.003, 5)
    pts = [(-0.008 * math.sin(k * 1.3 + 1), -0.075 + k * 0.01, 0.055) for k in range(16)]
    tube("Ketchup", "C-d1201c-60", pts, 0.003, 5)

def sushi():
    box("Tray", "C-1a1a1c-60", (0.2, 0.11, 0.008))
    box("Rim", "C-b02030-40", (0.2, 0.11, 0.016), taper=1.0).scale = (1, 1, 1)
    bpy = g["bpy"]
    for i in range(6):
        x = -0.075 + (i % 3) * 0.075 * 1.0
        y = -0.025 + (i // 3) * 0.05
        lathe(f"Nori{i}", "C-1d261d-30", [(0, 0.008), (0.021, 0.008), (0.021, 0.036), (0, 0.036)], 14, smooth=False, xy=(x, y))
        disk(f"Rice{i}", "C-f6f4ee-20", 0.019, 0.0365, 14, xy=(x, y))
        disk(f"Fish{i}", "C-f2826a-50" if i % 2 else "C-e8344a-50", 0.008, 0.037, 10, xy=(x, y))
    blob("Wasabi", "C-8cbf3a-30", (0.08, 0.045, 0.01), (0.012, 0.01, 0.008), 0.2, 1, 3)
    blob("Ginger", "C-f4b4b4-40", (-0.08, 0.045, 0.01), (0.015, 0.012, 0.006), 0.3, 1, 4)

def cake():
    wedge = [(0, -0.1), (0.05, 0.04), (-0.05, 0.04)]
    slice_prism("Sponge", "C-f6d7a0-20", wedge, 0, 0.03)
    slice_prism("Jam", "C-d42a5a-50", wedge, 0.03, 0.036)
    slice_prism("Sponge2", "C-f6d7a0-20", wedge, 0.036, 0.066)
    slice_prism("Icing", "C-ff9ec6-50", [(0, -0.102), (0.053, 0.042), (-0.053, 0.042)], 0.066, 0.078)
    blob("Cream", "C-fff6f8-40", (0, 0.02, 0.078), (0.014, 0.014, 0.012), 0.2, 1, 2, True)
    blob("Cherry", "C-c2102a-70", (0, 0.02, 0.095), (0.008, 0.008, 0.008), 0.05, 2, 3, False)
    lathe("Plate", "C-f8f6f6-60", [(0, 0), (0.1, 0), (0.12, 0.008), (0.115, 0.01), (0, 0.004)], 24, z0=-0.004)

def spaghetti():
    lathe("Plate", "C-f8f6f6-60", [(0, 0), (0.09, 0), (0.13, 0.012), (0.125, 0.014), (0, 0.005)], 24)
    sp = []
    for i in range(30):
        a0 = rr.uniform(0, 6.28); r0 = rr.uniform(0.005, 0.06)
        pts = []
        for k in range(10):
            t = k / 9
            a = a0 + t * 4
            r = r0 * (1 - t * 0.5)
            pts.append((r * math.cos(a), r * math.sin(a), 0.01 + (0.06 - r) * 0.5 + t * 0.01))
        sp.append(tube(f"S{i}", "C-f1d78a-30", pts, 0.0025, 4))
    join(sp, "Spaghetti--C-f1d78a-30")
    blob("Sauce", "C-b8221a-60", (0, 0, 0.04), (0.035, 0.035, 0.012), 0.3, 2, 9, False)
    mb = [blob(f"M{i}", "C-5a2e1e-20", (0.035 * math.cos(i * 2.1), 0.035 * math.sin(i * 2.1), 0.035), (0.013, 0.013, 0.012), 0.15, 1, i, False) for i in range(3)]
    join(mb, "Meatballs--C-5a2e1e-20")

FOODS = [("ramen", ramen), ("taco", taco), ("popcorn", popcorn), ("pizza", pizza), ("hotdog", hotdog), ("sushi", sushi), ("cake", cake), ("spaghetti", spaghetti)]
clear()
made = {}
for name, build in FOODS:
    try:
        model(name, build)
        made[name] = export(name)
    except Exception as e:
        made[name] = "ERR " + repr(e)
result = {"made": made}
