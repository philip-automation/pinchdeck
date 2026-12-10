"""Draws the logo: nine apps gathered by a pinch. Writes src/logo.png, src/app.ico and docs/logo.png. Needs Pillow and numpy."""
import os
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..')
S = 2048  # drawn large, scaled down at the end


def squircle(size, box, n=5.0):
    """A superellipse mask, softer in the corners than a rounded rectangle."""
    x0, y0, x1, y1 = box
    ys, xs = np.mgrid[0:size, 0:size].astype(np.float32)
    u = np.abs((xs + .5 - (x0 + x1) / 2) / ((x1 - x0) / 2))
    v = np.abs((ys + .5 - (y0 + y1) / 2) / ((y1 - y0) / 2))
    d = (u ** n + v ** n) ** (1 / n)
    return Image.fromarray((np.clip((1 - d) * (x1 - x0) / 2 + .5, 0, 1) * 255).astype(np.uint8))


def ramp(size, a, b, angle=(0.35, 1.0)):
    ys, xs = np.mgrid[0:size, 0:size].astype(np.float32) / size
    t = (xs * angle[0] + ys * angle[1]) / (angle[0] + angle[1])
    a, b = np.array(a, np.float32), np.array(b, np.float32)
    return Image.fromarray((a + (b - a) * t[..., None]).astype(np.uint8), 'RGB')


TILES = [((255, 138, 101), (244, 81, 108)), ((255, 203, 92), (255, 152, 56)), ((120, 226, 140), (38, 190, 128)),
         ((255, 120, 190), (226, 64, 160)), ((255, 255, 255), (226, 222, 255)), ((98, 222, 226), (26, 168, 214)),
         ((196, 130, 255), (138, 78, 246)), ((132, 140, 255), (84, 88, 240)), ((108, 184, 255), (46, 124, 246))]


def draw(small=False):
    im = Image.new('RGBA', (S, S), (0, 0, 0, 0))
    m = int(S * (0.03 if small else 0.055))
    mask = squircle(S, (m, m, S - m, S - m))
    if not small:
        sh = Image.new('RGBA', (S, S), (0, 0, 0, 0))
        sh.paste((10, 6, 30, 120), (0, int(S * .012)), mask)
        im = Image.alpha_composite(im, sh.filter(ImageFilter.GaussianBlur(S * .014)))
    base = ramp(S, (66, 52, 122), (20, 18, 40)).convert('RGBA')
    im.paste(base, (0, 0), mask)
    # light from above
    glow = Image.new('L', (S, S), 0)
    ImageDraw.Draw(glow).ellipse((S * .08, -S * .42, S * .92, S * .42), fill=95)
    glow = Image.composite(glow.filter(ImageFilter.GaussianBlur(S * .09)), Image.new('L', (S, S), 0), mask)
    im = Image.alpha_composite(im, Image.merge('RGBA', [Image.new('L', (S, S), c) for c in (176, 140, 255)] + [glow]))

    c = S / 2
    tile = S * (0.215 if small else 0.196)
    gap = S * (0.252 if small else 0.238)
    for i, (a, b) in enumerate(TILES):
        dx, dy = i % 3 - 1, i // 3 - 1
        x, y = c + dx * gap, c + dy * gap
        box = (x - tile / 2, y - tile / 2, x + tile / 2, y + tile / 2)
        tm = squircle(S, box, 4.2)
        if not small:
            sh = Image.new('RGBA', (S, S), (0, 0, 0, 0))
            sh.paste((6, 2, 24, 130), (0, int(S * .012)), tm)
            im = Image.alpha_composite(im, sh.filter(ImageFilter.GaussianBlur(S * .012)))
        col = ramp(int(tile) + 2, a, b)
        layer = Image.new('RGBA', (S, S), (0, 0, 0, 0))
        layer.paste(col, (int(box[0]), int(box[1])))
        im.paste(layer, (0, 0), tm)
        if not small:  # a thin light edge on top of every tile
            inner = squircle(S, (box[0], box[1] + S * .005, box[2], box[3] + S * .005), 4.2)
            edge = Image.fromarray(np.clip(np.asarray(tm).astype(int) - np.asarray(inner).astype(int), 0, 255).astype(np.uint8))
            im.paste((255, 255, 255, 255), (0, 0), edge.point(lambda v: int(v * .55)))
    if not small:
        inner = squircle(S, (m, m + S * .005, S - m, S - m + S * .005))
        edge = Image.fromarray(np.clip(np.asarray(mask).astype(int) - np.asarray(inner).astype(int), 0, 255).astype(np.uint8))
        im.paste((255, 255, 255, 255), (0, 0), edge.point(lambda v: int(v * .35)))
    return im


if __name__ == '__main__':
    big, small = draw(), draw(True)
    big.resize((256, 256), Image.LANCZOS).save(os.path.join(ROOT, 'src', 'logo.png'), optimize=True)
    os.makedirs(os.path.join(ROOT, 'docs'), exist_ok=True)
    big.resize((512, 512), Image.LANCZOS).save(os.path.join(ROOT, 'docs', 'logo.png'), optimize=True)
    sizes = [16, 20, 24, 32, 40, 48, 64, 128, 256]
    frames = [(small if s <= 48 else big).resize((s, s), Image.LANCZOS) for s in sizes]
    frames[-1].save(os.path.join(ROOT, 'src', 'app.ico'), format='ICO', sizes=[(s, s) for s in sizes], append_images=frames[:-1])
