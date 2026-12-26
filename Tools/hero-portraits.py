#!/usr/bin/env python3
"""Draws the hero portrait icons (Assets/Game/View/Art/Icons/p-*.png, 64 x 64) from shapes.

Each is the head and shoulders of the hero's in-game figure (PlaceholderModels.Hero.cs): the same hat, the same
signature piece, one or two accent colours; the white is tinted by the HUD. Run from the repository root:
    python3 Tools/hero-portraits.py [out-folder]
Needs Pillow and numpy.
"""
import math
import os
import sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

GRID, OVER, SIZE = 40, 16, 64
WHITE, BRASS, GREEN, RED = (255, 255, 255), (224, 179, 65), (70, 150, 92), (184, 69, 43)
SPARK, COPPER, ROPE, DARK = (140, 205, 250), (205, 125, 75), (222, 186, 98), (44, 32, 24)


class Icon:
    def __init__(self):
        n = GRID * OVER
        self.rgb = np.zeros((n, n, 3), np.float32)
        self.a = np.zeros((n, n), np.float32)

    def put(self, draw, colour=WHITE, gap=1.0):
        """Adds a shape, cutting a clear gap round it so it reads against what it overlaps."""
        n = GRID * OVER
        m = Image.new("L", (n, n), 0)
        draw(ImageDraw.Draw(m))
        mask = np.asarray(m, np.float32) / 255
        if gap > 0:
            # A square maximum filter, run on a smaller copy to keep it quick.
            small = m.resize((n // 4, n // 4), Image.BOX).filter(ImageFilter.MaxFilter(2 * max(1, round(gap * OVER / 4)) + 1))
            wide = np.asarray(small.resize((n, n), Image.BILINEAR), np.float32) / 255
            self.a *= 1 - wide
        self.a = np.maximum(self.a, mask)
        self.rgb[mask > 0.5] = colour

    def poly(self, pts, colour=WHITE, gap=1.0):
        self.put(lambda d: d.polygon([(x * OVER, y * OVER) for x, y in pts], fill=255), colour, gap)

    def oval(self, x, y, rx, ry, colour=WHITE, gap=1.0):
        self.put(lambda d: d.ellipse([(x - rx) * OVER, (y - ry) * OVER, (x + rx) * OVER, (y + ry) * OVER], fill=255), colour, gap)

    def ring(self, x, y, rx, ry, w, colour=WHITE, gap=0.8):
        def go(d):
            d.ellipse([(x - rx) * OVER, (y - ry) * OVER, (x + rx) * OVER, (y + ry) * OVER], outline=255, width=int(w * OVER))
        self.put(go, colour, gap)

    def line(self, pts, w, colour=WHITE, gap=0.8):
        def go(d):
            d.line([(x * OVER, y * OVER) for x, y in pts], fill=255, width=int(w * OVER), joint="curve")
            for x, y in (pts[0], pts[-1]):
                d.ellipse([(x - w / 2) * OVER, (y - w / 2) * OVER, (x + w / 2) * OVER, (y + w / 2) * OVER], fill=255)
        self.put(go, colour, gap)

    def star(self, x, y, r, colour=BRASS, gap=0.8):
        self.poly([(x + math.sin(i * math.pi / 5) * (r if i % 2 == 0 else r * 0.45), y - math.cos(i * math.pi / 5) * (r if i % 2 == 0 else r * 0.45)) for i in range(10)], colour, gap)

    def shoulders(self, wide=13, top=32):
        self.poly([(20 + wide * math.sin(a) * (1 if abs(math.sin(a)) < 1 else 1), 41 - (41 - top) * math.cos(a)) for a in np.linspace(-math.pi / 2, math.pi / 2, 40)])

    def brim(self, y, half, curl, thick, sag=0.0, gap=1.0):
        """A hat brim from the front: its ends lifted by curl."""
        xs = np.linspace(-1, 1, 40)
        top = [(20 + half * x, y - curl * x * x * abs(x) + sag) for x in xs]
        low = [(20 + half * x, y - curl * x * x * abs(x) + sag + thick * math.sqrt(max(0.0, 1 - x * x)) + 0.35) for x in reversed(xs)]
        self.poly(top + low, WHITE, gap)

    def save(self, path):
        a = Image.fromarray((self.a * 255).astype(np.uint8))
        pre = Image.fromarray((self.rgb * self.a[..., None]).astype(np.uint8))
        a = np.asarray(a.resize((SIZE, SIZE), Image.BOX), np.float32)
        pre = np.asarray(pre.resize((SIZE, SIZE), Image.BOX), np.float32)
        rgb = np.where(a[..., None] > 0, pre / np.maximum(a[..., None], 1) * 255, 255)
        Image.fromarray(np.dstack([rgb.clip(0, 255), a]).astype(np.uint8), "RGBA").save(path)


def marshal():
    # The tall pinched hat, its brim dipped in front, the cape and the star.
    i = Icon(); i.shoulders(16, 30); i.oval(20, 25, 6, 6.5)
    i.poly([(14, 28), (20, 26.6), (26, 28), (25, 30.5), (20, 28.6), (15, 30.5)], DARK, 0)
    i.poly([(13.5, 17), (15.5, 4), (18, 2), (20, 3.6), (22, 2), (24.5, 4), (26.5, 17)])
    i.poly([(13.8, 15), (26.2, 15), (26.5, 17.6), (13.5, 17.6)], BRASS, 0)
    i.brim(17.5, 14, 2.5, 3.2); i.star(28.5, 35, 4.4)
    return i


def preacher():
    # The plate of a hat, the lantern staff beside it, the stole.
    i = Icon(); i.shoulders(12, 32); i.oval(19.5, 25, 5.8, 6.5)
    i.poly([(13.5, 33), (16.5, 32), (17.5, 41), (14.5, 41)], BRASS, 0.5); i.poly([(22.5, 32), (25.5, 33), (24.5, 41), (21.5, 41)], BRASS, 0.5)
    i.poly([(13, 11.5), (26, 11.5), (26.5, 17), (12.5, 17)])
    i.oval(18.5, 17.6, 17.5, 2.5)
    i.line([(35, 41), (35, 12)], 1.6); i.ring(35, 8, 4.6, 4.6, 1.3, BRASS)
    i.oval(35, 8, 2, 2.3, (255, 214, 110), 0.4)
    return i


def tinkerer():
    # The bowler, the goggles, the coil tower behind, the curled moustache.
    i = Icon(); i.shoulders(14, 32)
    i.line([(33, 34), (33, 8)], 1.6, COPPER); i.oval(33, 19.5, 3, 1.1, COPPER, 0.5); i.oval(33, 14.5, 4.2, 1.2, COPPER, 0.5); i.oval(33, 9.5, 5.6, 1.4, COPPER, 0.5)
    i.oval(33, 4.4, 3, 3, SPARK, 0.6)
    i.oval(17, 25, 7, 6.5)
    i.poly([(17 + 7.5 * math.cos(t), 16 - 9 * math.sin(t)) for t in np.linspace(0, math.pi, 30)])
    i.poly([(6.5, 15.2), (27.5, 15.2), (27, 17.8), (7, 17.8)])
    for x in (13.6, 20.4):
        i.oval(x, 23, 3.3, 3.3, DARK, 0); i.oval(x, 23, 2.2, 2.2, SPARK, 0)
    i.line([(17, 28.4), (13, 29.6), (9.5, 27.6)], 1.5, COPPER, 0.5); i.line([(17, 28.4), (21, 29.6), (24.5, 27.6)], 1.5, COPPER, 0.5)
    return i


def prospector():
    # The bare dome and its lamp, the great beard, the pickaxe over the shoulder.
    i = Icon(); i.shoulders(17, 31)
    i.line([(35, 41), (33, 12)], 1.8, COPPER); i.line([(25, 14.5), (29, 10.8), (33, 10), (36.5, 11), (39, 14)], 2.4)
    i.oval(18, 23, 6.4, 6)
    i.poly([(10.5, 23), (14, 26.5), (18, 25.5), (22, 26.5), (25.5, 23), (25.5, 29), (22, 35), (18, 39), (14, 35), (10.5, 29)])
    i.poly([(18 + 8.8 * math.cos(t), 18 - 12 * math.sin(t)) for t in np.linspace(0, math.pi, 30)] + [(8, 18), (8, 19.6), (28, 19.6), (28, 18)])
    i.oval(18, 12.5, 3.2, 3.2, DARK, 0); i.oval(18, 12.5, 2.3, 2.3, (255, 206, 84), 0)
    return i


def outlaw():
    # The low hat with its plumes, the mask, the blanket's corner.
    i = Icon(); i.poly([(20, 41), (3, 41), (13, 32), (27, 32), (37, 41)])
    i.poly([(9, 36.4), (31, 36.4), (33.4, 38.4), (6.6, 38.4)], RED, 0)
    i.poly([(24, 15), (30, 5), (37, 2), (39.5, 4.5), (36, 9.5), (28, 15.5)]); i.poly([(26, 15), (33, 10.5), (39, 10.5), (36, 14.5), (28, 16.5)])
    i.oval(19, 24, 6, 6.5); i.poly([(12.2, 24), (25.8, 24), (24, 29.5), (19, 34), (14, 29.5)], RED, 0.5)
    i.poly([(12, 16), (13.4, 10.5), (19, 11.6), (24.6, 10.5), (26, 16)]); i.brim(16.5, 15.5, 2.2, 2.4)
    return i


def wrangler():
    # The hat rolled up at both sides, the loop overhead, the rope across the body.
    i = Icon(); i.shoulders(15, 32); i.line([(9, 34), (17, 36), (27, 41)], 2.6, ROPE)
    i.oval(20, 27, 6, 6.2); i.line([(20, 29), (15.5, 30.4)], 1.5, DARK, 0); i.line([(20, 29), (24.5, 30.4)], 1.5, DARK, 0)
    i.ring(20, 5.6, 17.5, 4.6, 1.6, ROPE)
    i.poly([(13.6, 20.5), (14, 11.5), (17.5, 9.8), (20, 12), (22.5, 9.8), (26, 11.5), (26.4, 20.5)])
    i.line([(20 + 16.5 * math.sin(t), 14 + 7.4 * math.cos(t)) for t in np.linspace(-1.75, 1.75, 40)], 2.9)
    return i


def sapper():
    # The skullcap, goggles and flaps, the collar, the keg on the shoulder with its fuse lit.
    i = Icon(); i.shoulders(15, 33); i.oval(24.5, 25, 6.3, 6.5)
    i.poly([(16.5, 20), (19, 20), (19, 30), (16.8, 29)]); i.poly([(32.5, 20), (30, 20), (30, 30), (32.2, 29)])
    i.poly([(24.5 + 8 * math.cos(t), 20 - 10 * math.sin(t)) for t in np.linspace(0, math.pi, 30)])
    for x in (21, 28):
        i.oval(x, 17.5, 3.2, 3, DARK, 0); i.oval(x, 17.5, 2.1, 1.9, BRASS, 0)
    i.line([(17, 33.4), (24.5, 34.6), (32, 33.4)], 3.2)
    i.oval(8.5, 22, 8, 8.6); i.ring(8.5, 22, 6.2, 6.8, 1, DARK, 0); i.line([(8.5, 21), (11, 12), (9, 8)], 1.2, RED, 0.3)
    i.star(9, 6, 3.6, (255, 206, 84), 0.5); i.oval(8.5, 22, 1.4, 1.4, DARK, 0)
    return i


def sawbones():
    # The crooked stovepipe and its mirror, spectacles, the pointed beard, the green cross.
    i = Icon(); i.shoulders(12.5, 32.5); i.oval(20, 25, 5.8, 6.3)
    i.poly([(16.6, 29), (23.4, 29), (20, 36)], WHITE, 0.7)
    for x in (17.4, 22.6):
        i.ring(x, 24.4, 2.4, 2.4, 0.9, DARK, 0)
    i.poly([(14.6, 18), (11, 1.2), (24, 0.6), (25.8, 17.4)]); i.poly([(14.1, 13.8), (25.4, 13.2), (25.8, 17.4), (14.6, 18)], GREEN, 0)
    i.oval(20, 18.6, 10, 1.7, WHITE, 0.8); i.oval(20, 14.6, 2.7, 2.7, WHITE, 0.6)
    i.poly([(29, 31.5), (32, 31.5), (32, 34), (34.5, 34), (34.5, 37), (32, 37), (32, 39.5), (29, 39.5), (29, 37), (26.5, 37), (26.5, 34), (29, 34)], GREEN, 0.8)
    return i


def drifter():
    # The Haunted Wizard: the tall hat bent at the top, pointed ears, the green eye over the hand, a feeler behind.
    i = Icon(); i.shoulders(14, 32)
    i.line([(5, 40), (2.6, 30), (5.5, 21), (9.5, 19)], 2.4, (150, 110, 190))
    i.poly([(10.5, 24), (4.6, 20.4), (11, 27.6)], WHITE, 0.4); i.poly([(25.5, 24), (31.4, 20.4), (25, 27.6)], WHITE, 0.4)
    i.oval(18, 26, 5.8, 6.4)
    i.poly([(11, 18.5), (14.6, 7.5), (13, 3.4), (6, 2.6), (15.5, 0.6), (20.5, 4), (25, 18.5)]); i.poly([(11.8, 15.6), (24.2, 15.6), (25, 18.6), (11, 18.6)], (91, 123, 208), 0)
    i.brim(18.4, 15, -1.6, 2.4)
    i.oval(34, 30, 5.2, 5.2, (120, 230, 130), 0.9); i.oval(34, 30, 1.3, 3.8, DARK, 0)
    return i


def singer():
    # The Bard: the wide hat pulled down on one side, its long feather, white hair, the lute's neck.
    i = Icon(); i.shoulders(13, 32.5)
    i.line([(27, 41), (36, 19)], 2.2, COPPER); i.line([(34, 19.6), (38.6, 21.4)], 1.2, COPPER, 0.2); i.line([(35, 16.6), (39, 18.2)], 1.2, COPPER, 0.2)
    i.poly([(9.4, 18), (26.6, 18), (28, 33), (23, 31), (18, 34), (13, 31), (8, 33)]); i.oval(18, 25, 5.4, 6.4, WHITE, 1.0)
    i.line([(23, 10), (30, 3.4), (37.6, 5)], 3.4, (236, 176, 70), 0.7)
    i.poly([(2, 21.4), (6, 13), (14, 8), (22, 7.4), (27, 11), (33.6, 14.6), (26, 17.6), (14, 19.4)])
    i.line([(8.6, 16.6), (26, 12.6)], 1.8, (176, 122, 200), 0)
    return i


def riverpirate():
    # The three-cornered hat with its badge, the eye patch, the cutlass up.
    i = Icon(); i.shoulders(14, 32); i.oval(18, 25, 6, 6.6)
    i.line([(35, 38), (35.5, 22), (32, 8)], 2.4, (206, 214, 222)); i.line([(31, 33), (39, 32)], 2, BRASS, 0.4)
    i.poly([(2.5, 13), (10, 15), (18, 3), (26, 15), (33.5, 13), (28, 20.5), (18, 18.5), (8, 20.5)])
    i.oval(18, 12.5, 2.5, 2.5, BRASS, 0.3)
    i.oval(21, 23.6, 2.3, 2.1, DARK, 0); i.line([(12, 20.8), (24, 25)], 0.9, DARK, 0)
    return i


def peacekeeper():
    # The flat campaign hat, the iron collar, the star on the great shield.
    i = Icon(); i.shoulders(17, 31); i.oval(22, 24, 6, 6.4)
    i.poly([(14, 31.5), (30, 31.5), (31.5, 35.5), (12.5, 35.5)], (185, 196, 207), 0.5)
    i.poly([(15.5, 16), (17, 8), (22, 4.5), (27, 8), (28.5, 16)]); i.oval(22, 16.8, 15.5, 2.4)
    i.poly([(1.5, 19), (16, 19), (16, 35), (8.8, 41), (1.5, 35)], (185, 196, 207), 1.0); i.star(8.8, 27.6, 5)
    return i


def wantedman():
    # Bare-headed, long hair under a headband, a stubbled jaw, two barrels over the shoulder.
    i = Icon(); i.shoulders(16, 31)
    i.line([(29, 38), (36, 6)], 2.2, (150, 160, 170)); i.line([(32, 38.6), (39, 7)], 2.2, (150, 160, 170), 0.3)
    i.poly([(9.5, 34), (10.5, 14), (18.5, 7.5), (26.5, 14), (27.5, 34), (23, 31), (18.5, 33), (14, 31)])
    i.oval(18.5, 21.5, 5.8, 7.2, WHITE, 1.0)
    i.poly([(11, 14.5), (26, 14.5), (26.4, 18), (10.6, 18)], RED, 0.4); i.line([(11, 16.5), (5, 22), (6, 28)], 1.8, RED, 0.4)
    i.poly([(13.6, 25), (23.4, 25), (21.4, 29), (18.5, 30), (15.6, 29)], DARK, 0)
    return i


def smith():
    # The Coffee Smith: goggles up on a cap, the great moustache, the boiler's pipe steaming, the hammer.
    i = Icon(); i.shoulders(16, 32)
    i.line([(6, 40), (6, 12)], 3, COPPER); i.line([(3, 11), (9, 11)], 1.8, COPPER, 0.2)
    i.line([(6, 7.6), (4.4, 5.4), (7, 3.4), (5.6, 1.4)], 1.3, WHITE, 0.4)
    i.line([(34, 41), (34, 14)], 1.8, ROPE); i.poly([(28.4, 5), (39.4, 5), (39.4, 14.6), (28.4, 14.6)], (175, 184, 194), 0.8)
    i.oval(19, 24, 6.8, 6.6)
    i.poly([(19 + 8.2 * math.cos(t), 19 - 9 * math.sin(t)) for t in np.linspace(0, math.pi, 30)], WHITE, 0.8)
    for x in (15.6, 22.4):
        i.oval(x, 16, 3.1, 3.1, DARK, 0); i.oval(x, 16, 2, 2, BRASS, 0)
    i.line([(19, 27.4), (13.4, 30), (8.8, 27.4)], 3, COPPER, 0.5); i.line([(19, 27.4), (24.6, 30), (29.2, 27.4)], 3, COPPER, 0.5)
    return i


def oathkeeper():
    # The Oathkeeper: the winged helmet with its nose guard, the braided beard, the sword up.
    i = Icon(); i.shoulders(17, 32)
    i.line([(35.6, 26), (35.6, 6)], 3, WHITE); i.poly([(34.1, 6.4), (35.6, 2.4), (37.1, 6.4)], WHITE, 0); i.line([(31.4, 27), (39.4, 27)], 2, BRASS, 0.4); i.line([(35.6, 28.6), (35.6, 34)], 1.8, ROPE, 0.2)
    i.poly([(10, 19), (2.4, 5), (8.6, 7), (13, 13)]); i.poly([(27, 19), (31.6, 5), (27.6, 7), (24, 13)])
    i.oval(18.5, 24, 6.4, 6)
    i.poly([(11, 24.6), (15, 27.4), (18.5, 26.4), (22, 27.4), (26, 24.6), (25, 32), (22.6, 39.5), (19.4, 33), (17.6, 33), (14.4, 39.5), (12, 32)], COPPER, 0.6)
    i.poly([(18.5 + 8.4 * math.cos(t), 20 - 11 * math.sin(t)) for t in np.linspace(0, math.pi, 30)])
    i.poly([(10, 17.6), (27, 17.6), (27, 20.2), (10, 20.2)], BRASS, 0); i.poly([(17.4, 20), (19.6, 20), (19.2, 26), (17.8, 26)], BRASS, 0.2)
    return i


if __name__ == "__main__":
    out = sys.argv[1] if len(sys.argv) > 1 else "Assets/Game/View/Art/Icons"
    for fn in (marshal, preacher, tinkerer, prospector, outlaw, wrangler, sapper, sawbones,
               drifter, singer, riverpirate, peacekeeper, wantedman, smith, oathkeeper):
        fn().save(os.path.join(out, "p-%s.png" % fn.__name__))
