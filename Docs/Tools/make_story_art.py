"""Builds the storyboard pictures (transparent PNGs shown over the BG) from the user's game art only.

Source: Assets/ImportedAssets/BounceGameAssets (animal faces, steel beam, targets, slingshot, tower, pads, ball).
Output: Assets/ImportedAssets/0GameAssets/BounceToRescue/Story/story_1..3.png, outro_1.png (1500 x 875).
Run from the project root:  python Docs/Tools/make_story_art.py
"""
import math, os
from PIL import Image, ImageEnhance

SRC = "Assets/ImportedAssets/BounceGameAssets/"
OUT = "Assets/ImportedAssets/0GameAssets/BounceToRescue/Story/"
W, H = 1500, 875


def art(name):
    im = Image.open(SRC + name + ".png").convert("RGBA")
    a = im.getchannel("A").point(lambda v: 255 if v > 40 else 0)
    return im.crop(a.getbbox())


ANIMALS = ["bear baby", "Deer", "Otter baby", "Goat baby", "Fox baby"]


def fit(im, w=None, h=None):
    if w is None: w = round(im.width * h / im.height)
    if h is None: h = round(im.height * w / im.width)
    return im.resize((max(1, int(w)), max(1, int(h))), Image.LANCZOS)


def paste(canvas, im, cx, cy, rot=0):
    if rot: im = im.rotate(rot, resample=Image.BICUBIC, expand=True)
    canvas.alpha_composite(im, (int(cx - im.width / 2), int(cy - im.height / 2)))


def beam(length, thick):
    """Steel beam 'sliced' like in game: the bolted ends keep their shape, the middle stretches."""
    b = art("Steel Beam")
    k = thick / b.height
    end = 64
    e = max(1, round(end * k))
    left = b.crop((0, 0, end, b.height)).resize((e, int(thick)), Image.LANCZOS)
    right = b.crop((b.width - end, 0, b.width, b.height)).resize((e, int(thick)), Image.LANCZOS)
    mid = b.crop((end, 0, b.width - end, b.height)).resize((max(1, int(length) - 2 * e), int(thick)), Image.LANCZOS)
    out = Image.new("RGBA", (int(length), int(thick)))
    out.alpha_composite(left, (0, 0)); out.alpha_composite(mid, (e, 0)); out.alpha_composite(right, (int(length) - e, 0))
    return out


def face(name, size, stuck):
    f = fit(art(name), h=size) if art(name).height >= art(name).width else fit(art(name), w=size)
    if stuck:
        rgb = ImageEnhance.Brightness(f.convert("RGB")).enhance(0.8)
        rgb.putalpha(f.getchannel("A")); f = rgb
    return f


def cage(canvas, cx, floor, w, h, animal=None, face_size=None, bars=4, rot=0):
    """Animal behind steel bars: floor beam, bars, roof beam (same layout as the in-game cage)."""
    if animal: paste(canvas, face(animal, face_size or h * 0.8, True), cx, floor - h / 2, rot)
    paste(canvas, beam(w + 10, 16), cx, floor)
    for i in range(bars):
        bx = cx - w / 2 + 8 + i * (w - 16) / (bars - 1)
        paste(canvas, beam(h, 13).rotate(90, expand=True), bx, floor - h / 2)
    paste(canvas, beam(w + 18, 18), cx, floor - h)


def tower(canvas, cx, top, w, bottom):
    cap = fit(art("Tower top"), w=w + 26)
    # the user's Soil Texture, tiled (200 px per tile) over the tower body
    bw, bh = int(w - 6), int(bottom - top - cap.height / 2)
    soil = Image.open(SRC + "Soil Texture.png").convert("RGB").convert("RGBA")   # its edge pixels are half transparent: drop alpha
    tile = soil.resize((200, 200), Image.LANCZOS)
    body = Image.new("RGBA", (bw, bh))
    for ty in range(0, bh, 200):
        for tx in range(0, bw, 200):
            body.alpha_composite(tile, (tx, ty))
    canvas.alpha_composite(body, (int(cx - body.width / 2), int(top + cap.height / 2)))
    paste(canvas, cap, cx, top + cap.height / 2)


def rope(canvas, a, b, width=12):
    """The tiled Rope sprite from point a to point b."""
    r = art("Rope"); k = width / r.width; tile = r.resize((int(width), max(1, round(r.height * k))), Image.LANCZOS)
    length = int(math.dist(a, b)); strip = Image.new("RGBA", (int(width), max(1, length)))
    for y in range(0, length, tile.height): strip.alpha_composite(tile, (0, y))
    ang = math.degrees(math.atan2(b[0] - a[0], b[1] - a[1]))
    paste(canvas, strip, (a[0] + b[0]) / 2, (a[1] + b[1]) / 2, ang)


def crane(canvas, left, top, height, animals, lowered=0.0):
    """Blue crane (Pole) with the basket hanging from its left pulley and the lever at its foot, like the game."""
    pole = art("Pole"); w = height * pole.width / pole.height
    at = lambda fx, fy: (left + fx * w, top + fy * height)
    pl, pr, foot = at(82 / 751, 112 / 1133), at(0.75, 125 / 1133), at(0.786, 0.893)
    bw = height * 0.37; basket = fit(art("Basket"), w=bw); knot = pl[1] + height * 0.11 + lowered * height * 0.4
    rope(canvas, (pl[0], pl[1] - height * 0.04), (pr[0], pr[1] - height * 0.045))
    rope(canvas, pl, (pl[0], knot + 2))
    lever = fit(art("Lever"), h=height * 0.145); lh = lever.height
    rope(canvas, pr, (foot[0], foot[1] - lh * 0.70))
    canvas.alpha_composite(pole.resize((int(w), int(height)), Image.LANCZOS), (int(left), int(top)))
    canvas.alpha_composite(lever, (int(foot[0] - lever.width / 2), int(foot[1] - lh * 0.88)))
    n = len(animals); size = bw * 0.75   # one animal per basket
    for i, a in enumerate(animals):
        paste(canvas, face(a, size, True), pl[0] + (i - (n - 1) / 2) * size * 0.78, knot + basket.height * 0.36)
    paste(canvas, basket, pl[0], knot + basket.height / 2)


def dots(canvas, pts, r=7, color=(15, 95, 196, 220)):
    from PIL import ImageDraw
    d = ImageDraw.Draw(canvas)
    for x, y in pts: d.ellipse((x - r, y - r, x + r, y + r), fill=color)


def arc(a, b, lift, n):
    return [((1 - t) * a[0] + t * b[0], (1 - t) * a[1] + t * b[1] - math.sin(t * math.pi) * lift) for t in [i / (n - 1) for i in range(n)]]


def save(canvas, name):
    os.makedirs(OUT, exist_ok=True)
    canvas.save(OUT + name)
    print("wrote", OUT + name)


# 1: the baby animals are stuck, one per cage / basket: three in cages on their towers, one in the crane basket.
c = Image.new("RGBA", (W, H))
for x, top, a in zip([170, 430, 690], [560, 470, 540], ["bear baby", "Deer", "Goat baby"]):
    tower(c, x, top, 190, H)
    cage(c, x, top - 4, 200, 200, a, 165)
crane(c, 985, 110, 760, ["Otter baby"])
save(c, "story_1.png")

# 2: the red target opens the cage; once hit it turns green and the animal is free.
c = Image.new("RGBA", (W, H))
paste(c, fit(art("Target red"), w=190), 190, 300)
dots(c, arc((300, 300), (560, 380), 60, 9))
tower(c, 700, 560, 220, H); cage(c, 700, 556, 230, 230, "Deer", 190)
paste(c, fit(art("Target green"), w=190), 1010, 300)
dots(c, arc((1110, 300), (1240, 380), 40, 5), color=(31, 167, 92, 230))
tower(c, 1310, 560, 220, H); paste(c, face("Deer", 210, False), 1310, 430, -8)
save(c, "story_2.png")

# 3: pull the slingshot, bounce the ball on the pad, hit the target.
c = Image.new("RGBA", (W, H))
tower(c, 220, 520, 190, H)
paste(c, fit(art("Slingshot"), h=240), 220, 420)
ball = fit(art("Ball"), w=64)
paste(c, ball, 170, 430)
pad_y = 680
dots(c, arc((200, 410), (720, pad_y - 30), 260, 16))
paste(c, fit(art("Bounce pad"), w=360), 720, pad_y)
dots(c, arc((740, pad_y - 40), (1190, 300), 60, 11))
paste(c, fit(art("Target red"), w=200), 1250, 270)
save(c, "story_3.png")

# Outro: every baby animal is free and happy, all targets green.
c = Image.new("RGBA", (W, H))
paste(c, fit(art("Bounce pad 2"), w=780), 750, 745)
for i, a in enumerate(ANIMALS):
    x = 230 + i * 260
    y = 470 - math.sin(i / 4 * math.pi) * 150
    paste(c, face(a, 230, False), x, y, (-10, 6, 0, -6, 10)[i])
for x in (120, 1380):
    paste(c, fit(art("Target green"), w=150), x, 160)
save(c, "outro_1.png")
