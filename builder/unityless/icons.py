#!/usr/bin/env python3
"""Program icons without Unity or Windows tools (the builder, tools/lokr-game.py): Mod Studio's own icon put on its program
(game/lokr-mod-studio.exe, a copy of the game's legends.exe) by replacing the exe's icon images in place, and an exe's
icon read out as a PNG (the game's own, for its desktop entry on Linux).

A Unity 2020.3 player's exe keeps its icon as 32-bit bitmaps (RT_ICON resources: 256, 192, 128, 96, 64, 48, 32, 24 and
16 pixels); an .ico made of 32-bit bitmaps of the same sizes has images of exactly the same length, so each is written
over the exe's own and nothing else in the file moves.

Usage: tools/unityless/icons.py set EXE ICO | png EXE SIZE OUT.png | list EXE
"""
import struct
import sys
import zlib

RT_ICON = 3


def pe_sections(data):
    """The PE file's sections as (virtual address, virtual size, raw offset, raw size), and its resource directory's RVA."""
    pe = struct.unpack_from("<I", data, 0x3C)[0]
    if data[pe:pe + 4] != b"PE\0\0":
        raise ValueError("not a PE file")
    count, optional_size = struct.unpack_from("<H", data, pe + 6)[0], struct.unpack_from("<H", data, pe + 20)[0]
    optional = pe + 24
    directories = optional + (112 if struct.unpack_from("<H", data, optional)[0] == 0x20B else 96)
    resources = struct.unpack_from("<I", data, directories + 8 * 2)[0]
    sections = []
    for i in range(count):
        at = optional + optional_size + 40 * i
        virtual_size, address, raw_size, raw = struct.unpack_from("<IIII", data, at + 8)
        sections.append((address, virtual_size, raw, raw_size))
    return sections, resources


def offset_of(sections, rva):
    """The file offset of an RVA."""
    for address, virtual_size, raw, raw_size in sections:
        if address <= rva < address + max(virtual_size, raw_size):
            return rva - address + raw
    raise ValueError("RVA %x is in no section" % rva)


def exe_icons(data):
    """The exe's icon images (RT_ICON) as (file offset, length, width, height, bits per pixel); bitmaps only (a PNG
    image has width 0)."""
    sections, resources = pe_sections(data)
    if not resources:
        return []
    root = offset_of(sections, resources)
    found = []

    def entries(at):
        named, ids = struct.unpack_from("<HH", data, at + 12)
        for i in range(named + ids):
            yield struct.unpack_from("<II", data, at + 16 + 8 * i)

    for name, entry in entries(root):
        if name != RT_ICON or not entry & 0x80000000:
            continue
        for _, ident in entries(root + (entry & 0x7FFFFFFF)):
            for _, leaf in entries(root + (ident & 0x7FFFFFFF)) if ident & 0x80000000 else []:
                rva, size = struct.unpack_from("<II", data, root + leaf)[:2]
                at = offset_of(sections, rva)
                if data[at:at + 4] == b"\x89PNG":
                    found.append((at, size, 0, 0, 32))
                    continue
                width, height, _, bits = struct.unpack_from("<iiHH", data, at + 4)
                found.append((at, size, width, height // 2, bits))
    return found


def read_ico(data):
    """An .ico file's bitmap images as {(width, height, bits per pixel): image bytes}."""
    reserved, kind, count = struct.unpack_from("<HHH", data, 0)
    if reserved != 0 or kind != 1:
        raise ValueError("not an .ico file")
    images = {}
    for i in range(count):
        size, at = struct.unpack_from("<II", data, 6 + 16 * i + 8)
        image = data[at:at + size]
        if image[:4] == b"\x89PNG":
            continue
        width, height, _, bits = struct.unpack_from("<iiHH", image, 4)
        images[(width, height // 2, bits)] = image
    return images


def set_exe_icon(exe, ico):
    """Writes the .ico's images over the exe's icon images of the same size and depth (each the same length, so nothing
    moves); how many it replaced, of how many the exe has."""
    with open(exe, "rb") as f:
        data = bytearray(f.read())
    with open(ico, "rb") as f:
        images = read_ico(f.read())
    icons = exe_icons(bytes(data))
    replaced = 0
    for at, size, width, height, bits in icons:
        image = images.get((width, height, bits))
        if image is not None and len(image) == size:
            data[at:at + size] = image
            replaced += 1
    with open(exe, "wb") as f:
        f.write(data)
    return replaced, len(icons)


def bitmap_pixels(image):
    """A 32-bit icon bitmap's pixels as (width, height, RGBA rows top to bottom)."""
    header, width, height, _, bits = struct.unpack_from("<IiiHH", image, 0)
    height //= 2
    if bits != 32:
        raise ValueError("only 32-bit icon images")
    rows = []
    for y in range(height):
        start = header + (height - 1 - y) * width * 4
        row = bytearray()
        for x in range(width):
            b, g, r, a = image[start + 4 * x:start + 4 * x + 4]
            row += bytes((r, g, b, a))
        rows.append(bytes(row))
    return width, height, rows


def png(width, height, rows):
    """A PNG file (8-bit RGBA) from rows of RGBA bytes, top to bottom."""
    def chunk(kind, body):
        return struct.pack(">I", len(body)) + kind + body + struct.pack(">I", zlib.crc32(kind + body) & 0xFFFFFFFF)
    raw = b"".join(b"\0" + row for row in rows)
    return b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", width, height, 8, 6, 0, 0, 0)) + chunk(b"IDAT", zlib.compress(raw, 9)) + chunk(b"IEND", b"")


def bitmap(width, height, rows):
    """A 32-bit icon bitmap (BITMAPINFOHEADER, the pixels bottom to top as BGRA, an empty AND mask) from RGBA rows."""
    header = struct.pack("<IiiHHIIiiII", 40, width, height * 2, 1, 32, 0, 0, 0, 0, 0, 0)
    pixels = bytearray()
    for row in reversed(rows):
        for x in range(width):
            r, g, b, a = row[4 * x:4 * x + 4]
            pixels += bytes((b, g, r, a))
    mask = b"\0" * (((width + 31) // 32) * 4 * height)
    return header + bytes(pixels) + mask


def ico(images):
    """An .ico file from (width, height, RGBA rows) images, each a 32-bit bitmap."""
    bodies = [bitmap(w, h, rows) for w, h, rows in images]
    out = struct.pack("<HHH", 0, 1, len(images))
    at = 6 + 16 * len(images)
    for (w, h, _), body in zip(images, bodies):
        out += struct.pack("<BBBBHHII", w % 256, h % 256, 0, 0, 1, 32, len(body), at)
        at += len(body)
    return out + b"".join(bodies)


def exe_icon_png(exe, size):
    """The exe's icon as a PNG: its bitmap image closest to size pixels (the largest when sizes tie), or None."""
    with open(exe, "rb") as f:
        data = f.read()
    icons = [i for i in exe_icons(data) if i[2] > 0 and i[4] == 32]
    if not icons:
        return None
    at, length, _, _, _ = min(icons, key=lambda i: (abs(i[2] - size), -i[2]))
    return png(*bitmap_pixels(data[at:at + length]))


def main():
    if len(sys.argv) >= 4 and sys.argv[1] == "set":
        replaced, total = set_exe_icon(sys.argv[2], sys.argv[3])
        print("icon: %d of the exe's %d images replaced" % (replaced, total))
        return 0 if replaced else 1
    if len(sys.argv) >= 5 and sys.argv[1] == "png":
        made = exe_icon_png(sys.argv[2], int(sys.argv[3]))
        if made is None:
            return 1
        with open(sys.argv[4], "wb") as f:
            f.write(made)
        return 0
    if len(sys.argv) >= 3 and sys.argv[1] == "list":
        with open(sys.argv[2], "rb") as f:
            for at, size, width, height, bits in exe_icons(f.read()):
                print("%dx%d %d-bit, %d bytes at %d" % (width, height, bits, size, at))
        return 0
    print(__doc__)
    return 2


if __name__ == "__main__":
    sys.exit(main())
