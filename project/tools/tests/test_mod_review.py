"""The mod review tool (tools/mod-review.py): a mod zip sent to a server checked before approval, one report of pass,
flag and refuse lines. A clean mod passes every check that runs; refused: a zip the game refuses, entries sharing
bytes, a header that lies, a file packed past 200:1, a DLL, a file that starts like a program, a file that isn't what
its name says, C# outside scripts/, a copy of a game file or a re-saved game picture, malware ClamAV knows, an id
another modder owns, a version not newer than the approved one, an author who isn't the sender, a zip over the
server's limit; flagged: JSON that doesn't read, a picture like one of the game's, a name or content ids another mod
has, a need the server lacks, changed C# in an update (the diff shown, new risky uses named), words that suggest
mature content in a mod that doesn't say it is, the game's scan's findings; not run, and said so: the malware scan
without ClamAV or its signatures, the C# scan and the content check without the game or bwrap. The game's parts are
played by a stand-in program reading the same arguments and writing the same JSON as the moddable game's commands.

Usage: python3 -m unittest discover -s tools/tests (tools/proof.sh runs it first)
"""
import contextlib
import importlib.util
import io
import json
import os
import shutil
import stat
import struct
import subprocess
import sys
import tempfile
import unittest
import zipfile
import zlib

HERE = os.path.dirname(os.path.abspath(__file__))
FIXTURES = os.path.join(HERE, "fixtures", "mod-review")
SPEC = importlib.util.spec_from_file_location("mod_review", os.path.join(os.path.dirname(HERE), "mod-review.py"))
REVIEW = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(REVIEW)

STAND_IN = r'''#!/usr/bin/env python3
import json, os, re, sys
args = sys.argv[1:]
def value(name):
    return args[args.index(name) + 1] if name in args and args.index(name) + 1 < len(args) else None
out = value("-lokr-review-out")
plan = json.load(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "plan.json")))
log = value("-logFile")
if log:
    open(log, "w").write("stand-in game\n" + plan.get("log", ""))
def mods(folder):
    found = []
    for name in sorted(os.listdir(folder)):
        manifest = os.path.join(folder, name, "mod.json")
        if os.path.isfile(manifest):
            found.append((json.load(open(manifest))["id"], name, os.path.join(folder, name)))
    return found
if value("-lokr-review-scan"):
    result = {"format": 1, "mods": []}
    for mod_id, name, root in mods(value("-lokr-review-scan")):
        findings = []
        for path, _, files in os.walk(root):
            for file in files:
                if file.endswith(".cs"):
                    relative = os.path.relpath(os.path.join(path, file), root).replace(os.sep, "/")
                    for number, line in enumerate(open(os.path.join(path, file), encoding="utf-8"), 1):
                        if "WebClient" in line:
                            findings.append({"kind": "network", "file": relative, "line": number, "column": 1, "symbol": "System.Net.WebClient", "what": "the network (System.Net)", "inModInit": False})
                        if "File." in line:
                            findings.append({"kind": "files", "file": relative, "line": number, "column": 1, "symbol": "System.IO.File.ReadAllText", "what": "files and folders (System.IO)", "inModInit": False})
        kinds = sorted(set(f["kind"] for f in findings))
        result["mods"].append({"id": mod_id, "folder": name, "files": [], "kinds": kinds, "summary": ["uses the internet or the network"] if "network" in kinds else [], "findings": findings, "errors": [], "outside": []})
elif value("-lokr-review-check"):
    home = os.environ.get("HOME", "")
    if plan.get("writeHome"):
        os.makedirs(os.path.join(home, ".config", "autostart"), exist_ok=True)
        open(os.path.join(home, ".config", "autostart", "stand-in.desktop"), "w").write("x")
    os.makedirs(os.path.join(home, ".config", "unity3d", "Game"), exist_ok=True)
    open(os.path.join(home, ".config", "unity3d", "Game", "prefs"), "w").write("the game's own")
    result = {"format": 1, "ok": True, "mods": [{"id": mod_id, "loaded": True, "errors": plan.get("errors", [])} for mod_id, _, _ in mods(value("-lokr-review-check"))],
              "report": {"conflicts": plan.get("conflicts", []), "replaced": [], "added": [m + ": units/ExampleCleanUnits" for m, _, _ in mods(value("-lokr-review-check"))], "patched": [], "errors": [], "warnings": [], "outsideApi": [], "runtime": []}, "checks": []}
else:
    sys.exit(3)
open(out, "w").write(json.dumps(result))
'''


def png(width=16, height=16, pixel=lambda x, y: (x * 16 % 256, y * 16 % 256, 128, 255), level=6, filters=(0,)):
    """A PNG (RGBA), each row filtered with the next of these filter types."""
    def chunk(kind, data):
        return struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data) & 0xFFFFFFFF)
    rows, previous = [], bytes(width * 4)
    for y in range(height):
        line = bytes(c for x in range(width) for c in pixel(x, y))
        kind = filters[y % len(filters)]
        out = bytearray()
        for i, value in enumerate(line):
            left = line[i - 4] if i >= 4 else 0
            up = previous[i]
            corner = previous[i - 4] if i >= 4 else 0
            predictor = {0: 0, 1: left, 2: up, 3: (left + up) // 2, 4: REVIEW.paeth(left, up, corner)}[kind]
            out.append((value - predictor) & 255)
        rows.append(bytes([kind]) + bytes(out))
        previous = line
    return b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", width, height, 8, 6, 0, 0, 0)) + chunk(b"IDAT", zlib.compress(b"".join(rows), level)) + chunk(b"IEND", b"")


def bwrap_works():
    """Whether bubblewrap can make a sandbox here (it can't inside some containers)."""
    if not shutil.which("bwrap"):
        return False
    try:
        return subprocess.run(["bwrap", "--unshare-all", "--ro-bind", "/", "/", "true"], stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, timeout=30).returncode == 0
    except (OSError, subprocess.TimeoutExpired):
        return False


class ModReviewTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.root = self.temp.name
        self.approved = os.path.join(self.root, "approved")
        os.makedirs(self.approved)
        self.no_index = os.path.join(self.root, "no-index.json.gz")

    def tearDown(self):
        self.temp.cleanup()

    def fixture_files(self, folder):
        """A fixture mod's files (name inside the zip: bytes)."""
        files = {}
        base = os.path.join(FIXTURES, folder)
        for path, _, names in os.walk(base):
            for name in names:
                full = os.path.join(path, name)
                with open(full, "rb") as f:
                    files[os.path.relpath(full, base).replace(os.sep, "/")] = f.read()
        return files

    def zip(self, name, files, folder=None):
        """A zip of these files (name: text or bytes) in the test's folder (or another)."""
        path = os.path.join(folder or self.root, name)
        with zipfile.ZipFile(path, "w", zipfile.ZIP_DEFLATED) as archive:
            for entry, data in sorted(files.items()):
                archive.writestr(entry, data)
        return path

    def clean(self, folder=None, name="example-clean-1.0.0.zip", extra=None, drop=()):
        """The clean fixture mod's zip, with a picture, extra files and files left out."""
        files = self.fixture_files("clean")
        files["example-clean/picture.png"] = png()
        for key in drop:
            files.pop(key)
        files.update(extra or {})
        return self.zip(name, files, folder)

    def review(self, path, **options):
        """The review of a zip, with no index of the game's files unless one is given."""
        options.setdefault("index", self.no_index)
        options.setdefault("sandbox_check", False)
        return REVIEW.review(path, **options)

    def lines(self, report, check, level=None):
        return [l for l in report.lines[check] if level is None or l["level"] == level]

    def texts(self, report, check, level=None):
        return "\n".join(("%s: " % l["file"] if l.get("file") else "") + l["text"] for l in self.lines(report, check, level))

    def stand_in_game(self, plan=None):
        """A stand-in moddable game (the review commands' arguments and JSON) in its own folder."""
        folder = os.path.join(self.root, "game")
        os.makedirs(folder, exist_ok=True)
        program = os.path.join(folder, "legends.x86_64")
        with open(program, "w") as f:
            f.write(STAND_IN)
        os.chmod(program, os.stat(program).st_mode | stat.S_IXUSR)
        with open(os.path.join(folder, "plan.json"), "w") as f:
            json.dump(plan or {}, f)
        return folder

    def test_clean_mod_passes_every_check_that_runs(self):
        report = self.review(self.clean())
        self.assertEqual([], self.lines(report, "a", "refuse") + self.lines(report, "b", "refuse"))
        for check in "abgij":
            self.assertEqual([], [l for l in report.lines[check] if l["level"] in ("refuse", "flag")], "%s: %s" % (check, self.texts(report, check)))
        self.assertIn("the game's zip rules hold: 6 files", self.texts(report, "a", "pass"))
        self.assertIn("every file is a kind mods carry", self.texts(report, "b", "pass"))
        self.assertIn("no precompiled DLLs", self.texts(report, "g", "pass"))
        self.assertIn("not read by meaning: give --game", self.texts(report, "f", "skip"))
        self.assertIn("not checked: no index", self.texts(report, "d", "skip"))
        self.assertEqual("flag", report.verdict(), "checks that didn't run keep it from a plain pass")
        self.assertEqual("example-clean", report.mod["id"])
        self.assertIn(("unit", "ExampleCleanGuard"), report.contents)
        self.assertIn(("text key", "EXAMPLE_CLEAN_GUARD"), report.contents)
        self.assertIn(("C# class", "ExampleClean"), report.contents)
        self.assertIn(("unit file", "ExampleCleanUnits"), report.contents)

    def test_the_whole_csharp_is_in_the_text_report(self):
        text = self.review(self.clean()).as_text()
        self.assertIn("THE C# FILES", text)
        self.assertIn("--- scripts/ExampleClean.cs", text)
        self.assertIn('ModLog.Info("example-clean ready");', text)

    def test_a_zip_the_game_refuses_is_refused(self):
        path = self.zip("escape.zip", {"example-clean/mod.json": '{"id": "example-clean", "version": "1.0.0"}', "example-clean/../evil.txt": "x"})
        report = self.review(path)
        self.assertIn("the game would refuse it", self.texts(report, "a", "refuse"))
        self.assertEqual("refuse", report.verdict())

    def test_a_file_packed_past_200_to_1_is_refused(self):
        report = self.review(self.clean(extra={"example-clean/strings/padding.txt": b" " * (3 * 1024 * 1024)}))
        self.assertIn("it is packed more than 200:1", self.texts(report, "a", "refuse"))

    def test_entries_sharing_bytes_are_refused(self):
        path = self.clean()
        with zipfile.ZipFile(path) as archive:
            infos = {i.filename: i for i in archive.infolist()}
        with open(path, "rb") as f:
            data = bytearray(f.read())
        first, second = infos["example-clean/README.md"], infos["example-clean/strings/en.json"]
        at = 0
        while True:
            at = data.find(b"PK\x01\x02", at)
            if at < 0:
                break
            name_length = struct.unpack("<H", data[at + 28:at + 30])[0]
            name = bytes(data[at + 46:at + 46 + name_length]).decode()
            if name == second.filename:
                data[at + 42:at + 46] = struct.pack("<I", first.header_offset)
            at += 46
        with open(path, "wb") as f:
            f.write(data)
        report = self.review(path)
        self.assertIn("share bytes", self.texts(report, "a", "refuse"))

    def test_a_header_that_lies_is_refused(self):
        path = self.clean()
        with open(path, "rb") as f:
            data = bytearray(f.read())
        at = 0
        while True:
            at = data.find(b"PK\x01\x02", at)
            if at < 0:
                break
            name_length = struct.unpack("<H", data[at + 28:at + 30])[0]
            if bytes(data[at + 46:at + 46 + name_length]).decode() == "example-clean/README.md":
                size = struct.unpack("<I", data[at + 24:at + 28])[0]
                data[at + 24:at + 28] = struct.pack("<I", size - 10)
            at += 46
        with open(path, "wb") as f:
            f.write(data)
        report = self.review(path)
        self.assertTrue(self.lines(report, "a", "refuse"), self.texts(report, "a"))
        self.assertIn("example-clean/README.md", self.texts(report, "a", "refuse"))

    def test_a_zip_that_starts_like_a_program_is_refused(self):
        path = os.path.join(self.root, "setup.zip")
        with open(self.clean(), "rb") as f:
            data = f.read()
        with open(path, "wb") as f:
            f.write(b"MZ" + b"\x00" * 62 + data)
        report = self.review(path)
        self.assertIn("starts like a program", self.texts(report, "a", "refuse"))

    def test_dlls_are_refused(self):
        report = self.review(self.clean(extra={"example-clean/assemblies/Helper.dll": b"MZ\x90\x00" + b"\x00" * 60}))
        self.assertIn("a precompiled assembly", self.texts(report, "g", "refuse"))
        self.assertEqual("refuse", report.verdict())

    def test_programs_and_unknown_kinds_are_refused(self):
        report = self.review(self.clean(extra={
            "example-clean/art/hero.png": b"\x7fELF\x02\x01\x01" + b"\x00" * 40,
            "example-clean/tools/run.sh": b"#!/bin/sh\necho hi\n",
            "example-clean/notes/setup.exe": b"hello",
            "example-clean/art/shade.png.txt": b"\xff\xfe\x00\x00binary",
            "example-clean/Other.cs": "public class Other {}",
            "example-clean/art/photo.jpg": png(),
            "example-clean/sounds/hit.wav": b"OggS" + b"\x00" * 40,
            "example-clean/bundles/Linux/units.example": b"not a bundle",
        }))
        refused = self.texts(report, "b", "refuse")
        self.assertIn("art/hero.png: starts like a program", refused)
        self.assertIn("tools/run.sh: starts like a program", refused)
        self.assertIn("notes/setup.exe: a kind of file mods don't carry (.exe)", refused)
        self.assertIn("art/shade.png.txt: isn't what its name says", refused)
        self.assertIn("Other.cs: C# outside scripts/", refused)
        self.assertIn("art/photo.jpg: isn't what its name says", refused)
        self.assertIn("sounds/hit.wav: isn't what its name says", refused)
        self.assertIn("bundles/Linux/units.example: isn't a Unity asset bundle", refused)

    def test_json_that_does_not_read_is_flagged_and_comments_are_fine(self):
        report = self.review(self.clean(extra={
            "example-clean/items/broken.json": "{ \"a\": ",
            "example-clean/items/commented.json": "{\n\t// a note\n\t\"exampleCleanDraught\": { \"baseCost\": 4, },\n}\n",
        }))
        flagged = self.texts(report, "b", "flag")
        self.assertIn("items/broken.json: doesn't read as JSON", flagged)
        self.assertNotIn("commented.json", flagged)
        self.assertIn(("item", "exampleCleanDraught"), report.contents)

    def test_an_update_shows_what_changed_with_the_csharp_diff_first(self):
        previous = self.clean()
        update = self.zip("example-clean-1.1.0.zip", dict(self.fixture_files("update-sneaky"), **{"example-clean/picture.png": png()}))
        report = self.review(update, previous=previous)
        self.assertEqual("h", report.check_order()[0], "an update's report opens with its changes")
        self.assertIn("its C# changed", self.texts(report, "h", "flag"))
        self.assertEqual(["scripts/Helpers.cs"], report.changes["added"])
        self.assertIn("mod.json", report.changes["changed"])
        self.assertEqual("scripts/ExampleClean.cs", list(report.changes["diffs"])[0], "the C# diff comes first")
        self.assertIn("+\t\t\treturn 42 + Helpers.Count();", report.changes["diffs"]["scripts/ExampleClean.cs"])
        self.assertIn("UploadString", report.changes["diffs"]["scripts/Helpers.cs"])
        text = report.as_text()
        self.assertLess(text.index("h. Changes since"), text.index("a. Zip and sizes"))
        self.assertIn("--- diff of scripts/ExampleClean.cs", text)

    def test_an_update_names_the_risky_uses_its_csharp_adds(self):
        previous = self.clean(folder=self.approved)
        update = self.zip("example-clean-1.1.0.zip", dict(self.fixture_files("update-sneaky"), **{"example-clean/picture.png": png()}))
        report = self.review(update, approved=self.approved, game=self.stand_in_game())
        new = self.texts(report, "h", "flag")
        self.assertIn("scripts/Helpers.cs: new in this version's C#: System.Net.WebClient", new)
        self.assertIn("System.IO.File.ReadAllText", new)
        flagged = [l for l in self.lines(report, "f", "flag")]
        self.assertTrue(any(l["file"] == "scripts/Helpers.cs" and l["line"] == 9 for l in flagged), self.texts(report, "f"))
        self.assertIn(">>    9", report.as_text())
        self.assertIn("an update of the approved example-clean 1.0.0", self.texts(report, "i", "pass"))
        self.assertEqual(previous, os.path.join(self.approved, "example-clean-1.0.0.zip"))

    def test_an_id_another_modder_owns_is_refused(self):
        self.clean(folder=self.approved)
        files = self.fixture_files("update-sneaky")
        files["example-clean/mod.json"] = files["example-clean/mod.json"].replace(b'"Tester"', b'"Someone"')
        report = self.review(self.zip("taken.zip", files), approved=self.approved, modder="Someone")
        self.assertIn("the id example-clean is taken by Tester's mod", self.texts(report, "i", "refuse"))

    def test_a_version_not_newer_than_the_approved_one_is_refused(self):
        self.zip("example-clean-1.1.0.zip", dict(self.fixture_files("update-sneaky"), **{"example-clean/picture.png": png()}), self.approved)
        report = self.review(self.clean(), approved=self.approved, modder="Tester")
        self.assertIn("version 1.0.0 isn't newer than the approved 1.1.0", self.texts(report, "i", "refuse"))

    def test_an_author_who_is_not_the_sender_is_refused(self):
        report = self.review(self.clean(), modder="Someone Else")
        self.assertIn("its author is 'Tester', but it was sent by 'Someone Else'", self.texts(report, "i", "refuse"))

    def test_clashes_with_another_mod_are_flagged(self):
        self.clean(folder=self.approved)
        report = self.review(self.zip("example-clash-1.0.0.zip", self.fixture_files("clash")), approved=self.approved)
        flagged = self.texts(report, "i", "flag")
        self.assertIn("its name 'Example Clean' is what example-clean (by Tester) shows too", flagged)
        self.assertIn("unit ExampleCleanGuard is in example-clean (by Tester) too", flagged)
        self.assertIn("text key EXAMPLE_CLEAN_GUARD is in example-clean", flagged)
        self.assertIn("C# class ExampleClean is in example-clean", flagged)
        self.assertEqual([], self.lines(report, "i", "refuse"))

    def test_a_clash_with_a_mod_it_depends_on_is_noted_as_intended(self):
        self.clean(folder=self.approved)
        files = self.fixture_files("clash")
        manifest = json.loads(files["example-clash/mod.json"])
        manifest.update(name="Example Clash", dependencies=[{"id": "example-clean", "version": ">=1.0"}])
        files["example-clash/mod.json"] = json.dumps(manifest)
        files["example-clash/units/ExampleCleanUnits.patch.json"] = '{"units": {"ExampleCleanGuard": {"stats": {"health_max": 40}}}}'
        report = self.review(self.zip("example-clash-1.0.0.zip", files), approved=self.approved)
        self.assertEqual([], self.lines(report, "i", "flag"), self.texts(report, "i"))
        notes = self.texts(report, "i", "note")
        self.assertIn("unit ExampleCleanGuard is in example-clean too, which it depends on (an intended replacement)", notes)
        self.assertIn("patches example-clean's unit file ExampleCleanUnits: it depends on it (intended)", notes)
        self.assertIn("it needs example-clean, which this server has (1.0.0)", self.texts(report, "i", "pass"))

    def test_the_kept_contents_index_is_read(self):
        path = self.clean(folder=self.approved)
        os.makedirs(os.path.join(self.approved, "contents"))
        with open(os.path.join(self.approved, "contents", "example-clean.json"), "w") as f:
            json.dump({"id": "example-clean", "version": "1.0.0", "owner": "Tester", "sha256": REVIEW.CATALOG.sha256(path), "contents": [["quest", "exampleKeptQuest"]]}, f)
        files = self.fixture_files("clash")
        files["example-clash/quests/exampleKeptQuest.json"] = '{"id": "exampleKeptQuest", "encounters": []}'
        report = self.review(self.zip("example-clash-1.0.0.zip", files), approved=self.approved)
        flagged = self.texts(report, "i", "flag")
        self.assertIn("quest exampleKeptQuest is in example-clean", flagged)
        self.assertNotIn("unit ExampleCleanGuard", flagged, "the kept index, not the zip, gives the approved mod's ids")

    def test_a_need_the_server_lacks_is_flagged(self):
        files = self.fixture_files("clash")
        manifest = json.loads(files["example-clash/mod.json"])
        manifest["dependencies"] = ["missing-mod"]
        files["example-clash/mod.json"] = json.dumps(manifest)
        report = self.review(self.zip("needs.zip", files), approved=self.approved)
        self.assertIn("it needs missing-mod, which this server doesn't have", self.texts(report, "i", "flag"))

    def test_copies_of_the_game_files_are_refused_and_lookalikes_flagged(self):
        game = os.path.join(self.root, "steam-game")
        os.makedirs(os.path.join(game, "legends_Data"))
        picture = png(32, 32)
        lookalike_source = png(32, 32, pixel=lambda x, y: ((x // 4 + y // 4) % 2 * 200 + 20, 100, 100, 255))
        with open(os.path.join(game, "legends_Data", "resources.assets"), "wb") as f:
            f.write(b"game data " * 50)
        with open(os.path.join(game, "legends_Data", "hero.png"), "wb") as f:
            f.write(picture)
        with open(os.path.join(game, "legends_Data", "banner.png"), "wb") as f:
            f.write(lookalike_source)
        with open(os.path.join(game, "legends_Data", "flat.png"), "wb") as f:
            f.write(png(32, 32, pixel=lambda x, y: (10, 10, 10, 255)))
        index = os.path.join(self.root, "index.json.gz")
        REVIEW.make_index(game, None, index, say=lambda *_: None)
        lookalike = png(32, 32, pixel=lambda x, y: ((x // 4 + y // 4) % 2 * 190 + 30, 104, 96, 255))
        report = self.review(self.clean(extra={
            "example-clean/data.txt": b"game data " * 50,
            "example-clean/art/copy.png": picture,
            "example-clean/art/resaved.png": png(32, 32, level=1, filters=(1, 2, 3, 4)),
            "example-clean/art/banner.png": lookalike,
            "example-clean/art/plain.png": png(32, 32, pixel=lambda x, y: (240, 200, 10, 255)),
        }), index=index)
        refused = self.texts(report, "d", "refuse")
        self.assertIn("data.txt: a copy of the game's file install:legends_Data/resources.assets", refused)
        self.assertIn("art/copy.png: a copy of the game's file install:legends_Data/hero.png", refused)
        self.assertIn("art/resaved.png: the game's picture install:legends_Data/hero.png, saved again", refused)
        self.assertIn("art/banner.png: looks like the game's picture install:legends_Data/banner.png", self.texts(report, "d", "flag"))
        self.assertNotIn("picture.png", refused + self.texts(report, "d", "flag"))
        self.assertNotIn("plain.png", refused + self.texts(report, "d", "flag"), "a flat picture isn't like every flat picture of the game")

    def test_pngs_decode_without_pillow_as_pillow_does(self):
        data = png(20, 12, pixel=lambda x, y: (x * 12, y * 20, (x * y) % 256, 255 - x), filters=(0, 1, 2, 3, 4))
        width, height, rgba = REVIEW.decode_png(data)
        self.assertEqual((20, 12), (width, height))
        self.assertEqual(bytes((13 * 12, 7 * 20, (13 * 7) % 256, 255 - 13)), rgba[(7 * 20 + 13) * 4:(7 * 20 + 13) * 4 + 4])
        try:
            from PIL import Image
        except ImportError:
            return
        with Image.open(io.BytesIO(data)) as image:
            self.assertEqual(image.convert("RGBA").tobytes(), rgba)

    def test_malware_is_refused_and_a_scan_that_cannot_run_says_why(self):
        path = self.clean(extra={"example-clean/notes.txt": "STAND-IN-MALWARE-MARKER"})
        report = self.review(path, clamscan=os.path.join(self.root, "no-clamscan"))
        self.assertIn("not scanned: ClamAV isn't installed", self.texts(report, "e", "skip"))
        scanner = os.path.join(self.root, "clamscan")
        with open(scanner, "w") as f:
            f.write("#!%s\nimport os, sys\nfound = 0\nfor target in sys.argv[1:]:\n    if target.startswith('-'):\n        continue\n    for path, _, names in os.walk(target):\n        for name in names:\n            full = os.path.join(path, name)\n            if b'STAND-IN-MALWARE-MARKER' in open(full, 'rb').read():\n                print(full + ': Stand-In.Test FOUND'); found = 1\nsys.exit(found)\n" % sys.executable)
        os.chmod(scanner, 0o755)
        empty = os.path.join(self.root, "empty-db")
        os.makedirs(empty)
        report = self.review(path, clamscan=scanner, clamav_db=empty)
        self.assertIn("not scanned: ClamAV has no signatures", self.texts(report, "e", "skip"))
        database = os.path.join(self.root, "db")
        os.makedirs(database)
        open(os.path.join(database, "main.cvd"), "w").close()
        report = self.review(path, clamscan=scanner, clamav_db=database)
        self.assertIn("notes.txt: ClamAV knows it as malware: Stand-In.Test", self.texts(report, "e", "refuse"))
        report = self.review(self.clean(), clamscan=scanner, clamav_db=database)
        self.assertIn("ClamAV found nothing it knows", self.texts(report, "e", "pass"))

    def test_mature_words_are_flagged_unless_it_says_it_is_mature(self):
        files = {"example-clean/strings/extra.json": '{"EXAMPLE_LINE": "Covered in gore"}'}
        report = self.review(self.clean(extra=files))
        self.assertIn("mentions 'gore' (strings/extra.json): it doesn't say it is mature", self.texts(report, "j", "flag"))
        manifest = json.loads(self.fixture_files("clean")["example-clean/mod.json"])
        manifest["mature"] = True
        report = self.review(self.clean(extra=dict(files, **{"example-clean/mod.json": json.dumps(manifest)})))
        self.assertEqual([], self.lines(report, "j", "flag"))
        self.assertIn("mod.json says it is mature", self.texts(report, "j", "note"))

    def test_the_server_rules_ask_the_reviewer_and_set_limits(self):
        rules = os.path.join(self.approved, "rules.json")
        with open(rules, "w") as f:
            json.dump({"name": "Example server", "refuse": ["Hateful content", "Anything illegal"], "matureOnlyTagged": ["gore", "strong language"],
                       "words": {"refuse": ["forbiddenword"]}, "limits": {"zip": 1000}}, f)
        report = self.review(self.clean(extra={"example-clean/README.md": "A forbiddenword here"}), approved=self.approved)
        self.assertIn("Not taken here: Hateful content. Does it have any? Then reject it.", report.questions)
        self.assertIn("Only when it says it is mature: gore, strong language. Does it have any? Then it must say so (it says it is not mature).", report.questions)
        self.assertIn("has a word the server's rules name (README.md)", self.texts(report, "j", "flag"))
        self.assertIn("this server takes up to 1000", self.texts(report, "a", "refuse"))
        self.assertIn("server rules: Example server", report.as_text())

    def test_the_game_scan_findings_are_flagged_at_their_lines(self):
        files = dict(self.fixture_files("update-sneaky"), **{"example-clean/picture.png": png()})
        report = self.review(self.zip("sneaky.zip", files), game=self.stand_in_game())
        self.assertIn("its C# uses the internet or the network", self.texts(report, "f", "note"))
        self.assertTrue(any(l.get("file") == "scripts/Helpers.cs" and "WebClient" in l["text"] for l in self.lines(report, "f", "flag")))
        clean = self.review(self.clean(), game=self.stand_in_game())
        self.assertIn("nothing risky found in 1 .cs files", self.texts(clean, "f", "pass"))

    def test_the_sandboxed_check_reports_what_loaded_and_files_written_outside(self):
        if not bwrap_works():
            self.skipTest("bubblewrap can't make a sandbox here")
        game = self.stand_in_game({"writeHome": True, "errors": ["mod example-clean: a stand-in error"], "conflicts": ["units/ExampleCleanUnits: example-clean and another"]})
        report = self.review(self.clean(), game=game, sandbox_check=True)
        self.assertIn("the game loaded it", self.texts(report, "c", "pass"))
        self.assertIn("the game read 1 of its files: 1 new, 0 in place of the game's, 0 patches", self.texts(report, "c", "note"))
        flagged = self.texts(report, "c", "flag")
        self.assertIn("the game wrote a file in its home that isn't the game's own: ~/.config/autostart/stand-in.desktop", flagged)
        self.assertNotIn("unity3d", flagged, "the game's own files in its home are left out")
        self.assertIn("the game reports: mod example-clean: a stand-in error", flagged)
        self.assertIn("the game reports a conflict: units/ExampleCleanUnits", self.texts(report, "i", "flag"))

    def test_the_check_without_a_sandbox_is_not_run(self):
        report = self.review(self.clean(), sandbox_check=True)
        self.assertIn("not run: give --game", self.texts(report, "c", "skip"))

    def test_strace_lines_read_as_connections_programs_and_writes(self):
        trace = "\n".join([
            '12 connect(33, {sa_family=AF_INET, sin_port=htons(443), sin_addr=inet_addr("93.184.216.34")}, 16) = -1 ENETUNREACH',
            '12 connect(34, {sa_family=AF_INET6, sin6_port=htons(80), sin6_flowinfo=htonl(0), sin6_addr=inet_pton(AF_INET6, "2001:db8::1"), sin6_scope_id=0}, 28) = -1',
            '13 execve("/bin/sh", ["sh", "-c", "curl x"], 0x7ff) = -1 ENOENT',
            '12 openat(AT_FDCWD, "/work/mods/example-clean/mod.json", O_RDONLY) = 5',
            '12 openat(AT_FDCWD, "/usr/share/evil", O_WRONLY|O_CREAT|O_TRUNC, 0666) = -1 EROFS',
            '12 openat(AT_FDCWD, "/home/reviewer/.config/unity3d/prefs", O_RDWR|O_CREAT, 0644) = 7',
            '12 unlink("/etc/hosts") = -1 EROFS',
        ])
        connections, programs, written = REVIEW.parse_trace(trace, ["/work", "/home/reviewer", "/tmp"])
        self.assertEqual(["2001:db8::1 port 80", "93.184.216.34 port 443"], connections)
        self.assertEqual(["/bin/sh"], programs)
        self.assertEqual(["/etc/hosts", "/usr/share/evil"], written)

    def test_the_command_writes_both_forms_and_exits_by_verdict(self):
        out = os.path.join(self.root, "reports")
        with contextlib.redirect_stdout(io.StringIO()), contextlib.redirect_stderr(io.StringIO()):
            flagged = REVIEW.main([self.clean(), "--out", out, "--index", self.no_index, "--no-sandbox-check", "--clamscan", os.path.join(self.root, "none")])
            refused = REVIEW.main([self.clean(extra={"example-clean/x.dll": b"MZ"}, name="dll.zip"), "--out", os.path.join(out, "refused"), "--index", self.no_index, "--no-sandbox-check"])
            missing = REVIEW.main([os.path.join(self.root, "missing.zip")])
        self.assertEqual(1, flagged, "flagged: checks that didn't run")
        self.assertEqual(2, refused, "refused")
        self.assertEqual(64, missing)
        with open(os.path.join(out, "example-clean-1.0.0.review.json")) as f:
            data = json.load(f)
        self.assertEqual("flag", data["verdict"])
        self.assertEqual("example-clean", data["mod"]["id"])
        self.assertIn(["unit", "ExampleCleanGuard"], data["contents"])
        self.assertTrue(os.path.isfile(os.path.join(out, "example-clean-1.0.0.review.txt")))

if __name__ == "__main__":
    unittest.main()
