#!/usr/bin/env python3
"""Assembles what the LoKR Moddable installer carries (installer/build.sh runs this): the builder as the lokr-modding
release has it, so the installer runs the same builder/lokr-game.py a modder runs by hand.

From a release (--release DIR, the exported lokr-mod-studio repository): its builder/, recipe/, the parts of project/ the
no-Unity builder reads (ExportedProject/Assets/Scripts, Resources and Plugins/Roslyn, own-bundle/Windows), Mod Studio's
runtime package, the Examples' art and written tutorials (mod-studio/packages/com.lokr.studio/Runtime and Examples~,
mod-studio/docs/tutorials), its
LICENSE and THIRD-PARTY-NOTICES.md.

Without --release, a LOCAL TEST payload from this reconstruction: the builder's files (export-release.py's list), the
reconstruction's own sources for the same project/ parts instead of the recipe (the installer then runs the builder with
--sources), Mod Studio's committed package, Examples' art and tutorials from --studio (default ../mod-studio), and a
LOCAL-ONLY file.
It holds the game's code: it never leaves this machine.

Either way it adds the Roslyn DLLs (--roslyn DIR, each checked against the builder's roslyn.json) into tools/csc, where
build.sh puts the prebuilt lokr-csc and data tool, and version.txt.

Usage: installer/pack-payload.py --out DIR [--release DIR] [--studio DIR] --roslyn DIR
       installer/pack-payload.py --zip DIR OUT.zip     (the folder zipped, entries sorted, times fixed)
"""
import argparse
import hashlib
import importlib.util
import json
import os
import shutil
import subprocess
import sys
import zipfile

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
PROJECT_PARTS = ("ExportedProject/Assets/Scripts/", "ExportedProject/Assets/Resources/", "ExportedProject/Assets/Plugins/Roslyn/", "own-bundle/Windows/")
STUDIO_PARTS = ("packages/com.lokr.studio/Runtime/", "packages/com.lokr.studio/Examples~/", "packages/com.lokr.studio/package.json", "packages/com.lokr.studio/CREDITS.md", "docs/tutorials/")
SKIPPED = ("__pycache__", "/bin/", "/obj/", ".pyc")


def wanted(path, parts):
    """Whether a path (with forward slashes) is under one of parts and not a build output."""
    return path.startswith(parts) and not any(s in "/" + path for s in SKIPPED)


def copy(source, target):
    os.makedirs(os.path.dirname(target), exist_ok=True)
    shutil.copy2(source, target)


def tracked(folder, *paths):
    """A git repository's files (tracked, and new ones not ignored) under paths, as forward-slash paths."""
    out = subprocess.run(["git", "ls-files", "-z", "--cached", "--others", "--exclude-standard", "--"] + list(paths), cwd=folder, check=True, capture_output=True).stdout
    return [p.decode("utf-8", "surrogateescape") for p in out.split(b"\0") if p]


def committed(folder, target, *paths):
    """A git repository's committed files under paths (git archive HEAD), unpacked into target."""
    import tarfile
    import tempfile
    archive = subprocess.run(["git", "archive", "HEAD", "--"] + list(paths), cwd=folder, check=True, capture_output=True).stdout
    with tempfile.TemporaryFile() as f:
        f.write(archive)
        f.seek(0)
        with tarfile.open(fileobj=f) as t:
            t.extractall(target)


def walk(folder):
    """Every file under a folder, as forward-slash paths relative to it."""
    for root, dirs, names in os.walk(folder):
        dirs.sort()
        for name in sorted(names):
            yield os.path.relpath(os.path.join(root, name), folder).replace(os.sep, "/")


def from_release(release, out):
    if not os.path.isfile(os.path.join(release, "recipe", "reconstruction.recipe.gz")):
        sys.exit("no lokr-modding release at %s (its recipe/reconstruction.recipe.gz)" % release)
    for path in walk(os.path.join(release, "builder")):
        if wanted(path, ("",)):
            copy(os.path.join(release, "builder", path), os.path.join(out, "builder", path))
    copy(os.path.join(release, "recipe", "reconstruction.recipe.gz"), os.path.join(out, "recipe", "reconstruction.recipe.gz"))
    for path in walk(os.path.join(release, "project")):
        if wanted(path, PROJECT_PARTS):
            copy(os.path.join(release, "project", path), os.path.join(out, "project", path))
    for path in walk(os.path.join(release, "mod-studio")):
        if wanted(path, STUDIO_PARTS):
            copy(os.path.join(release, "mod-studio", path), os.path.join(out, "mod-studio", path))
    for name in ("LICENSE", "THIRD-PARTY-NOTICES.md"):
        if os.path.isfile(os.path.join(release, name)):
            copy(os.path.join(release, name), os.path.join(out, name))
    head = subprocess.run(["git", "log", "-1", "--format=%h %cs"], cwd=release, capture_output=True, text=True).stdout.strip()
    return "lokr-modding " + (head or "release")


def from_reconstruction(studio, out):
    spec = importlib.util.spec_from_file_location("export_release", os.path.join(ROOT, "tools", "export-release.py"))
    export = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(export)
    for item in export.BUILDER_FILES:
        for path in tracked(ROOT, item):
            if wanted(path, ("tools/",)):
                copy(os.path.join(ROOT, path), os.path.join(out, "builder", os.path.relpath(path, "tools")))
    for path in tracked(ROOT, *[p.rstrip("/") for p in PROJECT_PARTS]):
        if wanted(path, PROJECT_PARTS):
            copy(os.path.join(ROOT, path), os.path.join(out, "project", path))
    if not os.path.isfile(os.path.join(studio, "packages", "com.lokr.studio", "Runtime", "Lokr.Studio.asmdef")):
        sys.exit("no Mod Studio repository at %s (give --studio)" % studio)
    committed(studio, os.path.join(out, "mod-studio"), "packages/com.lokr.studio/Runtime", "packages/com.lokr.studio/Examples~", "packages/com.lokr.studio/package.json", "packages/com.lokr.studio/CREDITS.md", "docs/tutorials")
    with open(os.path.join(out, "LOCAL-ONLY"), "w") as f:
        f.write("A local test build of the LoKR Moddable installer: its project/ holds the reconstruction's sources, the game's code among them. Never share it.\n")
    game = subprocess.run(["git", "log", "-1", "--format=%h %cs"], cwd=ROOT, capture_output=True, text=True).stdout.strip()
    dirty = subprocess.run(["git", "status", "--porcelain", "--", "tools", "installer"], cwd=ROOT, capture_output=True, text=True).stdout.strip()
    mod_studio = subprocess.run(["git", "log", "-1", "--format=%h"], cwd=studio, capture_output=True, text=True).stdout.strip()
    return "local test build: game %s%s, Mod Studio %s" % (game, " (with uncommitted builder edits)" if dirty else "", mod_studio)


def add_roslyn(roslyn, out):
    """The Roslyn DLLs the builder pins (roslyn.json) into tools/csc, each checked by its SHA-256."""
    pins = json.load(open(os.path.join(out, "builder", "roslyn.json")))["files"]
    target = os.path.join(out, "tools", "csc")
    os.makedirs(target, exist_ok=True)
    for pin in pins:
        path = os.path.join(roslyn, pin["file"])
        if not os.path.isfile(path) or hashlib.sha256(open(path, "rb").read()).hexdigest() != pin["sha256"]:
            sys.exit("%s isn't the Roslyn DLL the builder pins (roslyn.json)" % path)
        shutil.copy2(path, os.path.join(target, pin["file"]))
    return len(pins)


def make_zip(folder, target):
    """The folder zipped: entries in sorted order with a fixed time, so the same files make the same zip."""
    with zipfile.ZipFile(target, "w", zipfile.ZIP_DEFLATED, compresslevel=9) as z:
        for path in walk(folder):
            info = zipfile.ZipInfo(path, (2026, 1, 1, 0, 0, 0))
            info.compress_type = zipfile.ZIP_DEFLATED
            info.external_attr = 0o644 << 16
            with open(os.path.join(folder, path), "rb") as f:
                z.writestr(info, f.read())


def main():
    if len(sys.argv) == 4 and sys.argv[1] == "--zip":
        make_zip(sys.argv[2], sys.argv[3])
        print("PAYLOAD ZIP %s (%.1f MB)" % (sys.argv[3], os.path.getsize(sys.argv[3]) / 1048576))
        return
    parser = argparse.ArgumentParser()
    parser.add_argument("--out", required=True)
    parser.add_argument("--release")
    parser.add_argument("--studio", default=os.path.join(os.path.dirname(ROOT), "mod-studio"))
    parser.add_argument("--roslyn", required=True)
    args = parser.parse_args()
    out = os.path.abspath(args.out)
    if os.path.exists(out):
        shutil.rmtree(out)
    os.makedirs(out)
    version = from_release(os.path.abspath(args.release), out) if args.release else from_reconstruction(os.path.abspath(args.studio), out)
    count = add_roslyn(os.path.abspath(args.roslyn), out)
    with open(os.path.join(out, "version.txt"), "w") as f:
        f.write(version + "\n")
    print("PAYLOAD %s: %d files, %d Roslyn DLLs (%s)" % (out, sum(1 for _ in walk(out)), count, version))


if __name__ == "__main__":
    main()
