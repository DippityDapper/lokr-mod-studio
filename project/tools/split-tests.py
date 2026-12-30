#!/usr/bin/env python3
"""Splits the game's EditMode test files into the halves tools/proof.sh runs side by side.

Test files that name each other's classes stay in one half, with the files they name, so each half's copy compiles and no
test runs twice; files without tests (helpers) are in both. The halves are balanced by the classes' times recorded in
tools/test-times.txt (seconds and class per line), longest first, each to the half with less time so far; a class not
recorded counts one second. The record changes only when made again, so each half holds the same tests from one proof to
the next (a test that needs what an earlier one left behind shows up once, not now and then). Prints the test files
(relative to the EditMode folder) the copy of the half named leaves out.

Usage: tools/split-tests.py 1|2
       tools/split-tests.py --record RESULTS.xml ...   (records the classes' times from a proof's EditMode results)
"""
import os
import re
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
TESTS = os.path.join(ROOT, "ExportedProject", "Assets", "Tests", "EditMode")
RECORD = os.path.join(ROOT, "tools", "test-times.txt")


def test_files(folder):
    """Each .cs file under folder (relative path) with its text."""
    files = {}
    for where, _, names in os.walk(folder):
        for name in names:
            if name.endswith(".cs"):
                path = os.path.join(where, name)
                files[os.path.relpath(path, folder)] = open(path, encoding="utf-8-sig").read()
    return files


def classes(text):
    return re.findall(r"^\s*(?:public |internal )?(?:static |sealed |abstract |partial )*class (\w+)", text, re.M)


def has_tests(text):
    return re.search(r"\[(Test|UnityTest|TestCase|TestCaseSource)\b", text) is not None


def groups(files):
    """The test files in groups that must stay together: a file with the test files whose classes it names, transitively."""
    tests = sorted(f for f, text in files.items() if has_tests(text))
    named = {f: {g for g in tests if g != f and any(re.search(r"\b%s\b" % c, files[f]) for c in classes(files[g]))} for f in tests}
    group_of = {f: {f} for f in tests}
    for f in tests:
        for g in named[f]:
            merged = group_of[f] | group_of[g]
            for member in merged:
                group_of[member] = merged
    unique = []
    for group in group_of.values():
        if group not in unique:
            unique.append(group)
    return [sorted(group) for group in unique]


def times(results):
    """Seconds per test class in the results files."""
    seconds = {}
    for path in results:
        for match in re.finditer(r'<test-case [^>]*?fullname="([^"]+)"[^>]*?duration="([0-9.]+)"', open(path).read()):
            name = match.group(1).split("(")[0].rsplit(".", 1)[0]
            seconds[name] = seconds.get(name, 0.0) + float(match.group(2))
    return seconds


def recorded():
    """The classes' recorded seconds (none before the first record)."""
    if not os.path.exists(RECORD):
        return {}
    return {name: float(seconds) for seconds, name in (line.split() for line in open(RECORD) if line.strip())}


def halves(files, seconds):
    def cost(group):
        return sum(seconds.get(c, 1.0) for f in group for c in classes(files[f]))
    half, load = ([], []), [0.0, 0.0]
    for group in sorted(groups(files), key=lambda g: (-cost(g), g)):
        lighter = 0 if load[0] <= load[1] else 1
        half[lighter].extend(group)
        load[lighter] += cost(group)
    return half


def helpers_naming_tests(files):
    """Files without tests that name a test file's class (the halves can't leave that file out): (helper, class) pairs."""
    tests = [f for f, text in files.items() if has_tests(text)]
    return [(f, c) for f, text in files.items() if not has_tests(text) for g in tests for c in classes(files[g]) if re.search(r"\b%s\b" % c, text)]


def main():
    if len(sys.argv) > 2 and sys.argv[1] == "--record":
        seconds = times(sys.argv[2:])
        with open(RECORD, "w") as f:
            f.writelines("%.1f %s\n" % (seconds[name], name) for name in sorted(seconds))
        print("recorded %d classes, %.0f s, in %s" % (len(seconds), sum(seconds.values()), os.path.relpath(RECORD, ROOT)))
        return
    if len(sys.argv) != 2 or sys.argv[1] not in ("1", "2"):
        sys.exit(__doc__)
    files = test_files(TESTS)
    for helper, name in helpers_naming_tests(files):
        sys.exit("%s has no tests but names the test class %s, which a half leaves out: move what it uses into a file without tests" % (helper, name))
    first, second = halves(files, recorded())
    for f in sorted(second if sys.argv[1] == "1" else first):
        print(f)


if __name__ == "__main__":
    main()
