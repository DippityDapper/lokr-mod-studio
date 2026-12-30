#!/usr/bin/env python3
"""Classifies every committed file of the reconstruction against AssetRipper's export of the game,
so the builder knows what it ships and what it must make from a modder's install.

Each file of HEAD is, by content:
  baseline    the game's decompiled code (scripts-baseline/, counted with the export: it holds the game's DLLs)
  unchanged   the export's file at its path, as it was
  moved       an export file, as it was, at another path (git's rename detection gives up at this size)
  renumbered  an export file, as it was but for its GUIDs and IDs (AssetRipper numbers them anew on each run) and
              Unity's saving it again (trailing spaces)
  changed     an export file changed: the same path, or the same asset (its .meta's GUID)
  derived     a new file built largely from the export's lines (a class moved into a file of its own)
  converted   data under Resources not matching the export's lines (made by a converter, such as the JSON
              from the game's Lua): the builder runs the converter on the rip
  ours        a new file sharing little with the export (our code, tools, docs, fixtures)
  check       a new binary file in the game's asset folders, of unknown origin
and each export file nothing in HEAD keeps (by content or GUID) is "deleted".

Usage: tools/release-audit.py [--base REF] [--head REF] [--out DIR]
Writes DIR/summary.txt (counts by kind, family and folder) and DIR/manifest.tsv (path, kind, family, detail),
DIR defaulting to test-output/release-audit/.
"""
import argparse
import collections
import hashlib
import os
import re
import subprocess
import threading

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
TEXT = {".cs": "code", ".json": "data", ".txt": "data", ".lua": "data", ".bytes": "data", ".xml": "data",
        ".prefab": "yaml", ".unity": "yaml", ".asset": "yaml", ".mat": "yaml", ".controller": "yaml",
        ".anim": "yaml", ".overrideController": "yaml", ".mask": "yaml", ".physicMaterial": "yaml",
        ".spriteatlas": "yaml", ".shader": "code", ".cginc": "code", ".hlsl": "code", ".asmdef": "data",
        ".md": "docs", ".py": "tools", ".sh": "tools", ".meta": "meta"}
GAME_FOLDERS = ("ExportedProject/Assets/Game/", "ExportedProject/Assets/Resources/", "ExportedProject/Assets/Recovered/")
MIN_LINE = 25
DERIVED = 0.2
GUID_ANY = re.compile(rb"[0-9a-f]{32}")
LONG_NUMBER = re.compile(rb"-?[0-9]{6,}")
TRAILING = re.compile(rb"[ \t]+\n")


def family(path):
    """The family of a file by its extension: code, data, yaml, meta, docs, tools, or binary."""
    return TEXT.get(os.path.splitext(path)[1], "binary")


def tree(ref):
    """The files of a commit: path to blob id (git's -z listing, so no path is quoted)."""
    out = subprocess.run(["git", "ls-tree", "-r", "-z", ref], cwd=ROOT, check=True, capture_output=True).stdout
    files = {}
    for entry in out.split(b"\0"):
        if entry:
            meta, path = entry.split(b"\t", 1)
            files[path.decode("utf-8", "surrogateescape")] = meta.split()[2].decode()
    return files


def blobs(ids):
    """The contents of these blobs, read through one git cat-file --batch (fed from a thread: written all at once, the
    ids filled the pipe while git waited for its output to be read)."""
    ids = list(ids)
    process = subprocess.Popen(["git", "cat-file", "--batch"], cwd=ROOT, stdin=subprocess.PIPE, stdout=subprocess.PIPE)

    def feed():
        process.stdin.write("".join(i + "\n" for i in ids).encode())
        process.stdin.close()

    feeder = threading.Thread(target=feed, daemon=True)
    feeder.start()
    for blob in ids:
        header = process.stdout.readline().split()
        size = int(header[2])
        data = process.stdout.read(size)
        process.stdout.read(1)
        yield blob, data
    process.wait()


def line_keys(data):
    """The 64-bit keys of a text's lines long enough to tell where they come from."""
    keys = set()
    for line in data.decode("utf-8", "replace").splitlines():
        line = line.strip()
        if len(line) > MIN_LINE:
            keys.add(int.from_bytes(hashlib.blake2b(line.encode(), digest_size=8).digest(), "little"))
    return keys


def normalized(data):
    """A text with its GUIDs and long numbers (fileIDs, internal IDs) blanked, as AssetRipper numbers them anew on each
    run (the reconstruction's own export of 2026-10-07 and the tag's re-run of 2026-11-01 differ), and its trailing
    spaces dropped, as Unity writes "key: " where AssetRipper wrote "key:" (an asset Unity saved again)."""
    return TRAILING.sub(b"\n", LONG_NUMBER.sub(b"N", GUID_ANY.sub(b"G", data.replace(b"\r\n", b"\n"))))


def classify(base, head, baseline):
    """Each HEAD path's (kind, detail), and the export's paths nothing in HEAD keeps.
    base: the export's path to (blob, normalized digest); head: HEAD's likewise; baseline: HEAD's paths that are
    the game's decompiled code (scripts-baseline/), counted with the export."""
    exact = collections.defaultdict(list)
    loose = collections.defaultdict(list)
    for path, (blob, digest) in base.items():
        exact[blob].append(path)
        if digest:
            loose[digest].append(path)
    kinds = {}
    kept = set()
    for path, (blob, digest) in head.items():
        if path in baseline:
            kinds[path] = ("baseline", "the game's decompiled code, the builder's to make")
        elif base.get(path, (None,))[0] == blob:
            kinds[path] = ("unchanged", "")
            kept.add(path)
        elif blob in exact:
            kinds[path] = ("moved", exact[blob][0])
            kept.update(exact[blob])
        elif digest and digest in loose:
            kinds[path] = ("renumbered", loose[digest][0])
            kept.update(loose[digest])
        elif path in base:
            kinds[path] = ("changed", path)
            kept.add(path)
        elif family(path) == "binary":
            kinds[path] = ("check", "") if path.startswith(GAME_FOLDERS) else ("ours", "")
        else:
            kinds[path] = ("pending", "")
    deleted = sorted(p for p in base if p not in kept and p not in baseline)
    return kinds, deleted


def read(files):
    """Each file's (blob, digest of its normalized text, or None for a binary), and the line keys of each text blob."""
    out = {}
    texts = collections.defaultdict(list)
    for path, blob in files.items():
        out[path] = (blob, None)
        if family(path) != "binary":
            texts[blob].append(path)
    keys = {}
    for blob, data in blobs(sorted(texts)):
        norm = normalized(data)
        digest = hashlib.blake2b(norm, digest_size=16).hexdigest()
        for path in texts[blob]:
            out[path] = (blob, digest)
        if family(texts[blob][0]) != "meta":
            keys[blob] = line_keys(norm)
    return out, keys


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--base", default="base-game-export")
    parser.add_argument("--head", default="HEAD")
    parser.add_argument("--out", default=os.path.join(ROOT, "test-output", "release-audit"))
    args = parser.parse_args()
    head_files = tree(args.head)
    baseline = {p for p in head_files if p.startswith("scripts-baseline/")}
    base_files = tree(args.base)
    base_files.update({p: head_files[p] for p in baseline})
    base, base_keys = read(base_files)
    head, head_keys = read(head_files)
    kinds, deleted = classify(base, head, baseline)
    game_keys = set()
    for blob_keys in base_keys.values():
        game_keys |= blob_keys
    for path, (kind, _) in list(kinds.items()):
        if kind != "pending":
            continue
        own = head_keys.get(head[path][0], set())
        ratio = len(own & game_keys) / len(own) if own else 0.0
        if ratio > DERIVED:
            kinds[path] = ("derived", "%.0f%% game lines" % (ratio * 100))
        elif path.startswith("ExportedProject/Assets/Resources/") and family(path) == "data":
            kinds[path] = ("converted", "%.0f%% game lines" % (ratio * 100))
        else:
            kinds[path] = ("ours", "%.0f%% game lines" % (ratio * 100) if own else "")
    os.makedirs(args.out, exist_ok=True)
    with open(os.path.join(args.out, "manifest.tsv"), "w") as f:
        for path in sorted(kinds):
            kind, detail = kinds[path]
            f.write("%s\t%s\t%s\t%s\n" % (path, kind, family(path), detail))
        for path in deleted:
            f.write("%s\tdeleted\t%s\t\n" % (path, family(path)))
    counts = collections.Counter((k, family(p)) for p, (k, _) in kinds.items())
    counts.update(("deleted", family(p)) for p in deleted)
    folders = collections.Counter((k, "/".join(p.split("/")[:3])) for p, (k, _) in kinds.items() if k in ("changed", "derived", "converted", "check"))
    lines = ["release audit: %s against %s and scripts-baseline; %d files in HEAD, %d in the export" % (args.head, args.base, len(head_files), len(base_files) - len(baseline)), ""]
    for kind in ("baseline", "unchanged", "moved", "renumbered", "changed", "derived", "converted", "ours", "check", "deleted"):
        row = {fam: n for (k, fam), n in counts.items() if k == kind}
        lines.append("%-10s %6d  %s" % (kind, sum(row.values()), ", ".join("%s %d" % item for item in sorted(row.items(), key=lambda i: -i[1]))))
    lines += ["", "where the changed, derived, converted and check files are:"]
    for (kind, folder), n in sorted(folders.items(), key=lambda i: -i[1])[:25]:
        lines.append("  %-10s %6d  %s" % (kind, n, folder))
    open(os.path.join(args.out, "summary.txt"), "w").write("\n".join(lines) + "\n")
    print("\n".join(lines))


if __name__ == "__main__":
    main()
