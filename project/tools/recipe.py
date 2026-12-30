#!/usr/bin/env python3
"""Recipes: the reconstruction rebuilt from a modder's own rip of the game, carrying none of Ironhide's text.

A recipe holds, for each file of the project made from the game (the rip's files moved, renumbered or changed, and
new files built from its lines):
  - a binary file: the rip's file it is, by path and content hash;
  - a text file: its lines as pieces, each a run of a rip file's lines (by path and line, the run checked by the
    hash of the rip's lines), one rip line edited (only the characters we changed, for a line of ours that is a near
    copy of the game's in its place), or text of ours. A line found anywhere in the rip is always a piece of the rip, so the
    recipe's own text never repeats the game's. For Unity's text assets (YAML, .meta) the GUIDs and long IDs that
    AssetRipper numbers anew on each run are left out of the matching and kept, in order, as ours; so is the
    trailing space Unity writes after an empty value ("key: ") where AssetRipper wrote "key:".
and each file's SHA-256, which apply checks. A run apply doesn't find at its line (AuxiliaryFiles/path_id_map.json
lists the game's files in the order the install's file system gives them, so its generic lines move between drives) is
taken from wherever that file has the same lines. Files of ours (no line from the game) aren't in it: the repository holds
them as they are.

Usage:
  tools/recipe.py make  --rip DIR [--converted DIR] --out FILE [--only PREFIX] [--reuse FILE]   the recipe of the
                 committed files (with --reuse, an earlier recipe's records of unchanged files kept as they are)
  tools/recipe.py apply --rip DIR [--converted DIR] --recipe FILE --out DIR      the files rebuilt, each checked
--converted is the rip's Lua converted (tools/convert-rip.py): its files are pieces' sources too, as converted/<path>.
DIR for --rip is a rip's folder (holding ExportedProject/, tools/rip.py --scripts Decompiled); paths in a recipe are
the project's, relative to its root. make prints what it made: files by kind and our text's size. A text file with no
line of the rip longer than 25 characters (braces, usings and the like aside) and no counterpart in the rip (the
same path, or the same lines) is ours, shipped as it is; any other is a recipe, so no file of ours repeats the game's
lines or is the game's file edited. A .meta goes with its asset: ours for a file of ours, and for a folder the rip
hasn't.
"""
import argparse
import collections
import difflib
import gzip
import hashlib
import json
import os
import re
import subprocess
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
NUMBERED = {".prefab", ".unity", ".asset", ".mat", ".controller", ".anim", ".overrideController", ".mask", ".physicMaterial",
            ".spriteatlas", ".meta", ".state", ".mixer", ".lighting", ".playable", ".signal", ".renderTexture", ".cubemap", ".flare"}
TOKEN = re.compile(rb"[0-9a-f]{32}|-?[0-9]{6,}")
SLOT = b"\x01"
CONVERTED = "converted/"
AUXILIARY = "AuxiliaryFiles/"
GAME_FOLDERS = ("ExportedProject/Assets/Game/", "ExportedProject/Assets/Resources/", "ExportedProject/Assets/Recovered/")
MIN_LINE = 25
NEAR = 0.6
GAP = 40
EDIT = "~"


def numbered(path):
    """Whether a file is one of Unity's text assets AssetRipper numbers (YAML and .meta)."""
    return os.path.splitext(path)[1] in NUMBERED


def namesake(path):
    """A rip path as its namesakes share it: its file name lowercased, without the _N endings AssetRipper adds to a
    repeated name (and the game's own)."""
    folder, name = path.rsplit("/", 1) if "/" in path else ("", path)
    meta = name.endswith(".meta")
    stem, extension = os.path.splitext(name[:-5] if meta else name)
    return folder + "/" + (re.sub(r"(_[0-9]+)+$", "", stem) + extension + (".meta" if meta else "")).lower()


def is_text(data):
    """Whether a file's bytes are text (no NUL in its first 8 KB)."""
    return b"\0" not in data[:8192]


def split(data):
    """A text's lines, each with its ending."""
    return data.splitlines(keepends=True)


def shape(line, numbers):
    """A line as matched: without its ending, trailing whitespace and a trailing comma (the last entry of a JSON object
    has none), its numbering blanked (Unity assets); and the numbers, the trailing comma and whitespace, and the ending
    taken out of it."""
    body = line.rstrip(b"\r\n")
    ending = line[len(body):]
    stripped = body.rstrip(b" \t")
    if stripped.endswith(b",") and len(stripped) > 1:
        stripped = stripped[:-1].rstrip(b" \t")
    trailing = body[len(stripped):]
    if numbers:
        tokens = TOKEN.findall(stripped)
        stripped = TOKEN.sub(SLOT, stripped)
    else:
        tokens = []
    return stripped, tokens, trailing, ending


def key(shaped):
    """A shaped line's 8-byte key."""
    return hashlib.blake2b(shaped, digest_size=8).digest()


def sha(data):
    return hashlib.sha256(data).hexdigest()


def files_of(folder):
    """Every file under a folder, by its path relative to it."""
    out = {}
    for directory, _, names in os.walk(folder):
        for name in names:
            path = os.path.join(directory, name)
            out[os.path.relpath(path, folder).replace(os.sep, "/")] = path
    return out


def committed(prefix):
    """The project's committed files under a prefix, and their bytes as committed."""
    out = subprocess.run(["git", "ls-files", "-z", "--", prefix], cwd=ROOT, check=True, capture_output=True).stdout
    return [p.decode("utf-8", "surrogateescape") for p in out.split(b"\0") if p]


class Rip:
    """A rip's files: their bytes on demand, their shaped lines' keys, where each key is (the first place in the rip, and
    every place in each file), and its texts' lines."""

    def __init__(self, folder, converted=None):
        self.files = files_of(folder)
        if converted:
            self.files.update({CONVERTED + path: full for path, full in files_of(converted).items()})
        self.by_hash = {}
        self.lines = {}
        self.index = {}
        self.places = {}
        self.texts = {}
        self.namesakes = None
        self.runs = {}

    def read(self, path):
        with open(self.files[path], "rb") as f:
            return f.read()

    def text(self, path):
        """A rip file's lines (read once) and their keys."""
        if path not in self.texts:
            self.texts[path] = split(self.read(path))
            self.lines[path] = [key(shape(line, numbered(path))[0]) for line in self.texts[path]]
        return self.texts[path], self.lines[path]

    def load(self, wanted):
        """Reads every file: binaries by hash; texts' line keys, indexing those in wanted (the exported project's files
        first: AssetRipper's AuxiliaryFiles/ list the game's files in the order the install's file system gives them)."""
        for path in sorted(self.files, key=lambda p: (p.startswith(AUXILIARY), p)):
            data = self.read(path)
            self.by_hash.setdefault(sha(data), path)
            if not is_text(data):
                continue
            keys = [key(shape(line, numbered(path))[0]) for line in split(data)]
            self.lines[path] = keys
            for number, k in enumerate(keys):
                if k in wanted and k not in self.index:
                    self.index[k] = (path, number)

    def place_in(self, path, k, after):
        """The first line of a rip file with this key at or after a line, or None."""
        if path not in self.places:
            places = collections.defaultdict(list)
            for number, each in enumerate(self.lines.get(path, [])):
                places[each].append(number)
            self.places[path] = places
        for number in self.places[path].get(k, ()):
            if number >= after:
                return number
        return None

    def candidates(self, path):
        """The rip file a recipe names (when the rip has it), then its namesakes in its folder."""
        if self.namesakes is None:
            self.namesakes = collections.defaultdict(list)
            for each in sorted(self.files):
                self.namesakes[namesake(each)].append(each)
        return ([path] if path in self.files else []) + [each for each in self.namesakes.get(namesake(path), ()) if each != path]

    def find(self, path, fits):
        """The rip file a recipe names, or, when it is missing or doesn't fit, the one of its namesakes in its folder that
        fits (AssetRipper numbers same-named assets in another order where file names ignore case, as on Windows); None
        when none does."""
        for each in self.candidates(path):
            if fits(each):
                return each
        return None

    def run_at(self, path, count, digest):
        """The first line of a rip file where a run of count lines has this hash of their keys, or None."""
        if (path, count) not in self.runs:
            keys = self.text(path)[1]
            starts = {}
            for start in range(len(keys) - count + 1):
                starts.setdefault(hashlib.blake2b(b"".join(keys[start:start + count]), digest_size=8).hexdigest(), start)
            self.runs[(path, count)] = starts
        return self.runs[(path, count)].get(digest)

    def locate(self, path, start, count, digest):
        """Where a recipe's run of count lines is in the rip, as (file, first line): at its line in the file it names or
        one of its namesakes (find), else the same lines wherever they are in those files, since a file listing the
        game's files (AuxiliaryFiles/path_id_map.json) lists them in the order the install's file system gives them,
        which differs between drives; None when none has them."""
        found = self.find(path, lambda each: hashlib.blake2b(b"".join(self.text(each)[1][start:start + count]), digest_size=8).hexdigest() == digest)
        if found is not None:
            return found, start
        for each in self.candidates(path):
            moved = self.run_at(each, count, digest)
            if moved is not None:
                return each, moved
        return None


def pieces(path, data, rip, main):
    """A text file as pieces: [path, first line, count, hash of those lines' keys, tokens, trailing, endings] for a run of a rip
    file's lines, or [text] for lines of ours. A line goes on the run before it when the rip's next line is it; else it
    starts a run in the file's main source (its counterpart in the rip), after the last place used there; else wherever
    the rip has it first; else it is ours."""
    numbers = numbered(path)
    out = []
    current = None
    used = 0
    for line in split(data):
        shaped, tokens, trailing, ending = shape(line, numbers)
        k = key(shaped)
        if current is not None:
            source, start, count = current[0], current[1], current[2]
            keys = rip.lines[source]
            if start + count < len(keys) and keys[start + count] == k:
                current[2] += 1
                current[4].append(tokens)
                current[5].append(trailing.decode("latin-1"))
                current[6].append(ending.decode("latin-1"))
                if source == main:
                    used = start + count + 1
                continue
        place = rip.place_in(main, k, used) if main else None
        if place is not None:
            current = [main, place, 1, None, [tokens], [trailing.decode("latin-1")], [ending.decode("latin-1")]]
            used = place + 1
            out.append(current)
        elif k in rip.index:
            source, start = rip.index[k]
            current = [source, start, 1, None, [tokens], [trailing.decode("latin-1")], [ending.decode("latin-1")]]
            out.append(current)
        else:
            current = None
            if out and len(out[-1]) == 1:
                out[-1][0] += line.decode("utf-8", "surrogateescape")
            else:
                out.append([line.decode("utf-8", "surrogateescape")])
    for piece in out:
        if len(piece) == 7:
            piece[3] = hashlib.blake2b(b"".join(rip.lines[piece[0]][piece[1]:piece[1] + piece[2]]), digest_size=8).hexdigest()
            piece[4] = [[t.decode() for t in tokens] for tokens in piece[4]]
            if not any(piece[4]):
                piece[4] = None
            if not any(piece[5]):
                piece[5] = None
            endings = set(piece[6])
            piece[6] = piece[6][0] if len(endings) == 1 else piece[6]
            if piece[6] == "\n":
                piece[6] = None
    return out


def edit_ops(base, ours):
    """Our line as edits of a rip line: a positive number copies that many of the base's characters, a negative one
    skips them, a string is ours."""
    ops = []
    for tag, i1, i2, j1, j2 in difflib.SequenceMatcher(None, base, ours, autojunk=False).get_opcodes():
        if tag == "equal":
            ops.append(i2 - i1)
        else:
            if i2 > i1:
                ops.append(i1 - i2)
            if j2 > j1:
                ops.append(ours[j1:j2])
    return ops


def apply_ops(base, ops):
    """A line rebuilt from a rip line and edit_ops."""
    out = []
    at = 0
    for op in ops:
        if isinstance(op, str):
            out.append(op)
        elif op > 0:
            out.append(base[at:at + op])
            at += op
        else:
            at -= op
    return "".join(out)


def edits(path, parts, rip, main):
    """Turns each line of ours that is a near copy (NEAR) of its main source's line in its place (between the runs of
    that file around it) into an edit piece [EDIT, path, line, hash of its key, ops, tokens, trailing, ending], so the
    recipe holds only the characters we changed, never the game's line. In a changed rip file (its main source, shaped
    alike) the place is between that file's runs; in any other file, between two runs of one rip file at most GAP lines
    apart there (a class moved into a file of its own, edited)."""
    numbers = numbered(path)
    out = []
    for i, piece in enumerate(parts):
        if len(piece) != 1:
            out.append(piece)
            continue
        if main is not None and numbered(main) == numbers:
            prev = next((q for q in reversed(parts[:i]) if len(q) == 7 and q[0] == main), None)
            nxt = next((q for q in parts[i + 1:] if len(q) == 7 and q[0] == main), None)
        else:
            prev = parts[i - 1] if i > 0 and len(parts[i - 1]) == 7 else None
            nxt = parts[i + 1] if i + 1 < len(parts) and len(parts[i + 1]) == 7 else None
            if not (prev and nxt and prev[0] == nxt[0] and numbered(prev[0]) == numbers and 0 <= nxt[1] - prev[1] - prev[2] <= GAP):
                out.append(piece)
                continue
        source = (prev or nxt)[0] if (prev or nxt) else None
        if prev and nxt and nxt[1] >= prev[1] + prev[2]:
            first, last = prev[1] + prev[2], nxt[1]
        elif prev:
            first, last = prev[1] + prev[2], prev[1] + prev[2] + 20
        elif nxt:
            first, last = max(0, nxt[1] - 20), nxt[1]
        else:
            out.append(piece)
            continue
        lines, keys = rip.text(source)
        candidates = [(n, shape(lines[n], numbers)[0].decode("utf-8", "surrogateescape")) for n in range(first, min(last, first + 200, len(lines)))]
        for line in piece[0].encode("utf-8", "surrogateescape").splitlines(keepends=True):
            shaped, tokens, trailing, ending = shape(line, numbers)
            ours = shaped.decode("utf-8", "surrogateescape")
            best, score = None, 0.0
            if len(ours.strip()) >= 12:
                for n, base in candidates:
                    if abs(len(base) - len(ours)) < len(ours):
                        matcher = difflib.SequenceMatcher(None, base, ours, autojunk=False)
                        if matcher.real_quick_ratio() < max(NEAR, score) or matcher.quick_ratio() < max(NEAR, score):
                            continue
                        ratio = matcher.ratio()
                        if ratio > score:
                            best, score = (n, base), ratio
            if best and score >= NEAR:
                out.append([EDIT, source, best[0], hashlib.blake2b(keys[best[0]], digest_size=8).hexdigest(), edit_ops(best[1], ours),
                            [t.decode() for t in tokens] or None, trailing.decode("latin-1") or None, ending.decode("latin-1")])
            elif out and len(out[-1]) == 1:
                out[-1][0] += line.decode("utf-8", "surrogateescape")
            else:
                out.append([line.decode("utf-8", "surrogateescape")])
    return out


def make(rip_folder, out, only, converted=None, reuse=None):
    """Writes the recipe of the committed files under only (all when empty) from a rip; prints what it made. With reuse
    (an earlier recipe made from the same rip), a file whose bytes its record names (by SHA-256) keeps that record, so
    only changed and new files are matched against the rip again."""
    targets = [p for p in committed(only or ".") if p.startswith("ExportedProject/")]
    earlier = {}
    if reuse:
        with gzip.open(reuse, "rt") as f:
            for line in f:
                record = json.loads(line)
                earlier[record["path"]] = record
    kept = {}
    wanted = set()
    texts = {}
    for path in targets:
        with open(os.path.join(ROOT, path), "rb") as f:
            data = f.read()
        if path in earlier and earlier[path]["sha"] == sha(data):
            kept[path] = earlier[path]
            continue
        if is_text(data):
            texts[path] = data
            wanted.update(key(shape(line, numbered(path))[0]) for line in split(data))
    rip = Rip(rip_folder, converted)
    rip.load(wanted)
    by_shape = {}
    for rip_path, keys in rip.lines.items():
        by_shape.setdefault(hashlib.blake2b(b"".join(keys), digest_size=16).digest(), rip_path)
    records = []
    counts = collections.Counter()
    ours_bytes = 0
    game_binaries = collections.Counter()
    ours = set()
    folders = {os.path.dirname(p) for p in rip.files for _ in [0]}
    for path in list(folders):
        while path and path not in ("ExportedProject",):
            path = os.path.dirname(path)
            folders.add(path)
    target_set = set(targets)
    for path in sorted(targets, key=lambda p: p.endswith(".meta")):
        if path.endswith(".meta"):
            asset = path[:-5]
            if asset in ours or (asset not in target_set and asset not in folders):
                ours.add(path)
                counts["meta of ours"] += 1
                continue
        if path in kept:
            records.append(kept[path])
            counts["kept from the earlier recipe"] += 1
            continue
        if path not in texts:
            with open(os.path.join(ROOT, path), "rb") as f:
                data = f.read()
            source = rip.by_hash.get(sha(data))
            if source:
                records.append({"path": path, "rip": source, "sha": sha(data)})
                counts["binary from the rip"] += 1
            elif path.startswith(GAME_FOLDERS):
                counts["binary not in the rip, in the game's folders"] += 1
                game_binaries["/".join(path.split("/")[:5])] += 1
            else:
                counts["binary of ours"] += 1
                ours.add(path)
            continue
        data = texts[path]
        main = path if path in rip.lines else by_shape.get(hashlib.blake2b(b"".join(key(shape(line, numbered(path))[0]) for line in split(data)), digest_size=16).digest())
        parts = edits(path, pieces(path, data, rip, main), rip, main)
        long_from_rip = sum(1 for piece in parts if len(piece) == 7 for offset in range(piece[2]) if len(rip.text(piece[0])[0][piece[1] + offset].strip()) > MIN_LINE)
        long_from_rip += sum(1 for piece in parts if len(piece) == 8)
        if long_from_rip == 0 and main is None:
            counts["text of ours"] += 1
            ours.add(path)
            continue
        record = {"path": path, "sha": sha(data), "pieces": parts}
        records.append(record)
        own = sum(len(piece[0].encode("utf-8", "surrogateescape")) for piece in parts if len(piece) == 1)
        own += sum(len(op.encode("utf-8", "surrogateescape")) for piece in parts if len(piece) == 8 for op in piece[4] if isinstance(op, str))
        ours_bytes += own
        counts["text from the rip" if own == 0 else "text changed"] += 1
    with gzip.open(out, "wt") as f:
        for record in records:
            f.write(json.dumps(record, separators=(",", ":")) + "\n")
    print("RECIPE %s: %d files from the rip; %s; %.1f KB of our text in it; %.1f MB written" % (
        out, len(records), ", ".join("%s %d" % item for item in sorted(counts.items())), ours_bytes / 1024.0, os.path.getsize(out) / 1048576.0))
    for folder, n in game_binaries.most_common(10):
        print("  not in the rip: %d in %s" % (n, folder))

    return records


def rebuild(record, rip):
    """A record's file rebuilt from a rip; raises ValueError naming what doesn't match."""
    if "rip" in record:
        found = rip.find(record["rip"], lambda path: sha(rip.read(path)) == record["sha"])
        if found is None:
            raise ValueError("the rip has no %s as the recipe knows it" % record["rip"])
        return rip.read(found)
    out = []
    for piece in record["pieces"]:
        if len(piece) == 1:
            out.append(piece[0].encode("utf-8", "surrogateescape"))
            continue
        if len(piece) == 8:
            _, source, number, digest, ops, tokens, trailing, ending = piece
            place = rip.locate(source, number, 1, digest)
            if place is None:
                raise ValueError("%s line %d isn't the game's as the recipe knows it" % (source, number + 1))
            found, number = place
            lines, keys = rip.text(found)
            body = apply_ops(shape(lines[number], numbered(found))[0].decode("utf-8", "surrogateescape"), ops).encode("utf-8", "surrogateescape")
            if tokens:
                values = iter(t.encode() for t in tokens)
                body = re.sub(re.escape(SLOT), lambda m: next(values), body)
            out.append(body + (trailing or "").encode("latin-1") + ending.encode("latin-1"))
            continue
        source, start, count, digest, tokens, trailing, endings = piece
        place = rip.locate(source, start, count, digest)
        if place is None:
            raise ValueError("%s lines %d to %d aren't the game's as the recipe knows them" % (source, start + 1, start + count))
        found, start = place
        lines, keys = rip.text(found)
        numbers = numbered(found)
        for offset in range(count):
            body = shape(lines[start + offset], numbers)[0]
            ending = (b"\n" if endings is None else endings.encode("latin-1") if isinstance(endings, str) else endings[offset].encode("latin-1"))
            if tokens and tokens[offset]:
                values = iter(t.encode() for t in tokens[offset])
                body = re.sub(re.escape(SLOT), lambda m: next(values), body)
            if trailing and trailing[offset]:
                body += trailing[offset].encode("latin-1")
            out.append(body + ending)
    return b"".join(out)


def apply(rip_folder, recipe, out, converted=None):
    """Rebuilds every file of a recipe from a rip (and its converted Lua) into out, each checked by its SHA-256; how
    many failed."""
    rip = Rip(rip_folder, converted)
    failed = 0
    done = 0
    with gzip.open(recipe, "rt") as f:
        for line in f:
            record = json.loads(line)
            try:
                data = rebuild(record, rip)
            except ValueError as error:
                print("FAILED %s: %s" % (record["path"], error))
                failed += 1
                continue
            if sha(data) != record["sha"]:
                print("FAILED %s: rebuilt, but not as the project has it" % record["path"])
                failed += 1
                continue
            target = os.path.join(out, record["path"])
            os.makedirs(os.path.dirname(target), exist_ok=True)
            with open(target, "wb") as w:
                w.write(data)
            done += 1
    print("APPLY %s: %d files rebuilt and checked, %d failed" % (out, done, failed))
    return failed


def main():
    parser = argparse.ArgumentParser()
    sub = parser.add_subparsers(dest="command", required=True)
    m = sub.add_parser("make")
    m.add_argument("--rip", required=True)
    m.add_argument("--out", required=True)
    m.add_argument("--only", default="")
    m.add_argument("--converted")
    m.add_argument("--reuse")
    a = sub.add_parser("apply")
    a.add_argument("--rip", required=True)
    a.add_argument("--recipe", required=True)
    a.add_argument("--out", required=True)
    a.add_argument("--converted")
    args = parser.parse_args()
    if args.command == "make":
        make(os.path.abspath(args.rip), args.out, args.only, args.converted and os.path.abspath(args.converted), args.reuse)
    else:
        sys.exit(1 if apply(os.path.abspath(args.rip), args.recipe, os.path.abspath(args.out), args.converted and os.path.abspath(args.converted)) else 0)


if __name__ == "__main__":
    main()
