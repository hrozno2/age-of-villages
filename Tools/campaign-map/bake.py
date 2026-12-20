#!/usr/bin/env python3
"""Bakes the campaign's geography once: reads the coastline off the old map picture and writes the compact outline file
the 3D war table is built from (Assets/Game/View/Campaign/Table/Resources/campaign-land.bytes). No picture of the map
is shipped or shown; run this again only when territories move or the coast changes.

  python3 Tools/campaign-map/bake.py <map picture> [preview.png]

File: "AVL1", u16 width, u16 height, u8 territories, then a site (u16 x, u16 y) each, then the region raster and the
country raster (a quarter the size each way), both row by row from the top as runs of (u8 value, u8 length).
Regions: a territory's index, 254 wild land, 255 sea. Countries: the index in BIOMES."""
import json, struct, sys
import numpy as np
from PIL import Image
from collections import deque

W, H = 1024, 724
SEA, WILD = 255, 254
ROOT = 'Assets/Game/'
BIOMES = ['birch', 'darkforest', 'badlands', 'swamp', 'craters', 'snowforest', 'icemountains', 'tundra', 'reddesert',
          'greyrock', 'ruins', 'autumn', 'snow', 'redwood', 'volcano', 'ice', 'redpeaks']
SEEDS = {
 'birch': [(95,130),(110,150),(155,115),(170,140),(215,122),(285,160),(305,145),(80,155),(90,108),(122,132)],
 'darkforest': [(120,172),(180,172),(230,175),(200,210),(215,235),(440,300),(435,325),(510,290),(555,254),(478,163),(630,305),(400,393),(375,388),(345,385),(530,320)],
 'badlands': [(80,192),(140,210),(150,245),(185,240),(205,262),(60,208),(130,235)],
 'swamp': [(35,225),(18,225),(45,248)],
 'craters': [(270,275),(320,250),(310,300),(350,310),(390,297)],
 'snowforest': [(460,355),(560,350),(545,335),(670,345),(700,350),(645,325),(210,350),(170,380),(245,360),(95,400),(130,335),(480,405),(495,412),(900,230),(940,200),(890,340),(840,330),(930,270),(830,365),(760,378),(728,335),(785,390)],
 'tundra': [(150,418),(70,405),(268,430),(300,490),(440,440),(465,445),(345,396),(575,430),(600,440),(610,490),(670,490),(710,493),(760,500),(340,470)],
 'icemountains': [(310,450),(250,490),(205,530),(180,520),(345,432)],
 'redpeaks': [(400,418),(425,420)],
 'snow': [(160,570),(225,568),(150,530),(285,515),(480,462),(610,527),(640,550),(722,517),(765,532),(590,542),(122,495)],
 'autumn': [(640,265),(655,250),(700,205),(738,240),(780,195),(718,250),(788,215)],
 'reddesert': [(740,290),(790,300),(850,240),(870,270),(770,300),(830,305),(810,235)],
 'greyrock': [(818,268),(800,278)],
 'ruins': [(762,340),(745,360),(785,348)],
}
CABALS = {'cabals_woods': 'darkforest', 'cabals_autumn': 'autumn', 'cabals_redwood': 'redwood', 'cabals_snow': 'snow', 'volcano': 'volcano'}

# Where the crowded marks stand for dividing the land (the rules only need the links), and second seats across water.
MARKS = {'t19': [(945, 262)], 't32': [(955, 452)], 't31': [(966, 512)], 't30': [(978, 572)], 't29': [(902, 508)], 't28': [(893, 575)],
         't20': [(72, 414), (138, 405)], 't18': [(911, 205)], 't17': [(862, 322)]}
# Land the old picture painted in the sea's own colour (Boria, on the east coast).
EXTRA_LAND = [[(905, 235), (940, 232), (958, 250), (975, 262), (955, 278), (938, 290), (926, 310), (912, 334), (903, 325), (900, 280)]]

# Scraps of lettering off the coast that are wide enough to pass for islets (x0, y0, x1, y1).
ERASE = [(0, 180, 19, 206), (221, 203, 275, 230), (957, 196, 968, 224), (972, 277, 992, 299)]


def noise(shape, cell, seed):
    h, w = shape
    rng = np.random.default_rng(seed)
    g = rng.random((h // cell + 3, w // cell + 3))
    y, x = np.mgrid[0:h, 0:w] / cell
    i, j = y.astype(int), x.astype(int)
    fy, fx = y - i, x - j
    fy, fx = fy * fy * (3 - 2 * fy), fx * fx * (3 - 2 * fx)
    return (g[i, j] * (1 - fx) + g[i, j + 1] * fx) * (1 - fy) + (g[i + 1, j] * (1 - fx) + g[i + 1, j + 1] * fx) * fy - 0.5


def shift(a, dy, dx, fill):
    r = np.full_like(a, fill)
    ys, yd = (slice(0, a.shape[0] - dy), slice(dy, None)) if dy >= 0 else (slice(-dy, None), slice(0, dy))
    xs, xd = (slice(0, a.shape[1] - dx), slice(dx, None)) if dx >= 0 else (slice(-dx, None), slice(0, dx))
    r[yd, xd] = a[ys, xs]
    return r


def grow(m, n, outside=False):
    for k in range(n):
        s = [(0, 1), (0, -1), (1, 0), (-1, 0)] + ([(1, 1), (1, -1), (-1, 1), (-1, -1)] if k % 2 else [])
        r = m.copy()
        for dy, dx in s: r |= shift(m, dy, dx, outside)
        m = r
    return m


def runs(a):
    f = a.reshape(-1); out = bytearray(); i = 0
    cut = np.flatnonzero(np.diff(f)) + 1
    for s, e in zip(np.r_[0, cut], np.r_[cut, len(f)]):
        n = int(e - s)
        while n > 0: k = min(n, 255); out += bytes((int(f[s]), k)); n -= k
    return bytes(out)


def main():
    px = np.asarray(Image.open(sys.argv[1]).convert('RGB').resize((W, H), Image.LANCZOS)).astype(int)
    defs = json.load(open(ROOT + 'Data/Resources/campaign.json'))['territories']
    n = len(defs)
    bins = (px[..., 0] >> 4 << 8) | (px[..., 1] >> 4 << 4) | (px[..., 2] >> 4)
    top = np.bincount(bins.reshape(-1)).argmax()
    sea = px[bins == top].mean(0)
    land = (abs(px - sea) >= 24).any(2)
    from PIL import ImageDraw
    im = Image.new('1', (W, H)); dr = ImageDraw.Draw(im)
    for poly in EXTRA_LAND: dr.polygon(poly, fill=1)
    land |= np.asarray(im)
    for x0, y0, x1, y1 in ERASE: land[y0:y1, x0:x1] = False
    # Lettering over the land leaves holes: anything the open sea does not reach is land.
    open_sea = np.zeros((H, W), bool); q = deque([(60, 20)]); open_sea[60, 20] = True
    while q:
        a, b = q.popleft()
        for c, e in ((a+1, b), (a-1, b), (a, b+1), (a, b-1)):
            if 0 <= c < H and 0 <= e < W and not land[c, e] and not open_sea[c, e]: open_sea[c, e] = True; q.append((c, e))
    land = ~open_sea
    # The lettering over the sea is worn away (land must be wide), and the coast smoothed a touch.
    land = grow(~grow(~land, 4, True), 4) & land | grow(~grow(~land, 4, True), 4)
    f = land.astype(float)
    for _ in range(2): f = (f + shift(f, 0, 1, 0) + shift(f, 0, -1, 0) + shift(f, 1, 0, 0) + shift(f, -1, 0, 0)) / 5
    land = f > 0.5
    mass = np.zeros((H, W), int); masses = 0
    for y, x in zip(*np.nonzero(land)):
        if mass[y, x]: continue
        masses += 1; q = deque([(y, x)]); mass[y, x] = masses
        while q:
            a, b = q.popleft()
            for c, d in ((a+1, b), (a-1, b), (a, b+1), (a, b-1)):
                if 0 <= c < H and 0 <= d < W and land[c, d] and not mass[c, d]: mass[c, d] = masses; q.append((c, d))
    sx = [round(t['x'] * W / 100) for t in defs]; sy = [round(t['y'] * H / 100) for t in defs]
    seats = [MARKS.get(t['id'], [(sx[i], sy[i])]) for i, t in enumerate(defs)]
    sx = [s[0][0] for s in seats]; sy = [s[0][1] for s in seats]
    yy, xx = np.mgrid[0:H, 0:W]
    home = []
    for t in range(n):
        home.append(set())
        for x, y in seats[t]:
            d = np.where(land, (xx - x) ** 2 + (yy - y) ** 2, 10 ** 9)
            home[t].add(mass.reshape(-1)[d.argmin()])
    wx = xx + noise((H, W), 34, 1) * 22 + noise((H, W), 13, 2) * 10 + noise((H, W), 6, 8) * 3
    wy = yy + noise((H, W), 34, 3) * 22 + noise((H, W), 13, 4) * 10 + noise((H, W), 6, 9) * 3
    d = np.stack([np.min([(wx - x) ** 2 + (wy - y) ** 2 for x, y in seats[t]], axis=0) for t in range(n)])
    region = np.full((H, W), SEA, np.uint8)
    for m in range(1, masses + 1):
        own = [t for t in range(n) if m in home[t]]; at = mass == m
        if own: region[at] = np.array(own, np.uint8)[d[own][:, at].argmin(0)]
        else:
            dd = d[:, at]; region[at] = np.where(dd.min(0) < (W * .105) ** 2, dd.argmin(0), WILD)
    region[(region == WILD) & (yy > 90) & (yy < H - 60)] = SEA  # nothing but the ice at the edges is wild
    # Crumbs of a region cut off by the wobble join their neighbour.
    for t in range(n):
        at = region == t; seen = np.zeros_like(at); parts = []
        for y, x in zip(*np.nonzero(at)):
            if seen[y, x]: continue
            q = deque([(y, x)]); seen[y, x] = True; part = [(y, x)]
            while q:
                a, b = q.popleft()
                for c, e in ((a+1, b), (a-1, b), (a, b+1), (a, b-1)):
                    if 0 <= c < H and 0 <= e < W and at[c, e] and not seen[c, e]: seen[c, e] = True; q.append((c, e)); part.append((c, e))
            parts.append(part)
        parts.sort(key=len)
        for part in parts[:-1]:
            near = {}
            for a, b in part:
                for c, e in ((a+1, b), (a-1, b), (a, b+1), (a, b-1)):
                    if 0 <= c < H and 0 <= e < W and region[c, e] not in (SEA, WILD, t): near[region[c, e]] = near.get(region[c, e], 0) + 1
            if near:
                to = max(near, key=near.get)
                for a, b in part: region[a, b] = to
    # A town's site: well inside its region, as near its mark as that allows.
    sites = []
    for t in range(n):
        m = region == t; depth = np.zeros((H, W)); k = m.copy()
        while k.any(): depth += k; k = ~grow(~k, 1, True)
        score = np.where(m, np.minimum(depth, 22) * 3.0 - np.hypot(xx - sx[t], yy - sy[t]) * .5, -1e9)
        i = score.argmax(); sites.append((int(i % W), int(i // W)))
        print(defs[t]['id'], 'px', int(m.sum()), 'site', sites[-1], 'depth', int(depth.reshape(-1)[i]))
    names = [(BIOMES.index(b), x, y) for b, l in SEEDS.items() for x, y in l]
    bd = np.stack([np.hypot(wx - x, wy - y) for _, x, y in names]).argmin(0)
    biome = np.array([b for b, _, _ in names], np.uint8)[bd]
    for t in range(n):
        if defs[t]['terrain'] in CABALS: biome[region == t] = BIOMES.index(CABALS[defs[t]['terrain']])
    se = (xx > 840) & (yy > 420) & (yy < 650)
    for _ in range(1): biome[se & (region == SEA)] = BIOMES.index('snow')
    biome[(yy < 90) & ((region == WILD) | (region == SEA)) | (yy > H - 60)] = BIOMES.index('ice')
    small = biome[2::4, 2::4]
    out = b'AVL1' + struct.pack('<HHB', W, H, n) + b''.join(struct.pack('<HH', *s) for s in sites) + runs(region) + runs(small)
    path = ROOT + 'View/Campaign/Table/Resources/campaign-land.bytes'
    import os; os.makedirs(os.path.dirname(path), exist_ok=True)
    open(path, 'wb').write(out); print(len(out), 'bytes')
    if len(sys.argv) > 2:
        rng = np.random.default_rng(4); pal = rng.integers(60, 240, (256, 3)); pal[SEA] = (50, 70, 80); pal[WILD] = (220, 240, 250)
        a = pal[region].astype(np.uint8)
        for x, y in sites: a[y-3:y+4, x-3:x+4] = 255
        bp = rng.integers(40, 240, (17, 3)); c = bp[biome].astype(np.uint8); c[region == SEA] = (50, 70, 80)
        Image.fromarray(np.vstack([a, c])).save(sys.argv[2])


main()
