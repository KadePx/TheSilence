"""Picture of one ship on white -> untextured mesh, with TripoSG on this machine's graphics card.

D:/AI3D/env/Scripts/python.exe Tools/gen3d/make_ship.py <picture.png> <out.glb> [seed ...]        (TOKENS=4096 asks for finer detail than the default 2048)

Two parts of TripoSG's own script are left out because their licences are non-commercial: RMBG-1.4 (background removal;
the pictures are made on white instead and cut out here) and diso (surface extraction; scikit-image's marching cubes instead).
"""
import os
import sys
import time
import types

ROOT = os.environ.get('TRIPOSG', 'D:/AI3D/TripoSG')
os.environ.setdefault('HF_HOME', 'D:/AI3D/cache/hf')
sys.path.insert(0, ROOT)


class _Unused:
    def __init__(self, *a, **k):
        raise RuntimeError('diso is not used here')


_m = types.ModuleType('diso')
_m.DiffDMC = _Unused
sys.modules['diso'] = _m

import numpy as np  # noqa: E402
import torch  # noqa: E402
import trimesh  # noqa: E402
from PIL import Image  # noqa: E402
from scipy import ndimage  # noqa: E402


def cut_out(path, size=1024):
    """The ship on pure white, centred, with a margin; the white reached from the edges is background."""
    im = Image.open(path).convert('RGB')
    a = np.asarray(im).astype(np.int16)
    pale = (a.min(-1) > 236) & (a.max(-1) - a.min(-1) < 12)
    lab, n = ndimage.label(pale)
    edge = set(np.unique(np.concatenate([lab[0], lab[-1], lab[:, 0], lab[:, -1]]))) - {0}
    fg = ~np.isin(lab, list(edge))
    fg = ndimage.binary_opening(fg, iterations=1)
    lab, n = ndimage.label(fg)
    keep = np.argmax(ndimage.sum(fg, lab, range(1, n + 1))) + 1
    fg = ndimage.binary_dilation(lab == keep, iterations=1)
    ys, xs = np.where(fg)
    out = np.where(fg[..., None], a, 255).astype(np.uint8)[ys.min():ys.max() + 1, xs.min():xs.max() + 1]
    h, w = out.shape[:2]
    s = int(max(h, w) * 1.2)
    sq = np.full((s, s, 3), 255, np.uint8)
    sq[(s - h) // 2:(s - h) // 2 + h, (s - w) // 2:(s - w) // 2 + w] = out
    return Image.fromarray(sq).resize((size, size), Image.LANCZOS)


@torch.no_grad()
def main(picture, out, seeds):
    from triposg.pipelines.pipeline_triposg import TripoSGPipeline
    img = cut_out(picture)
    img.save(os.path.splitext(out)[0] + '_input.png')
    t = time.time()
    pipe = TripoSGPipeline.from_pretrained(os.path.join(ROOT, 'pretrained_weights', 'TripoSG')).to('cuda', torch.float16)
    print(f'loaded in {time.time() - t:.0f} s')
    for seed in seeds:
        t = time.time()
        torch.cuda.reset_peak_memory_stats()
        r = pipe(image=img, generator=torch.Generator(device='cuda').manual_seed(seed), num_inference_steps=50, guidance_scale=7.0,
                 num_tokens=int(os.environ.get('TOKENS', 2048)),
                 use_flash_decoder=False, dense_octree_depth=8, hierarchical_octree_depth=9).samples[0]
        m = trimesh.Trimesh(r[0].astype(np.float32), np.ascontiguousarray(r[1]))
        f = os.path.splitext(out)[0] + f'_{seed}.glb'
        m.export(f)
        print(f'{f}: {len(m.faces)} triangles, {time.time() - t:.0f} s, peak {torch.cuda.max_memory_allocated() / 2**30:.1f} GB, bodies {m.body_count}')


if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2], [int(s) for s in sys.argv[3:]] or [1])
