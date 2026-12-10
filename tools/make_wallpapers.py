"""Paints the wallpapers used in the README pictures. usage: make_wallpapers.py output_dir"""
import os
import sys
import numpy as np
from PIL import Image, ImageFilter

W, H, SS = 1920, 1080, 1.5


def rgb(h):
    return np.array([int(h[i:i + 2], 16) for i in (0, 2, 4)], np.float32) / 255


def mix(a, b, t):
    return a + (b - a) * np.clip(t, 0, 1)[..., None]


def waves(sky, layers, seed, sun=None):
    w, h = int(W * SS), int(H * SS)
    rnd = np.random.default_rng(seed)
    y, x = np.mgrid[0:h, 0:w].astype(np.float32)
    x /= w
    y /= h
    im = mix(rgb(sky[0]), rgb(sky[1]), y * 1.25 + (x - .5) * .25)
    if sun:
        sx, sy, size, col, power = sun
        d = np.sqrt(((x - sx) * w / h) ** 2 + (y - sy) ** 2)
        im = im + rgb(col) * (np.exp(-(d / size) ** 2) * power)[..., None]
    n = len(layers)
    for i, (a, b, edge) in enumerate(layers):
        base = .40 + .58 * (i / n) ** 1.05
        ph = rnd.uniform(0, 6.28, 4)
        amp = .115 - .045 * i / n
        line = base + amp * np.sin(x * 3.1 + ph[0] + i * .7) + amp * .55 * np.sin(x * 5.3 + ph[1]) + amp * .18 * np.sin(x * 11 + ph[2])
        d = y - line                                              # below the line: inside the wave
        shade = np.clip(1 - np.clip(-d, 0, 1) / .10, 0, 1) ** 2.2 * (d < 0)
        im = im * (1 - .34 * shade[..., None])                    # the shadow it throws on the one behind
        col = mix(rgb(a), rgb(b), np.clip(d / .42, 0, 1) * .8 + (.5 - .5 * np.cos(x * 3.14 + ph[3])) * .35)
        light = np.exp(-np.clip(d, 0, 1) / .028) * .55 + np.exp(-np.clip(d, 0, 1) / .12) * .22
        col = mix(col, np.broadcast_to(rgb(edge), col.shape), light * (.55 + .45 * np.sin(x * 4.2 + ph[1])))
        mask = np.clip(d * h / 1.5 + .5, 0, 1)[..., None]
        im = im * (1 - mask) + col * mask
    im = np.clip(im, 0, 1)
    im += (rnd.random(im.shape[:2], np.float32)[..., None] - .5) / 190
    out = Image.fromarray((np.clip(im, 0, 1) * 255).astype(np.uint8))
    return out.resize((W, H), Image.LANCZOS)


SETS = {
    'dusk': (('1b1440', 'ff9a76'), [('ff8f6b', 'f2557a', 'ffd3a6'), ('f0508a', 'b833a8', 'ffa3b8'), ('a238c9', '6a2bc4', 'e79bff'),
                                  ('5b34d6', '3421a0', 'a99bff'), ('2c2390', '191455', '7f86ff'), ('17134a', '0c0a28', '5a5fd8')], 11, (.70, .33, .20, 'ffc890', .55)),
    'glacier': (('06263f', 'a7e8ea'), [('8fe6e0', '35b3c9', 'f1fffb'), ('3cc0d2', '1a83bd', 'b5fbff'), ('1d8bcb', '1460a8', '8fe3ff'),
                                    ('165ea8', '113f83', '7cc4ff'), ('103a78', '0b2553', '5ba3f0'), ('0a2350', '06122e', '3f78c9')], 5, (.28, .26, .22, 'fff3d0', .45)),
    'meadow': (('f7d9a8', 'fdf3d7'), [('cfe6a2', '8fca7c', 'fffbe0'), ('8ccf86', '43a878', 'e9ffc9'), ('3fa77d', '1d7f74', 'b5f5c8'),
                                   ('1f7d77', '155d66', '8fe0cf'), ('145563', '0d3a4c', '6cc0c4'), ('0c3547', '071f30', '4b94ab')], 23, (.62, .22, .22, 'ffffff', .35)),
}

if __name__ == '__main__':
    out = sys.argv[1]
    os.makedirs(out, exist_ok=True)
    for name, (sky, layers, seed, sun) in SETS.items():
        waves(sky, layers, seed, sun).save(os.path.join(out, name + '.png'))
