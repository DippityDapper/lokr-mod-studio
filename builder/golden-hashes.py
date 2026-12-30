#!/usr/bin/env python3
"""Writes ExportedProject/TestFixtures/Goldens/hashes.sha256: every golden's SHA-256 by its path under Goldens, as
sha256sum writes them. The public repository ships these hashes only, since the goldens hold the
game's content (its units, names and numbers); the tests' Goldens.Check checks a golden whose text is missing by its
hash, and fails a golden whose hash here is stale.

Usage: tools/golden-hashes.py [--check]   (--check only compares, exit 1 when the file would change)
"""
import hashlib
import os
import sys

ROOT = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "ExportedProject", "TestFixtures", "Goldens")
HASHES = os.path.join(ROOT, "hashes.sha256")


def lines():
    """The hash file's lines for the goldens on disk, sorted by path."""
    out = []
    for folder, _, names in os.walk(ROOT):
        for name in names:
            if name.endswith(".txt"):
                path = os.path.join(folder, name)
                with open(path, "rb") as f:
                    out.append((os.path.relpath(path, ROOT).replace(os.sep, "/"), hashlib.sha256(f.read()).hexdigest()))
    return "".join("%s  %s\n" % (digest, path) for path, digest in sorted(out))


def main():
    text = lines()
    current = open(HASHES).read() if os.path.exists(HASHES) else ""
    if "--check" in sys.argv:
        print("GOLDEN HASHES %s" % ("OK" if text == current else "STALE: run tools/golden-hashes.py"))
        sys.exit(0 if text == current else 1)
    with open(HASHES, "w") as f:
        f.write(text)
    print("GOLDEN HASHES: %d goldens" % text.count("\n"))


if __name__ == "__main__":
    main()
