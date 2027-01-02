#!/usr/bin/env python3
"""The game's own mod menus' pictures (the Mods screen, mod settings, the developer menu and the hooks' panels): Kenney's
UI Pack and UI Pack - Adventure (CC0), the pieces Mod Studio's theme uses, recoloured to the game's warm browns, golds and
parchment, written into ExportedProject/Assets/OwnBundle/Interface/ as menu-*.png at Kenney's own sizes (so their nine-slice
borders in OwnBundleBuild stay right). Each picture is a Kenney one with its tones moved: a source tone list (Kenney's Grey
set's depth, border, face and light, or the Adventure pieces' own wood, metal and ribbon tones) mapped onto the game's,
in between blended by brightness, transparency kept. Prints each picture and the contrast of its label on its middle.
Usage: make-menu-look.py KENNEY_UI_PACK KENNEY_UI_PACK_ADVENTURE [OUT_FOLDER]. Needs Pillow."""
import os
import sys
from PIL import Image

if len(sys.argv) < 3 or sys.argv[1] in ("-h", "--help"):
    print(__doc__)
    sys.exit(0 if len(sys.argv) > 1 else 64)
pack = os.path.join(sys.argv[1], "PNG")
adventure = os.path.join(sys.argv[2], "PNG", "Default")
out = sys.argv[3] if len(sys.argv) > 3 else os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "ExportedProject", "Assets", "OwnBundle", "Interface")
GREY = ["#666880", "#989aaf", "#dadce7", "#ffffff"]
CHECK = ["#9696a3", "#dadce7", "#ffffff"]
CREAM = "#f7ebcb"
DARK = "#2b1a0b"


def rgb(value):
    value = value.lstrip("#")
    return tuple(int(value[i:i + 2], 16) for i in (0, 2, 4))


def luma(color):
    return 0.2126 * color[0] + 0.7152 * color[1] + 0.0722 * color[2]


def linear(channel):
    channel /= 255.0
    return channel / 12.92 if channel <= 0.04045 else ((channel + 0.055) / 1.055) ** 2.4


def contrast(a, b):
    la = 0.2126 * linear(a[0]) + 0.7152 * linear(a[1]) + 0.0722 * linear(a[2])
    lb = 0.2126 * linear(b[0]) + 0.7152 * linear(b[1]) + 0.0722 * linear(b[2])
    return (max(la, lb) + 0.05) / (min(la, lb) + 0.05)


def source(folder, path):
    return Image.open(os.path.join(folder, path)).convert("RGBA")


def moved(level, points):
    if level <= points[0][0]:
        return points[0][1]
    if level >= points[-1][0]:
        return points[-1][1]
    for (low, low_color), (high, high_color) in zip(points, points[1:]):
        if low <= level <= high:
            t = (level - low) / (high - low) if high > low else 0.0
            return tuple(round(lc + (hc - lc) * t) for lc, hc in zip(low_color, high_color))
    return points[-1][1]


def toned(image, anchors, targets, family=None, other=None):
    """Each pixel's brightness placed between the source anchors, its colour the targets' at that place; with family, the
    pixels it picks use other's (anchors, targets) instead (the Adventure panel's metal corners)."""
    points = sorted((luma(rgb(a)), rgb(t)) for a, t in zip(anchors, targets))
    second = sorted((luma(rgb(a)), rgb(t)) for a, t in zip(*other)) if other else None
    made = image.copy()
    pixels = made.load()
    for y in range(made.height):
        for x in range(made.width):
            r, g, b, a = pixels[x, y]
            if a == 0:
                continue
            use = second if family and family((r, g, b)) else points
            pixels[x, y] = (*moved(luma((r, g, b)), use), a)
    return made


def grey(path, tones):
    return toned(source(pack, path), GREY, tones)


def with_mark(box_tones, mark_tones):
    box = source(pack, "Grey/Default/check_square_grey.png")
    marked = source(pack, "Grey/Default/check_square_grey_checkmark.png")
    made = toned(box, CHECK, box_tones)
    mark = toned(marked, ["#666880", "#ffffff"], mark_tones)
    for y in range(box.height):
        for x in range(box.width):
            if box.getpixel((x, y)) != marked.getpixel((x, y)):
                made.putpixel((x, y), mark.getpixel((x, y)))
    return made


wood = ["#2a1c10", "#3f2b19", "#7a5634", "#86603a"]
wood_hover = ["#2a1c10", "#e8b860", "#86603a", "#926a41"]
gold = ["#7a4c14", "#a8681c", "#e0a54a", "#ecb85e"]
gold_hover = ["#7a4c14", "#f7e0a0", "#eab45a", "#f3c46c"]
red = ["#3d120c", "#5c1d14", "#8e3527", "#9a3f2f"]
red_hover = ["#3d120c", "#e8b860", "#9a3f2f", "#a64836"]
green = ["#1c2c0f", "#2b4317", "#456b28", "#4f7630"]
green_hover = ["#1c2c0f", "#e8b860", "#4f7630", "#598238"]
flat = ["#2a2118", "#3a2e22", "#4a3d30", "#4e4134"]
pictures = {
    "menu-window": toned(source(adventure, "panel_brown_dark_corners_b.png"), ["#6d4b27", "#a3703a", "#b47b41"], ["#2a1d11", "#5a4430", "#6b5139"],
                         family=lambda c: c[2] > c[0], other=(["#515f6b", "#778d9f", "#94afc6"], ["#4f3a1c", "#a27a3c", "#e6c06a"])),
    "menu-ribbon": toned(source(adventure, "banner_classic_curtain.png"), ["#8e3f38", "#c6594f", "#e2665b", "#ff7366", "#f0ab96", "#fff1d2"],
                         ["#3e150e", "#6b2519", "#862e20", "#9c3a29", "#c99a52", "#f0c770"]),
    "menu-card": toned(source(pack, "Extra/Default/input_square.png"), ["#9696a3", "#dadce7", "#ffffff"], ["#2b1f14", "#3b2c1e", "#3f2f20"]),
    "menu-card-picked": toned(source(pack, "Extra/Default/input_outline_square.png"), ["#9696a3", "#dadce7", "#ffffff"], ["#f0c05a", "#6a4d2c", "#4e3923"]),
    "menu-button": grey("Grey/Default/button_rectangle_depth_gradient.png", wood),
    "menu-button-hover": grey("Grey/Default/button_rectangle_depth_gradient.png", wood_hover),
    "menu-button-pressed": grey("Grey/Default/button_rectangle_gradient.png", wood),
    "menu-button-disabled": grey("Grey/Default/button_rectangle_depth_flat.png", flat),
    "menu-button-gold": grey("Grey/Default/button_rectangle_depth_gradient.png", gold),
    "menu-button-gold-hover": grey("Grey/Default/button_rectangle_depth_gradient.png", gold_hover),
    "menu-button-gold-pressed": grey("Grey/Default/button_rectangle_gradient.png", gold),
    "menu-button-red": grey("Grey/Default/button_rectangle_depth_gradient.png", red),
    "menu-button-red-hover": grey("Grey/Default/button_rectangle_depth_gradient.png", red_hover),
    "menu-button-red-pressed": grey("Grey/Default/button_rectangle_gradient.png", red),
    "menu-button-green": grey("Grey/Default/button_rectangle_depth_gradient.png", green),
    "menu-button-green-hover": grey("Grey/Default/button_rectangle_depth_gradient.png", green_hover),
    "menu-button-green-pressed": grey("Grey/Default/button_rectangle_gradient.png", green),
    "menu-check-off": toned(source(pack, "Grey/Default/check_square_grey.png"), CHECK, ["#c9a46a", "#24180e", "#2c1f14"]),
    "menu-check-on": with_mark(["#c9a46a", "#e0a54a", "#ecb85e"], [DARK, "#3a2410"]),
    "menu-input": toned(source(pack, "Extra/Default/input_rectangle.png"), ["#9696a3", "#dadce7", "#ffffff"], ["#8a6a45", "#21160d", "#261a10"]),
    "menu-input-focused": toned(source(pack, "Extra/Default/input_outline_rectangle.png"), ["#9696a3", "#dadce7", "#ffffff"], ["#f0c05a", "#3a2a17", "#261a10"]),
    "menu-scroll-track": grey("Grey/Default/button_square_flat.png", ["#241910", "#2a1d12", "#33251a", "#372819"]),
    "menu-scroll-handle": grey("Grey/Default/button_square_flat.png", ["#4f3820", "#6e4f2e", "#c9a05a", "#d6ae66"]),
    "menu-divider": toned(source(pack, "Extra/Default/divider.png"), ["#9696a3", "#ffffff"], ["#2a1d12", "#8a6a45"]),
}
labels = {"menu-button-gold": DARK, "menu-button-gold-hover": DARK, "menu-button-gold-pressed": DARK, "menu-check-on": DARK}
os.makedirs(out, exist_ok=True)
for name, image in pictures.items():
    image.save(os.path.join(out, name + ".png"))
    w, h = image.size
    middle = image.getpixel((w // 2, h // 2))
    print("%-26s %3dx%-3d middle #%02x%02x%02x  label %.2f:1" % (name, w, h, middle[0], middle[1], middle[2], contrast(rgb(labels.get(name, CREAM)), middle[:3])))
