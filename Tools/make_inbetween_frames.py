"""Build the player's eat animation: recentre the 10 key frames and add in-between frames.

In-betweens are shape morphs, not cross-fades: each key is reduced to two masks (silhouette and
the white interior), the masks are turned into signed distance fields, the fields are stretched
to an intermediate bounding box and blended, and the result is thresholded again. The output
uses only the two colours of the original art, so it stays pixel art.
"""
import glob
import os
import sys

import numpy as np
from PIL import Image
from scipy import ndimage

SRC, OUT, SHEET = sys.argv[1], sys.argv[2], sys.argv[3]
INBETWEENS = int(sys.argv[4]) if len(sys.argv) > 4 else 2
CANVAS = 160

keys = [np.array(Image.open(f).convert("RGBA")) for f in sorted(glob.glob(os.path.join(SRC, "*.png")))]
assert len(keys) == 10, len(keys)

# the art has exactly two opaque colours: a white interior and a light grey rim
colours = sorted({tuple(c) for k in keys for c in k[k[..., 3] > 0].reshape(-1, 4)}, key=lambda c: -sum(int(v) for v in c[:3]))
assert len(colours) == 2, colours
WHITE, GREY = colours
print("colours", WHITE, GREY)


def masks(img):
    solid = img[..., 3] > 0
    white = solid & np.all(img[..., :3] == np.array(WHITE[:3]), axis=-1)
    return solid, white


def sdf(mask):
    """Signed distance in pixels, negative inside."""
    if not mask.any():
        return np.full(mask.shape, 1e3)
    return ndimage.distance_transform_edt(~mask) - ndimage.distance_transform_edt(mask)


def recentre(mask, cy, cx):
    """Integer shift so the anchor lands on the canvas centre; original pixels are kept exactly."""
    dy, dx = int(round(CANVAS / 2 - 0.5 - cy)), int(round(CANVAS / 2 - 0.5 - cx))
    h, w = mask.shape
    pad = CANVAS
    big = np.zeros((CANVAS + 2 * pad, CANVAS + 2 * pad), bool)
    big[pad + dy:pad + dy + h, pad + dx:pad + dx + w] = mask
    out = big[pad:pad + CANVAS, pad:pad + CANVAS]
    assert out.sum() == mask.sum(), "frame does not fit the canvas"
    return out


frames = []
for i, k in enumerate(keys):
    solid, white = masks(k)
    ys, xs = np.nonzero(solid)
    cy, cx = ys.mean(), 63.5          # the art is symmetric about the canvas centre line
    print(f"key {i}: centroid y={cy:.1f} x={xs.mean():.1f} bbox x {xs.min()}..{xs.max()} y {ys.min()}..{ys.max()}")
    frames.append((recentre(solid, cy, cx), recentre(white, cy, cx)))

C = CANVAS / 2 - 0.5
yy, xx = np.mgrid[0:CANVAS, 0:CANVAS].astype(float)


def extents(solid):
    ys, xs = np.nonzero(solid)
    return np.array([C - ys.min() + 0.5, ys.max() - C + 0.5, C - xs.min() + 0.5, xs.max() - C + 0.5])  # up, down, left, right


def stretched(field, ext_from, ext_to):
    """Sample `field` so that a shape with extents ext_from appears with extents ext_to."""
    up, down, left, right = ext_from / ext_to
    sy = np.where(yy < C, C + (yy - C) * up, C + (yy - C) * down)
    sx = np.where(xx < C, C + (xx - C) * left, C + (xx - C) * right)
    return ndimage.map_coordinates(field, [sy, sx], order=1, mode="nearest")


def morph(a, b, t):
    ext_a, ext_b = extents(a[0]), extents(b[0])
    ext_t = (1 - t) * ext_a + t * ext_b
    out = []
    for ma, mb in zip(a, b):
        fa = stretched(sdf(ma), ext_a, ext_t)
        fb = stretched(sdf(mb), ext_b, ext_t)
        out.append(((1 - t) * fa + t * fb) < 0)
    solid, white = out
    return solid, white & solid


sequence = []
for i in range(len(frames) - 1):
    sequence.append(frames[i])
    for n in range(1, INBETWEENS + 1):
        sequence.append(morph(frames[i], frames[i + 1], n / (INBETWEENS + 1)))
sequence.append(frames[-1])

os.makedirs(OUT, exist_ok=True)
images = []
for i, (solid, white) in enumerate(sequence):
    rgba = np.zeros((CANVAS, CANVAS, 4), np.uint8)
    rgba[solid] = GREY
    rgba[white] = WHITE
    img = Image.fromarray(rgba, "RGBA")
    img.save(os.path.join(OUT, f"player_eat_{i:02d}.png"))
    images.append(img)
print("frames", len(images))

cols = 7
rows = (len(images) + cols - 1) // cols
sheet = Image.new("RGBA", (cols * CANVAS, rows * CANVAS), (40, 40, 60, 255))
for i, img in enumerate(images):
    key = i % (INBETWEENS + 1) == 0
    tile = Image.new("RGBA", (CANVAS, CANVAS), (60, 40, 40, 255) if key else (40, 40, 60, 255))
    tile.alpha_composite(img)
    sheet.paste(tile, ((i % cols) * CANVAS, (i // cols) * CANVAS))
sheet.save(SHEET)
