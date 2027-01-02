#!/usr/bin/env python3
"""Makes a mod server's files from a folder of approved mod zips: catalog.json, mods/ and pictures/, in the format
docs/modding/mod-servers.md describes. Each zip is one mod as Mod Studio's Share this mod writes it (<id>/mod.json and
the mod's files under <id>/).

A zip is refused when an entry escapes the mod's folder (an absolute path, a drive, "..", a backslash, a link), holds
what Share leaves out (source/, kit/, bin/, obj/, hidden files, project and backup files), is encrypted or too big, or
its mod.json is missing, unreadable or names another id. A mod's picture is <id>/picture.png (or .jpg) in its zip,
else a picture beside the zip with the zip's name (name.png or name.jpg); its short description is mod.json's
"description", else a text file beside the zip (name.txt).

Each mod's tags are what it holds, worked out from its zip's files as the game works them out (content_tags: a mod
can't be mislabelled), then the tags its maker chose from the game's list (mod.json's "tags"). A mod is mature when its
mod.json says "mature": true or APPROVED/mature.txt names its id (one per line; --mature FILE names another list, for
the reviewer); a mature mod's picture goes in "maturePicture" (none in "picture"), so a game that doesn't know the
mature mark shows no picture rather than an unblurred one. "added" is when the mod first went up: kept from OUT's last
catalog.json for the same id, else now.

APPROVED holds one zip per mod, its current version; APPROVED/earlier/ holds the earlier approved versions of those mods
(any number each), listed in the mod's "earlier" so a game can go back to one. APPROVED/revoked.json lists versions
found harmful ([{"id", "versions", "reason": "malicious", "note"}]): they go in the catalog's "revoked", their zips are
never served, and a mod whose current version is revoked is offered at its newest version that isn't.

The zips are copied to OUT/mods/<id>-<version>.zip, the pictures to OUT/pictures/, and catalog.json is written last;
files of mods/ and pictures/ the catalog no longer names are taken out. Nothing is written while a zip is refused,
unless --keep-going (then the refused ones are left out).

Signing (openssl needed): --make-key KEY makes a key (RSA 3072, the private key encrypted with a passphrase, KEY.pub its
public half); --sign KEY puts the public key in the catalog's "key" and signs the catalog into its "signature" (RSA
PKCS#1 v1.5 with SHA-256 over the file's bytes with the signature's value left out), which games check; --verify FILE
checks a catalog's signature.

Usage: tools/mod-catalog.py APPROVED OUT [--name NAME] [--description TEXT] [--mature FILE] [--keep-going] [--sign KEY]
       tools/mod-catalog.py --make-key KEY
       tools/mod-catalog.py --verify CATALOG [--key KEY.pub]
       The server's name and description default to APPROVED/server.json's "name" and "description".
"""
import argparse
import base64
import datetime
import hashlib
import hmac
import json
import os
import re
import shutil
import stat
import struct
import subprocess
import sys
import tempfile
import zipfile

FORMAT = 1
ID_FORM = re.compile(r"^[A-Za-z0-9][A-Za-z0-9._-]{0,63}$")
MAX_ZIP = 512 * 1024 * 1024
MAX_UNPACKED = 2 * 1024 * 1024 * 1024
MAX_ENTRIES = 20000
MAX_PICTURE = 1024 * 1024
MAX_MANIFEST = 256 * 1024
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
CONTENT_TAGS = ("characters", "abilities", "effects", "adventures", "atlases", "maps", "quests", "encounters", "items", "sounds", "translations", "interface", "csharp")
CHOSEN_TAGS = ("cosmetic", "story", "hard", "easy", "humor", "overhaul", "balance", "quality-of-life")
KINDS = ("units", "abilities", "quests", "encounters", "items", "loottables", "mapmodifiers", "assigners", "adventures", "roster", "atlases")
MOD_FOLDERS = ("strings", "languages", "assets", "scripts", "assemblies", "bundles", "kit", "source", "ui", "particles", "variants", "art", "rig", "sounds", "music", "effects", "projectiles", "maps", "battlefields")
AUDIO = (".wav", ".ogg")
EARLIER = "earlier"
REVOKED_FILE = "revoked.json"
REASONS = ("malicious",)
MAX_NOTE = 300
KEY_BITS = 3072
MIN_KEY_BITS = 2048
MAX_KEY_BITS = 8192
RSA_OID = bytes.fromhex("2a864886f70d010101")
DIGEST_INFO_SHA256 = bytes.fromhex("3031300d060960864801650304020105000420")
SIGNATURE_FIELD = b'"signature"'
BASE64 = re.compile(rb"^[A-Za-z0-9+/]*={0,2}$")


def _inside(path):
    """A mod file's folders and name in lower case, from the mod's folder or, inside packages/, from the first folder of
    content (a kind or one of the game's mod folders), as the game's ModTags reads them."""
    parts = [p for p in path.replace("\\", "/").strip("/").lower().split("/") if p]
    if len(parts) >= 3 and parts[0] == "packages":
        for i in range(2, len(parts) - 1):
            if parts[i] in KINDS or parts[i] in MOD_FOLDERS:
                return parts[i:]
        return []
    return parts


def _tag_of(path):
    """The content tag one file gives, or None (the game's ModTags.WorkedOut, file by file)."""
    parts = _inside(path)
    if len(parts) < 2:
        return None
    top, name = parts[0], parts[-1]
    extension = os.path.splitext(name)[1]
    is_json = extension == ".json"
    if top in ("units", "roster"):
        return "characters" if is_json else None
    if top == "rig":
        return "characters"
    if top == "abilities":
        return "abilities" if is_json else None
    if top in ("particles", "variants"):
        return "effects" if is_json else None
    if top in ("effects", "projectiles"):
        return "effects"
    if top in ("adventures", "assigners"):
        return "adventures" if is_json else None
    if top == "atlases":
        return "atlases" if is_json else None
    if top == "maps":
        return "maps"
    if top == "quests":
        return "quests" if is_json else None
    if top == "encounters":
        return "encounters" if is_json else None
    if top == "battlefields":
        return "encounters"
    if top in ("items", "loottables"):
        return "items" if is_json else None
    if top in ("sounds", "music"):
        return "sounds" if extension in AUDIO else None
    if top == "languages":
        return "translations" if is_json else None
    if top == "strings":
        language = os.path.splitext(name)[0]
        return "translations" if is_json and len(parts) == 2 and language not in ("en", "en_us", "en-us") else None
    if top == "ui":
        return "interface" if is_json else None
    if top == "assets" and len(parts) >= 3:
        bundle = parts[1]
        if bundle == "units":
            return "characters"
        if bundle in ("sounds", "music"):
            return "sounds" if extension in AUDIO else None
        if bundle == "templates":
            return "encounters"
        if bundle == "scenario":
            return "effects" if name in ("fx.json", "projectile.json") else "maps" if name == "map.json" else None
    return None


def content_tags(paths):
    """The tags worked out from a mod's files (their paths from the mod's folder), in the game's order, each once: the
    same as the game's ModTags.WorkedOut (tools/tests and the game's tests check both on one table of cases)."""
    found = set()
    for path in paths:
        tag = _tag_of(path)
        if tag:
            found.add(tag)
        if os.path.splitext(path.lower())[1] in (".cs", ".dll"):
            found.add("csharp")
    return [t for t in CONTENT_TAGS if t in found]


def chosen_tags(tags):
    """The tags a maker chose that the game knows, in the game's order, each once (others dropped)."""
    given = {str(t).strip().lower() for t in tags or [] if isinstance(t, str)}
    return [t for t in CHOSEN_TAGS if t in given]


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


def read_bounded(archive, name, limit, what):
    """An entry's bytes, read no further than limit (its header's size can lie); raises Refused past it, KeyError when
    there is no such entry."""
    info = archive.getinfo(name)
    if info.file_size > limit:
        raise Refused("%s is %d bytes; it can have up to %d" % (what, info.file_size, limit))
    with archive.open(info) as f:
        data = f.read(limit + 1)
    if len(data) > limit:
        raise Refused("%s unpacks past %d bytes" % (what, limit))
    return data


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
        paths = []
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
            paths.append(relative)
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
            manifest = json.loads(read_bounded(archive, mod_id + "/mod.json", MAX_MANIFEST, "its mod.json").decode("utf-8-sig"))
        except KeyError:
            raise Refused("it has no %s/mod.json" % mod_id)
        except (ValueError, UnicodeDecodeError) as error:
            raise Refused("its mod.json can't be read (%s)" % error)
        if not isinstance(manifest, dict):
            raise Refused("its mod.json isn't an object")
        entry = mod_entry(mod_id, manifest, csharp)
        entry["tags"] = content_tags(paths) + chosen_tags(manifest.get("tags") if isinstance(manifest.get("tags"), list) else [])
        entry["mature"] = manifest.get("mature") is True
        found = None
        if picture is not None:
            where = mod_id + "/" + picture.filename.split("/")[-1]
            data = read_bounded(archive, picture.filename, MAX_PICTURE, where)
            found = (data, check_picture(data, where))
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


def mature_list(approved, path=None):
    """The ids the server marks mature: one per line of APPROVED/mature.txt (or the file given), # starting a note."""
    path = path or os.path.join(approved, "mature.txt")
    if not os.path.isfile(path):
        return set()
    with open(path, encoding="utf-8-sig") as f:
        return {line.split("#")[0].strip() for line in f if line.split("#")[0].strip()}


def first_added(out):
    """When each mod first went up, from OUT's last catalog.json (by id), so it stays across updates."""
    path = os.path.join(out, "catalog.json")
    try:
        with open(path, encoding="utf-8-sig") as f:
            last = json.load(f)
        return {m["id"]: m.get("added") or m.get("updated") for m in last.get("mods", []) if isinstance(m, dict) and "id" in m}
    except (OSError, ValueError, AttributeError):
        return {}


def version_key(version):
    """A version's numbers for sorting, with trailing zeros dropped, so 1.2 and 1.2.0 are one version (as the game compares them)."""
    numbers = parse_version(version) or []
    while numbers and numbers[-1] == 0:
        numbers = numbers[:-1]
    return tuple(numbers)


def read_revoked(approved):
    """APPROVED/revoked.json as the catalog writes it: one entry per mod id, its versions (each once) and reason, its
    note when given; raises Refused when it can't be read."""
    path = os.path.join(approved, REVOKED_FILE)
    if not os.path.isfile(path):
        return []
    try:
        with open(path, encoding="utf-8-sig") as f:
            given = json.load(f)
    except (OSError, ValueError) as error:
        raise Refused("%s can't be read (%s)" % (REVOKED_FILE, error))
    if isinstance(given, dict):
        given = given.get("revoked")
    if not isinstance(given, list):
        raise Refused("%s isn't a list of {\"id\", \"versions\", \"reason\"}" % REVOKED_FILE)
    by_id = {}
    for item in given:
        if not isinstance(item, dict) or not isinstance(item.get("id"), str) or not ID_FORM.match(item["id"]):
            raise Refused("%s: %r has no mod id" % (REVOKED_FILE, item))
        versions = item.get("versions")
        if isinstance(versions, str):
            versions = [versions]
        if not isinstance(versions, list) or not versions or any(parse_version(v) is None for v in versions):
            raise Refused("%s: %s's versions %r aren't versions like 1.2.0" % (REVOKED_FILE, item["id"], versions))
        reason = item.get("reason", "malicious")
        if reason not in REASONS:
            raise Refused("%s: %s's reason %r isn't one of %s (a mod taken off for its content is just left out of APPROVED)" % (REVOKED_FILE, item["id"], reason, ", ".join(REASONS)))
        note = " ".join(str(item.get("note") or "").split())
        if len(note) > MAX_NOTE:
            raise Refused("%s: %s's note has %d characters; up to %d" % (REVOKED_FILE, item["id"], len(note), MAX_NOTE))
        made = by_id.setdefault(item["id"].lower(), {"id": item["id"], "versions": [], "reason": reason})
        for version in versions:
            if version_key(version) not in [version_key(v) for v in made["versions"]]:
                made["versions"].append(version.strip())
        if note:
            made["note"] = note
    return [by_id[k] for k in sorted(by_id)]


def is_revoked(revoked, mod_id, version):
    """Whether a mod's version is one the server revoked."""
    return any(r["id"].lower() == mod_id.lower() and version_key(version) in [version_key(v) for v in r["versions"]] for r in revoked)


def der(data, at):
    """A DER element at a place: its tag, its value and where the next element starts."""
    if at + 2 > len(data):
        raise ValueError("cut short")
    tag, length = data[at], data[at + 1]
    at += 2
    if length & 0x80:
        count = length & 0x7F
        if count < 1 or count > 4 or at + count > len(data):
            raise ValueError("a bad length")
        length = int.from_bytes(data[at:at + count], "big")
        at += count
    if at + length > len(data):
        raise ValueError("cut short")
    return tag, data[at:at + length], at + length


def public_numbers(key):
    """An RSA public key's modulus and exponent from its SubjectPublicKeyInfo (DER bytes, or base64 as the catalog's
    "key" holds it); raises ValueError for anything else."""
    data = base64.b64decode(key, validate=True) if isinstance(key, str) else key
    tag, spki, end = der(data, 0)
    if tag != 0x30 or end != len(data):
        raise ValueError("not a public key")
    tag, algorithm, at = der(spki, 0)
    tag_oid, oid, _ = der(algorithm, 0)
    if tag != 0x30 or tag_oid != 0x06 or oid != RSA_OID:
        raise ValueError("not an RSA key")
    tag, bits, _ = der(spki, at)
    if tag != 0x03 or not bits or bits[0] != 0:
        raise ValueError("a bad key")
    tag, numbers, _ = der(bits, 1)
    tag_n, n, at = der(numbers, 0)
    tag_e, e, _ = der(numbers, at)
    if tag != 0x30 or tag_n != 0x02 or tag_e != 0x02:
        raise ValueError("a bad key")
    n, e = int.from_bytes(n, "big"), int.from_bytes(e, "big")
    if not MIN_KEY_BITS <= n.bit_length() <= MAX_KEY_BITS or e < 3 or e % 2 == 0:
        raise ValueError("an RSA key of %d bits; %d to %d are taken" % (n.bit_length(), MIN_KEY_BITS, MAX_KEY_BITS))
    return n, e


def fingerprint(key):
    """A key's fingerprint as players read it: the first 16 hex digits of its SHA-256, in fours."""
    data = base64.b64decode(key) if isinstance(key, str) else key
    digest = hashlib.sha256(data).hexdigest()[:16].upper()
    return " ".join(digest[i:i + 4] for i in range(0, 16, 4))


def rsa_verify(message, signature, key):
    """Whether a signature is RSA PKCS#1 v1.5 with SHA-256 of the message by this public key."""
    n, e = public_numbers(key)
    size = (n.bit_length() + 7) // 8
    if len(signature) != size:
        return False
    number = int.from_bytes(signature, "big")
    if number >= n:
        return False
    made = pow(number, e, n).to_bytes(size, "big")
    expected = b"\x00\x01" + b"\xff" * (size - 3 - len(DIGEST_INFO_SHA256) - 32) + b"\x00" + DIGEST_INFO_SHA256 + hashlib.sha256(message).digest()
    return hmac.compare_digest(made, expected)


def split_signature(data):
    """A catalog's bytes split as games check them: the bytes signed (the file with its signature's value left out) and
    the signature's value; raises ValueError when "signature" isn't the last field, holding base64."""
    at = len(data)
    while at > 0 and data[at - 1] in b" \t\r\n":
        at -= 1
    if at == 0 or data[at - 1:at] != b"}":
        raise ValueError("it doesn't end with }")
    at -= 1
    while at > 0 and data[at - 1] in b" \t\r\n":
        at -= 1
    if at == 0 or data[at - 1:at] != b'"':
        raise ValueError("its last field isn't the signature")
    end = at - 1
    start = data.rfind(b'"', 0, end)
    if start < 0 or not BASE64.match(data[start + 1:end]):
        raise ValueError("its signature isn't base64")
    at = start
    while at > 0 and data[at - 1] in b" \t\r\n":
        at -= 1
    if at == 0 or data[at - 1:at] != b":":
        raise ValueError("its last field isn't the signature")
    at -= 1
    while at > 0 and data[at - 1] in b" \t\r\n":
        at -= 1
    if data[at - len(SIGNATURE_FIELD):at] != SIGNATURE_FIELD:
        raise ValueError("its last field isn't the signature")
    return data[:start + 1] + data[end:], data[start + 1:end].decode("ascii")


def verify_catalog(data, key=None):
    """Checks a catalog's bytes: (True, its key) when it is signed by its own "key" (or the key given), else (False, why)."""
    try:
        catalog = json.loads(data.decode("utf-8-sig"))
    except (ValueError, UnicodeDecodeError) as error:
        return False, "it isn't JSON (%s)" % error
    if not isinstance(catalog, dict) or "signature" not in catalog:
        return False, "it isn't signed"
    try:
        message, value = split_signature(data)
        if value != catalog["signature"]:
            raise ValueError("its last field isn't the signature")
        own = catalog.get("key")
        if key is not None and own != key:
            return False, "it names another key (%s, not %s)" % (fingerprint(own) if isinstance(own, str) else "none", fingerprint(key))
        if not isinstance(own, str):
            return False, "it names no key"
        if not rsa_verify(message, base64.b64decode(value), own):
            return False, "its signature doesn't match its bytes (it was changed after signing, or signed by another key)"
    except ValueError as error:
        return False, "its signature can't be checked: %s" % error
    return True, own


def openssl(arguments, **options):
    """Runs openssl (it asks for a key's passphrase itself, on the terminal); raises SystemExit when it fails."""
    try:
        return subprocess.run(["openssl"] + arguments, check=True, **options)
    except FileNotFoundError:
        raise SystemExit("openssl isn't installed: it makes and uses the signing key")
    except subprocess.CalledProcessError as error:
        raise SystemExit("openssl failed (%s): the key or its passphrase may be wrong" % (error.stderr.decode(errors="replace").strip() if error.stderr else error.returncode))


def passphrase_options(passphrase):
    """openssl's options for a passphrase given on its standard input; none to let it ask on the terminal."""
    return ([], {}) if passphrase is None else (["-passin", "stdin"], {"input": (passphrase + "\n").encode("utf-8"), "stderr": subprocess.PIPE})


def public_key(key_path, passphrase=None):
    """The signing key's public half as the catalog's "key" (base64 DER SubjectPublicKeyInfo): KEY.pub when it is
    there, else made from the private key (openssl may ask for its passphrase)."""
    side = key_path + ".pub"
    if os.path.isfile(side):
        with open(side, encoding="ascii") as f:
            key = "".join(f.read().split())
    else:
        arguments, options = passphrase_options(passphrase)
        key = base64.b64encode(openssl(["pkey", "-in", key_path, "-pubout", "-outform", "DER"] + arguments, stdout=subprocess.PIPE, **options).stdout).decode("ascii")
    public_numbers(key)
    return key


def make_key(key_path, passphrase=True, say=print):
    """Makes a signing key: an RSA key of KEY_BITS bits in KEY (PEM, encrypted with a passphrase openssl asks for,
    readable only by you) and its public half in KEY.pub; returns the public key. Refuses to replace a key."""
    if os.path.exists(key_path):
        raise SystemExit("%s is already there: a server keeps one key (games refuse a changed one)" % key_path)
    os.makedirs(os.path.dirname(os.path.abspath(key_path)), exist_ok=True)
    old = os.umask(0o077)
    try:
        openssl(["genpkey", "-algorithm", "RSA", "-pkeyopt", "rsa_keygen_bits:%d" % KEY_BITS, "-out", key_path] + (["-aes-256-cbc"] if passphrase else []))
    finally:
        os.umask(old)
    os.chmod(key_path, stat.S_IRUSR | stat.S_IWUSR)
    key = base64.b64encode(openssl(["pkey", "-in", key_path, "-pubout", "-outform", "DER"], stdout=subprocess.PIPE).stdout).decode("ascii")
    with open(key_path + ".pub", "w", encoding="ascii") as f:
        f.write(key + "\n")
    say("KEY %s (public half %s.pub), fingerprint %s" % (key_path, key_path, fingerprint(key)))
    return key


def sign_text(text, key_path, passphrase=None):
    """A catalog's text signed: its "key" and an empty "signature" (the last field) already in it, the signature's value
    filled in (openssl asks for the key's passphrase unless one is given); checked against the public key before it is returned."""
    data = text.encode("utf-8")
    message, value = split_signature(data)
    if value:
        raise ValueError("the signature's value must be empty before signing")
    with tempfile.TemporaryDirectory(prefix="mod-catalog-sign-") as temp:
        with open(os.path.join(temp, "catalog"), "wb") as f:
            f.write(message)
        arguments, options = passphrase_options(passphrase)
        openssl(["dgst", "-sha256", "-sign", key_path, "-out", os.path.join(temp, "signature")] + arguments + [os.path.join(temp, "catalog")], **options)
        with open(os.path.join(temp, "signature"), "rb") as f:
            signature = f.read()
    value = base64.b64encode(signature).decode("ascii")
    at = message.rindex(b'"signature"')
    at = message.index(b'""', at) + 1
    signed = message[:at] + value.encode("ascii") + message[at:]
    good, why = verify_catalog(signed)
    if not good:
        raise SystemExit("the signature made doesn't check (%s): is %s.pub the key's own public half?" % (why, key_path))
    return signed


def make(approved, out, name=None, description=None, keep_going=False, say=print, mature=None, sign=None, passphrase=None):
    """Makes the server's files; returns the catalog written (None when nothing was) and the refusals (zip, reason)."""
    approved, out = os.path.abspath(approved), os.path.abspath(out)
    if not os.path.isdir(approved):
        raise SystemExit("no folder %s" % approved)
    if inside(out, approved) or any(inside(approved, os.path.join(out, f)) for f in ("mods", "pictures")):
        raise SystemExit("OUT can't be inside APPROVED, nor APPROVED be OUT's mods/ or pictures/")
    if sign is not None:
        if not os.path.isfile(sign):
            raise SystemExit("no signing key %s (--make-key makes one)" % sign)
        if inside(sign, approved) or inside(sign, out):
            raise SystemExit("the signing key %s is inside APPROVED or OUT: keep it elsewhere, it must never be published" % sign)
    server_name, server_description = server_text(approved, name, description)
    marked = mature_list(approved, mature)
    added = first_added(out)
    now = stamp(int(datetime.datetime.now(datetime.timezone.utc).timestamp()))
    refused = []
    try:
        revoked = read_revoked(approved)
    except Refused as reason:
        revoked = []
        refused.append((REVOKED_FILE, str(reason)))
    mods, by_id = [], {}
    for zip_name in sorted(n for n in os.listdir(approved) if n.lower().endswith(".zip")):
        path = os.path.join(approved, zip_name)
        try:
            entry, picture = read_mod(path)
        except Refused as reason:
            refused.append((zip_name, str(reason)))
            continue
        if entry["id"] in by_id:
            refused.append((zip_name, "%s also holds the mod %s: keep one zip per mod (earlier versions go in %s/)" % (by_id[entry["id"]][0], entry["id"], EARLIER)))
            continue
        by_id[entry["id"]] = (zip_name, path, entry, picture)
    earlier = {}
    folder = os.path.join(approved, EARLIER)
    for zip_name in sorted(n for n in os.listdir(folder) if n.lower().endswith(".zip")) if os.path.isdir(folder) else []:
        shown = EARLIER + "/" + zip_name
        path = os.path.join(folder, zip_name)
        try:
            entry, picture = read_zip(path)
        except Refused as reason:
            refused.append((shown, str(reason)))
            continue
        current = by_id.get(entry["id"])
        if current is None:
            say("not served %s: no current zip of %s in APPROVED" % (shown, entry["id"]))
            continue
        if version_key(entry["version"]) >= version_key(current[2]["version"]):
            refused.append((shown, "its version %s isn't older than the current %s %s" % (entry["version"], entry["id"], current[2]["version"])))
            continue
        same = earlier.setdefault(entry["id"], [])
        if any(version_key(e["version"]) == version_key(entry["version"]) for _, _, e, _ in same):
            refused.append((shown, "%s %s is in %s/ twice" % (entry["id"], entry["version"], EARLIER)))
            continue
        entry["size"] = os.path.getsize(path)
        entry["sha256"] = sha256(path)
        entry["updated"] = stamp(int(os.stat(path).st_mtime))
        same.append((shown, path, entry, picture))
    for zip_name, reason in refused:
        say("REFUSED %s: %s" % (zip_name, reason))
    if refused and not keep_going:
        say("NOTHING WRITTEN: %d of the zips refused (--keep-going writes the others)" % len(refused))
        return None, refused
    copies, pictures = [], []
    for zip_name, path, entry, picture in by_id.values():
        versions = [(path, entry, picture)] + [(p, e, c) for _, p, e, c in sorted(earlier.get(entry["id"], []), key=lambda x: version_key(x[2]["version"]), reverse=True)]
        served = [v for v in versions if not is_revoked(revoked, entry["id"], v[1]["version"])]
        for _, gone, _ in versions:
            if is_revoked(revoked, entry["id"], gone["version"]):
                say("revoked %s %s: not served" % (gone["id"], gone["version"]))
        if not served:
            say("revoked every version of %s: only its revocation is in the catalog" % entry["id"])
            continue
        path, entry, picture = served[0]
        entry = dict(entry)
        download = "mods/" + file_name(entry["id"], entry["version"])
        copies.append((path, download))
        entry["download"] = download
        entry["mature"] = entry.get("mature") or entry["id"] in marked
        entry["added"] = added.get(entry["id"]) or now
        if picture is not None:
            address = "pictures/" + file_name(entry["id"], entry["version"])[:-4] + "." + picture[1]
            pictures.append((address, picture[0]))
            entry["maturePicture" if entry["mature"] else "picture"] = address
        if not entry["mature"]:
            del entry["mature"]
        entry["earlier"] = []
        for earlier_path, older, _ in served[1:]:
            older_download = "mods/" + file_name(older["id"], older["version"])
            copies.append((earlier_path, older_download))
            made = {"version": older["version"], "download": older_download, "size": older["size"], "sha256": older["sha256"], "needs": older["needs"]}
            if "gameApi" in older:
                made["gameApi"] = older["gameApi"]
            made["csharp"] = older["csharp"]
            made["updated"] = older["updated"]
            entry["earlier"].append(made)
        if not entry["earlier"]:
            del entry["earlier"]
        mods.append(entry)
        say("ok %s %s (%d bytes%s%s; %s)%s" % (entry["id"], entry["version"], entry["size"], ", C#" if entry["csharp"] else "", ", mature" if entry.get("mature") else "", ", ".join(entry["tags"]) or "no tags",
                                                "; earlier " + ", ".join(e["version"] for e in entry.get("earlier", [])) if entry.get("earlier") else ""))
    order = ("id", "name", "author", "version", "description", "picture", "maturePicture", "download", "size", "sha256", "needs", "gameApi", "csharp", "tags", "mature", "added", "updated", "earlier")
    mods.sort(key=lambda m: (m["name"].lower(), m["id"]))
    catalog = {
        "format": FORMAT,
        "name": server_name,
        "description": server_description,
        "updated": max((m["updated"] for m in mods), default=stamp(0)),
        "mods": [{k: m[k] for k in order if k in m} for m in mods],
    }
    if revoked:
        catalog["revoked"] = revoked
    if sign is not None:
        catalog["key"] = public_key(sign, passphrase)
        catalog["signature"] = ""
    text = json.dumps(catalog, indent=2, ensure_ascii=False) + "\n"
    data = sign_text(text, sign, passphrase) if sign is not None else text.encode("utf-8")
    if sign is not None:
        catalog["signature"] = json.loads(data.decode("utf-8"))["signature"]
    for folder in ("mods", "pictures"):
        os.makedirs(os.path.join(out, folder), exist_ok=True)
    written = set()
    for path, download in copies:
        shutil.copyfile(path, os.path.join(out, download) + ".writing")
        os.replace(os.path.join(out, download) + ".writing", os.path.join(out, download))
        written.add(download)
    for address, picture in pictures:
        write_atomic(os.path.join(out, address), picture)
        written.add(address)
    for folder in ("mods", "pictures"):
        for leftover in os.listdir(os.path.join(out, folder)):
            path = os.path.join(out, folder, leftover)
            if folder + "/" + leftover not in written and os.path.isfile(path):
                os.remove(path)
    write_atomic(os.path.join(out, "catalog.json"), data)
    say("CATALOG %s: %d mods%s%s%s" % (os.path.join(out, "catalog.json"), len(mods), ", %d revoked" % len(revoked) if revoked else "", ", signed by %s" % fingerprint(catalog["key"]) if sign is not None else ", not signed",
                                      ", %d refused" % len(refused) if refused else ""))
    return catalog, refused


def main(argv=None):
    parser = argparse.ArgumentParser(description="Makes a mod server's files (catalog.json, mods/, pictures/) from a folder of approved mod zips.")
    parser.add_argument("approved", nargs="?", help="the folder of approved mod zips (as Mod Studio's Share this mod writes them)")
    parser.add_argument("out", nargs="?", help="the folder the server serves")
    parser.add_argument("--name", help="the server's name (default: APPROVED/server.json's)")
    parser.add_argument("--description", help="the server's description (default: APPROVED/server.json's)")
    parser.add_argument("--mature", help="a file of mod ids the server marks mature, one per line (default: APPROVED/mature.txt)")
    parser.add_argument("--keep-going", action="store_true", help="write the catalog without the refused zips")
    parser.add_argument("--sign", metavar="KEY", help="sign the catalog with this key (made by --make-key; openssl asks for its passphrase)")
    parser.add_argument("--make-key", metavar="KEY", help="make a signing key in KEY (encrypted with a passphrase) and KEY.pub, then stop")
    parser.add_argument("--verify", metavar="CATALOG", help="check a catalog.json's signature, then stop")
    parser.add_argument("--key", metavar="KEY.pub", help="with --verify: the key it must be signed by")
    args = parser.parse_args(argv)
    if args.make_key:
        make_key(args.make_key)
        return 0
    if args.verify:
        with open(args.verify, "rb") as f:
            data = f.read()
        key = None
        if args.key:
            with open(args.key, encoding="ascii") as f:
                key = "".join(f.read().split())
        good, what = verify_catalog(data, key)
        print("SIGNED by %s: good" % fingerprint(what) if good else "NOT GOOD: %s" % what)
        return 0 if good else 1
    if not args.approved or not args.out:
        parser.error("APPROVED and OUT are needed (or --make-key, or --verify)")
    catalog, refused = make(args.approved, args.out, args.name, args.description, args.keep_going, mature=args.mature, sign=args.sign)
    return 1 if catalog is None or refused else 0


if __name__ == "__main__":
    sys.exit(main())
