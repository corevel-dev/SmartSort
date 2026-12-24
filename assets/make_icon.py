"""Renders the SmartSort icon: a tightly packed inventory grid, small items on top,
larger items below, and the big amber container at the bottom."""
import os
from PIL import Image, ImageDraw, ImageFilter

SS = 2  # supersampling factor
BASE = 1024 * SS


def s(v):
    return int(round(v * SS))


def vertical_gradient(size, top, bottom):
    w, h = size
    img = Image.new("RGB", (w, h))
    px = img.load()
    for y in range(h):
        t = y / max(1, h - 1)
        c = tuple(int(top[i] + (bottom[i] - top[i]) * t) for i in range(3))
        for x in range(w):
            px[x, y] = c
    return img


def rounded_mask(size, radius):
    mask = Image.new("L", (w := size[0], h := size[1]), 0)
    d = ImageDraw.Draw(mask)
    d.rounded_rectangle([0, 0, w - 1, h - 1], radius=radius, fill=255)
    return mask


# --- background -------------------------------------------------------------
grad = vertical_gradient((BASE, BASE), (20, 28, 40), (10, 14, 21))
img = Image.new("RGBA", (BASE, BASE), (0, 0, 0, 0))
img.paste(grad, (0, 0), rounded_mask((BASE, BASE), s(230)))

draw = ImageDraw.Draw(img, "RGBA")

# faint cool glow behind the grid
glow = Image.new("RGBA", (BASE, BASE), (0, 0, 0, 0))
gd = ImageDraw.Draw(glow)
gd.ellipse([s(180), s(180), s(844), s(844)], fill=(70, 130, 235, 34))
glow = glow.filter(ImageFilter.GaussianBlur(s(90)))
img = Image.alpha_composite(img, Image.composite(glow, Image.new("RGBA", (BASE, BASE), (0, 0, 0, 0)), rounded_mask((BASE, BASE), s(230))))
draw = ImageDraw.Draw(img, "RGBA")

# subtle inner border
draw.rounded_rectangle([s(6), s(6), BASE - s(6), BASE - s(6)], radius=s(226), outline=(255, 255, 255, 18), width=s(4))

# --- inventory grid ---------------------------------------------------------
ORIGIN = 168.0
CELL = 108.0
GUTTER = 8.0
STEP = CELL + GUTTER
RADIUS = 18.0


def tile(x, y, w, h, color, radius=RADIUS, top_color=None):
    """Draws a rounded tile in grid coordinates (x,y,w,h in cells)."""
    px = ORIGIN + x * STEP
    py = ORIGIN + y * STEP
    pw = w * STEP - GUTTER
    ph = h * STEP - GUTTER
    box = [s(px), s(py), s(px + pw), s(py + ph)]

    # soft shadow underneath
    shadow = Image.new("RGBA", (BASE, BASE), (0, 0, 0, 0))
    sd = ImageDraw.Draw(shadow)
    sd.rounded_rectangle([box[0], box[1] + s(5), box[2], box[3] + s(5)], radius=s(radius), fill=(0, 0, 0, 110))
    shadow = shadow.filter(ImageFilter.GaussianBlur(s(7)))
    img.alpha_composite(shadow)

    # tile body (optional vertical gradient)
    if top_color is not None:
        th = s(py + ph) - s(py)
        body = vertical_gradient((s(pw), th), top_color, color).convert("RGBA")
        mask = Image.new("L", body.size, 0)
        ImageDraw.Draw(mask).rounded_rectangle([0, 0, body.size[0] - 1, body.size[1] - 1], radius=s(radius), fill=255)
        img.paste(body, (s(px), s(py)), mask)
    else:
        draw.rounded_rectangle(box, radius=s(radius), fill=color + (255,))


# top row: six 1x1 items (smallest)
for i in range(6):
    c = (182, 221, 255) if i % 2 == 0 else (163, 210, 250)
    tile(i, 0, 1, 1, c)

# second row: three 2x1 items
for i in range(3):
    tile(i * 2, 1, 2, 1, (88, 166, 238))

# rows 3-4: three 2x2 items
for i in range(3):
    tile(i * 2, 2, 2, 2, (47, 121, 234), radius=22)

# bottom: one big 6x2 container in amber
cx, cy, cw, ch = ORIGIN, ORIGIN + 4 * STEP, 6 * STEP - GUTTER, 2 * STEP - GUTTER
tile(0, 4, 6, 2, (243, 155, 42), radius=28, top_color=(255, 196, 98))

# amber container details: handle cut-out + seam line
draw = ImageDraw.Draw(img, "RGBA")
hw, hh = 158.0, 42.0
hx = cx + (cw - hw) / 2
hy = cy + 28.0
draw.rounded_rectangle(
    [s(hx), s(hy), s(hx + hw), s(hy + hh)],
    radius=s(21),
    outline=(16, 22, 31, 235),
    width=s(13),
)
# seam line under the handle
seam_y = cy + 82.0
draw.line([s(cx + 26), s(seam_y), s(cx + cw - 26), s(seam_y)], fill=(150, 84, 12, 170), width=s(6))
# small latch dots
for lx in (cx + 56.0, cx + cw - 56.0):
    r = 7.0
    draw.ellipse([s(lx - r), s(cy + 96.0 - r), s(lx + r), s(cy + 96.0 + r)], fill=(120, 68, 10, 190))

# --- export -----------------------------------------------------------------
out_dir = os.path.dirname(os.path.abspath(__file__))
master = img.resize((1024, 1024), Image.LANCZOS)
master.save(os.path.join(out_dir, "icon-1024.png"))
master.resize((512, 512), Image.LANCZOS).save(os.path.join(out_dir, "icon.png"))
master.resize((256, 256), Image.LANCZOS).save(os.path.join(out_dir, "icon-256.png"))
print("written:", [f for f in os.listdir(out_dir) if f.endswith(".png")])
