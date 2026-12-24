#!/usr/bin/env python3
"""Draws the signs of the two great monsters (Assets/Game/View/Art/Icons/i-flyer, i-redghost .png, 64 x 64).

White on clear like the other HUD signs; the HUD tints them. They must read at 16 pixels on the minimap, so each is
one bold outline: the Tombstone Flyer from above (long jaw, bat wings cut into points, long tail), the Red Ghost from
the side (hump, long neck, the dead rider behind the hump). Drawn big and scaled down. Run from the repository root:
    python3 Tools/monster-icons.py [out-folder]
Needs Pillow.
"""
import os
import sys
from PIL import Image, ImageDraw

BIG, SIZE = 512, 64


def curve(*pts):
    """A smooth line through these points (Catmull-Rom); a point given twice stays a corner."""
    out = []
    for i in range(len(pts) - 1):
        p0, p1, p2, p3 = pts[max(0, i - 1)], pts[i], pts[i + 1], pts[min(len(pts) - 1, i + 2)]
        for k in range(12):
            t = k / 12
            out.append(tuple(0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3) for a, b, c, d in zip(p0, p1, p2, p3)))
    return out + [pts[-1]]


def flyer(d):
    right = (curve((256, 4), (268, 60), (284, 104), (274, 150), (292, 184), (346, 172), (394, 126))
             + [(404, 84), (424, 124)] + curve((424, 124), (478, 176), (508, 262))
             + curve((508, 262), (468, 236), (432, 246)) + curve((436, 344), (402, 290), (366, 286))
             + curve((346, 376), (324, 318), (292, 312)) + curve((292, 312), (276, 376), (256, 510)))
    d.polygon(right + [(512 - x, y) for x, y in reversed(right)], fill=255)


def redghost(d):
    d.polygon(curve((52, 262), (74, 222), (128, 212), (176, 196), (206, 132), (240, 104), (272, 140), (292, 204), (326, 226), (362, 210), (384, 150), (388, 92), (402, 60))
              + [(406, 34), (428, 56)] + curve((428, 56), (462, 66), (502, 96), (498, 122), (458, 124), (432, 120), (430, 178), (412, 248), (376, 300))
              + [(384, 392), (392, 500), (346, 500), (340, 396), (322, 312)] + curve((322, 312), (240, 300), (170, 306))
              + [(156, 384), (172, 500), (126, 500), (106, 390), (84, 320)] + curve((84, 320), (58, 296), (52, 262)), fill=255)
    d.line([(58, 246), (28, 296), (30, 352)], fill=255, width=22, joint="curve")
    # The rider: a dark gap parts him from the camel; body, head and a wide hat, fallen back.
    d.polygon([(76, 252), (188, 210), (186, 110), (96, 104)], fill=0)
    d.polygon(curve((86, 226), (96, 160), (124, 126), (156, 150), (164, 206)), fill=255)
    d.ellipse([92, 66, 146, 124], fill=255)
    d.line([(58, 84), (168, 62)], fill=255, width=22)
    d.polygon([(82, 74), (90, 26), (132, 18), (142, 62)], fill=255)


def main():
    out = sys.argv[1] if len(sys.argv) > 1 else "Assets/Game/View/Art/Icons"
    for name, draw in (("i-flyer", flyer), ("i-redghost", redghost)):
        shape = Image.new("L", (BIG, BIG), 0)
        draw(ImageDraw.Draw(shape))
        img = Image.new("RGBA", (SIZE, SIZE), (255, 255, 255, 0))
        img.putalpha(shape.resize((SIZE, SIZE), Image.LANCZOS))
        img.save(os.path.join(out, name + ".png"))


if __name__ == "__main__":
    main()
