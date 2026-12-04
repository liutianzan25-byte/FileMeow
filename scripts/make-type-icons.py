"""Generate FileMeow per-file-type Explorer icons.

Base FileMeow app icon = dark rounded square + document + magnifier.  For file
associations the magnifier would make every type look the same, so the type
icons keep the dark rounded-square brand plate and replace the document with a
large, colorful, type-specific shape.  Each .ico carries 16..256 px frames.

Run:  python scripts/make-type-icons.py
Out:  icons/<family>.ico
"""
import os

from PIL import Image, ImageDraw, ImageFont

OUT_DIR = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "icons")
S = 1024  # supersampled canvas
BASE = "icons"


def font(size: int) -> ImageFont.FreeTypeFont:
    for name in ("arialbd.ttf", "segoeuib.ttf", "msyhbd.ttc"):
        path = os.path.join(os.environ.get("WINDIR", r"C:\Windows"), "Fonts", name)
        if os.path.exists(path):
            try:
                return ImageFont.truetype(path, size)
            except OSError:
                continue
    return ImageFont.load_default()


def rounded(draw, box, radius, fill, outline=None, width=0):
    draw.rounded_rectangle(box, radius=radius, fill=fill, outline=outline, width=width)


def doc_shape(draw, fill, fold):
    """document with a folded top-right corner, 1024 canvas coordinates"""
    body = [(250, 210), (624, 210), (774, 360), (774, 838), (250, 838)]
    draw.polygon(body, fill=fill)
    draw.polygon([(624, 210), (624, 360), (774, 360)], fill=fold)


def white_lines(draw, lines):
    for (x1, y1, x2) in lines:
        draw.rounded_rectangle((x1, y1, x2, y1 + 28), radius=14, fill=(255, 255, 255, 235))


def text(draw, value, size, fill=(255, 255, 255, 245)):
    f = font(size)
    draw.text((512, 548), value, font=f, fill=fill, anchor="mm")


def icon(family: str) -> Image.Image:
    im = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    # brand plate: same dark rounded square as the app icon
    rounded(d, (58, 58, 966, 966), 232, (17, 23, 31, 255))
    rounded(d, (58, 58, 966, 966), 232, None, (44, 62, 78, 255), 8)

    if family in ("word", "markdown", "text", "code", "data", "pdf", "web"):
        colors = {
            "word": (43, 87, 154),
            "markdown": (46, 139, 139),
            "text": (107, 114, 128),
            "code": (124, 77, 255),
            "data": (201, 151, 0),
            "pdf": (179, 11, 0),
            "web": (228, 77, 38),
        }
        base = colors[family]
        fold = tuple(min(255, int(c * 1.35) + 25) for c in base)
        doc_shape(d, base + (255,), fold + (255,))
        if family == "word":
            white_lines(d, [(330, 440, 700), (330, 540, 700), (330, 640, 600)])
        elif family == "text":
            white_lines(d, [(330, 400, 700), (330, 490, 700), (330, 580, 700), (330, 670, 610)])
        elif family == "markdown":
            text(d, "#", 300)
        elif family == "code":
            text(d, "</>", 210)
        elif family == "data":
            text(d, "{ }", 250)
        elif family == "pdf":
            text(d, "PDF", 190)
        else:  # web: globe
            cx, cy, r = 512, 548, 150
            d.ellipse((cx - r, cy - r, cx + r, cy + r), outline=(255, 255, 255, 240), width=26)
            d.ellipse((cx - r, cy - 62, cx + r, cy + 62), outline=(255, 255, 255, 240), width=22)
            d.line((cx, cy - r, cx, cy + r), fill=(255, 255, 255, 240), width=22)
    elif family == "sheet":  # green table card
        rounded(d, (250, 250, 774, 800), 46, (33, 115, 70, 255))
        for y in (385, 505, 625, 745):
            d.line((300, y, 724, y), fill=(255, 255, 255, 235), width=22)
        for x in (430, 560, 690):
            d.line((x, 315, x, 780), fill=(255, 255, 255, 220), width=18)
        d.line((300, 315, 724, 315), fill=(255, 255, 255, 235), width=22)
    elif family == "slides":  # orange presentation screen with play mark
        rounded(d, (238, 300, 786, 700), 34, (210, 71, 38, 255))
        d.polygon([(470, 420), (470, 580), (620, 500)], fill=(255, 255, 255, 245))
        d.rounded_rectangle((484, 730, 540, 792), radius=18, fill=(210, 71, 38, 255))
        d.polygon([(430, 792), (594, 792), (512, 738)], fill=(210, 71, 38, 255))
    elif family == "archive":  # brown box with a zipper
        rounded(d, (250, 260, 774, 790), 42, (139, 94, 60, 255))
        d.rounded_rectangle((492, 260, 532, 640), radius=8, fill=(255, 255, 255, 210))
        for y in range(300, 621, 48):
            d.rounded_rectangle((462, y, 562, y + 12), radius=6, fill=(255, 255, 255, 210))
        rounded(d, (470, 650, 554, 706), 14, (255, 255, 255, 235))
    elif family == "notebook":  # orange notebook with spiral binding
        rounded(d, (290, 230, 774, 810), 40, (242, 159, 5, 255))
        for y in range(290, 791, 92):
            d.ellipse((246, y - 24, 306, y + 36), outline=(255, 255, 255, 235), width=18)
        white_lines(d, [(390, 370, 700), (390, 480, 700), (390, 590, 700), (390, 700, 610)])
    else:
        doc_shape(d, (20, 184, 166, 255), (94, 234, 212, 255))
        white_lines(d, [(330, 440, 700), (330, 540, 700)])

    return im.resize((256, 256), Image.LANCZOS)


FAMILIES = ["word", "sheet", "slides", "pdf", "markdown", "text", "code", "web", "data", "notebook", "archive"]
SIZES = [(16, 16), (20, 20), (24, 24), (32, 32), (40, 40), (48, 48), (64, 64), (128, 128), (256, 256)]

os.makedirs(OUT_DIR, exist_ok=True)
for family in FAMILIES:
    img = icon(family)
    target = os.path.join(OUT_DIR, family + ".ico")
    img.save(target, format="ICO", sizes=SIZES)
    print("wrote", target, os.path.getsize(target))
