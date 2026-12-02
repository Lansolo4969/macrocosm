"""Draw the player's spit frames from the eat animation's own art.

The player stays small while it spits, so the key poses are made from the small frames at the
start of the eat animation. A frame is stretched or squashed around the canvas centre, then a
mouth is cut out of the top with an irregular, toothed edge; the hand-drawn rim and swirls
survive. In-betweens are the same shape morph the eat animation uses. Only the art's two colours
are written. Also draws the droplet sprite that orbits the player while aiming.

usage: make_spit_frames.py <eat frames folder> <spit out> <fx out> <preview sheet>
"""
import os
import sys

import numpy as np
from PIL import Image
from scipy import ndimage

EAT, SPIT_OUT, FX_OUT, SHEET = sys.argv[1:5]
CANVAS = 160
C = CANVAS / 2 - 0.5
WHITE = (255, 255, 255, 255)
GREY = (222, 222, 222, 255)
yy, xx = np.mgrid[0:CANVAS, 0:CANVAS].astype(float)


def load(index):
    img = np.array(Image.open(os.path.join(EAT, f"player_eat_{index:02d}.png")).convert("RGBA"))
    solid = img[..., 3] > 0
    white = solid & (img[..., 0] == 255)
    return solid, white


def top_of(solid):
    return int(np.nonzero(solid.any(axis=1))[0].min())


def warp(frame, scale_x, scale_up, scale_down, flare=0.0):
    """Scale around the canvas centre; the half above the centre (the mouth side) and the half below scale separately.
    flare widens the shape further towards its top, like the bell of a trumpet."""
    height_above = C - top_of(frame[0])
    sy = np.where(yy < C, C + (yy - C) / scale_up, C + (yy - C) / scale_down)
    widen = scale_x + flare * np.clip((C - yy) / (height_above * scale_up), 0.0, 1.0)
    sx = C + (xx - C) / widen
    return tuple(ndimage.map_coordinates(m.astype(np.uint8), [sy, sx], order=0, mode="constant") > 0 for m in frame)


def tidy(frame):
    """Drop stray specks left by cutting and keep the white inside the silhouette."""
    solid, white = frame
    labels, count = ndimage.label(solid)
    if count > 1:
        sizes = ndimage.sum(solid, labels, range(1, count + 1))
        solid = np.isin(labels, [i + 1 for i, s in enumerate(sizes) if s >= 8])
    return solid, white & solid


def teeth(angle, count, seed):
    """0..1 sawtooth around the mouth: each tooth has its own length, like the hand-drawn ones."""
    rng = np.random.RandomState(seed)
    lengths = rng.uniform(0.45, 1.0, count)
    position = (angle / (2 * np.pi) % 1.0) * count
    index = np.floor(position).astype(int) % count
    saw = 1.0 - np.abs(position % 1.0 - 0.5) * 2.0
    return saw * lengths[index]


def cut_mouth(frame, centre_y, radius_x, radius_y, tooth_count, tooth_depth, seed):
    """Remove an ellipse with a toothed edge. Teeth point into the mouth, so they stay white."""
    solid, white = frame
    dx, dy = (xx - C) / radius_x, (yy - centre_y) / radius_y
    distance = np.hypot(dx, dy)
    angle = np.arctan2(dy, dx)
    hole = distance < 1.0 - tooth_depth * teeth(angle, tooth_count, seed)
    return tidy((solid & ~hole, white & ~hole))


def sdf(mask):
    if not mask.any():
        return np.full(mask.shape, 1e3)
    return ndimage.distance_transform_edt(~mask) - ndimage.distance_transform_edt(mask)


def extents(solid):
    ys, xs = np.nonzero(solid)
    return np.array([C - ys.min() + 0.5, ys.max() - C + 0.5, C - xs.min() + 0.5, xs.max() - C + 0.5])


def stretched(field, ext_from, ext_to):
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
    return tidy((out[0], out[1] & out[0]))


# ---- key poses ----

# the spit: the small droplet snaps forward and its mouth bursts open like a bell
burst = warp(load(6), 1.0, 1.25, 1.05, flare=0.75)
burst = cut_mouth(burst, top_of(burst[0]) + 3, 19, 20, tooth_count=10, tooth_depth=0.42, seed=7)

# recoil: flattened by the kick, mouth still half open
recoil = warp(load(5), 1.35, 0.72, 0.62)
recoil = cut_mouth(recoil, top_of(recoil[0]) + 1, 12, 8, tooth_count=7, tooth_depth=0.40, seed=11)

settle = load(3)
spit = [burst, morph(burst, recoil, 0.5), recoil, morph(recoil, settle, 0.5), settle, load(2), load(1)]


def image(frame):
    solid, white = frame
    rgba = np.zeros(solid.shape + (4,), np.uint8)
    rgba[solid] = GREY
    rgba[white] = WHITE
    return Image.fromarray(rgba, "RGBA")


os.makedirs(SPIT_OUT, exist_ok=True)
images = [image(f) for f in spit]
for i, img in enumerate(images):
    img.save(os.path.join(SPIT_OUT, f"player_spit_{i:02d}.png"))

# ---- the droplet that orbits the player while aiming: white inside a grey rim ----
os.makedirs(FX_OUT, exist_ok=True)
y, x = np.mgrid[0:16, 0:16].astype(float)
drop = np.hypot(y - 7.5, x - 7.5) <= 6.5
core = drop & (ndimage.distance_transform_edt(drop) > 2.0)
image((drop, core)).save(os.path.join(FX_OUT, "aim_drop.png"))

# ---- preview (2x) ----
sheet = Image.new("RGBA", (len(images) * CANVAS, CANVAS), (40, 40, 60, 255))
for i, img in enumerate(images):
    sheet.alpha_composite(img, (i * CANVAS, 0))
sheet.crop((0, 30, sheet.width, 130)).resize((sheet.width * 2, 200), Image.NEAREST).save(SHEET)
print("spit", len(images))
