# Draws Assets/Meridian.ico: the bar's globe with one meridian, ink ground, paper lines, the meridian in the accent.
import sys
from PIL import Image, ImageDraw

INK, PAPER, NOON = (16, 20, 22, 255), (232, 237, 237, 255), (245, 176, 74, 255)
OVER = 8


def bezier(p0, p1, p2, p3, n=60):
    for i in range(n + 1):
        t = i / n
        u = 1 - t
        yield tuple(u**3 * a + 3 * u * u * t * b + 3 * u * t * t * c + t**3 * d for a, b, c, d in zip(p0, p1, p2, p3))


def draw(size):
    big = size * OVER
    image = Image.new("RGBA", (big, big), (0, 0, 0, 0))
    pen = ImageDraw.Draw(image)
    pen.rounded_rectangle((0, 0, big - 1, big - 1), radius=big * 0.2, fill=INK)
    # The mark is drawn on a 24 grid; small sizes need it larger and heavier to be read.
    small = size <= 32
    unit = big / (25 if small else 30)
    line = max(1.6 * unit, (1.7 if small else 1.0) * OVER)
    at = lambda x, y: (big / 2 + (x - 12) * unit, big / 2 + (y - 12) * unit)
    r = 9 * unit + line / 2
    pen.ellipse((big / 2 - r, big / 2 - r, big / 2 + r, big / 2 + r), outline=PAPER, width=round(line))
    curve = [at(*p) for p in bezier((12, 3), (17.2, 7.6), (17.2, 16.4), (12, 21))]
    pen.line(curve, fill=NOON, width=round(line), joint="curve")
    if not small:
        for top, bottom in ((1, 3), (21, 23)):
            (x, y0), (_, y1) = at(12, top), at(12, bottom)
            pen.rectangle((x - line / 2, y0, x + line / 2, y1), fill=NOON)
    return image.resize((size, size), Image.LANCZOS)


sizes = [16, 20, 24, 32, 40, 48, 64, 128, 256]
images = [draw(s) for s in sizes]
images[-1].save(sys.argv[1], format="ICO", append_images=images[:-1], sizes=[(s, s) for s in sizes])
sheet = Image.new("RGBA", (sum(sizes) + 10 * (len(sizes) + 1), 276), (128, 128, 128, 255))
x = 10
for im in images:
    sheet.alpha_composite(im, (x, 10))
    x += im.width + 10
sheet.save(sys.argv[2])
