"""Puts the frames drawn by Pinchdeck.Demo.exe together: animations, screenshots and the social card.
usage: make_media.py frames_dir docs_dir
"""
import glob
import math
import os
import sys
from PIL import Image, ImageChops, ImageDraw, ImageFilter, ImageFont

SRC, OUT = sys.argv[1], sys.argv[2]
WEB = dict(quality=84, method=6)


def load(name):
    return Image.open(os.path.join(SRC, name)).convert('RGB')


def reel(name):
    return [Image.open(f).convert('RGB') for f in sorted(glob.glob(os.path.join(SRC, name, '*.png')))]


def rounded(size, r, ss=4):
    m = Image.new('L', (size[0] * ss, size[1] * ss), 0)
    ImageDraw.Draw(m).rounded_rectangle((0, 0, size[0] * ss - 1, size[1] * ss - 1), r * ss, fill=255)
    return m.resize(size, Image.LANCZOS)


def ease(t):
    t = min(1, max(0, t))
    return t * t * (3 - 2 * t)


def vertical(size, a, b):
    g = Image.new('RGB', (1, size[1]))
    for y in range(size[1]):
        k = y / (size[1] - 1)
        g.putpixel((0, y), tuple(int(p + (q - p) * k) for p, q in zip(a, b)))
    return g.resize(size)


def font(size, bold=False):
    f = ImageFont.truetype('C:/Windows/Fonts/SegUIVar.ttf', size)
    f.set_variation_by_axes([700 if bold else 400, 36])
    return f


# ------------------------------------------------------------------ the pinch: a screen and a touchpad under it

CW, CH = 1200, 940
SW, SH = 1120, 630
SX, SY = (CW - SW) // 2, 36
PW, PH = 372, 222
PX, PY = (CW - PW) // 2, SY + SH + 28


def stage():
    im = vertical((CW, CH), (30, 25, 56), (14, 12, 26))
    glow = Image.new('L', (CW, CH), 0)
    ImageDraw.Draw(glow).ellipse((SX - 40, SY + 60, SX + SW + 40, SY + SH + 90), fill=92)
    glow = glow.filter(ImageFilter.GaussianBlur(70))
    im.paste((126, 84, 226), (0, 0), glow)
    d = ImageDraw.Draw(im)
    d.rounded_rectangle((SX - 9, SY - 9, SX + SW + 8, SY + SH + 8), 30, fill=(8, 7, 14), outline=(86, 80, 122), width=2)
    pad = vertical((PW, PH), (54, 49, 84), (38, 34, 62))
    im.paste(pad, (PX, PY), rounded((PW, PH), 24))
    ss = Image.new('RGBA', (PW * 3, PH * 3), (0, 0, 0, 0))
    ImageDraw.Draw(ss).rounded_rectangle((2, 2, PW * 3 - 3, PH * 3 - 3), 72, outline=(190, 178, 240, 120), width=5)
    ss = ss.resize((PW, PH), Image.LANCZOS)
    im.paste(ss, (PX, PY), ss)
    return im


OPEN = [(35, 52), (38, 16), (55, 10), (72, 14)]
SHUT = [(47, 39), (46.5, 27), (55, 23.5), (63, 27.5)]
SCALE, MID = 3.5, (54, 29)


def dots(im, k, alpha, press=1.0, trail=None):
    """k: 0 = open hand, 1 = pinched; press: 1 = on the pad, more = still above it."""
    if alpha <= 0:
        return im
    over = Image.new('RGBA', (PW * 2, PH * 2), (0, 0, 0, 0))
    d = ImageDraw.Draw(over)

    def at(i, q):
        x = OPEN[i][0] + (SHUT[i][0] - OPEN[i][0]) * q
        y = OPEN[i][1] + (SHUT[i][1] - OPEN[i][1]) * q
        return PW + (x - MID[0]) * SCALE * 2, PH + (y - MID[1]) * SCALE * 2
    if trail is not None and abs(trail - k) > 0.01:
        for i in range(4):
            for s in range(14):
                q = trail + (k - trail) * s / 14
                x, y = at(i, q)
                r = 18 + 6 * s / 14
                d.ellipse((x - r, y - r, x + r, y + r), fill=(180, 140, 255, int(26 * s / 14 * alpha)))
    for i in range(4):
        x, y = at(i, k)
        r = 27 * press
        d.ellipse((x - r * 1.5, y - r * 1.5, x + r * 1.5, y + r * 1.5), fill=(170, 130, 255, int(56 * alpha)))
        d.ellipse((x - r, y - r, x + r, y + r), fill=(255, 255, 255, int(238 * alpha / press ** 2)))
    over = over.resize((PW, PH), Image.LANCZOS)
    im.paste(over, (PX, PY), over)
    return im


def pinch():
    back, mask = stage(), rounded((SW, SH), 22)
    small = lambda i: i.resize((SW, SH), Image.LANCZOS)
    desk, full = small(load('desktop.png')), small(load('grid.png'))
    opening, closing = [small(i) for i in reel('open')], [small(i) for i in reel('close')]
    frames, ms = [], []

    def add(screen, k, alpha, press=1.0, trail=None, t=33):
        im = back.copy()
        im.paste(screen, (SX, SY), mask)
        frames.append(dots(im, k, alpha, press, trail))
        ms.append(t)
    add(desk, 0, 0, t=500)
    for i in range(7):
        add(desk, 0, (i + 1) / 7, 1 + .5 * (1 - (i + 1) / 7))
    add(desk, 0, 1, t=160)
    n, start = 17, 8                                             # the launcher opens while the fingers are still moving
    for i in range(1, n + 1):
        k = ease(i / n)
        add(opening[i - start] if i >= start else desk, k, 1, 1, max(0, k - .4))
    for i in range(n - start + 1, len(opening)):
        j = i - (n - start)
        add(opening[i], 1, 1 - j / 8 if j < 8 else 0, 1 + .05 * j)
    add(full, 1, 0, t=1500)
    for i in range(7):
        add(full, 1, (i + 1) / 7, 1 + .5 * (1 - (i + 1) / 7))
    add(full, 1, 1, t=130)
    for i in range(1, n + 1):
        k = 1 - ease(i / n)
        j = i - start
        add(full if j < 0 else closing[j] if j < len(closing) else desk, k, 1, 1, min(1, k + .4))
    for i in range(7):
        add(desk, 0, 1 - (i + 1) / 7, 1 + .06 * i)
    corner = rounded((CW, CH), 28)
    out = []
    for f in frames:
        f.putalpha(corner)
        out.append(f)
    out[0].save(os.path.join(OUT, 'pinch.webp'), save_all=True, append_images=out[1:], duration=ms, loop=0, **WEB)
    print('pinch', len(out), 'frames', sum(ms) / 1000, 's', os.path.getsize(os.path.join(OUT, 'pinch.webp')) // 1024, 'KB')
    # a plain GIF for places that do not show WebP
    gif = []
    for f in out[::2]:
        im = Image.new('RGB', (CW, CH), (14, 12, 26))
        im.paste(f, (0, 0), f)
        gif.append(im.resize((720, 564), Image.LANCZOS))
    both = [a + b for a, b in zip(ms[::2], ms[1::2] + [0])]
    strip = Image.new('RGB', (720 * 3, 564))
    for i, f in enumerate((gif[0], gif[len(gif) // 3], gif[len(gif) // 2])):
        strip.paste(f, (720 * i, 0))
    pal = strip.quantize(255, method=Image.Quantize.MEDIANCUT)
    q = [f.quantize(palette=pal, dither=Image.Dither.FLOYDSTEINBERG) for f in gif]
    q[0].save(os.path.join(OUT, 'pinch.gif'), save_all=True, append_images=q[1:], duration=both, loop=0, optimize=True)
    print('gif', os.path.getsize(os.path.join(OUT, 'pinch.gif')) // 1024, 'KB')


# ------------------------------------------------------------------ smaller loops

def cursor(im, x, y):
    s = 4
    c = Image.new('RGBA', (34 * s, 46 * s), (0, 0, 0, 0))
    p = [(4, 3), (4, 33), (11.5, 26.5), (16.5, 38), (21.5, 35.8), (16.6, 24.6), (26.5, 24.4)]
    d = ImageDraw.Draw(c)
    d.polygon([(a * s, b * s) for a, b in p], fill=(255, 255, 255, 255))
    d.line([(a * s, b * s) for a, b in p + p[:2]], fill=(20, 18, 34, 255), width=int(2.2 * s), joint='curve')
    c = c.resize((34, 46), Image.LANCZOS)
    im.paste(c, (int(x) - 4, int(y) - 3), c)


def loop(name, frames, ms, box=(0, 0, 1920, 1080), width=960):
    size = (width, width * (box[3] - box[1]) // (box[2] - box[0]))
    mask = rounded(size, 18)
    out = []
    for f in frames:
        f = f.crop(box).resize(size, Image.LANCZOS)
        f.putalpha(mask)
        out.append(f)
    path = os.path.join(OUT, name + '.webp')
    out[0].save(path, save_all=True, append_images=out[1:], duration=ms, loop=0, **WEB)
    print(name, len(out), 'frames', os.path.getsize(path) // 1024, 'KB')


def drag():
    f = reel('drag')
    at = lambda i: (155 + (i % 7 + .5) * 230, 146 + (i // 7 + .42) * 166)
    a, b = at(16), at(11)
    for i, im in enumerate(f):
        k = 0 if i < 11 else (1 - math.cos(math.pi * (i - 10) / 24)) / 2 if i < 35 else 1
        cursor(im, a[0] + (b[0] - a[0]) * k, a[1] + (b[1] - a[1]) * k - math.sin(math.pi * k) * 26)
    loop('drag', f, [500] + [33] * (len(f) - 2) + [1100], (360, 130, 1560, 805))


def still(src, dst, width=1600, box=(0, 0, 1920, 1080)):
    im = load(src).crop(box)
    im = im.resize((width, width * im.height // im.width), Image.LANCZOS)
    im.putalpha(rounded(im.size, 24))
    im.save(os.path.join(OUT, dst), quality=90, method=6)


def walls():
    """Three wallpapers, one picture: the glass takes the colour of whatever is behind it."""
    w, h = 1600, 900
    ims = [load(n).resize((w, h), Image.LANCZOS) for n in ('grid-glacier.png', 'grid.png', 'grid-meadow.png')]
    out, ss, lean = ims[0].copy(), 2, 90
    for i in (1, 2):
        x = w * i // 3
        m = Image.new('L', (w * ss, h * ss), 0)
        ImageDraw.Draw(m).polygon([((x + lean) * ss, 0), (w * ss, 0), (w * ss, h * ss), ((x - lean) * ss, h * ss)], fill=255)
        out.paste(ims[i], (0, 0), m.resize((w, h), Image.LANCZOS))
        line = Image.new('RGBA', (w * ss, h * ss), (0, 0, 0, 0))
        ImageDraw.Draw(line).line([((x + lean) * ss, 0), ((x - lean) * ss, h * ss)], fill=(255, 255, 255, 150), width=3)
        line = line.resize((w, h), Image.LANCZOS)
        out.paste(line, (0, 0), line)
    out.putalpha(rounded((w, h), 24))
    out.save(os.path.join(OUT, 'glass.webp'), quality=90, method=6)


def social():
    w, h = 1280, 640
    im = vertical((w, h), (48, 36, 92), (14, 12, 28))
    glow = Image.new('L', (w, h), 0)
    ImageDraw.Draw(glow).ellipse((560, 40, 1400, 720), fill=130)
    im.paste((150, 80, 230), (0, 0), glow.filter(ImageFilter.GaussianBlur(110)))
    shot = load('grid.png').resize((1010, 568), Image.LANCZOS)
    card = Image.new('RGBA', (1010, 568))
    card.paste(shot, (0, 0), rounded((1010, 568), 24))
    sh = Image.new('L', (w, h), 0)
    ImageDraw.Draw(sh).rounded_rectangle((560, 60, 1570, 628), 24, fill=150)
    im.paste((6, 4, 16), (0, 14), sh.filter(ImageFilter.GaussianBlur(28)))
    im.paste(card, (560, 48), card)
    fade = Image.linear_gradient('L').rotate(90).resize((170, h))
    logo = Image.open(os.path.join(OUT, 'logo.png')).convert('RGBA').resize((132, 132), Image.LANCZOS)
    im.paste(logo, (70, 128), logo)
    d = ImageDraw.Draw(im)
    d.text((74, 276), 'Pinchdeck', font=font(82, True), fill='white')
    d.text((78, 388), 'Launchpad for Windows.', font=font(34), fill=(226, 216, 255))
    d.text((78, 434), 'Every app, one pinch away.', font=font(34), fill=(178, 164, 222))
    im.save(os.path.join(OUT, 'social.png'), optimize=True)


def button(text, dst):
    """The download button of the README, in the colours of the setup window."""
    s, h, pad = 2, 112, 64                                        # drawn twice as large, shown at half size
    f = font(40, True)
    tw = int(f.getlength(text))
    w = tw + pad * 2 + 62
    stops = [(0, (122, 92, 255)), (.55, (199, 80, 232)), (1, (255, 112, 146))]
    strip = Image.new('RGB', (w, 1))
    for x in range(w):
        k = x / (w - 1)
        (p, a), (q, b) = next((l, r) for l, r in zip(stops, stops[1:]) if k <= r[0])
        strip.putpixel((x, 0), tuple(int(m + (n - m) * (k - p) / (q - p)) for m, n in zip(a, b)))
    im = strip.resize((w, h)).convert('RGBA')
    d = ImageDraw.Draw(im)
    x, y = pad - 6, h // 2
    d.line([(x + 18, y - 22), (x + 18, y + 8)], fill='white', width=6)
    d.line([(x + 4, y - 5), (x + 18, y + 9), (x + 32, y - 5)], fill='white', width=6, joint='curve')
    d.line([(x + 1, y + 23), (x + 35, y + 23)], fill='white', width=6)
    d.text((pad + 56, h // 2), text, font=f, fill='white', anchor='lm')
    im.putalpha(rounded((w, h), 30))
    im.save(os.path.join(OUT, dst), optimize=True)
    print(dst, im.size)


if __name__ == '__main__':
    os.makedirs(OUT, exist_ok=True)
    pinch()
    f = reel('search')
    loop('search', f, [500] + [33] * (len(f) - 2) + [1300], (80, 0, 1280, 675))
    drag()
    f = reel('new')
    loop('new-app', f, [700] + [33] * (len(f) - 2) + [1600], (80, 0, 1280, 675))
    still('settings.png', 'settings.webp', 1680, (400, 225, 1520, 855))
    still('apps.png', 'apps.webp', 1200, (380, 150, 1540, 930))
    still('grid.png', 'grid.webp', 1920)
    walls()
    for p in ('install', 'done'):
        Image.open(os.path.join(SRC, 'setup-%s-en.png' % p)).convert('RGBA').resize((810, 900), Image.LANCZOS).save(os.path.join(OUT, 'setup-%s.webp' % p), quality=90, method=6)
    social()
    button('Download for Windows', 'download.png')
    button('Скачать для Windows', 'download-ru.png')
