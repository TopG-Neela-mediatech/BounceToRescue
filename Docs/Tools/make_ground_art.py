"""Textured ground art for Bounce To The Rescue (colours sampled from the user's Tower Bottom / Tower top art).

Writes into Assets/ImportedAssets/0GameAssets/BounceToRescue/Ground/:
  cliff_dirt.png      256x256, seamless both ways: dirt with soft strata and pebbles (the launcher / cage cliffs)
  grass_cap.png       256x72, seamless horizontally: grass lip with a scalloped bottom (4 scallops per tile)
  grass_cap_end.png   96x72: the rounded end of the lip (its left edge continues the tile)
  spring_coil.png     48x24, seamless vertically: one turn of a steel spring (tiled under the bounce pads)
  tuft.png, flower_white.png, flower_pink.png, pebble.png: field decorations
Run: python Docs/Tools/make_ground_art.py
"""
import os
import random
from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.path.join(ROOT, "Assets", "ImportedAssets", "0GameAssets", "BounceToRescue", "Ground")
SS = 4  # supersampling

DIRT = (167, 88, 47)
DIRT_DARK = (139, 70, 36)
DIRT_LIGHT = (186, 106, 60)
PEBBLE = (118, 60, 31)
PEBBLE_HI = (204, 136, 86)
GRASS = (158, 220, 56)
GRASS_TOP = (132, 198, 42)
GRASS_HI = (184, 234, 96)


def save(img, name, size):
    img = img.resize(size, Image.LANCZOS)
    os.makedirs(OUT, exist_ok=True)
    img.save(os.path.join(OUT, name))
    print("wrote", name, size)


def wrap_ellipse(d, box, fill, w, h):
    x0, y0, x1, y1 = box
    for ox in (-w, 0, w):
        for oy in (-h, 0, h):
            d.ellipse((x0 + ox, y0 + oy, x1 + ox, y1 + oy), fill=fill)


def cliff():
    n = 256 * SS
    rnd = random.Random(7)
    img = Image.new("RGBA", (n, n), DIRT + (255,))
    # soft wavy strata (wrap: draw with period n)
    layer = Image.new("RGBA", (n, n), (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    import math
    for band, col in ((0.18, DIRT_DARK), (0.52, DIRT_LIGHT), (0.80, DIRT_DARK)):
        pts_top, pts_bot = [], []
        for i in range(0, n + 1, 8):
            yy = band * n + math.sin(i / n * 2 * math.pi * 2) * 10 * SS + math.sin(i / n * 2 * math.pi * 3 + 1) * 5 * SS
            pts_top.append((i, yy))
            pts_bot.append((i, yy + 14 * SS))
        d.polygon(pts_top + pts_bot[::-1], fill=col + (150,))
    layer = layer.filter(ImageFilter.GaussianBlur(3 * SS))
    img.alpha_composite(layer)
    d = ImageDraw.Draw(img)
    # pebbles: dark body, light top-left highlight
    for _ in range(16):
        cx, cy = rnd.uniform(0, n), rnd.uniform(0, n)
        rx, ry = rnd.uniform(8, 18) * SS, rnd.uniform(6, 12) * SS
        wrap_ellipse(d, (cx - rx, cy - ry, cx + rx, cy + ry), PEBBLE + (255,), n, n)
        wrap_ellipse(d, (cx - rx * 0.6, cy - ry * 0.75, cx + rx * 0.1, cy - ry * 0.15), PEBBLE_HI + (200,), n, n)
    # tiny specks
    for _ in range(60):
        cx, cy, r = rnd.uniform(0, n), rnd.uniform(0, n), rnd.uniform(1.5, 3) * SS
        wrap_ellipse(d, (cx - r, cy - r, cx + r, cy + r), (DIRT_DARK if rnd.random() < 0.6 else DIRT_LIGHT) + (255,), n, n)
    save(img, "cliff_dirt.png", (256, 256))


def cap_shape(w, h, period, rounded_right):
    """Grass lip: top band + body with scallops along the bottom."""
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    body_bottom = h * 0.62
    d.rectangle((0, 0, w, body_bottom), fill=GRASS + (255,))
    r = period / 2
    x = -period
    while x < w + period:
        d.ellipse((x, body_bottom - r * 0.9, x + period, body_bottom + r * 0.75), fill=GRASS + (255,))
        x += period
    # top darker band and a light streak
    d.rounded_rectangle((-40 * SS, 0, w + 40 * SS, h * 0.26), radius=h * 0.13, fill=GRASS_TOP + (255,))
    d.rectangle((0, h * 0.30, w, h * 0.34), fill=GRASS_HI + (160,))
    if rounded_right:
        mask = Image.new("L", (w, h), 0)
        md = ImageDraw.Draw(mask)
        rad = h * 0.45
        md.rounded_rectangle((-rad * 2, 0, w, h), radius=rad, fill=255)
        a = img.getchannel("A")
        from PIL import ImageChops
        img.putalpha(ImageChops.multiply(a, mask))
    return img


def caps():
    h = 72 * SS
    save(cap_shape(256 * SS, h, 64 * SS, False), "grass_cap.png", (256, 72))
    save(cap_shape(96 * SS, h, 64 * SS, True), "grass_cap_end.png", (96, 72))


def spring():
    w, h = 48 * SS, 24 * SS
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    t = 9 * SS
    back, front, hi = (86, 98, 128, 255), (156, 170, 198, 255), (228, 236, 248, 255)

    def strand(a, b, col, width):
        for oy in (-h, 0, h):
            d.line((a[0], a[1] + oy, b[0], b[1] + oy), fill=col, width=width)
            for p in (a, b):
                d.ellipse((p[0] - width / 2, p[1] + oy - width / 2, p[0] + width / 2, p[1] + oy + width / 2), fill=col)

    strand((w - 6 * SS, 0), (6 * SS, h * 0.5), back, t)
    strand((6 * SS, h * 0.5), (w - 6 * SS, h), front, t)
    strand((8 * SS, h * 0.5 - 1.5 * SS), (w - 8 * SS, h - 1.5 * SS), hi, int(t * 0.3))
    save(img, "spring_coil.png", (48, 24))


def decorations():
    s = 64 * SS
    # grass tuft: three rounded blades
    img = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    col, dark = (96, 190, 66, 255), (74, 160, 50, 255)
    for cx, top, wid, c in ((s * 0.30, s * 0.38, s * 0.22, dark), (s * 0.70, s * 0.38, s * 0.22, dark), (s * 0.5, s * 0.12, s * 0.26, col)):
        d.ellipse((cx - wid / 2, top, cx + wid / 2, s * 1.25), fill=c)
    img = img.crop((0, 0, s, int(s * 0.92)))
    save(img, "tuft.png", (64, 59))

    for name, petal in (("flower_white.png", (255, 255, 255, 255)), ("flower_pink.png", (255, 156, 198, 255))):
        img = Image.new("RGBA", (s, s), (0, 0, 0, 0))
        d = ImageDraw.Draw(img)
        d.rectangle((s * 0.47, s * 0.45, s * 0.53, s), fill=(74, 160, 50, 255))
        d.ellipse((s * 0.52, s * 0.62, s * 0.78, s * 0.74), fill=(96, 190, 66, 255))
        import math
        cx, cy, r = s * 0.5, s * 0.32, s * 0.13
        for k in range(5):
            a = k / 5 * 2 * math.pi - math.pi / 2
            px, py = cx + math.cos(a) * r * 1.15, cy + math.sin(a) * r * 1.15
            d.ellipse((px - r, py - r, px + r, py + r), fill=petal)
        d.ellipse((cx - r * 0.75, cy - r * 0.75, cx + r * 0.75, cy + r * 0.75), fill=(255, 205, 50, 255))
        save(img, name, (64, 64))

    img = Image.new("RGBA", (s, s // 2), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    d.ellipse((s * 0.05, s * 0.05, s * 0.95, s * 0.48), fill=(150, 156, 170, 255))
    d.ellipse((s * 0.2, s * 0.08, s * 0.6, s * 0.22), fill=(205, 210, 220, 255))
    save(img, "pebble.png", (64, 32))


if __name__ == "__main__":
    cliff()
    caps()
    spring()
    decorations()
