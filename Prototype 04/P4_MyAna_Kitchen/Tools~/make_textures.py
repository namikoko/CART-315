"""Pixel textures for the My Ana kitchen level. Writes PNGs into Assets/PinkBackrooms/Textures/Kitchen."""
import math
import os
import random
import sys

from PIL import Image, ImageDraw, ImageFilter, ImageFont

OUT = sys.argv[1]
os.makedirs(OUT, exist_ok=True)
random.seed(315)

SANS = "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf"
SANS_REG = "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf"
MONO = "/usr/share/fonts/truetype/dejavu/DejaVuSansMono-Bold.ttf"


def font(path, size):
    return ImageFont.truetype(path, size)


def save(img, name):
    img.save(os.path.join(OUT, name + ".png"))


def specks(img, n, colors, size=1):
    d = ImageDraw.Draw(img)
    w, h = img.size
    for _ in range(n):
        x, y = random.randrange(w), random.randrange(h)
        d.rectangle([x, y, x + size - 1, y + size - 1], fill=random.choice(colors))


def centered(d, box, text, f, fill):
    l, t, r, b = d.textbbox((0, 0), text, font=f)
    x = box[0] + (box[2] - box[0] - (r - l)) / 2 - l
    y = box[1] + (box[3] - box[1] - (b - t)) / 2 - t
    d.text((x, y), text, font=f, fill=fill)


# ---------------------------------------------------------------- surfaces

def tile():
    img = Image.new("RGB", (64, 64))
    d = ImageDraw.Draw(img)
    a, b = (226, 168, 186), (238, 226, 226)
    for i in range(4):
        for j in range(4):
            c = a if (i + j) % 2 == 0 else b
            c = tuple(max(0, min(255, v + random.randint(-6, 6))) for v in c)
            d.rectangle([i * 16, j * 16, i * 16 + 15, j * 16 + 15], fill=c)
    for k in range(0, 64, 16):
        d.line([(k, 0), (k, 63)], fill=(196, 170, 172))
        d.line([(0, k), (63, k)], fill=(196, 170, 172))
    specks(img, 70, [(170, 140, 140), (150, 120, 125), (205, 185, 185)])
    save(img, "k_tile")


def wallpaper():
    img = Image.new("RGB", (64, 64), (214, 158, 176))
    d = ImageDraw.Draw(img)
    for (x, y) in [(8, 8), (40, 8), (24, 24), (56, 24), (8, 40), (40, 40), (24, 56), (56, 56)]:
        d.point([(x, y - 1), (x - 1, y), (x, y), (x + 1, y), (x, y + 1)], fill=(246, 232, 236))
    specks(img, 60, [(200, 145, 162), (190, 138, 155)])
    save(img, "k_wallpaper")


def counter():
    img = Image.new("RGB", (32, 32), (236, 206, 214))
    specks(img, 90, [(214, 180, 190), (246, 226, 230), (200, 170, 178)])
    save(img, "k_counter")


def metal():
    img = Image.new("RGB", (32, 32), (205, 200, 204))
    d = ImageDraw.Draw(img)
    for y in range(32):
        v = 196 + int(10 * math.sin(y * 0.9)) + random.randint(-4, 4)
        d.line([(0, y), (31, y)], fill=(v, v - 3, v))
    save(img, "k_metal")


def appliance():
    img = Image.new("RGB", (32, 32), (238, 234, 230))
    specks(img, 40, [(226, 220, 216), (214, 206, 200), (246, 242, 240)])
    save(img, "k_appliance")


def tunnel():
    # the inside of the fridge, forever: white plastic with faint shelf lines and yellowing
    img = Image.new("RGB", (32, 32), (232, 236, 236))
    d = ImageDraw.Draw(img)
    d.line([(0, 31), (31, 31)], fill=(200, 206, 206))
    d.line([(31, 0), (31, 31)], fill=(214, 220, 220))
    specks(img, 30, [(224, 222, 206), (214, 214, 200), (240, 244, 244)])
    save(img, "k_fridge_inside")


# ---------------------------------------------------------------- labels (u wraps around the can)

def label(name, size, bg, band, text, tcol, f=None, stripes=False):
    img = Image.new("RGB", size, bg)
    d = ImageDraw.Draw(img)
    w, h = size
    if band:
        d.rectangle([0, h // 3, w, 2 * h // 3], fill=band)
    if stripes:
        for x in range(0, w, 8):
            d.rectangle([x, 0, x + 3, h], fill=(236, 236, 236))
    f = f or font(SANS, max(7, h // 4))
    for cx in (w // 4, 3 * w // 4):
        centered(d, (cx - w // 4, 0, cx + w // 4, h), text, f, tcol)
    save(img, name)


def labels():
    label("lbl_diet", (64, 32), (196, 198, 204), (238, 150, 186), "DIET", (255, 255, 255))
    label("lbl_water", (64, 32), (210, 230, 242), (150, 196, 232), "WATER", (255, 255, 255))
    label("lbl_coffee", (64, 32), (28, 24, 26), None, "BLACK", (236, 232, 232), font(SANS, 9))
    label("lbl_icecream", (64, 32), (246, 240, 226), (232, 160, 180), "VANILLA", (255, 255, 255), font(SANS, 8))
    label("lbl_sodacup", (64, 32), (214, 40, 46), None, "", (0, 0, 0), stripes=True)

    def box(name, bg, text, tcol, f):
        img = Image.new("RGB", (32, 32), bg)
        d = ImageDraw.Draw(img)
        d.rectangle([0, 0, 31, 31], outline=tuple(max(0, c - 30) for c in bg))
        centered(d, (0, 4, 32, 28), text, f, tcol)
        save(img, name)

    box("lbl_ricecake", (236, 222, 196), "RICE\nCAKES", (160, 110, 90), font(SANS, 8))
    box("lbl_jello", (246, 176, 200), "0\nCAL", (255, 255, 255), font(SANS, 10))
    box("lbl_tea_detox", (196, 226, 196), "DETOX", (70, 120, 80), font(SANS, 7))
    box("lbl_tea_slim", (236, 206, 226), "SLIM", (150, 80, 120), font(SANS, 9))
    box("lbl_tea_green", (214, 236, 200), "GREEN", (80, 130, 70), font(SANS, 7))
    box("lbl_poutine", (246, 236, 214), "POUTINE", (180, 60, 50), font(SANS, 6))
    box("lbl_fries", (214, 40, 46), "", (0, 0, 0), font(SANS, 6))

    # burger wrapper: greasy yellow paper with a red band
    img = Image.new("RGB", (32, 32), (244, 214, 120))
    d = ImageDraw.Draw(img)
    d.rectangle([0, 12, 31, 19], fill=(206, 50, 44))
    specks(img, 30, [(220, 186, 96), (250, 230, 160), (200, 160, 80)])
    save(img, "lbl_burger")

    # crumpled wrapper heap colour noise
    img = Image.new("RGB", (32, 32))
    px = img.load()
    pal = [(244, 214, 120), (206, 50, 44), (240, 236, 230), (214, 40, 46), (236, 206, 160), (200, 190, 186), (246, 240, 226)]
    for y in range(0, 32, 4):
        for x in range(0, 32, 4):
            c = random.choice(pal)
            for j in range(4):
                for i in range(4):
                    s = random.randint(-14, 8)
                    px[x + i, y + j] = tuple(max(0, min(255, v + s)) for v in c)
    save(img, "k_wrappers")

    # food colours
    def flat(name, base, var, pal2=None):
        img = Image.new("RGB", (16, 16), base)
        specks(img, 60, pal2 or [tuple(max(0, min(255, v + var * random.choice((-1, 1)))) for v in base)])
        save(img, name)

    flat("food_fries", (238, 196, 90), 18, [(250, 214, 110), (214, 170, 70)])
    flat("food_poutine", (214, 170, 110), 20, [(120, 70, 40), (246, 236, 214), (150, 90, 50)])
    flat("food_bun", (206, 140, 70), 16, [(230, 170, 96), (246, 230, 200)])
    flat("food_icecream", (246, 238, 220), 8, [(236, 226, 206)])


# ---------------------------------------------------------------- sticky notes

NOTE_COLS = [(250, 238, 140), (252, 196, 212), (250, 222, 160), (232, 206, 240)]


def scrawl(text, messy, col, seed, scribble=False):
    """A post-it in thick marker: one or two big words so it reads in the low-res game."""
    rnd = random.Random(seed)
    S = 512
    big = Image.new("RGB", (S, S), col)
    d = ImageDraw.Draw(big)
    d.rectangle([0, 0, S - 1, 70], fill=tuple(max(0, c - 22) for c in col))      # the sticky strip
    d.rectangle([0, S - 14, S - 1, S - 1], fill=tuple(max(0, c - 12) for c in col))
    lines = text.split("\n")
    longest = max(len(l) for l in lines)
    size = int(min(170, 640 / max(3, longest)) * (0.85 if len(lines) > 1 else 1))
    f = font(SANS, size)
    ink = (30, 22, 34) if not messy else rnd.choice([(30, 22, 34), (170, 18, 52), (20, 20, 20)])
    total_h = len(lines) * size * 1.05
    y = 70 + (S - 70 - total_h) / 2
    for line in lines:
        w = d.textlength(line, font=f)
        x = (S - w) / 2
        for ch in line:
            jx = rnd.uniform(-4, 4) * (2 if messy else 1)
            jy = rnd.uniform(-5, 5) * (2 if messy else 1)
            g = Image.new("L", (size * 2, size * 2), 0)
            ImageDraw.Draw(g).text((size // 2, size // 4), ch, font=f, fill=255)
            g = g.rotate(rnd.uniform(-6, 6) * (2 if messy else 1), resample=Image.BILINEAR)
            big.paste(ink, (int(x + jx - size // 2), int(y + jy - size // 4)), g)
            x += d.textlength(ch, font=f)
        y += size * 1.05
    if scribble:
        pts = [(rnd.randint(60, 450), rnd.randint(120, 480)) for _ in range(3)]
        d.line(pts, fill=ink, width=10)
    return big.resize((128, 128), Image.LANCZOS).quantize(48).convert("RGB")


def notes():
    # quieter than orders: the voice is more convincing when it sounds kind
    calm = ["water\nfirst", "not yet", "you're\nokay", "just tea", "later", "be good"]
    worse = ["you\npromised", "just\nonce", "nobody\nknows", "it's fine", "not\nagain", "be good"]
    worst = ["again", "why", "monday", "start\nover", "piggy", "sorry", "tomorrow", "it's okay", "be good", "again"]
    for i, t in enumerate(calm):
        save(scrawl(t, False, NOTE_COLS[i % len(NOTE_COLS)], i), f"note_a{i}")
    for i, t in enumerate(worse):
        save(scrawl(t, True, NOTE_COLS[(i + 1) % len(NOTE_COLS)], 100 + i), f"note_b{i}")
    for i, t in enumerate(worst):
        save(scrawl(t, True, NOTE_COLS[(i + 2) % len(NOTE_COLS)], 200 + i, i % 4 == 0), f"note_c{i}")
    # right before the way out: no more pretending to be kind
    final = ["PIG", "DISGUSTING", "LOOK WHAT\nYOU DID", "YOU ATE\nALL OF IT", "NO\nCONTROL",
             "PATHETIC", "FAT PIG", "WHY ARE\nYOU LIKE\nTHIS", "PIGGY\nPIGGY", "GROSS"]
    for i, t in enumerate(final):
        save(scrawl(t, True, NOTE_COLS[(i + 3) % len(NOTE_COLS)], 300 + i, i % 3 == 0), f"note_d{i}")


# ---------------------------------------------------------------- phone screens (64 x 128, portrait)

def phone():
    def base(dark=True):
        img = Image.new("RGB", (64, 128), (40, 20, 34) if dark else (250, 244, 246))
        if dark:
            d = ImageDraw.Draw(img)
            for y in range(128):
                c = (int(40 + y * 0.5), int(20 + y * 0.15), int(34 + y * 0.35))
                d.line([(0, y), (63, y)], fill=c)
        return img

    img = base()
    d = ImageDraw.Draw(img)
    centered(d, (0, 14, 64, 40), "3:14", font(SANS, 16), (255, 236, 244))
    centered(d, (0, 38, 64, 48), "thursday", font(SANS_REG, 7), (230, 200, 214))
    save(img, "phone_lock")

    d.rounded_rectangle([4, 62, 59, 92], 4, fill=(250, 236, 242))
    d.text((8, 65), "DELIVERY", font=font(SANS, 6), fill=(200, 80, 120))
    d.text((8, 74), "craving", font=font(SANS_REG, 7), fill=(40, 30, 40))
    d.text((8, 82), "something?", font=font(SANS_REG, 7), fill=(40, 30, 40))
    save(img, "phone_notif")

    img = base(False)
    d = ImageDraw.Draw(img)
    d.rectangle([0, 0, 63, 14], fill=(236, 120, 160))
    centered(d, (0, 0, 64, 14), "your cart", font(SANS, 7), (255, 255, 255))
    items = ["burger x2", "lg fries x2", "poutine", "ice cream", "lg soda", "nuggets 20"]
    y = 20
    for it in items:
        d.rectangle([4, y + 1, 9, y + 6], fill=(240, 200, 214))
        d.text((12, y), it, font=font(SANS_REG, 6), fill=(50, 40, 50))
        y += 11
    d.text((4, y + 2), "added for you", font=font(SANS_REG, 5), fill=(160, 140, 150))
    d.rounded_rectangle([4, 102, 59, 120], 5, fill=(236, 90, 140))
    centered(d, (4, 102, 60, 120), "PLACE ORDER", font(SANS, 7), (255, 255, 255))
    save(img, "phone_cart")

    img = base(False)
    d = ImageDraw.Draw(img)
    d.rectangle([0, 0, 63, 14], fill=(236, 120, 160))
    centered(d, (0, 0, 64, 14), "order placed", font(SANS, 7), (255, 255, 255))
    centered(d, (0, 40, 64, 56), "on its", font(SANS, 9), (60, 40, 50))
    centered(d, (0, 54, 64, 70), "way", font(SANS, 9), (60, 40, 50))
    for i in range(5):
        d.rectangle([12 + i * 9, 84, 16 + i * 9, 88], fill=(236, 90, 140) if i < 2 else (230, 210, 220))
    centered(d, (0, 96, 64, 110), "leave at door", font(SANS_REG, 6), (150, 130, 140))
    save(img, "phone_ordered")


# ---------------------------------------------------------------- mukbang frames (160 x 120)

CHAT = [
    "omg the size", "how r u skinny", "SO CRUNCHY", "piggy", "asmr queen", "mouth sounds pls",
    "i ate with u", "do another bite", "piggy lol", "#mukbang", "i could never", "where does it go",
    "1.2k watching", "she eats like that daily??", "mmmmm", "piggy", "eat eat eat", "dont stop",
]


def mukbang():
    fsmall = font(SANS_REG, 7)

    def scene(frame, stare=False, frozen=False):
        img = Image.new("RGB", (160, 120), (236, 196, 208))
        d = ImageDraw.Draw(img)
        # ring light glow and a pink bedroom behind her
        d.ellipse([20, -30, 104, 54], fill=(246, 222, 228))
        for x in range(0, 124, 12):
            d.line([(x, 0), (x, 70)], fill=(226, 184, 198))
        # the table and the food mountain
        d.rectangle([0, 86, 124, 120], fill=(250, 240, 240))
        piles = [(8, 76, 34, 92, (238, 196, 90)), (34, 80, 58, 94, (206, 140, 70)), (70, 78, 96, 94, (214, 40, 46)),
                 (96, 80, 122, 96, (214, 170, 110)), (52, 88, 76, 100, (246, 238, 220))]
        for i, (a, b, c, e, col) in enumerate(piles):
            if frame > 3 and i == frame % 5:
                continue
            d.ellipse([a, b, c, e], fill=col, outline=tuple(max(0, v - 40) for v in col))
        # her: no face, just skin where a face should be
        skin, hair, top = (238, 206, 196), (60, 36, 40), (250, 250, 250)
        bob = [0, 1, 2, 1, 0, 2][frame % 6]
        if stare:
            d.rectangle([30, 52, 94, 90], fill=top)
            d.ellipse([34, 6, 90, 70], fill=hair)
            d.ellipse([40, 12, 84, 66], fill=skin)
            d.rectangle([50, 34, 54, 40], fill=(10, 6, 8))
            d.rectangle([70, 34, 74, 40], fill=(10, 6, 8))
        else:
            d.rectangle([40, 56 + bob, 84, 90], fill=top)
            d.ellipse([46, 18 + bob, 78, 52 + bob], fill=hair)
            d.ellipse([49, 22 + bob, 75, 50 + bob], fill=skin)
            # the eating arm: up to where the mouth would be on bite frames
            if frame % 3 == 2:
                d.line([(80, 64 + bob), (72, 44 + bob)], fill=skin, width=6)
                d.ellipse([66, 38 + bob, 76, 46 + bob], fill=(238, 196, 90))
            else:
                d.line([(80, 64 + bob), (92, 84)], fill=skin, width=6)
            # a mouth smear only while chewing
            if frame % 2 == 1:
                d.rectangle([58, 42 + bob, 66, 44 + bob], fill=(196, 120, 120))
        # live badge and chat
        d.rectangle([4, 4, 22, 11], fill=(230, 40, 70))
        d.text((6, 4), "LIVE", font=font(SANS, 6), fill=(255, 255, 255))
        d.rectangle([124, 0, 159, 119], fill=(30, 20, 28))
        if not frozen:
            start = frame * 2
            y = 4
            for k in range(11):
                msg = CHAT[(start + k) % len(CHAT)]
                col = (255, 120, 160) if "pig" in msg else (230, 220, 226)
                d.text((126, y), msg[:7], font=fsmall, fill=col)
                y += 10
        else:
            for k in range(11):
                d.text((126, 4 + k * 10), "piggy", font=fsmall, fill=(255, 120, 160))
        if frozen and not stare:
            d.rectangle([60, 104, 100, 112], fill=(20, 20, 20))
            d.text((62, 104), "paused", font=font(SANS_REG, 6), fill=(255, 255, 255))
        return img

    for i in range(6):
        save(scene(i), f"muk_{i}")
    save(scene(2, frozen=True), "muk_frozen")
    save(scene(0, stare=True, frozen=True), "muk_stare")


# ---------------------------------------------------------------- misc

def misc():
    # peephole: black with a soft round hole
    s = 128
    img = Image.new("RGBA", (s, s), (0, 0, 0, 255))
    px = img.load()
    for y in range(s):
        for x in range(s):
            r = math.hypot(x - s / 2 + 0.5, y - s / 2 + 0.5)
            a = 0 if r < 40 else (255 if r > 50 else int(255 * (r - 40) / 10))
            px[x, y] = (0, 0, 0, a)
    save(img, "peephole_mask")

    img = Image.new("RGB", (32, 32), (250, 244, 244))
    d = ImageDraw.Draw(img)
    d.ellipse([0, 0, 31, 31], outline=(220, 140, 170), width=2)
    for k in range(12):
        a = k * math.pi / 6
        d.point((16 + 12 * math.cos(a), 16 + 12 * math.sin(a)), fill=(80, 60, 70))
    save(img, "clock_face")

    img = Image.new("RGB", (32, 16), (16, 18, 16))
    d = ImageDraw.Draw(img)
    centered(d, (0, 0, 32, 16), "3:14", font(MONO, 9), (110, 255, 150))
    save(img, "microwave_clock")

    # cute stickers (generic, no characters): a bow and a strawberry
    img = Image.new("RGBA", (32, 32), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    d.polygon([(16, 16), (3, 7), (3, 25)], fill=(236, 90, 140, 255))
    d.polygon([(16, 16), (29, 7), (29, 25)], fill=(236, 90, 140, 255))
    d.ellipse([12, 12, 20, 20], fill=(250, 140, 180, 255))
    save(img, "sticker_bow")
    img = Image.new("RGBA", (32, 32), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    d.polygon([(6, 10), (26, 10), (16, 30)], fill=(220, 40, 60, 255))
    d.ellipse([6, 6, 26, 20], fill=(220, 40, 60, 255))
    for (x, y) in [(11, 12), (17, 11), (21, 15), (14, 18), (18, 22)]:
        d.point((x, y), fill=(255, 230, 120, 255))
    d.polygon([(10, 7), (16, 2), (22, 7), (16, 9)], fill=(70, 160, 70, 255))
    save(img, "sticker_strawberry")


def more_labels():
    # egg whites carton face
    img = Image.new("RGB", (64, 64), (250, 250, 246))
    d = ImageDraw.Draw(img)
    d.rectangle([0, 0, 63, 14], fill=(250, 214, 90))
    centered(d, (0, 0, 64, 14), "100%", font(SANS, 9), (120, 80, 20))
    centered(d, (0, 16, 64, 38), "EGG", font(SANS, 14), (40, 90, 170))
    centered(d, (0, 36, 64, 58), "WHITES", font(SANS, 11), (40, 90, 170))
    save(img, "lbl_eggwhites")
    # a plain pharmacy box: white, teal band, the name in a generic font
    img = Image.new("RGB", (128, 64), (248, 250, 250))
    d = ImageDraw.Draw(img)
    d.rectangle([0, 40, 127, 52], fill=(40, 120, 150))
    centered(d, (0, 6, 128, 30), "ozempic", font(SANS, 20), (30, 60, 110))
    centered(d, (0, 40, 128, 52), "semaglutide injection pen", font(SANS_REG, 7), (255, 255, 255))
    d.rectangle([0, 56, 127, 63], fill=(220, 226, 230))
    save(img, "lbl_ozempic")
    # paper bag print
    img = Image.new("RGB", (64, 64), (196, 160, 116))
    specks(img, 120, [(184, 148, 104), (206, 172, 128), (176, 140, 98)])
    d = ImageDraw.Draw(img)
    d.ellipse([18, 22, 46, 50], outline=(170, 40, 50), width=3)
    centered(d, (18, 22, 46, 50), "EAT", font(SANS, 8), (170, 40, 50))
    save(img, "k_bag")

    # junk food after the binge (generic, no real brands)
    img = Image.new("RGB", (64, 32), (196, 30, 40))
    d = ImageDraw.Draw(img)
    d.arc([-10, 10, 74, 50], 200, 340, fill=(255, 255, 255), width=2)
    for cx in (16, 48):
        centered(d, (cx - 16, 0, cx + 16, 24), "COLA", font(SANS, 8), (255, 255, 255))
    save(img, "lbl_cola")
    img = Image.new("RGB", (128, 128), (250, 206, 40))
    d = ImageDraw.Draw(img)
    d.rectangle([0, 0, 127, 22], fill=(214, 50, 40))
    d.rectangle([0, 106, 127, 127], fill=(214, 50, 40))
    centered(d, (0, 26, 128, 62), "CHIPS", font(SANS, 26), (200, 40, 30))
    for (x, y) in [(30, 80), (62, 74), (92, 84), (46, 94), (78, 96)]:
        d.ellipse([x - 12, y - 8, x + 12, y + 8], fill=(240, 180, 70), outline=(200, 140, 40))
    centered(d, (0, 106, 128, 127), "extra salty", font(SANS_REG, 10), (255, 240, 200))
    save(img, "lbl_chips")
    img = Image.new("RGB", (128, 32), (110, 50, 34))
    d = ImageDraw.Draw(img)
    d.rectangle([0, 0, 127, 5], fill=(236, 120, 160)); d.rectangle([0, 26, 127, 31], fill=(236, 120, 160))
    centered(d, (0, 4, 128, 28), "CHOCO", font(SANS, 16), (255, 226, 236))
    save(img, "lbl_candy")


# ---------------------------------------------------------------- the live stream overlay (chat that scrolls, LIVE badge)

def stream_overlay():
    users = ["strawberrymilk", "kitty_xo", "anaa.angel", "thinspoqueen", "bunnybites", "lilpeach", "softgirl99", "ghost"]
    W, H, ROW = 256, 1024, 64

    def chat(lines, name):
        img = Image.new("RGB", (W, H), (253, 238, 244))
        d = ImageDraw.Draw(img)
        fu, fm = font(SANS, 17), font(SANS, 22)
        for k in range(H // ROW):
            y = k * ROW + 6
            msg = lines[k % len(lines)]
            u = users[(k * 3) % len(users)]
            d.ellipse([8, y + 3, 24, y + 19], fill=(244, 160, 192) if k % 2 else (236, 120, 160))
            d.text((30, y + 1), u, font=fu, fill=(220, 70, 130))
            loud = "pig" in msg or msg.isupper()
            d.text((30, y + 25), msg, font=fm, fill=(214, 30, 90) if loud else (90, 44, 66))
            d.line([(8, k * ROW + ROW - 1), (W - 8, k * ROW + ROW - 1)], fill=(246, 214, 226))
        d.rectangle([0, 0, 3, H], fill=(244, 176, 200))
        save(img, name)

    chat(["omg the size", "how r u skinny", "SO CRUNCHY", "piggy", "mouth sounds pls", "i ate with u",
          "do another bite", "where does it go", "eat eat eat", "dont stop", "i could never", "piggy lol",
          "every day??", "mmmmm"], "muk_chat")
    chat(["piggy", "piggy", "PIGGY", "she sees u", "piggy", "look behind u", "piggy", "PIGGY"], "muk_chat_piggy")

    img = Image.new("RGB", (384, 96), (253, 238, 244))
    d = ImageDraw.Draw(img)
    d.rounded_rectangle([4, 8, 156, 88], 20, fill=(236, 50, 100))
    centered(d, (4, 8, 156, 88), "LIVE", font(SANS, 44), (255, 255, 255))
    d.ellipse([172, 38, 192, 58], fill=(236, 50, 100))
    d.text((204, 22), "1.2k", font=font(SANS, 44), fill=(214, 60, 120))
    save(img, "muk_live")


# ---------------------------------------------------------------- binge extras: cookies & cream cup, boba seal

def binge_extras():
    # the swirl cup: white, a pink wave around it, cookie flecks, no brand
    img = Image.new("RGB", (256, 128), (252, 250, 250))
    d = ImageDraw.Draw(img)
    for x in range(256):
        y = 64 + math.sin(x / 256 * math.pi * 4) * 18
        d.line([(x, y - 14), (x, y + 14)], fill=(240, 150, 186))
        d.point((x, int(y - 15)), fill=(214, 90, 140))
    rr = random.Random(7)
    for _ in range(60):
        x, y = rr.randrange(256), rr.randrange(8, 120)
        d.ellipse([x, y, x + 3, y + 2], fill=(46, 32, 34))
    centered(d, (0, 4, 256, 34), "cookies n cream", font(SANS, 20), (70, 40, 56))
    centered(d, (0, 98, 256, 124), "swirl", font(SANS, 18), (214, 90, 140))
    save(img, "lbl_flurry")
    # the boba seal: pink film with little hearts
    img = Image.new("RGB", (128, 128), (250, 206, 222))
    d = ImageDraw.Draw(img)
    for i in range(6):
        for j in range(6):
            cx, cy = 10 + i * 22 + (j % 2) * 11, 10 + j * 22
            d.text((cx - 5, cy - 7), "\u2665", font=font(SANS, 12), fill=(236, 120, 160))
    centered(d, (0, 48, 128, 80), "boba", font(SANS, 24), (255, 255, 255))
    save(img, "lbl_boba")


for fn in (tile, wallpaper, counter, metal, appliance, tunnel, labels, more_labels, notes, phone, mukbang, stream_overlay, binge_extras, misc):
    fn()
print("textures:", len([f for f in os.listdir(OUT) if f.endswith(".png")]))
