#!/usr/bin/env python3
"""Makes a mod server's files from a folder of approved mod zips: catalog.json, mods/ and pictures/, in the format
docs/modding/mod-servers.md describes. Each zip is one mod as Mod Studio's Share this mod writes it (<id>/mod.json and
the mod's files under <id>/).

A zip is refused when an entry escapes the mod's folder (an absolute path, a drive, "..", a backslash, a link), holds
what Share leaves out (source/, kit/, bin/, obj/, hidden files, project and backup files), is encrypted or too big, or
its mod.json is missing, unreadable or names another id. A mod's picture is <id>/picture.png (or .jpg) in its zip,
else a picture beside the zip with the zip's name (name.png or name.jpg); its short description is mod.json's
"description", else a text file beside the zip (name.txt).

The zips are copied to OUT/mods/<id>-<version>.zip, the pictures to OUT/pictures/, and catalog.json is written last;
files of mods/ and pictures/ the catalog no longer names are taken out. Nothing is written while a zip is refused,
unless --keep-going (then the refused ones are left out).

Usage: tools/mod-catalog.py APPROVED OUT [--name NAME] [--description TEXT] [--keep-going]
       The server's name and description default to APPROVED/server.json's "name" and "description".
"""
import argparse
import datetime
import hashlib
import json
import os
import re
import shutil
import struct
import sys
import zipfile

FORMAT = 1
ID_FORM = re.compile(r"^[A-Za-z0-9][A-Za-z0-9._-]{0,63}$")
MAX_ZIP = 512 * 1024 * 1024
MAX_UNPACKED = 2 * 1024 * 1024 * 1024
MAX_ENTRIES = 20000
MAX_PICTURE = 1024 * 1024
MAX_PICTURE_SIDE = 1024
MAX_NAME = 80
MAX_DESCRIPTION = 300
MAX_SERVER_DESCRIPTION = 500
PICTURE_NAMES = ("picture.png", "picture.jpg", "picture.jpeg")
BUILD_FOLDERS = ("bin", "obj")
SOURCE_FOLDERS = ("source", "kit")
LEFT_OUT_EXTENSIONS = (".csproj", ".sln", ".user", ".suo", ".tmp", ".bak", ".writing", ".zip", ".swp")
LITTER = ("thumbs.db", "desktop.ini")
RESERVED = re.compile(r"^(con|prn|aux|nul|com[0-9]|lpt[0-9])(\..*)?$", re.IGNORECASE)
OPERATORS = (">=", "<=", ">", "<", "=")


class Refused(Exception):
    """Why a zip can't go on the server."""


def parse_version(text):
    """A version's numbers as the game reads them (numbers joined by dots; what follows "-" or "+" ignored), or None."""
    if not isinstance(text, str) or not text.strip():
        return None
    core = re.split(r"[-+]", text.strip())[0]
    parts = core.split(".")
    if not all(p.isdigit() and p.isascii() for p in parts):
        return None
    return [int(p) for p in parts]


def is_range(text):
    """Whether a version range reads as the game reads one (">=1.2 <2", "1.0", "*" or nothing)."""
    if text is None or not str(text).strip() or str(text).strip() == "*":
        return True
    for part in re.split(r"[ ,]+", str(text).strip()):
        op = next((o for o in OPERATORS if part.startswith(o)), "")
        if parse_version(part[len(op):]) is None:
            return False
    return True


def left_out(relative):
    """Whether a file of a mod (its path from the mod's folder, / between folders) is one Share this mod leaves out."""
    parts = relative.split("/")
    top = 2 if len(parts) > 2 and parts[0] == "packages" else 0
    if len(parts) > top + 1 and parts[top].lower() in SOURCE_FOLDERS:
        return True
    for i, part in enumerate(parts):
        if part.startswith(".") or (i < len(parts) - 1 and part.lower() in BUILD_FOLDERS):
            return True
    name = parts[-1]
    return name.lower() in LITTER or name.endswith("~") or name.lower().endswith(LEFT_OUT_EXTENSIONS)


def file_name(mod_id, version):
    """The zip's name on the server: <id>-<version>.zip, the version's other letters made _ (as Share names it)."""
    safe = "".join(c if c.isalnum() and c.isascii() or c in ".-+" else "_" for c in (version or "").strip())
    return mod_id + ("-" + safe if safe else "") + ".zip"


def picture_size(data):
    """A PNG's or JPEG's width and height, and its kind ("png" or "jpg"); None when it is neither."""
    if data[:8] == b"\x89PNG\r\n\x1a\n" and len(data) >= 24 and data[12:16] == b"IHDR":
        width, height = struct.unpack(">II", data[16:24])
        return width, height, "png"
    if data[:3] == b"\xff\xd8\xff":
        at = 2
        while at + 4 <= len(data):
            if data[at] != 0xFF:
                return None
            marker = data[at + 1]
            if marker in (0xD8, 0x01) or 0xD0 <= marker <= 0xD7:
                at += 2
                continue
            length = struct.unpack(">H", data[at + 2:at + 4])[0]
            if 0xC0 <= marker <= 0xCF and marker not in (0xC4, 0xC8, 0xCC):
                if at + 9 > len(data):
                    return None
                height, width = struct.unpack(">HH", data[at + 5:at + 9])
                return width, height, "jpg"
            at += 2 + length
    return None


def check_picture(data, where):
    """The picture's kind after checking it (a PNG or JPEG of at most MAX_PICTURE bytes and MAX_PICTURE_SIDE pixels a side)."""
    if len(data) > MAX_PICTURE:
        raise Refused("%s is %d bytes; a picture can have up to %d" % (where, len(data), MAX_PICTURE))
    size = picture_size(data)
    if size is None:
        raise Refused("%s isn't a PNG or JPEG picture" % where)
    width, height, kind = size
    if not 0 < width <= MAX_PICTURE_SIDE or not 0 < height <= MAX_PICTURE_SIDE:
        raise Refused("%s is %dx%d; a picture can be up to %dx%d" % (where, width, height, MAX_PICTURE_SIDE, MAX_PICTURE_SIDE))
    return kind


def entry_problem(name):
    """Why a zip entry's name can't be unpacked safely into the mod's folder, or None."""
    if "\\" in name:
        return "has a backslash"
    if name.startswith("/"):
        return "is an absolute path"
    if ":" in name:
        return "names a drive or stream (:)"
    if any(ord(c) < 32 for c in name):
        return "has a control character"
    parts = name.rstrip("/").split("/") if name.endswith("/") else name.split("/")
    for part in parts:
        if part in ("", ".", ".."):
            return "has an empty, . or .. part"
        if RESERVED.match(part):
            return "has a name Windows reserves (%s)" % part
        if part.endswith((".", " ")):
            return "has a part ending in a dot or space"
    return None


def is_link(info):
    """Whether a zip entry is a symbolic link (its Unix mode, when the zip keeps one)."""
    return (info.external_attr >> 16) & 0o170000 == 0o120000


def read_zip(path):
    """A mod's entry for the catalog (without its addresses) and its picture (bytes and kind, or None) from its zip,
    checked; raises Refused."""
    size = os.path.getsize(path)
    if size > MAX_ZIP:
        raise Refused("it is %d bytes; a mod can have up to %d" % (size, MAX_ZIP))
    try:
        archive = zipfile.ZipFile(path)
    except (zipfile.BadZipFile, OSError) as error:
        raise Refused("it can't be read as a zip (%s)" % error)
    with archive:
        infos = archive.infolist()
        if not infos:
            raise Refused("it is empty")
        if len(infos) > MAX_ENTRIES:
            raise Refused("it has %d entries; a mod can have up to %d" % (len(infos), MAX_ENTRIES))
        tops = set()
        seen = {}
        unpacked = 0
        csharp = False
        picture = None
        for info in infos:
            name = info.filename
            problem = entry_problem(name)
            if problem:
                raise Refused("its entry %r %s" % (name, problem))
            if is_link(info):
                raise Refused("its entry %r is a link" % name)
            if info.flag_bits & 0x1:
                raise Refused("its entry %r is encrypted" % name)
            parts = name.rstrip("/").split("/")
            tops.add(parts[0])
            if len(tops) > 1:
                raise Refused("it holds more than one folder at its top (%s): a mod's zip holds only <id>/" % ", ".join(sorted(tops)))
            if info.is_dir():
                continue
            if len(parts) < 2:
                raise Refused("its file %r is outside the mod's folder" % name)
            folded = name.lower()
            if folded in seen:
                raise Refused("its entries %r and %r are the same file on Windows" % (seen[folded], name))
            seen[folded] = name
            relative = "/".join(parts[1:])
            if left_out(relative):
                raise Refused("it holds %s, which Share this mod leaves out" % relative)
            unpacked += info.file_size
            if unpacked > MAX_UNPACKED:
                raise Refused("it unpacks to more than %d bytes" % MAX_UNPACKED)
            if folded.endswith((".cs", ".dll")):
                csharp = True
            if len(parts) == 2 and parts[1].lower() in PICTURE_NAMES and picture is None:
                picture = info
        mod_id = tops.pop()
        if not ID_FORM.match(mod_id):
            raise Refused("its folder %r isn't a mod id (letters, digits, . _ -, starting with a letter or digit, up to 64)" % mod_id)
        try:
            manifest = json.loads(archive.read(mod_id + "/mod.json").decode("utf-8-sig"))
        except KeyError:
            raise Refused("it has no %s/mod.json" % mod_id)
        except (ValueError, UnicodeDecodeError) as error:
            raise Refused("its mod.json can't be read (%s)" % error)
        if not isinstance(manifest, dict):
            raise Refused("its mod.json isn't an object")
        entry = mod_entry(mod_id, manifest, csharp)
        found = None
        if picture is not None:
            data = archive.read(picture)
            found = (data, check_picture(data, mod_id + "/" + picture.filename.split("/")[-1]))
        return entry, found


def text_field(manifest, key, limit):
    """A text field of mod.json, trimmed, or "" when it has none; refused when it isn't text or is too long."""
    value = manifest.get(key, "")
    if value is None:
        return ""
    if not isinstance(value, str):
        raise Refused("its mod.json's %r isn't text" % key)
    value = " ".join(value.split())
    if len(value) > limit:
        raise Refused("its mod.json's %r has %d characters; up to %d" % (key, len(value), limit))
    return value


def mod_entry(mod_id, manifest, csharp):
    """A mod's catalog entry from its mod.json (its addresses, size, checksum and time added later)."""
    if manifest.get("id") != mod_id:
        raise Refused("its mod.json's id %r isn't its folder's name %r" % (manifest.get("id"), mod_id))
    version = manifest.get("version")
    if parse_version(version) is None:
        raise Refused("its mod.json's version %r isn't a version like 1.2.0" % (version,))
    needs = []
    for need in manifest.get("dependencies") or []:
        if isinstance(need, str):
            need = {"id": need}
        if not isinstance(need, dict) or not isinstance(need.get("id"), str) or not ID_FORM.match(need["id"]):
            raise Refused("its mod.json's dependency %r isn't a mod id or {\"id\": ..., \"version\": ...}" % (need,))
        made = {"id": need["id"]}
        if need.get("version") not in (None, "", "*"):
            if not isinstance(need["version"], str) or not is_range(need["version"]):
                raise Refused("its mod.json's version range %r for %s isn't a range like >=1.2" % (need["version"], need["id"]))
            made["version"] = need["version"].strip()
        needs.append(made)
    game_api = manifest.get("gameApi")
    entry = {
        "id": mod_id,
        "name": text_field(manifest, "name", MAX_NAME) or mod_id,
        "author": text_field(manifest, "author", MAX_NAME),
        "version": version.strip(),
        "description": text_field(manifest, "description", MAX_DESCRIPTION),
        "needs": needs,
        "csharp": csharp,
    }
    if game_api not in (None, ""):
        if not isinstance(game_api, str) or not re.match(r"^[0-9]+(\.[0-9]+)?$", game_api.strip()):
            raise Refused("its mod.json's gameApi %r isn't a version like 3.26" % (game_api,))
        entry["gameApi"] = game_api.strip()
    return entry


def sha256(path):
    """A file's SHA-256 as lowercase hex."""
    digest = hashlib.sha256()
    with open(path, "rb") as f:
        for block in iter(lambda: f.read(1024 * 1024), b""):
            digest.update(block)
    return digest.hexdigest()


def stamp(seconds):
    """A time as the catalog writes it (UTC, to the second)."""
    return datetime.datetime.fromtimestamp(seconds, datetime.timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ")


def beside(path, extensions):
    """The first file beside a zip with its name and one of these extensions, or None."""
    stem = path[:-4]
    return next((stem + e for e in extensions if os.path.isfile(stem + e)), None)


def read_mod(path):
    """A mod's catalog entry and its picture, from its zip and the files beside it; raises Refused."""
    entry, picture = read_zip(path)
    if picture is None:
        side = beside(path, (".png", ".jpg", ".jpeg"))
        if side:
            with open(side, "rb") as f:
                data = f.read(MAX_PICTURE + 1)
            picture = (data, check_picture(data, os.path.basename(side)))
    if not entry["description"]:
        side = beside(path, (".txt",))
        if side:
            with open(side, encoding="utf-8-sig") as f:
                words = " ".join(f.read().split("\n\n")[0].split())
            if len(words) > MAX_DESCRIPTION:
                raise Refused("%s has %d characters before its first empty line; up to %d" % (os.path.basename(side), len(words), MAX_DESCRIPTION))
            entry["description"] = words
    entry["size"] = os.path.getsize(path)
    entry["sha256"] = sha256(path)
    entry["updated"] = stamp(int(os.stat(path).st_mtime))
    return entry, picture


def inside(path, folder):
    """Whether a path is a folder or inside it."""
    path, folder = os.path.realpath(path), os.path.realpath(folder)
    return path == folder or path.startswith(folder.rstrip(os.sep) + os.sep)


def server_text(approved, name, description):
    """The server's name and description: the options given, else APPROVED/server.json's, else defaults."""
    about = {}
    path = os.path.join(approved, "server.json")
    if os.path.isfile(path):
        with open(path, encoding="utf-8-sig") as f:
            about = json.load(f)
    name = " ".join((name if name is not None else about.get("name") or "Mod server").split())[:MAX_NAME]
    description = " ".join((description if description is not None else about.get("description") or "").split())[:MAX_SERVER_DESCRIPTION]
    return name, description


def write_atomic(path, data):
    """Writes a file under a temporary name, then puts it in place."""
    temporary = path + ".writing"
    with open(temporary, "wb") as f:
        f.write(data)
    os.replace(temporary, path)


def make(approved, out, name=None, description=None, keep_going=False, say=print):
    """Makes the server's files; returns the catalog written (None when nothing was) and the refusals (zip, reason)."""
    approved, out = os.path.abspath(approved), os.path.abspath(out)
    if not os.path.isdir(approved):
        raise SystemExit("no folder %s" % approved)
    if inside(out, approved) or any(inside(approved, os.path.join(out, f)) for f in ("mods", "pictures")):
        raise SystemExit("OUT can't be inside APPROVED, nor APPROVED be OUT's mods/ or pictures/")
    server_name, server_description = server_text(approved, name, description)
    mods, refused, by_id = [], [], {}
    for zip_name in sorted(n for n in os.listdir(approved) if n.lower().endswith(".zip")):
        path = os.path.join(approved, zip_name)
        try:
            entry, picture = read_mod(path)
        except Refused as reason:
            refused.append((zip_name, str(reason)))
            continue
        if entry["id"] in by_id:
            refused.append((zip_name, "%s also holds the mod %s: keep one zip per mod" % (by_id[entry["id"]][0], entry["id"])))
            continue
        by_id[entry["id"]] = (zip_name, path, entry, picture)
    for zip_name, reason in refused:
        say("REFUSED %s: %s" % (zip_name, reason))
    if refused and not keep_going:
        say("NOTHING WRITTEN: %d of the zips refused (--keep-going writes the others)" % len(refused))
        return None, refused
    for folder in ("mods", "pictures"):
        os.makedirs(os.path.join(out, folder), exist_ok=True)
    written = set()
    for zip_name, path, entry, picture in by_id.values():
        download = "mods/" + file_name(entry["id"], entry["version"])
        shutil.copyfile(path, os.path.join(out, download) + ".writing")
        os.replace(os.path.join(out, download) + ".writing", os.path.join(out, download))
        written.add(download)
        entry["download"] = download
        if picture is not None:
            address = "pictures/" + file_name(entry["id"], entry["version"])[:-4] + "." + picture[1]
            write_atomic(os.path.join(out, address), picture[0])
            written.add(address)
            entry["picture"] = address
        mods.append(entry)
        say("ok %s %s (%d bytes%s)" % (entry["id"], entry["version"], entry["size"], ", C#" if entry["csharp"] else ""))
    for folder in ("mods", "pictures"):
        for leftover in os.listdir(os.path.join(out, folder)):
            path = os.path.join(out, folder, leftover)
            if folder + "/" + leftover not in written and os.path.isfile(path):
                os.remove(path)
    order = ("id", "name", "author", "version", "description", "picture", "download", "size", "sha256", "needs", "gameApi", "csharp", "updated")
    mods.sort(key=lambda m: (m["name"].lower(), m["id"]))
    catalog = {
        "format": FORMAT,
        "name": server_name,
        "description": server_description,
        "updated": max((m["updated"] for m in mods), default=stamp(0)),
        "mods": [{k: m[k] for k in order if k in m} for m in mods],
    }
    write_atomic(os.path.join(out, "catalog.json"), (json.dumps(catalog, indent=2, ensure_ascii=False) + "\n").encode("utf-8"))
    say("CATALOG %s: %d mods%s" % (os.path.join(out, "catalog.json"), len(mods), ", %d refused" % len(refused) if refused else ""))
    return catalog, refused


def main(argv=None):
    parser = argparse.ArgumentParser(description="Makes a mod server's files (catalog.json, mods/, pictures/) from a folder of approved mod zips.")
    parser.add_argument("approved", help="the folder of approved mod zips (as Mod Studio's Share this mod writes them)")
    parser.add_argument("out", help="the folder the server serves")
    parser.add_argument("--name", help="the server's name (default: APPROVED/server.json's)")
    parser.add_argument("--description", help="the server's description (default: APPROVED/server.json's)")
    parser.add_argument("--keep-going", action="store_true", help="write the catalog without the refused zips")
    args = parser.parse_args(argv)
    catalog, refused = make(args.approved, args.out, args.name, args.description, args.keep_going)
    return 1 if catalog is None or refused else 0


if __name__ == "__main__":
    sys.exit(main())
