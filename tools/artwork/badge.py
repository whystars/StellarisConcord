# SPDX-License-Identifier: GPL-3.0-only
"""Draw the SMT compass star and orbital sweep at the target pixel density."""
from pathlib import Path
from struct import pack
import io
import numpy as np
from PIL import Image, ImageColor, ImageDraw

assets = Path(__file__).resolve().parents[2] / 'Desktop' / 'Assets'
sizes = (16, 20, 24, 28, 32, 36, 40, 44, 48, 56, 60, 64, 72, 80, 96, 128, 160, 192, 224, 256)
# Keep the same white silhouette on both taskbars. Lift the graphite
# slightly at night so the tile stays distinct from a dark taskbar.
GRAPHITE = ('#48484E', '#323238')
GRAPHITE_NIGHT = ('#525258', '#3E3E44')
PAPER = '#FFFFFF'


def design(n):
    """Paths in a 100-unit square, with optical corrections for small icons."""
    small = max(0., min(1., (56 - n) / 36))
    cx, cy = 48., 48.5
    if n <= 32:
        # Put the thin axis on a pixel centre.
        cx = cy = (n / 2 - .5) * 100 / n
    w = 3.25 + small * 1.35
    core = 5.35 + 1.8 * small
    ray = 9.8 + small * 1.4
    ew = 26.5 - 4.5 * small
    ns = 34 + 4 * small
    quarter = [(ew, 0), (core, w), (ray, ray), (w, core)]
    if n <= 20:
        quarter = [(ew, 0), (w + 1.0, w + 1.0)]
    star = []
    for j in range(4):
        for i, (x, y) in enumerate(quarter):
            if i == 0 and j % 2:
                x = ns
            for _ in range(j):
                x, y = -y, x
            star.append((cx + x, cy + y))
    # Two tapered, open arcs. Only the lower one crosses the south ray.
    left = [(26 - 7*small, 52.7 - 1.2*small),
            (2, 63), (-10, 90 + 10*small), (64 + 5*small, 61.6 - 2*small),
            (22, 72 - small*1.2), (1 + small*4, 70 - 2*small), (26 - 7*small, 52.7 - 1.2*small)]
    right = [(65 - 2*small, 36 - 4*small),
             (88 - 5*small, 34 - 2*small), (96 - 4*small, 44 - 3*small), (53, 62.9 + small*1.9),
             (104 + small*3, 47), (101 + small*3, 26 - 7*small), (65 - 2*small, 36 - 4*small)]
    sparks = [(16, 43, 4.6), (63, 28, 3.5), (73, 67, 3.6), (26, 34, 2.75)]
    if n < 24:
        sparks = []
    elif n <= 32:
        sparks = [(14.6, 39.6, 5), (60.4, 22.9, 4.2)]
    elif n < 48:
        sparks = sparks[:3]
    polys = [star]
    for x, y, r in sparks:
        r += small*.45
        a = r*.33
        polys.append([(x,y-r), (x+a,y-a), (x+r*.92,y), (x+a,y+a),
                      (x,y+r), (x-a,y+a), (x-r*.92,y), (x-a,y-a)])
    return [left,right], polys


def corners():
    # Smooth the transition from straight sides into the rounded corners.
    return [(0, 31), (0, 9), (9, 0), (31, 0), (69, 0), (91, 0), (100, 9), (100, 31),
            (100, 69), (100, 91), (91, 100), (69, 100), (31, 100), (9, 100), (0, 91), (0, 69)]


def render(n, palette=GRAPHITE):
    """Keep all edge pixels the exact tile color. Antialias the alpha separately."""
    scale = max(4, min(56, round(900 / n)))
    side = n * scale
    tile = Image.new('L', (side, side))
    mark = Image.new('L', (side, side))
    t = np.linspace(0., 1., max(100, side // 4))[:,None]
    basis = np.hstack(((1-t)**3, 3*t*(1-t)**2, 3*t*t*(1-t), t**3))
    def paint(mask, pts):
        xy = np.asarray(pts) * (side / 100)
        ImageDraw.Draw(mask).polygon([tuple(pt) for pt in xy], 255)
    outline = np.array(corners()).reshape(4,4,2)
    paint(tile, np.vstack([basis @ pts for pts in outline]))
    curves, polys = design(n)
    for pts in curves:
        paint(mark, np.vstack([basis @ pts[:4], basis @ pts[3:]]))
    for pts in polys:
        paint(mark, pts)
    top, bottom = map(ImageColor.getrgb, palette)
    rows = np.rint(np.linspace(top, bottom, n)).astype('uint8')
    image = Image.fromarray(np.repeat(rows[:, None, :], n, axis=1))
    image.paste(PAPER, (0, 0, n, n), mark.resize((n, n), Image.Resampling.BOX))
    image.putalpha(tile.resize((n,n), Image.Resampling.BOX))
    return image


def vector_mark():
    def points(path):
        return ' '.join(f'{x:g} {y:g}' for x, y in path)

    outline = np.array(corners()).reshape(4, 4, 2)
    tile = 'M' + ' L'.join(f'{points(segment[:1])} C{points(segment[1:])}'
                           for segment in outline)
    curves, polys = design(256)
    layers = [f'<path d="M{points(p[:1])} C{points(p[1:])} Z"/>' for p in curves]
    layers += [f'<polygon points="{points(p)}"/>' for p in polys]
    return '\n'.join([
        '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 100 100">',
        '  <title>Stellaris Multiplayer Toolkit</title>',
        '  <defs>',
        '    <linearGradient id="graphite" x1="0" y1="0" x2="0" y2="1">',
        f'      <stop offset="0" stop-color="{GRAPHITE[0]}"/>',
        f'      <stop offset="1" stop-color="{GRAPHITE[1]}"/>',
        '    </linearGradient>',
        '  </defs>',
        f'  <path fill="url(#graphite)" d="{tile} Z"/>',
        f'  <g fill="{PAPER}">',
        *['    ' + layer for layer in layers],
        '  </g>', '</svg>', ''
    ])


def write_icon(filename, palette):
    # Windows uses different sizes on the desktop, taskbar and caption.
    images = []
    for n in sizes:
        buf = io.BytesIO()
        render(n, palette).save(buf, format='PNG', compress_level=9)
        images.append(buf.getvalue())
    offset = 6 + 16*len(images)
    with (assets / filename).open('wb') as ico:
        ico.write(pack('<HHH', 0, 1, len(images)))
        for n, blob in zip(sizes, images):
            ico.write(pack('<BBBBHHII', n%256, n%256, 0, 0, 1, 32, len(blob), offset))
            offset += len(blob)
        for blob in images:
            ico.write(blob)


def save():
    (assets/'smt.svg').write_text(vector_mark(), encoding='utf-8', newline='\n')
    write_icon('smt.ico', GRAPHITE)
    write_icon('smt-night.ico', GRAPHITE_NIGHT)
    render(512).save(assets/'icon.png')
    render(256).save(assets/'logo-day.png')
    render(256, GRAPHITE_NIGHT).save(assets/'logo-night.png')

    # The welcome image uses the same sunlit limb as the WPF fingerprint.
    wizard=Image.new("RGB",(492,942),"#302440")
    art=Image.open(assets/"night.png").convert("RGBA").resize((1370,484),Image.Resampling.LANCZOS)
    fade=np.minimum(1,np.minimum(np.arange(484),483-np.arange(484))/95)
    art.putalpha(Image.fromarray((np.asarray(art.getchannel('A'))*fade[:,None]).astype("uint8")))
    wizard.paste(art,(-695,266),art)
    logo=render(122, GRAPHITE_NIGHT)
    wizard.paste(logo,(185,92),logo)
    dest=assets.parents[1]/"packaging"
    wizard.save(dest/"wizard.bmp")
    icon=Image.new('RGB',(165,165),'white')
    logo=render(139)
    icon.paste(logo,(13,13),logo)
    icon.save(dest/"wizard-small.bmp")


def sheet():
    canvas = Image.new('RGB', (768, 216), '#E7E4F2')
    ImageDraw.Draw(canvas).rectangle((384, 0, 768, 216), fill='#292932')
    for i, palette in enumerate((GRAPHITE, GRAPHITE_NIGHT)):
        for x, y, n in [(28, 32, 152), (213, 54, 16), (246, 52, 20),
                        (283, 50, 24), (324, 46, 32), (218, 111, 40), (290, 99, 64)]:
            icon = render(n, palette)
            canvas.paste(icon, (x + i * 384, y), icon)
    canvas.save(Path(__file__).parent / 'icon-check.png')


if __name__ == '__main__':
    import sys
    if '--proof' not in sys.argv:
        save()
    sheet()
