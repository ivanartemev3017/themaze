"""Sculpts the walls of every world from the same height maps their textures use.

A wall is a distance field: a box, minus the relief of its texture, minus whatever time has broken off. Marching cubes
turns it into stone, decimation makes it cheap enough for a phone. The relief therefore matches the picture exactly.

Usage: python Tools/build_stone.py <folder with height maps> <out folder> [theme ...]
Needs: numpy scipy scikit-image fast-simplification pillow.   Output: *.bin, read by Editor/StoneImporter.cs.
Coordinates are Unity's: x along the wall, y up, z across; pillars and rubble are centred on the origin.
"""
import sys, os, struct
import numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter, map_coordinates, gaussian_filter1d
from skimage.measure import marching_cubes
import fast_simplification

SRC, OUT = sys.argv[1], sys.argv[2]
os.makedirs(OUT, exist_ok=True)
H, FOOT, STEP = 2.6, 0.35, 0.034

# height map, texture repeats per metre, relief depth in metres, how much of the top is broken
THEMES = {
    'stone': dict(tex='rough_block_wall_disp.png', uv=0.36, relief=0.15, ruin=1.0, round=0.05),
    'sewer': dict(tex='mossy_brick_disp.png', uv=0.42, relief=0.085, ruin=0.7, round=0.04),
    'sands': dict(tex='medieval_blocks_05_disp.png', uv=0.36, relief=0.14, ruin=1.25, round=0.07),
    'clock': dict(tex='z_MetalPlates006/MetalPlates006_1K-JPG_Displacement.jpg', uv=0.4, relief=0.0, ruin=0.0, round=0.02),
}

def height(path):
    a = np.asarray(Image.open(os.path.join(SRC, path))).astype(np.float32)
    if a.ndim == 3: a = a[..., 0]
    a = gaussian_filter(a, 6, mode='wrap')
    lo, hi = np.percentile(a, [2, 98])
    return np.clip((a - lo) / max(1e-6, hi - lo), 0, 1)[::-1]          # row 0 = v 0, as in Unity

def tap(img, u, v):
    h, w = img.shape
    return map_coordinates(img, [np.mod(v, 1) * h, np.mod(u, 1) * w], order=1, mode='grid-wrap')

def noise3(rng, shape, cell):
    """Smooth noise 0..1 with features about `cell` voxels wide."""
    n = gaussian_filter(rng.standard_normal(shape).astype(np.float32), cell)
    return np.clip(0.5 + 0.22 * n / (n.std() + 1e-9), 0, 1)

def box(p, c, h, r):
    q = np.abs(p - np.array(c, np.float32)) - (np.array(h, np.float32) - r)
    return np.linalg.norm(np.maximum(q, 0), axis=-1) + np.minimum(q.max(-1), 0) - r

def grid(lo, hi):
    ax = [np.arange(l, h + STEP, STEP, dtype=np.float32) for l, h in zip(lo, hi)]
    return ax, np.stack(np.meshgrid(*ax, indexing='ij'), -1)

def ragged_top(rng, x, z, ruin, span):
    """Height of the ruined top: whole stones are missing, the rest are worn."""
    edges, at = [], -span
    while at < span: edges.append(at); at += rng.uniform(0.28, 0.55)
    drop = np.zeros_like(x)
    for i, e in enumerate(edges):
        d = rng.choice([0, 0.02, 0.05, 0.10, 0.17, 0.26], p=[.2, .24, .22, .16, .11, .07]) * ruin
        lean = rng.uniform(-0.05, 0.05) * ruin; side = rng.uniform(-0.08, 0.08) * ruin
        nxt = edges[i + 1] if i + 1 < len(edges) else 9
        k = np.clip((x - e) / 0.03, 0, 1) * np.clip((nxt - x) / 0.03, 0, 1)
        drop = np.maximum(drop, (d + lean * (x - e) / 0.4 + side * z / 0.3 + 0.0) * k)
        drop = np.maximum(drop, 0.045 * ruin * (1 - k) * (np.abs(x) < span))      # the joint between two stones
    return H + 0.02 - drop

def sculpt(theme, kind, seed, far=False):
    t = THEMES[theme]; rng = np.random.default_rng(seed); img = height(t['tex']); s = t['uv']
    ou, ov = (rng.uniform(0, 1), rng.integers(0, 4) * 0.25) if theme != 'clock' else (0.0, 0.0)
    half = {'wall': (1.56, 0.335), 'pillar': (0.455, 0.455)}[kind]
    top = H if kind == 'wall' else H + 0.2
    ax, p = grid((-half[0] - .12, -FOOT - .1, -half[1] - .12), (half[0] + .12, top + .16, half[1] + .12))
    x, y, z = p[..., 0], p[..., 1], p[..., 2]
    base = box(p, (0, (top - FOOT) / 2, 0), (half[0], (top + FOOT) / 2 + (0.1 if t['ruin'] else 0), half[1]), t['round'])
    if t['ruin']:
        if kind == 'wall': tp = ragged_top(rng, x, z, t['ruin'], half[0] + .1)
        else: tp = top + 0.02 - 0.10 * t['ruin'] * noise3(rng, x.shape[::2], 7)[:, None, :].repeat(x.shape[1], 1) - rng.uniform(0, .1) * (x + z) * t['ruin']
        base = np.maximum(base, (y - tp) * 0.9)
        # Time gnaws at the edges: erosion only where two faces meet.
        q = np.stack([half[0] - np.abs(x), tp - y, half[1] - np.abs(z)], -1); q.sort(-1)
        edge = np.exp(-np.maximum(q[..., 1], 0) / 0.10)
        if kind == 'wall': edge *= np.clip((y - 0.2) / 0.8, 0.25, 1)
        base = base + edge * (0.13 * noise3(rng, x.shape, 3.0) ** 2 + 0.10 * np.maximum(0, noise3(rng, x.shape, 6.0) - .55)) * t['ruin']
    cap = np.zeros_like(x)
    if theme == 'clock':
        # Riveted iron: a rail on top, a plinth below, ribs that carry the weight.
        trims = []
        if kind == 'wall':
            trims = [box(p, (0, H - .08, 0), (half[0], .10, .37), .02), box(p, (0, -.08, 0), (half[0], .25, .365), .02)]
            trims += [box(p, (cx, 1.25, 0), (.07, 1.3, .362), .015) for cx in (-0.78, 0.78)]
            riv = [(cx, cy, sz * .365) for cx in (-0.78, 0.78) for cy in np.arange(.4, 2.4, .32) for sz in (-1, 1)] + [(cx, H - .08, sz * .372) for cx in np.arange(-1.4, 1.5, .28) for sz in (-1, 1)]
        else:
            h = half[0]
            trims = [box(p, (0, top - .10, 0), (h + .035, .12, h + .035), .03), box(p, (0, .02, 0), (h + .035, .2, h + .035), .03), box(p, (0, 1.32, 0), (h + .015, .06, h + .015), .015)]
            riv = [(a * .3, yy, b * (h + .035)) for a in (-1, 0, 1) for b in (-1, 1) for yy in (top - .1, .1)]; riv += [(c, b, a) for a, b, c in riv]
        tr = np.minimum.reduce(trims)
        for r in ([] if far else riv): tr = np.minimum(tr, np.linalg.norm(p - np.array(r, np.float32), axis=-1) - .045)
        cap = (tr < base + 0.004).astype(np.float32); base = np.minimum(base, tr)
    # Relief, projected the way the texture will be.
    nz = np.exp(-np.maximum(half[1] - np.abs(z), 0) / .07); nx = np.exp(-np.maximum(half[0] - np.abs(x), 0) / .07) * (kind == 'pillar')
    hz, hx = tap(img, x * s + ou, y * s + ov), tap(img, z * s + ou, y * s + ov)
    w = nz + nx + 1e-5; rel = (hz * nz + hx * nx) / w
    field = base - t['relief'] * (rel - 0.8) * np.clip(w, 0, 1) * (1 - gaussian_filter(cap, 1))
    return ax, field, base, cap, dict(uv=s, ou=ou, ov=ov, kind=kind)

def rubble(theme, seed):
    t = THEMES[theme]; rng = np.random.default_rng(seed); s = t['uv']
    h = rng.uniform(.75, 1.1, 3) * np.array([.5, .36, .42]); ax, p = grid((-.62,) * 3, (.62,) * 3)
    f = box(p, (0, 0, 0), h, .04)
    for _ in range(7):                                                            # broken faces
        n = rng.normal(size=3); n /= np.linalg.norm(n); f = np.maximum(f, p @ n.astype(np.float32) - rng.uniform(.26, .46))
    f = f + 0.07 * noise3(rng, f.shape, 2.5) ** 2 + 0.05 * noise3(rng, f.shape, 5)
    return ax, f, f, np.zeros_like(f), dict(uv=s * 1.2, ou=rng.uniform(), ov=rng.uniform(), kind='rubble')

def sample(ax, f, v): return map_coordinates(f, [(v[:, i] - ax[i][0]) / STEP for i in range(3)], order=1, mode='nearest')

def export(name, ax, field, base, cap, info, target, agg=None):
    v, f, _, _ = marching_cubes(field, 0.0, spacing=(STEP,) * 3)
    v = (v + np.array([a[0] for a in ax])).astype(np.float32)
    if len(f) > target: v, f = fast_simplification.simplify(v, f.astype(np.int64), target_reduction=1 - target / len(f), agg=agg or (4 if target > 400 or info['kind'] == 'rubble' else 9))
    # Nobody ever sees the underside.
    tri = v[f]; n = np.cross(tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0]); area = np.linalg.norm(n, axis=1) + 1e-12; n /= area[:, None]
    out = np.stack([sample(ax, field, tri.mean(1) + n * .03)], 0)[0]
    if np.median(out) < 0: f = f[:, ::-1]; n = -n
    if info['kind'] != 'rubble': keep = ~((n[:, 1] < -.7) & (tri.mean(1)[:, 1] < -.2)); f, n = f[keep], n[keep]
    # Shading normals follow the big shapes only; the small relief comes from the normal map.
    soft = gaussian_filter(base, 1.1); g = np.stack(np.gradient(soft, STEP), -1)
    def grad(pts): k = np.stack([sample(ax, g[..., i], pts) for i in range(3)], -1); return k / (np.linalg.norm(k, axis=1, keepdims=True) + 1e-9)
    bn = grad(v[f].mean(1)); a = np.abs(bn)
    group = np.where(bn[:, 1] > .62, 1, np.where((a[:, 0] > a[:, 2]) & (info['kind'] != 'wall') | (a[:, 0] > .93), 0, 2))   # projection axis per face
    if info['kind'] == 'rubble': group = np.argmax(a, 1)
    key = f * 3 + group[:, None]; uniq, inv = np.unique(key.ravel(), return_inverse=True); f2 = inv.reshape(-1, 3)
    vi, gi = uniq // 3, uniq % 3; V = v[vi]; N = grad(V)
    s, ou, ov = info['uv'], info['ou'], info['ov']
    U = np.where(gi == 0, V[:, 2], V[:, 0]) * s + ou; W = np.where(gi == 1, V[:, 2], V[:, 1]) * s + ov
    T = np.zeros_like(V); T[gi == 0, 2] = 1; T[gi != 0, 0] = 1; B = np.zeros_like(V); B[gi == 1, 2] = 1; B[gi != 1, 1] = 1
    T -= N * (T * N).sum(1, keepdims=True); T /= np.linalg.norm(T, axis=1, keepdims=True) + 1e-9
    sign = np.where((np.cross(N, T) * B).sum(1) < 0, -1.0, 1.0)
    ao = np.ones(len(V))
    for d in (.05, .1, .18): ao -= np.clip(1 - sample(ax, field, V + N * d) / d, 0, 1) * .3
    C = np.stack([np.clip(sample(ax, gaussian_filter(cap, .6), V), 0, 1), np.clip(ao, .15, 1)], -1)
    # Unity: left-handed, clockwise front faces.
    tri = V[f2]; nn = np.cross(tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0]); flip = (nn * N[f2].mean(1)).sum(1) < 0
    f2[flip] = f2[flip][:, ::-1]
    with open(os.path.join(OUT, name + '.bin'), 'wb') as o:
        o.write(struct.pack('<ii', len(V), len(f2)))
        o.write(np.concatenate([V, N, T, sign[:, None], U[:, None], W[:, None], C], 1).astype('<f4').tobytes()); o.write(f2.astype('<i4').tobytes())
    print(f'{name:18} verts {len(V):5} tris {len(f2):5} ao {ao.min():.2f}..{ao.max():.2f}', flush=True)

for theme in (sys.argv[3:] or THEMES):
    k = list(THEMES).index(theme) * 100; iron = theme == 'clock'
    for kind, n, near, far in (('wall', 1 if iron else 3, 2300, 260), ('pillar', 1 if iron else 2, 1200, 150)):
        for i in range(n):
            seed = k + i + (10 if kind == 'pillar' else 0); m = sculpt(theme, kind, seed); export(f'{theme}_{kind}{i}', *m, near)
            if iron: m = sculpt(theme, kind, seed, far=True)
            export(f'{theme}_{kind}{i}_far', *m, far, agg=5 if iron else None)
    for i in range(4): export(f'{theme}_rubble{i}', *rubble(theme, k + 20 + i), 130)
