"""Packs scanned materials for the Stone shader: *_Color = albedo + height in alpha, *_Surf = normal xy, roughness, AO.
Usage: python Tools/pack_textures.py <folder with the downloads> <out folder>"""
import sys, os, numpy as np
from PIL import Image
SRC, OUT = sys.argv[1], sys.argv[2]; os.makedirs(OUT, exist_ok=True)
def img(p, mode='RGB'): return np.asarray(Image.open(os.path.join(SRC, p)).convert(mode)).astype(np.float32)
def norm(a): lo, hi = np.percentile(a, [1, 99]); return np.clip((a - lo) / max(1e-6, hi - lo), 0, 1) * 255
def height(p):
    a = np.asarray(Image.open(os.path.join(SRC, p))).astype(np.float32); return norm(a[..., 0] if a.ndim == 3 else a)
def save(name, rgba): Image.fromarray(np.clip(rgba, 0, 255).astype(np.uint8), 'RGBA').save(os.path.join(OUT, name), optimize=True); print(name, rgba.shape[:2], os.path.getsize(os.path.join(OUT, name)) // 1024, 'K', flush=True)
haven = {'Rubblewall': 'rough_block_wall', 'Mossybrick': 'mossy_brick', 'Fortress': 'medieval_blocks_05', 'Cobbles': 'cobblestone_floor_04', 'Slabs': 'stone_pathway_02', 'Flagstone': 'monastery_stone_floor', 'Rust': 'rust_coarse_01', 'Sand': 'sand_03'}
only = set(sys.argv[3:])
for name, src in haven.items():
    if only and name not in only: continue
    c, n, arm, h = img(src + '_color.jpg'), img(src + '_nor.jpg'), img(src + '_arm.jpg'), height(src + '_disp.png')
    save(name + '_Color.png', np.dstack([c, h])); save(name + '_Surf.png', np.dstack([n[..., 0], n[..., 1], arm[..., 1], arm[..., 0]]))
for name, src in {'Moss': 'Moss002', 'Plates': 'MetalPlates006'}.items():
    if only and name not in only: continue
    b = f'z_{src}/{src}_1K-JPG_'; h = height(b + 'Displacement.jpg'); n = img(b + 'NormalGL.jpg')
    ao = img(b + 'AmbientOcclusion.jpg', 'L') if os.path.exists(os.path.join(SRC, b + 'AmbientOcclusion.jpg')) else np.clip(150 + h * .6, 0, 255)
    save(name + '_Color.png', np.dstack([img(b + 'Color.jpg'), h])); save(name + '_Surf.png', np.dstack([n[..., 0], n[..., 1], img(b + 'Roughness.jpg', 'L'), ao]))
if not only or 'Ivy' in only:
    b = 'z_LeafSet017/LeafSet017_1K-JPG_'; a = img(b + 'Opacity.jpg', 'L'); c = img(b + 'Color.jpg'); m = a > 128
    from scipy.ndimage import distance_transform_edt
    i = distance_transform_edt(~m, return_distances=False, return_indices=True); c = c[i[0], i[1]]                # colour bleeds outwards: no pale fringe in the mips
    v = np.dstack([c, a]); print('ivy size', v.shape, 'covered', m.mean()); im = Image.fromarray(v.astype(np.uint8), 'RGBA').resize((512, int(512 * v.shape[0] / v.shape[1])), Image.LANCZOS); im.save(os.path.join(OUT, 'Ivy_Color.png'), optimize=True)
    lab = m[::4, ::4]; from scipy.ndimage import label, find_objects; l, k = label(lab)
    for s in find_objects(l):
        hh, ww = lab.shape; r = [s[1].start / ww, 1 - s[0].stop / hh, s[1].stop / ww, 1 - s[0].start / hh]
        if (r[2] - r[0]) > .05: print('leaf uv', [round(x, 3) for x in r])
