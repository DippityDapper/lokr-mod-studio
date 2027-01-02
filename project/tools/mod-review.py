#!/usr/bin/env python3
"""Reviews a mod zip sent to a mod server before it is approved: one report of pass, flag and refuse lines, as text and
as JSON (docs/modding/mod-servers.md, "Reviewing uploads"). Every version is reviewed in full: an update gets every check
again, opened by what changed since the approved version.

  a  the zip and its sizes: the game's zip rules (tools/mod-catalog.py), real bytes counted while unpacking (headers can
     lie), entries sharing data, a file packed more than 200:1 (past 1 MiB), bytes no entry holds
  b  the files: only kinds mods carry (JSON, PNG and JPEG, WAV and OGG, text, C# under scripts/, Unity bundles under
     bundles/<platform>/), each checked by its first bytes; anything that starts like a program is refused
  c  the game's own content check of it, sandboxed (bwrap: no network, an empty home, the game read-only, the mods in a
     throwaway folder), with the moddable game (--game): what loaded, errors, conflicts, what it adds or replaces, and
     files it wrote outside the game's own; with strace installed, connections tried, programs started and files opened
  d  copies of the game's files: every file matched against an index made once from the game (--make-index): an exact
     copy is refused, a picture that looks like one of the game's is flagged
  e  a malware scan with ClamAV (clamscan) when it is installed and has signatures (freshclam fetches them; this tool
     never does)
  f  the C# read by meaning with the game's own scanner (the moddable game's -lokr-review-scan; --game): files outside
     the mod, the network, programs, code loaded while running, native calls, the registry and environment, hiding
     patterns, the game's parts that reach files or the network; each .cs is shown whole at the end, flagged lines marked
  g  precompiled DLLs: refused (send C# source in scripts/ instead)
  h  changes since the approved version (--previous): files added, removed and changed, the C# diff first
  i  clashes with the server's approved mods (--approved): the mod id (taken by another modder, or not newer than the
     approved version), the name, what it needs, and content ids (units, abilities, quests, text keys, C# classes, ...)
     another mod also has; each approved mod's ids are kept in APPROVED/contents/<id>.json when present
  j  mature content: whether mod.json says "mature", and words that suggest it (the server's rules.json adds its own)
and the questions the server's own rules (rules.json) ask the reviewer. A flag is a question for the reviewer, not a
verdict; no check can promise a mod is safe.

Usage: tools/mod-review.py ZIP [--approved DIR] [--previous ZIP] [--rules FILE] [--modder NAME] [--game DIR]
                           [--index FILE] [--clamscan PATH] [--clamav-db DIR] [--out DIR] [--json] [--no-sandbox-check]
       tools/mod-review.py --make-index [--steam-game DIR] [--rip DIR] [--index FILE]
  ZIP         the mod's zip, as Mod Studio's Share this mod writes it
  --approved  the server's folder of approved zips (as tools/mod-catalog.py reads it); its rules.json is the default --rules
  --previous  the approved zip of the mod's last version (default: the approved folder's zip of the same mod)
  --modder    who sent it (the invite key's name): the id must be theirs and mod.json's author must be them
  --game      the moddable game's folder (or its program) for c and f
  --out       write <id>-<version>.review.txt and .review.json there (default: the text to stdout)
  --json      print the JSON form instead of the text
Exit code: 0 when every check passed, 1 when something is flagged or a check didn't run, 2 when something is refused,
64 for bad arguments.
"""
import argparse
import difflib
import gzip
import hashlib
import importlib.util
import io
import json
import os
import re
import shutil
import struct
import subprocess
import sys
import tempfile
import time
import zipfile
import zlib

HERE = os.path.dirname(os.path.abspath(__file__))
FORMAT = 1
LEVELS = ("refuse", "flag", "skip", "note", "pass")
SHOWN = {"refuse": "REFUSE", "flag": "FLAG", "skip": "NOT RUN", "note": "NOTE", "pass": "PASS"}
TITLES = {
    "a": "Zip and sizes",
    "b": "Files",
    "c": "The game's content check (sandboxed)",
    "d": "Copies of the game's files",
    "e": "Malware scan",
    "f": "The C# (read by meaning)",
    "g": "Precompiled DLLs",
    "h": "Changes since the approved version",
    "i": "Clashes with the server's mods",
    "j": "Mature content",
}
ORDER = "abcdefghij"
MAX_RATIO = 200
RATIO_FROM = 1024 * 1024
CHUNK = 1024 * 1024
PROGRAM_STARTS = (b"MZ", b"\x7fELF", b"\xfe\xed\xfa\xce", b"\xfe\xed\xfa\xcf", b"\xce\xfa\xed\xfe", b"\xcf\xfa\xed\xfe", b"\xca\xfe\xba\xbe", b"#!")
PICTURE_EXTENSIONS = (".png", ".jpg", ".jpeg")
SOUND_EXTENSIONS = (".wav", ".ogg")
TEXT_EXTENSIONS = (".txt", ".md")
TEXT_NAMES = ("license", "licence", "copying", "credits", "notice", "authors", "readme")
KINDS = {"units": "balance/unitdefinitions", "abilities": "balance/abilitiesscript", "quests": "balance/quests", "encounters": "balance/encounters",
         "items": "balance/content/items", "loottables": "balance/content/loottables", "mapmodifiers": "balance/content/mapmodifiers",
         "assigners": "balance/questsassigners", "adventures": "balance/adventures", "roster": "balance/heroroster", "atlases": "balance/atlases"}
SINGULAR = {"units": "unit", "abilities": "ability", "quests": "quest", "encounters": "encounter", "items": "item", "loottables": "loot table",
            "mapmodifiers": "map buff", "assigners": "quest assigner", "adventures": "adventure", "roster": "roster entry", "atlases": "atlas"}
MOD_FOLDERS = ("strings", "languages", "assets", "scripts", "assemblies", "bundles", "kit", "source", "ui", "particles", "variants",
               "art", "rig", "sounds", "music", "effects", "projectiles", "maps", "battlefields")
NAMED_ASSETS = {"art": "images", "rig": "units", "sounds": "sounds", "music": "music", "effects": "scenario", "projectiles": "scenario",
                "maps": "scenario", "battlefields": "templates"}
NAMED_FILES = {"map.json": "map", "marker.json": "node marker", "comic.json": "comic", "piece.json": "map piece", "board.json": "battlefield",
               "fx.json": "effect", "projectile.json": "projectile", "rig.json": "rig"}
MATURE_WORDS = ("gore", "gory", "nsfw", "nude", "nudity", "naked", "sex", "sexual", "porn", "fuck", "shit")
GAME_NAMES = ("legends.x86_64", "legends.exe", "Legends.x86_64")
PLAYER_SECONDS = 600
LOCAL_HEADER = struct.Struct("<4s5H3I2H")
INDEX_FORMAT = 2
THUMB = 16
FLAT = 2.0
ALIKE = 0.98
COARSE_ALIKE = 0.85


def load_tool(name, file):
    """One of the tools/ scripts beside this one as a module."""
    spec = importlib.util.spec_from_file_location(name, os.path.join(HERE, file))
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


CATALOG = load_tool("mod_catalog", "mod-catalog.py")


class Report:
    """The review's lines by check, what it found (the mod, its files, its C#, its changes, its content ids) and the
    questions for the reviewer."""

    def __init__(self, zip_path):
        self.zip = {"file": os.path.basename(zip_path), "size": os.path.getsize(zip_path) if os.path.isfile(zip_path) else 0,
                    "sha256": CATALOG.sha256(zip_path) if os.path.isfile(zip_path) else ""}
        self.mod = {}
        self.lines = {check: [] for check in ORDER}
        self.csharp = {"files": {}, "findings": [], "errors": [], "outside": [], "summary": []}
        self.changes = None
        self.contents = []
        self.questions = []
        self.pictures = []
        self.rules = None
        self.modder = None
        self.changes_previous = None
        self.approved = None

    def add(self, check, level, text, file=None, line=None):
        """Adds a line to a check."""
        entry = {"level": level, "text": text}
        if file:
            entry["file"] = file
        if line:
            entry["line"] = line
        self.lines[check].append(entry)

    def counts(self):
        """How many lines of each level."""
        return {level: sum(1 for lines in self.lines.values() for l in lines if l["level"] == level) for level in LEVELS}

    def verdict(self):
        """refuse when anything is refused, flag when anything is flagged or didn't run, else pass."""
        counts = self.counts()
        return "refuse" if counts["refuse"] else "flag" if counts["flag"] or counts["skip"] else "pass"

    def as_json(self):
        """The report as the JSON form."""
        return {"format": FORMAT, "tool": "mod-review", "zip": self.zip, "mod": self.mod, "modder": self.modder, "rules": self.rules,
                "verdict": self.verdict(), "counts": self.counts(),
                "checks": [{"id": c, "title": TITLES[c], "lines": self.lines[c]} for c in self.check_order() if self.lines[c]],
                "csharp": self.csharp, "changes": self.changes, "contents": [list(c) for c in self.contents], "pictures": self.pictures,
                "questions": self.questions}

    def check_order(self):
        """The checks in the order the report shows them: an update's changes first."""
        return ("h" + ORDER.replace("h", "")) if self.changes else ORDER

    def as_text(self):
        """The report as text: the verdict, each check's lines, the changes' diffs, the reviewer's questions, every .cs whole."""
        out = []
        mod = self.mod
        title = "MOD REVIEW: %s %s" % (mod.get("id", "?"), mod.get("version", "?"))
        if mod.get("name"):
            title += ' "%s"' % mod["name"]
        if mod.get("author"):
            title += " by %s" % mod["author"]
        out.append(title)
        out.append("zip: %s, %d bytes, sha256 %s" % (self.zip["file"], self.zip["size"], self.zip["sha256"]))
        out.append("sent by: %s" % (self.modder or "not given (--modder)"))
        if self.rules:
            out.append("server rules: %s" % self.rules.get("name", "rules.json"))
        counts = self.counts()
        out.append("VERDICT: %s (%d refused, %d flagged, %d not run, %d notes, %d passed)" % (
            self.verdict().upper(), counts["refuse"], counts["flag"], counts["skip"], counts["note"], counts["pass"]))
        out.append("")
        for check in self.check_order():
            if not self.lines[check]:
                continue
            out.append("%s. %s" % (check, TITLES[check]))
            for line in self.lines[check]:
                where = ""
                if line.get("file"):
                    where = line["file"] + ("(%d)" % line["line"] if line.get("line") else "") + ": "
                out.append("  %-7s %s%s" % (SHOWN[line["level"]], where, line["text"]))
            if check == "h" and self.changes:
                for path, diff in self.changes.get("diffs", {}).items():
                    out.append("  --- diff of %s" % path)
                    out.extend("    " + d for d in diff.splitlines())
            out.append("")
        if self.questions:
            out.append("For the reviewer (the server's rules)")
            out.extend("  [ ] " + q for q in self.questions)
            out.append("")
        if self.csharp["files"]:
            out.append("THE C# FILES (every line; >> marks a line with a finding)")
            by_line = {}
            for finding in self.csharp["findings"]:
                by_line.setdefault((finding["file"], finding["line"]), []).append(finding)
            for path, text in sorted(self.csharp["files"].items()):
                lines = text.rstrip("\n").split("\n")
                out.append("--- %s (%d lines)" % (path, len(lines)))
                for number, content in enumerate(lines, 1):
                    found = by_line.get((path, number), [])
                    mark = ">>" if found else "  "
                    note = ("   [" + "; ".join("%s: %s" % (f["kind"], f["symbol"]) for f in found) + "]") if found else ""
                    out.append("%s %4d  %s%s" % (mark, number, content.rstrip("\r").expandtabs(4), note))
            out.append("")
        return "\n".join(out).rstrip("\n") + "\n"


def mod_files(root):
    """A mod folder's files as paths from the folder (/ between folders), sorted."""
    found = []
    for folder, _, names in os.walk(root):
        for name in names:
            found.append(os.path.relpath(os.path.join(folder, name), root).replace(os.sep, "/"))
    return sorted(found)


def local_span(archive_file, info):
    """Where an entry's bytes lie in the zip: its local header's start and its data's end."""
    archive_file.seek(info.header_offset)
    header = archive_file.read(LOCAL_HEADER.size)
    if len(header) < LOCAL_HEADER.size or header[:4] != b"PK\x03\x04":
        return None
    fields = LOCAL_HEADER.unpack(header)
    name_length, extra_length = fields[9], fields[10]
    return info.header_offset, info.header_offset + LOCAL_HEADER.size + name_length + extra_length + info.compress_size


def unpack(path, into, report=None, check="a"):
    """Unpacks a mod's zip into a folder, checked as the game checks it (tools/mod-catalog.py's read_zip) and counting
    the bytes each entry really holds; its catalog entry, picture and the mod's folder, or None when it was refused (the
    reasons added to the report)."""
    def refuse(text, file=None):
        if report is not None:
            report.add(check, "refuse", text, file)
        return None
    with open(path, "rb") as f:
        start = f.read(4)
    if start != b"PK\x03\x04":
        if any(start.startswith(p) for p in PROGRAM_STARTS):
            return refuse("the zip starts like a program, not a zip (a self-extracting archive or an executable)")
        return refuse("the zip doesn't start as a zip does")
    try:
        entry, picture = CATALOG.read_zip(path)
    except CATALOG.Refused as reason:
        return refuse("the game would refuse it: %s" % reason)
    except (zipfile.BadZipFile, zlib.error, EOFError, NotImplementedError, OSError) as error:
        return refuse("it can't be read as a zip (%s)" % error)
    mod_root = os.path.join(into, entry["id"])
    total = 0
    with zipfile.ZipFile(path) as archive, open(path, "rb") as raw:
        spans = []
        for info in archive.infolist():
            span = local_span(raw, info)
            if span is None:
                return refuse("its entry %s has no local header where the zip says" % info.filename)
            spans.append((span, info.filename))
        spans.sort()
        for (before, name_before), (after, name_after) in zip(spans, spans[1:]):
            if after[0] < before[1]:
                return refuse("its entries %s and %s share bytes (a zip bomb's trick)" % (name_before, name_after))
        loose = getattr(archive, "start_dir", 0) - sum(end - begin for (begin, end), _ in spans)
        if report is not None and loose > 0:
            report.add(check, "flag", "%d bytes of the zip are in no file (data hidden between its files)" % loose)
        for info in archive.infolist():
            name = info.filename
            if info.is_dir():
                continue
            target = os.path.join(into, *name.split("/"))
            os.makedirs(os.path.dirname(target), exist_ok=True)
            real = 0
            try:
                with archive.open(info) as source, open(target, "wb") as sink:
                    while True:
                        block = source.read(CHUNK)
                        if not block:
                            break
                        real += len(block)
                        total += len(block)
                        if real > info.file_size:
                            return refuse("it holds more bytes than its header says", name)
                        if total > CATALOG.MAX_UNPACKED:
                            return refuse("it unpacks to more than %d bytes" % CATALOG.MAX_UNPACKED)
                        if real > RATIO_FROM and real > MAX_RATIO * max(1, info.compress_size):
                            return refuse("it is packed more than %d:1 (over %d bytes from %d), so it is refused" % (MAX_RATIO, real, info.compress_size), name)
                        sink.write(block)
            except (zipfile.BadZipFile, zlib.error, EOFError, NotImplementedError) as error:
                return refuse("it can't be unpacked (%s)" % error, name)
            if real != info.file_size:
                return refuse("it holds %d bytes, not the %d its header says" % (real, info.file_size), name)
    if report is not None:
        files = mod_files(mod_root)
        report.add(check, "pass", "the game's zip rules hold: %d files, %d bytes packed, %d unpacked (counted)" % (len(files), os.path.getsize(path), total))
    return entry, picture, mod_root


def starts(path, size=16):
    """A file's first bytes."""
    with open(path, "rb") as f:
        return f.read(size)


def read_text(path):
    """A file as UTF-8 text (a BOM allowed), or None when it isn't (or holds a NUL)."""
    with open(path, "rb") as f:
        data = f.read()
    if b"\x00" in data:
        return None
    try:
        return data.decode("utf-8-sig")
    except UnicodeDecodeError:
        return None


def strip_comments(text):
    """JSON text without // and /* */ comments outside strings (the game reads JSON with comments)."""
    out, i, quote = [], 0, False
    while i < len(text):
        c = text[i]
        if quote:
            out.append(c)
            if c == "\\" and i + 1 < len(text):
                out.append(text[i + 1])
                i += 1
            elif c == '"':
                quote = False
        elif c == '"':
            quote = True
            out.append(c)
        elif text.startswith("//", i):
            end = text.find("\n", i)
            i = len(text) if end < 0 else end
            continue
        elif text.startswith("/*", i):
            end = text.find("*/", i + 2)
            i = len(text) if end < 0 else end + 2
            continue
        else:
            out.append(c)
        i += 1
    return "".join(out)


def parse_json(text):
    """JSON the way the game reads it (comments and trailing commas allowed), or raises ValueError."""
    stripped = re.sub(r",(\s*[\]}])", r"\1", strip_comments(text))
    return json.loads(stripped)


def in_folder(relative, folder):
    """Whether a mod file is in one of the mod's folders of that name: at its root (scripts/...) or in a package
    (packages/<package>/scripts/...); the path inside the folder, or None."""
    parts = relative.split("/")
    if len(parts) >= 2 and parts[0].lower() == folder:
        return "/".join(parts[1:])
    if len(parts) >= 4 and parts[0].lower() == "packages":
        for i in range(2, len(parts) - 1):
            if parts[i].lower() == folder:
                return "/".join(parts[i + 1:])
            if parts[i].lower() in KINDS or parts[i].lower() in MOD_FOLDERS:
                return None
    return None


def check_files(root, files, report):
    """b: every file is a kind mods carry, by its folder, its name and its first bytes; g: no DLLs."""
    counts = {}
    dlls = []
    for relative in files:
        path = os.path.join(root, *relative.split("/"))
        lower = relative.lower()
        head = starts(path)
        name = lower.rsplit("/", 1)[-1]
        if lower.endswith(".dll") or in_folder(lower, "assemblies") is not None:
            dlls.append(relative)
            continue
        if any(head.startswith(p) for p in PROGRAM_STARTS):
            report.add("b", "refuse", "starts like a program (%r)" % head[:4], relative)
            continue
        inside_bundles = in_folder(lower, "bundles")
        if inside_bundles is not None:
            if "/" not in inside_bundles:
                report.add("b", "refuse", "a bundle belongs in bundles/<platform>/", relative)
            elif name.endswith(".manifest"):
                if read_text(path) is None:
                    report.add("b", "refuse", "a bundle's .manifest that isn't text", relative)
                else:
                    counts["bundle files"] = counts.get("bundle files", 0) + 1
            elif head.startswith(b"UnityFS"):
                counts["bundle files"] = counts.get("bundle files", 0) + 1
            else:
                report.add("b", "refuse", "isn't a Unity asset bundle (UnityFS)", relative)
            continue
        if name.endswith(".cs"):
            if in_folder(lower, "scripts") is None:
                report.add("b", "refuse", "C# outside scripts/ (the game compiles only scripts/**/*.cs)", relative)
            elif read_text(path) is None:
                report.add("b", "refuse", "C# that isn't UTF-8 text", relative)
            else:
                counts["C#"] = counts.get("C#", 0) + 1
            continue
        if name.endswith(".json"):
            text = read_text(path)
            if text is None:
                report.add("b", "refuse", "JSON that isn't UTF-8 text", relative)
                continue
            try:
                parse_json(text)
            except ValueError as error:
                report.add("b", "flag", "doesn't read as JSON (%s): the game may not load it" % error, relative)
            counts["JSON"] = counts.get("JSON", 0) + 1
            continue
        if name.endswith(".png"):
            ok = head.startswith(b"\x89PNG\r\n\x1a\n")
        elif name.endswith((".jpg", ".jpeg")):
            ok = head.startswith(b"\xff\xd8\xff")
        elif name.endswith(".wav"):
            ok = head[:4] == b"RIFF" and head[8:12] == b"WAVE"
        elif name.endswith(".ogg"):
            ok = head.startswith(b"OggS")
        elif name.endswith(TEXT_EXTENSIONS) or name in TEXT_NAMES:
            ok = read_text(path) is not None
        else:
            report.add("b", "refuse", "a kind of file mods don't carry (%s)" % (os.path.splitext(name)[1] or "no extension"), relative)
            continue
        kind = "pictures" if name.endswith(PICTURE_EXTENSIONS) else "sounds" if name.endswith(SOUND_EXTENSIONS) else "text"
        if not ok:
            report.add("b", "refuse", "isn't what its name says (a %s file that starts %r)" % (os.path.splitext(name)[1] or "text", head[:8]), relative)
            continue
        counts[kind] = counts.get(kind, 0) + 1
    if not any(l["level"] == "refuse" for l in report.lines["b"]):
        report.add("b", "pass", "every file is a kind mods carry: " + (", ".join("%d %s" % (n, k) for k, n in sorted(counts.items())) or "none"))
    for dll in dlls:
        report.add("g", "refuse", "a precompiled assembly: this server takes C# only as source in scripts/, which the game compiles and the review reads", dll)
    if not dlls:
        report.add("g", "pass", "no precompiled DLLs")


def file_sha(path):
    """A file's SHA-256."""
    return CATALOG.sha256(path)


def changes_since(previous_root, root, report):
    """h: the files added, removed and changed since the approved version, the C# diff first, then the other text
    files' diffs."""
    before, after = set(mod_files(previous_root)), set(mod_files(root))
    added, removed = sorted(after - before), sorted(before - after)
    changed = sorted(p for p in after & before if file_sha(os.path.join(previous_root, p)) != file_sha(os.path.join(root, p)))
    changes = {"previous": report.changes_previous, "added": added, "removed": removed, "changed": changed,
               "unchanged": len(after & before) - len(changed), "diffs": {}}
    csharp = [p for p in added + changed + removed if p.lower().endswith(".cs")]
    if csharp:
        report.add("h", "flag", "its C# changed: %d of its .cs files added, changed or removed; read the diff below and every file at the end" % len(csharp))
    report.add("h", "note", "%d added, %d removed, %d changed, %d the same" % (len(added), len(removed), len(changed), changes["unchanged"]))
    for kind, paths in (("added", added), ("removed", removed), ("changed", changed)):
        for path in sorted(paths, key=lambda p: (not p.lower().endswith(".cs"), p)):
            report.add("h", "note", kind, path)
    for path in sorted(added + changed + removed, key=lambda p: (not p.lower().endswith(".cs"), p)):
        old = read_text(os.path.join(previous_root, *path.split("/"))) if path in before else ""
        new = read_text(os.path.join(root, *path.split("/"))) if path in after else ""
        if old is None or new is None:
            continue
        diff = "".join(difflib.unified_diff(old.splitlines(True), new.splitlines(True), "before/" + path, "now/" + path))
        if diff:
            changes["diffs"][path] = diff if diff.endswith("\n") else diff + "\n"
    report.changes = changes


def load_rules(path):
    """A server's rules.json (what it refuses, what must be tagged mature, its words, its limits), or None."""
    if not path or not os.path.isfile(path):
        return None
    with open(path, encoding="utf-8-sig") as f:
        rules = json.load(f)
    if not isinstance(rules, dict):
        raise SystemExit("rules: %s isn't a JSON object" % path)
    return rules


def check_rules(entry, root, files, report):
    """j and the reviewer's questions: whether it says it is mature, the words that suggest mature or refused content
    (the defaults and the server's), and the questions the server's rules ask."""
    rules = report.rules or {}
    manifest = read_manifest(root)
    mature = manifest.get("mature") is True
    tags = [t for t in manifest.get("tags") or [] if isinstance(t, str)]
    marked = getattr(CATALOG, "mature_list", None)
    if marked is not None and report.approved and entry["id"] in marked(report.approved):
        report.add("j", "note", "the server marks it mature (its mature list)")
        mature = True
    worked_out = getattr(CATALOG, "content_tags", None)
    if worked_out is not None:
        report.add("j", "note", "tags worked out from its files: %s" % (", ".join(worked_out(files)) or "none"))
    words = rules.get("words") or {}
    mature_words = sorted(set(w.lower() for w in list(MATURE_WORDS) + list(words.get("mature") or [])))
    refuse_words = sorted(set(w.lower() for w in words.get("refuse") or []))
    report.add("j", "note", "mod.json says it is %s%s" % ("mature" if mature else "not mature", "; its tags: " + ", ".join(tags) if tags else ""))
    texts = [("mod.json", " ".join(str(manifest.get(k) or "") for k in ("name", "description")))]
    texts.append(("file names", " ".join(files)))
    for relative in files:
        if relative.lower().endswith(TEXT_EXTENSIONS) or in_folder(relative.lower(), "strings") is not None and relative.lower().endswith(".json"):
            text = read_text(os.path.join(root, *relative.split("/")))
            if text is not None:
                texts.append((relative, text))
    found_mature, found_refused = {}, {}
    for where, text in texts:
        lowered = text.lower()
        for word in mature_words:
            if re.search(r"(?<![a-z])" + re.escape(word) + r"(?![a-z])", lowered):
                found_mature.setdefault(word, []).append(where)
        for word in refuse_words:
            if re.search(r"(?<![a-z])" + re.escape(word) + r"(?![a-z])", lowered):
                found_refused.setdefault(word, []).append(where)
    for word, places in sorted(found_mature.items()):
        level = "note" if mature else "flag"
        report.add("j", level, "mentions %r (%s)%s" % (word, ", ".join(places[:3]), "" if mature else ": it doesn't say it is mature"))
    for word, places in sorted(found_refused.items()):
        report.add("j", "flag", "has a word the server's rules name (%s): read it" % ", ".join(places[:3]))
    pictures = [f for f in files if f.lower().endswith(PICTURE_EXTENSIONS)]
    report.pictures = pictures
    if pictures:
        report.add("j", "note", "%d picture%s: no check judges a picture, so look at each" % (len(pictures), "" if len(pictures) == 1 else "s"))
    if not found_mature and not found_refused:
        report.add("j", "pass", "no words that suggest mature content")
    questions = []
    for item in rules.get("refuse") or []:
        if isinstance(item, str) and item:
            questions.append("Not taken here: %s. Does it have any? Then reject it." % item.rstrip("."))
    mature_only = rules.get("matureOnlyTagged") or []
    if mature_only:
        questions.append("Only when it says it is mature: %s. Does it have any? Then it must say so (it says it is %s)." % (", ".join(mature_only), "mature" if mature else "not mature"))
    questions.append("Is it the modder's own work, or work they may share, credited?")
    for item in rules.get("ask") or []:
        questions.append(item)
    report.questions = questions


def read_manifest(root):
    """A mod folder's mod.json as a dict ({} when it can't be read)."""
    try:
        with open(os.path.join(root, "mod.json"), encoding="utf-8-sig") as f:
            data = parse_json(f.read())
        return data if isinstance(data, dict) else {}
    except (OSError, ValueError):
        return {}


def json_ids(kind, data):
    """The ids a content file of a kind defines: an object's "id", a list's ids, a units file's "units", else an
    object's keys."""
    ids = []
    if isinstance(data, list):
        for item in data:
            if isinstance(item, dict) and isinstance(item.get("id") or item.get("name"), str):
                ids.append(item.get("id") or item.get("name"))
        return ids
    if not isinstance(data, dict):
        return ids
    if kind in ("assigners", "roster"):
        return ids
    if isinstance(data.get("id"), str):
        return [data["id"]]
    if kind == "adventures" and isinstance(data.get("adventures"), list):
        return json_ids(kind, data["adventures"])
    if kind == "units" and isinstance(data.get("units"), dict):
        return [k for k in data["units"] if not k.startswith("$")]
    return [k for k in data if not k.startswith("$")]


def content_ids(root):
    """What a mod gives the game by name, as (kind, id) pairs: content files by kind and file name (the game's rule for
    a replacement) and the ids inside them, patches, text keys, languages, assets by bundle and name, named files
    (maps, markers, battlefields, ...), particle files, variants, ui files, bundles and its C# classes (hook names are
    shared by every mod)."""
    found = set()
    for relative in mod_files(root):
        lower = relative.lower()
        if lower == "mod.json" or lower.startswith(("picture.", "kit/", "source/")):
            continue
        path = os.path.join(root, *relative.split("/"))
        parts = relative.split("/")
        area, rest = None, None
        if parts[0].lower() == "packages" and len(parts) >= 3:
            for i in range(2, len(parts) - 1):
                if parts[i].lower() in KINDS or parts[i].lower() in MOD_FOLDERS:
                    area, rest = parts[i].lower(), parts[i + 1:]
                    break
        elif parts[0].lower() in KINDS or parts[0].lower() in MOD_FOLDERS:
            area, rest = parts[0].lower(), parts[1:]
        elif parts[0].lower() == "balance" and len(parts) >= 2:
            for kind, folder in KINDS.items():
                if lower.startswith(folder + "/"):
                    area, rest = kind, relative[len(folder) + 1:].split("/")
                    break
            else:
                found.add(("file", re.sub(r"(\.patch)?\.json$", "", relative, flags=re.I)))
                continue
        elif len(parts) == 1 and lower.endswith(".json"):
            found.add(("file", re.sub(r"(\.patch)?\.json$", "", relative, flags=re.I)))
            continue
        if area is None or not rest:
            continue
        name = rest[-1]
        stem = re.sub(r"\.json$", "", name, flags=re.I)
        if area in KINDS:
            if not lower.endswith(".json"):
                continue
            if stem.lower().endswith(".patch"):
                found.add(("patch of " + SINGULAR[area] + " file", stem[:-6]))
                continue
            found.add((SINGULAR[area] + " file", stem))
            text = read_text(path)
            try:
                data = parse_json(text) if text is not None else None
            except ValueError:
                data = None
            for item in json_ids(area, data):
                found.add((SINGULAR[area], item))
        elif area == "strings" and lower.endswith(".json"):
            text = read_text(path)
            try:
                data = parse_json(text) if text is not None else None
            except ValueError:
                data = None
            if isinstance(data, dict):
                for key in data:
                    found.add(("text key", key))
        elif area == "languages":
            found.add(("language", stem))
        elif area in ("assets",) + tuple(NAMED_ASSETS):
            bundle = NAMED_ASSETS.get(area) or (rest[0].lower() if len(rest) > 1 else "")
            inner = rest if area in NAMED_ASSETS else rest[1:]
            if not inner:
                continue
            if name.lower() in NAMED_FILES and len(inner) >= 2:
                found.add((NAMED_FILES[name.lower()], inner[-2]))
            elif re.match(r"^\d+\.(png|jpe?g)$", name, re.I) and len(inner) >= 2:
                found.add(("%s asset" % bundle, inner[-2]))
            elif name.lower().endswith(PICTURE_EXTENSIONS + SOUND_EXTENSIONS):
                found.add(("%s asset" % bundle, os.path.splitext(name)[0]))
        elif area == "particles" and lower.endswith(".json"):
            found.add(("particle effect", stem))
        elif area == "variants" and lower.endswith(".json"):
            found.add(("variant", stem))
        elif area == "ui" and lower.endswith(".json"):
            found.add(("ui file", stem))
        elif area == "bundles" and not lower.endswith(".manifest") and len(rest) == 2:
            found.add(("bundle", rest[-1]))
        elif area == "scripts" and lower.endswith(".cs"):
            text = read_text(path) or ""
            for match in re.finditer(r"\b(?:class|struct|interface|enum)\s+([A-Za-z_][A-Za-z0-9_]*)", re.sub(r"//[^\n]*|/\*.*?\*/|\"(?:\\.|[^\"\\])*\"", "", text, flags=re.S)):
                found.add(("C# class", match.group(1)))
    return sorted(found)


def approved_mods(folder, report, skip_sha=None):
    """The server's approved mods: each zip's catalog entry, its owner and content ids (from APPROVED/contents/<id>.json
    when it matches the zip, else read from the zip)."""
    mods = []
    if not folder or not os.path.isdir(folder):
        return mods
    contents_folder = os.path.join(folder, "contents")
    for name in sorted(n for n in os.listdir(folder) if n.lower().endswith(".zip")):
        path = os.path.join(folder, name)
        sha = CATALOG.sha256(path)
        if sha == skip_sha:
            continue
        try:
            entry, _ = CATALOG.read_zip(path)
        except CATALOG.Refused as reason:
            report.add("i", "note", "an approved zip the game would refuse (%s), left out of the comparison" % reason, name)
            continue
        kept = os.path.join(contents_folder, entry["id"] + ".json")
        index = None
        if os.path.isfile(kept):
            with open(kept, encoding="utf-8") as f:
                index = json.load(f)
            if index.get("sha256") not in (None, sha):
                index = None
        if index is None:
            with tempfile.TemporaryDirectory(prefix="mod-review-approved-") as temp:
                unpacked = unpack(path, temp)
                ids = content_ids(unpacked[2]) if unpacked else []
            index = {"id": entry["id"], "version": entry["version"], "owner": entry["author"], "sha256": sha, "contents": ids}
        mods.append({"zip": path, "entry": entry, "owner": index.get("owner") or entry["author"], "contents": [tuple(c) for c in index.get("contents") or []]})
    return mods


def same_name(a, b):
    """Whether two names are the same as players read them (case and spaces aside)."""
    return " ".join((a or "").lower().split()) == " ".join((b or "").lower().split())


def check_clashes(entry, contents, approved, report, game_check=None):
    """i: the mod id against the approved mods (taken by another modder's key, or not newer), the author against who
    sent it, the name, what it needs, and content ids another approved mod also has (noted when the upload depends on
    it: an intended patch)."""
    modder = report.modder
    if modder is not None and not same_name(entry["author"], modder):
        report.add("i", "refuse", "its author is %r, but it was sent by %r: a modder sends only their own mods" % (entry["author"], modder))
    same = [m for m in approved if m["entry"]["id"].lower() == entry["id"].lower()]
    others = [m for m in approved if m not in same]
    for mod in same:
        owner = mod["owner"]
        sender = modder if modder is not None else entry["author"]
        if not same_name(owner, sender):
            report.add("i", "refuse", "the id %s is taken by %s's mod %r: rename the mod (a new id) and send it again" % (mod["entry"]["id"], owner, mod["entry"]["name"]))
            continue
        old, new = CATALOG.parse_version(mod["entry"]["version"]), CATALOG.parse_version(entry["version"])
        width = max(len(old), len(new))
        if new + [0] * (width - len(new)) <= old + [0] * (width - len(old)):
            report.add("i", "refuse", "version %s isn't newer than the approved %s" % (entry["version"], mod["entry"]["version"]))
        else:
            report.add("i", "pass", "an update of the approved %s %s (same owner)" % (mod["entry"]["id"], mod["entry"]["version"]))
        if mod["entry"]["id"] != entry["id"]:
            report.add("i", "note", "its id differs only in case from the approved %s (the game counts them as one)" % mod["entry"]["id"])
    if not same:
        report.add("i", "pass", "a new mod id: %s" % entry["id"])
    for mod in others:
        if same_name(mod["entry"]["name"], entry["name"]):
            report.add("i", "flag", "its name %r is what %s (by %s) shows too: players can't tell them apart" % (entry["name"], mod["entry"]["id"], mod["owner"]))
    by_id = {m["entry"]["id"].lower(): m for m in others}
    for need in entry["needs"]:
        have = by_id.get(need["id"].lower())
        if have is None:
            report.add("i", "flag", "it needs %s, which this server doesn't have" % need["id"])
        else:
            report.add("i", "pass", "it needs %s, which this server has (%s)" % (need["id"], have["entry"]["version"]))
    needs = set(n["id"].lower() for n in entry["needs"])
    mine = set(contents)
    overlaps = 0
    for mod in others:
        theirs = set(mod["contents"])
        for kind, item in sorted(mine):
            target = (kind[len("patch of "):], item) if kind.startswith("patch of ") else None
            if target is not None and target in theirs:
                level = "note" if mod["entry"]["id"].lower() in needs else "flag"
                report.add("i", level, "patches %s's %s %s%s" % (mod["entry"]["id"], target[0], item, ": it depends on it (intended)" if level == "note" else ": without depending on it, the patch may load first and be dropped"))
                overlaps += 1
            elif (kind, item) in theirs and not kind.startswith("patch of "):
                if mod["entry"]["id"].lower() in needs:
                    report.add("i", "note", "%s %s is in %s too, which it depends on (an intended replacement)" % (kind, item, mod["entry"]["id"]))
                else:
                    report.add("i", "flag", "%s %s is in %s (by %s) too: with both on, the later one in load order wins" % (kind, item, mod["entry"]["id"], mod["owner"]))
                overlaps += 1
    if approved and not overlaps:
        report.add("i", "pass", "no content id another approved mod has (%d ids read, %d approved mods)" % (len(mine), len(others)))
    for kind, item in sorted(mine):
        if kind.startswith("patch of ") and not any((kind[len("patch of "):], item) in set(m["contents"]) for m in others):
            report.add("i", "note", "patches %s %s (the game's own, or a mod's)" % (kind[len("patch of "):], item))
    if game_check:
        for line in game_check.get("report", {}).get("conflicts", []):
            report.add("i", "flag", "the game reports a conflict: %s" % line)


def find_clamscan(given):
    """The clamscan program (the one given, else on PATH), or None."""
    if given:
        return given if os.path.isfile(given) else None
    return shutil.which("clamscan")


def signatures(database):
    """The ClamAV signature folder to use (the one given, else ClamAV's usual ones) when it holds signatures, or None."""
    folders = [database] if database else ["/var/lib/clamav", "/usr/local/share/clamav", "/usr/share/clamav", "/opt/homebrew/var/lib/clamav",
                                            os.path.join(os.environ.get("ProgramFiles", r"C:\Program Files"), "ClamAV", "database")]
    for folder in folders:
        if folder and os.path.isdir(folder) and any(n.lower().endswith((".cvd", ".cld", ".cud", ".hdb", ".hsb", ".ndb", ".ldb")) for n in os.listdir(folder)):
            return folder
    return None


def check_malware(zip_path, root, report, clamscan=None, database=None):
    """e: clamscan over the zip and its files when ClamAV is installed and has signatures."""
    program = find_clamscan(clamscan)
    if program is None:
        report.add("e", "skip", "not scanned: ClamAV isn't installed (clamscan)")
        return
    folder = signatures(database)
    if folder is None:
        report.add("e", "skip", "not scanned: ClamAV has no signatures (fetch them with freshclam --datadir DIR, then give --clamav-db DIR)")
        return
    try:
        run = subprocess.run([program, "--no-summary", "--infected", "--recursive", "--scan-archive=yes", "--database=" + folder, zip_path, root],
                             stdout=subprocess.PIPE, stderr=subprocess.PIPE, timeout=1800)
    except (OSError, subprocess.TimeoutExpired) as error:
        report.add("e", "skip", "not scanned: clamscan failed (%s)" % error)
        return
    output = run.stdout.decode("utf-8", "replace")
    if run.returncode == 1:
        for line in output.splitlines():
            if line.endswith(" FOUND"):
                where, _, what = line[:-len(" FOUND")].rpartition(": ")
                shown = os.path.relpath(where, root).replace(os.sep, "/") if where.startswith(root) else os.path.basename(where)
                report.add("e", "refuse", "ClamAV knows it as malware: %s" % what, shown)
        if not any(l["level"] == "refuse" for l in report.lines["e"]):
            report.add("e", "refuse", "ClamAV found malware: %s" % output.strip()[:300])
    elif run.returncode == 0:
        report.add("e", "pass", "ClamAV found nothing it knows (it knows only known malware)")
    else:
        report.add("e", "skip", "not scanned: clamscan failed (%s)" % (run.stderr.decode("utf-8", "replace").strip()[:300] or "exit %d" % run.returncode))


def find_game(given):
    """The moddable game's program: the one given, or the one in the folder given; None when there is none."""
    if not given:
        return None
    if os.path.isfile(given):
        return os.path.abspath(given)
    for name in GAME_NAMES:
        path = os.path.join(given, name)
        if os.path.isfile(path):
            return os.path.abspath(path)
    return None


SANDBOX = {}


def sandbox_works():
    """Whether bubblewrap is installed and can make a sandbox here (it can't inside some containers)."""
    if "works" not in SANDBOX:
        works = False
        if shutil.which("bwrap"):
            try:
                works = subprocess.run(["bwrap", "--unshare-all", "--ro-bind", "/", "/", "true"], stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, timeout=60).returncode == 0
            except (OSError, subprocess.TimeoutExpired):
                works = False
        SANDBOX["works"] = works
    return SANDBOX["works"]


def sandbox_args(game, work, home):
    """bwrap's arguments: no network and no other namespaces shared, the system's folders and the game read-only, a
    throwaway work folder and an empty home, nothing else of the computer."""
    args = ["bwrap", "--unshare-all", "--die-with-parent", "--new-session", "--clearenv",
            "--setenv", "HOME", "/home/reviewer", "--setenv", "PATH", "/usr/bin:/bin", "--setenv", "LANG", "C.UTF-8",
            "--proc", "/proc", "--dev", "/dev", "--tmpfs", "/tmp"]
    for top in ("/usr", "/bin", "/sbin", "/lib", "/lib32", "/lib64", "/etc", "/sys"):
        if os.path.islink(top):
            args += ["--symlink", os.readlink(top), top]
        elif os.path.isdir(top):
            args += ["--ro-bind", top, top]
    args += ["--ro-bind", os.path.dirname(game), "/game", "--bind", work, "/work", "--bind", home, "/home/reviewer", "--chdir", "/work"]
    return args


def snapshot(folder):
    """Every file under a folder with its size and modification time."""
    found = {}
    for path, _, names in os.walk(folder):
        for name in names:
            full = os.path.join(path, name)
            try:
                stat = os.stat(full)
            except OSError:
                continue
            found[os.path.relpath(full, folder).replace(os.sep, "/")] = (stat.st_size, stat.st_mtime_ns)
    return found


def run_player(game, work, args, sandboxed, seconds=PLAYER_SECONDS, trace=False):
    """Runs the moddable game headless with these arguments (paths under work given as /work/... when sandboxed), in
    the sandbox or directly; its exit code (None when it didn't finish) and its log's text."""
    home = os.path.join(work, "home")
    os.makedirs(home, exist_ok=True)
    inside = lambda path: "/work/" + os.path.relpath(path, work).replace(os.sep, "/") if sandboxed else path
    log = os.path.join(work, "player.log")
    program = "/game/" + os.path.basename(game) if sandboxed else game
    command = [program, "-batchmode", "-nographics", "-logFile", inside(log)] + [inside(a) if isinstance(a, Path) else a for a in args]
    if sandboxed:
        if trace and shutil.which("strace"):
            command = ["strace", "-f", "-qq", "-e", "trace=connect,execve,openat,open,creat,rename,renameat,unlink,unlinkat,mkdir", "-o", "/work/trace.txt"] + command
        command = sandbox_args(game, work, home) + command
    environment = None if sandboxed else dict(os.environ, HOME=home, PULSE_SERVER="unix:/nonexistent")
    try:
        code = subprocess.run(command, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, timeout=seconds, env=environment).returncode
    except subprocess.TimeoutExpired:
        code = None
    text = ""
    if os.path.isfile(log):
        with open(log, encoding="utf-8", errors="replace") as f:
            text = f.read()
    return code, text


class Path(str):
    """A path under the work folder, given to the game as the sandbox sees it."""


def scan_csharp(game, mods_dir, work, sandboxed):
    """The game's C# scan of every mod in a folder (-lokr-review-scan): its JSON, or raises RuntimeError."""
    empty = os.path.join(work, "no-mods")
    os.makedirs(empty, exist_ok=True)
    out = os.path.join(work, "scan.json")
    code, log = run_player(game, work, ["-mods", Path(empty), "-lokr-review-scan", Path(mods_dir), "-lokr-review-out", Path(out)], sandboxed, seconds=300)
    if code != 0 or not os.path.isfile(out):
        failed = re.search(r"REVIEW FAILED.*", log)
        raise RuntimeError("the game's scan %s (%s)" % ("timed out" if code is None else "exited %s" % code, failed.group(0)[:300] if failed else "see its log"))
    with open(out, encoding="utf-8") as f:
        return json.load(f)


def check_csharp(entry, root, report, game, work, sandboxed, previous_root=None, needs_roots=()):
    """f: the game's own C# scan of the upload (with the mods it needs beside it, so it compiles), each finding a flag
    line; with an earlier version, what is new since it; every .cs kept whole for the report's end."""
    sources = [f for f in mod_files(root) if f.lower().endswith(".cs") and in_folder(f.lower(), "scripts") is not None]
    for relative in sources:
        report.csharp["files"][relative] = read_text(os.path.join(root, *relative.split("/"))) or ""
    if not sources:
        report.add("f", "pass", "no C#")
        return
    if game is None:
        report.add("f", "skip", "not read by meaning: give --game (the moddable game) to run its scanner; every .cs is at the end of this report in full")
        return
    folder = os.path.join(work, "scan-mods")
    os.makedirs(folder, exist_ok=True)
    shutil.copytree(root, os.path.join(folder, "upload--" + entry["id"]))
    for i, need in enumerate(needs_roots):
        shutil.copytree(need, os.path.join(folder, "need%d--%s" % (i, os.path.basename(need))))
    if previous_root:
        shutil.copytree(previous_root, os.path.join(folder, "previous--" + entry["id"]))
    try:
        scan = scan_csharp(game, folder, work, sandboxed)
    except RuntimeError as error:
        report.add("f", "skip", "not read by meaning: %s; every .cs is at the end of this report in full" % error)
        return
    mods = {m.get("folder"): m for m in scan.get("mods", [])}
    mine = mods.get("upload--" + entry["id"]) or {}
    report.csharp["findings"] = mine.get("findings", [])
    report.csharp["errors"] = mine.get("errors", [])
    report.csharp["outside"] = mine.get("outside", [])
    report.csharp["summary"] = mine.get("summary", [])
    for line in report.csharp["summary"]:
        report.add("f", "note", "its C# " + line)
    for finding in report.csharp["findings"]:
        report.add("f", "flag", "%s: %s%s" % (finding["symbol"], finding["what"], " (in [ModInit], which runs as the mod loads)" if finding.get("inModInit") else ""), finding["file"], finding["line"])
    for error in report.csharp["errors"][:20]:
        report.add("f", "flag", "doesn't compile in this game, so this part couldn't be read: %s" % error)
    for note in report.csharp["outside"][:20]:
        report.add("f", "note", note)
    if not report.csharp["findings"] and not report.csharp["errors"]:
        report.add("f", "pass", "nothing risky found in %d .cs files (read by meaning: files, network, programs, loading code, native calls, system, the game's file and network parts, hiding)" % len(sources))
    before = mods.get("previous--" + entry["id"])
    if before is not None:
        known = set((f["file"], f["symbol"], f["what"]) for f in before.get("findings", []))
        new = [f for f in report.csharp["findings"] if (f["file"], f["symbol"], f["what"]) not in known]
        for finding in new:
            report.add("h", "flag", "new in this version's C#: %s: %s" % (finding["symbol"], finding["what"]), finding["file"], finding["line"])
        if not new and report.csharp["findings"]:
            report.add("h", "note", "its C# has no risky use the approved version didn't have")


def parse_trace(text, allowed):
    """What an strace log shows the game tried: connections (addresses), programs started and files written outside
    the allowed folders."""
    connections, programs, written = set(), set(), set()
    outside = lambda path: not any(path == a or path.startswith(a.rstrip("/") + "/") for a in allowed)
    for line in text.splitlines():
        match = re.search(r'connect\(\d+, \{sa_family=AF_INET6?, sin6?_port=htons\((\d+)\)(?:, sin6_flowinfo=[^,]*)?, (?:sin_addr=inet_addr\("([^"]+)"\)|sin6_addr=inet_pton\(AF_INET6, "([^"]+)"\))', line)
        if match:
            connections.add("%s port %s" % (match.group(2) or match.group(3), match.group(1)))
            continue
        match = re.search(r'execve\("([^"]+)"', line)
        if match:
            programs.add(match.group(1))
            continue
        match = re.search(r'\b(open|openat|creat)\((?:[A-Z_0-9]+, )?"([^"]+)"(?:, ([A-Z_|0-9]+))?', line)
        if match and (match.group(1) == "creat" or any(flag in (match.group(3) or "") for flag in ("O_WRONLY", "O_RDWR", "O_CREAT"))):
            if outside(match.group(2)):
                written.add(match.group(2))
            continue
        match = re.search(r'\b(?:rename|renameat2?|unlink|unlinkat|mkdir|mkdirat)\((?:[A-Z_0-9]+, )?"([^"]+)"', line)
        if match and outside(match.group(1)):
            written.add(match.group(1))
    return sorted(connections), sorted(programs), sorted(written)


def check_in_game(entry, root, report, game, work, with_roots=(), strace=True):
    """c: the game's own load and check of the upload (beside the mods it needs and those it may clash with) in the
    sandbox: whether it loaded, its errors and warnings, what it adds and replaces, and what it wrote outside the game's
    own files; with strace, what it connected to, started and wrote. Returns the game's check (JSON) or None."""
    if game is None:
        report.add("c", "skip", "not run: give --game (the moddable game)")
        return None
    if not sandbox_works():
        report.add("c", "skip", "not run: bubblewrap (bwrap) isn't installed or can't make a sandbox here, and loading a mod runs its C#")
        return None
    mods = os.path.join(work, "check-mods")
    os.makedirs(mods, exist_ok=True)
    shutil.copytree(root, os.path.join(mods, entry["id"]))
    for other in with_roots:
        target = os.path.join(mods, os.path.basename(other))
        if not os.path.exists(target):
            shutil.copytree(other, target)
    home = os.path.join(work, "home")
    os.makedirs(home, exist_ok=True)
    before_home, before_mods = snapshot(home), snapshot(mods)
    out = os.path.join(work, "check.json")
    started = time.time()
    code, log = run_player(game, work, ["-mods", Path(mods), "-lokr-review-check", Path(mods), "-lokr-review-out", Path(out)], True, trace=strace)
    seconds = time.time() - started
    check = None
    if os.path.isfile(out):
        with open(out, encoding="utf-8") as f:
            check = json.load(f)
    if code is None:
        report.add("c", "flag", "the game didn't finish within %d s with it loaded" % PLAYER_SECONDS)
    if check is None:
        failed = re.search(r"REVIEW FAILED.*", log)
        report.add("c", "flag", "the game's check wrote nothing (%s)" % (failed.group(0)[:300] if failed else "exit %s; see its log" % code))
    else:
        mine = next((m for m in check.get("mods", []) if m.get("id") == entry["id"]), None)
        others = len(check.get("mods", [])) - 1
        if mine is None or not mine.get("loaded"):
            report.add("c", "flag", "the game didn't load it: %s" % ((mine or {}).get("skipped") or "it isn't in the game's list"))
        else:
            report.add("c", "pass", "the game loaded it in %.0f s (with %d other mod%s beside it)" % (seconds, others, "" if others == 1 else "s"))
        for error in (mine or {}).get("errors", [])[:30]:
            report.add("c", "flag", "the game reports: %s" % error)
        lists = check.get("report", {})
        for warning in [w for w in lists.get("warnings", []) if entry["id"] in w][:30]:
            report.add("c", "note", "the game warns: %s" % warning)
        own = entry["id"] + ": "
        files = {kind: [l[len(own):] for l in lists.get(kind, []) if l.startswith(own)] for kind in ("added", "replaced", "patched")}
        if mine and mine.get("loaded"):
            report.add("c", "note", "the game read %d of its files: %d new, %d in place of the game's, %d patches" % (sum(len(v) for v in files.values()), len(files["added"]), len(files["replaced"]), len(files["patched"])))
        for path in files["replaced"][:40]:
            report.add("c", "note", "in place of the game's own (an intended replacement): %s" % path)
        for path in files["patched"][:40]:
            report.add("c", "note", "patches: %s" % path)
    logged = []
    for line in re.findall(r"^.*\[mod:" + re.escape(entry["id"]) + r"\].*$", log, re.M):
        line = re.sub(r"^\d\d:\d\d:\d\d\.\d+ ", "", line.strip())
        if line not in logged:
            logged.append(line)
    for line in logged[:40]:
        serious = re.search(r"\b(error|warning|exception)\b", line, re.I)
        report.add("c", "flag" if serious else "note", "the game's log: %s" % line[:300])
    after_home, after_mods = snapshot(home), snapshot(mods)
    game_own = (".config/unity3d/", ".cache/", ".local/share/unity3d/")
    wrote_home = sorted(p for p in after_home if after_home[p] != before_home.get(p) and not p.startswith(game_own))
    wrote_mods = sorted(p for p in after_mods if after_mods[p] != before_mods.get(p))
    for path in wrote_home:
        report.add("c", "flag", "the game wrote a file in its home that isn't the game's own: ~/%s" % path)
    for path in wrote_mods:
        report.add("c", "flag", "a file in the mods folder was written while it loaded: %s" % path)
    if not wrote_home and not wrote_mods:
        report.add("c", "pass", "it wrote no file outside the game's own (its home and the mods folder compared before and after)")
    trace_file = os.path.join(work, "trace.txt")
    if os.path.isfile(trace_file):
        with open(trace_file, encoding="utf-8", errors="replace") as f:
            connections, programs, written = parse_trace(f.read(), ["/work", "/home/reviewer", "/tmp", "/dev", "/proc"])
        for address in connections:
            report.add("c", "refuse", "it tried to connect to %s" % address)
        for program in programs:
            if program != "/game/" + os.path.basename(game):
                report.add("c", "refuse", "it started a program: %s" % program)
        for path in written:
            report.add("c", "flag", "it opened a file for writing outside the game and the mods: %s" % path)
        report.add("c", "note", "traced with strace: %d connections, %d programs, %d files written outside" % (len(connections), len(programs), len(written)))
    else:
        report.add("c", "note", "not traced (strace isn't installed): connections, programs started and files opened aren't listed; the sandbox had no network")
    return check


def cache_folder():
    """Where this tool keeps its local cache (the index of the game's files)."""
    if os.name == "nt":
        base = os.environ.get("LOCALAPPDATA") or os.path.expanduser("~")
    else:
        base = os.environ.get("XDG_CACHE_HOME") or os.path.join(os.path.expanduser("~"), ".cache")
    return os.path.join(base, "lokr-mod-review")


def default_index():
    """The index of the game's files this tool makes and reads by default."""
    return os.path.join(cache_folder(), "game-files.json.gz")


def paeth(a, b, c):
    """PNG's Paeth predictor."""
    p = a + b - c
    pa, pb, pc = abs(p - a), abs(p - b), abs(p - c)
    return a if pa <= pb and pa <= pc else b if pb <= pc else c


def decode_png(data):
    """A PNG's width, height and RGBA bytes (8-bit, not interlaced; None for others), with the standard library only."""
    if not data.startswith(b"\x89PNG\r\n\x1a\n"):
        return None
    at, idat, palette, alpha = 8, [], None, None
    width = height = depth = color = interlace = None
    while at + 8 <= len(data):
        length, kind = struct.unpack(">I4s", data[at:at + 8])
        chunk = data[at + 8:at + 8 + length]
        at += 12 + length
        if kind == b"IHDR":
            width, height, depth, color, _, _, interlace = struct.unpack(">IIBBBBB", chunk)
        elif kind == b"PLTE":
            palette = chunk
        elif kind == b"tRNS":
            alpha = chunk
        elif kind == b"IDAT":
            idat.append(chunk)
        elif kind == b"IEND":
            break
    if width is None or depth != 8 or interlace or color not in (0, 2, 3, 4, 6):
        return None
    channels = {0: 1, 2: 3, 3: 1, 4: 2, 6: 4}[color]
    stride = width * channels
    raw = zlib.decompress(b"".join(idat))
    rows, previous = [], bytearray(stride)
    for y in range(height):
        kind = raw[y * (stride + 1)]
        line = bytearray(raw[y * (stride + 1) + 1:(y + 1) * (stride + 1)])
        if kind == 1:
            for i in range(channels, stride):
                line[i] = (line[i] + line[i - channels]) & 255
        elif kind == 2:
            for i in range(stride):
                line[i] = (line[i] + previous[i]) & 255
        elif kind == 3:
            for i in range(stride):
                line[i] = (line[i] + ((line[i - channels] if i >= channels else 0) + previous[i]) // 2) & 255
        elif kind == 4:
            for i in range(stride):
                line[i] = (line[i] + paeth(line[i - channels] if i >= channels else 0, previous[i], previous[i - channels] if i >= channels else 0)) & 255
        rows.append(bytes(line))
        previous = line
    rgba = bytearray()
    for line in rows:
        for x in range(width):
            if color == 6:
                rgba += line[x * 4:x * 4 + 4]
            elif color == 2:
                rgba += line[x * 3:x * 3 + 3] + b"\xff"
            elif color == 0:
                rgba += bytes((line[x], line[x], line[x], 255))
            elif color == 4:
                rgba += bytes((line[x * 2], line[x * 2], line[x * 2], line[x * 2 + 1]))
            else:
                index = line[x]
                rgb = palette[index * 3:index * 3 + 3] if palette and index * 3 + 3 <= len(palette) else b"\x00\x00\x00"
                rgba += rgb + bytes((alpha[index] if alpha and index < len(alpha) else 255,))
    return width, height, bytes(rgba)


def picture_pixels(path):
    """A picture's width, height and RGBA bytes: with Pillow when it is installed (PNG and JPEG), else PNGs with the
    standard library; None when it can't be read."""
    try:
        from PIL import Image
        with Image.open(path) as image:
            image = image.convert("RGBA")
            return image.width, image.height, image.tobytes()
    except ImportError:
        pass
    except Exception:
        return None
    with open(path, "rb") as f:
        try:
            return decode_png(f.read())
        except (zlib.error, struct.error, IndexError):
            return None


def thumbnail(width, height, rgba, size=THUMB, samples=256):
    """A picture's grey shades averaged into size x size cells (transparent parts dark), from at most samples x
    samples of its pixels: a resized, re-saved or lightly changed copy has nearly the same thumbnail."""
    cells, counts = [0.0] * (size * size), [0] * (size * size)
    step_x, step_y = max(1, width // samples), max(1, height // samples)
    for y in range(0, height, step_y):
        row = y * size // height * size
        base = y * width * 4
        for x in range(0, width, step_x):
            at = base + x * 4
            cell = row + x * size // width
            cells[cell] += (rgba[at] * 0.299 + rgba[at + 1] * 0.587 + rgba[at + 2] * 0.114) * rgba[at + 3] / 255.0
            counts[cell] += 1
    return [int(round(c / n)) if n else 0 for c, n in zip(cells, counts)]


def normalized(shades):
    """A thumbnail less its mean, scaled to length 1, so brightness and contrast don't count; None for a flat one."""
    mean = sum(shades) / len(shades)
    centred = [v - mean for v in shades]
    length = sum(v * v for v in centred) ** 0.5
    return None if length < FLAT * len(shades) ** 0.5 else [v / length for v in centred]


def coarse(shades, size=THUMB, into=4):
    """A thumbnail averaged down to into x into cells, for a quick first comparison."""
    step = size // into
    return [sum(shades[(r * step + y) * size + c * step + x] for y in range(step) for x in range(step)) / (step * step) for r in range(into) for c in range(into)]


def alike(a, b):
    """How alike two normalized thumbnails are (their correlation, 1 for the same picture)."""
    return sum(x * y for x, y in zip(a, b))


def pixels_sha(width, height, rgba):
    """The SHA-256 of a picture's size and pixels: the same for any re-saved copy."""
    return hashlib.sha256(struct.pack(">II", width, height) + rgba).hexdigest()


def make_index(steam_game, rip, index_path, say=print):
    """Makes the index of the game's files: the SHA-256 of every file of the game's install and of every asset a rip of
    it holds (tools/rip.py), and for each picture its pixels' SHA-256 and its thumbnail. A local cache: it names the
    game's files, so it is never shared."""
    files, pictures = {}, []
    sources = []
    if steam_game:
        sources.append(("install", steam_game))
    if rip:
        sources.append(("rip", rip))
    if not sources:
        raise SystemExit("make-index: no game found: give --steam-game DIR or --rip DIR")
    started = time.time()
    for label, folder in sources:
        count = 0
        for path, _, names in os.walk(folder):
            for name in names:
                full = os.path.join(path, name)
                if name.endswith(".meta") or os.path.getsize(full) < 64:
                    continue
                relative = label + ":" + os.path.relpath(full, folder).replace(os.sep, "/")
                files.setdefault(file_sha(full), relative)
                count += 1
                if name.lower().endswith(PICTURE_EXTENSIONS):
                    read = picture_pixels(full)
                    if read:
                        pictures.append([pixels_sha(*read), bytes(thumbnail(*read)).hex(), relative])
        say("index: %d files from the %s" % (count, label))
    os.makedirs(os.path.dirname(os.path.abspath(index_path)), exist_ok=True)
    made = {"format": INDEX_FORMAT, "made": time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime()), "sources": [s[0] for s in sources],
            "files": files, "pictures": pictures}
    with gzip.open(index_path + ".writing", "wt", encoding="utf-8") as f:
        json.dump(made, f)
    os.replace(index_path + ".writing", index_path)
    say("INDEX %s: %d files, %d pictures in %.0f s" % (index_path, len(files), len(pictures), time.time() - started))
    return made


def load_index(path):
    """The index of the game's files, or None when there is none."""
    if not path or not os.path.isfile(path):
        return None
    with gzip.open(path, "rt", encoding="utf-8") as f:
        return json.load(f)


def check_copies(root, files, report, index):
    """d: every file against the index of the game's files (an exact copy refused), every picture's pixels against the
    game's pictures (a re-saved copy refused, one whose thumbnail is nearly one of theirs flagged; a flat picture, whose
    thumbnail says little, only by its pixels)."""
    if index is None:
        report.add("d", "skip", "not checked: no index of the game's files (make it once: tools/mod-review.py --make-index)")
        return
    if index.get("format") != INDEX_FORMAT:
        report.add("d", "skip", "not checked: the index of the game's files was made by another version of this tool (make it again: --make-index)")
        return
    copies = 0
    game_pictures = []
    for _, shades, where in index.get("pictures", []):
        full = normalized(list(bytes.fromhex(shades)))
        if full is not None:
            game_pictures.append((normalized(coarse(list(bytes.fromhex(shades)))), full, where))
    by_pixels = {p: where for p, _, where in index.get("pictures", [])}
    for relative in files:
        path = os.path.join(root, *relative.split("/"))
        if os.path.getsize(path) < 64:
            continue
        found = index["files"].get(file_sha(path))
        if found:
            report.add("d", "refuse", "a copy of the game's file %s" % found, relative)
            copies += 1
            continue
        if relative.lower().endswith(PICTURE_EXTENSIONS):
            read = picture_pixels(path)
            if read is None:
                report.add("d", "note", "couldn't compare this picture's pixels (install Pillow to read JPEGs and every PNG)", relative)
                continue
            same = by_pixels.get(pixels_sha(*read))
            if same:
                report.add("d", "refuse", "the game's picture %s, saved again" % same, relative)
                copies += 1
                continue
            shades = thumbnail(*read)
            mine = normalized(shades)
            if mine is None:
                continue
            quick = normalized(coarse(shades))
            best = max(((alike(mine, full), where) for rough, full, where in game_pictures if quick is None or rough is None or alike(quick, rough) >= COARSE_ALIKE), default=None)
            if best is not None and best[0] >= ALIKE:
                report.add("d", "flag", "looks like the game's picture %s (%.0f%% alike, even resized or recoloured): compare them" % (best[1], best[0] * 100), relative)
                copies += 1
    if any(in_folder(f.lower(), "bundles") is not None for f in files):
        report.add("d", "note", "its asset bundles aren't unpacked: the pictures and sounds inside them aren't compared")
    if not copies:
        report.add("d", "pass", "no file is a copy of the game's, and no picture looks like one of the game's (%d files, %d game pictures in the index made %s)" % (len(files), len(index.get("pictures", [])), index.get("made", "?")))


def review(zip_path, approved=None, previous=None, rules=None, modder=None, game=None, index=None, clamscan=None, clamav_db=None, sandbox_check=True):
    """Runs every check on a mod zip; the report."""
    report = Report(zip_path)
    report.modder = modder
    report.approved = approved
    rules_path = rules or (os.path.join(approved, "rules.json") if approved else None)
    report.rules = load_rules(rules_path)
    if report.rules is not None:
        report.rules = dict(report.rules, file=os.path.basename(rules_path))
    limit = ((report.rules or {}).get("limits") or {}).get("zip")
    if isinstance(limit, int) and report.zip["size"] > limit:
        report.add("a", "refuse", "the zip is %d bytes; this server takes up to %d" % (report.zip["size"], limit))
    program = find_game(game)
    if game and program is None:
        raise SystemExit("--game: no moddable game (%s) in %s" % (" or ".join(GAME_NAMES), game))
    index_data = load_index(index or default_index())
    with tempfile.TemporaryDirectory(prefix="mod-review-") as temp:
        unpacked = unpack(zip_path, os.path.join(temp, "upload"), report)
        if unpacked is None:
            return report
        entry, _, root = unpacked
        report.mod = {k: entry[k] for k in ("id", "name", "author", "version", "description", "needs", "csharp", "gameApi") if k in entry}
        manifest = read_manifest(root)
        report.mod["mature"] = manifest.get("mature") is True
        files = mod_files(root)
        check_files(root, files, report)
        approved_list = approved_mods(approved, report, skip_sha=report.zip["sha256"])
        if previous is None and approved:
            same = [m for m in approved_list if m["entry"]["id"].lower() == entry["id"].lower()]
            previous = same[0]["zip"] if same else None
        previous_root = None
        if previous:
            before = unpack(previous, os.path.join(temp, "previous"))
            if before is None:
                report.add("h", "note", "the previous version's zip couldn't be read, so nothing is compared")
            elif before[0]["id"].lower() != entry["id"].lower():
                report.add("h", "flag", "the previous zip is another mod (%s), so nothing is compared" % before[0]["id"])
            else:
                previous_root = before[2]
                report.changes_previous = before[0]["version"]
                changes_since(previous_root, root, report)
        contents = content_ids(root)
        report.contents = contents
        needs = [m for m in approved_list if m["entry"]["id"].lower() in set(n["id"].lower() for n in entry["needs"]) and m["entry"]["id"].lower() != entry["id"].lower()]
        need_roots = []
        for i, mod in enumerate(needs):
            got = unpack(mod["zip"], os.path.join(temp, "needs%d" % i))
            if got:
                need_roots.append(got[2])
        work = os.path.join(temp, "work")
        os.makedirs(work, exist_ok=True)
        sandboxed = sandbox_works()
        check_csharp(entry, root, report, program, work, sandboxed, previous_root, need_roots)
        clashing = [m for m in approved_list if m not in needs and m["entry"]["id"].lower() != entry["id"].lower() and set(m["contents"]) & set(contents)]
        clash_roots = []
        for i, mod in enumerate(clashing[:10]):
            got = unpack(mod["zip"], os.path.join(temp, "clash%d" % i))
            if got:
                clash_roots.append(got[2])
        game_check = None
        if sandbox_check:
            game_check = check_in_game(entry, root, report, program, os.path.join(temp, "check"), need_roots + clash_roots)
        else:
            report.add("c", "skip", "not run (--no-sandbox-check)")
        check_copies(root, files, report, index_data)
        check_malware(zip_path, root, report, clamscan, clamav_db)
        check_clashes(entry, contents, approved_list, report, game_check)
        check_rules(entry, root, files, report)
        if not report.lines["h"] and previous is None:
            report.add("h", "note", "a first version: no earlier approved version to compare")
    return report



def main(argv=None):
    parser = argparse.ArgumentParser(description="Reviews a mod zip sent to a mod server: one report of pass, flag and refuse lines.")
    parser.add_argument("zip", nargs="?", help="the mod's zip")
    parser.add_argument("--approved", help="the server's folder of approved zips")
    parser.add_argument("--previous", help="the approved zip of the mod's last version")
    parser.add_argument("--rules", help="the server's rules.json (default: APPROVED/rules.json)")
    parser.add_argument("--modder", help="who sent it (the invite key's name)")
    parser.add_argument("--game", help="the moddable game's folder or program, for the content check and the C# scan")
    parser.add_argument("--index", help="the index of the game's files (default: %s)" % default_index())
    parser.add_argument("--clamscan", help="the clamscan program (default: on PATH)")
    parser.add_argument("--clamav-db", help="ClamAV's signature folder")
    parser.add_argument("--out", help="write <id>-<version>.review.txt and .review.json in this folder")
    parser.add_argument("--json", action="store_true", help="print the JSON form")
    parser.add_argument("--no-sandbox-check", action="store_true", help="don't run the game's content check")
    parser.add_argument("--make-index", action="store_true", help="make the index of the game's files and stop")
    parser.add_argument("--steam-game", help="with --make-index: the game's Steam folder (default: found in Steam's libraries)")
    parser.add_argument("--rip", help="with --make-index: a rip of the game (tools/rip.py's output)")
    args = parser.parse_args(argv)
    if args.make_index:
        steam_game = args.steam_game
        if steam_game is None:
            try:
                found = load_tool("lokr_game", "lokr-game.py").SteamGame.find()
                steam_game = found.folder if found else None
            except Exception:
                steam_game = None
        make_index(steam_game, args.rip, args.index or default_index())
        return 0
    if not args.zip:
        parser.print_usage(sys.stderr)
        return 64
    if not os.path.isfile(args.zip):
        print("no zip %s" % args.zip, file=sys.stderr)
        return 64
    report = review(args.zip, args.approved, args.previous, args.rules, args.modder, args.game, args.index, args.clamscan, args.clamav_db, not args.no_sandbox_check)
    text, data = report.as_text(), json.dumps(report.as_json(), indent=2, ensure_ascii=False) + "\n"
    if args.out:
        os.makedirs(args.out, exist_ok=True)
        base = os.path.join(args.out, "%s-%s.review" % (report.mod.get("id", "refused"), report.mod.get("version", "")))
        for suffix, content in ((".txt", text), (".json", data)):
            with open(base + suffix, "w", encoding="utf-8") as f:
                f.write(content)
        print("%s: %s (%s.txt, .json)" % (report.verdict().upper(), report.zip["file"], base))
    else:
        sys.stdout.write(data if args.json else text)
    return {"refuse": 2, "flag": 1, "pass": 0}[report.verdict()]


if __name__ == "__main__":
    sys.exit(main())
