#!/usr/bin/env python3
"""Every file the LoKR Moddable installer fetches on a player's machine, and pinning them (installer/fetch.json).

  list   what is fetched, for whom, from where, and its pinned size and SHA-256 (nothing is downloaded): the installer's
         own list (Python on Windows, the .NET runtime on both) and what its builder fetches itself (AssetRipper,
         pinned in builder/lokr-build.py); the NuGet packages the builder fetches when run by hand are carried by the
         installer instead, so they aren't fetched
  pin    downloads each entry of fetch.json that has no size and SHA-256 yet (--all: every entry again), once, and
         writes them in; a download is never kept. It downloads from the internet
  check  downloads each pinned entry and checks it against its pin (a release's last check before it is built)

Usage: installer/pin-fetches.py list | pin [--all] | check
"""
import hashlib
import importlib.util
import json
import os
import sys
import tempfile
import urllib.request

HERE = os.path.dirname(os.path.abspath(__file__))
FETCHES = os.path.join(HERE, "fetch.json")


def builder_module():
    """The builder's lokr-build.py (the reconstruction's tools/, or the release's builder/), as a module, or None."""
    for folder in (os.path.join(HERE, "..", "tools"), os.path.join(HERE, "..", "builder")):
        path = os.path.join(folder, "lokr-build.py")
        if os.path.isfile(path):
            spec = importlib.util.spec_from_file_location("lokr_build", path)
            module = importlib.util.module_from_spec(spec)
            spec.loader.exec_module(module)
            return module
    return None


def download(url):
    """Downloads url into a temporary file; its (size, SHA-256), the file removed."""
    digest = hashlib.sha256()
    size = 0
    with tempfile.TemporaryFile() as f, urllib.request.urlopen(urllib.request.Request(url, headers={"User-Agent": "lokr-moddable-installer"})) as response:
        while True:
            block = response.read(1 << 20)
            if not block:
                break
            f.write(block)
            digest.update(block)
            size += len(block)
    return size, digest.hexdigest()


def listing():
    rows = []
    for entry in json.load(open(FETCHES))["files"]:
        rows.append((entry["system"], "installer", entry["about"], entry["url"], entry["size"] or None, entry["sha256"] or None))
    builder = builder_module()
    if builder is not None:
        pins = builder.ASSETRIPPER
        for system in ("Windows", "Linux"):
            name, digest = pins[system]
            rows.append((system.lower(), "builder", "AssetRipper %s (GitHub release)" % pins["version"], pins["url"] + name, None, digest))
    for system, by, about, url, size, digest in rows:
        print("%-8s %-9s %s\n  %s\n  size %s, SHA-256 %s" % (system, by, about, url, "%d bytes (%.1f MB)" % (size, size / 1048576) if size else "not pinned",
                                                               digest or "not pinned"))
    return 0


def pin(everything):
    data = json.load(open(FETCHES))
    for entry in data["files"]:
        if entry["size"] and entry["sha256"] and not everything:
            continue
        print("downloading %s ..." % entry["url"])
        entry["size"], entry["sha256"] = download(entry["url"])
        print("  %d bytes, SHA-256 %s" % (entry["size"], entry["sha256"]))
    with open(FETCHES, "w") as f:
        json.dump(data, f, indent=1)
        f.write("\n")
    return 0


def check():
    wrong = 0
    for entry in json.load(open(FETCHES))["files"]:
        if not (entry["size"] and entry["sha256"]):
            print("NOT PINNED %s" % entry["url"])
            wrong += 1
            continue
        size, digest = download(entry["url"])
        ok = (size, digest) == (entry["size"], entry["sha256"])
        wrong += not ok
        print("%s %s" % ("ok  " if ok else "DIFFERS", entry["url"]))
    return 1 if wrong else 0


def main():
    if len(sys.argv) >= 2 and sys.argv[1] == "list":
        return listing()
    if len(sys.argv) >= 2 and sys.argv[1] == "pin":
        return pin("--all" in sys.argv)
    if len(sys.argv) >= 2 and sys.argv[1] == "check":
        return check()
    print(__doc__)
    return 2


if __name__ == "__main__":
    sys.exit(main())
