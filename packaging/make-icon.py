"""
The MarkdownViewer+ icon: one white mark on the program's colour with a "+" in it, as every "+" program has.
The same outputs and sizes as Accessibility+'s make-icon.py.

    python packaging/make-icon.py                  writes everything, with DESIGN below
    python packaging/make-icon.py --options FILE   one picture of all the designs, to choose from

Writes src/MarkdownViewerPlus.App/MarkdownViewerPlus.ico, packaging/Assets/*.png (the MSIX tiles) and
resources/images/ (the masters, and Partner Center's 300 x 300 logo).

Every measure is a fraction of the tile, and each size is drawn at its own size. At 32 pixels and below the marks are
simpler and bolder.
"""
import os
import sys
from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
IMAGES = os.path.join(ROOT, 'resources', 'images')
ASSETS = os.path.join(ROOT, 'packaging', 'Assets')
ICO = os.path.join(ROOT, 'src', 'MarkdownViewerPlus.App', 'MarkdownViewerPlus.ico')

DESIGN = 'arrow'
PLUM = (91, 42, 134)        # #5B2A86 - white on it is about 9.6:1
WHITE = (255, 255, 255)
AMBER = (245, 158, 11)
S = 4                       # supersampling
FONT = os.path.join(os.environ.get('WINDIR', r'C:\Windows'), 'Fonts', 'segoeuib.ttf')
MAX_BYTES = 204800          # the certification kit's limit for logo images


def plus(d, u, cx, cy, arm, thick, fill=AMBER):
    r = u * thick / 3
    d.rounded_rectangle([u * (cx - arm), u * (cy - thick), u * (cx + arm), u * (cy + thick)], radius=r, fill=fill)
    d.rounded_rectangle([u * (cx - thick), u * (cy - arm), u * (cx + thick), u * (cy + arm)], radius=r, fill=fill)


def letter_m(d, u, x0, y0, x1, y1, w, fill):
    """An M with straight sides, from the box's corners; w is the width of a stroke."""
    x0, y0, x1, y1, w = (u * v for v in (x0, y0, x1, y1, w))
    c = (x0 + x1) / 2
    v = y0 + (y1 - y0) * .72
    d.polygon([(x0, y1), (x0, y0), (x0 + w, y0), (c, v - w * 1.15), (x1 - w, y0), (x1, y0), (x1, y1), (x1 - w, y1),
               (x1 - w, y0 + w * 1.55), (c, v + w * .35), (x0 + w, y0 + w * 1.55), (x0 + w, y1)], fill=fill)


def page(d, u, size):
    """A page with a folded corner and an M on it: a Markdown file, finished."""
    small = size <= 32
    l, t, r, b = (.17, .10, .73, .92) if small else (.21, .13, .73, .89)
    f = .19 if small else .17
    d.polygon([(u * x, u * y) for x, y in [(l, t), (r - f, t), (r, t + f), (r, b), (l, b)]], fill=WHITE)
    if small:
        letter_m(d, u, l + .09, .42, r - .09, .76, .105, PLUM)
        plus(d, u, .80, .22, .17, .062)
        return
    d.polygon([(u * x, u * y) for x, y in [(r - f, t), (r - f, t + f), (r, t + f)]], fill=(214, 200, 230))
    letter_m(d, u, l + .10, .38, r - .10, .63, .072, PLUM)
    for i, end in enumerate((r - .10, r - .20)):
        y = .71 + i * .075
        d.rounded_rectangle([u * (l + .10), u * y, u * end, u * (y + .032)], radius=u * .016, fill=(178, 152, 206))
    plus(d, u, .815, .20, .115, .036)


def arrow(d, u, size):
    """The Markdown sign everyone knows, an M and a down arrow, with the plus."""
    small = size <= 32
    w = .115 if small else .092
    letter_m(d, u, .10, .36, .54, .78, w, WHITE)
    x, half = .74, .058 if small else .046
    d.rectangle([u * (x - half), u * .42, u * (x + half), u * .62], fill=WHITE)
    d.polygon([(u * (x - .15), u * .58), (u * (x + .15), u * .58), (u * x, u * .78)], fill=WHITE)
    plus(d, u, .80, .20, .15 if small else .115, .055 if small else .036)


def hashes(d, u, size):
    """The # that starts every Markdown heading, with lines of text below it."""
    small = size <= 32
    w = u * (.095 if small else .072)
    for x in (.33, .53):
        d.line([(u * (x + .035), u * .16), (u * (x - .035), u * .62)], fill=WHITE, width=int(w))
    for y in (.30, .48):
        d.rounded_rectangle([u * .19, u * y - w / 2, u * .67, u * y + w / 2], radius=w / 3, fill=WHITE)
    for y, end in ((.75, .80),) if small else ((.72, .81), (.82, .62)):
        d.rounded_rectangle([u * .19, u * y, u * end, u * (y + (.10 if small else .05))], radius=u * .02, fill=(214, 200, 230))
    plus(d, u, .81, .21, .15 if small else .115, .055 if small else .036)


DESIGNS = {'page': page, 'arrow': arrow, 'hash': hashes}


def tile(size, rounded=False, bg=True, design=DESIGN):
    big = size * S
    img = Image.new('RGBA', (big, big), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    if bg:
        d.rounded_rectangle([0, 0, big - 1, big - 1], radius=int(big * .18) if rounded else 0, fill=PLUM)
    DESIGNS[design](d, big, size)
    return img.resize((size, size), Image.LANCZOS)


def logo(size):
    """The mark above the name."""
    base = Image.new('RGBA', (size, size), PLUM + (255,))
    base.alpha_composite(tile(int(size * .74), bg=False), (int(size * .13), int(size * .02)))
    ImageDraw.Draw(base).text((size / 2, size * .86), 'MarkdownViewer+', font=ImageFont.truetype(FONT, int(size * .105)), fill=WHITE, anchor='mm')
    return base


def fit(src, w, h):
    s = min(w / src.width, h / src.height)
    im = src.resize((max(1, round(src.width * s)), max(1, round(src.height * s))), Image.LANCZOS)
    out = Image.new('RGBA', (w, h), PLUM + (255,))
    out.alpha_composite(im, ((w - im.width) // 2, (h - im.height) // 2))
    return out


def wide(w, h):
    out = Image.new('RGBA', (w, h), PLUM + (255,))
    g = int(h * .8)
    out.alpha_composite(tile(g, bg=False), (int(w * .03), (h - g) // 2))
    ImageDraw.Draw(out).text((int(w * .03) + g + int(h * .04), h / 2), 'MarkdownViewer+', font=ImageFont.truetype(FONT, int(h * .118)), fill=WHITE, anchor='lm')
    return out


def save(img, path):
    img.save(path, optimize=True)
    for colors in (256, 128, 64):
        if os.path.getsize(path) <= MAX_BYTES:
            return
        img.quantize(colors=colors, method=Image.FASTOCTREE).save(path, optimize=True)


def options(path):
    """Each design large and at the sizes of File Explorer and the taskbar, on light and dark."""
    f = ImageFont.truetype(FONT, 22)
    sheet = Image.new('RGBA', (3 * 330, 440), (255, 255, 255, 255))
    d = ImageDraw.Draw(sheet)
    d.rectangle([0, 370, sheet.width, 440], fill=(32, 32, 32))
    for i, (name, n) in enumerate(zip(DESIGNS, 'ABC')):
        x = 37 + i * 330
        d.text((x, 8), f'{n}: {name}', font=f, fill='black')
        sheet.alpha_composite(tile(256, True, design=name), (x, 40))
        for y in (308, 380):
            at = x
            for s in (48, 32, 24, 16):
                sheet.alpha_composite(tile(s, True, design=name), (at, y + (48 - s) // 2))
                at += s + 18
    sheet.save(path)


def main():
    if '--options' in sys.argv:
        options(sys.argv[sys.argv.index('--options') + 1])
        return
    os.makedirs(IMAGES, exist_ok=True)
    os.makedirs(ASSETS, exist_ok=True)
    tile(1024).save(os.path.join(IMAGES, 'markdownviewer-icon-1024.png'))
    tile(1024, rounded=True).save(os.path.join(IMAGES, 'markdownviewer-icon-rounded-1024.png'))
    tile(300).save(os.path.join(IMAGES, 'StoreLogo-300x300.png'))

    sizes = [16, 20, 24, 32, 40, 48, 64, 256]
    frames = [tile(s, rounded=True) for s in sizes]
    frames[-1].save(ICO, format='ICO', sizes=[(s, s) for s in sizes], append_images=frames[:-1])

    art = logo(1240)
    for name, w, h, draw in (('Square44x44Logo', 44, 44, lambda w, h: tile(w)), ('Square71x71Logo', 71, 71, lambda w, h: tile(w)),
                             ('Square150x150Logo', 150, 150, lambda w, h: tile(w)), ('StoreLogo', 50, 50, lambda w, h: tile(w)),
                             ('Square310x310Logo', 310, 310, lambda w, h: fit(art, w, h)), ('SplashScreen', 620, 300, lambda w, h: fit(art, w, h)),
                             ('Wide310x150Logo', 310, 150, wide)):
        for scale in (100, 125, 150, 200, 400):
            img = draw(round(w * scale / 100), round(h * scale / 100))
            save(img, os.path.join(ASSETS, f'{name}.scale-{scale}.png'))
            if scale == 100:
                save(img, os.path.join(ASSETS, f'{name}.png'))
    for t in (16, 24, 32, 48, 256):
        save(tile(t, True), os.path.join(ASSETS, f'Square44x44Logo.targetsize-{t}.png'))
        save(tile(t, True), os.path.join(ASSETS, f'Square44x44Logo.targetsize-{t}_altform-unplated.png'))
    print('wrote', ICO)


if __name__ == '__main__':
    main()
