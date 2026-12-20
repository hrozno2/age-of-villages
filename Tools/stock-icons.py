#!/usr/bin/env python3
"""Draws the four stock icons (Assets/Game/View/Art/Icons/i-gold, i-wood, i-food, i-people .png, 128 x 128, in colour).

Owner: "lets redo the resource icons so theyre clearer both in resources and in store items where you buy things."
Each has its own outline and colour so it reads at 16 to 20 px: gold a stack of coins with one standing in front,
wood two crossed logs with their end grain, food a tied wheat sheaf with green leaves, people a hat over a bust.
Painted: a light from the upper left, a worn grain, and a dark rim round the whole shape so it holds on wood and on
the map. The HUD shows them untinted (white tint). Drawn at 512 and scaled down. Run from the repository root:
    python3 Tools/stock-icons.py [out-folder]
Needs Pillow and numpy.
"""
import math
import os
import sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

BIG, SIZE = 512, 128
INK = (30, 18, 10, 255)
rng = np.random.default_rng(7)


def layer():
    return Image.new("RGBA", (BIG, BIG), (0, 0, 0, 0))


def over(base, top):
    base.alpha_composite(top)
    return base


def shade(img, strength=0.22, grain=0.055):
    """Light from the upper left and a worn, blotchy grain over the painted colours (alpha kept)."""
    a = np.asarray(img).astype(np.float32)
    h, w = a.shape[:2]
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    light = 1.0 + strength * (1.0 - (xx + yy) / (w + h) * 2.0)
    coarse = rng.normal(0, 1, (h // 16, w // 16)).astype(np.float32)
    coarse = np.asarray(Image.fromarray(coarse).resize((w, h), Image.BICUBIC))
    fine = rng.normal(0, 1, (h, w)).astype(np.float32)
    n = 1.0 + grain * (0.7 * coarse + 0.3 * fine)
    a[..., :3] = np.clip(a[..., :3] * (light * n)[..., None], 0, 255)
    return Image.fromarray(a.astype(np.uint8), "RGBA")


def outline(img, width=26):
    """The dark rim round the whole silhouette, under the painting."""
    alpha = img.split()[3]
    grown = alpha.filter(ImageFilter.MaxFilter(width | 1)).filter(ImageFilter.GaussianBlur(2))
    rim = Image.new("RGBA", img.size, INK)
    rim.putalpha(grown)
    return over(rim, img)


def fit(img, room=468):
    """Crops to the drawing and scales it to fill the square, so every icon has the same weight."""
    box = img.getbbox()
    img = img.crop(box)
    k = room / max(img.size)
    img = img.resize((max(1, int(img.size[0] * k)), max(1, int(img.size[1] * k))), Image.LANCZOS)
    out = layer()
    out.alpha_composite(img, ((BIG - img.size[0]) // 2, (BIG - img.size[1]) // 2))
    return out


def finish(img, path):
    img = outline(shade(fit(img)))
    img = img.resize((SIZE, SIZE), Image.LANCZOS)
    img.save(path)


# ---------------- Gold: a stack of coins and one standing in front ----------------

def coin_side(d, cx, top, rx, ry, thick):
    d.rectangle([cx - rx, top, cx + rx, top + thick], fill=(196, 132, 28, 255))
    d.ellipse([cx - rx, top + thick - ry, cx + rx, top + thick + ry], fill=(170, 108, 20, 255), outline=INK, width=8)
    d.rectangle([cx - rx + 4, top, cx + rx - 4, top + thick], fill=(196, 132, 28, 255))
    for k in range(-rx + 30, rx - 10, 34):  # milled edge
        d.line([cx + k, top + 6, cx + k, top + thick - 2], fill=(150, 92, 16, 255), width=6)
    d.line([cx - rx, top, cx - rx, top + thick], fill=INK, width=8)
    d.line([cx + rx, top, cx + rx, top + thick], fill=INK, width=8)
    d.ellipse([cx - rx, top - ry, cx + rx, top + ry], fill=(246, 200, 74, 255), outline=INK, width=8)
    d.ellipse([cx - rx + 26, top - ry + 10, cx + rx - 26, top + ry - 10], outline=(214, 156, 40, 255), width=7)


def gold(path):
    img = layer()
    d = ImageDraw.Draw(img)
    cx, rx, ry, thick = 200, 150, 52, 46
    for i in range(4):  # bottom coin first
        coin_side(d, cx, 400 - i * 58, rx, ry, thick)
    # The front coin, standing: a full face with a raised rim and a star.
    f = layer()
    fd = ImageDraw.Draw(f)
    fx, fy, r = 350, 330, 140
    fd.ellipse([fx - r - 18, fy - r, fx + r - 18, fy + r], fill=(176, 112, 20, 255), outline=INK, width=10)
    fd.ellipse([fx - r, fy - r, fx + r, fy + r], fill=(250, 206, 78, 255), outline=INK, width=10)
    fd.ellipse([fx - r + 26, fy - r + 26, fx + r - 26, fy + r - 26], outline=(206, 146, 34, 255), width=12)
    pts = []
    for k in range(10):
        ang = -math.pi / 2 + k * math.pi / 5
        rr = 70 if k % 2 == 0 else 30
        pts.append((fx + rr * math.cos(ang), fy + rr * math.sin(ang)))
    fd.polygon(pts, fill=(214, 150, 34, 255))
    fd.arc([fx - r + 14, fy - r + 14, fx + r - 14, fy + r - 14], 200, 290, fill=(255, 244, 180, 255), width=12)
    over(img, f)
    finish(img, path)


# ---------------- Wood: two crossed logs showing their end grain ----------------

def log(length=430, thick=132, angle=0):
    L = layer()
    d = ImageDraw.Draw(L)
    x0, y0 = (BIG - length) // 2, (BIG - thick) // 2
    d.rounded_rectangle([x0, y0, x0 + length, y0 + thick], radius=thick // 2, fill=(158, 100, 54, 255), outline=INK, width=12)
    for k, yy in enumerate(range(y0 + 22, y0 + thick - 14, 24)):  # bark furrows
        d.line([x0 + 40 + (k % 2) * 30, yy, x0 + length - 90 - (k % 3) * 20, yy], fill=(108, 66, 34, 255), width=8)
    d.line([x0 + 50, y0 + 18, x0 + length - 120, y0 + 18], fill=(198, 140, 84, 255), width=10)  # lit top edge
    ex = x0 + length - 66
    d.ellipse([ex - 60, y0 - 4, ex + 60, y0 + thick + 4], fill=(238, 196, 128, 255), outline=INK, width=10)
    cy = y0 + thick // 2
    for rr in (40, 22):
        d.ellipse([ex - rr, cy - rr * 1.15, ex + rr, cy + rr * 1.15], outline=(158, 102, 50, 255), width=6)
    d.line([ex, cy, ex + 40, cy - 30], fill=(130, 80, 40, 255), width=6)  # a check crack
    return L.rotate(angle, resample=Image.BICUBIC, center=(BIG / 2, BIG / 2))


def wood(path):
    img = layer()
    over(img, log(angle=-32))  # back log, ends at the lower right
    front = log(angle=212)     # front log, end at the lower left
    over(img, front)
    finish(img, path)


# ---------------- Food: a wheat sheaf tied with a band ----------------

def ear(d, x, y, ang, scale=1.0):
    """One ear of wheat: kernels in two columns up a stalk at angle ang (degrees from straight up)."""
    a = math.radians(ang)
    ux, uy = math.sin(a), -math.cos(a)
    px, py = -uy, ux
    for k in range(5):
        t = 18 + k * 26 * scale
        for side in (-1, 1):
            cx = x + ux * t + px * side * 15 * scale
            cy = y + uy * t + py * side * 15 * scale
            r1, r2 = 19 * scale, 28 * scale
            d.ellipse([cx - r1, cy - r2 * 0.8, cx + r1, cy + r2 * 0.8], fill=(232, 182, 64, 255), outline=INK, width=6)
    tx, ty = x + ux * (18 + 5 * 26 * scale), y + uy * (18 + 5 * 26 * scale)
    d.ellipse([tx - 14 * scale, ty - 20 * scale, tx + 14 * scale, ty + 20 * scale], fill=(240, 196, 80, 255), outline=INK, width=6)
    for side in (-1, 1):  # awns
        d.line([tx, ty, tx + ux * 50 * scale + px * side * 20, ty + uy * 50 * scale + py * side * 20], fill=INK, width=5)


def food(path):
    img = layer()
    d = ImageDraw.Draw(img)
    waist = (256, 330)
    # Stalks: from a spread foot, through the waist, fanning to the ears.
    tops = [(-36, 150, 190), (-16, 206, 160), (0, 256, 150), (16, 306, 160), (36, 362, 190)]
    for k, (ang, tx, ty) in enumerate(tops):
        fx = 256 + (k - 2) * 44
        d.line([fx, 480, waist[0] + (k - 2) * 8, waist[1], tx, ty + 30], fill=INK, width=30, joint="curve")
        d.line([fx, 480, waist[0] + (k - 2) * 8, waist[1], tx, ty + 30], fill=(222, 178, 80, 255), width=18, joint="curve")
    # Leaves: two green blades out of the waist.
    d.polygon([(250, 340), (120, 250), (96, 196), (160, 240), (262, 318)], fill=(104, 140, 52, 255), outline=INK, width=8)
    d.polygon([(262, 340), (390, 262), (424, 214), (356, 246), (250, 318)], fill=(88, 124, 44, 255), outline=INK, width=8)
    for ang, tx, ty in tops:
        ear(d, tx, ty + 30, ang * 0.6, 0.85)
    # The band round the waist.
    d.rounded_rectangle([186, 310, 326, 366], radius=14, fill=(150, 58, 30, 255), outline=INK, width=9)
    d.line([206, 326, 306, 326], fill=(196, 98, 58, 255), width=6)
    finish(img, path)


# ---------------- People: a hat over a head and shoulders ----------------

def people(path):
    img = layer()
    d = ImageDraw.Draw(img)
    # Shoulders and chest.
    d.rounded_rectangle([86, 330, 426, 498], radius=110, fill=(92, 124, 150, 255), outline=INK, width=12)
    d.polygon([(206, 336), (256, 420), (306, 336)], fill=(170, 64, 40, 255), outline=INK, width=8)  # bandana
    # Head.
    d.ellipse([168, 160, 344, 356], fill=(218, 164, 120, 255), outline=INK, width=12)
    # The hat: a wide curled brim and a dented crown.
    d.ellipse([64, 166, 448, 250], fill=(110, 72, 42, 255), outline=INK, width=12)
    d.polygon([(166, 206), (180, 76), (230, 98), (256, 82), (282, 98), (332, 76), (346, 206)], fill=(132, 88, 52, 255), outline=INK, width=12)
    d.rectangle([168, 168, 344, 200], fill=(46, 30, 18, 255))
    d.line([196, 104, 226, 118], fill=(170, 120, 76, 255), width=8)  # crown highlight
    d.arc([84, 176, 428, 244], 160, 210, fill=(160, 112, 70, 255), width=8)
    finish(img, path)


def main():
    out = sys.argv[1] if len(sys.argv) > 1 else "Assets/Game/View/Art/Icons"
    os.makedirs(out, exist_ok=True)
    gold(os.path.join(out, "i-gold.png"))
    wood(os.path.join(out, "i-wood.png"))
    food(os.path.join(out, "i-food.png"))
    people(os.path.join(out, "i-people.png"))


if __name__ == "__main__":
    main()
