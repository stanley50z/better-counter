"""Builds the Workshop cover options and gallery images from the captures in assets/.

    uv run --with pillow python docs/workshop/make_images.py

The captures come from `python tests/run_e2e.py --demo`, which stages each scene in a throwaway game at
3840x2160 on the Simplified Chinese interface. assets/06-settings.png is a capture of the mod's settings
panel in the Mods menu. Boxes below are in the coordinates of a 2576-wide view of those captures.
"""

from pathlib import Path

from PIL import Image, ImageDraw, ImageEnhance, ImageFilter, ImageFont

HERE = Path(__file__).resolve().parent
ASSETS = HERE / "assets"
W, H = 1280, 720
VIEW = 3840 / 2576  # capture pixels per view pixel

ACCENT = (242, 184, 75)
OUTLINE = (24, 20, 16)
TEXT = (245, 242, 235)
FONT = "C:/Windows/Fonts/seguibl.ttf"
FONT_ZH = "C:/Windows/Fonts/msyhbd.ttc"

# Regions shared by every tablet capture.
TABLET = (1703, 313, 2331, 1133)
COUNTER = (886, 700, 1690, 878)
STORAGE = (768, 982, 1806, 1418)
STORAGE_TOP = (768, 982, 1696, 1166)
FILL = (1741, 1025, 1862, 1062)
UNDO = (1875, 1025, 1997, 1062)
TYPES = (1760, 498, 2290, 538)
TOTALS = (1752, 908, 2284, 1004)


def load(name):
    return Image.open(ASSETS / (name + ".png")).convert("RGB")


def cut(image, box):
    return image.crop(tuple(round(v * VIEW) for v in box))


def backdrop(image):
    """The whole shop, blurred and darkened, as on the other listings."""
    base = image.resize((W, H), Image.LANCZOS).filter(ImageFilter.GaussianBlur(9))
    return ImageEnhance.Brightness(base).enhance(0.38)


def fit(image, width=None, height=None):
    scale = width / image.width if width else height / image.height
    size = (round(image.width * scale), round(image.height * scale))
    return image.resize(size, Image.LANCZOS if scale < 1 else Image.NEAREST)


def place(canvas, image, x, y, ring=False):
    """Paste with a soft shadow. Returns the pasted box."""
    shadow = Image.new("RGBA", canvas.size, (0, 0, 0, 0))
    ImageDraw.Draw(shadow).rectangle((x + 6, y + 8, x + image.width + 6, y + image.height + 8), fill=(0, 0, 0, 150))
    canvas.alpha_composite(shadow.filter(ImageFilter.GaussianBlur(8)))
    canvas.paste(image, (x, y))
    box = (x, y, x + image.width, y + image.height)
    if ring:
        outline(canvas, box)
    return box


def outline(canvas, box, pad=5, width=5):
    draw = ImageDraw.Draw(canvas)
    x0, y0, x1, y1 = box
    draw.rectangle((x0 - pad - 2, y0 - pad - 2, x1 + pad + 2, y1 + pad + 2), outline=OUTLINE, width=width + 4)
    draw.rectangle((x0 - pad, y0 - pad, x1 + pad, y1 + pad), outline=ACCENT, width=width)


def inside(box, part, source):
    """Where a region of the capture lands once its source region is pasted at box."""
    scale = (box[2] - box[0]) / (source[2] - source[0])
    return tuple(round(box[i % 2] + (part[i] - source[i % 2]) * scale) for i in range(4))


def label(canvas, x, y, english, chinese, size=40, anchor="la"):
    draw = ImageDraw.Draw(canvas)
    font = ImageFont.truetype(FONT, size)
    draw.text((x, y), english, font=font, fill=TEXT, stroke_width=5, stroke_fill=OUTLINE, anchor=anchor)
    font_zh = ImageFont.truetype(FONT_ZH, round(size * 0.72))
    draw.text((x, y + round(size * 1.28)), chinese, font=font_zh, fill=ACCENT, stroke_width=4, stroke_fill=OUTLINE, anchor=anchor)


def arrow(canvas, start, end, bend=0.25):
    """A curved gold arrow with a dark edge. Bend is the bow as a share of the length."""
    x0, y0 = start
    x1, y1 = end
    mx, my = (x0 + x1) / 2, (y0 + y1) / 2
    cx, cy = mx - (y1 - y0) * bend, my + (x1 - x0) * bend
    points = []
    for step in range(41):
        t = step / 40
        points.append(((1 - t) ** 2 * x0 + 2 * (1 - t) * t * cx + t * t * x1,
                       (1 - t) ** 2 * y0 + 2 * (1 - t) * t * cy + t * t * y1))
    tail = points[-5]
    dx, dy = x1 - tail[0], y1 - tail[1]
    length = (dx * dx + dy * dy) ** 0.5 or 1
    ux, uy = dx / length, dy / length
    base = (x1 - ux * 30, y1 - uy * 30)
    head = [(x1 + ux * 6, y1 + uy * 6), (base[0] - uy * 19, base[1] + ux * 19), (base[0] + uy * 19, base[1] - ux * 19)]
    # A few points are enough. Many points in a straight run leave gaps at the joints.
    body = [p for p in points[::4] if (p[0] - x1) ** 2 + (p[1] - y1) ** 2 > 26 ** 2] + [base]
    if abs(bend) < 0.01:
        body = [start, base]
    draw = ImageDraw.Draw(canvas)
    draw.line(body, fill=OUTLINE, width=17, joint="curve")
    draw.polygon([(px + ox, py + oy) for px, py in head for ox, oy in [(0, 0)]], fill=OUTLINE, outline=OUTLINE, width=9)
    draw.line(body, fill=ACCENT, width=9, joint="curve")
    draw.polygon(head, fill=ACCENT)


def title(canvas, x, y):
    draw = ImageDraw.Draw(canvas)
    font = ImageFont.truetype(FONT, 92)
    draw.text((x, y), "Better", font=font, fill=TEXT, stroke_width=6, stroke_fill=OUTLINE)
    draw.text((x, y + 104), "Counter", font=font, fill=TEXT, stroke_width=6, stroke_fill=OUTLINE)
    draw.text((x, y + 238), "卖货优化", font=ImageFont.truetype(FONT_ZH, 76), fill=TEXT, stroke_width=6, stroke_fill=OUTLINE)
    draw.rectangle((x, y + 356, x + 140, y + 366), fill=ACCENT)


def save(canvas, name):
    canvas.convert("RGB").save(HERE / name, optimize=True)
    print(name, (HERE / name).stat().st_size // 1024, "KB")


def canvas_for(image):
    return backdrop(image).convert("RGBA")


def covers():
    before, after = load("01-before"), load("01-after")
    # A: goods rise from storage to the counter.
    canvas = canvas_for(after)
    counter = place(canvas, fit(cut(after, COUNTER), width=620), 60, 150)
    storage = place(canvas, fit(cut(before, STORAGE_TOP), width=620), 60, 440)
    for x in (190, 370, 550):
        arrow(canvas, (x, storage[1] - 8), (x, counter[3] + 16), bend=0.12)
    title(canvas, 760, 150)
    save(canvas, "cover-a.png")
    # B: the tablet with its Fill button.
    canvas = canvas_for(after)
    tablet = place(canvas, fit(cut(after, TABLET), height=640), 170, 40)
    button = inside(tablet, FILL, TABLET)
    outline(canvas, button, pad=6, width=6)
    arrow(canvas, (70, 400), (button[0] - 20, button[1] + 14), bend=0.3)
    title(canvas, 760, 150)
    save(canvas, "cover-b.png")
    # C: an empty counter, then a full one.
    canvas = canvas_for(after)
    empty = place(canvas, fit(cut(before, COUNTER), width=600), 60, 120)
    full = place(canvas, fit(cut(after, COUNTER), width=600), 60, 430)
    arrow(canvas, (360, empty[3] + 14), (360, full[1] - 16), bend=0.0)
    draw = ImageDraw.Draw(canvas)
    draw.text((400, (empty[3] + full[1]) // 2), "Fill", font=ImageFont.truetype(FONT, 54), fill=ACCENT,
              stroke_width=5, stroke_fill=OUTLINE, anchor="lm")
    title(canvas, 760, 150)
    save(canvas, "cover-c.png")


def gallery():
    before, after = load("01-before"), load("01-after")
    # 01: one Fill.
    canvas = canvas_for(after)
    storage = place(canvas, fit(cut(before, STORAGE_TOP), width=560), 40, 470, ring=True)
    counter = place(canvas, fit(cut(after, COUNTER), width=560), 40, 150, ring=True)
    arrow(canvas, (320, storage[1] - 14), (320, counter[3] + 22), bend=0.0)
    tablet = place(canvas, fit(cut(after, TABLET), height=600), 800, 60)
    outline(canvas, inside(tablet, FILL, TABLET), pad=5)
    outline(canvas, inside(tablet, TOTALS, TABLET), pad=4)
    label(canvas, 40, 30, "One click fills the counter", "一键上架，凑满顾客预算", 38)
    save(canvas, "01-fill.png")

    # 02: passes.
    shot = load("02-passes")
    canvas = canvas_for(shot)
    counter = place(canvas, fit(cut(shot, COUNTER), width=620), 40, 160, ring=True)
    tablet = place(canvas, fit(cut(shot, TABLET), height=600), 800, 60)
    waiting = (1756, 853, 2280, 885)
    note = inside(tablet, waiting, TABLET)
    outline(canvas, note, pad=4)
    zoom = place(canvas, fit(cut(shot, waiting), width=690), 40, 390, ring=True)
    arrow(canvas, (zoom[2] - 60, zoom[3] + 14), (note[0] - 16, note[1] + 14), bend=0.35)
    label(canvas, 40, 40, "Too much for one counter?", "柜台放不下？", 40)
    label(canvas, 40, 500, "The rest goes up after each sale", "每卖出一批，下一批自动上架", 34)
    save(canvas, "02-passes.png")

    # 03: type ranking.
    shot = load("03-types-after")
    canvas = canvas_for(shot)
    tablet = place(canvas, fit(cut(shot, TABLET), height=600), 800, 60)
    chips = inside(tablet, TYPES, TABLET)
    outline(canvas, chips, pad=4)
    counter = place(canvas, fit(cut(shot, COUNTER), width=640), 40, 430, ring=True)
    zoom = place(canvas, fit(cut(shot, TYPES), width=640), 40, 200, ring=True)
    arrow(canvas, (zoom[2] + 12, zoom[1] + 24), (chips[0] - 14, chips[1] + 10), bend=-0.2)
    label(canvas, 40, 40, "Click a type to sell it first", "点击类别标签，决定先卖哪一类", 38)
    label(canvas, 40, 300, "Tools, then materials", "先卖工具，再卖材料", 32)
    save(canvas, "03-types.png")

    # 04: replace.
    shot = load("04-replace")
    canvas = canvas_for(shot)
    tablet = place(canvas, fit(cut(shot, TABLET), height=640), 620, 40)
    rows = inside(tablet, (1762, 562, 2270, 760), TABLET)
    outline(canvas, rows, pad=4)
    outline(canvas, inside(tablet, UNDO, TABLET), pad=5)
    arrow(canvas, (480, 250), (rows[0] - 16, rows[1] + 60), bend=0.2)
    arrow(canvas, (470, 560), (tablet[0] - 14, inside(tablet, UNDO, TABLET)[1] + 14), bend=-0.2)
    label(canvas, 40, 150, "Swap one item", "单件替换，差价一目了然", 42)
    label(canvas, 40, 470, "Undo any step", "随时撤销", 42)
    save(canvas, "04-replace.png")

    # 05: sources.
    opened, filled = load("05-before"), load("05-after")
    canvas = canvas_for(filled)
    counter = place(canvas, fit(cut(filled, COUNTER), width=600), 640, 290, ring=True)
    bag = place(canvas, fit(cut(opened, (315, 225, 612, 575)), height=210), 60, 40, ring=True)
    recycler = place(canvas, fit(cut(opened, (1093, 680, 1440, 975)), height=210), 60, 290, ring=True)
    tool = place(canvas, fit(cut(opened, (315, 1030, 612, 1290)), height=160), 60, 540, ring=True)
    arrow(canvas, (bag[2] + 12, 140), (counter[0] + 250, counter[1] - 18), bend=-0.22)
    arrow(canvas, (recycler[2] + 12, 395), (counter[0] - 18, counter[1] + 70), bend=0.0)
    arrow(canvas, (tool[2] + 12, 620), (counter[0] + 60, counter[3] + 18), bend=0.22)
    label(canvas, 660, 60, "Bags, machine outputs", "背包、机器产出格", 34)
    label(canvas, 660, 500, "and Junker tools", "废料客工具，都能取货", 34)
    save(canvas, "05-sources.png")

    # 06: settings.
    shot = Image.open(ASSETS / "06-settings.png").convert("RGB")
    canvas = backdrop(shot).convert("RGBA")
    panel = shot.crop((930, 120, 2910, 2040))
    place(canvas, fit(panel, height=660), (W - round(1980 * 660 / 1920)) // 2, 30)
    save(canvas, "06-counter-settings.png")


if __name__ == "__main__":
    covers()
    gallery()
