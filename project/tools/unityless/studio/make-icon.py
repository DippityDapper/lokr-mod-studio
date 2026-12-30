#!/usr/bin/env python3
"""Draws Mod Studio's program icon (our own art, no one else's): a shield on the theme's blue with a paintbrush across it.
Writes lokr-mod-studio.ico (32-bit bitmaps at the sizes a Unity 2020.3 player's exe holds, so the builder can write them
over lokr-mod-studio.exe's own: tools/unityless/icons.py) and lokr-mod-studio.png (256 pixels, for the Linux desktop
entry) beside this script. Pure Python: shapes filled at 1536 pixels, each size averaged down from that.

Usage: tools/unityless/studio/make-icon.py [OUT_DIR]
"""
import importlib.util
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
SPEC = importlib.util.spec_from_file_location("icons", os.path.join(HERE, "..", "icons.py"))
ICONS = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(ICONS)

MASTER = 1536
SIZES = (256, 192, 128, 96, 64, 48, 32, 24, 16)
TOP, BOTTOM = (0x6C, 0xB8, 0xF5), (0x2B, 0x63, 0xA8)
SHIELD_LIGHT, SHIELD_SHADE = (0xF3, 0xF4, 0xF6), (0xC9, 0xD1, 0xDC)
OUTLINE, HANDLE, FERRULE, BRISTLES = (0x1A, 0x1C, 0x20), (0xE8, 0xA3, 0x23), (0xB6, 0xBC, 0xC7), (0xE5, 0x60, 0x4F)


def scaled(points):
    return [(x * MASTER, y * MASTER) for x, y in points]


def arc(cx, cy, r, start, end, steps=24):
    """Points on a circle's arc, angles in degrees (y down)."""
    return [(cx + r * math.cos(math.radians(start + (end - start) * i / steps)), cy + r * math.sin(math.radians(start + (end - start) * i / steps))) for i in range(steps + 1)]


def rounded_square(inset, radius):
    a, b = inset, 1 - inset
    return (arc(b - radius, a + radius, radius, -90, 0) + arc(b - radius, b - radius, radius, 0, 90)
            + arc(a + radius, b - radius, radius, 90, 180) + arc(a + radius, a + radius, radius, 180, 270))


def shield():
    """The shield's outline: a flat top with rounded shoulders, straight sides, curving to a point."""
    left, right, top, side, point = 0.2, 0.8, 0.17, 0.5, 0.88
    outline = arc(left + 0.06, top + 0.06, 0.06, 180, 270) + arc(right - 0.06, top + 0.06, 0.06, 270, 360)
    outline += [(right, side)]
    outline += [(0.5 + (right - 0.5) * math.cos(t * math.pi / 2), side + (point - side) * math.sin(t * math.pi / 2)) for t in [i / 24 for i in range(1, 25)]]
    outline += [(0.5 - (0.5 - left) * math.sin(t * math.pi / 2), point - (point - side) * (1 - math.cos(t * math.pi / 2))) for t in [i / 24 for i in range(1, 24)]]
    outline += [(left, side)]
    return outline


def segment(a, b, width, round_a=True, round_b=True):
    """A thick segment from a to b, its ends rounded or square."""
    (ax, ay), (bx, by) = a, b
    angle = math.degrees(math.atan2(by - ay, bx - ax))
    half = width / 2
    if round_b:
        points = arc(bx, by, half, angle - 90, angle + 90)
    else:
        points = [(bx + half * math.cos(math.radians(angle - 90)), by + half * math.sin(math.radians(angle - 90))), (bx + half * math.cos(math.radians(angle + 90)), by + half * math.sin(math.radians(angle + 90)))]
    if round_a:
        points += arc(ax, ay, half, angle + 90, angle + 270)
    else:
        points += [(ax + half * math.cos(math.radians(angle + 90)), ay + half * math.sin(math.radians(angle + 90))), (ax + half * math.cos(math.radians(angle - 90)), ay + half * math.sin(math.radians(angle - 90)))]
    return points


def bristles(base, tip, width):
    """The brush's bristles: wide at the ferrule, narrowing to a rounded tip."""
    (ax, ay), (bx, by) = base, tip
    angle = math.degrees(math.atan2(by - ay, bx - ax))
    half = width / 2
    side = lambda x, y, h, a: (x + h * math.cos(math.radians(a)), y + h * math.sin(math.radians(a)))
    belly = (ax + (bx - ax) * 0.45, ay + (by - ay) * 0.45)
    points = [side(ax, ay, half, angle - 90), side(belly[0], belly[1], half * 1.15, angle - 90)]
    points += arc(bx, by, half * 0.35, angle - 90, angle + 90)
    points += [side(belly[0], belly[1], half * 1.15, angle + 90), side(ax, ay, half, angle + 90)]
    return points


def fill(image, polygon, colour):
    """Fills a polygon (even-odd) in the master image; colour is (r, g, b) or a function of the row giving one."""
    points = scaled(polygon)
    edges = [(points[i], points[(i + 1) % len(points)]) for i in range(len(points))]
    low = max(0, int(min(y for _, y in points)))
    high = min(MASTER - 1, int(max(y for _, y in points)) + 1)
    for row in range(low, high + 1):
        y = row + 0.5
        crossings = sorted(x0 + (y - y0) * (x1 - x0) / (y1 - y0) for (x0, y0), (x1, y1) in edges if (y0 <= y < y1) or (y1 <= y < y0))
        rgb = colour(row) if callable(colour) else colour
        pixel = bytes(rgb) + b"\xff"
        for i in range(0, len(crossings) - 1, 2):
            start = max(0, int(round(crossings[i])))
            end = min(MASTER, int(round(crossings[i + 1])))
            if end > start:
                image[row][start * 4:end * 4] = pixel * (end - start)


def draw():
    image = [bytearray(MASTER * 4) for _ in range(MASTER)]
    fill(image, rounded_square(0.03, 0.2), lambda row: tuple(int(TOP[c] + (BOTTOM[c] - TOP[c]) * row / MASTER) for c in range(3)))
    outline = shield()
    fill(image, [(x - 0.022 if x < 0.5 else x + 0.022, y - 0.022 if y < 0.5 else y + 0.03) for x, y in outline], OUTLINE)
    fill(image, outline, SHIELD_LIGHT)
    fill(image, [(x, y) for x, y in outline if x >= 0.5 - 1e-9] + [(0.5, 0.88), (0.5, 0.17)], SHIELD_SHADE)
    handle_end, ferrule_start, ferrule_end, tip = (0.82, 0.18), (0.53, 0.47), (0.43, 0.57), (0.18, 0.84)
    fill(image, segment(ferrule_start, handle_end, 0.15), OUTLINE)
    fill(image, segment(ferrule_end, ferrule_start, 0.19), OUTLINE)
    fill(image, bristles(ferrule_end, tip, 0.21), OUTLINE)
    fill(image, segment(ferrule_start, handle_end, 0.085, round_a=False), HANDLE)
    fill(image, segment(ferrule_end, ferrule_start, 0.13, round_a=False, round_b=False), FERRULE)
    fill(image, bristles(ferrule_end, tip, 0.14), BRISTLES)
    return image


def shrink(image, size):
    """The master image averaged down to size pixels (premultiplied alpha), as RGBA rows."""
    k = MASTER // size
    rows = []
    for ty in range(size):
        block = image[ty * k:(ty + 1) * k]
        out = bytearray()
        for tx in range(size):
            start, end = tx * k * 4, (tx + 1) * k * 4
            alpha = sum(sum(row[start + 3:end:4]) for row in block)
            if alpha == 0:
                out += b"\0\0\0\0"
                continue
            colour = [sum(sum(row[start + c:end:4]) for row in block) for c in range(3)]
            out += bytes(min(255, round(c * 255 / alpha)) if alpha else 0 for c in colour) + bytes((round(alpha / (k * k)),))
        rows.append(bytes(out))
    return rows


def main():
    out = sys.argv[1] if len(sys.argv) > 1 else HERE
    image = draw()
    images = [(size, size, shrink(image, size)) for size in SIZES]
    with open(os.path.join(out, "lokr-mod-studio.ico"), "wb") as f:
        f.write(ICONS.ico(images))
    with open(os.path.join(out, "lokr-mod-studio.png"), "wb") as f:
        f.write(ICONS.png(*images[0]))
    print("icon: lokr-mod-studio.ico (%s) and lokr-mod-studio.png in %s" % (", ".join(map(str, SIZES)), out))


if __name__ == "__main__":
    main()
